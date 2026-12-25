using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace WinVora
{
    internal sealed record HardwareTelemetrySnapshot(
        double CpuPercent,
        double RamPercent,
        double RamUsedGb,
        double RamTotalGb,
        HardwareReadings Sensors,
        DateTime CapturedUtc);

    /// <summary>
    /// Einziger Einstiegspunkt für laufende CPU-, RAM-, GPU- und Sensorwerte.
    /// Gleichzeitige Aufrufer teilen sich eine Messung, statt LibreHardwareMonitor
    /// und PerformanceCounter mehrfach parallel zu aktualisieren.
    /// </summary>
    internal static class HardwareTelemetryService
    {
        private static readonly SemaphoreSlim RefreshGate = new(1, 1);
        private static readonly object CacheLock = new();
        private static HardwareTelemetrySnapshot? _cached;
        // Eigener Zeitstempel für echte Sensormessungen. CPU-/RAM-Ticks dürfen
        // das Alter übernommener Sensorwerte nicht verjüngen, sonst frieren
        // GPU-Auslastung und Temperaturen bei kurzen Intervallen ein.
        private static DateTime? _sensorsReadUtc;
        private static readonly TimeSpan NormalSensorCacheLifetime = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan SlowSystemSensorCacheLifetime = TimeSpan.FromSeconds(5);
        private static bool _slowSensorMode;

        public static void WarmUp()
        {
            SystemInfoProvider.WarmUpCpuCounter();
        }

        public static async Task<HardwareTelemetrySnapshot> GetSnapshotAsync(
            bool refreshSensors,
            CancellationToken cancellationToken = default,
            bool extendedSensors = false,
            bool record = true)
        {
            await RefreshGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                // SemaphoreSlim verhindert nur Überlappungen; es verschiebt die
                // eigentliche Messung nicht automatisch vom aufrufenden Thread.
                // PerformanceCounter und LibreHardwareMonitor laufen deshalb
                // ausdrücklich im ThreadPool.
                return await Task.Run(
                    () => CaptureSnapshot(refreshSensors, extendedSensors, record, cancellationToken),
                    cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                RefreshGate.Release();
            }
        }

        private static HardwareTelemetrySnapshot CaptureSnapshot(
            bool refreshSensors,
            bool extendedSensors,
            bool record,
            CancellationToken cancellationToken)
        {
            var timer = Stopwatch.StartNew();
            cancellationToken.ThrowIfCancellationRequested();
            var (cpu, ram, _, ramUsedGb, ramTotalGb) = SystemInfoProvider.GetLiveUsage();
            HardwareReadings? sensors = null;
            lock (CacheLock)
            {
                TimeSpan lifetime = _slowSensorMode
                    ? SlowSystemSensorCacheLifetime
                    : NormalSensorCacheLifetime;
                bool fresh = _cached != null && AreSensorsFresh(_sensorsReadUtc, DateTime.UtcNow, lifetime);
                // Auch ein Sensor-Tick darf einen ausreichend frischen Wert
                // wiederverwenden. Auf langsameren PCs wird die native
                // Hardwarebibliothek dadurch höchstens alle fünf Sekunden
                // aufgerufen, CPU/RAM werden trotzdem bei jedem Tick erneuert.
                if (!extendedSensors && fresh)
                    sensors = _cached!.Sensors.Clone();
            }

            DateTime? sensorsReadUtc = null;
            cancellationToken.ThrowIfCancellationRequested();
            // CPU/RAM sind sofort verfügbar. Die deutlich schwerere native
            // Sensorbibliothek wird erst bei einem echten Sensor-Tick geladen.
            // So zeigt WinVora das Dashboard, ohne den Start für GPU/Temperatur
            // oder Mainboard-Sensoren zu blockieren.
            if (sensors == null && refreshSensors)
            {
                var sensorTimer = Stopwatch.StartNew();
                sensors = HardwareMonitorService.GetReadings(extendedSensors);
                sensorsReadUtc = DateTime.UtcNow;
                sensorTimer.Stop();
                if (sensorTimer.ElapsedMilliseconds >= 500 && !_slowSensorMode)
                {
                    _slowSensorMode = true;
                    Logger.Log($"Langsame Sensorhardware erkannt ({sensorTimer.ElapsedMilliseconds} ms); " +
                        "Sensorintervall wird automatisch auf mindestens fünf Sekunden begrenzt.");
                }
                else if (sensorTimer.ElapsedMilliseconds <= 150 && _slowSensorMode)
                {
                    _slowSensorMode = false;
                    Logger.Log("Sensorhardware reagiert wieder schnell; normales Sensorintervall wird verwendet.");
                }
            }
            if (sensors == null)
            {
                // Reiner CPU-/RAM-Tick mit abgelaufenen Sensorwerten: die
                // letzten bekannten Werte behalten, aber nicht als frisch werten.
                lock (CacheLock) sensors = _cached?.Sensors.Clone();
            }
            sensors ??= new HardwareReadings();
#if WINVORA_UPDATE_TEST
            // Auslastung „CPU,RAM,GPU“ für Prüfbilder, ohne den PC wirklich zu belasten.
            // Die Werte steigen an, damit die Kurve alle Farben zeigt.
            if (Environment.GetEnvironmentVariable("WINVORA_TEST_LOAD")?.Split(',') is { Length: 3 } loads)
            {
                double part = Math.Min(1, (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalSeconds / 16);
                double At(int index) => Math.Round(int.Parse(loads[index]) * (0.35 + 0.65 * part));
                (cpu, ram, sensors.GpuLoadPercent) = (At(0), At(1), At(2));
            }
#endif
            cancellationToken.ThrowIfCancellationRequested();

            var snapshot = new HardwareTelemetrySnapshot(
                cpu, ram, ramUsedGb, ramTotalGb, sensors.Clone(), DateTime.UtcNow);
            lock (CacheLock)
            {
                _cached = snapshot;
                if (sensorsReadUtc.HasValue) _sensorsReadUtc = sensorsReadUtc;
            }
            // Einzelne Messungen für Warnungen gehören nicht in die Kurven.
            if (record) TelemetryHistory.Shared.Record(Environment.TickCount64, cpu, ram,
                sensors.GpuLoadPercent, sensors.CpuTemperature, sensors.GpuTemperature);
            timer.Stop();
            if (timer.ElapsedMilliseconds >= 250)
            {
                using var process = Process.GetCurrentProcess();
                Logger.Log($"Langsame Hardwaretelemetrie: {timer.ElapsedMilliseconds} ms " +
                    $"(Sensoren: {refreshSensors}, erweitert: {extendedSensors}, " +
                    $"Working Set: {process.WorkingSet64 / 1024d / 1024d:0.0} MB, " +
                    $"verwaltet: {GC.GetTotalMemory(false) / 1024d / 1024d:0.0} MB)");
            }
            return Clone(snapshot);
        }

        internal static bool AreSensorsFresh(DateTime? readUtc, DateTime nowUtc, TimeSpan lifetime)
        {
            if (!readUtc.HasValue) return false;
            TimeSpan age = nowUtc - readUtc.Value;
            // Ein negatives Alter entsteht, wenn die Systemuhr zurückgestellt wurde.
            return age >= TimeSpan.Zero && age < lifetime;
        }

        public static HardwareTelemetrySnapshot GetSnapshot(
            bool refreshSensors,
            CancellationToken cancellationToken = default,
            bool extendedSensors = false) =>
            GetSnapshotAsync(refreshSensors, cancellationToken, extendedSensors).GetAwaiter().GetResult();

        private static HardwareTelemetrySnapshot Clone(HardwareTelemetrySnapshot snapshot) =>
            snapshot with { Sensors = snapshot.Sensors.Clone() };

        public static void Shutdown()
        {
            lock (CacheLock)
            {
                _cached = null;
                _sensorsReadUtc = null;
                _slowSensorMode = false;
            }
            HardwareMonitorService.Shutdown();
        }
    }
}
