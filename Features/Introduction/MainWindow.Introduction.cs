using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Threading.Tasks;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private const int IntroductionSteps = 4;
        private bool _introductionOpen;

        // Erscheint von selbst nur beim allerersten Start. Später öffnet sie nur der Nutzer.
        private async Task ShowIntroductionAsync()
        {
            if (_introductionOpen) return;
            _introductionOpen = true;
            try
            {
                if (!_settings.IntroductionDone)
                {
                    _settings.IntroductionDone = true;
                    _settings.Save();
                }
                await CreateIntroductionDialog().ShowThemedAsync();
            }
            catch (Exception ex)
            {
                // Es kann immer nur ein Dialog offen sein.
                Logger.LogError("Einführung anzeigen", ex);
            }
            finally { _introductionOpen = false; }
        }

        private ContentDialog CreateIntroductionDialog()
        {
            int step = 0;
            var host = new Grid { MinHeight = 270, MinWidth = 420 };
            var dialog = new ContentDialog
            {
                XamlRoot = RootGrid.XamlRoot,
                Content = new ScrollViewer { Content = host, MaxHeight = 430 },
                CloseButtonText = Localization.T("Intro.Skip"),
                DefaultButton = ContentDialogButton.Primary
            };

            void Render()
            {
                dialog.Title = Localization.T($"Intro.Title{step + 1}");
                dialog.PrimaryButtonText = Localization.T(step == IntroductionSteps - 1 ? "Intro.Done" : "Intro.Next");
                dialog.SecondaryButtonText = step == 0 ? "" : Localization.T("Intro.Back");
                dialog.CloseButtonText = step == IntroductionSteps - 1 ? "" : Localization.T("Intro.Skip");
                var panel = new StackPanel { Spacing = UiMetrics.SpaceMd };
                panel.Children.Add(CreateMutedText(Localization.F("Intro.Progress", step + 1, IntroductionSteps)));
                panel.Children.Add(new TextBlock { Text = Localization.T($"Intro.Text{step + 1}"), TextWrapping = TextWrapping.Wrap });
                if (step == 0) AddIntroductionAreas(panel);
                else if (step == 1) panel.Children.Add(CreateMutedText(Localization.T("Intro.SearchExamples")));
                else if (step == 2) AddIntroductionAppearance(panel, dialog);
                host.Children.Clear();
                host.Children.Add(panel);
            }

            dialog.PrimaryButtonClick += (_, args) =>
            {
                if (step == IntroductionSteps - 1) return;
                args.Cancel = true;
                step++;
                Render();
            };
            dialog.SecondaryButtonClick += (_, args) =>
            {
                args.Cancel = true;
                step--;
                Render();
            };
            Render();
            return dialog;
        }

        private void AddIntroductionAreas(StackPanel panel)
        {
            foreach (var (glyph, key) in new[]
            {
                ("\uE895", "Updates"), ("\uE8B7", "Storage"), ("\uE74D", "Programs"), ("\uE9D9", "Check"), ("\uE950", "System")
            })
            {
                var row = new Grid { ColumnSpacing = UiMetrics.SpaceMd };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.Children.Add(new FontIcon
                {
                    Glyph = glyph,
                    FontSize = 18,
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppAccentBrushLight"]
                });
                var text = new TextBlock { Text = Localization.T($"Intro.Area{key}"), TextWrapping = TextWrapping.Wrap };
                Grid.SetColumn(text, 1);
                row.Children.Add(text);
                panel.Children.Add(row);
            }
        }

        // Zeigt die aktuellen Einstellungen. Geändert wird nur, was hier ausgewählt wird.
        private void AddIntroductionAppearance(StackPanel panel, ContentDialog dialog)
        {
            var scheme = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, Header = Localization.T("Settings.ColorScheme") };
            PreventClosedComboBoxWheelChange(scheme);
            foreach (string value in new[] { "System", "Dark", "Light" })
            {
                var item = new ComboBoxItem { Content = Localization.T($"Intro.Scheme{value}"), Tag = value };
                scheme.Items.Add(item);
                if (value == _settings.ColorScheme) scheme.SelectedItem = item;
            }
            scheme.SelectionChanged += (_, __) =>
            {
                if (scheme.SelectedItem is not ComboBoxItem { Tag: string value }) return;
                _settings.ColorScheme = value;
                ApplyConfiguredColorScheme();
                dialog.RequestedTheme = _isDarkTheme ? ElementTheme.Dark : ElementTheme.Light;
            };
            panel.Children.Add(scheme);

            var glass = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, Header = Localization.T("Settings.Glass") };
            PreventClosedComboBoxWheelChange(glass);
            foreach (GlassLevel level in new[] { GlassLevel.Off, GlassLevel.Subtle, GlassLevel.Strong })
                glass.Items.Add(new ComboBoxItem { Content = Localization.T($"Settings.Glass.{level}"), Tag = level });
            glass.SelectedIndex = (int)GlassRules.FromIntensity(_settings.GlassIntensity);
            AutomationProperties.SetHelpText(glass, Localization.T("Settings.Glass.Hint"));
            glass.SelectionChanged += (_, __) =>
            {
                if (glass.SelectedItem is not ComboBoxItem { Tag: GlassLevel level }) return;
                _settings.GlassIntensity = GlassRules.ToIntensity(level);
                _settings.Save();
                ApplyGlass();
            };
            panel.Children.Add(glass);
            panel.Children.Add(CreateMutedText(Localization.T("Settings.Glass.Hint")));
        }
    }
}
