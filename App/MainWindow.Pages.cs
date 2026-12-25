using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.Foundation;

namespace WinVora
{
    // Alle Seiten und Einträge der Seitenleiste an einer Stelle. Eine neue Seite
    // braucht nur eine Zeile in BuildPageTable und ihr Panel in der XAML-Datei.
    public sealed partial class MainWindow
    {
        // Mehrere Seiten in einem Eintrag erscheinen als Reiter in der Kopfzeile.
        private sealed record NavEntry(Button Button, TextBlock Label, string LabelKey, params string[] Pages);

        private sealed record PageInfo(
            FrameworkElement Panel,
            Func<Task> Load,
            string HintKey = "",
            string TabKey = "",
            FrameworkElement? Actions = null,
            Control? Focus = null);

        private NavEntry[] _navEntries = [];
        // Die Schlüssel stehen in gespeicherten Einstellungen und bleiben deshalb, wie sie sind.
        private Dictionary<string, PageInfo> _pages = new();
        private bool _fillingPageTabs;

        private void BuildPageTable()
        {
            _navEntries =
            [
                new(NavOverviewButton, LblNavDashboard, "Nav.Dashboard", "Übersicht"),
                new(NavUpdatesButton, LblNavUpdates, "Nav.Updates", "Updates"),
                new(NavUninstallButton, LblNavUninstall, "Nav.Uninstall", "Uninstall"),
                new(NavAutostartButton, LblNavAutostart, "Nav.Autostart", "Autostart"),
                new(NavCleanerButton, LblNavFiles, "Nav.Files", "Storage", "DiskUsage", "Duplicates"),
                new(NavPerformanceButton, LblNavPerformance, "Nav.Performance", "Performance"),
                new(NavProcessesButton, LblNavProcesses, "Nav.Usage", "Processes", "Usage", "Day"),
                new(NavSystemButton, LblNavSystem, "Nav.System", "System", "Internet", "Privacy"),
                new(NavHistoryButton, LblNavHistory, "Nav.History", "History", "Undo", "Changes")
            ];

            static Func<Task> Sync(Action show) => () => { show(); return Task.CompletedTask; };
            _pages = new Dictionary<string, PageInfo>
            {
                ["Übersicht"] = new(OverviewPanel, LoadOverviewAsync, "", Actions: DashboardCustomizeHeaderButton),
                ["Updates"] = new(ContentArea, () => LoadWinget(forceRefresh: true), Actions: AppsActionBar, Focus: WingetSearchBox),
                ["Uninstall"] = new(UninstallPanel, LoadInstalledPrograms, Actions: UninstallActionBar, Focus: UninstallSearchBox),
                ["Autostart"] = new(AutostartPanel, RenderAutostartPageAsync, "Autostart.Intro"),
                ["Storage"] = new(StoragePanel, ShowStorageAsync, "", "Tab.Clean", StorageActionBar, StorageSelectAllButton),
                ["DiskUsage"] = new(DiskUsagePanel, Sync(ShowDiskUsage), "PageHint.DiskUsage", "Tab.DiskUsage"),
                ["Duplicates"] = new(DuplicatesPanel, Sync(ShowDuplicates), "PageHint.Duplicates", "Tab.Duplicates"),
                ["Performance"] = new(PerformancePanel, AnalyzePerformanceAsync, "PageHint.Performance"),
                ["Processes"] = new(ProcessesPanel, StartProcessAnalysisAsync, "PageHint.Processes", "Nav.Processes"),
                ["Usage"] = new(UsagePanel, Sync(UpdateHistoryCharts), "PageHint.Usage", "Tab.Usage"),
                ["Day"] = new(DayPanel, RenderDayReviewAsync, "PageHint.Day", "Tab.Day"),
                ["System"] = new(SystemPanel, () => LoadSystemSnapshotIfNeededAsync(
                    Localization.T("Common.Loading"), Localization.T("System.LoadError")), "", "Nav.System", SystemActionBar, RefreshSystemInfoButton),
                ["Internet"] = new(_internetPanel, RenderInternetAsync, "PageHint.Internet", "Tab.Internet"),
                ["Privacy"] = new(_privacyPanel, RenderPrivacyAsync, "PageHint.Privacy", "Tab.Privacy"),
                ["History"] = new(HistoryPanel, Sync(RenderHistoryPage), "", "Tab.Activity", Focus: HistorySearchBox),
                ["Undo"] = new(UndoPanel, RenderUndoPageAsync, "PageHint.Undo", "Nav.Undo"),
                ["Changes"] = new(ChangesPanel, Sync(RenderPcChanges), "PageHint.Changes", "Nav.Changes")
            };
        }

