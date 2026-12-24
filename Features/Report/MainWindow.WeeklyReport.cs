using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ToolkitControls = CommunityToolkit.WinUI.Controls;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private PcStateSnapshot? _pcCurrentState;
        private IReadOnlyList<PcStateSnapshot> _pcStateHistory = Array.Empty<PcStateSnapshot>();

        private WeeklyReport CreateWeeklyReport()
        {
            DateTime now = DateTime.UtcNow;
            PcStateDifference? difference = _pcCurrentState is { } current &&
                PcStateHistory.FindBaseline(_pcStateHistory, current, now) is { } baseline
                    ? PcStateHistory.Compare(baseline, current)
                    : null;
            return WeeklyReportBuilder.Build(_settings.ActivityLog, _changeLog.Records, difference, now);
        }

        private void RenderWeeklyReport()
        {
            WeeklyReport report = CreateWeeklyReport();
            var muted = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"];
            WeeklyReportPanel.Children.Clear();

            var header = new Grid { ColumnSpacing = UiMetrics.SpaceLg };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var titles = new StackPanel { Spacing = UiMetrics.SpaceXs, Margin = new Thickness(UiMetrics.TextInset, 0, 0, 0) };
            titles.Children.Add(new TextBlock
            {
                Text = Localization.T("Week.Title"),
                Style = (Style)Application.Current.Resources["WinVoraSectionTitleStyle"],
                Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundBrush"]
            });
            titles.Children.Add(new TextBlock
            {
                Text = WeeklyReportBuilder.Intro(report),
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                Foreground = muted
            });
            header.Children.Add(titles);
            var save = new Button { Content = Localization.T("Week.Save"), VerticalAlignment = VerticalAlignment.Center };
            save.Click += async (_, __) => await SaveWeeklyReportAsync(save);
            Grid.SetColumn(save, 1);
            header.Children.Add(save);
            WeeklyReportPanel.Children.Add(header);

            var rows = ListGroup.Create();
            foreach (WeeklyReportRow row in report.Rows)
                rows.Children.Add(new ToolkitControls.SettingsCard
                {
                    Header = row.Title,
                    Description = WeeklyReportBuilder.Shorten(row.Details),
                    HeaderIcon = new FontIcon { Glyph = row.Glyph },
                    MinHeight = 60,
                    Content = new TextBlock
                    {
                        Text = row.Value,
                        TextWrapping = TextWrapping.Wrap,
                        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                        Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundBrush"]
                    }
                });
            WeeklyReportPanel.Children.Add(rows);
            foreach (string note in report.Notes)
                WeeklyReportPanel.Children.Add(new TextBlock
                {
                    Text = note,
                    FontSize = 12,
                    Margin = new Thickness(UiMetrics.TextInset, 0, UiMetrics.TextInset, 0),
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = muted
                });
        }

        private async Task SaveWeeklyReportAsync(Button button)
        {
            button.IsEnabled = false;
            try
            {
                if (await ReportExportService.SaveAsync(this, $"WinVora-Wochenbericht-{DateTime.Now:yyyyMMdd}", "HTML", ".html",
                        WeeklyReportBuilder.ToHtml(CreateWeeklyReport())))
                    ShowInfo(Localization.T("Week.Saved"), InfoBarSeverity.Success);
            }
            catch (Exception ex)
            {
                Logger.LogError("Wochenbericht speichern", ex);
                ShowInfo(Localization.T("Week.SaveFailed"), InfoBarSeverity.Error);
            }
            finally { button.IsEnabled = true; }
        }
    }
}
