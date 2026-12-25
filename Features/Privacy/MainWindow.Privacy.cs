using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace WinVora
{
    // Reiter „Datenschutz“: wer Kamera, Mikrofon und Standort zuletzt benutzt hat.
    public sealed partial class MainWindow
    {
        private const int PrivacyRows = 6;
        private readonly StackPanel _privacyPanel = new() { Spacing = UiMetrics.SpaceLg, Visibility = Visibility.Collapsed };
        private readonly HashSet<PrivacyKind> _privacyExpanded = new();

        private async Task RenderPrivacyAsync()
        {
            IReadOnlyList<PrivacyReport> reports = await Task.Run(PrivacyAccess.Read, _startupCancellation.Token);
            if (_currentPageKey != "Privacy") return;
            _privacyPanel.Children.Clear();
            foreach (PrivacyReport report in reports) _privacyPanel.Children.Add(CreatePrivacyTile(report));
            TextBlock note = CreateMutedText(Localization.T("Privacy.Note"));
            note.FontSize = 12;
            note.Margin = new Thickness(UiMetrics.TextInset, 0, UiMetrics.TextInset, 0);
            _privacyPanel.Children.Add(note);
        }

        private Border CreatePrivacyTile(PrivacyReport report)
        {
            string name = Localization.T($"Privacy.{report.Kind}");
            var content = new StackPanel { Spacing = UiMetrics.SpaceMd };
            var header = new Grid { ColumnSpacing = UiMetrics.SpaceMd };
            foreach (GridLength width in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto })
                header.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            header.Children.Add(new FontIcon
            {
                FontSize = 20, Foreground = (SolidColorBrush)RootGrid.Resources["AppAccentBrushLight"],
                Glyph = report.Kind switch { PrivacyKind.Camera => "\uE722", PrivacyKind.Microphone => "\uE720", _ => "\uE81D" }
            });
            var texts = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            texts.Children.Add(CreateFeatureHeading(name));
            texts.Children.Add(CreateMutedText(Localization.T(!report.Enabled ? "Privacy.Off" : !report.DesktopEnabled ? "Privacy.DesktopOff" : "Privacy.On")));
            Grid.SetColumn(texts, 1);
            header.Children.Add(texts);
            Button settings = CreateActionButton(Localization.T(report.Enabled ? "Privacy.TurnOff" : "Privacy.OpenSettings"), OpenAddress(PrivacyAccess.SettingsAddress(report.Kind)));
            settings.VerticalAlignment = VerticalAlignment.Center;
            AutomationProperties.SetName(settings, $"{name}: {settings.Content}");
            Grid.SetColumn(settings, 2);
            header.Children.Add(settings);
            content.Children.Add(header);

            if (report.Programs.Count == 0) content.Children.Add(CreateMutedText(Localization.T("Privacy.Unused")));
            bool all = _privacyExpanded.Contains(report.Kind);
            foreach (PrivacyProgram program in report.Programs.Take(all ? int.MaxValue : PrivacyRows)) content.Children.Add(CreatePrivacyRow(program));
            if (report.Programs.Count > PrivacyRows)
            {
                var more = new HyperlinkButton
                {
                    Content = all ? Localization.T("Privacy.Less") : Localization.F("Privacy.More", report.Programs.Count - PrivacyRows)
                };
                AutomationProperties.SetName(more, $"{name}: {more.Content}");
                more.Click += (_, __) =>
                {
                    if (!_privacyExpanded.Remove(report.Kind)) _privacyExpanded.Add(report.Kind);
                    int index = _privacyPanel.Children.IndexOf(_privacyPanel.Children.First(tile => (tile as FrameworkElement)?.Tag is PrivacyKind kind && kind == report.Kind));
                    _privacyPanel.Children[index] = CreatePrivacyTile(report);
                };
                content.Children.Add(more);
            }
            Border card = CommonUiBuilder.CreateCard(content);
            card.Tag = report.Kind;
            return card;
        }

        private Grid CreatePrivacyRow(PrivacyProgram program)
        {
            var row = new Grid { ColumnSpacing = UiMetrics.SpaceMd };
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var name = new TextBlock { Text = program.Name, FontSize = 14, TextTrimming = TextTrimming.CharacterEllipsis };
            ToolTipService.SetToolTip(name, program.Use.Id);
            row.Children.Add(name);
            var time = new TextBlock
            {
                FontSize = 14,
                Text = program.Use.InUse ? Localization.T("Privacy.Now") : FormatWhen(program.Use.LastUtc.ToLocalTime()),
                Foreground = (SolidColorBrush)RootGrid.Resources[program.Use.InUse ? "AppWarningBrush" : "AppMutedForegroundBrush"]
            };
            Grid.SetColumn(time, 1);
            row.Children.Add(time);
            return row;
        }

        private static string FormatWhen(DateTime time) =>
            time.Date == DateTime.Today ? Localization.F("Features.TodayAt", time.ToString("t", FeatureCulture))
            : time.Date == DateTime.Today.AddDays(-1) ? Localization.F("Features.YesterdayAt", time.ToString("t", FeatureCulture))
            : time.ToString("d", FeatureCulture);
    }
}
