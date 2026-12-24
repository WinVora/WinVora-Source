using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using System;
using System.Collections.Generic;
using System.Linq;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private (Border Card, StackPanel Content) CreateAppearanceSettings(Grid root)
        {
            var card = MakeSettingsCard(Localization.T("Settings.Appearance"), out var content);
            AddSettingChoice(content, "Settings.ColorScheme", _settings.ColorScheme,
                new[] { "System", "Dark", "Light" }.Select(scheme => (scheme, CreateSchemeOption(scheme))), scheme =>
                {
                    _settings.ColorScheme = scheme;
                    ApplyConfiguredColorScheme();
                    root.RequestedTheme = _isDarkTheme ? ElementTheme.Dark : ElementTheme.Light;
                });
            var glass = AddSettingChoice(content, "Settings.Glass", GlassRules.FromIntensity(_settings.GlassIntensity),
                new[] { GlassLevel.Off, GlassLevel.Subtle, GlassLevel.Strong }.Select(level => (level, (object)Localization.T($"Settings.Glass.{level}"))), level =>
                {
                    _settings.GlassIntensity = GlassRules.ToIntensity(level);
                    ApplyGlass();
                });
            ToolTipService.SetToolTip(glass, Localization.T("Settings.Glass.Hint"));
            AutomationProperties.SetHelpText(glass, Localization.T("Settings.Glass.Hint"));
            AddSettingChoice(content, "Settings.Animations", _settings.AnimationMode,
                new[] { "Full", "Reduced", "Off" }.Select(mode => (mode, (object)Localization.T($"Settings.Animations.{mode}"))),
                mode => _settings.AnimationMode = mode);
            AddSettingToggle(content, "Settings.GreetWithName", _settings.GreetWithName, on =>
            {
                _settings.GreetWithName = on;
                UpdateDaylight();
            });
            AddSettingToggle(content, "Settings.UseMica", _settings.UseMica, on =>
            {
                _settings.UseMica = on;
                ApplyGlass();
            });
            return (card, content);
        }

        private object CreateSchemeOption(string scheme)
        {
            var option = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9 };
            option.Children.Add(new Ellipse
            {
                Width = 12,
                Height = 12,
                Stroke = (SolidColorBrush)RootGrid.Resources["AppOverlay30"],
                StrokeThickness = 1,
                Fill = new SolidColorBrush(scheme switch
                {
                    "Dark" => Microsoft.UI.Colors.Black,
                    "Light" => Microsoft.UI.Colors.White,
                    _ => Windows.UI.Color.FromArgb(0xFF, 0x6C, 0x5C, 0xE7)
                })
            });
            option.Children.Add(new TextBlock { Text = Localization.T($"Intro.Scheme{scheme}") });
            return option;
        }

        // Ein Schalter, der seinen Wert sofort speichert.
        private ToggleSwitch AddSettingToggle(StackPanel content, string labelKey, bool value, Action<bool> set)
        {
            var toggle = new ToggleSwitch
            {
                Header = Localization.T(labelKey),
                IsOn = value,
                OnContent = Localization.T("Settings.On"),
                OffContent = Localization.T("Settings.Off")
            };
            toggle.Toggled += (_, __) =>
            {
                set(toggle.IsOn);
                _settings.Save();
            };
            content.Children.Add(toggle);
            return toggle;
        }

        // Eine Auswahlliste, die ihren Wert sofort speichert.
        private ComboBox AddSettingChoice<T>(StackPanel content, string labelKey, T current,
            IEnumerable<(T Value, object Content)> options, Action<T> set) where T : notnull
        {
            var box = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
            PreventClosedComboBoxWheelChange(box);
            foreach (var (value, label) in options)
            {
                var item = new ComboBoxItem { Content = label, Tag = value };
                box.Items.Add(item);
                if (value.Equals(current)) box.SelectedItem = item;
            }
            if (box.SelectedIndex < 0) box.SelectedIndex = 0;
            box.SelectionChanged += (_, __) =>
            {
                if (box.SelectedItem is not ComboBoxItem { Tag: T value }) return;
                set(value);
                _settings.Save();
            };
            content.Children.Add(MakeLabeledControl(Localization.T(labelKey), box));
            return box;
        }
    }
}
