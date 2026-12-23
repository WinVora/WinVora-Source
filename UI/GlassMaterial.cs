using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Linq;
using Windows.Foundation;
using Windows.UI;

namespace WinVora
{
    // Stellt die zentralen Glas-Ressourcen aus App.xaml auf die gewünschte Stufe.
    // Alle Fenster, Dialoge und Menüs teilen sich diese Pinsel und ändern sich mit.
    internal static class GlassMaterial
    {
        private static readonly string[] AcrylicKeys =
        {
            "WinVoraGlassBrush", "InfoBarErrorSeverityBackgroundBrush", "InfoBarWarningSeverityBackgroundBrush",
            "InfoBarSuccessSeverityBackgroundBrush", "InfoBarInformationalSeverityBackgroundBrush"
        };

        // Die Pinsel stehen im zusammengeführten Wörterbuch hinter den WinUI-Vorgaben.
        private static readonly Lazy<ResourceDictionary> Source = new(() =>
            Application.Current.Resources.MergedDictionaries.First(dictionary =>
                dictionary.ThemeDictionaries.TryGetValue("Light", out object? light) &&
                light is ResourceDictionary theme && theme.ContainsKey("WinVoraGlassPanelBrush")));

        public static void Apply(GlassLevel level)
        {
            foreach (bool dark in new[] { true, false })
            {
                if (!Source.Value.ThemeDictionaries.TryGetValue(dark ? "Default" : "Light", out object? found) ||
                    found is not ResourceDictionary theme) continue;

                bool glass = level != GlassLevel.Off;
                bool strong = level == GlassLevel.Strong;
                var (tint, luminosity) = GlassRules.Acrylic(level, dark);
                foreach (string key in AcrylicKeys)
                {
                    if (theme[key] is not AcrylicBrush acrylic) continue;
                    acrylic.AlwaysUseFallback = !glass;
                    acrylic.TintOpacity = tint;
                    acrylic.TintLuminosityOpacity = luminosity;
                }

                // Die Seitenleiste hat nur den Fensterhintergrund hinter sich. Dort
                // reicht eine durchscheinende Fläche, den Unschärfeteil liefert Mica.
                if (theme["WinVoraGlassPanelBrush"] is SolidColorBrush panel)
                    panel.Color = (glass, dark) switch
                    {
                        (false, true) => Color.FromArgb(0xFF, 0x1C, 0x1B, 0x20),
                        (false, false) => Color.FromArgb(0xFF, 0xFB, 0xFA, 0xFD),
                        _ => ThemeTones.Panel(dark, strong)
                    };
                if (theme["WinVoraGlassStatusBrush"] is SolidColorBrush status)
                    status.Color = ThemeTones.AccentSurface(dark);

                // Menüs zeichnet Windows selbst mit Acryl; nur ohne Glas deckt WinVora sie ab.
                if (theme["MenuFlyoutPresenterBackground"] is SolidColorBrush menu)
                    menu.Color = glass ? Color.FromArgb(0, 0, 0, 0) : dark ? Color.FromArgb(0xFF, 0x24, 0x23, 0x28) : Color.FromArgb(0xFF, 0xF8, 0xF8, 0xF8);
            }
        }

        // Eigene Rahmen der Glasflächen, die bei der Randbereinigung erhalten bleiben.
        public static bool IsSurface(Border border) =>
            border.Style != null && (ReferenceEquals(border.Style, Style("WinVoraGlassPanelStyle")) ||
                                     ReferenceEquals(border.Style, Style("WinVoraGlassBarStyle")) ||
                                     ReferenceEquals(border.Style, Style("WinVoraGlassStatusStyle")) ||
                                     ReferenceEquals(border.Style, Style("WinVoraGlassPillStyle")));

        public static Style Style(string key) => (Style)Application.Current.Resources[key];
    }

    internal static class DialogExtensions
    {
        // Dialoge hängen nicht unter dem Fensterinhalt und kennen dessen
        // Farbschema sonst nicht, zum Beispiel WinVora hell bei dunklem Windows.
        public static IAsyncOperation<ContentDialogResult> ShowThemedAsync(this ContentDialog dialog)
        {
            if (dialog.RequestedTheme == ElementTheme.Default && dialog.XamlRoot?.Content is FrameworkElement root)
                dialog.RequestedTheme = root.ActualTheme;
            dialog.CornerRadius = new CornerRadius(UiMetrics.PanelRadius);
            // Die Knopfzeile bringt denselben Hintergrund noch einmal mit. Glas auf
            // Glas würde dort dunkler wirken als der Rest des Dialogs.
            bool Refine()
            {
                // Je nach Darstellung hängt der Aufbau am Dialog oder im Popup.
                var popups = VisualTreeHelper.GetOpenPopupsForXamlRoot(dialog.XamlRoot);
                DependencyObject? Part(string name)
                {
                    DependencyObject? part = FindByName(dialog, name);
                    foreach (var popup in popups)
                        part ??= popup.Child == null ? null : FindByName(popup.Child, name);
                    return part;
                }
                if (Part("CommandSpace") is not Grid row) return false;
                row.Background = null;
                foreach (string name in new[] { "PrimaryButton", "SecondaryButton", "CloseButton" })
                    if (Part(name) is Button button) button.CornerRadius = new CornerRadius(UiMetrics.PillRadius);
                // Statt der Linie aus der Vorlage dieselbe weiche Kante wie überall.
                if (Part("BackgroundElement") is Border surface &&
                    Application.Current.Resources["WinVoraEdgeThickness"] is Thickness edge)
                {
                    surface.BorderThickness = edge;
                    SoftEdge.SetKind(surface, EdgeKind.Glass);
                }
                return true;
            }
            // Weicht das Farbschema von Windows ab oder wechselt es bei offenem Dialog,
            // setzt die Vorlage ihre eigenen Werte danach noch einmal.
            void RefineLater() => dialog.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => Refine());
            // Beim Öffnen ist die Vorlage nicht immer schon aufgebaut. Dann beim
            // nächsten Layoutdurchlauf erneut versuchen, bis die Teile da sind.
            void LayoutUpdated(object? sender, object args)
            {
                if (!Refine()) return;
                dialog.LayoutUpdated -= LayoutUpdated;
                RefineLater();
            }
            dialog.Opened += (_, __) => dialog.LayoutUpdated += LayoutUpdated;
            dialog.Closed += (_, __) => dialog.LayoutUpdated -= LayoutUpdated;
            dialog.ActualThemeChanged += (_, __) => RefineLater();
            return dialog.ShowAsync();
        }

        private static DependencyObject? FindByName(DependencyObject root, string name)
        {
            for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, index);
                if (child is FrameworkElement element && element.Name == name) return child;
                if (FindByName(child, name) is { } found) return found;
            }
            return null;
        }
    }
}
