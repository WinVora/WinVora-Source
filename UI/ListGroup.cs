using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Linq;

namespace WinVora
{
    // Zeigt die Zeilen einer Liste als einzelne Glaskacheln. Lange Tabellen bleiben mit
    // joined eine Gruppe: außen große Rundungen, dazwischen nur eine feine Fuge.
    // Ausgeblendete Zeilen zählen nicht.
    internal static class ListGroup
    {
        public static StackPanel Create()
        {
            var panel = new StackPanel();
            Attach(panel);
            return panel;
        }

        public static void Attach(StackPanel panel, bool joined = false)
        {
            panel.Spacing = joined ? UiMetrics.ListGap : UiMetrics.TileGap;
            panel.SizeChanged += (_, __) => Refresh(panel);
        }

        // Nach neuem Füllen oder Filtern aufrufen, weil die Höhe dabei gleich bleiben kann.
        public static void Refresh(StackPanel panel)
        {
            bool joined = panel.Spacing == UiMetrics.ListGap;
            var visible = panel.Children.Where(child => child.Visibility == Visibility.Visible).ToList();
            for (int index = 0; index < visible.Count; index++)
            {
                if (!IsRow(visible[index])) continue;
                double top = !joined || index == 0 || !IsRow(visible[index - 1]) ? UiMetrics.RowRadius : UiMetrics.ListInnerRadius;
                double bottom = !joined || index == visible.Count - 1 || !IsRow(visible[index + 1]) ? UiMetrics.RowRadius : UiMetrics.ListInnerRadius;
                var radius = new CornerRadius(top, top, bottom, bottom);
                if (visible[index] is Border border && border.CornerRadius != radius) border.CornerRadius = radius;
                else if (visible[index] is Control control && control.CornerRadius != radius) control.CornerRadius = radius;
                if (!joined && SoftEdge.GetKind(visible[index]) == EdgeKind.None) SoftEdge.SetKind(visible[index], EdgeKind.Card);
            }
        }

        // Größere Kacheln bringen ihre Rundung über den Stil mit.
        private static bool IsRow(UIElement element) => element is Control || element is Border border && border.Style == null;
    }
}
