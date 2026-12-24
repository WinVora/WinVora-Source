using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace WinVora
{
    internal static class CommonUiBuilder
    {
        public static Border CreateCard(UIElement child, ResourceDictionary resources,
            double padding = UiMetrics.CardPadding, double cornerRadius = UiMetrics.CardRadius)
        {
            var card = new Border
            {
                CornerRadius = new CornerRadius(cornerRadius),
                Padding = new Thickness(padding),
                Background = (SolidColorBrush)resources["AppCardSurfaceBrush"],
                Child = child
            };
            SoftEdge.SetKind(card, EdgeKind.Card);
            return card;
        }

        // Einheitliche Kopfzeile für aufklappbare Bereiche. Die Beschriftung für
        // die Sprachausgabe setzt Named(), weil der Kopf kein reiner Text ist.
        public static Grid CreateSectionHeader(string glyph, string title, ResourceDictionary resources, string? detail = null)
        {
            var header = new Grid { ColumnSpacing = UiMetrics.SpaceMd };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.Children.Add(new FontIcon
            {
                Glyph = glyph,
                FontSize = 17,
                Foreground = (SolidColorBrush)resources["AppAccentBrushLight"]
            });
            var text = new TextBlock
            {
                Text = title,
                Style = (Style)Application.Current.Resources["WinVoraCardTitleStyle"],
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(text, 1);
            header.Children.Add(text);
            if (!string.IsNullOrEmpty(detail))
            {
                var detailText = new TextBlock
                {
                    Text = detail,
                    FontSize = 13,
                    MaxWidth = 380,
                    TextWrapping = TextWrapping.NoWrap,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Foreground = (SolidColorBrush)resources["AppMutedForegroundBrush"],
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, UiMetrics.SpaceSm, 0)
                };
                Grid.SetColumn(detailText, 2);
                header.Children.Add(detailText);
            }
            return header;
        }

        // Kopf einer auswählbaren Listenzeile: Kästchen in einer festen Spalte,
        // daneben Name und Kurzinfo, damit sich lange Listen überfliegen lassen.
        public static Grid CreateSelectableHeader(CheckBox selection, string title, TextBlock summary, ResourceDictionary resources)
        {
            selection.MinWidth = 0;
            selection.Padding = new Thickness(0);
            selection.VerticalAlignment = VerticalAlignment.Center;
            var header = new Grid { ColumnSpacing = UiMetrics.SpaceMd };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.Children.Add(selection);
            var texts = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            var titleText = new TextBlock
            {
                Text = title,
                FontSize = 15,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap,
                Foreground = (SolidColorBrush)resources["AppForegroundBrush"]
            };
            ToolTipService.SetToolTip(titleText, title);
            texts.Children.Add(titleText);
            summary.FontSize = 12;
            summary.TextWrapping = TextWrapping.Wrap;
            summary.Foreground = (SolidColorBrush)resources["AppMutedForegroundBrush"];
            texts.Children.Add(summary);
            Grid.SetColumn(texts, 1);
            header.Children.Add(texts);
            return header;
        }

        public static Expander Named(this Expander expander, string name)
        {
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(expander, name);
            return expander;
        }

        public static Border CreateStatusBadge(string text, bool warning, ResourceDictionary resources)
        {
            var foreground = warning
                ? (SolidColorBrush)resources["AppWarningBrush"]
                : (SolidColorBrush)resources["AppSuccessBrush"];
            return new Border
            {
                CornerRadius = new CornerRadius(UiMetrics.ControlRadius),
                Padding = new Thickness(UiMetrics.SpaceSm, UiMetrics.SpaceXs,
                    UiMetrics.SpaceSm, UiMetrics.SpaceXs),
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(
                    ThemeTones.BadgeAlpha, foreground.Color.R, foreground.Color.G, foreground.Color.B)),
                Child = new TextBlock
                {
                    Text = text,
                    FontSize = 12,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Foreground = foreground
                }
            };
        }

        public static ContentDialog CreateConfirmation(XamlRoot xamlRoot, string title,
            object content, string? primaryText, string closeText)
        {
            var dialog = new ContentDialog
            {
                XamlRoot = xamlRoot,
                Title = title,
                Content = content,
                PrimaryButtonText = primaryText,
                CloseButtonText = closeText,
                DefaultButton = ContentDialogButton.Close
            };
            dialog.Resources["ContentDialogMinWidth"] = 420d;
            dialog.Resources["ContentDialogMaxWidth"] = 640d;
            return dialog;
        }
    }
}
