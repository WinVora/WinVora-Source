using Microsoft.UI.Composition;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;

namespace WinVora
{
    // Kurze, federnde Bewegungen auf dem Compositor. Eine neue Bewegung übernimmt
    // Ort und Tempo der laufenden, deshalb gibt es beim schnellen Wechsel keinen Sprung.
    internal static class Motion
    {
        private const float PageOffset = 18;

        public static void EnterPage(UIElement page)
        {
            Visual visual = ElementCompositionPreview.GetElementVisual(page);
            ElementCompositionPreview.SetIsTranslationEnabled(page, true);
            Compositor compositor = visual.Compositor;
            var fade = compositor.CreateScalarKeyFrameAnimation();
            fade.InsertKeyFrame(0, 0);
            fade.InsertKeyFrame(1, 1, compositor.CreateCubicBezierEasingFunction(new Vector2(0.2f, 0), new Vector2(0.2f, 1)));
            fade.Duration = TimeSpan.FromMilliseconds(UiMetrics.PageFadeMs);
            visual.StartAnimation("Opacity", fade);
            Glide(visual, new Vector3(0, PageOffset, 0), Vector3.Zero, dampingRatio: 0.9f);
        }

        // Blendet die verlassene Seite kurz aus, statt sie hart verschwinden zu lassen.
        public static void SetLeaving(UIElement page, bool animate)
        {
            CompositionAnimation? animation = null;
            if (animate)
            {
                Compositor compositor = ElementCompositionPreview.GetElementVisual(page).Compositor;
                var fade = compositor.CreateScalarKeyFrameAnimation();
                fade.InsertKeyFrame(1, 0);
                fade.Duration = TimeSpan.FromMilliseconds(UiMetrics.PageLeaveMs);
                fade.Target = "Opacity";
                animation = fade;
            }
            ElementCompositionPreview.SetImplicitHideAnimation(page, animation);
        }

        public static void Glide(Visual visual, Vector3? from, Vector3 to, float dampingRatio)
        {
            SpringVector3NaturalMotionAnimation spring = visual.Compositor.CreateSpringVector3Animation();
            spring.InitialValue = from;
            spring.FinalValue = to;
            spring.DampingRatio = dampingRatio;
            spring.Period = TimeSpan.FromMilliseconds(UiMetrics.SpringPeriodMs);
            visual.StartAnimation("Translation", spring);
        }

        // Lässt eine angezeigte Prozentzahl einmal hochlaufen. Kommt währenddessen
        // ein neuer Messwert, gilt sofort dieser.
        public static void CountUp(TextBlock label)
        {
            string final = label.Text;
            if (!final.EndsWith('%') || !double.TryParse(final[..^1], out double target) || target < 2) return;
            string format = final.IndexOfAny(new[] { ',', '.' }) >= 0 ? "0.0" : "0";
            string shown = 0d.ToString(format) + "%";
            label.Text = shown;
            Run(label, () => label.Text == shown, progress => label.Text = shown = progress >= 1 ? final : (target * progress).ToString(format) + "%");
        }

        // Die Karten kommen kurz nacheinander ins Bild statt alle auf einmal.
        public static void EnterInTurn(IEnumerable<UIElement> elements)
        {
            int index = 0;
            foreach (UIElement element in elements)
            {
                if (element.Visibility != Visibility.Visible) continue;
                Visual visual = ElementCompositionPreview.GetElementVisual(element);
                ElementCompositionPreview.SetIsTranslationEnabled(element, true);
                Compositor compositor = visual.Compositor;
                CompositionEasingFunction ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1), new Vector2(0.3f, 1));
                var fade = compositor.CreateScalarKeyFrameAnimation();
                fade.InsertKeyFrame(0, 0);
                fade.InsertKeyFrame(1, 1, ease);
                var rise = compositor.CreateVector3KeyFrameAnimation();
                rise.InsertKeyFrame(0, new Vector3(0, 28, 0));
                rise.InsertKeyFrame(1, Vector3.Zero, ease);
                foreach (KeyFrameAnimation animation in new KeyFrameAnimation[] { fade, rise })
                {
                    animation.Duration = TimeSpan.FromMilliseconds(UiMetrics.CardEnterMs);
                    animation.DelayTime = TimeSpan.FromMilliseconds(UiMetrics.CardStaggerMs * index);
                    animation.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
                }
                visual.StartAnimation("Opacity", fade);
                visual.StartAnimation("Translation", rise);
                index++;
            }
        }

        public static void Sweep(FrameworkElement owner, Action<double> apply)
        {
            apply(0);
            Run(owner, () => true, apply, UiMetrics.RingSweepMs);
        }

        private static void Run(FrameworkElement owner, Func<bool> untouched, Action<double> apply, int durationMs = UiMetrics.CountUpMs)
        {
            DispatcherQueueTimer timer = owner.DispatcherQueue.CreateTimer();
            timer.Interval = TimeSpan.FromMilliseconds(16);
            long start = Stopwatch.GetTimestamp();
            timer.Tick += (_, __) =>
            {
                if (!untouched())
                {
                    timer.Stop();
                    return;
                }
                double part = Math.Min(1, Stopwatch.GetElapsedTime(start).TotalMilliseconds / durationMs);
                apply(1 - Math.Pow(1 - part, 3));
                if (part >= 1) timer.Stop();
            };
            timer.Start();
        }
    }
}
