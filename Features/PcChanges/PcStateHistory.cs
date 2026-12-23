using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WinVora
{
    // Was sich zwischen zwei Ständen am PC geändert hat, mit Namen statt nur Zahlen.
    internal sealed record PcStateDifference(
        DateTime FromUtc,
        DateTime ToUtc,
        IReadOnlyList<string> Installed,
        IReadOnlyList<string> Removed,
        IReadOnlyList<string> Updated,
        IReadOnlyList<string> StartupAdded,
        IReadOnlyList<string> StartupRemoved,
        long FreeSpaceDifferenceBytes);

    // Bewahrt pro Tag einen Stand auf, damit der Wochenbericht weiter zurückblicken
    // kann als bis zum letzten Start.
    internal static class PcStateHistory
    {
        internal static readonly TimeSpan Week = TimeSpan.FromDays(7);
        // War der PC länger aus, ist ein älterer Stand kein Wochenvergleich mehr.
        internal static readonly TimeSpan MaxAge = TimeSpan.FromDays(14);

        private static readonly Regex VersionInName = new(@"\s*[-(]?\s*\bv?\d+(?:\.\d+)+\)?", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        private static string HistoryPath => AppDataPaths.File("pc-history.json");

        public static IReadOnlyList<PcStateSnapshot> Update(PcStateSnapshot? previous, PcStateSnapshot current)
        {
            var history = Append(Load(), previous, current);
            Save(history);
            return history;
        }

        internal static List<PcStateSnapshot> Append(
            IEnumerable<PcStateSnapshot> stored, PcStateSnapshot? previous, PcStateSnapshot current)
        {
            var all = stored.ToList();
            // Beim ersten Mal zählt der Stand des letzten Starts als Anfang.
            if (all.Count == 0 && previous != null) all.Add(previous);
            all.Add(current);
            var days = all.Where(item => item.CapturedUtc <= current.CapturedUtc && current.CapturedUtc - item.CapturedUtc <= MaxAge)
                .OrderBy(item => item.CapturedUtc)
                .GroupBy(item => item.CapturedUtc.ToLocalTime().Date)
                .Select(day => day.First())
                .ToList();
            // Älter als eine Woche wird nur noch der jüngste Stand gebraucht.
            int beforeWeek = days.Count(item => current.CapturedUtc - item.CapturedUtc >= Week);
            if (beforeWeek > 1) days.RemoveRange(0, beforeWeek - 1);
            return days;
        }

        // Der jüngste Stand, der mindestens eine Woche alt ist, sonst der älteste vorhandene.
        internal static PcStateSnapshot? FindBaseline(IReadOnlyList<PcStateSnapshot> history, PcStateSnapshot current, DateTime nowUtc)
        {
            var earlier = history.Where(item => item.CapturedUtc < current.CapturedUtc && nowUtc - item.CapturedUtc <= MaxAge)
                .OrderBy(item => item.CapturedUtc).ToList();
            return earlier.LastOrDefault(item => nowUtc - item.CapturedUtc >= Week) ?? earlier.FirstOrDefault();
        }

        internal static PcStateDifference Compare(PcStateSnapshot before, PcStateSnapshot after)
        {
            var installed = after.Programs.Where(pair => !ContainsKey(before.Programs, pair.Key)).ToList();
            var removed = before.Programs.Where(pair => !ContainsKey(after.Programs, pair.Key)).ToList();
            var updated = new List<string>();
            foreach (var pair in after.Programs)
            {
                string? oldVersion = before.Programs
                    .Where(old => old.Key.Equals(pair.Key, StringComparison.OrdinalIgnoreCase))
                    .Select(old => old.Value).FirstOrDefault();
                if (oldVersion != null && !oldVersion.Equals(pair.Value, StringComparison.OrdinalIgnoreCase))
                    updated.Add(DescribeUpdate(ProgramName(pair.Key), oldVersion, pair.Value));
            }
            // Manche Programme tragen die Version im Namen. Das ist ein Update und
            // kein entferntes plus ein neues Programm.
            foreach (var item in installed.ToList())
            {
                int match = removed.FindIndex(old => WithoutVersion(old.Key).Equals(WithoutVersion(item.Key), StringComparison.OrdinalIgnoreCase));
                if (match < 0) continue;
                updated.Add(DescribeUpdate(ProgramName(WithoutVersion(item.Key)), removed[match].Value, item.Value));
                removed.RemoveAt(match);
                installed.Remove(item);
            }

            // Nur die Namen vergleichen, denn mit einem Update ändert sich oft der Pfad.
            var startupBefore = before.StartupEntries.Select(StartupName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var startupAfter = after.StartupEntries.Select(StartupName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return new PcStateDifference(
                before.CapturedUtc, after.CapturedUtc,
                Sorted(installed.Select(pair => ProgramName(pair.Key))),
                Sorted(removed.Select(pair => ProgramName(pair.Key))),
                Sorted(updated),
                Sorted(startupAfter.Except(startupBefore, StringComparer.OrdinalIgnoreCase)),
                Sorted(startupBefore.Except(startupAfter, StringComparer.OrdinalIgnoreCase)),
                PcChangesService.Compare(before, after).FreeSpaceDifferenceBytes);
        }

        private static bool ContainsKey(Dictionary<string, string> values, string key) =>
            values.Keys.Contains(key, StringComparer.OrdinalIgnoreCase);

        private static string DescribeUpdate(string name, string oldVersion, string newVersion) =>
            oldVersion.Length > 0 && newVersion.Length > 0 ? $"{name} ({oldVersion} → {newVersion})" : name;

        // Schlüssel haben die Form "Name|Herausgeber" und "Name|Befehl".
        private static string ProgramName(string key) => key.LastIndexOf('|') is var end and > 0 ? key[..end] : key;
        private static string StartupName(string key) => key.IndexOf('|') is var end and > 0 ? key[..end] : key;
        private static string WithoutVersion(string key) => VersionInName.Replace(key, "");

        private static List<string> Sorted(IEnumerable<string> values) =>
            values.OrderBy(value => value, StringComparer.CurrentCultureIgnoreCase).ToList();

        private static List<PcStateSnapshot> Load()
        {
            try
            {
                return File.Exists(HistoryPath)
                    ? (JsonSerializer.Deserialize<List<PcStateSnapshot?>>(File.ReadAllText(HistoryPath)) ?? new())
                        .OfType<PcStateSnapshot>().ToList()
                    : new();
            }
            catch (Exception ex) { Logger.LogError("Tagesstände lesen", ex); return new(); }
        }

        private static void Save(List<PcStateSnapshot> history)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(HistoryPath)!);
                string temporary = HistoryPath + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(history));
                File.Move(temporary, HistoryPath, overwrite: true);
            }
            catch (Exception ex) { Logger.LogError("Tagesstände speichern", ex); }
        }
    }
}