        // Solange eine dieser Seiten offen ist, wird die Auslastung gemessen.
        private bool ShowsLiveUsage => _currentPageKey is "Übersicht" or "System" or "Processes" or "Usage";

        private NavEntry? GetNavEntry(string key) => _navEntries.FirstOrDefault(entry => entry.Pages.Contains(key));

        private void Nav_Click(object sender, RoutedEventArgs e)
        {
            if (_navEntries.FirstOrDefault(entry => ReferenceEquals(entry.Button, sender)) is { } entry) OpenPage(entry.Pages[0]);
        }

        private void PageTabs_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
        {
            if (_fillingPageTabs || sender.SelectedItem?.Tag is not string key || key == _currentPageKey) return;
            // Läuft gerade ein Update, bleibt die Seite stehen und der Reiter auch.
            if (_isUpdatingWinget) ShowPageTabs(_currentPageKey);
            OpenPage(key);
        }

        private void OpenPage(string key) =>
            _ = ObserveBackgroundTaskAsync(OpenPageAsync(key), $"Seite öffnen: {key}");

        private async Task<bool> OpenPageAsync(string key)
        {
            if (!TrySetPage(key)) return false;
            await _pages[key].Load();
            return _currentPageKey == key;
        }

        private string GetPageDisplayTitle(string key) =>
            key == "Updates" ? Localization.T("PageTitle.Updates")
            : GetNavEntry(key) is { } entry ? Localization.T(entry.LabelKey) : key;

        private string GetPageHeadline(string key) => key == "Übersicht"
            ? Greeting.TextFor(ClockNow, _settings.GreetWithName)
            : GetPageDisplayTitle(key);

        private static DateTime ClockNow
        {
            get
            {
#if WINVORA_UPDATE_TEST
                // Bilder von jeder Tageszeit, ohne die Uhr des PCs zu verstellen.
                if (double.TryParse(Environment.GetEnvironmentVariable("WINVORA_TEST_HOUR"),
                        System.Globalization.CultureInfo.InvariantCulture, out double hour))
                    return DateTime.Today.AddHours(hour);
#endif
                return DateTime.Now;
            }
        }

        // Licht und Begrüßung folgen der Uhr auch, wenn WinVora den ganzen Tag offen bleibt.
        // Bewegung gibt es nur, solange die Übersicht im aktiven Fenster zu sehen ist.
        private void UpdateDaylight()
        {
            DashRing.SetTime(ClockNow);
            DashRing.SetAlive(FullMotion && _windowActive && !_hiddenInTray && _currentPageKey == "Übersicht");
            if (_currentPageKey != "Übersicht") return;
            string headline = GetPageHeadline(_currentPageKey);
            if (PageTitle.Text != headline) PageTitle.Text = headline;
        }

        // Kurzer Untertitel für Seiten, die sonst eine leere Zeile zeigen.
        private string GetPageHint(string? key) =>
            key == "Übersicht" ? ClockNow.ToString(Localization.T("Dash.DateFormat"), System.Globalization.CultureInfo.GetCultureInfo(Localization.CultureName))
            : key != null && _pages.TryGetValue(key, out PageInfo? page) && page.HintKey.Length > 0
                ? Localization.T(page.HintKey) : "";

