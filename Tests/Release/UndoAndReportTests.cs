using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinVora.Tests;

[TestClass]
public sealed class IneffectiveUpdateTests
{
    private static readonly DateTime Now = new(2026, 12, 23, 18, 0, 0, DateTimeKind.Utc);

    private static WingetPackage Package(string version, string available, string id = "Vendor.App") =>
        new() { Id = id, Name = "App", Version = version, Available = available };

    [TestMethod]
    public void AnUnchangedUpdateIsRememberedUntilOneOfTheVersionsChanges()
    {
        var entries = new List<IneffectiveUpdateEntry>();
        IneffectiveUpdates.Remember(entries, Package("1.0", "2.0"), false, Now);
        Assert.IsNotNull(IneffectiveUpdates.Find(entries, Package("1.0.0", "2.0", "vendor.app")));
        Assert.IsNull(IneffectiveUpdates.Find(entries, Package("1.0", "2.1")));
        Assert.IsNull(IneffectiveUpdates.Find(entries, Package("1.5", "2.0")));

        IneffectiveUpdates.Prune(entries, new[] { Package("1.0", "2.0") });
        IneffectiveUpdates.Prune(entries, new[] { Package("1.0", "2.0", "Other.App") });
        Assert.AreEqual(1, entries.Count, "Eine unvollständige Abfrage darf nichts vergessen.");
        IneffectiveUpdates.Prune(entries, new[] { Package("1.0", "2.1") });
        Assert.AreEqual(0, entries.Count);
    }

    [TestMethod]
    public void RepeatedAttemptsKeepOneEntryAndNewInstallationsNone()
    {
        var entries = new List<IneffectiveUpdateEntry>();
        IneffectiveUpdates.Remember(entries, Package("1.0", "2.0"), true, Now);
        IneffectiveUpdates.Remember(entries, Package("1.0", "2.0"), false, Now.AddHours(1));
        IneffectiveUpdates.Remember(entries, Package("", ""), false, Now);
        Assert.AreEqual(1, entries.Count);
        Assert.IsFalse(entries[0].AwaitingRestart);
        IneffectiveUpdates.Forget(entries, "VENDOR.APP");
        Assert.AreEqual(0, entries.Count);
    }

    [TestMethod]
    public void APendingRestartOnlyExcusesTheOldVersionUntilWindowsRestarted()
    {
        var entry = new IneffectiveUpdateEntry { PackageId = "A", RecordedUtc = Now, AwaitingRestart = true };
        Assert.IsTrue(IneffectiveUpdates.IsWaitingForRestart(entry, Now.AddDays(-1)));
        Assert.IsFalse(IneffectiveUpdates.IsWaitingForRestart(entry, Now.AddMinutes(5)));
        entry.AwaitingRestart = false;
        Assert.IsFalse(IneffectiveUpdates.IsWaitingForRestart(entry, Now.AddDays(-1)));
    }

    [TestMethod]
    public void EntriesSurviveStorage()
    {
        var settings = new AppSettings();
        IneffectiveUpdates.Remember(settings.IneffectiveUpdates, Package("1.0", "2.0"), true, Now);
        AppSettings loaded = AppSettings.Parse(settings.SerializeForStorage());
        var entry = IneffectiveUpdates.Find(loaded.IneffectiveUpdates, Package("1.0", "2.0"));
        Assert.IsNotNull(entry);
        Assert.IsTrue(entry.AwaitingRestart);
        Assert.AreEqual(Now, entry.RecordedUtc);
        Assert.AreEqual(0, AppSettings.Parse("{\"IneffectiveUpdates\":[null,{\"Version\":\"1\"}]}").IneffectiveUpdates.Count);
    }
}

[TestClass]
public sealed class ChangeLogTests
{
    private static readonly DateTime Now = new(2026, 12, 23, 18, 0, 0, DateTimeKind.Utc);
    private string _path = "";

    [TestInitialize]
    public void Prepare() => _path = Path.Combine(Path.GetTempPath(), $"winvora-changes-{Guid.NewGuid():N}.json");

    [TestCleanup]
    public void Clean() => File.Delete(_path);

    private static ChangeRecord Toggle(string oldValue, string newValue, int minutes = 0, string target = "App") => new()
    {
        Kind = ChangeKind.StartupToggle, Target = target, Name = target,
        OldValue = oldValue, NewValue = newValue, TimestampUtc = Now.AddMinutes(minutes)
    };

    [TestMethod]
    public void SwitchingBackRightAwayLeavesNothingToUndo()
    {
        ChangeLog log = ChangeLog.Load(_path);
        log.Add(Toggle("True", "False"));
        log.Add(Toggle("False", "True", 1));
        Assert.AreEqual(0, log.Records.Count);

        log.Add(Toggle("True", "False", 2));
        log.Add(Toggle("False", "True", 30));
        Assert.AreEqual(2, log.Records.Count);
    }

