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

            HealthCpuText.Text = $"{cpu:0}%";
            HealthRamText.Text = $"{ram:0}%";
            UpdateDashboardCurves();
#if WINVORA_UPDATE_TEST
            // Volle Auslastung für Prüfbilder, ohne den PC wirklich zu belasten.
            if (Environment.GetEnvironmentVariable("WINVORA_TEST_LOAD") is { } load) cpu = double.Parse(load, System.Globalization.CultureInfo.InvariantCulture);
#endif
            DashRing.SetLoad(cpu);
            UpdateDaylight();

            UpdateHistoryCharts();

            if (ramTotalGb > 0)
                HealthRamDetailText.Text = $"{ramUsedGb:0.0} / {ramTotalGb:0.0} GB";

            // GPU-Auslastung/Temperatur sind über LibreHardwareMonitor
            // deutlich "teurer" abzufragen als die einfachen Performance
            // Counter für CPU/RAM - deshalb bewusst nur jeden 3. Tick,
            // um nicht unnötig Ressourcen zu verbrauchen.
            if (refreshSensors)
            {
                var readings = telemetry.Sensors;

                HealthGpuText.Text = readings.GpuLoadPercent != null
                    ? $"{readings.GpuLoadPercent:0}%"
                    : "N/A";
            }
        }
    }
}
