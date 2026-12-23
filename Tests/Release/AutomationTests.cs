using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinVora.Tests;

[TestClass]
public class AutomationTests
{
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("W. Europe Standard Time");
    private const int SixPm = 18 * 60;

    private static DateTime Utc(int year, int month, int day, int hour, int minute = 0) =>
        new(year, month, day, hour, minute, 0, DateTimeKind.Utc);

    [TestMethod]
    public void ScheduleFindsPreviousAndNextOccurrence()
    {
        // Mittwoch, 23.12.2026, 12:00 Uhr in Berlin. Termin: Sonntag 18:00 Uhr.
        DateTime now = Utc(2026, 12, 23, 11);
        Assert.AreEqual(Utc(2026, 12, 20, 17), AutomationSchedule.LatestUtc(now, DayOfWeek.Sunday, SixPm, Berlin));
        Assert.AreEqual(Utc(2026, 12, 27, 17), AutomationSchedule.NextUtc(now, DayOfWeek.Sunday, SixPm, Berlin));
    }

    [TestMethod]
    public void ScheduleHandlesTheScheduledDayBeforeAtAndAfterTheTime()
    {
        DateTime due = Utc(2026, 12, 27, 17);
        Assert.AreEqual(due.AddDays(-7), AutomationSchedule.LatestUtc(due.AddMinutes(-1), DayOfWeek.Sunday, SixPm, Berlin));
        Assert.AreEqual(due, AutomationSchedule.LatestUtc(due, DayOfWeek.Sunday, SixPm, Berlin));
        Assert.AreEqual(due, AutomationSchedule.NextUtc(due.AddMinutes(-1), DayOfWeek.Sunday, SixPm, Berlin));
        Assert.AreEqual(due.AddDays(7), AutomationSchedule.NextUtc(due, DayOfWeek.Sunday, SixPm, Berlin));
    }

    [TestMethod]
    public void SwitchingOnNeverRunsImmediately()
    {
        DateTime enabled = Utc(2026, 12, 23, 11);
        DateTime anchor = AutomationSchedule.NormalizeAnchor(null, enabled);
        Assert.AreEqual(enabled, anchor);
        Assert.IsFalse(AutomationSchedule.IsDue(enabled, anchor, DayOfWeek.Sunday, SixPm, Berlin));
        Assert.IsTrue(AutomationSchedule.IsDue(Utc(2026, 12, 27, 17), anchor, DayOfWeek.Sunday, SixPm, Berlin));
    }

    [TestMethod]
    public void SeveralMissedRunsAreCaughtUpOnce()
    {
        DateTime now = Utc(2026, 12, 23, 11);
        DateTime lastRun = now.AddDays(-40);
        Assert.IsTrue(AutomationSchedule.IsDue(now, lastRun, DayOfWeek.Sunday, SixPm, Berlin));
        Assert.IsFalse(AutomationSchedule.IsDue(now.AddMinutes(1), now, DayOfWeek.Sunday, SixPm, Berlin));
    }

    [TestMethod]
    public void ClockSetBackNeitherRunsNowNorBlocksForever()
    {
        DateTime now = Utc(2026, 12, 23, 11);
        DateTime anchor = AutomationSchedule.NormalizeAnchor(now.AddYears(4), now);
        Assert.AreEqual(now, anchor);
        Assert.IsFalse(AutomationSchedule.IsDue(now, anchor, DayOfWeek.Sunday, SixPm, Berlin));
        Assert.IsTrue(AutomationSchedule.IsDue(now.AddDays(7), anchor, DayOfWeek.Sunday, SixPm, Berlin));
    }

    [TestMethod]
    public void SkippedHourInSpringRunsShortlyAfterwards()
    {
        // 28.03.2027: Von 02:00 springt die Uhr auf 03:00. Termin 02:30 Uhr.
        DateTime occurrence = AutomationSchedule.NextUtc(Utc(2027, 3, 27, 12), DayOfWeek.Sunday, 150, Berlin);
        Assert.AreEqual(Utc(2027, 3, 28, 1), occurrence);
    }

    [TestMethod]
    public void RepeatedHourInAutumnRunsOnlyOnce()
    {
        // 31.10.2027: 02:30 Uhr gibt es zweimal. Nur das erste Mal zählt.
        DateTime first = Utc(2027, 10, 31, 0, 30);
        Assert.AreEqual(first, AutomationSchedule.NextUtc(Utc(2027, 10, 30, 12), DayOfWeek.Sunday, 150, Berlin));
        Assert.IsFalse(AutomationSchedule.IsDue(first.AddHours(1), first, DayOfWeek.Sunday, 150, Berlin));
        Assert.AreEqual(Utc(2027, 11, 7, 1, 30), AutomationSchedule.NextUtc(first.AddHours(1), DayOfWeek.Sunday, 150, Berlin));
    }

