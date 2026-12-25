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
        private bool _windowActive;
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
        private readonly Dictionary<string, double> _pageScrollOffsets = new();
        private PcChangeSummary? _pcChangeSummary;
        private readonly List<(Button Button, string NameKey)> _cardButtons = new();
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
            BuildPageTable();
            SetupChangeTracking();
            SetupSystemInfoCopyButtons();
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
            foreach (var list in new[] { ContentArea, UninstallPanel, HistoryListPanel, PerformanceFindingsPanel })
                ListGroup.Attach(list);
            ListGroup.Attach(ProcessesListPanel, joined: true);
            _navPill = new GlassPill(NavActivePill, SidebarNavigationPanel);
            // Geschlossen behält die Leiste sonst einen sichtbaren Schattenrest.
            AppInfoBar.RegisterPropertyChangedCallback(InfoBar.IsOpenProperty,
                (_, __) => AppInfoBar.Shadow = AppInfoBar.IsOpen ? new ThemeShadow() : null);
            AppInfoBar.Translation = new System.Numerics.Vector3(0, 0, 32);
            this.Title = "WinVora";
            NavVersionText.Text = $"Version {CurrentVersion}";
            UpdateUpdateChannelUi();
            this.Activated += MainWindow_Activated;
            this.Activated += (_, args) =>
            {
                _windowActive = args.WindowActivationState != WindowActivationState.Deactivated;
                UpdateDaylight();
            };
            this.AppWindow.Closing += MainWindow_Closing;
            this.Closed += (_, __) =>
            {
                CloseTrayPanel();
                StopDayMeasuring();
                StopAlerts();
                StopInternetWatch();
                _startupLoadTimer?.Dispose();
                _tray?.Dispose();
                _tray = null;
                _automationTimer?.Stop();
                _liveUsageTimer?.Stop();
                _startupCancellation.Cancel();
                _startupCancellation.Dispose();
                _uiSettings.ColorValuesChanged -= SystemColorValuesChanged;
                _uiSettings.TextScaleFactorChanged -= TextScaleChanged;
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

            AddFeaturePages();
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
            _uiSettings.TextScaleFactorChanged += TextScaleChanged;
            _uiSettings.AdvancedEffectsEnabledChanged += SystemEffectsChanged;
            Windows.System.Power.PowerManager.EnergySaverStatusChanged += EnergySaverChanged;
            ApplyTraySettings();
            ApplyDayMeasuring();
            ApplyAlerts();
            ApplyOutageWatch();
            ScheduleStartupLoad();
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

        private void TextScaleChanged(UISettings sender, object args) => DispatcherQueue.TryEnqueue(() =>
            ApplyResponsiveLayout(new Size(RootGrid.ActualWidth, RootGrid.ActualHeight)));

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
    }

}
