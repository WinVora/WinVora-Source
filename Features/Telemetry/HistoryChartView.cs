using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Linq;
using Windows.Foundation;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace WinVora
{
    // Eine beschriftete Verlaufskurve mit Skala, Hilfslinien und Kennzahlen.
    internal sealed class HistoryChartView
    {
        private readonly TextBlock _title;
        private readonly TextBlock _current;
        private readonly TextBlock _summary;
        private readonly TextBlock _top;
        private readonly TextBlock _bottom;
        private readonly TextBlock _empty;
        private readonly Canvas _canvas = new() { Height = 96 };
        private readonly Path _line;
        private readonly Path _area;
        private readonly Path _grid;
        private TelemetrySeries? _series;
        private bool _isLoad;
        private double _scaleBottom, _scaleTop = 100;

        public Border Root { get; }

        public HistoryChartView(ResourceDictionary resources)
        {
            var muted = (SolidColorBrush)resources["AppMutedForegroundBrush"];
            var faint = (SolidColorBrush)resources["AppFaintForegroundBrush"];
            _title = new TextBlock { FontSize = 14, Foreground = muted };
            _current = new TextBlock { Style = GlassMaterial.Style("WinVoraNumberStyle"), FontSize = 36, Foreground = (SolidColorBrush)resources["AppForegroundBrush"] };
            _summary = new TextBlock { FontSize = 12, Foreground = muted, TextWrapping = TextWrapping.Wrap };
            _top = new TextBlock { FontSize = 11, Foreground = faint, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -7, 0, 0) };
            _bottom = new TextBlock { FontSize = 11, Foreground = faint, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, -7) };
            _empty = new TextBlock
            {
                FontSize = 12, Foreground = muted, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            _grid = new Path { Stroke = (SolidColorBrush)resources["AppOverlay22"], StrokeThickness = 1 };
            _line = new Path
            {
                StrokeThickness = 2,
                StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            };
            _area = new Path { Opacity = 0.14 };
            _canvas.Children.Add(_grid);
            _canvas.Children.Add(_area);
            _canvas.Children.Add(_line);
            _canvas.SizeChanged += (_, __) => Draw();

            var header = new StackPanel { Children = { _title, _current } };

            var plot = new Grid { ColumnSpacing = UiMetrics.SpaceSm, Margin = new Thickness(0, 7, 0, 7) };
            plot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            plot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
            plot.Children.Add(_canvas);
            plot.Children.Add(_empty);
            Grid.SetColumn(_top, 1);
            Grid.SetColumn(_bottom, 1);
            plot.Children.Add(_top);
            plot.Children.Add(_bottom);

            var content = new StackPanel { Spacing = UiMetrics.SpaceSm };
            content.Children.Add(header);
            content.Children.Add(plot);
            content.Children.Add(_summary);
            Root = new Border
            {
                Style = GlassMaterial.Style("WinVoraTileStyle"),
                Child = content
            };
            Root.ActualThemeChanged += (_, __) => Paint();
        }

        private void Paint()
        {
            bool dark = Root.ActualTheme != ElementTheme.Light;
            var points = _series?.Segments.SelectMany(segment => segment).ToList();
            // Die Temperatur ist keine Auslastung und bleibt in der Akzentfarbe.
            Brush brush = _isLoad && points is { Count: > 0 } ? Sparkline.LoadBrush(points, dark, 0xFF) : new SolidColorBrush(ThemeTones.AccentText(dark));
            _line.Stroke = brush;
            _area.Fill = brush;
        }

        public void Update(string title, bool isLoad, TelemetrySeries series, string unit, double scaleBottom, double scaleTop, string emptyText)
        {
            _series = series;
            _isLoad = isLoad;
            Paint();
            _scaleBottom = scaleBottom;
            _scaleTop = scaleTop;
            _title.Text = title;
            _current.Text = series.Current is { } current ? $"{current:0} {unit}" : "–";
            _top.Text = $"{scaleTop:0} {unit}";
            _bottom.Text = $"{scaleBottom:0}";
            bool hasData = series.Average != null;
            _summary.Text = hasData
                ? Localization.F("Chart.Summary", series.Minimum, series.Average, series.Maximum, unit)
                : "";
            _empty.Text = hasData ? "" : emptyText;
            AutomationProperties.SetName(Root, hasData ? $"{title}: {_current.Text}. {_summary.Text}" : $"{title}: {emptyText}");
            Draw();
        }

        private void Draw()
        {
            double width = _canvas.ActualWidth, height = _canvas.ActualHeight;
            if (_series == null || width <= 0 || height <= 0) return;

            var grid = new GeometryGroup();
            foreach (double part in new[] { 0, 0.5, 1 })
                grid.Children.Add(new LineGeometry { StartPoint = new Point(0, part * height), EndPoint = new Point(width, part * height) });
            _grid.Data = grid;

            double span = Math.Max(1, _scaleTop - _scaleBottom);
            Point Map(TelemetryPoint point) => new(point.X * width,
                height - Math.Clamp((point.Value - _scaleBottom) / span, 0, 1) * height);
            PathGeometry geometry = new(), area = new();
            foreach (var segment in _series.Segments)
            {
                var figure = new PathFigure { StartPoint = Map(segment[0]), IsFilled = false };
                var line = new PolyLineSegment();
                foreach (TelemetryPoint point in segment) line.Points.Add(Map(point));
                figure.Segments.Add(line);
                geometry.Figures.Add(figure);

                var below = new PolyLineSegment();
                foreach (TelemetryPoint point in segment) below.Points.Add(Map(point));
                below.Points.Add(new Point(segment[^1].X * width, height));
                area.Figures.Add(new PathFigure { StartPoint = new Point(segment[0].X * width, height), IsClosed = true, Segments = { below } });
            }
            _area.Data = area;
            _line.Data = geometry;
        }
    }
}
