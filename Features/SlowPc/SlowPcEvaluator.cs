using System;
using System.Collections.Generic;
using System.Linq;

namespace WinVora
{
    internal sealed record BusyProgram(string Key, double Value);

    internal sealed record SlowPcFacts(
        double CpuPercent, BusyProgram? TopCpu,
        double RamPercent, BusyProgram? TopRam,
        double? DiskPercent, BusyProgram? TopDisk,
        double? GpuPercent, double? CpuTemperature,
        double FreeBytes, double TotalBytes,
        bool EnergySaver, TimeSpan SinceRestart);

    internal enum SlowCause
    {
        None, Heat, Memory, CpuProgram, CpuDefender, CpuWindows, CpuMany, Disk, Gpu, DriveFull, EnergySaver, LongRunning
    }

    internal enum SlowFix { None, CloseProgram, ShowProcesses, ShowUsage, FreeSpace, PowerSettings, Restart }

    // Program ist nur gesetzt, wenn ein einzelnes Programm genannt werden kann.
    internal sealed record SlowVerdict(SlowCause Cause, BusyProgram? Program, SlowFix Fix);

    // Nennt die eine Ursache, die gerade am meisten bremst. Was den ganzen PC betrifft,
    // steht vor dem, was nur einzelne Programme spüren.
    internal static class SlowPcEvaluator
    {
        internal const double HotCpu = 95, FullMemory = 90, BusyCpu = 80, BusyDisk = 85, BusyGpu = 95;
        private const double MainShare = 0.4;
        private static readonly TimeSpan LongTime = TimeSpan.FromDays(14);

        public static SlowVerdict Evaluate(SlowPcFacts facts)
        {
            if (facts.CpuTemperature >= HotCpu) return new(SlowCause.Heat, null, SlowFix.ShowUsage);
            if (facts.RamPercent >= FullMemory) return WithProgram(SlowCause.Memory, facts.TopRam);
            if (facts.CpuPercent >= BusyCpu)
            {
                if (facts.TopCpu is not { } top || top.Value < facts.CpuPercent * MainShare)
                    return new(SlowCause.CpuMany, null, SlowFix.ShowProcesses);
                return top.Key switch
                {
                    "Microsoft Defender" => new(SlowCause.CpuDefender, null, SlowFix.ShowProcesses),
                    "Windows" => new(SlowCause.CpuWindows, null, SlowFix.ShowProcesses),
                    _ => WithProgram(SlowCause.CpuProgram, top)
                };
            }
            if (facts.DiskPercent >= BusyDisk) return WithProgram(SlowCause.Disk, facts.TopDisk);
            if (facts.GpuPercent >= BusyGpu) return new(SlowCause.Gpu, null, SlowFix.ShowProcesses);
            if (facts.TotalBytes > 0 && DashboardStatusEvaluator.IsLowSpace((long)facts.FreeBytes, (long)facts.TotalBytes))
                return new(SlowCause.DriveFull, null, SlowFix.FreeSpace);
            if (facts.EnergySaver) return new(SlowCause.EnergySaver, null, SlowFix.PowerSettings);
            if (facts.SinceRestart >= LongTime) return new(SlowCause.LongRunning, null, SlowFix.Restart);
            return new(SlowCause.None, null, SlowFix.None);
        }

        private static SlowVerdict WithProgram(SlowCause cause, BusyProgram? program) =>
            program is null or { Key: "Windows" or "Microsoft Defender" or "WinVora" }
                ? new(cause, null, SlowFix.ShowProcesses)
                : new(cause, program, SlowFix.CloseProgram);

        // Zwei Messungen im Abstand weniger Sekunden ergeben den Verbrauch dazwischen.
        public static (double Cpu, BusyProgram? TopCpu, BusyProgram? TopRam, BusyProgram? TopDisk) Compare(
            IReadOnlyList<ProcessTime> before, IReadOnlyList<ProcessTime> after, double seconds, int processors)
        {
            if (seconds <= 0 || processors <= 0) return (0, null, null, null);
            var known = before.ToDictionary(item => (item.Id, item.Created));
            var groups = after.GroupBy(item => DayUsageLog.KeyFor(item.Name), StringComparer.OrdinalIgnoreCase).Select(group =>
            {
                double cpu = 0, disk = 0;
                foreach (ProcessTime item in group)
                {
                    known.TryGetValue((item.Id, item.Created), out ProcessTime old);
                    cpu += Math.Max(0, item.CpuSeconds - old.CpuSeconds);
                    disk += Math.Max(0, item.TransferBytes - old.TransferBytes);
                }
                return (group.Key, Cpu: cpu / seconds / processors * 100, Disk: disk / seconds, Ram: (double)group.Sum(item => item.PrivateBytes));
            }).ToList();
            BusyProgram? Top(Func<(string Key, double Cpu, double Disk, double Ram), double> value) =>
                groups.Count == 0 ? null : groups.Select(item => new BusyProgram(item.Key, value(item))).MaxBy(item => item.Value);
            return (Math.Min(100, groups.Sum(item => item.Cpu)), Top(item => item.Cpu), Top(item => item.Ram), Top(item => item.Disk));
        }
    }
}
