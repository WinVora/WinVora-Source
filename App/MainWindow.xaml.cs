using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.ViewManagement;
using ToolkitControls = CommunityToolkit.WinUI.Controls;

namespace WinVora
{
    public sealed partial class MainWindow : Window
    {
        private int[]? _wingetColumns;
        private bool _initialized;
        private DispatcherTimer? _liveUsageTimer;
        private Window? _changelogWindow;
        private SystemInfoSnapshot? _cachedSnapshot;
        private bool _fullSystemSnapshotLoaded;
        private bool _isLoadingSnapshot;
        private readonly UpdateOperationController _updateOperations = new();
        private readonly StorageOperationController _storageOperations = new();
        private readonly UninstallOperationController _uninstallOperations = new();
        private readonly MainWindowViewState _viewState = new();
        private bool _isLoadingWinget => _updateOperations.IsDiscovering;
        private bool _isUpdatingWinget => _updateOperations.IsInstalling;
        private bool _isLoadingStorage => _storageOperations.IsScanning;
        private bool _isDeletingStorage => _storageOperations.IsDeleting;
        private bool _isLoadingPrograms => _uninstallOperations.IsLoading;
        private bool _isUninstalling => _uninstallOperations.IsUninstalling;
        private SecurityHealthState _securityHealthState = SecurityHealthState.Unknown;
        private string _lastAntivirusStatus = "Unbekannt";
        private string _lastFirewallStatus = "Unbekannt";
        private readonly CancellationTokenSource _startupCancellation = new();
        private readonly Stopwatch _startupOverlayLifetime = Stopwatch.StartNew();
        private readonly WingetUpdateService _wingetUpdateService = new();
        private List<WingetPackage>? _cachedPackages;
        private List<WingetPackage> _incomparablePackages = new();
        private bool _isDarkTheme = true;
        private bool _wingetSelectAllState = true;
        private bool _isBulkUpdatingWingetSelection;

        private readonly List<(WingetPackage Package, CheckBox Toggle, ToolkitControls.SettingsCard Card, TextBlock Summary, string Hint)> _wingetRows = new();
        private readonly Dictionary<string, TextBlock> _wingetStatusBadges = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, ProgressBar> _wingetCardProgressBars = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<ToolkitControls.SettingsCard, InstalledProgram> _wingetIconCards = new();
        private readonly HashSet<ToolkitControls.SettingsCard> _loadedWingetIcons = new();
        private readonly List<(StorageCategory Category, CheckBox Toggle)> _storageRows = new();
        private FrameworkElement? _wingetNoResultsText;
        private FrameworkElement? _uninstallNoResultsText;
        private AppSettings _settings = AppSettings.Load();
        private Microsoft.UI.Xaml.Media.Animation.Storyboard? _startupHexStoryboard;
        private readonly UISettings _uiSettings = new();
        private readonly AccessibilitySettings _accessibilitySettings = new();
        private readonly GlassPill _navPill;
        private CancellationTokenSource? _dashboardRefreshDebounce;
        private CancellationTokenSource? _wingetSearchDebounce;
        private CancellationTokenSource? _uninstallSearchDebounce;
        private CancellationTokenSource? _infoBarDismissCancellation;
        private CancellationTokenSource? _storageAnalysisCancellation;
        private bool _closePromptOpen;
        private Windows.Graphics.RectInt32? _postStartupWindowRect;

        // Eine zentrale Versionsquelle: <Version> in WinVora.csproj. So können
        // Sidebar, Einstellungen und Updatevergleich nicht mehr auseinanderlaufen.
        private static readonly string CurrentVersion =
            Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
                .InformationalVersion
                .Split('+', 2)[0]
            ?? (Assembly.GetExecutingAssembly().GetName().Version is { } version
                ? version.Revision > 0
                    ? $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}"
                    : $"{version.Major}.{version.Minor}.{version.Build}"
                : "0.0.0");
        private static bool IsBetaBuild => CurrentVersion.Contains('-', StringComparison.OrdinalIgnoreCase);

        // Vom Hintergrund-Check gefundenes Update (falls vorhanden) - damit
        // das Einstellungen-Fenster nicht nochmal extra suchen muss.
        private UpdateInfo? _pendingUpdateInfo;
        private string _currentPageKey = "Übersicht";
        private string _historyFilter = "All";
        private readonly HashSet<string> _expandedHistoryEntries = new(StringComparer.Ordinal);
        private readonly Dictionary<string, double> _pageScrollOffsets = new();
        private PcChangeSummary? _pcChangeSummary;
        private Grid? _dashboardPrimaryGrid;
        private readonly List<TextBlock> _cardOpenLabels = new();
        private TextBlock? _dashboardPerformanceTitleText;
        private TextBlock? _dashboardPerformanceDescriptionText;
        private bool? _narrowLayoutState;
        private bool? _compactHeightState;
        private bool _securityDetailsLoaded;
        private bool _securityDetailsLoading;
        private Task? _initialBackgroundRefresh;


        public MainWindow()
        {
            var startupTimer = Stopwatch.StartNew();
            this.InitializeComponent();
            try
            {
                CoreLogicSelfTests.Run();
            }
            catch (Exception ex)
            {
                // Interne Debug-Prüfungen dürfen keinen unsichtbaren Prozess
                // ohne Hauptfenster hinterlassen. Der konkrete Testausdruck
                // steht im Protokoll und die App bleibt praktisch testbar.
                Logger.LogError("Interne Logiktests", ex);
            }
            SetupSystemInfoCopyButtons();
            SetupCompactTooltips();
            SetupCaretScrolling();
            SecurityExpander.RegisterPropertyChangedCallback(Expander.IsExpandedProperty, (dependencyObject, property) =>
            {
                if (SecurityExpander.IsExpanded) _ = LoadSecurityDetailsAsync();
            });
            RootGrid.SizeChanged += (_, args) =>
            {
                ApplyResponsiveLayout(args.NewSize);
            };
            RootGrid.Loaded += (_, __) => RemoveRoundedDecorativeBorders(RootGrid);
            AmbientBackground.Attach(RootGrid);
            InteractionEffects.Attach(RootGrid, () => FullMotion);
            foreach (var list in new[] { ContentArea, UninstallPanel, HistoryListPanel, ProcessesListPanel, PerformanceFindingsPanel })
                ListGroup.Attach(list);
            _navPill = new GlassPill(NavActivePill, SidebarNavigationPanel);
            // Geschlossen behält die Leiste sonst einen sichtbaren Schattenrest.
            AppInfoBar.RegisterPropertyChangedCallback(InfoBar.IsOpenProperty,
                (_, __) => AppInfoBar.Shadow = AppInfoBar.IsOpen ? new ThemeShadow() : null);
            AppInfoBar.Translation = new System.Numerics.Vector3(0, 0, 32);
            this.Title = "WinVora";
            NavVersionText.Text = $"Version {CurrentVersion}";
            NavBetaBadge.Visibility = IsBetaBuild ? Visibility.Visible : Visibility.Collapsed;
            UpdateUpdateChannelUi();
            this.Activated += MainWindow_Activated;
            this.AppWindow.Closing += MainWindow_Closing;
            this.Closed += (_, __) =>
            {
                _tray?.Dispose();
                _tray = null;
                _automationTimer?.Stop();
                _liveUsageTimer?.Stop();
                _startupCancellation.Cancel();
                _startupCancellation.Dispose();
                _uiSettings.ColorValuesChanged -= SystemColorValuesChanged;
                _uiSettings.AdvancedEffectsEnabledChanged -= SystemEffectsChanged;
                Windows.System.Power.PowerManager.EnergySaverStatusChanged -= EnergySaverChanged;
                _dashboardRefreshDebounce?.Cancel();
                _wingetSearchDebounce?.Cancel();
                _uninstallSearchDebounce?.Cancel();
                _infoBarDismissCancellation?.Cancel();
                _infoBarDismissCancellation?.Dispose();
                _storageAnalysisCancellation?.Cancel();
                _storageAnalysisCancellation?.Dispose();
                _performanceAnalysisCancellation?.Cancel();
                _performanceAnalysisCancellation?.Dispose();
                StopProcessAnalysis();
                _updateOperations.Dispose();
                _storageOperations.Dispose();
                _uninstallOperations.Dispose();
                SaveWindowPlacement();
                HardwareTelemetryService.Shutdown();
            };

            // Eigene, dunkle Titelleiste statt der weißen Standard-Leiste von Windows.
            this.ExtendsContentIntoTitleBar = true;
            this.SetTitleBar(TitleBarDragRegion);

            // Das von Windows selbst gezeichnete Icon+Titel-Textfeld neben den
            // Fenster-Buttons folgt dem Windows-Systemthema und lässt sich nicht
            // umfärben - deshalb blenden wir es komplett aus. Unser eigenes
            // "WinVora"-Logo steht ja schon oben in der Sidebar.
            this.AppWindow.TitleBar.IconShowOptions = Microsoft.UI.Windowing.IconShowOptions.HideIconAndSystemMenu;

            // App-Icon für Titelleiste/Taskleiste setzen (liegt neben der .exe im Ausgabeverzeichnis).
            try
            {
                this.AppWindow.SetIcon("app.ico");
            }
            catch (Exception ex) { Logger.LogErrorOnce("App-Icon setzen", ex); }

            // Wendet den gespeicherten Hell-/Dunkel-Modus an (Titelleiste, Theme-Brushes,
            // Mica und Glas, RequestedTheme für Standard-Controls wie Buttons/Toggles).
            ApplyConfiguredColorScheme(persist: false);

            BuildDashboardHierarchy();
            BuildHistoryCharts();
            NormalizeCardMetrics();
            SetupOverviewCardHoverEffects();

            Localization.CurrentLanguage = _settings.Language;
            ApplyLanguage();
#if DEBUG
            RunUiLanguageSmokeTest();
#endif
            RestoreWindowPlacement();
            if (AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter startupPresenter)
            {
                startupPresenter.IsResizable = false;
                startupPresenter.IsMaximizable = false;
            }
            SetupKeyboardShortcuts();
            UpdateService.CleanupOldDownloads();
            _ = Task.Run(LegacyFeatureCleanup.RemoveMaintenanceTasksOnceAsync);
            _uiSettings.ColorValuesChanged += SystemColorValuesChanged;
            _uiSettings.AdvancedEffectsEnabledChanged += SystemEffectsChanged;
            Windows.System.Power.PowerManager.EnergySaverStatusChanged += EnergySaverChanged;
            ApplyTraySettings();
            ApplyAutomationSettings();
            Logger.Log($"Hauptfenster initialisiert nach {startupTimer.ElapsedMilliseconds} ms; " +
                $"Arbeitsspeicher: {Process.GetCurrentProcess().WorkingSet64 / 1024d / 1024d:0.0} MB.");
        }

        // Die Wahl in WinVora und „Animationseffekte“ in Windows müssen beide zustimmen.
        private bool FullMotion => !_settings.ReducedMotion && _uiSettings.AnimationsEnabled;

        private void SystemColorValuesChanged(UISettings sender, object args)
        {
            // Meldet auch den Wechsel in den hohen Kontrast.
            DispatcherQueue.TryEnqueue(() =>
            {
                if (_settings.ColorScheme == "System") ApplyConfiguredColorScheme(persist: false);
                else ApplyGlass();
            });
        }

        private void SystemEffectsChanged(UISettings sender, object args) => DispatcherQueue.TryEnqueue(ApplyGlass);

        private void EnergySaverChanged(object? sender, object args) => DispatcherQueue.TryEnqueue(ApplyGlass);

        private async void MainWindow_Closing(Microsoft.UI.Windowing.AppWindow sender, Microsoft.UI.Windowing.AppWindowClosingEventArgs args)
        {
            if (!_exitRequested && TryHideToTray())
            {
                args.Cancel = true;
                return;
            }

            if (!HasRunningWork)
            {
                CloseSecondaryWindows();
                _startupCancellation.Cancel();
                return;
            }

            args.Cancel = true;
            if (await ConfirmCloseWithRunningWorkAsync()) ExitNow();
        }

        private async Task<bool> ConfirmCloseWithRunningWorkAsync()
        {
            if (_closePromptOpen) return false;
            _closePromptOpen = true;
            try
            {
                var dialog = new ContentDialog
                {
                    XamlRoot = RootGrid.XamlRoot,
                    Title = Localization.T("Dialog.Running.Title"),
                    Content = Localization.T("Dialog.Running.Message"),
                    PrimaryButtonText = Localization.T("Dialog.Running.Close"),
                    CloseButtonText = Localization.T("Dialog.Running.Continue"),
                    DefaultButton = ContentDialogButton.Close
                };
                if (await dialog.ShowThemedAsync() == ContentDialogResult.Primary)
                {
                    if (_isUpdatingWinget)
                        CancelUpdate_Click(this, new RoutedEventArgs());
                    _storageAnalysisCancellation?.Cancel();
                    _storageAnalysisCancellation?.Dispose();
                    _storageAnalysisCancellation = null;
                    _startupCancellation.Cancel();
                    Logger.Log("Laufende Vorgänge wurden beim Schließen von WinVora abgebrochen.");
                    _updateOperations.Reset();
                    _uninstallOperations.Reset();
                    _storageOperations.Reset();
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                // WinUI erlaubt nur einen offenen Dialog. Ist bereits einer sichtbar
                // (zum Beispiel beim Deinstallieren), muss er zuerst beantwortet werden.
                Logger.LogError("Schließen-Abfrage anzeigen", ex);
                return false;
            }
            finally
            {
                _closePromptOpen = false;
            }
        }

        private void RestoreWindowPlacement()
        {
            try
            {
                var point = new Windows.Graphics.PointInt32(_settings.WindowX ?? 100, _settings.WindowY ?? 100);
                var display = Microsoft.UI.Windowing.DisplayArea.GetFromPoint(
                    point, Microsoft.UI.Windowing.DisplayAreaFallback.Primary);
                var work = display.WorkArea;
                int desiredWidth = Math.Min(_settings.WindowWidth, work.Width);
                int desiredHeight = Math.Min(_settings.WindowHeight, work.Height);
                int desiredX = Math.Clamp(_settings.WindowX ?? work.X + 60, work.X, work.X + work.Width - desiredWidth);
                int desiredY = Math.Clamp(_settings.WindowY ?? work.Y + 60, work.Y, work.Y + work.Height - desiredHeight);
                _postStartupWindowRect = new Windows.Graphics.RectInt32(desiredX, desiredY, desiredWidth, desiredHeight);

                int width = Math.Min(960, work.Width);
                int height = Math.Min(600, work.Height);
                int x = work.X + (work.Width - width) / 2;
                int y = work.Y + (work.Height - height) / 2;
                AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(x, y, width, height));
            }
            catch (Exception ex)
            {
                Logger.LogError("Fensterposition konnte nicht wiederhergestellt werden", ex);
            }
        }

        private void SaveWindowPlacement()
        {
            // Vor dem Ende des Startbildschirms und im minimierten Zustand hat das
            // Fenster nicht die Größe, die beim nächsten Start gelten soll.
            if (_postStartupWindowRect != null ||
                AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter
                {
                    State: Microsoft.UI.Windowing.OverlappedPresenterState.Minimized
                }) return;
            try
            {
                var position = AppWindow.Position;
                var size = AppWindow.Size;
                _settings.WindowX = position.X;
                _settings.WindowY = position.Y;
                _settings.WindowWidth = size.Width;
                _settings.WindowHeight = size.Height;
                _settings.Save();
            }
            catch (Exception ex)
            {
                Logger.LogError("Fensterposition konnte nicht gespeichert werden", ex);
            }
        }

