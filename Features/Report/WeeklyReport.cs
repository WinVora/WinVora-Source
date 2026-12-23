using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace WinVora
{
    // Eine Zeile des Wochenberichts. Details nennt die einzelnen Programme oder Vorgänge.
    internal sealed record WeeklyReportRow(string Glyph, string Title, string Value, IReadOnlyList<string> Details);

    internal sealed record WeeklyReport(DateTime FromUtc, DateTime ToUtc, IReadOnlyList<WeeklyReportRow> Rows, IReadOnlyList<string> Notes);

    // Fasst Verlauf, Tagesstände und eigene Änderungen der letzten 7 Tage zusammen.
    internal static class WeeklyReportBuilder
    {
        internal const string CleanupCategory = "Cleanup";

        public static WeeklyReport Build(
            IReadOnlyList<ActivityLogEntry> log, IReadOnlyList<ChangeRecord> ownChanges,
            PcStateDifference? pc, DateTime nowUtc, int logLimit = 100)
        {
            DateTime from = nowUtc - PcStateHistory.Week;
            var culture = CultureInfo.GetCultureInfo(Localization.CurrentLanguage == "en" ? "en-US" : "de-DE");
            var recent = log.Where(entry => entry.TimestampUtc >= from && entry.TimestampUtc <= nowUtc)
                .OrderByDescending(entry => entry.TimestampUtc).ToList();
            var updates = recent.Where(entry => !string.IsNullOrWhiteSpace(entry.PackageId)).ToList();
            var updated = updates.Where(IsInstalled).ToList();
            // Pro Programm zählt nur der letzte Versuch. Was danach geklappt hat, ist kein Fehler mehr.
            var notUpdated = updates.GroupBy(entry => entry.PackageId!, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First()).Where(entry => entry.Result is "Failed" or "Unverified").ToList();
            var cleanups = recent.Where(entry => entry.Category == CleanupCategory).ToList();
            long freed = cleanups.Sum(entry => entry.FreedBytes ?? 0);
            string nothing = Localization.T("Week.Nothing");

            var rows = new List<WeeklyReportRow>
            {
                new("\uE895", Localization.T("Week.Updated"), updated.Count == 0 ? nothing : updated.Count.ToString(culture),
                    updated.Select(entry => string.IsNullOrWhiteSpace(entry.OldVersion)
                        ? $"{ProgramName(entry)} ({Localization.T("Week.NewlyInstalled")})"
                        : $"{ProgramName(entry)} ({entry.OldVersion} → {entry.NewVersion})").ToList())
            };
            if (notUpdated.Count > 0)
                rows.Add(new("\uE7BA", Localization.T("Week.NotUpdated"), notUpdated.Count.ToString(culture),
                    notUpdated.Select(entry =>
                        $"{ProgramName(entry)} ({Localization.T(entry.Result == "Failed" ? "Week.Failed" : "Week.Unchanged")})").ToList()));
            rows.Add(new("\uE74D", Localization.T("Week.Cleaned"),
                cleanups.Count == 0 ? nothing
                    : freed > 0 ? Localization.F("Week.Freed", StorageService.FormatBytes(freed))
                    : cleanups.Count == 1 ? Localization.T("Week.CleanupOne") : Localization.F("Week.CleanupCount", cleanups.Count),
                cleanups.Select(entry => $"{entry.TimestampUtc.ToLocalTime().ToString("d", culture)}: " +
                    (Localization.CurrentLanguage == "en" ? entry.TextEn : entry.TextDe)).ToList()));

            if (pc != null)
            {
                rows.Add(new("\uE71D", Localization.T("Week.Programs"),
                    pc.Installed.Count + pc.Removed.Count + pc.Updated.Count == 0 ? nothing
                        : Localization.F("Week.ProgramsValue", pc.Installed.Count, pc.Removed.Count, pc.Updated.Count),
                    pc.Installed.Select(name => Localization.F("Week.New", name))
                        .Concat(pc.Removed.Select(name => Localization.F("Week.Removed", name))).Concat(pc.Updated).ToList()));
                rows.Add(new("\uE768", Localization.T("Week.Startup"),
                    pc.StartupAdded.Count + pc.StartupRemoved.Count == 0 ? nothing
                        : Localization.F("Week.StartupValue", pc.StartupAdded.Count, pc.StartupRemoved.Count),
                    pc.StartupAdded.Select(name => Localization.F("Week.New", name))
                        .Concat(pc.StartupRemoved.Select(name => Localization.F("Week.Removed", name))).ToList()));
                rows.Add(new("\uEDA2", Localization.T("Week.FreeSpace"), FormatDifference(pc.FreeSpaceDifferenceBytes), Array.Empty<string>()));
            }

            int own = ownChanges.Count(change => change.UndoneUtc == null && change.TimestampUtc >= from && change.TimestampUtc <= nowUtc);
            rows.Add(new("\uE7A7", Localization.T("Week.OwnChanges"), own == 0 ? nothing : own.ToString(culture),
                own == 0 ? Array.Empty<string>() : new[] { Localization.T("Week.OwnChangesHint") }));

            var notes = new List<string>
            {
                pc == null
                    ? Localization.T("Week.NoComparison")
                    : Localization.F("Week.ComparedWith", pc.ToUtc.ToLocalTime().ToString("g", culture), pc.FromUtc.ToLocalTime().ToString("g", culture))
            };
            if (log.Count >= logLimit && log.Min(entry => entry.TimestampUtc) > from) notes.Add(Localization.T("Week.LogTruncated"));
            return new WeeklyReport(from, nowUtc, rows, notes);
        }

        // Kurzfassung für die Seite, die gespeicherte Datei enthält alles.
        public static string Shorten(IReadOnlyList<string> details, int limit = 5) =>
            details.Count <= limit
                ? string.Join("\n", details)
                : string.Join("\n", details.Take(limit).Append(Localization.F("Week.More", details.Count - limit)));

        public static string Intro(WeeklyReport report)
        {
            var culture = CultureInfo.GetCultureInfo(Localization.CurrentLanguage == "en" ? "en-US" : "de-DE");
            return Localization.F("Week.Intro", report.FromUtc.ToLocalTime().ToString("d", culture), report.ToUtc.ToLocalTime().ToString("d", culture));
        }

        public static string ToHtml(WeeklyReport report) => PcReportBuilder.Build(
            Localization.T("Week.Title"),
            Intro(report) + ". " + string.Join(" ", report.Notes),
            report.Rows.Select(row => new PcReportSection(row.Title,
                new[] { (row.Value, string.Join("\n", row.Details)) })),
            Localization.CurrentLanguage);

        private static bool IsInstalled(ActivityLogEntry entry) => entry.Result is "Successful" or "RestartRequired";

        // Der Verlauf speichert "Name: Ergebnis".
        private static string ProgramName(ActivityLogEntry entry) =>
            entry.TextDe.LastIndexOf(": ", StringComparison.Ordinal) is var end and > 0 ? entry.TextDe[..end] : entry.PackageId ?? "";

        private static string FormatDifference(long bytes) => bytes switch
        {
            < 0 => $"−{StorageService.FormatBytes(-bytes)}",
            > 0 => $"+{StorageService.FormatBytes(bytes)}",
            _ => "0 B"
        };
    }
}
