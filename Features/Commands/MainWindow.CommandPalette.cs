using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private bool _searchOpen;

        private async void NavSearchButton_Click(object sender, RoutedEventArgs e) => await ShowCommandPaletteAsync();

        private List<SearchEntry> BuildSearchEntries()
        {
            var entries = new List<SearchEntry>();

            void Page(string key, string glyph, string title, string keywords, Func<Task> open) =>
                entries.Add(new SearchEntry(key, SearchKind.Page, title, glyph, open, Keywords: keywords));
            Func<Task> Open(string page) => () => OpenPageAsync(page);
            Func<Task> Clicked(Action<object, RoutedEventArgs> handler) =>
                () => { handler(this, new RoutedEventArgs()); return Task.CompletedTask; };

            // Reihenfolge und Namen wie in der Seitenleiste, Reiter stehen direkt dahinter.
            Page("dashboard", "\uE80F", Localization.T("Nav.Dashboard"), "Dashboard Start Home CPU RAM GPU", Open("Übersicht"));
            Page("updates", "\uE895", Localization.T("PageTitle.Updates"), "winget Aktualisierung upgrade",
                async () => { if (TrySetPage("Updates")) await LoadWinget(); });
            Page("programs", "\uE71D", Localization.T("Nav.Uninstall"), "Deinstallieren entfernen Apps Reste Deinstallation uninstall remove leftovers", Open("Uninstall"));
            Page("autostart", "\uE768", Localization.T("Nav.Autostart"), "Systemstart Dienste Aufgaben startup services tasks", Open("Autostart"));
            Page("storage", "\uEDA2", Localization.T("Nav.Files"), "Dateien bereinigen Temp Papierkorb files storage cleanup", Open("Storage"));
            Page("performance", "\uE9D9", Localization.T("Nav.Performance"), "Prüfen Diagnose Leistung Hardwarefehler WHEA Treiber Geräte performance check hardware errors drivers devices", Open("Performance"));
            Page("processes", "\uE9F9", Localization.T("Nav.Processes"), "Leistung Taskmanager task manager", Open("Processes"));
            Page("usage", "\uE9D2", Localization.T("Tab.Usage"), "Leistung Verlauf Kurven Temperatur Diagramm charts temperature usage", Open("Usage"));
            Page("day", "\uE706", Localization.T("Tab.Day"), "Rückblick Verbrauch heute Programme review today consumption", Open("Day"));
            Page("system", "\uE950", Localization.T("Nav.System"), "Hardware Laufwerke SMART Netzwerk drives network", Open("System"));
            Page("internet", "\uE774", Localization.T("Tab.Internet"), "Speedtest Aussetzer Verbrauch Verbindung speed dropouts data usage", Open("Internet"));
            Page("privacy", "\uE72E", Localization.T("Tab.Privacy"), "Kamera Mikrofon Standort camera microphone location", Open("Privacy"));
            Page("history", "\uE81C", Localization.T("Nav.History"), "Protokoll Aktivität activity log", Open("History"));
            Page("undo", "\uE7A7", Localization.T("Nav.Undo"), "Änderungen zurücknehmen wiederherstellen Autostart Einstellungen revert restore changes", Open("Undo"));
            Page("changes", "\uE9D2", Localization.T("Nav.Changes"), "Vergleich Unterschiede comparison", Open("Changes"));

            void Function(string key, string glyph, string label, string keywords, Func<Task> run, string shortcut = "") =>
                entries.Add(new SearchEntry(key, SearchKind.Function, label, glyph, run, Keywords: keywords, Shortcut: shortcut));

            Function("care", "\uE90F", Localization.T("Care.Title"), "Pflege Aufräumen Wartung Ein Klick maintenance clean one click", ShowCareAsync);
            Function("settings", "\uE713", Localization.T("Commands.OpenSettings"), "Optionen options",
                Clicked(SettingsButton_Click));
            Function("updates-refresh", "\uE72C", Localization.T("Commands.SearchForProgramUpdatesAgain"), "winget",
                async () => { if (TrySetPage("Updates")) await LoadWinget(forceRefresh: true); }, Localization.T("Commands.CtrlR"));
            Function("duplicates", "\uE8C8", Localization.T("Commands.FindDuplicateFiles"), "Duplikate duplicates",
                Open("Duplicates"));
            Function("disk-usage", "\uE9F9", Localization.T("Commands.OpenDiskUsage"), "Große Ordner Dateien Belegung Platz large folders files space",
                Open("DiskUsage"));
            Function("network-check", "\uE774", Localization.T("Commands.OpenNetworkCheck"), "Internet WLAN Router DNS Ping Verbindung wifi connection",
                async () => { if (await OpenPageAsync("Internet")) _networkCheckHost.StartBringIntoView(); });
            Function("slow-pc", "\uE9D9", Localization.T("Slow.Title"), "langsam bremst hängt lahm slow lag",
                async () => { if (TrySetPage("Performance")) await RunSlowPcAsync(); });
            Function("boot-time", "\uE7E8", Localization.T("Boot.Title"), "Hochfahren Systemstart Dauer boot start", ShowBootDetailsAsync);
            Function("speed-test", "\uE774", Localization.T("Speed.Start"), "Speedtest Internet Download Upload Mbit", Open("Internet"));
            Function("introduction", "\uE8F1", Localization.T("Commands.ViewIntroduction"), "Hilfe Tour Anleitung help guide welcome",
                ShowIntroductionAsync);
            Function("restore-point", "\uE81C", Localization.T("Commands.CreateRestorePoint"), "Sicherung Systemwiederherstellung backup system restore",
                () => { OpenSettingsAt(Localization.T("Restore.Setting")); return Task.CompletedTask; });
            Function("diagnostics", "\uE9D9", Localization.T("Commands.CheckWinVoraStatus"), "Diagnose", ShowInternalDiagnosticsAsync);
            Function("support-report", "\uE8A5", Localization.T("Commands.CreateDiagnosticReport"), "Support Log", () => ExportDiagnosticReportAsync(this));
            Function("pc-report", "\uE9F9", Localization.T("Commands.CreatePCReport"), "HTML", CreatePcReportAsync);
            Function("weekly-report", "\uE787", Localization.T("Commands.ViewWeeklyReport"), "Woche Zusammenfassung Bericht week summary",
                async () =>
                {
                    if (await OpenPageAsync("Changes")) WeeklyReportPanel.StartBringIntoView();
                });
            Function("transfer-export", "\uE8DE", Localization.T("Commands.PCTransferCreateTransferFile"), "neuer PC new", () => RunTransferAsync(ExportPcTransferAsync));
            Function("transfer-import", "\uE8B5", Localization.T("Commands.PCTransferOpenTransferFile"), "neuer PC new", () => RunTransferAsync(ImportPcTransferAsync));
            Function("program-export", "\uE74E", Localization.T("Commands.ExportProgramList"), "TXT CSV",
                Clicked(UninstallExportTxt_Click));
            Function("changelog", "\uE789", Localization.T("Commands.ViewChangelog"), "Neuerungen Version news",
                Clicked(ChangelogButton_Click));
            // Beide Einträge fehlen in der schmalen Symbolleiste.
            Function("contact", "\uE715", Localization.T("Commands.Contact"), "E-Mail Hilfe mail help", Clicked(ContactButton_Click));
            Function("kofi", "\uEB51", Localization.T("Commands.SupportWinVoraOnKoFi"), "Spende donate", Clicked(KofiButton_Click));

            foreach (var (section, label, keywords) in GetSearchableSettings())
                entries.Add(new SearchEntry($"setting:{keywords}", SearchKind.Setting, label, "\uE713",
                    () => { OpenSettingsAt(label); return Task.CompletedTask; }, section, keywords));

            foreach (WingetPackage package in _cachedPackages ?? new List<WingetPackage>())
                entries.Add(new SearchEntry($"update:{package.Id}", SearchKind.Update, package.Name, "\uE896",
                    () => ShowUpdateInListAsync(package.Name), $"{package.Version} → {package.Available}", package.Id));

            foreach (InstalledProgram program in _installedPrograms)
                entries.Add(new SearchEntry($"program:{program.DisplayName}", SearchKind.Program, program.DisplayName, "\uE71D",
                    () => ShowProgramInListAsync(program.DisplayName), program.Publisher ?? ""));
            return entries;
        }

        // Die Bezeichnungen müssen genau so im Einstellungsfenster stehen, denn
        // ein Treffer öffnet das Fenster und filtert dort nach ihnen.
        private static (string Section, string Label, string Keywords)[] GetSearchableSettings()
        {
            string general = Localization.T("Settings.General");
            string appearance = Localization.T("Settings.Appearance");
            string update = Localization.T("Nav.Updates");
            string cleanup = Localization.T("Settings.Cleanup");
            string monitoring = Localization.T("Settings.Monitoring");
            string data = Localization.T("Settings.Data");
            return new[]
            {
                (general, Localization.T("Settings.LanguageLabel"), "Deutsch Englisch English German"),
                (general, Localization.T("Settings.StartupPage"), "Startansicht"),
                (general, Localization.T("Settings.AutoStart"), "Autostart startup"),
                (general, Localization.T("Tray.ShowIcon"), "Tray Uhr Taskleiste Mini Fenster clock taskbar"),
                (general, Localization.T("Tray.StartMinimized"), "Tray minimiert minimized"),
                (general, Localization.T("Tray.KeepRunning"), "Tray Hintergrund background"),
                (appearance, Localization.T("Settings.ColorScheme"), "Dunkel Hell Design dark light theme"),
                (appearance, Localization.T("Settings.Glass"), "Transparenz Acryl Liquid glass transparency blur"),
                (appearance, Localization.T("Settings.Animations"), "Bewegung motion"),
                (appearance, Localization.T("Settings.GreetWithName"), "Begrüßung Vorname greeting"),
                (appearance, Localization.T("Settings.UseMica"), "Transparenz transparency"),
                (update, Localization.T("Common.UpdateChannel"), "Beta Stabil stable"),
                (update, Localization.T("Common.NotificationAfterUpdates"), "Hinweis Meldung toast"),
                (update, Localization.T("Common.RestartNotifications"), "Reboot"),
                (update, Localization.T("Common.PermanentlyIgnoredUpdates"), "ausblenden hidden"),
                (cleanup, Localization.T("Settings.DeleteConfirm"), "Nachfrage Dialog prompt"),
                (cleanup, Localization.T("Common.ProtectRecycleBin"), "Schutz protection bin"),
                (cleanup, Localization.T("Common.ProtectBrowserData"), "Cache Cookies"),
                (cleanup, Localization.T("Common.OfferLeftoverScanAfterUninstall"), "Reste leftovers"),
                (cleanup, Localization.T("Restore.Setting"), "Wiederherstellung restore point"),
                (monitoring, Localization.T("Day.Setting"), "Rückblick Verbrauch review"),
                (monitoring, Localization.T("Settings.UpdateInterval"), "Live Sekunden seconds"),
                (monitoring, Localization.T("Alert.Setting"), "Warnung Temperatur heiß warning temperature"),
                (monitoring, Localization.T("Sensor.Setting"), "Temperatur Administrator PawnIO temperature sensor"),
                (monitoring, Localization.T("Common.FolderGrowthWarning"), "Speicherfresser storage"),
                (monitoring, Localization.T("Diagnostics.WatchedFolders"), "Speicherfresser Downloads folders"),
                (Localization.T("Automation.Title"), Localization.T("Automation.Enable"), "Zeitplan schedule weekly"),
                (data, Localization.T("Transfer.Title"), "Umzugsdatei transfer file"),
                (data, Localization.T("Settings.OpenLog"), "Protokoll log"),
                (data, Localization.T("Settings.ResetSettings"), "Standard Werkseinstellung defaults")
            };
        }

        private async Task ShowProgramInListAsync(string name)
        {
            if (!TrySetPage("Uninstall")) return;
            await LoadInstalledPrograms();
            if (_currentPageKey == "Uninstall") UninstallSearchBox.Text = name;
        }

        private async Task ShowUpdateInListAsync(string name)
        {
            if (!TrySetPage("Updates")) return;
            WingetSearchBox.Text = "";
            await LoadWinget();
            if (_currentPageKey == "Updates") WingetSearchBox.Text = name;
        }

        private async Task ShowCommandPaletteAsync()
        {
            // Strg+K erneut drücken darf keinen zweiten Dialog öffnen.
            if (_searchOpen || VisualTreeHelper.GetOpenPopupsForXamlRoot(RootGrid.XamlRoot).Any(popup => popup.Child is ContentDialog)) return;

            var entries = BuildSearchEntries();
            var faint = (SolidColorBrush)RootGrid.Resources["AppFaintForegroundBrush"];
            SearchEntry? chosen = null;

            var search = new TextBox { PlaceholderText = Localization.T("Search.Placeholder"), MinHeight = 42, CornerRadius = new CornerRadius(21), Padding = new Thickness(16, 11, 12, 8) };
            AutomationProperties.SetName(search, Localization.T("Search.Title"));
            var results = new ListView
            {
                SelectionMode = ListViewSelectionMode.Single,
                IsItemClickEnabled = true,
                Height = 380,
                Padding = new Thickness(0)
            };
            AutomationProperties.SetName(results, Localization.T("Search.Title"));
            var empty = EmptyStateUiBuilder.Create("\uE721", Localization.T("Search.NoResults"),
                Localization.T("Search.NoResultsHint"), RootGrid.Resources);
            empty.VerticalAlignment = VerticalAlignment.Top;
            var resultHost = new Grid { Height = 380 };
            resultHost.Children.Add(results);
            resultHost.Children.Add(empty);

            var content = new StackPanel { Spacing = UiMetrics.SpaceMd };
            content.Children.Add(search);
            content.Children.Add(resultHost);
            content.Children.Add(new TextBlock
            {
                Text = Localization.T("Search.Hint"),
                FontSize = 12,
                Foreground = faint,
                HorizontalAlignment = HorizontalAlignment.Center
            });

            var dialog = CommonUiBuilder.CreateConfirmation(RootGrid.XamlRoot, Localization.T("Search.Title"),
                content, null, Localization.T("Settings.Close"));
            // Eingabe öffnet den Treffer und darf nicht den Schließen-Knopf auslösen.
            dialog.DefaultButton = ContentDialogButton.None;
            dialog.RequestedTheme = RootGrid.RequestedTheme;
            // Fest statt inhaltsabhängig, damit der Dialog beim Tippen nicht springt.
            content.Width = Math.Clamp(RootGrid.ActualWidth - 160, 280, 560);

            void Open(SearchEntry? entry)
            {
                if (entry == null) return;
                chosen = entry;
                dialog.Hide();
            }

            void Render()
            {
                results.Items.Clear();
                foreach (SearchEntry entry in GlobalSearch.Find(entries, search.Text, _settings.RecentCommands))
                    results.Items.Add(CreateSearchItem(entry));
                bool any = results.Items.Count > 0;
                results.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
                empty.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
                results.SelectedIndex = any ? 0 : -1;
            }

            // Der Fokus bleibt im Suchfeld, deshalb die Auswahl selbst ansagen.
            void Select(int index)
            {
                if (index < 0) return;
                results.SelectedIndex = index;
                results.ScrollIntoView(results.Items[index]);
                FrameworkElementAutomationPeer.FromElement(search)?.RaiseNotificationEvent(
                    AutomationNotificationKind.Other, AutomationNotificationProcessing.MostRecent,
                    AutomationProperties.GetName((ListViewItem)results.Items[index]), "WinVoraSearchSelection");
            }

            search.TextChanged += (_, __) => Render();
            search.PreviewKeyDown += (_, args) =>
            {
                int offset = args.Key switch
                {
                    Windows.System.VirtualKey.Down => 1,
                    Windows.System.VirtualKey.Up => -1,
                    _ => 0
                };
                if (offset != 0)
                    Select(GlobalSearch.Move(results.SelectedIndex, offset, results.Items.Count));
                else if (args.Key == Windows.System.VirtualKey.Enter)
                    Open((results.SelectedItem as ListViewItem)?.Tag as SearchEntry);
                else return;
                args.Handled = true;
            };
            results.ItemClick += (_, args) =>
                Open(results.Items.OfType<ListViewItem>().FirstOrDefault(item => ReferenceEquals(item.Content, args.ClickedItem))?.Tag as SearchEntry);
            dialog.Opened += (_, __) => search.Focus(FocusState.Keyboard);
            Render();

            _searchOpen = true;
            try { await dialog.ShowThemedAsync(); }
            finally { _searchOpen = false; }
            if (chosen == null) return;

            // Programme und Updates ändern sich, gemerkt werden nur feste Einträge.
            if (chosen.Kind is not (SearchKind.Program or SearchKind.Update))
            {
                _settings.RecentCommands.RemoveAll(key => key.Equals(chosen.Key, StringComparison.OrdinalIgnoreCase));
                _settings.RecentCommands.Insert(0, chosen.Key);
                while (_settings.RecentCommands.Count > 5) _settings.RecentCommands.RemoveAt(5);
                _settings.Save();
            }
            await chosen.Run();
        }

        private ListViewItem CreateSearchItem(SearchEntry entry)
        {
            var faint = (SolidColorBrush)RootGrid.Resources["AppFaintForegroundBrush"];
            string kind = Localization.T(entry.Kind switch
            {
                SearchKind.Page => "Search.Page",
                SearchKind.Function => "Search.Function",
                SearchKind.Setting => "Search.Setting",
                SearchKind.Update => "Search.Update",
                _ => "Search.Program"
            });

            var row = new Grid { ColumnSpacing = UiMetrics.SpaceMd };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(new FontIcon
            {
                Glyph = entry.Glyph,
                FontSize = 16,
                Foreground = (SolidColorBrush)RootGrid.Resources["AppAccentBrushLight"]
            });
            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            texts.Children.Add(new TextBlock { Text = entry.Title, TextTrimming = TextTrimming.CharacterEllipsis });
            if (entry.Detail.Length > 0)
                texts.Children.Add(new TextBlock
                {
                    Text = entry.Detail,
                    FontSize = 12,
                    Foreground = faint,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
            Grid.SetColumn(texts, 1);
            row.Children.Add(texts);
            var tag = new TextBlock
            {
                Text = entry.Shortcut.Length > 0 ? $"{kind}  ·  {entry.Shortcut}" : kind,
                FontSize = 12,
                Foreground = faint,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(tag, 2);
            row.Children.Add(tag);

            var item = new ListViewItem
            {
                Content = row,
                Tag = entry,
                MinHeight = 44,
                Padding = new Thickness(12, 5, 12, 5),
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            };
            AutomationProperties.SetName(item, string.Join(", ",
                new[] { entry.Title, entry.Detail, kind }.Where(text => text.Length > 0)));
            return item;
        }
    }
}
