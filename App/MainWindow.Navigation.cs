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
    public sealed partial class MainWindow
    {
        // Der Inhalt beginnt unter der Kopfzeile und scrollt danach unter ihr durch.
        private const double HeaderOverlap = 22;

        // Beim ersten Scrollen gibt WinUI dem Suchfeld der Seite von selbst den Fokus,
        // und das Feld holt seine Schreibmarke zurück ins Bild. Die Seite sprang so
        // wieder nach oben. Das Feld darf sie nur bewegen, wenn es seit dem letzten
        // Scrollen angeklickt, per Tastatur erreicht oder beschrieben wurde.
        private bool _caretMayScroll;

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
                        Localization.T("Common.LoadingSystemInfo"), Localization.T("System.LoadError"));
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
                (NavUndoButton, "Undo"),
                (NavAutostartButton, "Autostart"),
            };

            foreach (var (button, page) in navButtons)
            {
                bool active = page == title;
                if (active)
                {
                    _navPill.MoveTo(button, animate: FullMotion);
                    // Mit Rand, sonst läge der Scrollpfeil auf dem Eintrag.
                    button.StartBringIntoView(new BringIntoViewOptions
                    {
                        AnimationDesired = FullMotion,
                        TargetRect = new Rect(0, -28, button.ActualWidth, button.ActualHeight + 56)
                    });
                }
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
            "History" => Localization.T("App.History"),
            "Undo" => Localization.T("Nav.Undo"),
            "Autostart" => "Autostart",
            "Changes" => Localization.T("App.Changes"),
            "Performance" => Localization.T("PageTitle.Performance"),
            "Processes" => Localization.T("PageTitle.Processes"),
            _ => internalKey
        };

        // Kurzer Untertitel für Seiten, die sonst eine leere Zeile zeigen.
        private static string GetPageHint(string? internalKey) => internalKey switch
        {
            "Übersicht" => Localization.T("PageHint.Dashboard"),
            "Changes" => Localization.T("PageHint.Changes"),
            "Undo" => Localization.T("PageHint.Undo"),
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
            UndoPanel.Visibility = title == "Undo" ? Visibility.Visible : Visibility.Collapsed;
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
                "Undo" => UndoPanel,
                "Performance" => PerformancePanel,
                "Processes" => ProcessesPanel,
                _ => null
            });

            double targetOffset = _pageScrollOffsets.TryGetValue(title, out double savedOffset) ? savedOffset : 0;
            DispatcherQueue.TryEnqueue(() =>
            {
                // Erst danach kennt die Ansicht die Höhe der neuen Seite.
                MainContentScrollViewer.UpdateLayout();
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

        // Die Einträge bestehen aus Symbol und Text. Ohne eigenen Namen blieben
        // sie für die Sprachausgabe stumm, im Symbolmodus erst recht.
        private void UpdateNavigationAccessibility()
        {
            foreach (var (button, label) in new[]
            {
                (NavOverviewButton, LblNavDashboard), (NavUpdatesButton, LblNavUpdates), (NavUninstallButton, LblNavUninstall),
                (NavAutostartButton, LblNavAutostart), (NavSystemButton, LblNavSystem), (NavPerformanceButton, LblNavPerformance),
                (NavProcessesButton, LblNavProcesses), (NavCleanerButton, LblNavFiles), (NavChangesButton, LblNavChanges),
                (NavHistoryButton, LblNavHistory), (NavUndoButton, LblNavUndo), (NavContactButton, LblNavContact)
            })
                AutomationProperties.SetName(button, label.Text);
            AutomationProperties.SetName(NavKofiButton, Localization.T("Nav.Kofi"));
            AutomationProperties.SetName(NavSearchButton, $"{LblNavSearch.Text}, {LblNavSearchShortcut.Text}");
            AutomationProperties.SetName(NavChangelogButton, $"{NavVersionText.Text}, {LblNavChangelogHint.Text}");
            AutomationProperties.SetName(NavSettingsButton, UpdateAvailableBadge.Visibility == Visibility.Visible
                ? Localization.F("Nav.UpdateAvailable", LblNavSettings.Text)
                : LblNavSettings.Text);
        }

        private void ApplyToolbarDescriptions()
        {
            foreach (var (control, key) in new (DependencyObject, string)[]
            {
                (WingetSearchBox, "App.SearchUpdates"), (WingetClearSearchButton, "App.ClearUpdateSearch"),
                (WingetSelectAllButton, "App.ToggleVisibleUpdates"), (RefreshButton, "App.RefreshUpdates"),
                (UpdateChannelButton, "App.ChangeUpdateChannelInSettings"), (StorageRefreshButton, "App.AnalyzeStorageAgain"),
                (RefreshSystemInfoButton, "App.RefreshSystemInformation"), (ProcessesRefreshButton, "Processes.Refresh"),
                (ProcessesSortBox, "Processes.SortLabel"), (StartUpdateButton, "App.InstallSelectedUpdates"), (CancelUpdateButton, "App.CancelRunningUpdate"),
                (UninstallSearchBox, "App.SearchPrograms"), (UninstallClearSearchButton, "App.ClearProgramSearch"),
                (UninstallRefreshButton, "App.RefreshProgramList"), (UninstallExportButton, "App.ExportProgramList")
            })
                AutomationProperties.SetName(control, Localization.T(key));
            ToolTipService.SetToolTip(RefreshButton, Localization.T("App.RefreshUpdates"));
            ToolTipService.SetToolTip(StorageRefreshButton, Localization.T("App.AnalyzeStorageAgain"));
            ToolTipService.SetToolTip(UninstallRefreshButton, Localization.T("App.RefreshProgramList"));
            ToolTipService.SetToolTip(RefreshSystemInfoButton, Localization.T("App.RefreshSystemInformation"));
            ToolTipService.SetToolTip(WingetClearSearchButton, Localization.T("App.ClearUpdateSearch"));
            ToolTipService.SetToolTip(UninstallClearSearchButton, Localization.T("App.ClearProgramSearch"));
        }

        private void SidebarNavigationScrollViewer_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
            => UpdateSidebarScrollHints();

        private void UpdateSidebarScrollHints()
        {
            bool scrollable = SidebarNavigationScrollViewer.ScrollableHeight > 1;
            SidebarScrollUpHint.Visibility = scrollable && SidebarNavigationScrollViewer.VerticalOffset > 1
                ? Visibility.Visible
                : Visibility.Collapsed;
            SidebarScrollDownHint.Visibility = scrollable &&
                                               SidebarNavigationScrollViewer.VerticalOffset < SidebarNavigationScrollViewer.ScrollableHeight - 1
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
    }
}
