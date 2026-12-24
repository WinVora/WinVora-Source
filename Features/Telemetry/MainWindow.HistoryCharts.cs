using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private static readonly int[] HistoryRanges = { 5, 15, 60 };
        private readonly List<HistoryChartView> _historyCharts = new();
        private readonly List<(RadioButton Button, int Minutes)> _historyRangeButtons = new();
        private Grid? _historyChartGrid;
        private TextBlock? _historyHint;
        private int _historyRangeMinutes = 5;

        private void BuildHistoryCharts()
        {
            var header = new Grid { ColumnSpacing = UiMetrics.SpaceMd };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            HistoryChartsPanel.Children.Remove(HistoryCard);
            header.Children.Add(HistoryCard);
            var ranges = new StackPanel { Orientation = Orientation.Horizontal, Spacing = UiMetrics.SpaceMd };
            foreach (int minutes in HistoryRanges)
            {
                var button = new RadioButton { GroupName = "HistoryRange", MinWidth = 0, IsChecked = minutes == _historyRangeMinutes };
                button.Checked += (_, __) =>
                {
                    _historyRangeMinutes = minutes;
                    UpdateHistoryCharts();
                };
                _historyRangeButtons.Add((button, minutes));
                ranges.Children.Add(button);
            }
            Grid.SetColumn(ranges, 1);
            header.Children.Add(ranges);
            HistoryChartsPanel.Children.Add(header);

            _historyChartGrid = new Grid { ColumnSpacing = UiMetrics.SpaceMd, RowSpacing = UiMetrics.SpaceMd };
            for (int index = 0; index < 4; index++)
            {
                var chart = new HistoryChartView(RootGrid.Resources);
                _historyCharts.Add(chart);
                _historyChartGrid.Children.Add(chart.Root);
            }
            _historyChartGrid.SizeChanged += (_, args) => ArrangeHistoryCharts(args.NewSize.Width);
            ArrangeHistoryCharts(0);
            HistoryChartsPanel.Children.Add(_historyChartGrid);

            _historyHint = new TextBlock
            {
                Margin = new Thickness(UiMetrics.TextInset, 0, UiMetrics.TextInset, 0),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"]
            };
            HistoryChartsPanel.Children.Add(_historyHint);
        }

        // Zwei Kurven nebeneinander, bei schmalem Fenster eine pro Zeile.
        private void ArrangeHistoryCharts(double width)
        {
            if (_historyChartGrid is not { } grid) return;
            int columns = width is > 0 and < 560 ? 1 : 2;
            if (grid.ColumnDefinitions.Count == columns) return;
            grid.ColumnDefinitions.Clear();
            grid.RowDefinitions.Clear();
            for (int index = 0; index < columns; index++)
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int index = 0; index < _historyCharts.Count; index++)
            {
                if (index % columns == 0) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                Grid.SetColumn(_historyCharts[index].Root, index % columns);
                Grid.SetRow(_historyCharts[index].Root, index / columns);
            }
        }

        private void ApplyHistoryChartLanguage()
        {
            foreach (var (button, minutes) in _historyRangeButtons)
            {
                button.Content = Localization.F("Chart.Minutes", minutes);
                AutomationProperties.SetName(button, Localization.F("Chart.RangeName", minutes));
            }
            if (_historyHint != null) _historyHint.Text = Localization.T("Chart.Hint");
            UpdateHistoryCharts();
        }

        private void UpdateDashboardCurves()
        {
            if (_hiddenInTray || _currentPageKey != "Übersicht") return;
            long now = Environment.TickCount64;
            foreach (var (curve, metric) in new[]
            {
                (HealthCpuSpark, TelemetryMetric.Cpu), (HealthRamSpark, TelemetryMetric.Ram), (HealthGpuSpark, TelemetryMetric.Gpu)
            })
                curve.Update(TelemetryHistory.Shared.GetSeries(metric, now, TimeSpan.FromMinutes(3)));
        }

        private void UpdateHistoryCharts()
        {
            if (_historyCharts.Count < 4 || _hiddenInTray || UsagePanel.Visibility != Visibility.Visible) return;
            long now = Environment.TickCount64;
            var range = TimeSpan.FromMinutes(_historyRangeMinutes);
            TelemetrySeries Series(TelemetryMetric metric) => TelemetryHistory.Shared.GetSeries(metric, now, range);
            string waiting = Localization.T("Chart.Waiting");

            void Load(int index, string title, TelemetryMetric metric)
            {
                TelemetrySeries series = Series(metric);
                _historyCharts[index].Update(title, metric, series, "%", 0, TelemetryHistory.GetLoadScale(series.Maximum), waiting);
            }
            Load(0, Localization.T("Stat.Cpu"), TelemetryMetric.Cpu);
            Load(1, Localization.T("Stat.Ram"), TelemetryMetric.Ram);
            Load(2, Localization.T("Stat.Gpu"), TelemetryMetric.Gpu);

            // Die CPU-Temperatur gibt Windows meist nur mit Administratorrechten her.
            TelemetrySeries temperature = Series(TelemetryMetric.CpuTemperature);
            string title = Localization.T("Chart.CpuTemperature");
            if (temperature.Average == null)
            {
                temperature = Series(TelemetryMetric.GpuTemperature);
                title = Localization.T(temperature.Average == null ? "Chart.Temperature" : "Chart.GpuTemperature");
            }
            _historyCharts[3].Update(title, TelemetryMetric.GpuTemperature, temperature, "°C", 20, 100, Localization.T("Chart.NoTemperature"));
        }
    }
}