    [TestMethod]
    public void QuickStepsAreMergedButKeepTheFirstOldValue()
    {
        ChangeLog log = ChangeLog.Load(_path);
        log.Add(Toggle("A", "B"));
        log.Add(Toggle("B", "C", 1));
        log.Add(Toggle("A", "B", 1, "Other"));
        ChangeRecord merged = log.Records.Single(record => record.Target == "App");
        Assert.AreEqual("A", merged.OldValue);
        Assert.AreEqual("C", merged.NewValue);
    }

    [TestMethod]
    public void RecordsAndTheirUndoneMarkSurviveARestartAndStayLimited()
    {
        ChangeLog log = ChangeLog.Load(_path);
        for (int i = 0; i < ChangeLog.MaxRecords + 5; i++) log.Add(Toggle("True", "False", i, $"App{i}"));
        log.MarkUndone(log.Records[0], Now);
        ChangeLog loaded = ChangeLog.Load(_path);
        Assert.AreEqual(ChangeLog.MaxRecords, loaded.Records.Count);
        Assert.AreEqual($"App{ChangeLog.MaxRecords + 4}", loaded.Records[0].Name);
        Assert.AreEqual(Now, loaded.Records[0].UndoneUtc);
        Assert.IsNull(loaded.Records[1].UndoneUtc);
    }

    [TestMethod]
    public void ADamagedFileStartsAnEmptyList()
    {
        File.WriteAllText(_path, "{kaputt");
        Assert.AreEqual(0, ChangeLog.Load(_path).Records.Count);
    }
}

[TestClass]
public sealed class SettingChangeTests
{
    [TestMethod]
    public void EveryRecordedSettingCanBeRestored()
    {
        var settings = new AppSettings();
        var before = SettingChanges.Capture(settings);
        settings.ColorScheme = "Dark";
        settings.UseMica = false;
        settings.AutomationMinuteOfDay = 7 * 60 + 5;
        settings.StorageGrowthWarningBytes = 5L * 1024 * 1024 * 1024;
        settings.HiddenDashboardCards.Add("Gpu");
        settings.WindowWidth = 1000;
        var changes = SettingChanges.Compare(before, SettingChanges.Capture(settings), DateTime.UtcNow).ToList();
        Assert.AreEqual(5, changes.Count, "Fenstergrößen gehören nicht dazu.");

        foreach (ChangeRecord change in changes) SettingChanges.Apply(settings, change.Target, change.OldValue);
        CollectionAssert.AreEquivalent(before, SettingChanges.Capture(settings));
        Assert.AreEqual(1000, settings.WindowWidth);
    }

    [TestMethod]
    public void AllSettingsHaveReadableNamesAndValues()
    {
        var values = SettingChanges.Capture(new AppSettings());
        foreach (string name in SettingChanges.Names)
        {
            Assert.AreNotEqual(name, SettingChanges.Label(name));
            Assert.AreNotEqual("WinVora", SettingChanges.Label(name), name);
            string text = SettingChanges.Describe(name, values[name]);
            Assert.IsFalse(string.IsNullOrWhiteSpace(text) || text.Contains('"') || text.Contains('['), $"{name}: {text}");
        }
        Assert.AreEqual("18:00", SettingChanges.Describe(nameof(AppSettings.AutomationMinuteOfDay), "1080"));
    }

