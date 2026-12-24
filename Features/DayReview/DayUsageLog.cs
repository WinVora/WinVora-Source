using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace WinVora
{
    internal sealed class ProgramUsage
    {
        public string? Label { get; set; }
        public double CpuSeconds { get; set; }
        // Megabyte mal Sekunden, geteilt durch die Laufzeit ergibt das den Durchschnitt.
        public double RamSeconds { get; set; }
        public double Seconds { get; set; }
    }

    internal sealed class DayUsage
    {
        public DateTime Date { get; set; }
        public DateTime FirstMeasured { get; set; }
        public double MeasuredSeconds { get; set; }
        public Dictionary<string, ProgramUsage> Programs { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    internal sealed record ProgramShare(string Key, string Label, double CpuShare, double AverageRamMb);

    internal sealed record DaySummary(
        IReadOnlyList<ProgramShare> ByCpu, IReadOnlyList<ProgramShare> ByRam, TimeSpan Measured, DateTime? Since);

    // Verbrauch je Programm und Tag. Gemessen wird nur, solange WinVora läuft,
    // und die Datei bleibt auf dem PC.
    internal sealed class DayUsageLog
    {
        internal const int KeepDays = 7;
        // Nach Standby oder einer Pause zählt der Speicher nicht für die ganze Lücke.
        private const double LongestStep = 150;
        // Ohne diese Schwelle stünde nach einer Minute schon ein „Tagessieger“ fest.
        internal static readonly TimeSpan Enough = TimeSpan.FromMinutes(3);

        private static readonly HashSet<string> WindowsParts = new(StringComparer.OrdinalIgnoreCase)
        {
            "System", "Registry", "Memory Compression", "MemCompression", "Secure System", "smss", "csrss", "wininit", "services", "lsass", "LsaIso",
            "winlogon", "svchost", "fontdrvhost", "dwm", "audiodg", "sihost", "taskhostw", "RuntimeBroker", "SearchIndexer",
            "SearchHost", "SearchProtocolHost", "SearchFilterHost", "ShellExperienceHost", "ShellHost", "StartMenuExperienceHost", "conhost", "dllhost", "WmiPrvSE",
            "spoolsv", "ctfmon", "TextInputHost", "ApplicationFrameHost", "backgroundTaskHost", "TiWorker", "TrustedInstaller",
            "CompatTelRunner", "WUDFHost", "dasHost", "UserOOBEBroker", "SystemSettingsBroker", "vmmem", "Interrupts"
        };

        private readonly object _sync = new();
        private readonly string _path;
        private readonly List<DayUsage> _days;
        private Dictionary<(long, long), double>? _previous;
        private DateTime _previousTime;

        private DayUsageLog(string path, List<DayUsage> days)
        {
            _path = path;
            _days = days;
        }

        public static DayUsageLog Load(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    var days = JsonSerializer.Deserialize<List<DayUsage?>>(File.ReadAllText(path)) ?? new();
                    foreach (DayUsage? day in days)
                        if (day != null) day.Programs = new(day.Programs ?? new(), StringComparer.OrdinalIgnoreCase);
                    return new DayUsageLog(path, days.OfType<DayUsage>().ToList());
                }
            }
            catch (Exception ex) { Logger.LogError("Tagesrückblick lesen", ex); }
            return new DayUsageLog(path, new());
        }

        internal static string KeyFor(string processName)
        {
            string name = processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? processName[..^4] : processName;
            return WindowsParts.Contains(name) ? "Windows"
                : name.Equals("MsMpEng", StringComparison.OrdinalIgnoreCase) || name.Equals("NisSrv", StringComparison.OrdinalIgnoreCase) ? "Microsoft Defender"
                : name;
        }

        public void Add(IReadOnlyList<ProcessTime> processes, DateTime now)
        {
            lock (_sync)
            {
                var current = new Dictionary<(long, long), double>();
                foreach (ProcessTime process in processes) current[(process.Id, process.Created)] = process.CpuSeconds;
                double elapsed = (now - _previousTime).TotalSeconds;
                var previous = _previous;
                DateTime previousTime = _previousTime;
                _previous = current;
                _previousTime = now;
                // Die erste Messung liefert nur den Ausgangswert, eine verstellte Uhr auch.
                if (previous == null || elapsed <= 0) return;

                DayUsage day = _days.FirstOrDefault(item => item.Date == now.Date) ?? AddDay(now);
                double step = Math.Min(elapsed, LongestStep);
                day.MeasuredSeconds += step;
                foreach (var group in processes.GroupBy(process => KeyFor(process.Name), StringComparer.OrdinalIgnoreCase))
                {
                    double cpu = 0;
                    foreach (ProcessTime process in group)
                    {
                        if (previous.TryGetValue((process.Id, process.Created), out double before)) cpu += Math.Max(0, process.CpuSeconds - before);
                        // Ein inzwischen gestartetes Programm zählt von Anfang an.
                        else if (DateTime.FromFileTime(process.Created) >= previousTime.AddSeconds(-1)) cpu += process.CpuSeconds;
                    }
                    if (!day.Programs.TryGetValue(group.Key, out ProgramUsage? usage)) day.Programs[group.Key] = usage = new ProgramUsage();
                    usage.CpuSeconds += cpu;
                    usage.RamSeconds += group.Sum(process => process.PrivateBytes) / 1048576d * step;
                    usage.Seconds += step;
                }
            }
        }

        private DayUsage AddDay(DateTime now)
        {
            var day = new DayUsage { Date = now.Date, FirstMeasured = now };
            _days.Add(day);
            _days.RemoveAll(item => item.Date <= now.Date.AddDays(-KeepDays) || item.Date > now.Date);
            return day;
        }

        // Beide Tage zählen mit.
        public DaySummary Summarize(DateTime from, DateTime to)
        {
            lock (_sync)
            {
                var days = _days.Where(day => day.Date >= from.Date && day.Date <= to.Date).OrderBy(day => day.Date).ToList();
                double allCpu = days.Sum(day => day.Programs.Values.Sum(usage => usage.CpuSeconds));
                var programs = days.SelectMany(day => day.Programs).GroupBy(item => item.Key, StringComparer.OrdinalIgnoreCase).Select(group =>
                {
                    double ram = group.Sum(item => item.Value.RamSeconds), seconds = group.Sum(item => item.Value.Seconds);
                    return (Share: new ProgramShare(group.Key, group.Select(item => item.Value.Label).LastOrDefault(label => label != null) ?? group.Key,
                        allCpu <= 0 ? 0 : group.Sum(item => item.Value.CpuSeconds) / allCpu * 100, seconds <= 0 ? 0 : ram / seconds), Ram: ram);
                }).ToList();
                return new DaySummary(
                    programs.OrderByDescending(item => item.Share.CpuShare).Select(item => item.Share).ToList(),
                    programs.OrderByDescending(item => item.Ram).Select(item => item.Share).ToList(),
                    TimeSpan.FromSeconds(days.Sum(day => day.MeasuredSeconds)), days.FirstOrDefault()?.FirstMeasured);
            }
        }

        public void SetLabel(string key, string label)
        {
            lock (_sync)
                foreach (DayUsage day in _days)
                    if (day.Programs.TryGetValue(key, out ProgramUsage? usage)) usage.Label = label;
        }

        // Nach einer Pause fehlt der Vergleichswert, sonst zählte die Zeit dazwischen mit.
        public void Pause()
        {
            lock (_sync) _previous = null;
        }

        public void Clear()
        {
            lock (_sync)
            {
                _days.Clear();
                _previous = null;
                try { File.Delete(_path); }
                catch (Exception ex) { Logger.LogError("Tagesrückblick löschen", ex); }
            }
        }

        public void Save()
        {
            lock (_sync)
            {
                if (_days.Count == 0) return;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                    string temporary = _path + ".tmp";
                    File.WriteAllText(temporary, JsonSerializer.Serialize(_days));
                    File.Move(temporary, _path, overwrite: true);
                }
                catch (Exception ex) { Logger.LogErrorOnce("Tagesrückblick speichern", ex); }
            }
        }
    }
}
