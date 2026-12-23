using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Threading.Tasks;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private Button? _sensorRestartButton;

        // Ein Neustart würde diese Vorgänge abbrechen.
        private bool IsRestartBlocked =>
            HasRunningWork || _automationRunning || _isDeletingStorage || _duplicateScanCancellation != null;

        private void ShowSensorHint(HardwareReadings readings)
        {
            SensorHintHost.Children.Clear();
            _sensorRestartButton = null;
            SensorAvailability state = SensorAvailabilityEvaluator.Evaluate(
                readings, ElevatedRestart.IsElevated, HardwareMonitorService.IsSensorDriverInstalled);
            bool show = state != SensorAvailability.Complete && _settings.ShowSensorHint;
            SensorHintHost.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (!show) return;

            var content = new StackPanel { Spacing = UiMetrics.SpaceSm };
            content.Children.Add(new TextBlock
            {
                Text = Localization.T($"Sensor.{state}"),
                TextWrapping = TextWrapping.Wrap,
                Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"]
            });
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = UiMetrics.SpaceSm };
            if (state == SensorAvailability.NeedsElevation)
            {
                _sensorRestartButton = new Button { Content = Localization.T("Sensor.Restart") };
                _sensorRestartButton.Click += async (_, __) => await RestartElevatedAsync();
                actions.Children.Add(_sensorRestartButton);
                UpdateSensorRestartButton();
            }
            var hide = new Button { Content = Localization.T("Sensor.Hide") };
            hide.Click += (_, __) =>
            {
                _settings.ShowSensorHint = false;
                _settings.Save();
                SensorHintHost.Visibility = Visibility.Collapsed;
                ShowInfo(Localization.T("Sensor.Hidden"));
            };
            actions.Children.Add(hide);
            content.Children.Add(actions);
            SensorHintHost.Children.Add(CommonUiBuilder.CreateCard(content, RootGrid.Resources, UiMetrics.CompactCardPadding));
        }

        // Läuft mit der Live-Anzeige mit, damit der Knopf nach einem Vorgang wieder frei wird.
        private void UpdateSensorRestartButton()
        {
            if (_sensorRestartButton is not { } button) return;
            button.IsEnabled = !IsRestartBlocked;
            ToolTipService.SetToolTip(button, IsRestartBlocked ? Localization.T("Sensor.Busy") : null);
        }

        private async Task RestartElevatedAsync()
        {
            if (IsRestartBlocked)
            {
                UpdateSensorRestartButton();
                ShowInfo(Localization.T("Sensor.Busy"), InfoBarSeverity.Warning);
                return;
            }
            if (_sensorRestartButton is { } button) button.IsEnabled = false;
            // Die neue Instanz liest die Einstellungen und die Fensterposition gleich wieder ein.
            SaveWindowPlacement();
            ElevatedRestartResult result = await ElevatedRestart.StartAsync();
            if (result == ElevatedRestartResult.Started)
            {
                Logger.Log("WinVora wird als Administrator neu gestartet.");
                ExitNow();
                return;
            }
            UpdateSensorRestartButton();
            ShowInfo(Localization.T(result == ElevatedRestartResult.Cancelled ? "Sensor.Cancelled" : "Sensor.Failed"),
                result == ElevatedRestartResult.Cancelled ? InfoBarSeverity.Informational : InfoBarSeverity.Error);
        }
    }
}