    [TestMethod]
    public void RemovedStartupEntriesComeBackUnchanged()
    {
        string name = $"WinVoraTest-{Guid.NewGuid():N}";
        var stored = new StoredStartupCommand(@"""%ProgramFiles%\WinVoraTest\nicht-da.exe"" --still", true);
        try
        {
            // Als deaktivierter Eintrag angelegt, damit Windows ihn nie startet.
            Assert.IsTrue(AutostartService.Restore(name, stored, enabled: false));
            Assert.AreEqual(stored, AutostartService.ReadStored(name));
            Assert.IsFalse(AutostartService.Restore(name, stored, enabled: false), "Vorhandene Einträge bleiben unberührt.");
            Assert.IsTrue(AutostartService.RemoveEntry(new AutostartEntry(name, "", false)));
            Assert.IsNull(AutostartService.ReadStored(name));
        }
        finally { AutostartService.RemoveEntry(new AutostartEntry(name, "", false)); }
    }
}

[TestClass]
public sealed class WeeklyReportTests
{
    private static readonly DateTime Now = new(2026, 12, 23, 18, 0, 0, DateTimeKind.Utc);

    private static PcStateSnapshot State(double daysAgo, string programs = "", string startup = "", long free = 0)
    {
        var state = new PcStateSnapshot { CapturedUtc = Now.AddDays(-daysAgo) };
        foreach (string item in programs.Split(';', StringSplitOptions.RemoveEmptyEntries))
            state.Programs[item.Split('=')[0]] = item.Split('=')[1];
        foreach (string item in startup.Split(';', StringSplitOptions.RemoveEmptyEntries)) state.StartupEntries.Add(item);
        state.DriveFreeBytes["C:\\"] = free;
        return state;
    }

    private static ActivityLogEntry Update(string name, string result, double daysAgo, string old = "1.0") => new()
    {
        TimestampUtc = Now.AddDays(-daysAgo), PackageId = $"Vendor.{name}", TextDe = $"{name}: x", TextEn = $"{name}: x",
        OldVersion = old, NewVersion = "2.0", Result = result
    };

    private static WeeklyReportRow Row(WeeklyReport report, string key) => report.Rows.Single(row => row.Title == Localization.T(key));

    [TestMethod]
    public void OneStatePerDayIsKeptAndTheBaselineIsAWeekOld()
    {
        var history = new List<PcStateSnapshot>();
        for (int day = 20; day >= 0; day--) history = PcStateHistory.Append(history, null, State(day));
        PcStateSnapshot current = State(0);
        history = PcStateHistory.Append(history, null, current);
        Assert.AreEqual(8, history.Count);
        Assert.AreEqual(Now.AddDays(-7), PcStateHistory.FindBaseline(history, current, Now)!.CapturedUtc);
    }

    [TestMethod]
    public void TheLastStartIsUsedUntilOlderStatesExistButNeverAVeryOldOne()
    {
        PcStateSnapshot current = State(0);
        var history = PcStateHistory.Append(Array.Empty<PcStateSnapshot>(), State(2), current);
        Assert.AreEqual(Now.AddDays(-2), PcStateHistory.FindBaseline(history, current, Now)!.CapturedUtc);
        history = PcStateHistory.Append(Array.Empty<PcStateSnapshot>(), State(60), current);
        Assert.IsNull(PcStateHistory.FindBaseline(history, current, Now));
    }

    [TestMethod]
    public void ProgramsWithTheVersionInTheirNameCountAsUpdated()
    {
        PcStateDifference difference = PcStateHistory.Compare(
            State(7, "7-Zip 23.01 (x64)|Igor=23.01;Alt|X=1;Tool|Y=1.0", "Chat|C:\\1\\chat.exe;Weg|w.exe", 500),
            State(0, "7-Zip 24.08 (x64)|Igor=24.08;Neu|X=1;Tool|Y=1.1", "Chat|C:\\2\\chat.exe;Neu|n.exe", 300));
        CollectionAssert.AreEqual(new[] { "Neu" }, difference.Installed.ToArray());
        CollectionAssert.AreEqual(new[] { "Alt" }, difference.Removed.ToArray());
        Assert.AreEqual(2, difference.Updated.Count);
        Assert.IsTrue(difference.Updated.Any(text => text.StartsWith("7-Zip") && text.Contains("23.01 → 24.08")));
        CollectionAssert.AreEqual(new[] { "Neu" }, difference.StartupAdded.ToArray());
        CollectionAssert.AreEqual(new[] { "Weg" }, difference.StartupRemoved.ToArray());
        Assert.AreEqual(-200, difference.FreeSpaceDifferenceBytes);
    }

    [TestMethod]
    public void TheReportCountsOnlyTheLastSevenDaysAndTheFinalResult()
    {
        var log = new[]
        {
            Update("Gut", "Successful", 1), Update("Neustart", "RestartRequired", 2), Update("Gleich", "Unverified", 1),
            Update("Doch", "Successful", 1), Update("Doch", "Failed", 1.1), Update("Defekt", "Failed", 3), Update("Alt", "Successful", 8),
            // Sammeleinträge ohne Paket dürfen Updates nicht doppelt zählen.
            new ActivityLogEntry { TimestampUtc = Now.AddDays(-1), TextDe = "2 Programm(e) aktualisiert", TextEn = "2", Result = "Successful" },
            new ActivityLogEntry { TimestampUtc = Now.AddDays(-1), TextDe = "a", TextEn = "a", Category = "Cleanup", FreedBytes = 1024 },
            new ActivityLogEntry { TimestampUtc = Now.AddDays(-2), TextDe = "b", TextEn = "b", Category = "Cleanup", FreedBytes = 1024 },
            new ActivityLogEntry { TimestampUtc = Now.AddDays(-9), TextDe = "c", TextEn = "c", Category = "Cleanup", FreedBytes = 1024 }
        };
        var own = new[]
        {
            new ChangeRecord { TimestampUtc = Now.AddDays(-1) }, new ChangeRecord { TimestampUtc = Now.AddDays(-1), UndoneUtc = Now }
        };
        WeeklyReport report = WeeklyReportBuilder.Build(log, own, null, Now);
        Assert.AreEqual("3", Row(report, "Week.Updated").Value);
        Assert.AreEqual("2", Row(report, "Week.NotUpdated").Value);
        Assert.AreEqual(Localization.F("Week.Freed", "2 KB"), Row(report, "Week.Cleaned").Value);
        Assert.AreEqual(2, Row(report, "Week.Cleaned").Details.Count);
        Assert.AreEqual("1", Row(report, "Week.OwnChanges").Value);
        CollectionAssert.Contains(report.Notes.ToArray(), Localization.T("Week.NoComparison"));
        Assert.IsFalse(report.Notes.Contains(Localization.T("Week.LogTruncated")));
        Assert.IsTrue(WeeklyReportBuilder.Build(log[..3], own, null, Now, logLimit: 3).Notes.Contains(Localization.T("Week.LogTruncated")));
        StringAssert.Contains(WeeklyReportBuilder.ToHtml(report), "Neustart (1.0 → 2.0)");
    }
}