        private void SetupKeyboardShortcuts()
        {
            var refresh = new KeyboardAccelerator
            {
                Key = Windows.System.VirtualKey.R,
                Modifiers = Windows.System.VirtualKeyModifiers.Control
            };
            refresh.Invoked += async (_, args) =>
            {
                args.Handled = true;
                if (_currentPageKey == "Updates") await LoadWinget(forceRefresh: true);
                else if (_currentPageKey == "Storage") await LoadStorage();
                else if (_currentPageKey == "Uninstall") await LoadInstalledPrograms();
                else if (_currentPageKey == "Processes" && _processAnalysisCancellation is { } processSource)
                    await RefreshProcessesAsync(false, processSource.Token);
                else if (_currentPageKey is "System" or "Übersicht")
                {
                    _cachedSnapshot = null;
                    await LoadSystemSnapshotIfNeededAsync(
                        Localization.T("Common.LoadingSystemInfo"), "Fehler beim Aktualisieren");
                }
            };

            var search = new KeyboardAccelerator
            {
                Key = Windows.System.VirtualKey.F,
                Modifiers = Windows.System.VirtualKeyModifiers.Control
            };
            search.Invoked += (_, args) =>
            {
                if (_currentPageKey == "Updates") WingetSearchBox.Focus(FocusState.Keyboard);
                else if (_currentPageKey == "Uninstall") UninstallSearchBox.Focus(FocusState.Keyboard);
                else if (_currentPageKey == "Processes") ProcessesSearchBox.Focus(FocusState.Keyboard);
                else return;
                args.Handled = true;
            };

            var commandPalette = new KeyboardAccelerator
            {
                Key = Windows.System.VirtualKey.K,
                Modifiers = Windows.System.VirtualKeyModifiers.Control
            };
            commandPalette.Invoked += async (_, args) =>
            {
                args.Handled = true;
                await ShowCommandPaletteAsync();
            };

            RootGrid.KeyboardAccelerators.Add(refresh);
            RootGrid.KeyboardAccelerators.Add(search);
            RootGrid.KeyboardAccelerators.Add(commandPalette);
        }

        // Setzt alle übersetzbaren Texte (Sidebar, Dashboard, Schnellzugriff)
        // gemäß der aktuell gewählten Sprache. Wird beim Start UND jedes Mal
        // aufgerufen, wenn die Sprache in den Einstellungen geändert wird.
        private void ApplyLanguage()
        {
            // Sidebar-Navigation
            LblNavDashboard.Text = Localization.T("Nav.Dashboard");
            LblNavSystem.Text = Localization.T("Nav.System");
            LblNavUpdates.Text = Localization.CurrentLanguage == "en" ? "Updates" : "Updates";
            LblNavFiles.Text = Localization.T("Nav.Files");
            LblNavUninstall.Text = Localization.T("Nav.Uninstall");
            LblNavHistory.Text = Localization.T("Nav.History");
            LblNavAutostart.Text = "Autostart";
            LblNavChanges.Text = Localization.T("Nav.Changes");
            LblNavPerformance.Text = Localization.T("Nav.Performance");
            ApplyProcessLanguage();
            LblNavSettings.Text = Localization.T("Nav.Settings");
            LblNavContact.Text = Localization.T("Nav.Contact");
            LblNavSearch.Text = Localization.T("Search.Title");
            LblNavSearchShortcut.Text = Localization.T("Search.Shortcut");
            LblNavGroupPrograms.Text = Localization.T("Nav.GroupPrograms");
            LblNavGroupPc.Text = Localization.T("Nav.GroupPc");
            UpdateNavigationAccessibility();
            foreach (TextBlock label in _cardOpenLabels) label.Text = Localization.T("Dash.OpenCard");
            string pageHint = GetPageHint(_currentPageKey);
            if (pageHint.Length > 0) PageSubtitle.Text = pageHint;
            LblNavChangelogHint.Text = Localization.T("Nav.ChangelogHint");
            StartupStatusText.Text = Localization.T("Common.Loading");
            PerformanceIntroText.Text = Localization.T("Performance.Intro");
            PerformanceRefreshButton.Content = Localization.T("Performance.Analyze");

            // Statuskarten
            LblStatCpu.Text = Localization.T("Stat.Cpu");
            LblStatCpuSub.Text = Localization.T("Stat.CpuLabel");
            LblStatRam.Text = Localization.T("Stat.Ram");
            LblStatGpu.Text = Localization.T("Stat.Gpu");
            LblStatGpuSub.Text = Localization.T("Stat.GpuLabel");
            LblStatSecurity.Text = Localization.T("Stat.Security");
            LblStatSecuritySub.Text = Localization.T("Stat.SecurityLabel");
            LblStatUpdates.Text = Localization.T("Stat.Updates");
            LblStatUpdatesSub.Text = Localization.T("Stat.UpdatesLabel");

            // Live-Dashboard
            LblDashDisk.Text = Localization.T("Dash.Disk");
            LblDashPrograms.Text = Localization.T("Dash.Programs");
            LblDashCleanup.Text = Localization.T("Dash.Cleanup");
            LblDashUpdatesAvailable.Text = Localization.T("Dash.UpdatesAvailable");
            LblDashRam.Text = Localization.T("Dash.Ram");
            LblDashStatus.Text = Localization.T("Dash.Status");
            LblDashTemp.Text = Localization.T("Dash.WindowsVersion");
            DashTempText.Text = _cachedSnapshot == null ? Localization.T("Dash.Detecting") : DashTempText.Text;
            if (HealthRamDetailText.Text is "Auslastung" or "Usage")
                HealthRamDetailText.Text = Localization.T("Stat.CpuLabel");
            DashOverallBadgeText.Text = Localization.T("Dash.AllGood");
            DashChangesTitleText.Text = Localization.T("Changes.SinceLastCheck");
            DashChangesDetailsText.Text = Localization.T("Changes.Details");
            if (_pcChangeSummary == null)
                DashChangesText.Text = Localization.T("Dash.PreparingComparison");
            DashUpdatesStatusText.Text = Localization.T("Dash.CheckingUpdatesStatus");
            DashSecurityStatusText.Text = Localization.T("Dash.CheckingSecurityStatus");
            DashSystemStatusText.Text = Localization.T("Dash.SystemMonitoring");
            if (_dashboardPerformanceTitleText != null)
                _dashboardPerformanceTitleText.Text = Localization.T("Dash.SystemPerformance");
            if (_dashboardPerformanceDescriptionText != null)
                _dashboardPerformanceDescriptionText.Text = Localization.T("Dash.SystemPerformanceDescription");

            // Verlaufsdiagramme + Aktivitätsverlauf
            HistoryCard.Text = Localization.T("Dash.UsageHistory");
            ApplyHistoryChartLanguage();
            if (_driveHealth.Count > 0) ShowDriveWarning();

            // Systeminfo: Action-Bar + Abschnitts-Überschriften
            RefreshSystemInfoButton.Content = new FontIcon { Glyph = "\uE72C" };
            ToolTipService.SetToolTip(RefreshSystemInfoButton, Localization.T("System.Refresh"));
            ExpandAllSystemButton.Content = Localization.T("System.ExpandAll");
            CollapseAllSystemButton.Content = Localization.T("System.CollapseAll");
            SetSectionHeader(DeviceExpander, "\uE7F8", Localization.T("System.Device"));
            SetSectionHeader(OsExpander, "\uE770", Localization.T("System.Os"));
            SetSectionHeader(CpuExpander, "\uE950", Localization.T("System.Cpu"));
            SetSectionHeader(RamExpander, "\uEEA1", Localization.T("System.Ram"));
            SetSectionHeader(BoardExpander, "\uE964", Localization.T("System.Board"));
            SetSectionHeader(SecurityExpander, "\uEA18", Localization.T("System.Security"));
            SetSectionHeader(GpuExpander, "\uE7F4", Localization.T("System.Gpu"));
            SetSectionHeader(DrivesExpander, "\uEDA2", Localization.T("System.Drives"));
            SetSectionHeader(NetworkExpander, "\uE774", Localization.T("System.Network"));
            RenderNetworkCheck();
            SetSectionHeader(BatteryExpander, "\uE83F", Localization.T("System.Battery"));
            SecurityDetailsLoadingText.Text = Localization.T("System.SecurityLoading");
            SysBatteryLabel.Text = Localization.T("System.BatteryStatus");

            SysCardDevice.Header = Localization.T("System.Card.Device");
            SysCardOs.Header = Localization.T("System.Card.Os");
            SysCardCpu.Header = Localization.T("System.Card.Cpu");
            SysCardRam.Header = Localization.T("System.Card.Ram");
            SysCardBoard.Header = Localization.T("System.Card.Board");
            SysCardSecurity.Header = Localization.T("System.Card.Security");
            SysCardGpu.Header = Localization.T("System.Card.Gpu");
            SysCardDrives.Header = Localization.T("System.Card.Drives");
            SysCardNetwork.Header = Localization.T("System.Card.Network");
            SysCardBattery.Header = Localization.T("System.Card.Battery");

            // Die Expander tragen bereits die sichtbare Überschrift. Ohne
            // redundanten SettingsCard-Header nutzt der Inhalt die volle Breite.
            foreach (var systemCard in new[]
            {
                SysCardDevice, SysCardOs, SysCardCpu, SysCardRam, SysCardBoard,
                SysCardSecurity, SysCardGpu, SysCardDrives, SysCardNetwork, SysCardBattery
            })
            {
                systemCard.ClearValue(ToolkitControls.SettingsCard.HeaderProperty);
                systemCard.ClearValue(ToolkitControls.SettingsCard.DescriptionProperty);
                systemCard.ContentAlignment = ToolkitControls.ContentAlignment.Vertical;
                systemCard.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            }

            // Alle 26 Feldbezeichnungen auf der Systeminfo-Seite in einem
            // Rutsch übersetzen. Direkter Feldzugriff statt FindName() - so
            // schlägt es beim Kompilieren fehl, falls ein Name nicht mehr
            // stimmt, statt zur Laufzeit still zu nichts zu tun.
            var sysLabels = new[]
            {
                SysLbl01, SysLbl02, SysLbl03, SysLbl04, SysLbl05, SysLbl06, SysLbl07,
                SysLbl08, SysLbl09, SysLbl10, SysLbl11, SysLbl12, SysLbl13, SysLbl14,
                SysLbl15, SysLbl16, SysLbl17, SysLbl18, SysLbl19, SysLbl20, SysLbl21,
                SysLbl22, SysLbl23, SysLbl24, SysLbl25, SysLbl26
            };
            for (int i = 0; i < sysLabels.Length && i < Localization.SystemFieldLabels.Length; i++)
            {
                var (de, enText) = Localization.SystemFieldLabels[i];
                sysLabels[i].Text = Localization.CurrentLanguage == "en" ? enText : de;
            }

            // Winget: Action-Bar
            WingetSearchBox.PlaceholderText = Localization.T("Winget.SearchPlaceholder");
            ToolTipService.SetToolTip(RefreshButton, Localization.T("Common.Refresh"));
            StartUpdateButton.Content = Localization.T("Winget.StartUpdate");
            CancelUpdateButton.Content = Localization.T("Common.Cancel");
            UpdateUpdateChannelUi();
            ToolTipService.SetToolTip(UpdateChannelButton,
                Localization.CurrentLanguage == "en"
                    ? "Change the update channel in Settings"
                    : "Updatekanal in den Einstellungen ändern");

            // Storage: Action-Bar
            StorageRefreshButton.Content = new FontIcon { Glyph = "\uE72C" };
            ToolTipService.SetToolTip(StorageRefreshButton, Localization.T("Common.Refresh"));
            StorageDeleteSelectedButton.Content = Localization.T("Storage.DeleteSelected");

            // Deinstaller: Action-Bar
            UninstallSearchBox.PlaceholderText = Localization.T("Uninstall.SearchPlaceholder");
            UninstallRefreshButton.Content = new FontIcon { Glyph = "\uE72C" };
            UninstallExportButton.Content = Localization.T("Uninstall.ExportList");
            UninstallSelectedButton.Content = Localization.T("Uninstall.Selected");
            UninstallExportTxtItem.Text = Localization.T("Uninstall.ExportTxt");
            UninstallExportCsvCommaItem.Text = Localization.T("Uninstall.ExportCsvComma");
            UninstallExportCsvSemicolonItem.Text = Localization.T("Uninstall.ExportCsvSemicolon");
            PcTransferExportItem.Text = Localization.T("Transfer.ExportButton");
            PcTransferImportItem.Text = Localization.T("Transfer.ImportButton");
            ToolTipService.SetToolTip(UninstallRefreshButton, Localization.T("Common.Refresh"));
            ToolTipService.SetToolTip(WingetSelectAllButton,
                Localization.CurrentLanguage == "en" ? "Select or deselect all visible updates" : "Alle sichtbaren Updates aus- oder abwählen");
            UpdateWingetSelectAllAppearance();
            ToolTipService.SetToolTip(StorageSelectAllButton,
                Localization.CurrentLanguage == "en" ? "Select all cleanup categories" : "Alle Bereinigungskategorien auswählen");
            ToolTipService.SetToolTip(StorageDeleteSelectedButton,
                Localization.CurrentLanguage == "en" ? "Delete selected files" : "Ausgewählte Dateien löschen");

            HistoryAllButton.Content = Localization.T("History.All");
            HistorySuccessButton.Content = Localization.T("History.Successful");
            HistoryFailedButton.Content = Localization.T("History.Failed");
            HistoryCancelledButton.Content = Localization.T("History.Cancelled");
            HistoryRestartButton.Content = Localization.T("History.Restart");
            HistoryResetFiltersButton.Content = Localization.T("History.ResetFilters");
            HistoryClearButton.Content = Localization.T("History.Clear");
            HistoryExportButton.Content = Localization.T("Common.Export");
            HistoryExportTextItem.Text = Localization.T("History.ExportText");
            HistoryExportSystemItem.Text = Localization.T("History.ExportSystem");
            PcReportItem.Text = Localization.T("Report.MenuItem");
            PcReportButton.Content = Localization.T("Report.Title");
            HistorySearchBox.PlaceholderText = Localization.T("History.Search");
            HistoryFromDatePicker.Header = Localization.T("History.From");
            HistoryToDatePicker.Header = Localization.T("History.To");
            ChangesHeadingText.Text = Localization.T("Changes.Title");
            StorageGrowthHeadingText.Text = Localization.T("Changes.StorageGrowth");
            StorageGrowthDescriptionText.Text = Localization.T("Changes.StorageGrowthDescription");

            bool english = Localization.CurrentLanguage == "en";
            ToolTipService.SetToolTip(StatCardCpu, english ? "Current CPU usage in percent" : "Aktuelle CPU-Auslastung in Prozent");
            ToolTipService.SetToolTip(StatCardRam, english ? "Current RAM usage, used / total" : "Aktuelle RAM-Auslastung, genutzt / gesamt");
            ToolTipService.SetToolTip(StatCardGpu, english ? "Current GPU usage, if supported by the hardware" : "Aktuelle GPU-Auslastung, falls von der Hardware unterstützt");
            ToolTipService.SetToolTip(StatCardSecurity, english ? "Status of Windows Defender and Firewall" : "Status von Windows Defender und Firewall");
            ToolTipService.SetToolTip(StatCardUpdates, english ? "Open program updates" : "Programm-Updates öffnen");
            ToolTipService.SetToolTip(DashCardDisk, english ? "Open file cleanup" : "Dateibereinigung öffnen");
            ToolTipService.SetToolTip(DashCardPrograms, english ? "Open installed programs" : "Installierte Programme öffnen");
            ToolTipService.SetToolTip(DashCardCleanup, english ? "Open file cleanup" : "Dateibereinigung öffnen");

            // Große Seiten-Überschrift neu setzen, falls schon eine Seite aktiv ist
            if (!string.IsNullOrEmpty(_currentPageKey))
                PageTitle.Text = GetPageDisplayTitle(_currentPageKey);

            // BUGFIX: Diese Werte werden mit dynamischem Text befüllt (nicht nur
            // die Labels daneben) - ohne diesen Refresh blieben sie beim
            // Sprachwechsel in der ursprünglichen Sprache stehen, obwohl die
            // Beschriftungen daneben schon übersetzt waren.
            UpdateDashboardDisk();

            DashLastCleanupText.Text = FormatLastCleanup(_settings.LastCleanupUtc);

            UpdateDashboardStatusSummary();
        }

#if DEBUG
        private void RunUiLanguageSmokeTest()
        {
            string originalLanguage = Localization.CurrentLanguage;
            try
            {
                Localization.CurrentLanguage = "en";
                ApplyLanguage();
                Debug.Assert(LblNavSystem.Text == "System Info");
                Debug.Assert(LblNavHistory.Text == "History");
                Debug.Assert(LblDashStatus.Text == "Overall status");
                Debug.Assert(GetPageHint("Autostart").StartsWith("Programs", StringComparison.Ordinal));
                Debug.Assert(HistorySearchBox.PlaceholderText == "Search history...");

                Localization.CurrentLanguage = "de";
                ApplyLanguage();
                Debug.Assert(LblNavSystem.Text == "Systeminfo");
                Debug.Assert(LblNavHistory.Text == "Verlauf");
                Debug.Assert(LblDashStatus.Text == "Gesamtstatus");
                Debug.Assert(GetPageHint("Autostart").StartsWith("Programme", StringComparison.Ordinal));
                Debug.Assert(HistorySearchBox.PlaceholderText == "Verlauf durchsuchen...");
            }
            finally
            {
                Localization.CurrentLanguage = originalLanguage;
                ApplyLanguage();
            }
        }
#endif

