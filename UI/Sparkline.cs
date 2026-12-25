using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Linq;
using Windows.Foundation;
using Windows.UI;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace WinVora
{
    // Weiche Kurve am unteren Rand einer Karte. Die genauen Werte mit Skala
    // stehen auf der Seite „Leistung“, hier zählt nur der Eindruck.
    public sealed partial class Sparkline : Grid
    {
        private readonly Path _area = new(), _line = new() { StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round };
        private IReadOnlyList<TelemetryPoint> _points = [];
        private double _top = 100;

        public Sparkline()
        {
            IsHitTestVisible = false;
            AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
            Children.Add(_area);
            Children.Add(_line);
            SizeChanged += (_, __) => Draw();
            ActualThemeChanged += (_, __) => Paint();
            Loaded += (_, __) => Paint();
        }

        internal void Update(TelemetrySeries series)
        {
            _points = series.Segments.SelectMany(segment => segment).ToList();
            _top = TelemetryHistory.GetLoadScale(series.Maximum);
            Paint();
            Draw();
        }

        // Jede Stelle der Kurve trägt die Farbe ihres Werts, die Fläche die des letzten.
        private void Paint()
        {
            if (_points.Count == 0) return;
            bool dark = ActualTheme != ElementTheme.Light;
            Color now = ThemeTones.Load(_points[^1].Value, dark);
            _area.Fill = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0), EndPoint = new Point(0, 1),
                GradientStops = { new GradientStop { Offset = 0, Color = Faded(now, 0x40) }, new GradientStop { Offset = 1, Color = Faded(now, 0) } }
            };
            _line.Stroke = LoadBrush(_points, dark, 0x40);
        }

        // Waagerechter Verlauf über alle Messwerte, links mit der angegebenen Deckkraft.
        internal static LinearGradientBrush LoadBrush(IReadOnlyList<TelemetryPoint> points, bool dark, byte startAlpha)
        {
            var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            double first = points[0].X, span = Math.Max(1e-6, points[^1].X - first);
            int step = Math.Max(1, points.Count / 40);
            for (int index = 0; index < points.Count; index += step) Add(points[index]);
            Add(points[^1]);
            return brush;

            void Add(TelemetryPoint point)
            {
                double part = points.Count == 1 ? 1 : (point.X - first) / span;
                brush.GradientStops.Add(new GradientStop
                {
                    Offset = part, Color = Faded(ThemeTones.Load(point.Value, dark), (byte)(startAlpha + (255 - startAlpha) * part))
                });
            }
        }

        private static Color Faded(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);

        private void Draw()
        {
            double width = ActualWidth, height = ActualHeight;
            if (width <= 0 || height <= 0 || _points.Count == 0) return;
            _line.Data = Curve(width, height, closed: false);
            _area.Data = Curve(width, height, closed: true);
        }

        private PathGeometry Curve(double width, double height, bool closed)
        {
            // Die Kurve füllt immer die ganze Breite, auch kurz nach dem Start.
            double first = _points[0].X, span = Math.Max(1e-6, _points[^1].X - first);
            List<Point> points = _points.Count == 1
                ? [new Point(0, Y(_points[0])), new Point(width, Y(_points[0]))]
                : _points.Select(point => new Point((point.X - first) / span * width, Y(point))).ToList();
            double Y(TelemetryPoint point) => height - 2 - Math.Clamp(point.Value / _top, 0, 1) * (height - 8);

            var figure = new PathFigure { StartPoint = closed ? new Point(0, height) : points[0], IsClosed = closed, IsFilled = closed };
            if (closed) figure.Segments.Add(new LineSegment { Point = points[0] });
            for (int index = 1; index < points.Count; index++)
            {
                // Waagerechte Anfasser: weich, aber nie über einen Messwert hinaus.
                double middle = (points[index - 1].X + points[index].X) / 2;
                figure.Segments.Add(new BezierSegment
                {
                    Point1 = new Point(middle, points[index - 1].Y), Point2 = new Point(middle, points[index].Y), Point3 = points[index]
                });
            }
            if (closed) figure.Segments.Add(new LineSegment { Point = new Point(width, height) });
            return new PathGeometry { Figures = { figure } };
        }
    }
}
