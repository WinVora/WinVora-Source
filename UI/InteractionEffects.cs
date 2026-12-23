using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using System;
using System.Numerics;
using Windows.System;

namespace WinVora
{
    // Einheitliches Verhalten je Fenster: Fokusrahmen nur bei Tastaturbedienung
    // und ein leichtes Nachgeben gedrückter Knöpfe, auch dynamisch erzeugter.
    internal static class InteractionEffects
    {
        private const float PressedScale = 0.97f;

        public static void Attach(UIElement root, Func<bool> fullMotion)
        {
            bool keyboard = false;
            Button? pressed = null;

            void Release()
            {
                if (pressed == null) return;
                pressed.Scale = Vector3.One;
                pressed = null;
            }

            root.AddHandler(UIElement.PreviewKeyDownEvent, new KeyEventHandler((_, args) =>
            {
                if (args.Key is VirtualKey.Tab or VirtualKey.Up or VirtualKey.Down or VirtualKey.Left or VirtualKey.Right
                    or VirtualKey.Enter or VirtualKey.Space or VirtualKey.Home or VirtualKey.End or VirtualKey.F6)
                    keyboard = true;
            }), handledEventsToo: true);

            root.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, args) =>
            {
                keyboard = false;
                Release();
                if (!fullMotion() || FindButton(args.OriginalSource as DependencyObject, root) is not { IsEnabled: true } button) return;
                button.CenterPoint = new Vector3((float)button.ActualWidth / 2, (float)button.ActualHeight / 2, 0);
                button.ScaleTransition ??= new Vector3Transition { Duration = TimeSpan.FromMilliseconds(UiMetrics.MotionDurationMs) };
                button.Scale = new Vector3(PressedScale, PressedScale, 1);
                pressed = button;
            }), handledEventsToo: true);
            foreach (RoutedEvent ended in new[] { UIElement.PointerReleasedEvent, UIElement.PointerCanceledEvent, UIElement.PointerCaptureLostEvent })
                root.AddHandler(ended, new PointerEventHandler((_, __) => Release()), handledEventsToo: true);

            // Nach Start, Seitenwechsel oder Fensterwechsel vergibt WinUI den Fokus
            // selbst und zeichnet den Rahmen auch ohne Tastatur. Der Fokus bleibt
            // erhalten, erst die nächste Navigationstaste zeigt ihn wieder an.
            root.GotFocus += (_, args) =>
            {
                if (!keyboard && args.OriginalSource is Control { FocusState: FocusState.Keyboard or FocusState.Programmatic } control
                    and not TextBox)
                    control.Focus(FocusState.Pointer);
            };
        }

        private static Button? FindButton(DependencyObject? source, UIElement root)
        {
            for (; source != null && !ReferenceEquals(source, root); source = VisualTreeHelper.GetParent(source))
                if (source is Button button) return button;
            return null;
        }
    }

    // Markierung des aktiven Eintrags. Sie liegt hinter den Einträgen und gleitet
    // beim Wechsel zum neuen Ziel, statt dort neu aufzutauchen.
    internal sealed class GlassPill
    {
        private FrameworkElement? _target;
        private float _position;

        public GlassPill(Border surface, FrameworkElement host)
        {
            Surface = surface;
            ElementCompositionPreview.SetIsTranslationEnabled(surface, true);
            surface.VerticalAlignment = VerticalAlignment.Top;
            surface.IsHitTestVisible = false;
            surface.Opacity = 0;
            host.SizeChanged += (_, __) => Place(false);
        }

        public Border Surface { get; }

        public void MoveTo(FrameworkElement? target, bool animate)
        {
            if (ReferenceEquals(target, _target) && Surface.Opacity > 0) return;
            _target = target;
            Place(animate);
        }

        private void Place(bool animate)
        {
            if (_target is not { ActualHeight: > 0 } target)
            {
                Surface.Opacity = 0;
                return;
            }
            float to = target.ActualOffset.Y;
            bool visible = Surface.Opacity > 0;
            Surface.Height = target.ActualHeight;
            Surface.Opacity = 1;
            Visual visual = ElementCompositionPreview.GetElementVisual(Surface);
            if (animate && visible && Math.Abs(_position - to) >= 1)
                Motion.Glide(visual, null, new Vector3(0, to, 0), dampingRatio: 0.8f);
            else
            {
                visual.StopAnimation("Translation");
                visual.Properties.InsertVector3("Translation", new Vector3(0, to, 0));
            }
            _position = to;
        }
    }
}
