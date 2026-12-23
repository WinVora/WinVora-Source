using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ToolkitControls = CommunityToolkit.WinUI.Controls;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private int _hardwareTickCounter;
        private int _liveUsageTickActive;

        private void StartLiveUsageTimer()
        {
            _liveUsageTimer?.Stop();
            // Im Infobereich sieht niemand die Werte, also auch nicht messen.
            if (_hiddenInTray) return;
            _hardwareTickCounter = 0;
            _liveUsageTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(_settings.LiveUpdateIntervalSeconds) };
            _liveUsageTimer.Tick += LiveUsageTimer_Tick;

            _liveUsageTimer.Start();

            // BUGFIX: Vorher stand überall "--%", bis das erste Timer-Intervall
            // verstrichen war (Standard 2 Sekunden, bei größerem Intervall
            // entsprechend länger) - jetzt wird sofort einmal aktualisiert,
            // statt auf den ersten Tick zu warten. Die GPU-Drosselung (nur
            // jeder 3. Tick) wird für diesen allerersten Aufruf bewusst
            // übersprungen, sonst würde GPU trotzdem erst nach 2-3 Intervallen
            // erscheinen.
            _ = ObserveBackgroundTaskAsync(
                RunLiveUsageTickAsync(forceHardwareRead: true), "Erste Live-Hardwarewerte laden");
        }

        private async void LiveUsageTimer_Tick(object? sender, object e)
        {
            try { await RunLiveUsageTickAsync(forceHardwareRead: false); }
            catch (OperationCanceledException) when (_startupCancellation.IsCancellationRequested) { }
            catch (Exception ex) { Logger.LogErrorOnce("Live-Hardwarewerte aktualisieren", ex); }
        }

        private async Task RunLiveUsageTickAsync(bool forceHardwareRead)
        {
            if (Interlocked.Exchange(ref _liveUsageTickActive, 1) != 0) return;
            try { await UpdateLiveUsageAsync(forceHardwareRead); }
            finally { Volatile.Write(ref _liveUsageTickActive, 0); }
        }

        private async Task UpdateLiveUsageAsync(bool forceHardwareRead = false)
        {
            // Läuft im Hintergrund, damit der UI-Thread (und damit das
            // Scrollen) nicht alle 2 Sekunden kurz blockiert wird.
            _hardwareTickCounter++;
            bool refreshSensors = forceHardwareRead || _hardwareTickCounter % 3 == 0;
            var telemetry = await HardwareTelemetryService.GetSnapshotAsync(
                refreshSensors, _startupCancellation.Token);
            double cpu = telemetry.CpuPercent;
            double ram = telemetry.RamPercent;
            double ramUsedGb = telemetry.RamUsedGb;
            double ramTotalGb = telemetry.RamTotalGb;

            SysCpuUsageBar.Value = cpu;
            SysCpuUsageText.Text = $"{cpu}%";

            SysRamUsageBar.Value = ram;
            SysRamUsageText.Text = $"{ram}%";
            UpdateSensorRestartButton();

            HealthCpuText.Text = $"{cpu}%";
            HealthRamText.Text = $"{ram}%";

            UpdateHistoryCharts();

            if (ramTotalGb > 0)
            {
                var ramDetail = $"{ramUsedGb:0.0} / {ramTotalGb:0.0} GB";
                HealthRamDetailText.Text = ramDetail;
                DashRamDetailText.Text = ramDetail;
            }

            // GPU-Auslastung/Temperatur sind über LibreHardwareMonitor
            // deutlich "teurer" abzufragen als die einfachen Performance
            // Counter für CPU/RAM - deshalb bewusst nur jeden 3. Tick,
            // um nicht unnötig Ressourcen zu verbrauchen.
            if (refreshSensors)
            {
                var readings = telemetry.Sensors;

                // Große Statuskarte oben (StatCardGpu) befüllen - die kleine
                // GPU-Kachel im Live-Dashboard wurde entfernt, da GPU jetzt
                // schon oben und im Verlaufsdiagramm sichtbar ist.
                HealthGpuText.Text = readings.GpuLoadPercent != null
                    ? $"{readings.GpuLoadPercent:0}%"
                    : "N/A";

                string tempText;
                if (readings.CpuTemperature != null && readings.GpuTemperature != null)
                    tempText = $"CPU {readings.CpuTemperature:0}° / GPU {readings.GpuTemperature:0}°";
                else if (readings.CpuTemperature != null)
                    tempText = $"CPU {readings.CpuTemperature:0}°";
                else if (readings.GpuTemperature != null)
                    tempText = $"GPU {readings.GpuTemperature:0}°";
                else
                    tempText = Environment.OSVersion.Version.Build > 0
                        ? $"Windows (Build {Environment.OSVersion.Version.Build})"
                        : "Windows";

                DashTempText.Text = tempText;
                LblDashTemp.Text = readings.CpuTemperature != null || readings.GpuTemperature != null
                    ? (Localization.CurrentLanguage == "en" ? "Temperature" : "Temperatur")
                    : (Localization.CurrentLanguage == "en" ? "Windows version" : "Windows-Version");
                DashTempText.Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundBrush"];
            }
        }
    }
}