        // Baut alle Seiten, die schon Daten geladen haben, mit der neuen
        // Sprache neu auf - vorher blieben z.B. Systeminfo-Werte, Winget-Liste,
        // Storage-Kategorien und Deinstaller-Karten in der alten Sprache
        // stehen, bis man die Seite manuell neu geladen hat.
        private void RefreshLoadedPagesForLanguageChange()
        {
            if (_cachedSnapshot != null || _isLoadingSnapshot)
                RequestSystemInfoLanguageRefresh();

            if (_cachedPackages != null)
            {
                RenderWingetPackages(_cachedPackages);
            }

            ResetDuplicatesSectionForLanguage();
            ResetDiskUsageSectionForLanguage();
            if (StoragePanel.Children.Count > 0)
            {
                _ = LoadStorage();
            }

            if (_installedPrograms.Count > 0)
            {
                _ = LoadInstalledPrograms();
            }

            if (_currentPageKey == "Performance")
            {
                _ = AnalyzePerformanceAsync();
            }
            else if (_currentPageKey == "Processes")
            {
                RenderProcessItems();
            }
            else if (_currentPageKey == "Autostart")
            {
                _ = ObserveBackgroundTaskAsync(RenderAutostartPageAsync(), "Autostart in neuer Sprache anzeigen");
            }
        }

        // Startet die Glas-Balken-Animation erst, wenn der Startbildschirm
        // wirklich im sichtbaren Baum geladen ist - vorher (z.B. direkt im
        // Konstruktor) läuft die Storyboard-Animation praktisch ins Leere,
        // weil das Element noch nicht "live" ist.
        private void StartupOverlay_Loaded(object sender, RoutedEventArgs e)
        {
            // Erst ab dem wirklich gerenderten Overlay messen. Die vorherige
            // Messung begann bereits beim Erzeugen des Fensters und ein Teil der
            // Mindestzeit verstrich dadurch unsichtbar während der XAML-Initialisierung.
            _startupOverlayLifetime.Restart();
            if (_settings.AnimationMode == "Off") return;
            StartStartupGlassBarAnimation();
        }

        // Ruhiger Hover-Zustand ohne zusätzlichen Außenrahmen oder Schatten.
        // Ein Akzentrahmen über einem bereits abgerundeten, halbtransparenten
        // Rand erzeugte bei Windows-Skalierung sichtbare Pixelmuster an den
        // Ecken. Deshalb ändert Hover nur noch dezent die Flächenfarbe.
        private void AttachCardHoverEffect(Border card)
        {
            var originalBackground = card.Background;
            var hoverBackground = (SolidColorBrush)RootGrid.Resources["AppCardHoverBrush"];
            card.BackgroundTransition = new BrushTransition { Duration = TimeSpan.FromMilliseconds(UiMetrics.MotionDurationMs) };

            card.PointerEntered += (_, __) => card.Background = hoverBackground;
            card.PointerExited += (_, __) => card.Background = originalBackground;
        }

        private void SetupOverviewCardHoverEffects()
        {
            // Nur anklickbare Karten reagieren auf die Maus und sind auch mit
            // der Tastatur erreichbar.
            foreach (var (card, open) in new (Border, Action)[]
            {
                (StatCardUpdates, () => Updates_Click(this, new RoutedEventArgs())),
                (StatCardSecurity, ShowSecurityDetails),
                (DashCardDisk, () => Cleaner_Click(this, new RoutedEventArgs())),
                (DashChangesCard, () => Changes_Click(this, new RoutedEventArgs()))
            })
            {
                AttachCardHoverEffect(card);
                card.IsTabStop = true;
                card.UseSystemFocusVisuals = true;
                card.KeyDown += (_, args) =>
                {
                    if (args.Key is not (Windows.System.VirtualKey.Enter or Windows.System.VirtualKey.Space)) return;
                    args.Handled = true;
                    open();
                };
            }

            foreach (var card in new[] { StatCardUpdates, StatCardSecurity, DashCardDisk, DashCardPrograms, DashCardCleanup })
            {
                if (card.Child is StackPanel content)
                {
                    // Karten einer Reihe sind gleich hoch. Am unteren Rand sitzt der
                    // Hinweis überall gleich, egal wie viel Inhalt darüber steht.
                    card.Child = null;
                    var layout = new Grid();
                    layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                    layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    layout.Children.Add(content);
                    var openLabel = new TextBlock
                    {
                        Text = Localization.T("Dash.OpenCard"),
                        FontSize = 12,
                        Foreground = (SolidColorBrush)RootGrid.Resources["AppAccentBrushLight"],
                        Margin = new Thickness(0, 3 + content.Spacing, 0, 0)
                    };
                    _cardOpenLabels.Add(openLabel);
                    Grid.SetRow(openLabel, 1);
                    layout.Children.Add(openLabel);
                    card.Child = layout;
                }
            }
        }

        private void BuildDashboardHierarchy()
        {
            // Wichtigste Informationen zuerst: Gesamtstatus, Updates,
            // Sicherheit und Speicher. CPU/RAM/GPU bilden darunter einen
            // klar getrennten Systemleistungsbereich.
            LiveDashboardGrid.Children.Remove(DashCardStatus);
            LiveDashboardGrid.Children.Remove(DashCardDisk);
            DashboardStatusGrid.Children.Remove(StatCardUpdates);
            DashboardStatusGrid.Children.Remove(StatCardSecurity);
            while (DashboardStatusGrid.ColumnDefinitions.Count > 3)
                DashboardStatusGrid.ColumnDefinitions.RemoveAt(DashboardStatusGrid.ColumnDefinitions.Count - 1);
            OverviewPanel.Children.Remove(LiveDashboardCard);
            OverviewPanel.Children.Remove(DashboardStatusGrid);

            _dashboardPrimaryGrid = new Grid { ColumnSpacing = 16, RowSpacing = 16 };
            // Zeilen und Spalten vergibt ApplyDashboardCustomizationLayout.
            _dashboardPrimaryGrid.Children.Add(DashCardStatus);
            _dashboardPrimaryGrid.Children.Add(StatCardUpdates);
            _dashboardPrimaryGrid.Children.Add(StatCardSecurity);
            _dashboardPrimaryGrid.Children.Add(DashCardDisk);

            var systemSection = new StackPanel { Spacing = 12 };
            var performanceHeading = new StackPanel { Spacing = 2 };
            _dashboardPerformanceTitleText = new TextBlock
            {
                Text = Localization.T("Dash.SystemPerformance"),
                FontSize = 17,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundBrush"]
            };
            performanceHeading.Children.Add(_dashboardPerformanceTitleText);
            _dashboardPerformanceDescriptionText = new TextBlock
            {
                Text = Localization.T("Dash.SystemPerformanceDescription"),
                FontSize = 12,
                Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"]
            };
            performanceHeading.Children.Add(_dashboardPerformanceDescriptionText);
            systemSection.Children.Add(performanceHeading);
            systemSection.Children.Add(DashboardStatusGrid);
            OverviewPanel.Spacing = 18;
            OverviewPanel.Children.Insert(0, _dashboardPrimaryGrid);
            OverviewPanel.Children.Insert(1, systemSection);
            ApplyDashboardCustomizationLayout();
        }

        private void ApplyDashboardCustomizationLayout()
        {
            if (_dashboardPrimaryGrid == null) return;
            bool Hidden(string key) => _settings.HiddenDashboardCards.Contains(key, StringComparer.OrdinalIgnoreCase);
            var primary = new[]
            {
                (Key: "Updates", Card: (FrameworkElement)StatCardUpdates),
                (Key: "Security", Card: (FrameworkElement)StatCardSecurity),
                (Key: "Storage", Card: (FrameworkElement)DashCardDisk)
            };
            var performance = new[]
            {
                (Key: "Cpu", Card: (FrameworkElement)StatCardCpu),
                (Key: "Ram", Card: (FrameworkElement)StatCardRam),
                (Key: "Gpu", Card: (FrameworkElement)StatCardGpu)
            };
            primary = primary.OrderBy(item => _settings.DashboardCardOrder.FindIndex(key => key.Equals(item.Key, StringComparison.OrdinalIgnoreCase))).ToArray();
            performance = performance.OrderBy(item => _settings.DashboardCardOrder.FindIndex(key => key.Equals(item.Key, StringComparison.OrdinalIgnoreCase))).ToArray();
            double contentWidth = RootGrid.ActualWidth - SidebarColumn.Width.Value;
            int maxColumns = contentWidth < 620 ? 1 : contentWidth < 880 ? 2 : 3;

            void Layout(Grid grid, (string Key, FrameworkElement Card)[] cards, int firstRow)
            {
                var visible = cards.Where(item => !Hidden(item.Key)).ToList();
                foreach (var item in cards)
                    item.Card.Visibility = Hidden(item.Key) ? Visibility.Collapsed : Visibility.Visible;
                int columns = Math.Max(1, Math.Min(maxColumns, visible.Count));
                // Leere Spalten ganz entfernen: Auch bei Breite 0 bliebe sonst ihr
                // Abstand stehen und die Karten endeten vor dem rechten Rand.
                while (grid.ColumnDefinitions.Count > columns) grid.ColumnDefinitions.RemoveAt(columns);
                while (grid.ColumnDefinitions.Count < columns) grid.ColumnDefinitions.Add(new ColumnDefinition());
                foreach (var column in grid.ColumnDefinitions) column.Width = new GridLength(1, GridUnitType.Star);
                int rows = firstRow + (visible.Count + columns - 1) / columns;
                while (grid.RowDefinitions.Count > rows) grid.RowDefinitions.RemoveAt(rows);
                while (grid.RowDefinitions.Count < rows) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                for (int index = 0; index < visible.Count; index++)
                {
                    Grid.SetRow(visible[index].Card, firstRow + index / columns);
                    Grid.SetColumn(visible[index].Card, index % columns);
                    // Bei drei Karten in einem zweispaltigen Layout wirkte die
                    // letzte Karte wie ein versehentlich halbierter Rest. Eine
                    // einzelne Karte in der letzten Zeile nutzt deshalb die
                    // gesamte verfügbare Breite.
                    bool onlyCardInLastRow = index == visible.Count - 1 &&
                                             visible.Count % columns == 1;
                    Grid.SetColumnSpan(visible[index].Card,
                        onlyCardInLastRow ? columns : 1);
                }
            }

            int primaryColumns = Math.Max(1, Math.Min(maxColumns, primary.Count(item => !Hidden(item.Key))));
            Grid.SetRow(DashCardStatus, 0);
            Grid.SetColumn(DashCardStatus, 0);
            Grid.SetColumnSpan(DashCardStatus, primaryColumns);
            Layout(_dashboardPrimaryGrid, primary, 1);
            Layout(DashboardStatusGrid, performance, 0);
        }

        private void NormalizeCardMetrics()
        {
            // Eine gemeinsame visuelle Grundlinie für alle kompakten
            // Dashboard-Karten: gleiche Höhe, Innenabstände und Ecken.
            foreach (var dashboardCard in new[]
            {
                StatCardUpdates, StatCardSecurity, DashCardDisk,
                StatCardCpu, StatCardRam, StatCardGpu
            })
            {
                dashboardCard.MinHeight = UiMetrics.DashboardCardHeight;
                dashboardCard.Padding = new Thickness(UiMetrics.CardPadding);
                dashboardCard.CornerRadius = new CornerRadius(UiMetrics.CardRadius);
                dashboardCard.BorderThickness = new Thickness(0);
                dashboardCard.Background = (SolidColorBrush)RootGrid.Resources["AppCardSurfaceBrush"];
                SoftEdge.SetKind(dashboardCard, EdgeKind.Card);
            }
            SoftEdge.SetKind(DashChangesCard, EdgeKind.Card);

            // Systeminformationen bleiben zweispaltig, erhalten aber überall
            // dieselbe Kartenhöhe und denselben Innenabstand.
            foreach (var systemCard in new[]
            {
                SysCardDevice, SysCardOs, SysCardCpu, SysCardRam, SysCardBoard,
                SysCardSecurity, SysCardGpu, SysCardDrives, SysCardNetwork, SysCardBattery
            })
            {
                systemCard.MinHeight = 140;
                systemCard.Padding = new Thickness(UiMetrics.CardPadding, UiMetrics.SpaceXs, UiMetrics.CardPadding, UiMetrics.CardPadding);
                systemCard.CornerRadius = new CornerRadius(UiMetrics.CardRadius);
                systemCard.BorderThickness = new Thickness(0);
                systemCard.Background = (SolidColorBrush)RootGrid.Resources["AppCardSurfaceBrush"];
                NormalizeSystemInfoValues(systemCard);
            }
        }

