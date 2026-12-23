using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;

namespace WinVora
{
    // Zeigt den weichen Hintergrund aus AmbientRules in einem Fenster. Er steht
    // still und wird nur nach Größen-, Farbschema- oder Stufenwechsel neu berechnet.
    internal sealed class AmbientBackground
    {
        private static readonly List<AmbientBackground> Active = new();
        private static bool _dark = true, _visible = true;
        private static double _strength = 1;

        private readonly FrameworkElement _host;
        private readonly Image _image = new() { Stretch = Stretch.Fill, IsHitTestVisible = false };
        private readonly DispatcherQueueTimer _settle;
        private int _version;
        private (int Width, int Height, bool Dark, double Strength) _drawn;

        private AmbientBackground(FrameworkElement host)
        {
            _host = host;
            _settle = host.DispatcherQueue.CreateTimer();
            _settle.Interval = TimeSpan.FromMilliseconds(160);
            _settle.IsRepeating = false;
            _settle.Tick += (_, __) => Draw();
        }

        public static void Attach(Grid root)
        {
            var background = new AmbientBackground(root);
            Grid.SetRowSpan(background._image, Math.Max(1, root.RowDefinitions.Count));
            Grid.SetColumnSpan(background._image, Math.Max(1, root.ColumnDefinitions.Count));
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(background._image,
                Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            root.Children.Insert(0, background._image);
            Active.Add(background);
            root.Loaded += (_, __) =>
            {
                if (!Active.Contains(background)) Active.Add(background);
                background.Draw();
            };
            root.Unloaded += (_, __) => Active.Remove(background);
            // Beim Ziehen am Fensterrand streckt sich das Bild, danach wird es scharf.
            root.SizeChanged += (_, __) => background._settle.Start();
        }

        public static void Refresh(bool dark, GlassLevel level, bool visible)
        {
            _dark = dark;
            _strength = AmbientRules.Strength(level);
            _visible = visible;
            foreach (AmbientBackground background in Active.ToArray()) background.Draw();
        }

        private async void Draw()
        {
            _image.Visibility = _visible ? Visibility.Visible : Visibility.Collapsed;
            double scale = _host.XamlRoot?.RasterizationScale ?? 0;
            var wanted = (Width: (int)Math.Round(_host.ActualWidth * scale), Height: (int)Math.Round(_host.ActualHeight * scale), Dark: _dark, Strength: _strength);
            if (!_visible || wanted.Width < 1 || wanted.Height < 1 || wanted == _drawn) return;
            int version = ++_version;
            _drawn = wanted;
            try
            {
                byte[] pixels = await Task.Run(() => AmbientRules.Render(wanted.Width, wanted.Height, wanted.Dark, wanted.Strength));
                if (version != _version) return;
                var bitmap = new WriteableBitmap(wanted.Width, wanted.Height);
                pixels.CopyTo(bitmap.PixelBuffer);
                bitmap.Invalidate();
                _image.Source = bitmap;
            }
            catch (Exception ex)
            {
                Logger.LogErrorOnce("Fensterhintergrund zeichnen", ex);
            }
        }
    }
}
