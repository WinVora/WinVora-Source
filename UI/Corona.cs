using Microsoft.UI.Composition;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Numerics;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Windows.UI;

namespace WinVora
{
    // Zwei Lichtkränze übereinander, die sich sehr langsam gegeneinander drehen.
    // Die Bilder entstehen einmal, danach ändern sich nur Winkel, Größe und Deckkraft.
    // Bei diesem Tempo genügen wenige Schritte pro Sekunde. Eine Animation mit voller
    // Bildrate sähe gleich aus und kostete ein Vielfaches.
    internal sealed partial class Corona : Grid
    {
        private const int Pixels = 720, StepsPerSecond = 15;
        private readonly DispatcherQueueTimer _timer;
        private readonly Visual _whole, _backVisual, _frontVisual;
        private readonly Image _back = new() { Stretch = Stretch.Fill }, _front = new() { Stretch = Stretch.Fill };
        private (Color Light, bool Dark)? _drawn;
        private double _seconds, _load, _shownLoad;

        public Corona(double ringRadius)
        {
            Width = Height = ringRadius * 2 * CoronaRules.Reach;
            IsHitTestVisible = false;
            Children.Add(_back);
            Children.Add(_front);
            _whole = ElementCompositionPreview.GetElementVisual(this);
            _backVisual = ElementCompositionPreview.GetElementVisual(_back);
            _frontVisual = ElementCompositionPreview.GetElementVisual(_front);
            foreach (Visual visual in new[] { _whole, _backVisual, _frontVisual })
                visual.CenterPoint = new Vector3((float)(Width / 2), (float)(Height / 2), 0);
            _timer = DispatcherQueue.CreateTimer();
            _timer.Interval = TimeSpan.FromSeconds(1d / StepsPerSecond);
            _timer.Tick += (_, __) =>
            {
                _seconds += 1d / StepsPerSecond;
                _shownLoad += (_load - _shownLoad) * 0.06;
                Place();
            };
            Unloaded += (_, __) => _timer.Stop();
            Place();
        }

        public async void Paint(Color light, bool dark)
        {
            if (_drawn == (light, dark)) return;
            _drawn = (light, dark);
            try
            {
                byte[][] images = await Task.Run(() => new[]
                {
                    CoronaRules.Render(Pixels, light, dark, seed: 5), CoronaRules.Render(Pixels, light, dark, seed: 23)
                });
                if (_drawn != (light, dark)) return;
                Show(_back, images[0]);
                Show(_front, images[1]);
            }
            catch (Exception ex)
            {
                Logger.LogErrorOnce("Lichtkranz zeichnen", ex);
            }

            static void Show(Image image, byte[] pixels)
            {
                var bitmap = new WriteableBitmap(Pixels, Pixels);
                pixels.CopyTo(bitmap.PixelBuffer);
                bitmap.Invalidate();
                image.Source = bitmap;
            }
        }

        // Je mehr der PC arbeitet, desto weiter und heller strahlt der Kranz.
        public void SetLoad(double percent)
        {
            _load = Math.Clamp(percent / 100, 0, 1);
            if (_timer.IsRunning) return;
            _shownLoad = _load;
            Place();
        }

        public void SetAlive(bool alive)
        {
            if (alive == _timer.IsRunning) return;
            if (alive) _timer.Start();
            else _timer.Stop();
        }

        private void Place()
        {
            _backVisual.RotationAngleInDegrees = (float)(_seconds * 1.4 % 360);
            _frontVisual.RotationAngleInDegrees = (float)(-_seconds * 1.9 % 360);
            _backVisual.Opacity = (float)(0.78 + 0.22 * Math.Cos(_seconds * Math.Tau / 9));
            _frontVisual.Opacity = (float)(0.73 + 0.27 * Math.Cos(_seconds * Math.Tau / 6.5));
            float scale = (float)(1 + CoronaRules.Growth * _shownLoad);
            _whole.Scale = new Vector3(scale, scale, 1);
            _whole.Opacity = (float)(0.72 + 0.28 * _shownLoad);
        }
    }
}
