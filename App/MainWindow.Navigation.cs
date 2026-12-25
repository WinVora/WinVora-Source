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
                else if (_currentPageKey == "History") HistorySearchBox.Focus(FocusState.Keyboard);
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
            PageHeaderGlass.Height = height;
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
            foreach (NavEntry entry in _navEntries) AutomationProperties.SetName(entry.Button, entry.Label.Text);
            AutomationProperties.SetName(NavContactButton, LblNavContact.Text);
            AutomationProperties.SetName(NavKofiButton, Localization.T("Nav.Kofi"));
            AutomationProperties.SetName(NavSearchButton, $"{LblNavSearch.Text}, {LblNavSearchShortcut.Text}");
            AutomationProperties.SetName(NavChangelogButton, $"{NavVersionText.Text}, {Localization.T("Nav.ChangelogHint")}");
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
