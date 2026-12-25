using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Linq;
using Windows.Foundation;
using Windows.UI;
using Ellipse = Microsoft.UI.Xaml.Shapes.Ellipse;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace WinVora
{
    internal enum RingState { Unknown, Good, Attention }

    // Eine Sonnenfinsternis mit einem Bogen je Prüfung: dunkle Scheibe, heller Rand und
    // dahinter der Lichtkranz, dessen Farbe der Uhrzeit und dessen Weite der Auslastung folgt.
    // Im hellen Design eine weiße Scheibe mit violettem Rand und weichem Schatten.
    public sealed partial class StatusRing : Grid
    {
        private const double Diameter = 208, Stroke = 5, GapDegrees = 9;

        private readonly Corona _corona = new(Diameter / 2 - Stroke);
        private readonly Ellipse _disc = new() { Margin = new Thickness(Stroke), IsHitTestVisible = false };
        private readonly Grid _arcs = new() { IsHitTestVisible = false };
        private RingState[] _states = [RingState.Unknown, RingState.Unknown, RingState.Unknown];
        private double _progress = 1;
        private bool _alarm;
        private TimeSpan _time;

        public StatusRing()
        {
            Width = Height = Diameter;
            // Der Kranz ragt über den Ring hinaus, zählt aber nicht zu seiner Größe.
            _corona.Margin = new Thickness((Diameter - _corona.Width) / 2);
            Children.Add(_corona);
            Children.Add(_disc);
            Children.Add(_arcs);
            Loaded += (_, __) => Draw();
            ActualThemeChanged += (_, __) => Draw();
        }

        // Ein offenes Update färbt nur seinen Bogen, ein echtes Problem das ganze Licht.
        internal void Update(IReadOnlyList<RingState> states, bool alarm)
        {
            if (states.SequenceEqual(_states) && alarm == _alarm) return;
            _states = states.ToArray();
            _alarm = alarm;
            Draw();
        }

        internal void SetTime(DateTime now)
        {
            // Alle zehn Minuten genügt, der Farbverlauf über den Tag ist langsam.
            var time = new TimeSpan(now.Hour, now.Minute / 10 * 10, 0);
            if (time == _time) return;
            _time = time;
            Draw();
        }

        internal void SetLoad(double percent) => _corona.SetLoad(percent);

        internal void SetAlive(bool alive) => _corona.SetAlive(alive);

        internal void Sweep() => Motion.Sweep(this, progress =>
        {
            _progress = progress;
            Draw();
        });

        private static bool HighContrast => new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;

        private void Draw()
        {
            bool dark = ActualTheme != ElementTheme.Light;
            Color warm = ThemeTones.Warning(dark), light = _alarm ? ThemeTones.Alarm(dark) : dark ? CoronaRules.LightAt(_time) : ThemeTones.RingShade;
            _corona.Paint(light, dark);
            _corona.Visibility = _disc.Visibility = HighContrast ? Visibility.Collapsed : Visibility.Visible;
            _disc.Fill = new RadialGradientBrush
            {
                GradientStops =
                {
                    new GradientStop { Offset = 0, Color = dark ? Color.FromArgb(0xF4, 0x05, 0x05, 0x07) : Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF) },
                    new GradientStop { Offset = 0.86, Color = dark ? Color.FromArgb(0xF4, 0x05, 0x05, 0x07) : Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF) },
                    new GradientStop { Offset = 1, Color = dark ? Color.FromArgb(0xE0, 0x12, 0x12, 0x15) : Color.FromArgb(0xF0, 0xFB, 0xF9, 0xF7) }
                }
            };

            _arcs.Children.Clear();
            double share = 360d / _states.Length;
            for (int index = 0; index < _states.Length; index++)
            {
                double from = index * share + GapDegrees / 2, sweep = share - GapDegrees;
                byte track = (byte)(dark ? 0x26 : 0x16);
                byte ink = (byte)(dark ? 0xFF : 0x00);
                Add(from, sweep, new SolidColorBrush(Color.FromArgb(track, ink, ink, ink)), Stroke);
                // Alle Bögen laufen zusammen einmal im Kreis.
                double shown = Math.Clamp(_progress * _states.Length - index, 0, 1);
                if (_states[index] == RingState.Unknown || shown <= 0.01) continue;
                Brush brush = _states[index] == RingState.Attention
                    ? new SolidColorBrush(warm)
                    : new LinearGradientBrush
                    {
                        MappingMode = BrushMappingMode.Absolute,
                        StartPoint = new Point(0, 0),
                        EndPoint = new Point(Diameter, Diameter),
                        GradientStops =
                        {
                            new GradientStop { Offset = 0, Color = ThemeTones.RingLine(light, dark, 0.92) },
                            new GradientStop { Offset = 1, Color = ThemeTones.RingLine(light, dark, 0.45) }
                        }
                    };
                Add(from, sweep * shown, brush, Stroke + 8, dark ? 0.12 : 0.07);
                Add(from, sweep * shown, brush, Stroke);
            }
        }

        private void Add(double from, double sweep, Brush brush, double thickness, double opacity = 1)
        {
            const double center = Diameter / 2, radius = center - Stroke;
            static Point At(double degrees)
            {
                double angle = (degrees - 90) * Math.PI / 180;
                return new Point(center + radius * Math.Cos(angle), center + radius * Math.Sin(angle));
            }
            var figure = new PathFigure { StartPoint = At(from), IsFilled = false };
            figure.Segments.Add(new ArcSegment
            {
                Point = At(from + sweep), Size = new Size(radius, radius),
                IsLargeArc = sweep > 180, SweepDirection = SweepDirection.Clockwise
            });
            _arcs.Children.Add(new Path
            {
                Data = new PathGeometry { Figures = { figure } }, Stroke = brush, StrokeThickness = thickness, Opacity = opacity,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            });
        }
    }
}
