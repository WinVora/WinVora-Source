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
        // Drei Farbtöne innerhalb der App-Akzentfamilie (Violett-Blau), damit
        // der Hintergrund zur restlichen Oberfläche passt statt wie ein
        // beliebiger Regenbogen zu wirken.
        private static readonly Windows.UI.Color AccentColorPrimary = Windows.UI.Color.FromArgb(0xFF, 0x6C, 0x5C, 0xE7);

        private static readonly Windows.UI.Color AccentColorLight = Windows.UI.Color.FromArgb(0xFF, 0x8B, 0x7C, 0xF6);

        // Startet die Glas-Balken-Animation erst, wenn der Startbildschirm
        // wirklich im sichtbaren Baum geladen ist - vorher (z.B. direkt im
        // Konstruktor) läuft die Storyboard-Animation praktisch ins Leere,
        // weil das Element noch nicht "live" ist.
        private void StartupOverlay_Loaded(object sender, RoutedEventArgs e)
        {
            // Erst ab dem wirklich gerenderten Overlay messen. Die vorherige
            // Messung begann bereits beim Erzeugen des Fensters und ein Teil der
            // Mindestzeit verstrich dadurch unsichtbar während der XAML-Initialisierung.
            _startupOverlayLifetime.Restart();
            if (_settings.AnimationMode == "Off") return;
            StartStartupGlassBarAnimation();
        }

        // Erzeugt und startet mehrere Liquid-Glass-Bänder, die über den ganzen
        // Startbildschirm verteilt in unterschiedlichen Größen, auf leicht
        // unterschiedlichen Diagonal-Wegen und zeitlich versetzt durchlaufen.
        private void StartStartupGlassBarAnimation()
        {
            // Hex-Grid-Hintergrund: ein Wabenmuster aus dünnen Sechsecken.
            // Die Umriss-Linien selbst leuchten in einer Lila-Welle, die von
            // links nach rechts durchs ganze Netz läuft (siehe AnimateHexGlow).
            // Keine zusätzlichen Lichtstreifen mehr darüber - die wirkten
            // eher störend als stimmig.
            BuildHexGridBackground();
        }

        // Baut ein Wabenraster aus dünnen Sechseck-Umrissen, das den ganzen
        // Startbildschirm abdeckt. Jede Zelle bekommt ihre eigene, leicht
        // versetzte Puls-Animation (Opacity rauf/runter), damit das Muster
        // insgesamt lebendig wirkt statt wie ein statisches Bild.
        private void BuildHexGridBackground()
        {
            _startupHexStoryboard?.Stop();
            StartupGlassBandsHost.Children.Clear();

            // Größere Zellen reduzieren die Anzahl der XAML-Polygone deutlich
            // und senken damit CPU-/GPU-Last des kurzen Startbildschirms.
            const double hexSize = 48;
            double hexWidth = hexSize * 2;
            double hexHeight = Math.Sqrt(3) * hexSize;
            double colSpacing = hexWidth * 0.75;
            double rowSpacing = hexHeight;

            // Nur die tatsächlich sichtbare Fläche plus eine Zelle Reserve
            // aufbauen. Das frühere feste 74x40-Raster erzeugte fast 3.000
            // XAML-Elemente und machte das Verschieben des Fensters unnötig
            // teuer.
            double overlayWidth = Math.Max(StartupOverlay.ActualWidth, this.Bounds.Width);
            double overlayHeight = Math.Max(StartupOverlay.ActualHeight, this.Bounds.Height);
            try
            {
                // Das Raster von Anfang an für die komplette Arbeitsfläche bauen.
                // Beim Vergrößern des Fensters werden dadurch bereits vorhandene,
                // weiter animierte Waben sichtbar, ohne die Animation neu zu starten.
                var display = Microsoft.UI.Windowing.DisplayArea.GetFromPoint(
                    AppWindow.Position,
                    Microsoft.UI.Windowing.DisplayAreaFallback.Primary);
                overlayWidth = Math.Max(overlayWidth, display.WorkArea.Width);
                overlayHeight = Math.Max(overlayHeight, display.WorkArea.Height);
            }
            catch
            {
                // Die aktuelle Fenstergröße bleibt ein sicherer Fallback.
            }
            if (overlayWidth <= 0) overlayWidth = 1200;
            if (overlayHeight <= 0) overlayHeight = 720;
            // Kein BitmapCache: dessen beim Start festgelegte Fläche wuchs beim
            // Live-Resize nicht mit und ließ die Waben scheinbar stehen bleiben.
            StartupGlassBandsHost.CacheMode = null;

            int cols = Math.Max(1, (int)Math.Ceiling(overlayWidth / colSpacing) + 2);
            int rows = Math.Max(1, (int)Math.Ceiling(overlayHeight / rowSpacing) + 2);
            double gridWidth = (cols - 1) * colSpacing + hexWidth;
            double gridHeight = (rows - 1) * rowSpacing + rowSpacing + hexHeight / 2;

            // BUGFIX: Vorher war der Start-Offset fest verdrahtet (-120,-120),
            // unabhängig von der tatsächlichen Fenstergröße - dadurch saß das
            // Logo nicht wirklich in der Mitte des Musters, sondern mehr am
            // linken Rand. Jetzt wird das Raster anhand der ECHTEN Größe des
            // Startbildschirms (StartupOverlay.ActualWidth/Height) mittig
            // ausgerichtet: Rastermitte = Fenstermitte.
            // BUGFIX: StartupOverlay.ActualWidth/Height spiegelte beim Loaded-
            // Event offenbar noch nicht die echte Fenstergröße wider (Grid mit
            // ColumnSpan über die "*"-Spalte war zu diesem Zeitpunkt evtl. noch
            // nicht final aufgelöst) - das Raster saß dadurch weit außerhalb
            // der Mitte, nur ein Randstreifen war sichtbar. this.Bounds (die
            // tatsächliche Fenstergröße) ist an dieser Stelle zuverlässiger.
            double startOffsetX = (overlayWidth - gridWidth) / 2;
            double startOffsetY = (overlayHeight - gridHeight) / 2;

            // Beide Farbschemata verwenden dieselbe sichtbare Leuchtstärke.
            // Zuvor war der dunkle Modus absichtlich stark gedimmt (0x18/0x36),
            // wodurch die Animation gegenüber dem Hellmodus fast verschwand.
            const byte baseStrokeAlpha = 0x48;
            const byte baseFillAlpha = 0x12;
            const byte haloAlpha = 0x48;
            var sharedStrokeBrush = new SolidColorBrush(
                Windows.UI.Color.FromArgb(baseStrokeAlpha, AccentColorPrimary.R, AccentColorPrimary.G, AccentColorPrimary.B));
            var sharedFillBrush = new SolidColorBrush(
                Windows.UI.Color.FromArgb(baseFillAlpha, AccentColorPrimary.R, AccentColorPrimary.G, AccentColorPrimary.B));
            var glowStrokeBrush = new SolidColorBrush(
                Windows.UI.Color.FromArgb(0xFF, AccentColorLight.R, AccentColorLight.G, AccentColorLight.B));
            var glowHaloBrush = new SolidColorBrush(
                Windows.UI.Color.FromArgb(haloAlpha, AccentColorPrimary.R, AccentColorPrimary.G, AccentColorPrimary.B));
            var transparentFillBrush = new SolidColorBrush(Microsoft.UI.Colors.Transparent);

            // Mehrere deckungsgleiche Leuchtebenen teilen die Waben in
            // unregelmäßige Bereiche. Die Ebenen pulsieren zeitversetzt, sodass
            // einzelne zusammenhängende Fugen wie Lava aufglühen, ohne dass ein
            // sichtbarer Lichtbalken in eine feste Richtung läuft.
            var glowCanvases = Enumerable.Range(0, 4)
                .Select(_ => new Canvas
                {
                    Width = overlayWidth,
                    Height = overlayHeight,
                    Opacity = 0.08,
                    IsHitTestVisible = false
                })
                .ToArray();

            for (int col = 0; col < cols; col++)
            {
                double x = startOffsetX + col * colSpacing;
                double yOffset = (col % 2 == 0) ? 0 : rowSpacing / 2;

                for (int row = 0; row < rows; row++)
                {
                    double y = startOffsetY + row * rowSpacing + yOffset;

                    var hex = CreateHexCell(hexSize, sharedStrokeBrush, sharedFillBrush);
                    Canvas.SetLeft(hex, x);
                    Canvas.SetTop(hex, y);
                    StartupGlassBandsHost.Children.Add(hex);

                    // Breiter, transparenter Schein plus scharfer heller Kern:
                    // Dadurch wirken die Fugen wie violett glühendes Material
                    // zwischen nahezu schwarzen Wabenflächen.
                    var glowHaloHex = CreateHexCell(hexSize, glowHaloBrush, transparentFillBrush, 7.5);
                    Canvas.SetLeft(glowHaloHex, x);
                    Canvas.SetTop(glowHaloHex, y);
                    int glowGroup = Math.Abs((col / 3) * 11 + (row / 2) * 7 + col * row) % glowCanvases.Length;
                    glowCanvases[glowGroup].Children.Add(glowHaloHex);

                    var glowHex = CreateHexCell(hexSize, glowStrokeBrush, transparentFillBrush, 2.2);
                    Canvas.SetLeft(glowHex, x);
                    Canvas.SetTop(glowHex, y);
                    glowCanvases[glowGroup].Children.Add(glowHex);
                }
            }

            foreach (var glowCanvas in glowCanvases)
                StartupGlassBandsHost.Children.Add(glowCanvas);
            StartSharedHexAnimation(glowCanvases);
        }

        // Ein einzelnes Sechseck: dünner Umriss (per SolidColorBrush, wird für
        // den Leucht-Effekt separat animiert), ganz leichte Füllung.
        private Microsoft.UI.Xaml.Shapes.Polygon CreateHexCell(
            double size,
            SolidColorBrush strokeBrush,
            SolidColorBrush fillBrush,
            double strokeThickness = 1.4)
        {
            var points = new PointCollection();
            for (int i = 0; i < 6; i++)
            {
                double angle = Math.PI / 180 * (60 * i);
                points.Add(new Point(size + size * Math.Cos(angle), size + size * Math.Sin(angle)));
            }

            // Dunkler Startzustand: bewusst sehr niedrige Deckkraft, damit die
            // Linien dort, wo die Welle gerade NICHT ist, deutlich dunkel und
            // fast unsichtbar wirken - starker Kontrast zum hellen Leuchten.
            return new Microsoft.UI.Xaml.Shapes.Polygon
            {
                Points = points,
                Width = size * 2,
                Height = size * 2,
                Stroke = strokeBrush,
                StrokeThickness = strokeThickness,
                Fill = fillBrush
            };
        }

        // Lässt mehrere unregelmäßige Wabengruppen zeitversetzt aufglühen.
        // Das ergibt einen organischen Lava-Effekt ohne feste Laufrichtung.
        private void StartSharedHexAnimation(Canvas[] glowCanvases)
        {
            _startupHexStoryboard = new Microsoft.UI.Xaml.Media.Animation.Storyboard();
            for (int i = 0; i < glowCanvases.Length; i++)
            {
                bool reduced = _settings.AnimationMode == "Reduced";
                double cycleSeconds = reduced ? 9.0 : 6.0;
                double peak = reduced ? 0.34 : 0.78;
                var pulseAnimation = new Microsoft.UI.Xaml.Media.Animation.DoubleAnimationUsingKeyFrames
                {
                    Duration = TimeSpan.FromSeconds(cycleSeconds),
                    BeginTime = TimeSpan.FromSeconds(i * (cycleSeconds / glowCanvases.Length)),
                    RepeatBehavior = Microsoft.UI.Xaml.Media.Animation.RepeatBehavior.Forever,
                    EnableDependentAnimation = true
                };
                pulseAnimation.KeyFrames.Add(new Microsoft.UI.Xaml.Media.Animation.SplineDoubleKeyFrame
                { KeyTime = TimeSpan.Zero, Value = 0.02 });
                pulseAnimation.KeyFrames.Add(new Microsoft.UI.Xaml.Media.Animation.SplineDoubleKeyFrame
                { KeyTime = TimeSpan.FromSeconds(0.65), Value = peak });
                pulseAnimation.KeyFrames.Add(new Microsoft.UI.Xaml.Media.Animation.SplineDoubleKeyFrame
                { KeyTime = TimeSpan.FromSeconds(1.35), Value = 0.02 });
                pulseAnimation.KeyFrames.Add(new Microsoft.UI.Xaml.Media.Animation.DiscreteDoubleKeyFrame
                { KeyTime = TimeSpan.FromSeconds(cycleSeconds), Value = 0.02 });

                Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTarget(pulseAnimation, glowCanvases[i]);
                Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTargetProperty(pulseAnimation, "Opacity");
                _startupHexStoryboard.Children.Add(pulseAnimation);
            }
            _startupHexStoryboard.Begin();
        }

        private void ApplyStartupOverlayTheme(bool dark)
        {
            StartupOverlay.Background = new SolidColorBrush(dark
                ? Windows.UI.Color.FromArgb(0xFF, 0x14, 0x14, 0x16)
                : Windows.UI.Color.FromArgb(0xFF, 0xF8, 0xF6, 0xFC));
            StartupBrandText.Foreground = new SolidColorBrush(dark
                ? Microsoft.UI.Colors.White
                : Windows.UI.Color.FromArgb(0xFF, 0x18, 0x16, 0x20));
            StartupStatusCard.Background = new SolidColorBrush(dark
                ? Windows.UI.Color.FromArgb(0xCC, 0x18, 0x18, 0x1D)
                : Windows.UI.Color.FromArgb(0xF5, 0xFF, 0xFF, 0xFF));
            StartupStatusCard.BorderBrush = new SolidColorBrush(dark
                ? Windows.UI.Color.FromArgb(0x35, 0x6C, 0x5C, 0xE7)
                : Windows.UI.Color.FromArgb(0x80, 0x6C, 0x5C, 0xE7));
            StartupStatusCard.BorderThickness = dark ? new Thickness(1) : new Thickness(1.5);
            StartupStatusText.Foreground = new SolidColorBrush(dark
                ? Windows.UI.Color.FromArgb(0xFF, 0xF2, 0xF2, 0xF5)
                : Windows.UI.Color.FromArgb(0xFF, 0x2A, 0x27, 0x31));
            StartupProgressText.Foreground = new SolidColorBrush(dark
                ? Windows.UI.Color.FromArgb(0xBF, 0xFF, 0xFF, 0xFF)
                : Windows.UI.Color.FromArgb(0xB8, 0x2A, 0x27, 0x31));
        }

        private void HideStartupOverlay()
        {
            // Das Hauptfenster unter dem noch vollständig sichtbaren Overlay auf
            // seine endgültige Größe bringen. So erscheint niemals kurz der
            // Hauptinhalt in der kleinen Startfenstergröße.
            if (_postStartupWindowRect is { } targetRect)
            {
                AppWindow.MoveAndResize(targetRect);
                _postStartupWindowRect = null;
            }

            var animation = new Microsoft.UI.Xaml.Media.Animation.DoubleAnimation
            {
                From = 1,
                To = 0,
                Duration = TimeSpan.FromMilliseconds(UiMetrics.MotionDurationMs)
            };

            var storyboard = new Microsoft.UI.Xaml.Media.Animation.Storyboard();
            Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTarget(animation, StartupOverlay);
            Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTargetProperty(animation, "Opacity");
            storyboard.Children.Add(animation);

            storyboard.Completed += (_, __) =>
            {
                _startupHexStoryboard?.Stop();
                _startupHexStoryboard = null;

                if (AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
                {
                    presenter.IsResizable = true;
                    presenter.IsMaximizable = true;
                }

                DispatcherQueue.TryEnqueue(() =>
                {
                    StartupOverlay.Visibility = Visibility.Collapsed;
                    StartupGlassBandsHost.Children.Clear();
                });
            };
            storyboard.Begin();
            if (FullMotion && _currentPageKey == "Übersicht") RunUpDashboardValues();
        }
    }
}
