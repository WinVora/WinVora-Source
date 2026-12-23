using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace WinVora
{
    internal static class SettingsUiBuilder
    {
        public static Border CreateSection(string title, ResourceDictionary resources, out StackPanel content)
        {
            content = new StackPanel { Spacing = UiMetrics.SpaceMd };
            content.Children.Add(new TextBlock
            {
                Text = title,
                Style = (Style)Application.Current.Resources["WinVoraSectionTitleStyle"],
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = (SolidColorBrush)resources["AppForegroundBrush"]
            });
            var card = CommonUiBuilder.CreateCard(content, resources);
            card.Tag = title;
            return card;
        }

        private const double SelectionWidth = 260;
        private const double StackedRowWidth = 440;

        // Eine Zeile je Einstellung: links die Bezeichnung, rechts das
        // Bedienelement. Wird es zu schmal, rückt es unter die Bezeichnung.
        public static Grid CreateLabeledControl(string label, FrameworkElement control, ResourceDictionary resources)
        {
            var row = CreateRow(label, resources, out TextBlock text);
            if (control is ComboBox or TimePicker) control.Width = SelectionWidth;
            control.HorizontalAlignment = HorizontalAlignment.Right;
            control.VerticalAlignment = VerticalAlignment.Center;
            if (string.IsNullOrEmpty(AutomationProperties.GetName(control)) && control is Control)
                AutomationProperties.SetName(control, label);
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumn(control, 1);
            row.Children.Add(control);
            row.SizeChanged += (_, args) =>
            {
                bool stacked = args.NewSize.Width < StackedRowWidth;
                Grid.SetRow(control, stacked ? 1 : 0);
                Grid.SetColumn(control, stacked ? 0 : 1);
                Grid.SetColumnSpan(control, stacked ? 2 : 1);
                Grid.SetColumnSpan(text, stacked ? 2 : 1);
                row.RowSpacing = stacked ? UiMetrics.SpaceSm : 0;
                bool selection = control is ComboBox or TimePicker;
                if (selection) control.Width = stacked ? double.NaN : SelectionWidth;
                control.HorizontalAlignment = !stacked ? HorizontalAlignment.Right
                    : selection || control is Panel ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
            };
            return row;
        }

        public static TextBlock CreateGroupTitle(string text, ResourceDictionary resources) => new()
        {
            Text = text,
            FontSize = 12,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Margin = new Thickness(0, UiMetrics.SpaceSm, 0, 0),
            Foreground = (SolidColorBrush)resources["AppAccentBrushLight"]
        };

        // Knöpfe nebeneinander, bei zu wenig Breite untereinander.
        public static Grid CreateButtonRow(params Button[] buttons)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = UiMetrics.SpaceSm };
            foreach (Button button in buttons)
            {
                button.HorizontalAlignment = HorizontalAlignment.Left;
                row.Children.Add(button);
            }
            var host = new Grid();
            host.Children.Add(row);
            host.SizeChanged += (_, args) =>
            {
                double needed = (buttons.Length - 1) * UiMetrics.SpaceSm;
                foreach (Button button in buttons) needed += button.DesiredSize.Width;
                row.Orientation = needed > args.NewSize.Width + 1 ? Orientation.Vertical : Orientation.Horizontal;
            };
            return host;
        }

        // Setzt den Knopf zum Zurücksetzen in die Kopfzeile des Bereichs, statt
        // ihn wie eine weitere Einstellung unten anzuhängen.
        public static void AddHeaderAction(StackPanel content, Button action)
        {
            if (content.Children.Count == 0 || content.Children[0] is not TextBlock title) return;
            content.Children.RemoveAt(0);
            title.VerticalAlignment = VerticalAlignment.Center;
            var header = new Grid { ColumnSpacing = UiMetrics.SpaceMd };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.Children.Add(title);
            Grid.SetColumn(action, 1);
            header.Children.Add(action);
            content.Children.Insert(0, header);
        }

        // Bringt Schalter und Auswahlfelder mit eigener Überschrift in dieselbe
        // Zeilenform. So bleibt der Aufbau in den einzelnen Bereichen einfach.
        public static void ArrangeRows(StackPanel content, ResourceDictionary resources)
        {
            for (int index = 0; index < content.Children.Count; index++)
            {
                switch (content.Children[index])
                {
                    case ToggleSwitch { Header: string label } toggle:
                        content.Children.RemoveAt(index);
                        content.Children.Insert(index, CreateToggleRow(label, toggle, resources));
                        break;
                    case ComboBox { Header: string label } comboBox:
                        content.Children.RemoveAt(index);
                        comboBox.Header = null;
                        content.Children.Insert(index, CreateLabeledControl(label, comboBox, resources));
                        break;
                    case StackPanel nested:
                        ArrangeRows(nested, resources);
                        break;
                }
            }
        }

        private static Grid CreateToggleRow(string label, ToggleSwitch toggle, ResourceDictionary resources)
        {
            var row = CreateRow(label, resources, out TextBlock text);
            object on = toggle.OnContent, off = toggle.OffContent;
            var state = new TextBlock
            {
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = (SolidColorBrush)resources["AppMutedForegroundBrush"]
            };
            // Der Schalter meldet seinen Zustand der Sprachausgabe selbst.
            AutomationProperties.SetAccessibilityView(state, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            void Refresh()
            {
                state.Text = (toggle.IsOn ? on : off) as string ?? "";
                text.Opacity = state.Opacity = toggle.IsEnabled ? 1 : 0.5;
            }
            AutomationProperties.SetName(toggle, label);
            toggle.Header = null;
            toggle.OnContent = toggle.OffContent = null;
            toggle.MinWidth = 0;
            // Ohne eigenen Text bliebe rechts vom Schalter sonst Platz dafür frei.
            toggle.Width = 44;
            toggle.VerticalAlignment = VerticalAlignment.Center;
            toggle.Toggled += (_, __) => Refresh();
            toggle.IsEnabledChanged += (_, __) => Refresh();
            Refresh();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(state, 1);
            Grid.SetColumn(toggle, 2);
            row.Children.Add(state);
            row.Children.Add(toggle);
            return row;
        }

        private static Grid CreateRow(string label, ResourceDictionary resources, out TextBlock text)
        {
            var row = new Grid { ColumnSpacing = UiMetrics.SpaceMd, MinHeight = 36 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            text = new TextBlock
            {
                Text = label,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                Style = (Style)Application.Current.Resources["WinVoraBodyTextStyle"],
                Foreground = (SolidColorBrush)resources["AppForegroundBrush"]
            };
            row.Children.Add(text);
            return row;
        }
    }
}