        private void ShowPageTabs(string key)
        {
            string[] tabs = GetNavEntry(key)?.Pages ?? [];
            _fillingPageTabs = true;
            try
            {
                PageTabs.Visibility = tabs.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
                if (tabs.Length < 2)
                {
                    PageTabs.Items.Clear();
                    return;
                }
                if (!PageTabs.Items.Select(item => item.Tag as string).SequenceEqual(tabs))
                {
                    PageTabs.Items.Clear();
                    foreach (string tab in tabs)
                    {
                        var item = new SelectorBarItem { Tag = tab };
                        AutomationProperties.SetAutomationId(item, $"PageTab{tab}");
                        PageTabs.Items.Add(item);
                    }
                }
                foreach (SelectorBarItem item in PageTabs.Items)
                {
                    item.Text = Localization.T(_pages[(string)item.Tag].TabKey);
                    if ((string)item.Tag == key) PageTabs.SelectedItem = item;
                }
            }
            finally { _fillingPageTabs = false; }
        }

        // Schiebt die Glas-Markierung in der Seitenleiste zum aktiven Eintrag.
        private void UpdateActiveNavHighlight(string key)
        {
            foreach (NavEntry entry in _navEntries)
            {
                bool active = entry.Pages.Contains(key);
                if (active)
                {
                    _navPill.MoveTo(entry.Button, animate: FullMotion);
                    // Mit Rand, sonst läge der Scrollpfeil auf dem Eintrag.
                    entry.Button.StartBringIntoView(new BringIntoViewOptions
                    {
                        AnimationDesired = FullMotion,
                        TargetRect = new Rect(0, -28, entry.Button.ActualWidth, entry.Button.ActualHeight + 56)
                    });
                }
                AutomationProperties.SetItemStatus(entry.Button, active ? Localization.T("Nav.Selected") : "");
            }
        }

        private bool TrySetPage(string key)
        {
            if (!_pages.TryGetValue(key, out PageInfo? target)) return false;
            if (_isUpdatingWinget && key != "Updates")
            {
                ShowInfo(Localization.T("Notification.UpdateBlocksNavigation"), InfoBarSeverity.Warning);
                return false;
            }
            _pageScrollOffsets[_currentPageKey] = MainContentScrollViewer.VerticalOffset;
            // Der gewählte Reiter behält den Tastaturfokus.
            bool switchesTab = GetNavEntry(key) is { Pages.Length: > 1 } entry && entry.Pages.Contains(_currentPageKey) && key != _currentPageKey;
            _currentPageKey = key;
            if (key != "Performance") _performanceAnalysisCancellation?.Cancel();
            if (key != "Processes") StopProcessAnalysis();
            if (!ShowsLiveUsage) _liveUsageTimer?.Stop();
            else if (_liveUsageTimer?.IsEnabled != true) StartLiveUsageTimer();
            PageTitle.Text = GetPageHeadline(key);
            UpdateDaylight();
            if (key == "Übersicht") UpdateDashboardDay();
            PageSubtitle.Text = GetPageHint(key);
            ShowPageTabs(key);

            // Eine gescrollte Seite würde beim Ausblenden an den neuen Ort springen.
            bool softLeave = FullMotion && MainContentScrollViewer.VerticalOffset < 1;
            foreach (UIElement page in PageContentHost.Children) Motion.SetLeaving(page, softLeave);
            foreach (PageInfo page in _pages.Values)
            {
                page.Panel.Visibility = ReferenceEquals(page, target) ? Visibility.Visible : Visibility.Collapsed;
                if (page.Actions != null) page.Actions.Visibility = page.Panel.Visibility;
            }
            UpdateActiveNavHighlight(key);
            UpdateProgressPanel.Visibility = Visibility.Collapsed;
            StorageProgressPanel.Visibility = key == "Storage" && _isDeletingStorage ? Visibility.Visible : Visibility.Collapsed;
            UninstallStatusPanel.Visibility = Visibility.Collapsed;
            // Die Liste ist groß und entsteht beim Öffnen ohnehin neu.
            ContentArea.Children.Clear();

            ShowPage(target.Panel);

            double targetOffset = _pageScrollOffsets.TryGetValue(key, out double savedOffset) ? savedOffset : 0;
            DispatcherQueue.TryEnqueue(() =>
            {
                // Erst danach kennt die Ansicht die Höhe der neuen Seite.
                MainContentScrollViewer.UpdateLayout();
                MainContentScrollViewer.ChangeView(null, targetOffset, null, disableAnimation: true);
                if (!switchesTab) target.Focus?.Focus(FocusState.Programmatic);
            });
            return true;
        }
    }
}
