using System;

namespace WinVora
{
    // Reine Fälligkeitslogik der Automatik, ohne Uhr und ohne Einstellungen.
    internal static class AutomationSchedule
    {
        // Letzter planmäßiger Termin, der nicht nach "jetzt" liegt.
        public static DateTime LatestUtc(DateTime nowUtc, DayOfWeek day, int minuteOfDay, TimeZoneInfo zone)
        {
            DateTime today = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, zone).Date;
            int daysBack = ((int)today.DayOfWeek - (int)day + 7) % 7;
            DateTime candidate = OccurrenceUtc(today.AddDays(-daysBack), minuteOfDay, zone);
            return candidate <= nowUtc ? candidate : OccurrenceUtc(today.AddDays(-daysBack - 7), minuteOfDay, zone);
        }

        // Erster planmäßiger Termin nach "jetzt".
        public static DateTime NextUtc(DateTime nowUtc, DayOfWeek day, int minuteOfDay, TimeZoneInfo zone)
        {
            DateTime today = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, zone).Date;
            int daysAhead = ((int)day - (int)today.DayOfWeek + 7) % 7;
            DateTime candidate = OccurrenceUtc(today.AddDays(daysAhead), minuteOfDay, zone);
            return candidate > nowUtc ? candidate : OccurrenceUtc(today.AddDays(daysAhead + 7), minuteOfDay, zone);
        }

        // Der Anker ist der letzte Lauf oder der Zeitpunkt des Einschaltens.
        // Fehlt er oder liegt er in der Zukunft (Uhr wurde zurückgestellt),
        // zählt ab jetzt. So läuft nichts sofort und nichts bleibt hängen.
        public static DateTime NormalizeAnchor(DateTime? anchorUtc, DateTime nowUtc) =>
            anchorUtc is { } anchor && anchor <= nowUtc ? anchor : nowUtc;

        // Fällig, sobald seit dem Anker ein Termin lag. Mehrere verpasste
        // Termine werden zu einem einzigen Lauf zusammengefasst.
        public static bool IsDue(DateTime nowUtc, DateTime anchorUtc, DayOfWeek day, int minuteOfDay, TimeZoneInfo zone) =>
            LatestUtc(nowUtc, day, minuteOfDay, zone) > anchorUtc;

        private static DateTime OccurrenceUtc(DateTime localDate, int minuteOfDay, TimeZoneInfo zone)
        {
            DateTime local = DateTime.SpecifyKind(localDate.Date.AddMinutes(minuteOfDay), DateTimeKind.Unspecified);
            // Uhrzeit fällt in die übersprungene Stunde: kurz danach laufen.
            while (zone.IsInvalidTime(local)) local = local.AddMinutes(15);
            if (!zone.IsAmbiguousTime(local)) return TimeZoneInfo.ConvertTimeToUtc(local, zone);

            // Doppelte Stunde: nur das erste Vorkommen zählt.
            TimeSpan[] offsets = zone.GetAmbiguousTimeOffsets(local);
            TimeSpan offset = offsets[0] > offsets[1] ? offsets[0] : offsets[1];
            return DateTime.SpecifyKind(local - offset, DateTimeKind.Utc);
        }
    }
}
