using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace WinVora
{
    internal static class SlowPcService
    {
        private static readonly TimeSpan MeasureTime = TimeSpan.FromSeconds(4);

        public static async Task<SlowPcFacts> MeasureAsync(CancellationToken token)
        {
            List<ProcessTime> before = await Task.Run(ProcessTimes.Read, token);
            var watch = Stopwatch.StartNew();
            Task<double?> disk = Task.Run(() => ReadDiskLoad(token), token);
            Task<HardwareTelemetrySnapshot> telemetry = HardwareTelemetryService.GetSnapshotAsync(refreshSensors: true, token);
            await Task.Delay(MeasureTime, token);
            List<ProcessTime> after = await Task.Run(ProcessTimes.Read, token);
            var usage = SlowPcEvaluator.Compare(before, after, watch.Elapsed.TotalSeconds, Environment.ProcessorCount);
            HardwareTelemetrySnapshot hardware = await telemetry;
            var (free, total) = SystemDrive.ReadSpace();
            return new SlowPcFacts(usage.Cpu, usage.TopCpu, hardware.RamPercent, usage.TopRam, await disk, usage.TopDisk,
                hardware.Sensors.GpuLoadPercent, hardware.Sensors.CpuTemperature, free, total,
                Windows.System.Power.PowerManager.EnergySaverStatus == Windows.System.Power.EnergySaverStatus.On,
                TimeSpan.FromMilliseconds(Environment.TickCount64));
        }

        // Die am stärksten belastete Platte zählt, nicht der Durchschnitt aller Platten.
        private static double? ReadDiskLoad(CancellationToken token)
        {
            var counters = new List<PerformanceCounter>();
            try
            {
                foreach (string instance in new PerformanceCounterCategory("PhysicalDisk").GetInstanceNames().Where(name => name != "_Total"))
                    counters.Add(new PerformanceCounter("PhysicalDisk", "% Idle Time", instance, readOnly: true));
                if (counters.Count == 0) return null;
                foreach (PerformanceCounter counter in counters) counter.NextValue();
                if (token.WaitHandle.WaitOne(MeasureTime)) return null;
                return counters.Max(counter => Math.Clamp(100 - counter.NextValue(), 0, 100));
            }
            catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
            {
                Logger.LogErrorOnce("Auslastung der Festplatte messen", ex);
                return null;
            }
            finally { foreach (PerformanceCounter counter in counters) counter.Dispose(); }
        }
    }

    internal static class SystemDrive
    {
        public static (long Free, long Total) ReadSpace()
        {
            try
            {
                var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
                return (drive.AvailableFreeSpace, drive.TotalSize);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Logger.LogErrorOnce("Freien Speicherplatz lesen", ex);
                return (0, 0);
            }
        }
    }
}
