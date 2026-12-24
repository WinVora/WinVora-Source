using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace WinVora
{
    // „Dein Tag“: welche Programme am meisten gerechnet und Speicher belegt haben.
    public sealed partial class MainWindow
    {
        private static readonly TimeSpan DayMeasureInterval = TimeSpan.FromMinutes(1);
        private const int DaySaveEvery = 5, DayRows = 6;

        private readonly DayUsageLog _dayUsage = DayUsageLog.Load(AppDataPaths.File("day-usage.json"));
        private Timer? _dayTimer;
        private int _dayMeasuring, _dayMeasures;
        private string _dayRange = "Today";

        private void ApplyDayMeasuring()
        {
            if (_settings.MeasureDayUsage)
            {
                _dayTimer ??= new Timer(_ => MeasureDay(), null, TimeSpan.FromSeconds(5), DayMeasureInterval);
                return;
            }
            _dayTimer?.Dispose();
            _dayTimer = null;
            _dayUsage.Pause();
        }

        private void RefreshDayMeasuring()
        {
            ApplyDayMeasuring();
            UpdateDashboardDay();
            if (_currentPageKey == "Day") RenderDayReview();
        }

        private void MeasureDay()
        {
            if (Interlocked.Exchange(ref _dayMeasuring, 1) != 0) return;
            try
            {
                _dayUsage.Add(ProcessTimes.Read(), DateTime.Now);
                if (++_dayMeasures % DaySaveEvery == 0) _dayUsage.Save();
                DispatcherQueue.TryEnqueue(() =>
                {
                    if (_hiddenInTray) return;
                    if (_currentPageKey == "Day") RenderDayReview();
                    else if (_currentPageKey == "Übersicht") UpdateDashboardDay();
                });
            }
            catch (Exception ex) { Logger.LogErrorOnce("Verbrauch der Programme messen", ex); }
            finally { Volatile.Write(ref _dayMeasuring, 0); }
        }

        private void StopDayMeasuring()
        {
            _dayTimer?.Dispose();
            _dayTimer = null;
            _dayUsage.Save();
        }

        private DaySummary GetDaySummary(string range) => range switch
        {
            "Yesterday" => _dayUsage.Summarize(DateTime.Today.AddDays(-1), DateTime.Today.AddDays(-1)),
            "Week" => _dayUsage.Summarize(DateTime.Today.AddDays(-6), DateTime.Today),
            _ => _dayUsage.Summarize(DateTime.Today, DateTime.Today)
        };

        private void UpdateDashboardDay()
        {
            LblDashDay.Text = Localization.T("Tab.Day");
            DashDayText.Text = DaySentence();
            _ = ObserveBackgroundTaskAsync(NameDayProgramsAsync(GetDaySummary("Today"), UpdateDashboardDay), "Programmnamen lesen");
        }

        private string DaySentence()
        {
            if (!_settings.MeasureDayUsage) return Localization.T("Day.Off");
            DaySummary today = GetDaySummary("Today");
            return today.Measured < DayUsageLog.Enough || today.ByCpu.Count == 0
                ? Localization.T("Day.Collecting")
                : Localization.F("Day.Sentence", today.ByCpu[0].Label, today.ByCpu[0].CpuShare);
        }

        private async Task RenderDayReviewAsync()
        {
            RenderDayReview();
            await NameDayProgramsAsync(GetDaySummary(_dayRange), () => { if (_currentPageKey == "Day") RenderDayReview(); });
        }

        // Aus „chrome“ wird „Google Chrome“, sobald das Programm einmal läuft.
        private async Task NameDayProgramsAsync(DaySummary summary, Action refresh)
        {
            string[] unnamed = summary.ByCpu.Take(DayRows).Concat(summary.ByRam.Take(DayRows))
                .Where(program => program.Label == program.Key).Select(program => program.Key).Distinct().Where(_dayNamesTried.Add).ToArray();
            if (unnamed.Length == 0) return;
            bool found = await Task.Run(() =>
            {
                bool any = false;
                foreach (string key in unnamed)
                {
                    if (ReadProgramLabel(key) is not { } label || label == key) continue;
                    _dayUsage.SetLabel(key, label);
                    any = true;
                }
                return any;
            });
            if (found) refresh();
        }

        private readonly HashSet<string> _dayNamesTried = new(StringComparer.OrdinalIgnoreCase);

        private static string? ReadProgramLabel(string key)
        {
            foreach (Process process in Process.GetProcessesByName(key))
                using (process)
                    try
                    {
                        string? label = process.MainModule?.FileVersionInfo.FileDescription?.Trim();
                        if (label is { Length: > 1 and <= 40 }) return label;
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
                    {
                        // Geschützte Programme verraten ihren Namen nicht, dann bleibt der Dateiname.
                    }
            return null;
        }

        private void RenderDayReview()
        {
            var foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundBrush"];
            var muted = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"];
            DaySummary summary = GetDaySummary(_dayRange);
            bool enough = summary.Measured >= DayUsageLog.Enough && summary.ByCpu.Count > 0;
            if (DayPanel.Children.Count == 0)
            {
                var ranges = new StackPanel { Orientation = Orientation.Horizontal, Spacing = UiMetrics.SpaceMd, Margin = new Thickness(UiMetrics.TextInset, 0, 0, 0) };
                foreach (string range in new[] { "Today", "Yesterday", "Week" })
                {
                    var button = new RadioButton { GroupName = "DayRange", MinWidth = 0, Tag = range, IsChecked = range == _dayRange };
                    AutomationProperties.SetAutomationId(button, $"DayRange{range}");
                    button.Checked += (_, __) =>
                    {
                        _dayRange = range;
                        _ = ObserveBackgroundTaskAsync(RenderDayReviewAsync(), "Tagesrückblick anzeigen");
                    };
                    ranges.Children.Add(button);
                }
                DayPanel.Children.Add(ranges);
            }
            // Die Auswahl bleibt stehen, sonst ginge beim Aktualisieren der Tastaturfokus verloren.
            foreach (RadioButton button in ((StackPanel)DayPanel.Children[0]).Children.OfType<RadioButton>())
                button.Content = Localization.T($"Day.{button.Tag}");
            while (DayPanel.Children.Count > 1) DayPanel.Children.RemoveAt(1);

            if (!enough)
            {
                DayPanel.Children.Add(EmptyStateUiBuilder.Create("\uE823",
                    Localization.T(!_settings.MeasureDayUsage ? "Day.OffTitle" : _dayRange == "Yesterday" ? "Day.NothingYesterday" : "Day.CollectingTitle"),
                    Localization.T(!_settings.MeasureDayUsage ? "Day.Off" : "Day.Note"), RootGrid.Resources));
                return;
            }

            ProgramShare first = summary.ByCpu[0];
            var hero = new StackPanel
            {
                Spacing = UiMetrics.SpaceSm,
                Children =
                {
                    new TextBlock { Text = Localization.T($"Day.Winner{_dayRange}"), FontSize = 14, Foreground = muted },
                    new TextBlock { Text = first.Label, Style = GlassMaterial.Style("WinVoraNumberStyle"), FontSize = 42, Foreground = foreground, TextTrimming = TextTrimming.CharacterEllipsis },
                    new TextBlock { Text = Localization.F("Day.WinnerDetail", first.CpuShare, FormatMegabytes(first.AverageRamMb)), FontSize = 14, Foreground = muted, TextWrapping = TextWrapping.Wrap }
                }
            };
            DayPanel.Children.Add(new Border { Style = GlassMaterial.Style("WinVoraTileStyle"), Child = hero });

            var columns = new Grid { ColumnSpacing = UiMetrics.SpaceLg, RowSpacing = UiMetrics.SpaceLg };
            columns.Children.Add(CreateDayTile("Day.Cpu", TelemetryMetric.Cpu, summary.ByCpu, program => program.CpuShare,
                program => Localization.F("Day.Percent", program.CpuShare)));
            columns.Children.Add(CreateDayTile("Day.Ram", TelemetryMetric.Ram, summary.ByRam, program => program.AverageRamMb,
                program => $"Ø {FormatMegabytes(program.AverageRamMb)}"));
            columns.SizeChanged += (_, args) => Arrange(args.NewSize.Width);
            Arrange(DayPanel.ActualWidth);
            DayPanel.Children.Add(columns);
            DayPanel.Children.Add(new TextBlock
            {
                Text = Localization.F("Day.Measured", FormatDuration(summary.Measured)) + " " + Localization.T("Day.Note"),
                FontSize = 12, Foreground = muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(UiMetrics.TextInset, 0, UiMetrics.TextInset, 0)
            });

            void Arrange(double width)
            {
                int count = width is > 0 and < 640 ? 1 : 2;
                if (columns.ColumnDefinitions.Count == count) return;
                columns.ColumnDefinitions.Clear();
                columns.RowDefinitions.Clear();
                for (int index = 0; index < count; index++) columns.ColumnDefinitions.Add(new ColumnDefinition());
                for (int index = 0; index < 3 - count; index++) columns.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                Grid.SetColumn((FrameworkElement)columns.Children[1], count - 1);
                Grid.SetRow((FrameworkElement)columns.Children[1], 2 - count);
            }
        }

        private Border CreateDayTile(string titleKey, TelemetryMetric metric, IReadOnlyList<ProgramShare> programs,
            Func<ProgramShare, double> value, Func<ProgramShare, string> text)
        {
            var foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundBrush"];
            var content = new StackPanel { Spacing = 14 };
            content.Children.Add(new TextBlock { Text = Localization.T(titleKey), Style = GlassMaterial.Style("WinVoraSectionTitleStyle"), Foreground = foreground });
            var shown = programs.Take(DayRows).ToList();
            double top = Math.Max(1e-6, shown.Max(value));
            foreach (ProgramShare program in shown)
            {
                var row = new Grid { ColumnSpacing = UiMetrics.SpaceMd, RowSpacing = 6 };
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                row.Children.Add(new TextBlock { Text = program.Label, FontSize = 14, Foreground = foreground, TextTrimming = TextTrimming.CharacterEllipsis });
                var amount = new TextBlock { Text = text(program), FontSize = 14, Foreground = foreground };
                Grid.SetColumn(amount, 1);
                row.Children.Add(amount);
                var bar = new ProgressBar
                {
                    Maximum = top, Value = value(program), MinHeight = 4, CornerRadius = new CornerRadius(2),
                    Foreground = new SolidColorBrush(ThemeTones.Curve(metric, _isDarkTheme)), Background = (SolidColorBrush)RootGrid.Resources["AppOverlay18"]
                };
                AutomationProperties.SetAccessibilityView(bar, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
                Grid.SetRow(bar, 1);
                Grid.SetColumnSpan(bar, 2);
                row.Children.Add(bar);
                content.Children.Add(row);
            }
            return new Border { Style = GlassMaterial.Style("WinVoraTileStyle"), Child = content };
        }

        private static string FormatMegabytes(double megabytes) => StorageService.FormatBytes((long)(megabytes * 1048576));

        private static string FormatDuration(TimeSpan time) => time.TotalHours >= 1
            ? Localization.F("Day.HoursMinutes", (int)time.TotalHours, time.Minutes)
            : Localization.F("Day.Minutes", Math.Max(1, (int)time.TotalMinutes));
    }
}
