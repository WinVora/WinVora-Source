using System;
using System.Collections.Generic;
using System.Linq;

namespace WinVora
{
    internal sealed class StartupProgram
    {
        public string Key { get; set; } = "";
        public string Label { get; set; } = "";
        public double CpuSeconds { get; set; }
    }

    internal sealed class StartupLoad
    {
        public DateTime SignInUtc { get; set; }
        public List<StartupProgram> Programs { get; set; } = new();
    }

    // Welche Programme den PC in den ersten zwei Minuten nach der Anmeldung beschäftigen.
    // Das lässt sich nur messen, wenn WinVora dann schon läuft.
    internal static class StartupLoadEvaluator
    {
        public static readonly TimeSpan Window = TimeSpan.FromMinutes(2);
        private static readonly TimeSpan Late = TimeSpan.FromSeconds(30);
        private const double Noticeable = 1;

        // Beide Prozesse entstehen bei jeder Anmeldung neu, auch beim Schnellstart.
        public static DateTime? FindSignIn(IEnumerable<ProcessTime> processes)
        {
            long[] created = processes.Where(item => item.Created > 0 &&
                    (item.Name.Equals("sihost.exe", StringComparison.OrdinalIgnoreCase) || item.Name.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase)))
                .Select(item => item.Created).ToArray();
            return created.Length == 0 ? null : DateTime.FromFileTimeUtc(created.Min());
        }

        // Wartezeit bis zur Messung, oder null, wenn das Zeitfenster schon vorbei ist.
        public static TimeSpan? DelayUntilMeasure(DateTime signInUtc, DateTime nowUtc)
        {
            TimeSpan rest = signInUtc + Window - nowUtc;
            return rest > Window + Late || rest < -Late ? null : rest < TimeSpan.Zero ? TimeSpan.Zero : rest;
        }

        public static StartupLoad Measure(IEnumerable<ProcessTime> processes, DateTime signInUtc)
        {
            long from = signInUtc.AddSeconds(-5).ToFileTimeUtc();
            return new StartupLoad
            {
                SignInUtc = signInUtc,
                Programs = processes.Where(item => item.Created >= from)
                    .GroupBy(item => DayUsageLog.KeyFor(item.Name), StringComparer.OrdinalIgnoreCase)
                    .Where(group => group.Key != "Windows" && !group.Key.Equals("explorer", StringComparison.OrdinalIgnoreCase))
                    .Select(group => new StartupProgram { Key = group.Key, Label = group.Key, CpuSeconds = group.Sum(item => item.CpuSeconds) })
                    .Where(item => item.CpuSeconds >= Noticeable)
                    .OrderByDescending(item => item.CpuSeconds).Take(8).ToList()
            };
        }
    }
}
