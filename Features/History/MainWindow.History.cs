using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Linq;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private void HistorySearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_currentPageKey == "History") RenderHistoryPage();
        }

        private void HistoryFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_currentPageKey == "History") RenderHistoryPage();
        }

        private void ApplyHistoryLanguage()
        {
            HistorySearchBox.PlaceholderText = Localization.T("History.Search");
            HistoryClearItem.Text = Localization.T("History.Clear");
            AutomationProperties.SetName(HistoryResultBox, Localization.T("History.Result"));
            AutomationProperties.SetName(HistoryPeriodBox, Localization.T("History.Period"));
            AutomationProperties.SetName(HistoryMoreButton, Localization.T("History.More"));
            ToolTipService.SetToolTip(HistoryMoreButton, Localization.T("History.More"));
            foreach (ComboBoxItem item in HistoryResultBox.Items) item.Content = Localization.T($"History.Result{item.Tag}");
            foreach (ComboBoxItem item in HistoryPeriodBox.Items) item.Content = Localization.T($"History.Period{item.Tag}");
        }

        private async void HistoryClearAll_Click(object sender, RoutedEventArgs e)
        {
            if (_settings.ActivityLog.Count == 0) return;
            if (!await ConfirmAsync(
                Localization.T("History.ClearCompleteHistory"),
                Localization.F("History.AllEntriesWillBePermanently", _settings.ActivityLog.Count),
                Localization.T("History.Clear"),
                respectDeleteConfirmationSetting: false)) return;
            _settings.ActivityLog.Clear();
            _settings.Save();
            RenderHistoryPage();
        }
        private void RenderHistoryPage()
        {
            HistoryListPanel.Children.Clear();
            string historyQuery = HistorySearchBox.Text?.Trim() ?? "";
            string result = (HistoryResultBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "All";
            int days = int.Parse((HistoryPeriodBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "0");
            DateTime from = days == 0 ? DateTime.MinValue : DateTime.Today.AddDays(1 - days);
            var entries = _settings.ActivityLog
                .Where(entry => result == "All" || (string.IsNullOrWhiteSpace(entry.Result) ? "Successful" : entry.Result) == result)
                .Where(entry => string.IsNullOrWhiteSpace(historyQuery) ||
                    entry.TextDe.Contains(historyQuery, StringComparison.OrdinalIgnoreCase) ||
                    entry.TextEn.Contains(historyQuery, StringComparison.OrdinalIgnoreCase) ||
                    (entry.PackageId?.Contains(historyQuery, StringComparison.OrdinalIgnoreCase) ?? false))
                .Where(entry => entry.TimestampUtc.ToLocalTime() >= from)
                .ToList();
            PageSubtitle.Text = Localization.F(entries.Count == 1 ? "History.OneEntry" : "History.Entries", entries.Count);

            DateTime? renderedDay = null;
            foreach (var entry in entries)
            {
                var localTime = entry.TimestampUtc.ToLocalTime();
                if (renderedDay != localTime.Date)
                {
                    renderedDay = localTime.Date;
                    string dayTitle = localTime.Date == DateTime.Today
                        ? Localization.T("History.Today")
                        : localTime.Date == DateTime.Today.AddDays(-1)
                            ? Localization.T("History.Yesterday")
                            : localTime.ToString("D", System.Globalization.CultureInfo.GetCultureInfo(
                                Localization.CultureName));
                    TextBlock heading = CreateGroupHeading(dayTitle);
                    heading.Margin = new Thickness(UiMetrics.TextInset, HistoryListPanel.Children.Count == 0 ? 0 : 16, 0, 6);
                    HistoryListPanel.Children.Add(heading);
                }
                HistoryListPanel.Children.Add(CreateHistoryRow(entry));
            }

            if (entries.Count == 0)
                HistoryListPanel.Children.Add(MakeEmptyState(
                    "\uE81C",
                    Localization.T(_settings.ActivityLog.Count == 0 ? "History.Empty" : "History.NoMatchingEntries"),
                    Localization.T(_settings.ActivityLog.Count == 0 ? "History.EmptyDetail" : "History.ChooseAnotherFilterToSee")));
            ListGroup.Refresh(HistoryListPanel);
        }

        private Border CreateHistoryRow(ActivityLogEntry entry)
        {
            string text = Localization.CurrentLanguage == "en" ? entry.TextEn : entry.TextDe;
            string? savedReport = Localization.CurrentLanguage == "en" ? entry.DetailsEn : entry.DetailsDe;
            string result = string.IsNullOrWhiteSpace(entry.Result) ? "Successful" : entry.Result;
            string details = !string.IsNullOrWhiteSpace(savedReport) ? savedReport.Split('\n')[0] : string.Join(" · ", new[]
            {
                entry.PackageId,
                !string.IsNullOrWhiteSpace(entry.OldVersion) ? $"{entry.OldVersion} → {entry.NewVersion}" : null,
                entry.ExitCode is int exitCode && exitCode != 0 ? $"0x{unchecked((uint)exitCode):X8}" : null
            }.Where(value => !string.IsNullOrWhiteSpace(value)));
            var statusBrush = (SolidColorBrush)RootGrid.Resources[result switch
            {
                "Successful" => "AppSuccessBrush",
                "RestartRequired" or "Unverified" => "AppWarningBrush",
                "Failed" => "AppErrorBrush",
                _ => "AppNeutralStatusBrush"
            }];

            var row = new Grid { ColumnSpacing = UiMetrics.SpaceMd };
            foreach (bool star in new[] { false, true, false, false, false })
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = star ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            void Place(FrameworkElement element, int column)
            {
                element.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(element, column);
                row.Children.Add(element);
            }

            Place(new FontIcon { Glyph = entry.IconGlyph, FontSize = 16, Foreground = statusBrush }, 0);
            var texts = new StackPanel { Spacing = 1 };
            texts.Children.Add(new TextBlock { Text = text, FontSize = 14, TextWrapping = TextWrapping.Wrap });
            if (details.Length > 0) texts.Children.Add(CreateMutedText(details));
            Place(texts, 1);
            // Der Normalfall braucht kein Schild. So fällt auf, was nicht geklappt hat.
            if (result != "Successful")
                Place(new TextBlock { Text = DescribeHistoryResult(result), FontSize = 12, Foreground = statusBrush }, 2);
            Place(new TextBlock
            {
                // Der Tag steht bereits als Überschrift über der Gruppe.
                Text = entry.TimestampUtc.ToLocalTime().ToString("t"),
                FontSize = 12,
                Foreground = (SolidColorBrush)RootGrid.Resources["AppFaintForegroundBrush"]
            }, 3);

            var menu = new MenuFlyout();
            void Add(string key, Action run)
            {
                var item = new MenuFlyoutItem { Text = Localization.T(key) };
                item.Click += (_, __) => run();
                menu.Items.Add(item);
            }
            if (!string.IsNullOrWhiteSpace(savedReport))
                Add("History.OpenSummary", () => _ = ObserveBackgroundTaskAsync(ShowHistoryReportAsync(savedReport), "Abschlussbericht anzeigen"));
            if (result == "Failed" || entry.ExitCode is not null)
                Add("Common.CopyTechnicalDetails", () =>
                {
                    var data = new Windows.ApplicationModel.DataTransfer.DataPackage();
                    data.SetText(DescribeHistoryEntry(entry, Environment.NewLine));
                    Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(data);
                    ShowInfo(Localization.T("Common.TechnicalDetailsCopied"), InfoBarSeverity.Success);
                });
            Add("History.DeleteEntry", () => DeleteHistoryEntry(entry));
            var more = new Button
            {
                Content = new FontIcon { Glyph = "\uE712", FontSize = 14 },
                Width = 34,
                MinHeight = 32,
                Padding = new Thickness(0),
                Flyout = menu
            };
            AutomationProperties.SetName(more, $"{Localization.T("History.More")}: {text}");
            Place(more, 4);

            return new Border
            {
                Padding = new Thickness(18, 8, 12, 8),
                Background = (SolidColorBrush)RootGrid.Resources["AppCardSurfaceBrush"],
                Child = row
            };
        }

        private static string DescribeHistoryResult(string? result) => result switch
        {
            null or "" or "Successful" => Localization.T("History.Successful"),
            "RestartRequired" => Localization.T("Common.RestartRequired"),
            "Cancelled" => Localization.T("History.Cancelled"),
            "Failed" => Localization.T("Common.Failed"),
            "Unverified" => Localization.T("Update.IneffectiveBadge"),
            _ => result
        };

        private static string DescribeHistoryEntry(ActivityLogEntry entry, string separator) => string.Join(separator, new[]
        {
            entry.TimestampUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"),
            Localization.CurrentLanguage == "en" ? entry.TextEn : entry.TextDe,
            DescribeHistoryResult(entry.Result),
            entry.PackageId,
            string.IsNullOrWhiteSpace(entry.OldVersion) ? null : $"{entry.OldVersion} → {entry.NewVersion}",
            entry.ExitCode is int code ? $"Exit-Code 0x{unchecked((uint)code):X8}" : null
        }.Where(value => !string.IsNullOrWhiteSpace(value)));

        private async Task ShowHistoryReportAsync(string report) => await CommonUiBuilder.CreateConfirmation(
            RootGrid.XamlRoot,
            Localization.T("History.UpdateSession"),
            new ScrollViewer { MaxHeight = 430, Content = new TextBlock { Text = report, TextWrapping = TextWrapping.Wrap } },
            null,
            Localization.T("Common.Close")).ShowThemedAsync();

        // Ohne Rückfrage, denn der Hinweis danach bietet „Rückgängig“ an.
        private void DeleteHistoryEntry(ActivityLogEntry entry)
        {
            int previousIndex = _settings.ActivityLog.IndexOf(entry);
            _settings.ActivityLog.Remove(entry);
            _settings.Save();
            RenderHistoryPage();
            ShowUndoInfo(Localization.T("History.HistoryEntryDeleted"), () =>
            {
                _settings.ActivityLog.Insert(Math.Clamp(previousIndex, 0, _settings.ActivityLog.Count), entry);
                _settings.Save();
                RenderHistoryPage();
            });
        }

        private async void ExportHistory_Click(object sender, RoutedEventArgs e)
        {
            var lines = _settings.ActivityLog.Select(entry => DescribeHistoryEntry(entry, " | "));
            if (await ReportExportService.SaveTextAsync(this, $"WinVora-{Localization.T("Nav.History")}-{DateTime.Now:yyyyMMdd}", string.Join(Environment.NewLine, lines)))
                ShowInfo(Localization.T("History.HistoryExported"), InfoBarSeverity.Success);
        }

        private async void ExportSystemReport_Click(object sender, RoutedEventArgs e)
        {
            var s = await EnsureFullSystemSnapshotAsync(_startupCancellation.Token);
            string report = string.Join(Environment.NewLine + Environment.NewLine, new[]
            {
                $"WinVora {Localization.T("History.SystemReport")}",
                Localization.F("History.Created", DateTime.Now.ToString("g")),
                SystemInfoFormatter.Device(s), SystemInfoFormatter.OperatingSystem(s),
                SystemInfoFormatter.Cpu(s, Localization.CurrentLanguage == "en"),
                SystemInfoFormatter.Ram(s, Localization.CurrentLanguage == "en"),
                SystemInfoFormatter.Board(s), SystemInfoFormatter.Security(s),
                Localization.T("History.Graphics") + ":" + Environment.NewLine + SystemInfoFormatter.Gpus(s),
                Localization.T("History.Drives") + ":" + Environment.NewLine + SystemInfoFormatter.Drives(s),
                Localization.T("History.Network") + ":" + Environment.NewLine + SystemInfoFormatter.Network(s),
                Localization.T("History.Battery") + ": " + SystemInfoFormatter.Battery(s)
            });
            if (await ReportExportService.SaveTextAsync(this, $"WinVora-{Localization.T("History.SystemReport")}-{DateTime.Now:yyyyMMdd}", report))
                ShowInfo(Localization.T("History.SystemReportExported"), InfoBarSeverity.Success);
        }
    }
}
