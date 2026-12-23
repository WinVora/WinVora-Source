using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Linq;

namespace WinVora
{
    // Zeigt aufeinanderfolgende Zeilen einer Liste als eine Gruppe: außen große
    // Rundungen, dazwischen nur eine feine Fuge. Ausgeblendete Zeilen zählen nicht.
    internal static class ListGroup
    {
        public static StackPanel Create()
        {
            var panel = new StackPanel();
            Attach(panel);
            return panel;
        }

        public static void Attach(StackPanel panel)
        {
            panel.Spacing = UiMetrics.ListGap;
            panel.SizeChanged += (_, __) => Refresh(panel);
        }

        // Nach neuem Füllen oder Filtern aufrufen, weil die Höhe dabei gleich bleiben kann.
        public static void Refresh(StackPanel panel)
        {
            var visible = panel.Children.Where(child => child.Visibility == Visibility.Visible).ToList();
            for (int index = 0; index < visible.Count; index++)
            {
                if (!IsRow(visible[index])) continue;
                double top = index == 0 || !IsRow(visible[index - 1]) ? UiMetrics.CardRadius : UiMetrics.ListInnerRadius;
                double bottom = index == visible.Count - 1 || !IsRow(visible[index + 1]) ? UiMetrics.CardRadius : UiMetrics.ListInnerRadius;
                var radius = new CornerRadius(top, top, bottom, bottom);
                if (visible[index] is Border border && border.CornerRadius != radius) border.CornerRadius = radius;
                else if (visible[index] is Control control && control.CornerRadius != radius) control.CornerRadius = radius;
            }
        }

        private static bool IsRow(UIElement element) => element is Border or Control;
    }
}
