using System;
using System.Collections.Generic;

namespace WinVora
{
    internal enum AlertKind { CpuHot, GpuHot, CpuBusy, RamBusy, DriveFull, HotWhilePlaying }

    // Value ist je nach Art eine Temperatur, eine Auslastung oder der freie Platz in Byte.
    internal sealed record Alert(AlertKind Kind, double Value);

    internal sealed record AlertSample(
        DateTime TimeUtc, double CpuPercent, double RamPercent, double? CpuTemperature, double? GpuTemperature,
        long FreeBytes, long TotalBytes, bool Playing);

    // Meldet erst, was anhält, und dasselbe nicht ständig. Beim Spielen und bei
    // Vollbild bleibt WinVora still und nennt danach nur die höchste Temperatur.
    internal sealed class AlertRules
    {
        internal const double HotCpu = 95, HotGpu = 90, Busy = 90;
        internal static readonly TimeSpan HotTime = TimeSpan.FromMinutes(2), BusyTime = TimeSpan.FromMinutes(10);
        private static readonly TimeSpan HotPause = TimeSpan.FromHours(1), BusyPause = TimeSpan.FromHours(4), DrivePause = TimeSpan.FromDays(7);
        // Nach Standby beginnt jede Beobachtung von vorn.
        private static readonly TimeSpan LongestGap = TimeSpan.FromMinutes(2);

        private readonly Dictionary<AlertKind, DateTime> _since = new();
        private readonly Dictionary<AlertKind, DateTime> _reported = new();
        private DateTime? _last;
        private double? _hottestWhilePlaying;

        public AlertRules(DateTime? driveReportedUtc = null)
        {
            if (driveReportedUtc is { } time) _reported[AlertKind.DriveFull] = time;
        }

        public IReadOnlyList<Alert> Add(AlertSample sample)
        {
            var alerts = new List<Alert>();
            if (_last is not { } last || sample.TimeUtc < last || sample.TimeUtc - last > LongestGap) _since.Clear();
            _last = sample.TimeUtc;

            bool Lasting(AlertKind kind, bool active, TimeSpan time)
            {
                if (!active) { _since.Remove(kind); return false; }
                if (!_since.TryGetValue(kind, out DateTime since)) _since[kind] = since = sample.TimeUtc;
                return sample.TimeUtc - since >= time;
            }
            void Report(AlertKind kind, double value, TimeSpan pause)
            {
                if (_reported.TryGetValue(kind, out DateTime before) && sample.TimeUtc >= before && sample.TimeUtc - before < pause) return;
                _reported[kind] = sample.TimeUtc;
                alerts.Add(new Alert(kind, value));
            }

            bool cpuHot = Lasting(AlertKind.CpuHot, sample.CpuTemperature >= HotCpu, HotTime);
            bool gpuHot = Lasting(AlertKind.GpuHot, sample.GpuTemperature >= HotGpu, HotTime);
            if (sample.Playing)
            {
                if (cpuHot) _hottestWhilePlaying = Math.Max(_hottestWhilePlaying ?? 0, sample.CpuTemperature!.Value);
                if (gpuHot) _hottestWhilePlaying = Math.Max(_hottestWhilePlaying ?? 0, sample.GpuTemperature!.Value);
                // Die Last eines Spiels soll nach dem Beenden nicht noch gemeldet werden.
                _since.Remove(AlertKind.CpuBusy);
                _since.Remove(AlertKind.RamBusy);
                return alerts;
            }
            if (_hottestWhilePlaying is { } hottest)
            {
                _hottestWhilePlaying = null;
                _since.Clear();
                Report(AlertKind.HotWhilePlaying, hottest, HotPause);
                return alerts;
            }

            if (cpuHot) Report(AlertKind.CpuHot, sample.CpuTemperature!.Value, HotPause);
            if (gpuHot) Report(AlertKind.GpuHot, sample.GpuTemperature!.Value, HotPause);
            if (Lasting(AlertKind.CpuBusy, sample.CpuPercent >= Busy, BusyTime)) Report(AlertKind.CpuBusy, sample.CpuPercent, BusyPause);
            if (Lasting(AlertKind.RamBusy, sample.RamPercent >= Busy, BusyTime)) Report(AlertKind.RamBusy, sample.RamPercent, BusyPause);
            if (sample.TotalBytes > 0 && DashboardStatusEvaluator.IsLowSpace(sample.FreeBytes, sample.TotalBytes))
                Report(AlertKind.DriveFull, sample.FreeBytes, DrivePause);
            return alerts;
        }
    }
}
