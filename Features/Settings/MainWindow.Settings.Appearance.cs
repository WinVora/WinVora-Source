using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private (Border Card, StackPanel Content) CreateAppearanceSettings(Grid root)
        {
            var card = MakeSettingsCard(Localization.T("Settings.Appearance"), out var cardContent);

            // Farbschema: dem Windows-Modus folgen oder fest hell/dunkel.
            var colorSchemeCombo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
            PreventClosedComboBoxWheelChange(colorSchemeCombo);
            var colorSchemeOptions = new (string Value, string De, string En)[]
            {
                ("System", "System", "System"),
                ("Dark", "Dunkel", "Dark"),
                ("Light", "Hell", "Light")
            };
            foreach (var option in colorSchemeOptions)
            {
                var preview = new Ellipse
                {
                    Width = 12,
                    Height = 12,
                    Stroke = (SolidColorBrush)RootGrid.Resources["AppOverlay30"],
                    StrokeThickness = 1,
                    Fill = new SolidColorBrush(option.Value switch
                    {
                        "Dark" => Microsoft.UI.Colors.Black,
                        "Light" => Microsoft.UI.Colors.White,
                        _ => Windows.UI.Color.FromArgb(0xFF, 0x6C, 0x5C, 0xE7)
                    })
                };
                var optionContent = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9 };
                optionContent.Children.Add(preview);
                optionContent.Children.Add(new TextBlock
                {
                    Text = Localization.CurrentLanguage == "en" ? option.En : option.De
                });
                colorSchemeCombo.Items.Add(new ComboBoxItem { Content = optionContent, Tag = option.Value });
            }
            colorSchemeCombo.SelectedIndex = Math.Max(0,
                Array.FindIndex(colorSchemeOptions, option => option.Value == _settings.ColorScheme));
            colorSchemeCombo.SelectionChanged += (_, __) =>
            {
                if (colorSchemeCombo.SelectedItem is ComboBoxItem item && item.Tag is string scheme)
                {
                    _settings.ColorScheme = scheme;
                    ApplyConfiguredColorScheme();
                    root.RequestedTheme = _isDarkTheme ? ElementTheme.Dark : ElementTheme.Light;
                }
            };
            cardContent.Children.Add(MakeLabeledControl(Localization.T("Settings.ColorScheme"), colorSchemeCombo));

            // Mica-Hintergrund
            var micaToggle = new ToggleSwitch
            {
                Header = Localization.T("Settings.UseMica"),
                IsOn = _settings.UseMica,
                OnContent = Localization.T("Settings.On"),
                OffContent = Localization.T("Settings.Off")
            };
            micaToggle.Toggled += (_, __) =>
            {
                _settings.UseMica = micaToggle.IsOn;
                _settings.Save();
                ApplyGlass();
            };
            cardContent.Children.Add(micaToggle);

            // Glaseffekt der Bedienebene
            var glassCombo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
            PreventClosedComboBoxWheelChange(glassCombo);
            foreach (GlassLevel level in new[] { GlassLevel.Off, GlassLevel.Subtle, GlassLevel.Strong })
                glassCombo.Items.Add(new ComboBoxItem { Content = Localization.T($"Settings.Glass.{level}"), Tag = level });
            glassCombo.SelectedIndex = (int)GlassRules.FromIntensity(_settings.GlassIntensity);
            ToolTipService.SetToolTip(glassCombo, Localization.T("Settings.Glass.Hint"));
            AutomationProperties.SetHelpText(glassCombo, Localization.T("Settings.Glass.Hint"));
            glassCombo.SelectionChanged += (_, __) =>
            {
                if (glassCombo.SelectedItem is not ComboBoxItem { Tag: GlassLevel level }) return;
                _settings.GlassIntensity = GlassRules.ToIntensity(level);
                _settings.Save();
                ApplyGlass();
            };
            cardContent.Children.Add(MakeLabeledControl(Localization.T("Settings.Glass"), glassCombo));

            // Animationsumfang statt eines missverständlichen Ein/Aus-Schalters.
            var animationCombo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
            PreventClosedComboBoxWheelChange(animationCombo);
            var animationOptions = new (string Value, string De, string En)[]
            {
                ("Full", "Voll", "Full"),
                ("Reduced", "Reduziert", "Reduced"),
                ("Off", "Aus", "Off")
            };
            foreach (var option in animationOptions)
                animationCombo.Items.Add(new ComboBoxItem
                {
                    Content = Localization.CurrentLanguage == "en" ? option.En : option.De,
                    Tag = option.Value
                });
            animationCombo.SelectedIndex = Math.Max(0, Array.FindIndex(animationOptions, option => option.Value == _settings.AnimationMode));
            animationCombo.SelectionChanged += (_, __) =>
            {
                if (animationCombo.SelectedItem is ComboBoxItem item && item.Tag is string mode)
                {
                    _settings.AnimationMode = mode;
                    _settings.Save();
                }
            };
            cardContent.Children.Add(MakeLabeledControl(Localization.T("Settings.Animations"), animationCombo));
            return (card, cardContent);
        }
    }
}
