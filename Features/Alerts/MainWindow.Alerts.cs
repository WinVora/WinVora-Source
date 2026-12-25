using System;
using System.Threading;
using System.Threading.Tasks;

namespace WinVora
{
    // Warnungen vor Hitze, Dauerlast und voller Festplatte, auch wenn WinVora im Infobereich liegt.
    public sealed partial class MainWindow
    {
        private static readonly TimeSpan AlertInterval = TimeSpan.FromSeconds(30);
        private Timer? _alertTimer;
        private AlertRules? _alertRules;
        private int _alertActive;

        private void ApplyAlerts()
        {
            if (!_settings.WarnAboutProblems)
            {
                _alertTimer?.Dispose();
                _alertTimer = null;
                return;
            }
            _alertRules ??= new AlertRules(_settings.LastLowSpaceWarningUtc);
            _alertTimer ??= new Timer(_ => _ = CheckAlertsAsync(), null, TimeSpan.FromMinutes(1), AlertInterval);
        }

        private async Task CheckAlertsAsync()
        {
            if (Interlocked.Exchange(ref _alertActive, 1) != 0) return;
            try
            {
                HardwareTelemetrySnapshot hardware = await HardwareTelemetryService.GetSnapshotAsync(
                    refreshSensors: true, _startupCancellation.Token, record: false).ConfigureAwait(false);
                var (free, total) = SystemDrive.ReadSpace();
                foreach (Alert alert in _alertRules!.Add(new AlertSample(DateTime.UtcNow, hardware.CpuPercent, hardware.RamPercent,
                             hardware.Sensors.CpuTemperature, hardware.Sensors.GpuTemperature, free, total, PlayDetector.IsPlaying())))
                    DispatcherQueue.TryEnqueue(() => ShowAlert(alert));
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException) { }
            catch (Exception ex) { Logger.LogErrorOnce("Warnungen prüfen", ex); }
            finally { Volatile.Write(ref _alertActive, 0); }
        }

        private void ShowAlert(Alert alert)
        {
            if (_startupCancellation.IsCancellationRequested || !_settings.WarnAboutProblems) return;
            if (alert.Kind == AlertKind.DriveFull)
            {
                _settings.LastLowSpaceWarningUtc = DateTime.UtcNow;
                _settings.Save();
            }
            object value = alert.Kind == AlertKind.DriveFull ? StorageService.FormatBytes((long)alert.Value) : alert.Value;
            string title = Localization.T($"Alert.{alert.Kind}Title"), text = Localization.F($"Alert.{alert.Kind}Text", value);
            Logger.Log($"Warnung: {alert.Kind} ({alert.Value:0})");
            ShowBackgroundNotification(title, text, Microsoft.UI.Xaml.Controls.InfoBarSeverity.Warning);
        }

        private void StopAlerts()
        {
            _alertTimer?.Dispose();
            _alertTimer = null;
        }
    }
}