    [TestMethod]
    public void LocalTimeStaysTheSameAcrossTheClockChange()
    {
        // Sommerzeit 16:00 UTC, Winterzeit 17:00 UTC, beides 18:00 Uhr.
        Assert.AreEqual(Utc(2027, 10, 24, 16), AutomationSchedule.LatestUtc(Utc(2027, 10, 25, 12), DayOfWeek.Sunday, SixPm, Berlin));
        Assert.AreEqual(Utc(2027, 10, 31, 17), AutomationSchedule.NextUtc(Utc(2027, 10, 25, 12), DayOfWeek.Sunday, SixPm, Berlin));
    }

    [DataTestMethod]
    [DataRow(@"C:\Users\Demo\AppData\Local\Temp\", true)]
    [DataRow(@"C:\Users\Demo\AppData\Local\Temp\2", true)]
    [DataRow(@"D:\Daten\tmp", true)]
    [DataRow(@"C:\", false)]
    [DataRow(@"C:\Temp", false)]
    [DataRow(@"C:\Users\Demo", false)]
    [DataRow(@"C:\Users\Demo\Temp\..", false)]
    [DataRow(@"Temp", false)]
    [DataRow("", false)]
    [DataRow(null, false)]
    public void OnlyRealTempFoldersAreCleaned(string? path, bool expected) =>
        Assert.AreEqual(expected, OldTempFileCleaner.IsSafeRoot(path));

    [TestMethod]
    public void TempCleanupRemovesOnlyOldFiles()
    {
        string sandbox = Path.Combine(Path.GetTempPath(), $"WinVoraTests-{Guid.NewGuid():N}");
        string root = Path.Combine(sandbox, "Temp");
        try
        {
            DateTime now = DateTime.UtcNow;
            string oldFile = Create(root, "alt.tmp", now.AddDays(-20), now.AddDays(-20));
            string newFile = Create(root, "neu.tmp", now, now);
            // Gerade entpackte Dateien tragen oft ein altes Änderungsdatum.
            string unpacked = Create(root, "entpackt.dll", now, now.AddDays(-400));
            string nested = Create(Path.Combine(root, "alt"), "innen.tmp", now.AddDays(-20), now.AddDays(-20));
            Directory.SetCreationTimeUtc(Path.Combine(root, "alt"), now.AddDays(-20));
            string outside = Create(sandbox, "draussen.tmp", now.AddDays(-20), now.AddDays(-20));

            OldTempCleanupResult result = OldTempFileCleaner.Clean(root, now, CancellationToken.None);

            Assert.AreEqual(2, result.DeletedFiles);
            Assert.AreEqual(8, result.FreedBytes);
            Assert.IsFalse(File.Exists(oldFile));
            Assert.IsFalse(Directory.Exists(Path.GetDirectoryName(nested)));
            Assert.IsTrue(File.Exists(newFile));
            Assert.IsTrue(File.Exists(unpacked));
            Assert.IsTrue(File.Exists(outside));
        }
        finally { Directory.Delete(sandbox, recursive: true); }
    }

    private static string Create(string folder, string name, DateTime createdUtc, DateTime writtenUtc)
    {
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, name);
        File.WriteAllText(path, "test");
        File.SetCreationTimeUtc(path, createdUtc);
        File.SetLastWriteTimeUtc(path, writtenUtc);
        return path;
    }

    [TestMethod]
    public void TrayArgumentIsRecognizedInBothForms()
    {
        Assert.IsTrue(TrayLaunch.IsRequested(new[] { "WinVora.exe", "--tray" }));
        Assert.IsFalse(TrayLaunch.IsRequested(new[] { "WinVora.exe", "--trayx" }));
        Assert.IsTrue(TrayLaunch.IsRequested(TrayLaunch.BuildRunCommand(@"C:\Program Files\WinVora\WinVora.exe", true)));
        Assert.IsFalse(TrayLaunch.IsRequested(TrayLaunch.BuildRunCommand(@"C:\Program Files\WinVora\WinVora.exe", false)));
        Assert.IsFalse(TrayLaunch.IsRequested((string?)null));
    }

    [TestMethod]
    public void EverythingAutomaticIsOffByDefault()
    {
        var settings = new AppSettings();
        Assert.IsFalse(settings.AutomationEnabled);
        Assert.IsFalse(settings.AutomationCleanTemp);
        Assert.IsFalse(settings.KeepRunningInTray);
        Assert.IsFalse(settings.AutoStartWithWindows);
        Assert.IsFalse(settings.AutoStartMinimized);
    }
}
