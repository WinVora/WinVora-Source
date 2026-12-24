using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace WinVora
{
    public enum EdgeKind { None, Glass, Card, Tile }

    // Legt die weiche Lichtkante aus EdgeTexture über eine abgerundete Fläche. Die
    // Stile in App.xaml schalten sie zentral ein, einzelne Seiten brauchen nichts.
    public static class SoftEdge
    {
        public static readonly DependencyProperty KindProperty = DependencyProperty.RegisterAttached(
            "Kind", typeof(EdgeKind), typeof(SoftEdge), new PropertyMetadata(EdgeKind.None, KindChanged));

        public static EdgeKind GetKind(DependencyObject element) => (EdgeKind)element.GetValue(KindProperty);
        public static void SetKind(DependencyObject element, EdgeKind value) => element.SetValue(KindProperty, value);

        private static readonly Dictionary<(double Radius, double Scale, EdgeLook Look), CompositionNineGridBrush> Brushes = new();
        private static readonly List<WeakReference<FrameworkElement>> Surfaces = new();
        private static GlassLevel _level = GlassLevel.Subtle;
        private static bool _highContrast;

        internal static void Refresh(GlassLevel level, bool highContrast)
        {
            _level = level;
            _highContrast = highContrast;
            Surfaces.RemoveAll(reference => !reference.TryGetTarget(out _));
            foreach (var reference in Surfaces.ToArray())
                if (reference.TryGetTarget(out FrameworkElement? surface) && surface.IsLoaded) Draw(surface);
        }

        private static void KindChanged(DependencyObject element, DependencyPropertyChangedEventArgs args)
        {
            if (element is not (Border or Control)) return;
            var border = (FrameworkElement)element;
            if ((EdgeKind)args.OldValue == EdgeKind.None)
            {
                Surfaces.Add(new WeakReference<FrameworkElement>(border));
                border.Loaded += (sender, _) => Draw((FrameworkElement)sender);
                border.ActualThemeChanged += (sender, _) => Draw((FrameworkElement)sender);
                border.SizeChanged += (sender, _) =>
                {
                    if (ElementCompositionPreview.GetElementChildVisual((FrameworkElement)sender) is SpriteVisual visual) visual.Size = ((FrameworkElement)sender).ActualSize;
                };
                border.RegisterPropertyChangedCallback(border is Border ? Border.CornerRadiusProperty : Control.CornerRadiusProperty, (sender, _) => Draw((FrameworkElement)sender));
            }
            // Bei Dialogen bleibt Loaded manchmal aus, obwohl die Fläche schon gezeigt wird.
            if (border.XamlRoot != null) Draw(border);
        }

        private static CornerRadius Radius(FrameworkElement element) =>
            element is Border border ? border.CornerRadius : ((Control)element).CornerRadius;

        private static void Draw(FrameworkElement border)
        {
            EdgeKind kind = GetKind(border);
            if (kind == EdgeKind.None || _highContrast)
            {
                ElementCompositionPreview.SetElementChildVisual(border, null);
                return;
            }
            // Nicht GetElementVisual: Mit gesetzter Translation, wie sie der Schatten braucht,
            // rechnet WinUI die Lage der Fläche beim Treffertest sonst doppelt. Klicks und
            // Hervorhebung landeten dadurch in der Seitenleiste eine Zeile zu hoch.
            Compositor compositor = CompositionTarget.GetCompositorForCurrentThread();
            double scale = border.XamlRoot?.RasterizationScale ?? 1;
            var visual = ElementCompositionPreview.GetElementChildVisual(border) as SpriteVisual;
            if (visual == null)
            {
                visual = compositor.CreateSpriteVisual();
                ElementCompositionPreview.SetElementChildVisual(border, visual);
                // Ein Bildschirm mit anderer Skalierung braucht ein passendes Bild.
                double drawn = scale;
                var target = new WeakReference<FrameworkElement>(border);
                if (border.XamlRoot is { } root)
                    root.Changed += (sender, _) =>
                    {
                        if (Math.Abs(sender.RasterizationScale - drawn) < 0.01 ||
                            !target.TryGetTarget(out FrameworkElement? surface) || !surface.IsLoaded) return;
                        drawn = sender.RasterizationScale;
                        Draw(surface);
                    };
            }
            // Der Behälter eines Kindvisuals hat keine eigene Größe, eine relative bliebe bei null.
            visual.Size = border.ActualSize;
            visual.Brush = Brush(compositor, Radius(border).TopLeft, scale,
                Look(kind, border.ActualTheme != ElementTheme.Light, _level));
        }

        private static EdgeLook Look(EdgeKind kind, bool dark, GlassLevel level)
        {
            double strength = level switch { GlassLevel.Off => 0.55, GlassLevel.Strong => 1.3, _ => 1 };
            if (kind == EdgeKind.Card) strength *= 0.5;
            else if (kind == EdgeKind.Tile) strength *= 2;
            static EdgeTone White(double alpha) => new(alpha, 0xFF, 0xFF, 0xFF);
            return dark
                ? new EdgeLook(White(0.24 * strength), White(0.10 * strength), White(0.06 * strength))
                : new EdgeLook(White(Math.Min(1, 0.9 * strength)),
                    new EdgeTone(0.20 * strength, 0xB4, 0xB2, 0xBE), new EdgeTone(0.34 * strength, 0xB4, 0xB2, 0xBE));
        }

        private static CompositionNineGridBrush Brush(Compositor compositor, double radius, double scale, EdgeLook look)
        {
            if (Brushes.TryGetValue((radius, scale, look), out var cached)) return cached;
            var (pixels, size) = EdgeTexture.Render(radius, scale, look);
            using var bitmap = new System.Drawing.Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            var data = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, size, size),
                System.Drawing.Imaging.ImageLockMode.WriteOnly, bitmap.PixelFormat);
            System.Runtime.InteropServices.Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
            bitmap.UnlockBits(data);
            var stream = new MemoryStream();
            bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
            stream.Position = 0;

            CompositionSurfaceBrush source = compositor.CreateSurfaceBrush(
                LoadedImageSurface.StartLoadFromStream(stream.AsRandomAccessStream()));
            source.Stretch = CompositionStretch.Fill;
            CompositionNineGridBrush brush = compositor.CreateNineGridBrush();
            brush.Source = source;
            brush.SetInsets(EdgeTexture.Inset(radius, scale));
            brush.SetInsetScales((float)(1 / scale));
            return Brushes[(radius, scale, look)] = brush;
        }
    }
}
