using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;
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
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.ViewManagement;
using ToolkitControls = CommunityToolkit.WinUI.Controls;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        // Zentrale Stelle für den Hell-/Dunkel-Modus-Wechsel. Setzt sowohl unsere
        // eigenen, fest referenzierten Theme-Brushes (siehe Window.Resources) als
        // auch das Fluent-RequestedTheme, damit Standard-Controls (Buttons ohne
        // eigene Foreground-Angabe, ToggleSwitch, Expander, ScrollBar, ProgressRing...)
        // automatisch mit umschalten.
        private void ApplyTheme(bool dark, bool persist = true)
        {
            _isDarkTheme = dark;
            byte rgb = dark ? (byte)0xFF : (byte)0x00;

            void SetOverlay(string key, byte alpha)
            {
                if (RootGrid.Resources.TryGetValue(key, out var value) && value is SolidColorBrush brush)
                    brush.Color = Windows.UI.Color.FromArgb(alpha, rgb, rgb, rgb);
            }

            SetOverlay("AppForegroundBrush", 0xFF);
            SetOverlay("AppMutedForegroundBrush", 0xB0);
            SetOverlay("AppFaintForegroundBrush", 0xAA);
            SetOverlay("AppOverlay10", 0x10);
            SetOverlay("AppOverlay18", 0x18);
            SetOverlay("AppOverlay1A", 0x1A);
            SetOverlay("AppOverlay1E", 0x1E);
            SetOverlay("AppOverlay22", 0x22);
            SetOverlay("AppOverlay26", 0x26);
            SetOverlay("AppOverlay28", 0x28);
            SetOverlay("AppOverlay30", 0x30);
            SetOverlay("AppForegroundC0", 0xC0);
            SetOverlay("AppForegroundCC", 0xCC);
            SetOverlay("AppForegroundD8", 0xD8);

            if (RootGrid.Resources["AppSuccessBrush"] is SolidColorBrush successBrush)
                successBrush.Color = ThemeTones.Success(dark);
            if (RootGrid.Resources["AppWarningBrush"] is SolidColorBrush warningBrush)
                warningBrush.Color = ThemeTones.Warning(dark);
            if (RootGrid.Resources["AppErrorBrush"] is SolidColorBrush errorBrush)
                errorBrush.Color = ThemeTones.Error(dark);
            if (RootGrid.Resources["AppNeutralStatusBrush"] is SolidColorBrush neutralBrush)
                neutralBrush.Color = ThemeTones.Neutral(dark);
            if (RootGrid.Resources["AppAccentBrushLight"] is SolidColorBrush accentText)
                accentText.Color = ThemeTones.AccentText(dark);
            if (RootGrid.Resources["AppCardSurfaceBrush"] is SolidColorBrush cardSurface)
                cardSurface.Color = ThemeTones.Card(dark);
            if (RootGrid.Resources["AppCardHoverBrush"] is SolidColorBrush cardHover)
                cardHover.Color = ThemeTones.CardHover(dark);
            if (RootGrid.Resources["AppAccentOverlay10"] is SolidColorBrush accentSurface)
                accentSurface.Color = ThemeTones.AccentSurface(dark);
            if (RootGrid.Resources["AppDangerSurfaceBrush"] is SolidColorBrush dangerSurface)
                dangerSurface.Color = dark
                    ? Windows.UI.Color.FromArgb(0xFF, 0x3A, 0x23, 0x28)
                    : Windows.UI.Color.FromArgb(0xFF, 0xFC, 0xE8, 0xEA);
            if (RootGrid.Resources["AppSelectionEmptyBrush"] is SolidColorBrush emptySelection)
                emptySelection.Color = dark
                    ? Windows.UI.Color.FromArgb(0xFF, 0x45, 0x45, 0x45)
                    : Windows.UI.Color.FromArgb(0xFF, 0xD0, 0xD0, 0xD0);
            if (Application.Current.Resources["WinVoraSecondaryButtonBrush"] is SolidColorBrush secondaryButton)
                secondaryButton.Color = dark
                    ? Windows.UI.Color.FromArgb(0xFF, 0x33, 0x32, 0x39)
                    : Windows.UI.Color.FromArgb(0xFF, 0xE7, 0xE6, 0xEC);
            if (Application.Current.Resources["WinVoraToggleOffBrush"] is SolidColorBrush toggleOff)
                toggleOff.Color = dark
                    ? Windows.UI.Color.FromArgb(0xFF, 0x47, 0x46, 0x4D)
                    : Windows.UI.Color.FromArgb(0xFF, 0xD8, 0xD8, 0xD8);
            SetApplicationBrush("ToggleSwitchFillOff",
                dark ? Windows.UI.Color.FromArgb(0xFF, 0x47, 0x46, 0x4D) : Windows.UI.Color.FromArgb(0xFF, 0xD8, 0xD8, 0xD8));
            SetApplicationBrush("ToggleSwitchFillOffPointerOver",
                dark ? Windows.UI.Color.FromArgb(0xFF, 0x53, 0x52, 0x5A) : Windows.UI.Color.FromArgb(0xFF, 0xC8, 0xC8, 0xC8));
            SetApplicationBrush("ToggleSwitchFillOffPressed",
                dark ? Windows.UI.Color.FromArgb(0xFF, 0x3C, 0x3B, 0x42) : Windows.UI.Color.FromArgb(0xFF, 0xBC, 0xBC, 0xBC));
            SetApplicationBrush("AccentButtonBackgroundDisabled",
                dark ? Windows.UI.Color.FromArgb(0x59, 0x6C, 0x5C, 0xE7) : Windows.UI.Color.FromArgb(0xFF, 0xBF, 0xB8, 0xEC));
            SetApplicationBrush("AccentButtonForegroundDisabled",
                dark ? Windows.UI.Color.FromArgb(0xB0, 0xFF, 0xFF, 0xFF) : Windows.UI.Color.FromArgb(0xB0, 0x20, 0x1D, 0x2A));
            // Der dunkle Ton beim Überfahren verdeckte im Hellmodus die dunkle Schrift.
            if (MainCard.Resources.TryGetValue("ButtonBackgroundPointerOver", out var hoverValue) && hoverValue is SolidColorBrush hoverBrush)
                hoverBrush.Color = dark
                    ? Windows.UI.Color.FromArgb(0xFF, 0x3E, 0x3D, 0x45)
                    : Windows.UI.Color.FromArgb(0xFF, 0xDC, 0xDB, 0xE3);
            if (MainCard.Resources.TryGetValue("ButtonBackgroundPressed", out var pressedValue) && pressedValue is SolidColorBrush pressedBrush)
                pressedBrush.Color = dark
                    ? Windows.UI.Color.FromArgb(0xFF, 0x49, 0x48, 0x51)
                    : Windows.UI.Color.FromArgb(0xFF, 0xD0, 0xCE, 0xD8);
            if (MainCard.Resources.TryGetValue("ButtonBackgroundDisabled", out var disabledValue) && disabledValue is SolidColorBrush disabledBrush)
                disabledBrush.Color = dark
                    ? Windows.UI.Color.FromArgb(0xFF, 0x24, 0x23, 0x28)
                    : Windows.UI.Color.FromArgb(0xFF, 0xEC, 0xEB, 0xF0);

            RootGrid.RequestedTheme = dark ? ElementTheme.Dark : ElementTheme.Light;
            ApplyStartupOverlayTheme(dark);

            // Bereits geladene dynamische Statusfarben sofort an das neue
            // Farbschema anpassen, ohne eine erneute Systemprüfung abzuwarten.
            if (HealthSecurityText != null)
            {
                HealthSecurityText.Foreground = new SolidColorBrush(_securityHealthState switch
                {
                    SecurityHealthState.Active => GetHealthyStatusColor(),
                    SecurityHealthState.Problem => GetStatusColor("AppWarningBrush"),
                    _ => GetStatusColor("AppNeutralStatusBrush")
                });
                UpdateDashboardStatusSummary();
            }

            ApplyTitleBarColors(dark);
            if (_settingsWindow != null)
                ApplySecondaryWindowTitleBarColors(_settingsWindow, dark);
            if (_changelogWindow != null)
                ApplySecondaryWindowTitleBarColors(_changelogWindow, dark);
            ApplyGlass();

            if (persist)
            {
                _settings.Save();
            }
        }

        private static void SetApplicationBrush(string key, Windows.UI.Color color)
        {
            if (Application.Current.Resources.TryGetValue(key, out var resource) && resource is SolidColorBrush brush)
                brush.Color = color;
        }

        private void ApplyConfiguredColorScheme(bool persist = true)
        {
            bool dark = _settings.ColorScheme switch
            {
                "Dark" => true,
                "Light" => false,
                _ => Application.Current.RequestedTheme == ApplicationTheme.Dark
            };
            ApplyTheme(dark, persist: false);
            if (persist)
            {
                _settings.Save();
            }
        }

        // Ausgelagert aus dem Konstruktor, damit die Titelleisten-Farben beim
        // Umschalten des Hell-/Dunkel-Modus live mit angepasst werden können.
        private void ApplyTitleBarColors(bool dark)
        {
            var titleBar = this.AppWindow.TitleBar;
            var fg = dark ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Black;
            byte rgb = dark ? (byte)0xFF : (byte)0x00;

            titleBar.BackgroundColor = Microsoft.UI.Colors.Transparent;
            titleBar.InactiveBackgroundColor = Microsoft.UI.Colors.Transparent;
            titleBar.ButtonBackgroundColor = Microsoft.UI.Colors.Transparent;
            titleBar.ButtonInactiveBackgroundColor = Microsoft.UI.Colors.Transparent;
            titleBar.ButtonForegroundColor = fg;
            titleBar.ButtonInactiveForegroundColor = Microsoft.UI.ColorHelper.FromArgb(0x80, rgb, rgb, rgb);
            titleBar.ButtonHoverBackgroundColor = Microsoft.UI.ColorHelper.FromArgb(0x30, rgb, rgb, rgb);
            titleBar.ButtonHoverForegroundColor = fg;
            titleBar.ButtonPressedBackgroundColor = Microsoft.UI.ColorHelper.FromArgb(0x50, rgb, rgb, rgb);
            titleBar.ButtonPressedForegroundColor = fg;
        }

        // Setzt Mica, Glasstufe und Fensterhintergrund passend zu Einstellung,
        // Farbschema und Windows-Vorgaben. Gilt für alle Fenster und Dialoge.
        private void ApplyGlass()
        {
            bool mica = _settings.UseMica && Microsoft.UI.Composition.SystemBackdrops.MicaController.IsSupported();
            if (!mica) SystemBackdrop = null;
            else if (SystemBackdrop == null)
                SystemBackdrop = new MicaBackdrop { Kind = Microsoft.UI.Composition.SystemBackdrops.MicaKind.BaseAlt };

            GlassLevel level = GlassRules.Effective(GlassRules.FromIntensity(_settings.GlassIntensity),
                _uiSettings.AdvancedEffectsEnabled, _accessibilitySettings.HighContrast,
                Windows.System.Power.PowerManager.EnergySaverStatus == Windows.System.Power.EnergySaverStatus.On);
            GlassMaterial.Apply(level);

            byte rgb = _isDarkTheme ? (byte)0x00 : (byte)0xFF;
            if (RootGrid.Resources["AppRootBackgroundBrush"] is SolidColorBrush rootBrush)
                rootBrush.Color = Microsoft.UI.ColorHelper.FromArgb(GlassRules.RootAlpha(level, mica), rgb, rgb, rgb);
            AmbientBackground.Refresh(_isDarkTheme, level, visible: !_accessibilitySettings.HighContrast);
            SoftEdge.Refresh(level, _accessibilitySettings.HighContrast);
            TitleBarDivider.Visibility = level == GlassLevel.Off ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
