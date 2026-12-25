using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace WinVora
{
    // Ein Eintrag aus dem Windows-Systemprotokoll mit seinen benannten Werten.
    internal sealed record BootEvent(string Provider, int Id, DateTime TimeUtc, IReadOnlyDictionary<string, string> Values);

    // Firmware ist die Zeit, bevor Windows übernimmt. Ältere PCs melden sie nicht.
    internal sealed record BootRecord(DateTime TimeUtc, bool FastStart, double? FirmwareSeconds, double WindowsSeconds)
    {
        public double TotalSeconds => (FirmwareSeconds ?? 0) + WindowsSeconds;
    }

    internal enum BootTrend { Unknown, Steady, Slower, Faster }

    // Usual ist der übliche Wert der früheren Starts derselben Art.
    internal sealed record BootSummary(BootRecord Latest, double? Usual, BootTrend Trend, IReadOnlyList<BootRecord> SameKind);

    // Rechnet aus den Startmeldungen von Windows die Zeit vom Einschalten bis zur Anmeldung aus.
    // Wie lange jemand für sein Kennwort braucht, zählt nicht mit.
    internal static class BootHistory
    {
        internal const int NeededForTrend = 5;
        private const int RecentStarts = 3;

        public static IReadOnlyList<BootRecord> Read(IEnumerable<BootEvent> events)
        {
            List<BootEvent> ordered = events.OrderBy(item => item.TimeUtc).ToList();
            List<BootEvent> starts = ordered.Where(item => Is(item, "Kernel-Boot", 27)).ToList();
            var result = new List<BootRecord>();
            for (int index = 0; index < starts.Count; index++)
            {
                BootEvent start = starts[index];
                DateTime next = index + 1 < starts.Count ? starts[index + 1].TimeUtc : DateTime.MaxValue;
                BootEvent? Near(string provider, int id) => ordered.FirstOrDefault(item =>
                    Is(item, provider, id) && Math.Abs((item.TimeUtc - start.TimeUtc).TotalSeconds) <= 3);
                BootEvent? After(string provider, int id) => ordered.FirstOrDefault(item =>
                    Is(item, provider, id) && item.TimeUtc >= start.TimeUtc.AddSeconds(-1) && item.TimeUtc < next &&
                    item.TimeUtc <= start.TimeUtc.AddMinutes(5));

                double? type = Number(start, "BootType");
                double? windows = type switch
                {
                    // Schnellstart: Windows holt den Kern aus der Ruhezustandsdatei zurück.
                    1 => Number(After("Power-Troubleshooter", 1), "WakeDuration") / 1000,
                    0 => ColdStart(Near("Kernel-General", 12), After("EventLog", 6005)),
                    // 2 ist das Aufwachen aus dem Ruhezustand und kein Start.
                    _ => null
                };
                if (windows is not (> 0 and < 600)) continue;

                BootEvent? firmware = Near("Kernel-Boot", 30);
                double? handedOver = Number(firmware, "StartOSImageStart") / 1000;
                double? loaded = Number(firmware, "ExitBootServicesExit") / 1000;
                double typed = (Number(Near("Kernel-Boot", 32), "BitlockerUserInputTime") ?? 0) / 1000;
                bool known = handedOver is > 0 and < 600 && loaded >= handedOver && loaded < 600;
                double loader = known ? Math.Max(0, loaded!.Value - handedOver!.Value - typed) : 0;
                result.Add(new BootRecord(start.TimeUtc, type == 1, known ? handedOver : null, windows.Value + loader));
            }
            return result;
        }

        public static BootSummary? Summarize(IReadOnlyList<BootRecord> records)
        {
            if (records.Count == 0) return null;
            BootRecord latest = records[^1];
            // Schnellstart und vollständiger Neustart dauern verschieden lang.
            List<BootRecord> same = records.Where(item => item.FastStart == latest.FastStart &&
                item.FirmwareSeconds.HasValue == latest.FirmwareSeconds.HasValue).ToList();
            double? usual = same.Count > NeededForTrend ? Median(same.Take(same.Count - 1)) : null;
            BootTrend trend = BootTrend.Unknown;
            if (same.Count >= RecentStarts + NeededForTrend)
            {
                double before = Median(same.Take(same.Count - RecentStarts)), now = Median(same.Skip(same.Count - RecentStarts));
                bool matters = Math.Abs(now - before) >= Math.Max(2, before * 0.15);
                trend = !matters ? BootTrend.Steady : now > before ? BootTrend.Slower : BootTrend.Faster;
            }
            return new BootSummary(latest, usual, trend, same);
        }

        internal static double Median(IEnumerable<double> values)
        {
            double[] sorted = values.OrderBy(value => value).ToArray();
            int middle = sorted.Length / 2;
            return sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
        }

        private static double Median(IEnumerable<BootRecord> records) => Median(records.Select(item => item.TotalSeconds));

        private static double? ColdStart(BootEvent? kernel, BootEvent? ready) =>
            kernel != null && ready != null && kernel.Values.TryGetValue("StartTime", out string? text) &&
            DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime started)
                ? (ready.TimeUtc - started).TotalSeconds : null;

        private static bool Is(BootEvent item, string provider, int id) =>
            item.Id == id && item.Provider.EndsWith(provider, StringComparison.OrdinalIgnoreCase);

        private static double? Number(BootEvent? item, string name) =>
            item != null && item.Values.TryGetValue(name, out string? text) &&
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : null;
    }
}