        private static void NormalizeSystemInfoValues(DependencyObject root)
        {
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int index = 0; index < count; index++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, index);
                if (child is TextBlock text && Grid.GetColumn(text) == 1)
                {
                    text.MaxWidth = 520;
                    text.MaxLines = 2;
                    text.TextTrimming = TextTrimming.CharacterEllipsis;
                    text.HorizontalAlignment = HorizontalAlignment.Right;
                    ToolTipService.SetToolTip(text, text.Text);
                    text.RegisterPropertyChangedCallback(TextBlock.TextProperty,
                        (_, __) => ToolTipService.SetToolTip(text, text.Text));
                }
                NormalizeSystemInfoValues(child);
            }
        }

        private static void RemoveRoundedDecorativeBorders(DependencyObject root)
        {
            int childCount = VisualTreeHelper.GetChildrenCount(root);
            for (int index = 0; index < childCount; index++)
            {
                var child = VisualTreeHelper.GetChild(root, index);
                if (child is Border border && border.CornerRadius != new CornerRadius(0) && !GlassMaterial.IsSurface(border))
                    border.BorderThickness = new Thickness(0);
                RemoveRoundedDecorativeBorders(child);
            }
        }

        // Erzeugt und startet mehrere Liquid-Glass-Bänder, die über den ganzen
        // Startbildschirm verteilt in unterschiedlichen Größen, auf leicht
        // unterschiedlichen Diagonal-Wegen und zeitlich versetzt durchlaufen.
        private void StartStartupGlassBarAnimation()
        {
            // Hex-Grid-Hintergrund: ein Wabenmuster aus dünnen Sechsecken.
            // Die Umriss-Linien selbst leuchten in einer Lila-Welle, die von
            // links nach rechts durchs ganze Netz läuft (siehe AnimateHexGlow).
            // Keine zusätzlichen Lichtstreifen mehr darüber - die wirkten
            // eher störend als stimmig.
            BuildHexGridBackground();
        }

        // Drei Farbtöne innerhalb der App-Akzentfamilie (Violett-Blau), damit
        // der Hintergrund zur restlichen Oberfläche passt statt wie ein
        // beliebiger Regenbogen zu wirken.
        private static readonly Windows.UI.Color AccentColorPrimary = Windows.UI.Color.FromArgb(0xFF, 0x6C, 0x5C, 0xE7);
        private static readonly Windows.UI.Color AccentColorLight = Windows.UI.Color.FromArgb(0xFF, 0x8B, 0x7C, 0xF6);

        // Baut ein Wabenraster aus dünnen Sechseck-Umrissen, das den ganzen
        // Startbildschirm abdeckt. Jede Zelle bekommt ihre eigene, leicht
        // versetzte Puls-Animation (Opacity rauf/runter), damit das Muster
        // insgesamt lebendig wirkt statt wie ein statisches Bild.
        private void BuildHexGridBackground()
        {
            _startupHexStoryboard?.Stop();
            StartupGlassBandsHost.Children.Clear();

            // Größere Zellen reduzieren die Anzahl der XAML-Polygone deutlich
            // und senken damit CPU-/GPU-Last des kurzen Startbildschirms.
            const double hexSize = 48;
            double hexWidth = hexSize * 2;
            double hexHeight = Math.Sqrt(3) * hexSize;
            double colSpacing = hexWidth * 0.75;
            double rowSpacing = hexHeight;

            // Nur die tatsächlich sichtbare Fläche plus eine Zelle Reserve
            // aufbauen. Das frühere feste 74x40-Raster erzeugte fast 3.000
            // XAML-Elemente und machte das Verschieben des Fensters unnötig
            // teuer.
            double overlayWidth = Math.Max(StartupOverlay.ActualWidth, this.Bounds.Width);
            double overlayHeight = Math.Max(StartupOverlay.ActualHeight, this.Bounds.Height);
            try
            {
                // Das Raster von Anfang an für die komplette Arbeitsfläche bauen.
                // Beim Vergrößern des Fensters werden dadurch bereits vorhandene,
                // weiter animierte Waben sichtbar, ohne die Animation neu zu starten.
                var display = Microsoft.UI.Windowing.DisplayArea.GetFromPoint(
                    AppWindow.Position,
                    Microsoft.UI.Windowing.DisplayAreaFallback.Primary);
                overlayWidth = Math.Max(overlayWidth, display.WorkArea.Width);
                overlayHeight = Math.Max(overlayHeight, display.WorkArea.Height);
            }
            catch
            {
                // Die aktuelle Fenstergröße bleibt ein sicherer Fallback.
            }
            if (overlayWidth <= 0) overlayWidth = 1200;
            if (overlayHeight <= 0) overlayHeight = 720;
            // Kein BitmapCache: dessen beim Start festgelegte Fläche wuchs beim
            // Live-Resize nicht mit und ließ die Waben scheinbar stehen bleiben.
            StartupGlassBandsHost.CacheMode = null;

            int cols = Math.Max(1, (int)Math.Ceiling(overlayWidth / colSpacing) + 2);
            int rows = Math.Max(1, (int)Math.Ceiling(overlayHeight / rowSpacing) + 2);
            double gridWidth = (cols - 1) * colSpacing + hexWidth;
            double gridHeight = (rows - 1) * rowSpacing + rowSpacing + hexHeight / 2;

            // BUGFIX: Vorher war der Start-Offset fest verdrahtet (-120,-120),
            // unabhängig von der tatsächlichen Fenstergröße - dadurch saß das
            // Logo nicht wirklich in der Mitte des Musters, sondern mehr am
            // linken Rand. Jetzt wird das Raster anhand der ECHTEN Größe des
            // Startbildschirms (StartupOverlay.ActualWidth/Height) mittig
            // ausgerichtet: Rastermitte = Fenstermitte.
            // BUGFIX: StartupOverlay.ActualWidth/Height spiegelte beim Loaded-
            // Event offenbar noch nicht die echte Fenstergröße wider (Grid mit
            // ColumnSpan über die "*"-Spalte war zu diesem Zeitpunkt evtl. noch
            // nicht final aufgelöst) - das Raster saß dadurch weit außerhalb
            // der Mitte, nur ein Randstreifen war sichtbar. this.Bounds (die
            // tatsächliche Fenstergröße) ist an dieser Stelle zuverlässiger.
            double startOffsetX = (overlayWidth - gridWidth) / 2;
            double startOffsetY = (overlayHeight - gridHeight) / 2;

            // Beide Farbschemata verwenden dieselbe sichtbare Leuchtstärke.
            // Zuvor war der dunkle Modus absichtlich stark gedimmt (0x18/0x36),
            // wodurch die Animation gegenüber dem Hellmodus fast verschwand.
            const byte baseStrokeAlpha = 0x48;
            const byte baseFillAlpha = 0x12;
            const byte haloAlpha = 0x48;
            var sharedStrokeBrush = new SolidColorBrush(
                Windows.UI.Color.FromArgb(baseStrokeAlpha, AccentColorPrimary.R, AccentColorPrimary.G, AccentColorPrimary.B));
            var sharedFillBrush = new SolidColorBrush(
                Windows.UI.Color.FromArgb(baseFillAlpha, AccentColorPrimary.R, AccentColorPrimary.G, AccentColorPrimary.B));
            var glowStrokeBrush = new SolidColorBrush(
                Windows.UI.Color.FromArgb(0xFF, AccentColorLight.R, AccentColorLight.G, AccentColorLight.B));
            var glowHaloBrush = new SolidColorBrush(
                Windows.UI.Color.FromArgb(haloAlpha, AccentColorPrimary.R, AccentColorPrimary.G, AccentColorPrimary.B));
            var transparentFillBrush = new SolidColorBrush(Microsoft.UI.Colors.Transparent);

            // Mehrere deckungsgleiche Leuchtebenen teilen die Waben in
            // unregelmäßige Bereiche. Die Ebenen pulsieren zeitversetzt, sodass
            // einzelne zusammenhängende Fugen wie Lava aufglühen, ohne dass ein
            // sichtbarer Lichtbalken in eine feste Richtung läuft.
            var glowCanvases = Enumerable.Range(0, 4)
                .Select(_ => new Canvas
                {
                    Width = overlayWidth,
                    Height = overlayHeight,
                    Opacity = 0.08,
                    IsHitTestVisible = false
                })
                .ToArray();

            for (int col = 0; col < cols; col++)
            {
                double x = startOffsetX + col * colSpacing;
                double yOffset = (col % 2 == 0) ? 0 : rowSpacing / 2;

                for (int row = 0; row < rows; row++)
                {
                    double y = startOffsetY + row * rowSpacing + yOffset;

                    var hex = CreateHexCell(hexSize, sharedStrokeBrush, sharedFillBrush);
                    Canvas.SetLeft(hex, x);
                    Canvas.SetTop(hex, y);
                    StartupGlassBandsHost.Children.Add(hex);

                    // Breiter, transparenter Schein plus scharfer heller Kern:
                    // Dadurch wirken die Fugen wie violett glühendes Material
                    // zwischen nahezu schwarzen Wabenflächen.
                    var glowHaloHex = CreateHexCell(hexSize, glowHaloBrush, transparentFillBrush, 7.5);
                    Canvas.SetLeft(glowHaloHex, x);
                    Canvas.SetTop(glowHaloHex, y);
                    int glowGroup = Math.Abs((col / 3) * 11 + (row / 2) * 7 + col * row) % glowCanvases.Length;
                    glowCanvases[glowGroup].Children.Add(glowHaloHex);

                    var glowHex = CreateHexCell(hexSize, glowStrokeBrush, transparentFillBrush, 2.2);
                    Canvas.SetLeft(glowHex, x);
                    Canvas.SetTop(glowHex, y);
                    glowCanvases[glowGroup].Children.Add(glowHex);
                }
            }

            foreach (var glowCanvas in glowCanvases)
                StartupGlassBandsHost.Children.Add(glowCanvas);
            StartSharedHexAnimation(glowCanvases);
        }

        // Ein einzelnes Sechseck: dünner Umriss (per SolidColorBrush, wird für
        // den Leucht-Effekt separat animiert), ganz leichte Füllung.
        private Microsoft.UI.Xaml.Shapes.Polygon CreateHexCell(
            double size,
            SolidColorBrush strokeBrush,
            SolidColorBrush fillBrush,
            double strokeThickness = 1.4)
        {
            var points = new PointCollection();
            for (int i = 0; i < 6; i++)
            {
                double angle = Math.PI / 180 * (60 * i);
                points.Add(new Point(size + size * Math.Cos(angle), size + size * Math.Sin(angle)));
            }

            // Dunkler Startzustand: bewusst sehr niedrige Deckkraft, damit die
            // Linien dort, wo die Welle gerade NICHT ist, deutlich dunkel und
            // fast unsichtbar wirken - starker Kontrast zum hellen Leuchten.
            return new Microsoft.UI.Xaml.Shapes.Polygon
            {
                Points = points,
                Width = size * 2,
                Height = size * 2,
                Stroke = strokeBrush,
                StrokeThickness = strokeThickness,
                Fill = fillBrush
            };
        }

        // Lässt mehrere unregelmäßige Wabengruppen zeitversetzt aufglühen.
        // Das ergibt einen organischen Lava-Effekt ohne feste Laufrichtung.
        private void StartSharedHexAnimation(Canvas[] glowCanvases)
        {
            _startupHexStoryboard = new Microsoft.UI.Xaml.Media.Animation.Storyboard();
            for (int i = 0; i < glowCanvases.Length; i++)
            {
                bool reduced = _settings.AnimationMode == "Reduced";
                double cycleSeconds = reduced ? 9.0 : 6.0;
                double peak = reduced ? 0.34 : 0.78;
                var pulseAnimation = new Microsoft.UI.Xaml.Media.Animation.DoubleAnimationUsingKeyFrames
                {
                    Duration = TimeSpan.FromSeconds(cycleSeconds),
                    BeginTime = TimeSpan.FromSeconds(i * (cycleSeconds / glowCanvases.Length)),
                    RepeatBehavior = Microsoft.UI.Xaml.Media.Animation.RepeatBehavior.Forever,
                    EnableDependentAnimation = true
                };
                pulseAnimation.KeyFrames.Add(new Microsoft.UI.Xaml.Media.Animation.SplineDoubleKeyFrame
                { KeyTime = TimeSpan.Zero, Value = 0.02 });
                pulseAnimation.KeyFrames.Add(new Microsoft.UI.Xaml.Media.Animation.SplineDoubleKeyFrame
                { KeyTime = TimeSpan.FromSeconds(0.65), Value = peak });
                pulseAnimation.KeyFrames.Add(new Microsoft.UI.Xaml.Media.Animation.SplineDoubleKeyFrame
                { KeyTime = TimeSpan.FromSeconds(1.35), Value = 0.02 });
                pulseAnimation.KeyFrames.Add(new Microsoft.UI.Xaml.Media.Animation.DiscreteDoubleKeyFrame
                { KeyTime = TimeSpan.FromSeconds(cycleSeconds), Value = 0.02 });

                Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTarget(pulseAnimation, glowCanvases[i]);
                Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTargetProperty(pulseAnimation, "Opacity");
                _startupHexStoryboard.Children.Add(pulseAnimation);
            }
            _startupHexStoryboard.Begin();
        }

        private void LogActivity(string iconGlyph, string textDe, string textEn, string result = "Successful")
        {
            _settings.ActivityLog.Insert(0, new ActivityLogEntry
            {
                TimestampUtc = DateTime.UtcNow,
                IconGlyph = iconGlyph,
                TextDe = textDe,
                TextEn = textEn,
                Result = result
            });

            // Genug Historie für Diagnose und Filter behalten, ohne die
            // unbegrenzt wächst.
            while (_settings.ActivityLog.Count > 100)
                _settings.ActivityLog.RemoveAt(_settings.ActivityLog.Count - 1);

            _settings.Save();
        }

        // Zentrale Stelle für den Hell-/Dunkel-Modus-Wechsel. Setzt sowohl unsere
        // eigenen, fest referenzierten Theme-Brushes (siehe Window.Resources) als
        // auch das Fluent-RequestedTheme, damit Standard-Controls (Buttons ohne
        // eigene Foreground-Angabe, ToggleSwitch, Expander, ScrollBar, ProgressRing...)
        // automatisch mit umschalten.
        private void ApplyTheme(bool dark, bool persist = true)
        {
            _isDarkTheme = dark;
            byte rgb = dark ? (byte)0xFF : (byte)0x00;

            void SetOverlay(string key, byte alpha)
            {
                if (RootGrid.Resources.TryGetValue(key, out var value) && value is SolidColorBrush brush)
                    brush.Color = Windows.UI.Color.FromArgb(alpha, rgb, rgb, rgb);
            }

            SetOverlay("AppForegroundBrush", 0xFF);
            SetOverlay("AppMutedForegroundBrush", 0xB0);
            SetOverlay("AppFaintForegroundBrush", 0xAA);
            SetOverlay("AppOverlay10", 0x10);
            SetOverlay("AppOverlay18", 0x18);
            SetOverlay("AppOverlay1A", 0x1A);
            SetOverlay("AppOverlay1E", 0x1E);
            SetOverlay("AppOverlay22", 0x22);
            SetOverlay("AppOverlay26", 0x26);
            SetOverlay("AppOverlay28", 0x28);
            SetOverlay("AppOverlay30", 0x30);
            SetOverlay("AppForegroundC0", 0xC0);
            SetOverlay("AppForegroundCC", 0xCC);
            SetOverlay("AppForegroundD8", 0xD8);

            if (RootGrid.Resources["AppSuccessBrush"] is SolidColorBrush successBrush)
                successBrush.Color = ThemeTones.Success(dark);
            if (RootGrid.Resources["AppWarningBrush"] is SolidColorBrush warningBrush)
                warningBrush.Color = ThemeTones.Warning(dark);
            if (RootGrid.Resources["AppErrorBrush"] is SolidColorBrush errorBrush)
                errorBrush.Color = ThemeTones.Error(dark);
            if (RootGrid.Resources["AppNeutralStatusBrush"] is SolidColorBrush neutralBrush)
                neutralBrush.Color = ThemeTones.Neutral(dark);
            if (RootGrid.Resources["AppAccentBrushLight"] is SolidColorBrush accentText)
                accentText.Color = ThemeTones.AccentText(dark);
            if (RootGrid.Resources["AppCardSurfaceBrush"] is SolidColorBrush cardSurface)
                cardSurface.Color = ThemeTones.Card(dark);
            if (RootGrid.Resources["AppCardHoverBrush"] is SolidColorBrush cardHover)
                cardHover.Color = ThemeTones.CardHover(dark);
            if (RootGrid.Resources["AppAccentOverlay10"] is SolidColorBrush accentSurface)
                accentSurface.Color = ThemeTones.AccentSurface(dark);
            if (RootGrid.Resources["AppDangerSurfaceBrush"] is SolidColorBrush dangerSurface)
                dangerSurface.Color = dark
                    ? Windows.UI.Color.FromArgb(0xFF, 0x3A, 0x23, 0x28)
                    : Windows.UI.Color.FromArgb(0xFF, 0xFC, 0xE8, 0xEA);
            if (RootGrid.Resources["AppSelectionEmptyBrush"] is SolidColorBrush emptySelection)
                emptySelection.Color = dark
                    ? Windows.UI.Color.FromArgb(0xFF, 0x45, 0x45, 0x45)
                    : Windows.UI.Color.FromArgb(0xFF, 0xD0, 0xD0, 0xD0);
            if (Application.Current.Resources["WinVoraSecondaryButtonBrush"] is SolidColorBrush secondaryButton)
                secondaryButton.Color = dark
                    ? Windows.UI.Color.FromArgb(0xFF, 0x33, 0x32, 0x39)
                    : Windows.UI.Color.FromArgb(0xFF, 0xE7, 0xE6, 0xEC);
            if (Application.Current.Resources["WinVoraToggleOffBrush"] is SolidColorBrush toggleOff)
                toggleOff.Color = dark
                    ? Windows.UI.Color.FromArgb(0xFF, 0x47, 0x46, 0x4D)
                    : Windows.UI.Color.FromArgb(0xFF, 0xD8, 0xD8, 0xD8);
            SetApplicationBrush("ToggleSwitchFillOff",
                dark ? Windows.UI.Color.FromArgb(0xFF, 0x47, 0x46, 0x4D) : Windows.UI.Color.FromArgb(0xFF, 0xD8, 0xD8, 0xD8));
            SetApplicationBrush("ToggleSwitchFillOffPointerOver",
                dark ? Windows.UI.Color.FromArgb(0xFF, 0x53, 0x52, 0x5A) : Windows.UI.Color.FromArgb(0xFF, 0xC8, 0xC8, 0xC8));
            SetApplicationBrush("ToggleSwitchFillOffPressed",
                dark ? Windows.UI.Color.FromArgb(0xFF, 0x3C, 0x3B, 0x42) : Windows.UI.Color.FromArgb(0xFF, 0xBC, 0xBC, 0xBC));
            SetApplicationBrush("AccentButtonBackgroundDisabled",
                dark ? Windows.UI.Color.FromArgb(0x59, 0x6C, 0x5C, 0xE7) : Windows.UI.Color.FromArgb(0xFF, 0xBF, 0xB8, 0xEC));
            SetApplicationBrush("AccentButtonForegroundDisabled",
                dark ? Windows.UI.Color.FromArgb(0xB0, 0xFF, 0xFF, 0xFF) : Windows.UI.Color.FromArgb(0xB0, 0x20, 0x1D, 0x2A));
            // Der dunkle Ton beim Überfahren verdeckte im Hellmodus die dunkle Schrift.
            if (MainCard.Resources.TryGetValue("ButtonBackgroundPointerOver", out var hoverValue) && hoverValue is SolidColorBrush hoverBrush)
                hoverBrush.Color = dark
                    ? Windows.UI.Color.FromArgb(0xFF, 0x3E, 0x3D, 0x45)
                    : Windows.UI.Color.FromArgb(0xFF, 0xDC, 0xDB, 0xE3);
            if (MainCard.Resources.TryGetValue("ButtonBackgroundPressed", out var pressedValue) && pressedValue is SolidColorBrush pressedBrush)
                pressedBrush.Color = dark
                    ? Windows.UI.Color.FromArgb(0xFF, 0x49, 0x48, 0x51)
                    : Windows.UI.Color.FromArgb(0xFF, 0xD0, 0xCE, 0xD8);
            if (MainCard.Resources.TryGetValue("ButtonBackgroundDisabled", out var disabledValue) && disabledValue is SolidColorBrush disabledBrush)
                disabledBrush.Color = dark
                    ? Windows.UI.Color.FromArgb(0xFF, 0x24, 0x23, 0x28)
                    : Windows.UI.Color.FromArgb(0xFF, 0xEC, 0xEB, 0xF0);

            RootGrid.RequestedTheme = dark ? ElementTheme.Dark : ElementTheme.Light;
            ApplyStartupOverlayTheme(dark);

            // Bereits geladene dynamische Statusfarben sofort an das neue
            // Farbschema anpassen, ohne eine erneute Systemprüfung abzuwarten.
            if (HealthSecurityText != null)
            {
                HealthSecurityText.Foreground = new SolidColorBrush(_securityHealthState switch
                {
                    SecurityHealthState.Active => GetHealthyStatusColor(),
                    SecurityHealthState.Problem => GetStatusColor("AppWarningBrush"),
                    _ => GetStatusColor("AppNeutralStatusBrush")
                });
                UpdateDashboardStatusSummary();
            }

            ApplyTitleBarColors(dark);
            if (_settingsWindow != null)
                ApplySecondaryWindowTitleBarColors(_settingsWindow, dark);
            if (_changelogWindow != null)
                ApplySecondaryWindowTitleBarColors(_changelogWindow, dark);
            ApplyGlass();

            if (persist)
            {
                _settings.Save();
            }
        }

        private static void SetApplicationBrush(string key, Windows.UI.Color color)
        {
            if (Application.Current.Resources.TryGetValue(key, out var resource) && resource is SolidColorBrush brush)
                brush.Color = color;
        }

        private void ApplyConfiguredColorScheme(bool persist = true)
        {
            bool dark = _settings.ColorScheme switch
            {
                "Dark" => true,
                "Light" => false,
                _ => Application.Current.RequestedTheme == ApplicationTheme.Dark
            };
            ApplyTheme(dark, persist: false);
            if (persist)
            {
                _settings.Save();
            }
        }

        // Ausgelagert aus dem Konstruktor, damit die Titelleisten-Farben beim
        // Umschalten des Hell-/Dunkel-Modus live mit angepasst werden können.
        private void ApplyTitleBarColors(bool dark)
        {
            var titleBar = this.AppWindow.TitleBar;
            var fg = dark ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Black;
            byte rgb = dark ? (byte)0xFF : (byte)0x00;

            titleBar.BackgroundColor = Microsoft.UI.Colors.Transparent;
            titleBar.InactiveBackgroundColor = Microsoft.UI.Colors.Transparent;
            titleBar.ButtonBackgroundColor = Microsoft.UI.Colors.Transparent;
            titleBar.ButtonInactiveBackgroundColor = Microsoft.UI.Colors.Transparent;
            titleBar.ButtonForegroundColor = fg;
            titleBar.ButtonInactiveForegroundColor = Microsoft.UI.ColorHelper.FromArgb(0x80, rgb, rgb, rgb);
            titleBar.ButtonHoverBackgroundColor = Microsoft.UI.ColorHelper.FromArgb(0x30, rgb, rgb, rgb);
            titleBar.ButtonHoverForegroundColor = fg;
            titleBar.ButtonPressedBackgroundColor = Microsoft.UI.ColorHelper.FromArgb(0x50, rgb, rgb, rgb);
            titleBar.ButtonPressedForegroundColor = fg;
        }

        // Setzt Mica, Glasstufe und Fensterhintergrund passend zu Einstellung,
        // Farbschema und Windows-Vorgaben. Gilt für alle Fenster und Dialoge.
        private void ApplyGlass()
        {
            bool mica = _settings.UseMica && Microsoft.UI.Composition.SystemBackdrops.MicaController.IsSupported();
            if (!mica) SystemBackdrop = null;
            else if (SystemBackdrop == null)
                SystemBackdrop = new MicaBackdrop { Kind = Microsoft.UI.Composition.SystemBackdrops.MicaKind.BaseAlt };

            GlassLevel level = GlassRules.Effective(GlassRules.FromIntensity(_settings.GlassIntensity),
                _uiSettings.AdvancedEffectsEnabled, _accessibilitySettings.HighContrast,
                Windows.System.Power.PowerManager.EnergySaverStatus == Windows.System.Power.EnergySaverStatus.On);
            GlassMaterial.Apply(level);

            byte rgb = _isDarkTheme ? (byte)0x00 : (byte)0xFF;
            if (RootGrid.Resources["AppRootBackgroundBrush"] is SolidColorBrush rootBrush)
                rootBrush.Color = Microsoft.UI.ColorHelper.FromArgb(GlassRules.RootAlpha(level, mica), rgb, rgb, rgb);
            AmbientBackground.Refresh(_isDarkTheme, level, visible: !_accessibilitySettings.HighContrast);
            SoftEdge.Refresh(level, _accessibilitySettings.HighContrast);
            TitleBarDivider.Visibility = level == GlassLevel.Off ? Visibility.Visible : Visibility.Collapsed;
        }

        // Der Inhalt beginnt unter der Kopfzeile und scrollt danach unter ihr durch.
        private const double HeaderOverlap = 22;

        private void PageHeader_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            double height = e.NewSize.Height;
            // Der Inhalt endet hinter der Kopfzeile, damit er nicht an ihren runden
            // Ecken oder über ihrer Oberkante hervorschaut.
            MainContentScrollViewer.Margin = new Thickness(0, HeaderOverlap, 0, 0);
            PageContentHost.Padding = new Thickness(0, height - HeaderOverlap + UiMetrics.SpaceLg, 0, UiMetrics.SpaceLg);
            HeaderScrollFade.Margin = new Thickness(0, Math.Max(0, height - HeaderScrollFade.Height / 2), 16, 0);
            Thickness margin = AppInfoBar.Margin;
            AppInfoBar.Margin = new Thickness(margin.Left, MainCard.Margin.Top + height + UiMetrics.SpaceSm, margin.Right, margin.Bottom);
        }

        // Beim ersten Scrollen gibt WinUI dem Suchfeld der Seite von selbst den Fokus,
        // und das Feld holt seine Schreibmarke zurück ins Bild. Die Seite sprang so
        // wieder nach oben. Das Feld darf sie nur bewegen, wenn es seit dem letzten
        // Scrollen angeklickt, per Tastatur erreicht oder beschrieben wurde.
        private bool _caretMayScroll;

        private void SetupCaretScrolling()
        {
            // Nur hier ist die Herkunft noch zu erkennen. Danach meldet WinUI auch den
            // selbst vergebenen Fokus als Klick.
            PageContentHost.GettingFocus += (_, args) => _caretMayScroll = args.FocusState != FocusState.Programmatic;
            PageContentHost.AddHandler(UIElement.PreviewKeyDownEvent, new KeyEventHandler((_, __) => _caretMayScroll = true), handledEventsToo: true);
            PageContentHost.AddHandler(UIElement.CharacterReceivedEvent,
                new Windows.Foundation.TypedEventHandler<UIElement, CharacterReceivedRoutedEventArgs>((_, __) => _caretMayScroll = true), handledEventsToo: true);
            MainContentScrollViewer.ViewChanging += (_, __) => _caretMayScroll = false;
        }

        // Mit der Tastatur erreichte Elemente dürfen nicht unter der Kopfzeile liegen.
        private void PageContentHost_BringIntoViewRequested(UIElement sender, BringIntoViewRequestedEventArgs args)
        {
            if (args.OriginalSource is TextBox && !_caretMayScroll)
            {
                args.Handled = true;
                return;
            }
            double covered = PageHeader.ActualHeight - HeaderOverlap + UiMetrics.SpaceSm;
            Rect target = args.TargetRect;
            args.TargetRect = new Rect(target.X, target.Y - covered, target.Width, target.Height + covered);
        }

        // Seitenweise blättern um den sichtbaren Teil, sonst gingen die Zeilen
        // unter der Kopfzeile verloren.
        private void MainContentScrollViewer_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
        {
            int direction = e.Key switch
            {
                Windows.System.VirtualKey.PageDown => 1,
                Windows.System.VirtualKey.PageUp => -1,
                _ => 0
            };
            if (direction == 0 || e.OriginalSource is TextBox or ListViewItem or ComboBox) return;
            double step = Math.Max(80, MainContentScrollViewer.ViewportHeight + HeaderOverlap - PageHeader.ActualHeight - UiMetrics.SpaceXl);
            MainContentScrollViewer.ChangeView(null, MainContentScrollViewer.VerticalOffset + direction * step, null, !FullMotion);
            e.Handled = true;
        }

        // Nur beim allerersten Aktivieren die Startseite laden,
        // nicht bei jedem Fokuswechsel (Alt-Tab etc.).
        // Zeigt beim allerersten Start eine einmalige Sprachauswahl. Wird nur
        // gezeigt, solange _settings.HasChosenLanguage noch false ist.
        private async Task ShowFirstRunLanguagePromptAsync()
        {
            var languageCombo = new ComboBox
            {
                Width = 220,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            PreventClosedComboBoxWheelChange(languageCombo);
            languageCombo.Items.Add(new ComboBoxItem { Content = "Deutsch", Tag = "de" });
            languageCombo.Items.Add(new ComboBoxItem { Content = "English", Tag = "en" });
            languageCombo.SelectedIndex = 0;

            var panel = new StackPanel { Spacing = 16 };
            panel.Children.Add(new TextBlock
            {
                Text = "In welcher Sprache soll WinVora angezeigt werden?\nIn which language should WinVora be displayed?",
                TextWrapping = TextWrapping.Wrap
            });
            panel.Children.Add(languageCombo);

            var dialog = new ContentDialog
            {
                Title = "Sprache wählen / Choose Language",
                Content = panel,
                PrimaryButtonText = "OK",
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = this.Content.XamlRoot
            };

            await dialog.ShowThemedAsync();

            var selectedTag = (languageCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "de";

            _settings.Language = selectedTag;
            _settings.HasChosenLanguage = true;
            _settings.Save();

            Localization.CurrentLanguage = _settings.Language;
            ApplyLanguage();
        }

        private async void MainWindow_Activated(object sender, WindowActivatedEventArgs e)
        {
            if (_initialized) return;
            _initialized = true;

            this.Activated -= MainWindow_Activated;

            await LoadInitialDataAsync();

            // Nach der Startoptimierung ist WinVora häufig schon nach gut einer
            // Sekunde fertig. Der Ladebildschirm bleibt mindestens drei Sekunden
            // sichtbar, damit Logo, Animation und Abschlusszustand nicht nur
            // kurz aufblitzen. Langsame Starts werden dadurch nicht verlängert.
            TimeSpan minimumStartupOverlayTime = TimeSpan.FromSeconds(3);
            TimeSpan remainingOverlayTime = minimumStartupOverlayTime - _startupOverlayLifetime.Elapsed;
            if (remainingOverlayTime > TimeSpan.Zero)
            {
                try
                {
                    await Task.Delay(remainingOverlayTime, _startupCancellation.Token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }

            // Responsive Umbauten während des verdeckten Startladens können
            // die Scroll-Ankerposition verschieben. Vor dem Einblenden immer
            // garantiert am echten Seitenanfang starten.
            RootGrid.UpdateLayout();
            MainContentScrollViewer.ChangeView(null, 0, null, disableAnimation: true);
            HideStartupOverlay();
            CompleteStartup();
            _ = LoadDeferredProgramDataAsync();
            _ = LoadWingetAtStartupInBackgroundAsync();

            // BUGFIX: ContentDialog.ShowThemedAsync() direkt beim allerersten
            // Activated-Event aufzurufen (bevor das Fenster überhaupt einmal
            // fertig gerendert wurde) blockiert auf manchen Systemen komplett -
            // der Bildschirm blieb schwarz mit Warte-Cursor, ohne Fehler im Log.
            // Jetzt läuft die Sprachauswahl erst, NACHDEM das Fenster normal
            // geladen und gezeichnet wurde.
            if (!_settings.HasChosenLanguage)
            {
                await ShowFirstRunLanguagePromptAsync();
                if (!_settings.IntroductionDone) await ShowIntroductionAsync();
            }

            ShowSelfUpdateNotice();
            ShowSettingsLoadNotice();

            // Läuft bewusst NICHT awaited hier - der Start soll dadurch nicht
            // verzögert werden. Läuft im Hintergrund und zeigt bei Erfolg nur
            // still den kleinen Badge am Einstellungen-Button an.
            _ = CheckForUpdateInBackgroundAsync();
        }

        // Stille Update-Prüfung im Hintergrund (kein Dialog, keine Störung) -
        // zeigt bei Erfolg nur den kleinen roten Badge am Einstellungen-Button.
        private async Task CheckForUpdateInBackgroundAsync()
        {
            try
            {
                var update = await UpdateService.CheckForUpdateAsync(
                    CurrentVersion,
                    _settings.UpdateChannel == "Beta",
                    _startupCancellation.Token);
                if (update != null)
                {
                    _pendingUpdateInfo = update;
                    UpdateAvailableBadge.Visibility = Visibility.Visible;
                    UpdateNavigationAccessibility();
                    Logger.Log($"Hintergrund-Update-Check: Version {update.Version} verfügbar.");
                }
            }
            catch (Exception ex)
            {
                // Bewusst nur geloggt, kein Fehlerdialog - das ist eine stille
                // Hintergrundprüfung, die den Nutzer nicht stören soll.
                Logger.LogError("CheckForUpdateInBackgroundAsync", ex);
            }
        }

        // BUGFIX: Der Ladebildschirm wurde vorher sofort wieder ausgeblendet,
        // ohne dass irgendetwas geladen wurde - man landete auf einer leeren
        // Übersicht ("--%"), die sich erst danach sichtbar aufgebaut hat.
        // Jetzt bleibt der Ladebildschirm sichtbar, bis Systeminfos und
        // Winget-Status wirklich fertig geladen sind.
        private async Task LoadInitialDataAsync()
        {
            // Nur den leichten CPU-Zähler vorbereiten. Die native Sensorbibliothek
            // wird erst einige Sekunden später beziehungsweise bei Bedarf geladen.
            _ = Task.Run(HardwareTelemetryService.WarmUp);

            StartupStatusText.Text = Localization.CurrentLanguage == "en" ? "Preparing interface..." : "Oberfläche wird vorbereitet...";
            StartupProgressBar.Value = 1;
            StartupProgressText.Text = Localization.CurrentLanguage == "en" ? "Step 1 of 2" : "Schritt 1 von 2";
            StartLiveUsageTimer();

            // Letzte bekannte Werte sofort einsetzen. Die frische Abfrage
            // ersetzt sie anschließend im Hintergrund. Dadurch startet das
            // Dashboard auch offline nicht mehr mit leeren Platzhaltern.
            if (StartupSnapshotCache.TryLoad(out var cachedStartupSnapshot, out var cacheTimeUtc))
            {
                _cachedSnapshot = cachedStartupSnapshot;
                ApplySnapshot(cachedStartupSnapshot);
                Logger.Log($"Startcache angewendet (Stand {cacheTimeUtc.ToLocalTime():G}).");
            }

            // Konfigurierte Startseite anzeigen (Standard: Übersicht).
            switch (_settings.StartupPage)
            {
                case "System":
                    TrySetPage("System");
                    break;

                case "Updates":
                    TrySetPage("Updates");
                    break;

                case "Storage":
                    TrySetPage("Storage");
                    break;

                default:
                    TrySetPage("Übersicht");
                    break;
            }
            StartupStatusText.Text = Localization.CurrentLanguage == "en" ? "Interface ready" : "Oberfläche bereit";
            StartupProgressBar.Value = 2;
            StartupProgressText.Text = Localization.CurrentLanguage == "en" ? "Step 2 of 2" : "Schritt 2 von 2";

            // Ab hier ist der sichtbare Start wirklich abgeschlossen. Frische
            // Systemwerte werden bewusst als getrennte Hintergrundarbeit geladen.
            _initialBackgroundRefresh = LoadDeferredStartupDataAsync();
            _ = ObserveBackgroundTaskAsync(_initialBackgroundRefresh, "Startdaten im Hintergrund laden");
        }

        private async Task LoadDeferredStartupDataAsync()
        {
            var timer = Stopwatch.StartNew();
            var cancellationToken = _startupCancellation.Token;

            async Task LoadSystemAsync()
            {
                try
                {
                    var dashboardSnapshot = await StartupPerformanceTracker.MeasureAsync(
                        "Dashboard-Systeminformationen",
                        () => SystemInfoProvider.GetDashboardSnapshotAsync(cancellationToken));
                    // Falls der Nutzer während dieser kurzen Hintergrundphase
                    // bereits die Systeminfo geöffnet hat, darf der kleine
                    // Dashboard-Snapshot den inzwischen vollständigen Stand
                    // nicht wieder überschreiben.
                    if (!_fullSystemSnapshotLoaded)
                    {
                        _cachedSnapshot = dashboardSnapshot;
                        ApplySnapshot(dashboardSnapshot);
                    }
                }
                catch (Exception ex) { Logger.LogError("Startladen Systeminformationen", ex); }
            }

            var securityTask = SystemInfoProvider.GetFastSecurityStatusAsync(cancellationToken);
            var systemTask = LoadSystemAsync();
            Task storageTask = _currentPageKey == "Storage" ? LoadStorage() : Task.CompletedTask;

            async Task FinishSystemStageAsync()
            {
                (string Antivirus, string Firewall)? fastSecurity = null;
                try
                {
                    fastSecurity = await securityTask;
                    cancellationToken.ThrowIfCancellationRequested();
                }
                catch (OperationCanceledException) { return; }
                catch (Exception ex) { Logger.LogError("Schnelle Sicherheitsprüfung", ex); }

                await systemTask;

                // GetFullSnapshotAsync lädt die langsamen Sicherheitsdetails
                // bewusst noch nicht. Deshalb den schnellen Status erst nach
                // dem übrigen Snapshot anwenden, damit leere Detailwerte ihn
                // nicht wieder mit „Nicht prüfbar“ überschreiben.
                if (fastSecurity is { } security)
                {
                    if (_cachedSnapshot != null)
                    {
                        _cachedSnapshot.DefenderStatus = security.Antivirus;
                        _cachedSnapshot.FirewallStatus = security.Firewall;
                    }
                    ApplyDashboardSecurityStatus(security.Antivirus, security.Firewall);
                    Logger.Log($"Sicherheitsstatus: Virenschutz={security.Antivirus}, Firewall={security.Firewall}");
                }
                if (_cachedSnapshot != null)
                {
                    var snapshotForCache = _cachedSnapshot.Clone();
                    _ = Task.Run(() => StartupSnapshotCache.Save(snapshotForCache));
                }
            }

            await FinishSystemStageAsync();
            if (cancellationToken.IsCancellationRequested) return;

            await storageTask;
            if (cancellationToken.IsCancellationRequested) return;

            await StartupPerformanceTracker.MeasureAsync("Dashboard", PopulateDashboardWidgetsAsync);
            _ = ObserveBackgroundTaskAsync(RefreshDriveWarningAsync(), "Laufwerkszustand prüfen");
            Logger.Log($"Alle Startdaten geladen: {timer.ElapsedMilliseconds} ms.");
        }

        private static async Task ObserveBackgroundTaskAsync(Task task, string context)
        {
            try { await task.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Logger.LogError(context, ex); }
        }

        private void HideStartupOverlay()
        {
            // Das Hauptfenster unter dem noch vollständig sichtbaren Overlay auf
            // seine endgültige Größe bringen. So erscheint niemals kurz der
            // Hauptinhalt in der kleinen Startfenstergröße.
            if (_postStartupWindowRect is { } targetRect)
            {
                AppWindow.MoveAndResize(targetRect);
                _postStartupWindowRect = null;
            }

            var animation = new Microsoft.UI.Xaml.Media.Animation.DoubleAnimation
            {
                From = 1,
                To = 0,
                Duration = TimeSpan.FromMilliseconds(UiMetrics.MotionDurationMs)
            };

            var storyboard = new Microsoft.UI.Xaml.Media.Animation.Storyboard();
            Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTarget(animation, StartupOverlay);
            Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTargetProperty(animation, "Opacity");
            storyboard.Children.Add(animation);

            storyboard.Completed += (_, __) =>
            {
                _startupHexStoryboard?.Stop();
                _startupHexStoryboard = null;

                if (AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
                {
                    presenter.IsResizable = true;
                    presenter.IsMaximizable = true;
                }

                DispatcherQueue.TryEnqueue(() =>
                {
                    StartupOverlay.Visibility = Visibility.Collapsed;
                    StartupGlassBandsHost.Children.Clear();
                });
            };
            storyboard.Begin();
            if (FullMotion && _currentPageKey == "Übersicht") RunUpDashboardValues();
        }

        // Schiebt die Glas-Markierung in der Seitenleiste zur aktiven Seite.
        private void UpdateActiveNavHighlight(string title)
        {
            string selected = Localization.T("Nav.Selected");

            var navButtons = new (Button Button, string Page)[]
            {
                (NavOverviewButton, "Übersicht"),
                (NavSystemButton, "System"),
                (NavUpdatesButton, "Updates"),
                (NavCleanerButton, "Storage"),
                (NavUninstallButton, "Uninstall"),
                (NavChangesButton, "Changes"),
                (NavPerformanceButton, "Performance"),
                (NavProcessesButton, "Processes"),
                (NavHistoryButton, "History"),
                (NavAutostartButton, "Autostart"),
            };

            foreach (var (button, page) in navButtons)
            {
                bool active = page == title;
                if (active) _navPill.MoveTo(button, animate: FullMotion);
                AutomationProperties.SetItemStatus(button, active ? selected : "");
            }
        }

        // Übersetzt den internen Routing-Namen (bleibt aus Kompatibilitätsgründen
        // z.B. in AppSettings/StartupPage unverändert) in den sauberen, mit der
        // Sidebar konsistenten Anzeigetitel für die große Kopfzeile.
        private static string GetPageDisplayTitle(string internalKey) => internalKey switch
        {
            "Übersicht" => Localization.T("PageTitle.Dashboard"),
            "System" => Localization.T("PageTitle.System"),
            "Updates" => Localization.T("PageTitle.Updates"),
            "Storage" => Localization.T("PageTitle.Storage"),
            "Uninstall" => Localization.T("PageTitle.Uninstall"),
            "History" => Localization.CurrentLanguage == "en" ? "History" : "Verlauf",
            "Autostart" => "Autostart",
            "Changes" => Localization.CurrentLanguage == "en" ? "Changes" : "Veränderungen",
            "Performance" => Localization.T("PageTitle.Performance"),
            "Processes" => Localization.T("PageTitle.Processes"),
            _ => internalKey
        };

        // Kurzer Untertitel für Seiten, die sonst eine leere Zeile zeigen.
        private static string GetPageHint(string? internalKey) => internalKey switch
        {
            "Übersicht" => Localization.T("PageHint.Dashboard"),
            "Changes" => Localization.T("PageHint.Changes"),
            "Performance" => Localization.T("PageHint.Performance"),
            "Processes" => Localization.T("PageHint.Processes"),
            "Autostart" => Localization.T("Autostart.Intro"),
            _ => ""
        };

        private bool TrySetPage(string title)
        {
            if (_isUpdatingWinget && title != "Updates")
            {
                ShowInfo(Localization.T("Notification.UpdateBlocksNavigation"), InfoBarSeverity.Warning);
                return false;
            }
            if (!string.IsNullOrWhiteSpace(_currentPageKey))
                _pageScrollOffsets[_currentPageKey] = MainContentScrollViewer.VerticalOffset;
            _currentPageKey = title;
            if (title != "Performance")
                _performanceAnalysisCancellation?.Cancel();
            if (title != "Processes")
                StopProcessAnalysis();
            PageTitle.Text = GetPageDisplayTitle(title);
            PageSubtitle.Text = GetPageHint(title);
            ApplyHeaderDensity();

            // Eine gescrollte Seite würde beim Ausblenden an den neuen Ort springen.
            bool softLeave = FullMotion && MainContentScrollViewer.VerticalOffset < 1;
            foreach (UIElement page in PageContentHost.Children) Motion.SetLeaving(page, softLeave);

            OverviewPanel.Visibility = title == "Übersicht" ? Visibility.Visible : Visibility.Collapsed;
            SystemPanel.Visibility = title == "System" ? Visibility.Visible : Visibility.Collapsed;
            ContentArea.Visibility = title == "Updates" ? Visibility.Visible : Visibility.Collapsed;
            StoragePanel.Visibility = title == "Storage" ? Visibility.Visible : Visibility.Collapsed;
            UninstallPanel.Visibility = title == "Uninstall" ? Visibility.Visible : Visibility.Collapsed;
            HistoryPanel.Visibility = title == "History" ? Visibility.Visible : Visibility.Collapsed;
            AutostartPanel.Visibility = title == "Autostart" ? Visibility.Visible : Visibility.Collapsed;
            ChangesPanel.Visibility = title == "Changes" ? Visibility.Visible : Visibility.Collapsed;
            PerformancePanel.Visibility = title == "Performance" ? Visibility.Visible : Visibility.Collapsed;
            ProcessesPanel.Visibility = title == "Processes" ? Visibility.Visible : Visibility.Collapsed;

            UpdateActiveNavHighlight(title);

            AppsActionBar.Visibility = title == "Updates" ? Visibility.Visible : Visibility.Collapsed;
            DashboardCustomizeHeaderButton.Visibility = title == "Übersicht" ? Visibility.Visible : Visibility.Collapsed;
            SystemActionBar.Visibility = title == "System" ? Visibility.Visible : Visibility.Collapsed;
            StorageActionBar.Visibility = title == "Storage" ? Visibility.Visible : Visibility.Collapsed;
            UninstallActionBar.Visibility = title == "Uninstall" ? Visibility.Visible : Visibility.Collapsed;
            UpdateProgressPanel.Visibility = Visibility.Collapsed;
            StorageProgressPanel.Visibility = Visibility.Collapsed;
            UninstallStatusPanel.Visibility = Visibility.Collapsed;

            ContentArea.Children.Clear();
            StoragePanel.Children.Clear();
            UninstallPanel.Children.Clear();
            if (title != "Uninstall")
            {
                _uninstallIconCards.Clear();
                _loadedUninstallIcons.Clear();
            }

            if (title != "System" && title != "Übersicht")
                _liveUsageTimer?.Stop();

            ShowPage(title switch
            {
                "Übersicht" => OverviewPanel,
                "System" => SystemPanel,
                "Updates" => ContentArea,
                "Storage" => StoragePanel,
                "Uninstall" => UninstallPanel,
                "History" => HistoryPanel,
                "Autostart" => AutostartPanel,
                "Changes" => ChangesPanel,
                "Performance" => PerformancePanel,
                "Processes" => ProcessesPanel,
                _ => null
            });

            double targetOffset = _pageScrollOffsets.TryGetValue(title, out double savedOffset) ? savedOffset : 0;
            DispatcherQueue.TryEnqueue(() =>
            {
                MainContentScrollViewer.ChangeView(null, targetOffset, null, disableAnimation: true);
                switch (title)
                {
                    case "Updates": WingetSearchBox.Focus(FocusState.Programmatic); break;
                    case "Uninstall": UninstallSearchBox.Focus(FocusState.Programmatic); break;
                    case "System": RefreshSystemInfoButton.Focus(FocusState.Programmatic); break;
                    case "Storage": StorageSelectAllButton.Focus(FocusState.Programmatic); break;
                    case "History": HistoryAllButton.Focus(FocusState.Programmatic); break;
                }
            });
            return true;
        }

        // Die neue Seite kommt weich und mit leichtem Versatz ins Bild.
        private void ShowPage(UIElement? page)
        {
            if (page == null || !FullMotion) return;
            Motion.EnterPage(page);
            if (ReferenceEquals(page, OverviewPanel)) RunUpDashboardValues();
        }

        private void RunUpDashboardValues()
        {
            foreach (var value in new[] { HealthCpuText, HealthRamText, HealthGpuText }) Motion.CountUp(value);
            Motion.FillUp(DashDiskBar);
        }

        // ================= DIALOGE =================

        private const string AutoStartRegistryKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AutoStartValueName = "WinVora";

        private void ApplyAutoStart(bool enable)
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(AutoStartRegistryKey, writable: true);
                if (key == null) return;

                if (enable)
                {
                    var exePath = Process.GetCurrentProcess().MainModule?.FileName;
                    if (!string.IsNullOrEmpty(exePath))
                    {
                        key.SetValue(AutoStartValueName,
                            TrayLaunch.BuildRunCommand(exePath, _settings.AutoStartMinimized));
                        // Eine frühere Deaktivierung im Task-Manager würde den Schalter sonst wirkungslos machen.
                        AutostartService.ClearWindowsApproval(AutoStartValueName);
                    }
                }
                else
                {
                    key.DeleteValue(AutoStartValueName, throwOnMissingValue: false);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("ApplyAutoStart", ex);
            }
        }

        private async Task<bool> ConfirmResetAsync(XamlRoot? dialogRoot = null)
        {
            var dialog = new ContentDialog
            {
                Title = Localization.T("Dialog.Reset.Title"),
                Content = Localization.T("Dialog.Reset.Message"),
                PrimaryButtonText = Localization.T("Dialog.Reset.Action"),
                CloseButtonText = Localization.T("Common.Cancel"),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = dialogRoot ?? this.Content.XamlRoot
            };

            var result = await dialog.ShowThemedAsync();
            return result == ContentDialogResult.Primary;
        }

        private async Task<bool> ConfirmAsync(string title, string message, string? primaryButtonText = null, bool respectDeleteConfirmationSetting = true, XamlRoot? dialogRoot = null)
        {
            if (respectDeleteConfirmationSetting && !_settings.ShowDeleteConfirmations) return true;

            var dialog = new ContentDialog
            {
                Title = title,
                Content = message,
                PrimaryButtonText = primaryButtonText ?? (Localization.CurrentLanguage == "en" ? "Delete" : "Löschen"),
                CloseButtonText = Localization.T("Common.Cancel"),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = dialogRoot ?? this.Content.XamlRoot
            };

            var result = await dialog.ShowThemedAsync();
            return result == ContentDialogResult.Primary;
        }

        private void History_Click(object sender, RoutedEventArgs e)
        {
            if (!TrySetPage("History")) return;
            RenderHistoryPage();
        }

        private void HistoryChip_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string filter)
            {
                _historyFilter = filter;
                RenderHistoryPage();
            }
        }

        // Sagt nach dem Neustart, ob das eigene Update angekommen ist.
        private void ShowSelfUpdateNotice()
        {
            var (outcome, update) = SelfUpdateTracker.Default.Resolve(CurrentVersion);
            if (outcome == SelfUpdateOutcome.Installed)
            {
                Logger.Log($"WinVora-Update abgeschlossen: {update!.FromVersion} -> {CurrentVersion}.");
                ShowInfo(Localization.F("SelfUpdate.Installed", CurrentVersion), InfoBarSeverity.Success);
            }
            else if (outcome == SelfUpdateOutcome.Failed)
            {
                Logger.Log($"WinVora-Update auf {update!.TargetVersion} nicht abgeschlossen, installiert ist {CurrentVersion}. " +
                    $"Installer-Protokoll: {SelfUpdateTracker.InstallerLogPath}");
                ShowInfo(Localization.F("SelfUpdate.Failed", update.TargetVersion, CurrentVersion), InfoBarSeverity.Warning);
            }
        }

        private void ShowSettingsLoadNotice()
        {
            string? message = AppSettings.LoadOutcome switch
            {
                SettingsLoadOutcome.Restored => Localization.T("SettingsFile.Restored"),
                SettingsLoadOutcome.Defaults => Localization.T("SettingsFile.Defaults"),
                SettingsLoadOutcome.Unavailable => Localization.T("SettingsFile.Unavailable"),
                _ => null
            };
            if (message != null) ShowInfo(message, InfoBarSeverity.Warning);
        }

        private void ShowInfo(string message, InfoBarSeverity severity = InfoBarSeverity.Informational)
        {
            _infoBarDismissCancellation?.Cancel();
            _infoBarDismissCancellation?.Dispose();
            _infoBarDismissCancellation = null;

            AppInfoBar.Message = message;
            AppInfoBar.Content = null;
            AppInfoBar.ActionButton = null;
            AppInfoBar.Severity = severity;
            AppInfoBar.IsOpen = true;

            // Abschluss- und Erfolgshinweise verschwinden von selbst. Warnungen
            // und Fehler bleiben offen, bis sie bewusst geschlossen werden.
            if (severity is InfoBarSeverity.Informational or InfoBarSeverity.Success)
            {
                _infoBarDismissCancellation = new CancellationTokenSource();
                var progress = new ProgressBar
                {
                    Minimum = 0,
                    Maximum = 100,
                    Value = 100,
                    Height = 3
                };
                var content = new StackPanel { Spacing = 5 };
                content.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
                content.Children.Add(progress);
                AppInfoBar.Message = "";
                AppInfoBar.Content = content;
                _ = AnimateUndoProgressAsync(progress, _infoBarDismissCancellation.Token);
                _ = DismissInfoBarAfterDelayAsync(_infoBarDismissCancellation.Token);
            }

        }

        private void ShowUndoInfo(string message, Action undo)
        {
            ShowInfo(message, InfoBarSeverity.Informational);
            var progress = new ProgressBar
            {
                Minimum = 0,
                Maximum = 100,
                Value = 100,
                Height = 3
            };
            var content = new StackPanel { Spacing = 5 };
            content.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
            content.Children.Add(progress);
            AppInfoBar.Message = "";
            AppInfoBar.Content = content;
            var undoButton = new Button
            {
                Content = Localization.CurrentLanguage == "en" ? "Undo" : "Rückgängig",
                Padding = new Thickness(10, 5, 10, 5)
            };
            undoButton.Click += (_, __) =>
            {
                undo();
                AppInfoBar.IsOpen = false;
                AppInfoBar.ActionButton = null;
            };
            AppInfoBar.ActionButton = undoButton;
            if (_infoBarDismissCancellation != null)
                _ = AnimateUndoProgressAsync(progress, _infoBarDismissCancellation.Token);
        }

        private static async Task AnimateUndoProgressAsync(
            ProgressBar progress,
            CancellationToken cancellationToken)
        {
            try
            {
                const int steps = 100;
                for (int step = steps; step >= 0; step--)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    progress.Value = step;
                    await Task.Delay(100, cancellationToken);
                }
            }
            catch (OperationCanceledException) { }
        }

        private async Task DismissInfoBarAfterDelayAsync(CancellationToken cancellationToken)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(10), cancellationToken);
                if (!cancellationToken.IsCancellationRequested)
                    AppInfoBar.IsOpen = false;
            }
            catch (OperationCanceledException)
            {
                // Ein neuer Hinweis ersetzt den vorherigen Timer.
            }
        }

        private void ApplyResponsiveLayout(Size windowSize)
        {
            _compactHeightState = _compactHeightState switch
            {
                null => windowSize.Height < 760,
                true when windowSize.Height > 790 => false,
                false when windowSize.Height < 730 => true,
                _ => _compactHeightState
            };
            bool compact = _compactHeightState == true;
            foreach (var button in new[]
            {
                NavSearchButton, NavOverviewButton, NavSystemButton, NavUpdatesButton, NavCleanerButton, NavUninstallButton,
                NavChangesButton, NavPerformanceButton, NavProcessesButton, NavAutostartButton, NavHistoryButton,
                NavSettingsButton, NavChangelogButton, NavContactButton, NavKofiButton
            })
            {
                // Die Symbolleiste hat zwei Zeilen mehr (Kontakt und Ko-fi untereinander).
                button.MinHeight = !compact ? 38 : windowSize.Width < 1180 ? 31 : 34;
            }

            _narrowLayoutState = _narrowLayoutState switch
            {
                // Die Aktionsleiste benötigt zusammen mit der breiten Sidebar
                // deutlich mehr Platz als der reine Inhaltsbereich vermuten lässt.
                // Deshalb früher in die zweite Kopfzeile umbrechen.
                null => windowSize.Width < 1450,
                true when windowSize.Width > 1490 => false,
                false when windowSize.Width < 1410 => true,
                _ => _narrowLayoutState
            };
            bool narrow = _narrowLayoutState == true;
            bool veryNarrow = windowSize.Width < 820;
            PageTitle.Text = GetPageDisplayTitle(_currentPageKey);
            ApplyHeaderDensity();
            WingetSearchBox.Width = veryNarrow ? 140 : narrow ? 200 : 280;
            UninstallSearchBox.Width = veryNarrow ? 140 : narrow ? 200 : 280;
            UpdateChannelButton.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
            WingetSelectAllText.Visibility = veryNarrow ? Visibility.Collapsed : Visibility.Visible;
            WingetSelectAllButton.MinWidth = veryNarrow ? 42 : 164;
            UninstallExportButton.Visibility = veryNarrow ? Visibility.Collapsed : Visibility.Visible;
            SysCpuUsageBar.Width = veryNarrow ? 100 : narrow ? 170 : 260;
            SysRamUsageBar.Width = veryNarrow ? 100 : narrow ? 170 : 260;
            WingetSelectAllButton.Padding = new Thickness(narrow ? 12 : 16, 7, narrow ? 12 : 16, 7);
            StartUpdateButton.Padding = new Thickness(narrow ? 14 : 16, 7, narrow ? 14 : 16, 7);
            DashboardCustomizeHeaderButton.Content = narrow
                ? (Localization.CurrentLanguage == "en" ? "Customize" : "Anpassen")
                : (Localization.CurrentLanguage == "en" ? "Customize dashboard" : "Dashboard anpassen");
            ToolTipService.SetToolTip(DashboardCustomizeHeaderButton,
                Localization.CurrentLanguage == "en" ? "Customize dashboard" : "Dashboard anpassen");
            DashboardCustomizeHeaderButton.Width = double.NaN;

            // Die Dashboard-Anpassung gehört direkt in die Titelzeile. Eine
            // eigene zweite Zeile mit nur einem Zahnrad wirkte wie ein
            // losgelöstes Bedienelement.
            Grid.SetRow(DashboardCustomizeHeaderButton, 0);
            Grid.SetColumn(DashboardCustomizeHeaderButton, 1);
            Grid.SetColumnSpan(DashboardCustomizeHeaderButton, 1);
            DashboardCustomizeHeaderButton.HorizontalAlignment = HorizontalAlignment.Right;

            foreach (FrameworkElement bar in new FrameworkElement[] { AppsActionBar, SystemActionBar, StorageActionBar, UninstallActionBar })
            {
                Grid.SetRow(bar, narrow ? 1 : 0);
                bar.Margin = new Thickness(0, narrow ? 10 : 0, 0, 0);
                Grid.SetColumn(bar, narrow ? 0 : 1);
                Grid.SetColumnSpan(bar, narrow ? 2 : 1);
                bar.HorizontalAlignment = narrow ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            }

            // Nur anhand der logischen Breite umschalten. Die Fensterhöhe und
            // hohe Windows-Skalierung ließen die Sidebar sonst selbst bei einem
            // sichtbar großen Fenster irrtümlich in den Symbolmodus springen.
            // Schon früher auf die Symbolleiste wechseln: Bei 940 logischen
            // Pixeln war zwar die Navigation noch lesbar, für die fünf
            // Dashboard-Karten blieb jedoch zu wenig Platz. Das führte zu
            // abgeschnittenen Werten und Überschriften.
            bool iconOnly = windowSize.Width < 1180;
            SidebarColumn.Width = new GridLength(iconOnly ? 88 : 280);
            SidebarCard.Padding = new Thickness(iconOnly ? 10 : 12);
            // Im schmalen Symbolmodus würde die überlagernde WinUI-Scrollbar
            // direkt über den Navigationsicons liegen. Scrollen per Mausrad,
            // Touch und Tastatur bleibt auch ohne sichtbare Leiste möglich.
            SidebarNavigationScrollViewer.VerticalScrollBarVisibility = iconOnly
                ? ScrollBarVisibility.Hidden
                : ScrollBarVisibility.Auto;
            DispatcherQueue.TryEnqueue(UpdateSidebarScrollHints);
            foreach (var label in new[]
            {
                LblNavDashboard, LblNavSystem, LblNavUpdates, LblNavFiles, LblNavUninstall,
                LblNavChanges, LblNavPerformance, LblNavProcesses, LblNavAutostart, LblNavHistory, LblNavSettings
            })
                label.Visibility = iconOnly ? Visibility.Collapsed : Visibility.Visible;

            NavChangelogContent.Visibility = iconOnly ? Visibility.Collapsed : Visibility.Visible;
            NavBetaBadge.Visibility = IsBetaBuild ? Visibility.Visible : Visibility.Collapsed;
            LblNavSearch.Visibility = iconOnly ? Visibility.Collapsed : Visibility.Visible;
            LblNavSearchShortcut.Visibility = iconOnly ? Visibility.Collapsed : Visibility.Visible;
            // Bei wenig Platz trennen Linien die Gruppen statt Überschriften.
            bool showGroupTitles = !iconOnly && !compact;
            LblNavGroupPrograms.Visibility = LblNavGroupPc.Visibility = showGroupTitles ? Visibility.Visible : Visibility.Collapsed;
            NavGroupProgramsDivider.Visibility = NavGroupPcDivider.Visibility = showGroupTitles ? Visibility.Collapsed : Visibility.Visible;
            UpdateAvailableBadge.VerticalAlignment = iconOnly ? VerticalAlignment.Top : VerticalAlignment.Center;
            UpdateAvailableBadge.Margin = iconOnly ? new Thickness(0) : new Thickness(0, 0, 10, 0);
            LblNavContact.Visibility = LblNavKofi.Visibility = iconOnly ? Visibility.Collapsed : Visibility.Visible;
            // Im Symbolmodus stehen Kontakt und Ko-fi wie alle Einträge untereinander.
            Grid.SetRow(NavKofiButton, iconOnly ? 1 : 0);
            Grid.SetColumn(NavKofiButton, iconOnly ? 0 : 1);
            foreach (var button in new[] { NavContactButton, NavKofiButton })
                Grid.SetColumnSpan(button, iconOnly ? 2 : 1);
            foreach (var button in new[] { NavContactButton, NavKofiButton })
            {
                button.HorizontalContentAlignment = iconOnly ? HorizontalAlignment.Center : HorizontalAlignment.Left;
                button.Padding = iconOnly ? new Thickness(0, 0, 3, 0) : new Thickness(11, 0, 8, 0);
            }
            ToolTipService.SetToolTip(NavContactButton, iconOnly ? LblNavContact.Text : null);
            ToolTipService.SetToolTip(NavKofiButton, iconOnly ? LblNavKofi.Text : null);

            foreach (var button in new[]
            {
                NavOverviewButton, NavSystemButton, NavUpdatesButton, NavCleanerButton, NavUninstallButton,
                NavChangesButton, NavPerformanceButton, NavProcessesButton, NavAutostartButton, NavHistoryButton, NavSettingsButton, NavChangelogButton
            })
            {
                button.HorizontalContentAlignment = iconOnly
                    ? HorizontalAlignment.Center
                    : HorizontalAlignment.Left;
                // Rechts drei Pixel mehr gleichen den festen Rand links aus.
                button.Padding = iconOnly ? new Thickness(0, 0, 3, 0) : new Thickness(11, 0, 8, 0);
            }
            NavSearchButton.HorizontalContentAlignment = iconOnly ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
            NavSearchButton.Padding = iconOnly ? new Thickness(0, 0, 3, 0) : new Thickness(11, 0, 10, 0);
            // Die Abstände der leeren Textspalten schöben das Symbol aus der Mitte.
            NavSearchContent.ColumnSpacing = iconOnly ? 0 : 12;

            // Im schmalen Fenster steht die Verlaufssuche über den Datumsfeldern.
            bool stackHistoryFilters = windowSize.Width < 1100;
            Grid.SetRow(HistoryActionsPanel, stackHistoryFilters ? 1 : 0);
            Grid.SetColumn(HistoryActionsPanel, stackHistoryFilters ? 0 : 1);
            HistoryToolbarGrid.RowSpacing = stackHistoryFilters ? 10 : 0;
            Grid.SetColumnSpan(HistorySearchBox, stackHistoryFilters ? 3 : 1);
            foreach (var picker in new[] { HistoryFromDatePicker, HistoryToDatePicker })
                Grid.SetRow(picker, stackHistoryFilters ? 1 : 0);
            Grid.SetColumn(HistoryFromDatePicker, stackHistoryFilters ? 0 : 1);
            Grid.SetColumn(HistoryToDatePicker, stackHistoryFilters ? 1 : 2);
            HistoryFilterGrid.RowSpacing = stackHistoryFilters ? 10 : 0;
            HistoryFilterGrid.ColumnDefinitions[0].Width = stackHistoryFilters
                ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
            HistoryFilterGrid.ColumnDefinitions[2].Width = stackHistoryFilters
                ? new GridLength(1, GridUnitType.Star) : GridLength.Auto;

            var dashboardCardPadding = new Thickness(narrow ? 14 : 24);
            foreach (var card in new[] { StatCardUpdates, StatCardCpu, StatCardRam, StatCardGpu, StatCardSecurity, DashCardDisk })
                card.Padding = dashboardCardPadding;
            HealthCpuText.FontSize = narrow ? 30 : 36;
            HealthRamText.FontSize = narrow ? 30 : 36;
            HealthGpuText.FontSize = narrow ? 30 : 36;
            HealthUpdatesText.FontSize = narrow ? 22 : 24;
            HealthSecurityText.FontSize = narrow ? 22 : 24;

            ToolTipService.SetToolTip(NavOverviewButton, iconOnly ? LblNavDashboard.Text : null);
            ToolTipService.SetToolTip(NavSystemButton, iconOnly ? LblNavSystem.Text : null);
            ToolTipService.SetToolTip(NavUpdatesButton, iconOnly ? LblNavUpdates.Text : null);
            ToolTipService.SetToolTip(NavCleanerButton, iconOnly ? LblNavFiles.Text : null);
            ToolTipService.SetToolTip(NavUninstallButton, iconOnly ? LblNavUninstall.Text : null);
            ToolTipService.SetToolTip(NavChangesButton, iconOnly ? LblNavChanges.Text : null);
            ToolTipService.SetToolTip(NavPerformanceButton, iconOnly ? LblNavPerformance.Text : null);
            ToolTipService.SetToolTip(NavProcessesButton, iconOnly ? LblNavProcesses.Text : null);
            ToolTipService.SetToolTip(NavAutostartButton, iconOnly ? LblNavAutostart.Text : null);
            ToolTipService.SetToolTip(NavHistoryButton, iconOnly ? LblNavHistory.Text : null);
            ToolTipService.SetToolTip(NavSettingsButton, iconOnly ? LblNavSettings.Text : null);
            ToolTipService.SetToolTip(NavSearchButton, iconOnly ? $"{LblNavSearch.Text} ({LblNavSearchShortcut.Text})" : null);
            ToolTipService.SetToolTip(NavChangelogButton, iconOnly ? $"{NavVersionText.Text}\n{LblNavChangelogHint.Text}" : null);
            ApplyDashboardCustomizationLayout();
        }

        // Seiten ohne Werkzeuge in der Kopfzeile kommen mit einer niedrigeren aus.
        private void ApplyHeaderDensity()
        {
            bool veryNarrow = RootGrid.ActualWidth < 820;
            bool roomy = _currentPageKey is "Übersicht" or "Updates" or "System" or "Storage" or "Uninstall";
            PageHeader.Padding = veryNarrow ? new Thickness(18, 10, 14, 12)
                : roomy ? new Thickness(22, 12, 18, 14) : new Thickness(22, 9, 18, 11);
            PageTitle.FontSize = veryNarrow ? 24 : roomy ? 28 : 24;
            PageHeaderText.Spacing = roomy ? 2 : 0;
        }

        // Die Einträge bestehen aus Symbol und Text. Ohne eigenen Namen blieben
        // sie für die Sprachausgabe stumm, im Symbolmodus erst recht.
        private void UpdateNavigationAccessibility()
        {
            foreach (var (button, label) in new[]
            {
                (NavOverviewButton, LblNavDashboard), (NavUpdatesButton, LblNavUpdates), (NavUninstallButton, LblNavUninstall),
                (NavAutostartButton, LblNavAutostart), (NavSystemButton, LblNavSystem), (NavPerformanceButton, LblNavPerformance),
                (NavProcessesButton, LblNavProcesses), (NavCleanerButton, LblNavFiles), (NavChangesButton, LblNavChanges),
                (NavHistoryButton, LblNavHistory), (NavContactButton, LblNavContact)
            })
                AutomationProperties.SetName(button, label.Text);
            AutomationProperties.SetName(NavKofiButton, Localization.T("Nav.Kofi"));
            AutomationProperties.SetName(NavSearchButton, $"{LblNavSearch.Text}, {LblNavSearchShortcut.Text}");
            AutomationProperties.SetName(NavChangelogButton, $"{NavVersionText.Text}, {LblNavChangelogHint.Text}");
            AutomationProperties.SetName(NavSettingsButton, UpdateAvailableBadge.Visibility == Visibility.Visible
                ? Localization.F("Nav.UpdateAvailable", LblNavSettings.Text)
                : LblNavSettings.Text);
        }

        private void SetSectionHeader(Expander expander, string glyph, string title)
        {
            expander.Header = CommonUiBuilder.CreateSectionHeader(glyph, title, RootGrid.Resources);
            expander.Named(title);
        }

        private void SetupCompactTooltips()
        {
            bool en = Localization.CurrentLanguage == "en";
            ToolTipService.SetToolTip(RefreshButton, en ? "Refresh updates" : "Updates aktualisieren");
            ToolTipService.SetToolTip(StorageRefreshButton, en ? "Analyze storage again" : "Speicher erneut analysieren");
            ToolTipService.SetToolTip(UninstallRefreshButton, en ? "Refresh program list" : "Programmliste aktualisieren");
            ToolTipService.SetToolTip(RefreshSystemInfoButton, en ? "Refresh system information" : "Systeminformationen aktualisieren");
            ToolTipService.SetToolTip(WingetClearSearchButton, en ? "Clear update search" : "Update-Suche leeren");
            ToolTipService.SetToolTip(UninstallClearSearchButton, en ? "Clear program search" : "Programmsuche leeren");
        }

        private void SidebarNavigationScrollViewer_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
            => UpdateSidebarScrollHints();

        private void UpdateSidebarScrollHints()
        {
            bool compact = RootGrid.ActualWidth < 1180;
            bool scrollable = SidebarNavigationScrollViewer.ScrollableHeight > 1;
            SidebarScrollUpHint.Visibility = compact && scrollable && SidebarNavigationScrollViewer.VerticalOffset > 1
                ? Visibility.Visible
                : Visibility.Collapsed;
            SidebarScrollDownHint.Visibility = compact && scrollable &&
                                               SidebarNavigationScrollViewer.VerticalOffset < SidebarNavigationScrollViewer.ScrollableHeight - 1
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void SetGlobalStatus(string? message)
        {
            GlobalStatusBar.Visibility = string.IsNullOrWhiteSpace(message) ? Visibility.Collapsed : Visibility.Visible;
            GlobalStatusText.Text = message ?? "";
            GlobalStatusRing.IsActive = !string.IsNullOrWhiteSpace(message);
        }


        // Sichtbarer Fenstertitel für Popup-Fenster. Da ExtendsContentIntoTitleBar
        // die vom System gezeichnete Titel-Zeile (Icon+Text) komplett entfernt,
        // müssen wir den Titel selbst anzeigen, sonst ist er unsichtbar.
        private TextBlock MakeTitleBarLabel(string title) => new()
        {
            Text = title,
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundBrush"],
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(16, 0, 0, 0)
        };

        private async void ContactButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new ContentDialog
            {
                Title = Localization.T("Nav.Contact"),
                Content = Localization.T("Contact.Body"),
                CloseButtonText = Localization.T("Settings.Close"),
                XamlRoot = this.Content.XamlRoot
            };

            await dialog.ShowThemedAsync();
        }

        private const string KofiUrl = "https://ko-fi.com/winvora";

        private async void KofiButton_Click(object sender, RoutedEventArgs e)
        {
            if (KofiUrl.Contains("DEINNAME"))
            {
                // Platzhalter wurde noch nicht ersetzt - Hinweis statt kaputtem Link.
                var placeholderDialog = new ContentDialog
                {
                    Title = Localization.T("Dialog.KofiMissing.Title"),
                    Content = Localization.T("Dialog.KofiMissing.Message"),
                    CloseButtonText = Localization.T("Settings.Close"),
                    XamlRoot = this.Content.XamlRoot
                };
                await placeholderDialog.ShowThemedAsync();
                return;
            }

            try
            {
                await Windows.System.Launcher.LaunchUriAsync(new Uri(KofiUrl));
            }
            catch (Exception ex)
            {
                Logger.LogError("KofiButton_Click", ex);
            }
        }

        private async Task LoadSystemSnapshotIfNeededAsync(string loadingText, string errorPrefix)
        {
            bool needsFullSnapshot = _currentPageKey == "System";
            if (_cachedSnapshot != null && (!needsFullSnapshot || _fullSystemSnapshotLoaded))
            {
                ApplySnapshot(_cachedSnapshot);
                StartLiveUsageTimer();
                return;
            }

            if (_isLoadingSnapshot)
                return;

            _isLoadingSnapshot = true;
            PageSubtitle.Text = loadingText;
            UpdatesLoadingRing.IsActive = true;
            UpdatesLoadingRing.Visibility = Visibility.Visible;

            try
            {
                _cachedSnapshot = needsFullSnapshot
                    ? await EnsureFullSystemSnapshotAsync(_startupCancellation.Token)
                    : await SystemInfoProvider.GetDashboardSnapshotAsync(_startupCancellation.Token);
                _fullSystemSnapshotLoaded = needsFullSnapshot;
                ApplySnapshot(_cachedSnapshot);
                // Inzwischen kann eine andere Seite mit eigenem Untertitel offen sein.
                if (_currentPageKey == "Übersicht") PageSubtitle.Text = GetPageHint(_currentPageKey);
                StartLiveUsageTimer();
                // Ein neuer Stand enthält noch keine Sicherheitsdetails. Ist der
                // Bereich bereits aufgeklappt, müssen sie erneut geladen werden.
                _securityDetailsLoaded = false;
                if (needsFullSnapshot && SecurityExpander.IsExpanded) _ = LoadSecurityDetailsAsync();
            }
            catch (Exception ex)
            {
                PageSubtitle.Text = $"{errorPrefix}: {ex.Message}";
                Logger.LogError("LoadSystemSnapshotIfNeededAsync", ex);
            }
            finally
            {
                _isLoadingSnapshot = false;
                UpdatesLoadingRing.IsActive = false;
                UpdatesLoadingRing.Visibility = Visibility.Collapsed;
            }
        }

        private async Task<SystemInfoSnapshot> EnsureFullSystemSnapshotAsync(CancellationToken cancellationToken)
        {
            if (_cachedSnapshot != null && _fullSystemSnapshotLoaded)
                return _cachedSnapshot;

            _cachedSnapshot = await SystemInfoProvider.GetFullSnapshotAsync(cancellationToken);
            _fullSystemSnapshotLoaded = true;
            return _cachedSnapshot;
        }

        private async Task LoadDeferredProgramDataAsync()
        {
            if (_installedPrograms.Count > 0 || _startupCancellation.IsCancellationRequested) return;
            try
            {
                await Task.Yield();
                _installedPrograms = await StartupPerformanceTracker.MeasureAsync(
                    "Installierte Programme (Hintergrund)",
                    () => Task.Run(() => InstalledProgramsService.GetInstalledPrograms(resolveIcons: false),
                        _startupCancellation.Token));
                if (_startupCancellation.IsCancellationRequested) return;
                DashInstalledCountText.Text = _installedPrograms.Count.ToString();
                if (_pcChangeSummary == null) await LoadPcChangesAsync();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Logger.LogError("Programmliste im Hintergrund laden", ex);
                DashInstalledCountText.Text = "N/A";
            }
        }

        private void ApplyStartupOverlayTheme(bool dark)
        {
            StartupOverlay.Background = new SolidColorBrush(dark
                ? Windows.UI.Color.FromArgb(0xFF, 0x14, 0x14, 0x16)
                : Windows.UI.Color.FromArgb(0xFF, 0xF8, 0xF6, 0xFC));
            StartupBrandText.Foreground = new SolidColorBrush(dark
                ? Microsoft.UI.Colors.White
                : Windows.UI.Color.FromArgb(0xFF, 0x18, 0x16, 0x20));
            StartupStatusCard.Background = new SolidColorBrush(dark
                ? Windows.UI.Color.FromArgb(0xCC, 0x18, 0x18, 0x1D)
                : Windows.UI.Color.FromArgb(0xF5, 0xFF, 0xFF, 0xFF));
            StartupStatusCard.BorderBrush = new SolidColorBrush(dark
                ? Windows.UI.Color.FromArgb(0x35, 0x6C, 0x5C, 0xE7)
                : Windows.UI.Color.FromArgb(0x80, 0x6C, 0x5C, 0xE7));
            StartupStatusCard.BorderThickness = dark ? new Thickness(1) : new Thickness(1.5);
            StartupStatusText.Foreground = new SolidColorBrush(dark
                ? Windows.UI.Color.FromArgb(0xFF, 0xF2, 0xF2, 0xF5)
                : Windows.UI.Color.FromArgb(0xFF, 0x2A, 0x27, 0x31));
            StartupProgressText.Foreground = new SolidColorBrush(dark
                ? Windows.UI.Color.FromArgb(0xBF, 0xFF, 0xFF, 0xFF)
                : Windows.UI.Color.FromArgb(0xB8, 0x2A, 0x27, 0x31));
        }

        private async Task LoadSecurityDetailsAsync()
        {
            if (_securityDetailsLoaded || _securityDetailsLoading || _cachedSnapshot == null) return;
            _securityDetailsLoading = true;
            var snapshot = _cachedSnapshot;
            bool en = Localization.CurrentLanguage == "en";
            SecurityDetailsLoadingText.Text = en ? "Checking security details..." : "Sicherheitsdetails werden geprüft...";
            AutomationProperties.SetName(SecurityDetailsLoadingPanel, SecurityDetailsLoadingText.Text);
            SecurityDetailsGrid.Opacity = 0.25;
            SecurityDetailsLoadingPanel.Visibility = Visibility.Visible;
            try
            {
                await StartupPerformanceTracker.MeasureAsync("Sicherheitsdetails", () =>
                    SystemInfoProvider.RefreshSectionAsync(
                        snapshot, SystemInfoSection.Security, _startupCancellation.Token));
                if (ReferenceEquals(snapshot, _cachedSnapshot))
                {
                    _securityDetailsLoaded = true;
                    if (_currentPageKey == "System") ApplySnapshot(snapshot);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Logger.LogError("Sicherheitsdetails laden", ex); }
            finally
            {
                _securityDetailsLoading = false;
                SecurityDetailsLoadingPanel.Visibility = Visibility.Collapsed;
                SecurityDetailsGrid.Opacity = 1;
            }

            // Während des Ladens wurde der Systemstand ersetzt: Details für den neuen Stand holen.
            if (!ReferenceEquals(snapshot, _cachedSnapshot) && _cachedSnapshot != null &&
                SecurityExpander.IsExpanded && !_startupCancellation.IsCancellationRequested)
                await LoadSecurityDetailsAsync();
        }

        private async void Overview_Click(object sender, RoutedEventArgs e)
        {
            if (!TrySetPage("Übersicht")) return;
            await LoadSystemSnapshotIfNeededAsync(
                "Systemstatus wird geladen...",
                "Fehler beim Laden der Übersicht");

            // BUGFIX: Vorher wurde bei jedem Aufruf der Übersicht "winget upgrade"
            // komplett neu gestartet (spürbar langsam), nur um die Update-Anzahl
            // in der Health-Karte zu zeigen. Jetzt wird ein bereits vorhandenes
            // Ergebnis wiederverwendet; nur beim allerersten Aufruf oder nach einem
            // expliziten Refresh auf der Winget-Seite wird tatsächlich neu geladen.
            if (_cachedPackages != null)
            {
                int visibleUpdates = GetVisibleUpdateCount() ?? 0;
                HealthUpdatesText.Text = visibleUpdates == 0 ? Localization.T("Common.None") : visibleUpdates.ToString();
                UpdateDashboardStatusSummary();
                return;
            }

            HealthUpdatesText.Text = Localization.T("Common.Checking");

            try
            {
                await LoadWinget();
            }
            catch (Exception ex)
            {
                PageSubtitle.Text = $"{Localization.T("Dash.LoadError")}: {ex.Message}";
                Logger.LogError("Overview_Click/LoadWinget", ex);
                return;
            }

            if (_currentPageKey == "Übersicht") PageSubtitle.Text = GetPageHint(_currentPageKey);
        }

        // BUGFIX: Der Systeminfo-Snapshot wurde einmal geladen und danach nie
        // wieder aktualisiert (außer den Live-Werten für CPU/RAM). Neue Laufwerke,
        // Netzwerkänderungen usw. wurden erst nach einem App-Neustart sichtbar.
        private async void RefreshSystemInfo_Click(object sender, RoutedEventArgs e)
        {
            if (_cachedSnapshot == null)
            {
                await LoadSystemSnapshotIfNeededAsync("Wird aktualisiert...", "Fehler beim Aktualisieren der Systeminfos");
                return;
            }

            var openSections = new List<SystemInfoSection>();
            if (DeviceExpander.IsExpanded) openSections.Add(SystemInfoSection.Device);
            if (OsExpander.IsExpanded) openSections.Add(SystemInfoSection.OperatingSystem);
            if (CpuExpander.IsExpanded) openSections.Add(SystemInfoSection.Cpu);
            if (RamExpander.IsExpanded) openSections.Add(SystemInfoSection.Ram);
            if (BoardExpander.IsExpanded) openSections.Add(SystemInfoSection.Board);
            if (SecurityExpander.IsExpanded) openSections.Add(SystemInfoSection.Security);
            if (GpuExpander.IsExpanded) openSections.Add(SystemInfoSection.Gpu);
            if (DrivesExpander.IsExpanded) openSections.Add(SystemInfoSection.Drives);
            if (NetworkExpander.IsExpanded) openSections.Add(SystemInfoSection.Network);
            if (BatteryExpander.IsExpanded) openSections.Add(SystemInfoSection.Battery);

            if (openSections.Count == 0)
            {
                ShowInfo(Localization.CurrentLanguage == "en"
                    ? "Open a system information category first."
                    : "Öffne zuerst eine Systeminfo-Kategorie.");
                return;
            }

            RefreshSystemInfoButton.IsEnabled = false;
            PageSubtitle.Text = Localization.CurrentLanguage == "en" ? "Refreshing open categories..." : "Geöffnete Kategorien werden aktualisiert...";
            try
            {
                await Task.WhenAll(openSections.Select(section => SystemInfoProvider.RefreshSectionAsync(
                    _cachedSnapshot, section, _startupCancellation.Token)));
                ApplySnapshot(_cachedSnapshot);
            }
            catch (Exception ex)
            {
                Logger.LogError("Geöffnete Systeminfo-Kategorien aktualisieren", ex);
                ShowInfo(ex.Message, InfoBarSeverity.Error);
            }
            finally { RefreshSystemInfoButton.IsEnabled = true; }
        }

        private void ExpandAllSystem_Click(object sender, RoutedEventArgs e)
        {
            SetSystemExpanders(true);
        }

        private void CollapseAllSystem_Click(object sender, RoutedEventArgs e)
        {
            SetSystemExpanders(false);
        }

        private void SetSystemExpanders(bool isExpanded)
        {
            DeviceExpander.IsExpanded = isExpanded;
            OsExpander.IsExpanded = isExpanded;
            CpuExpander.IsExpanded = isExpanded;
            RamExpander.IsExpanded = isExpanded;
            BoardExpander.IsExpanded = isExpanded;
            SecurityExpander.IsExpanded = isExpanded;
            GpuExpander.IsExpanded = isExpanded;
            DrivesExpander.IsExpanded = isExpanded;
            NetworkExpander.IsExpanded = isExpanded;
            BatteryExpander.IsExpanded = isExpanded;
        }







    }

}
