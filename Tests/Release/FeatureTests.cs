using System.Globalization;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinVora.Tests;

[TestClass]
public sealed class FeatureTests
{
    private static readonly DateTime Start = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    // ---- Startzeit ----
    private static BootEvent Event(string provider, int id, DateTime time, params (string, string)[] values) =>
        new("Microsoft-Windows-" + provider, id, time, values.ToDictionary(item => item.Item1, item => item.Item2));

    private static BootRecord Boot(int day, double seconds, bool fast = true) => new(Start.AddDays(day), fast, 10, seconds - 10);

    [TestMethod]
    public void FastStartAddsFirmwareLoaderAndWakeTime()
    {
        var record = BootHistory.Read([
            Event("Kernel-Boot", 27, Start, ("BootType", "1")),
            Event("Kernel-Boot", 30, Start.AddSeconds(1), ("StartOSImageStart", "10700"), ("ExitBootServicesExit", "12200")),
            Event("Kernel-Boot", 32, Start, ("BitlockerUserInputTime", "500")),
            Event("Power-Troubleshooter", 1, Start.AddSeconds(4), ("WakeDuration", "1800"))]).Single();
        Assert.IsTrue(record.FastStart);
        Assert.AreEqual(10.7, record.FirmwareSeconds!.Value, 0.001);
        Assert.AreEqual(2.8, record.WindowsSeconds, 0.001);
    }

    [TestMethod]
    public void ColdStartCountsFromTheKernelAndWakingFromHibernationIsNoStart()
    {
        var records = BootHistory.Read([
            Event("Kernel-Boot", 27, Start, ("BootType", "0")),
            Event("Kernel-General", 12, Start, ("StartTime", Start.AddSeconds(-1).ToString("O", CultureInfo.InvariantCulture))),
            new BootEvent("EventLog", 6005, Start.AddSeconds(7), new Dictionary<string, string>()),
            Event("Kernel-Boot", 27, Start.AddHours(1), ("BootType", "2")),
            Event("Power-Troubleshooter", 1, Start.AddHours(1), ("WakeDuration", "900"))]);
        Assert.AreEqual(1, records.Count);
        Assert.IsNull(records[0].FirmwareSeconds);
        Assert.AreEqual(8, records[0].TotalSeconds, 0.001);
        Assert.AreEqual(0, BootHistory.Read([Event("Kernel-Boot", 27, Start, ("BootType", "1"))]).Count);
    }

    [TestMethod]
    public void TrendNeedsSeveralSlowStartsNotOne()
    {
        Assert.IsNull(BootHistory.Summarize([]));
        BootSummary Of(params double[] seconds) => BootHistory.Summarize(seconds.Select((value, day) => Boot(day, value)).ToList())!;
        Assert.AreEqual(BootTrend.Unknown, Of(14, 14, 14).Trend);
        Assert.IsNull(Of(14, 14, 14).Usual);
        Assert.AreEqual(BootTrend.Steady, Of(14, 14, 14, 14, 14, 14, 14, 30).Trend);
        Assert.AreEqual(14, Of(14, 14, 14, 14, 14, 14, 14, 30).Usual);
        Assert.AreEqual(BootTrend.Slower, Of(14, 14, 14, 14, 14, 20, 21, 20).Trend);
        Assert.AreEqual(BootTrend.Faster, Of(20, 20, 20, 20, 20, 14, 14, 14).Trend);
        // Ein Neustart wird nicht mit Schnellstarts verglichen.
        Assert.AreEqual(1, BootHistory.Summarize([Boot(1, 14), Boot(2, 14), Boot(3, 40, fast: false)])!.SameKind.Count);
    }

    private static ProcessTime Process(long id, string name, double cpu, DateTime? created = null, long ram = 0, long transfer = 0) =>
        new(id, (created ?? Start).ToFileTimeUtc(), name, cpu, ram, transfer);

    [TestMethod]
    public void StartupLoadNamesProgramsSinceSignIn()
    {
        ProcessTime[] processes = [
            Process(1, "sihost.exe", 0.2), Process(2, "explorer.exe", 9, Start.AddSeconds(1)),
            Process(3, "steam.exe", 6, Start.AddSeconds(10)), Process(4, "steam.exe", 2, Start.AddSeconds(11)),
            Process(5, "klein.exe", 0.3, Start.AddSeconds(5)), Process(6, "dienst.exe", 50, Start.AddMinutes(-1))];
        Assert.AreEqual(Start, StartupLoadEvaluator.FindSignIn(processes));
        Assert.IsNull(StartupLoadEvaluator.FindSignIn([processes[2]]));
        StartupProgram only = StartupLoadEvaluator.Measure(processes, Start).Programs.Single();
        Assert.AreEqual("steam", only.Key);
        Assert.AreEqual(8, only.CpuSeconds, 0.001);
        Assert.AreEqual(TimeSpan.FromSeconds(80), StartupLoadEvaluator.DelayUntilMeasure(Start, Start.AddSeconds(40)));
        Assert.AreEqual(TimeSpan.Zero, StartupLoadEvaluator.DelayUntilMeasure(Start, Start.AddSeconds(130)));
        Assert.IsNull(StartupLoadEvaluator.DelayUntilMeasure(Start, Start.AddMinutes(10)));
    }

    // ---- Warum ist mein PC langsam? ----
    private static readonly SlowPcFacts Calm = new(10, new("chrome", 5), 40, new("chrome", 2e9), 3, new("steam", 1e5), 5, 60,
        500e9, 1000e9, false, TimeSpan.FromDays(1));

    [TestMethod]
    public void SlowPcNamesOneCauseAndItsFix()
    {
        void Check(SlowCause cause, SlowFix fix, string? program, SlowPcFacts facts)
        {
            SlowVerdict verdict = SlowPcEvaluator.Evaluate(facts);
            Assert.AreEqual((cause, fix, program), (verdict.Cause, verdict.Fix, verdict.Program?.Key));
        }
        Check(SlowCause.None, SlowFix.None, null, Calm);
        Check(SlowCause.None, SlowFix.None, null, Calm with { CpuTemperature = null, DiskPercent = null, GpuPercent = null });
        Check(SlowCause.Heat, SlowFix.ShowUsage, null, Calm with { CpuTemperature = 97, RamPercent = 95 });
        Check(SlowCause.Memory, SlowFix.CloseProgram, "chrome", Calm with { RamPercent = 95 });
        Check(SlowCause.Memory, SlowFix.ShowProcesses, null, Calm with { RamPercent = 95, TopRam = new("Windows", 1) });
        Check(SlowCause.CpuProgram, SlowFix.CloseProgram, "game", Calm with { CpuPercent = 90, TopCpu = new("game", 70) });
        Check(SlowCause.CpuDefender, SlowFix.ShowProcesses, null, Calm with { CpuPercent = 90, TopCpu = new("Microsoft Defender", 70) });
        Check(SlowCause.CpuWindows, SlowFix.ShowProcesses, null, Calm with { CpuPercent = 90, TopCpu = new("Windows", 70) });
        Check(SlowCause.CpuMany, SlowFix.ShowProcesses, null, Calm with { CpuPercent = 90, TopCpu = new("game", 20) });
        Check(SlowCause.Disk, SlowFix.CloseProgram, "steam", Calm with { DiskPercent = 99 });
        Check(SlowCause.Gpu, SlowFix.ShowProcesses, null, Calm with { GpuPercent = 99 });
        Check(SlowCause.DriveFull, SlowFix.FreeSpace, null, Calm with { FreeBytes = 1e9 });
        Check(SlowCause.EnergySaver, SlowFix.PowerSettings, null, Calm with { EnergySaver = true });
        Check(SlowCause.LongRunning, SlowFix.Restart, null, Calm with { SinceRestart = TimeSpan.FromDays(20) });
    }

    [TestMethod]
    public void TwoMeasurementsGiveTheUsageInBetween()
    {
        var result = SlowPcEvaluator.Compare(
            [Process(1, "a.exe", 100, transfer: 1000), Process(2, "b.exe", 5)],
            [Process(1, "a.exe", 104, ram: 10, transfer: 1000), Process(2, "b.exe", 6, ram: 50, transfer: 8000), Process(3, "a.exe", 4, ram: 10)], 4, 4);
        Assert.AreEqual(56.25, result.Cpu, 0.001);
        Assert.AreEqual(new BusyProgram("a", 50), result.TopCpu);
        Assert.AreEqual(new BusyProgram("b", 50), result.TopRam);
        Assert.AreEqual(new BusyProgram("b", 2000), result.TopDisk);
        Assert.IsNull(SlowPcEvaluator.Compare([], [], 0, 4).TopCpu);
    }

    [TestMethod]
    public void OwnDiskTransfersAreCounted()
    {
        long Mine() => ProcessTimes.Read().Single(item => item.Id == Environment.ProcessId).TransferBytes;
        long before = Mine();
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, new byte[5_000_000]);
            long moved = Mine() - before;
            Assert.IsTrue(moved is >= 5_000_000 and < 200_000_000, moved.ToString());
        }
        finally { File.Delete(path); }
    }

    // ---- Warnungen ----
    private static readonly AlertSample Quiet = new(Start, 10, 40, 50, 50, 500_000_000_000, 1_000_000_000_000, false);

    private static List<Alert> Run(AlertRules rules, AlertSample sample, DateTime from, double minutes)
    {
        var alerts = new List<Alert>();
        for (double second = 0; second <= minutes * 60; second += 30) alerts.AddRange(rules.Add(sample with { TimeUtc = from.AddSeconds(second) }));
        return alerts;
    }

    [TestMethod]
    public void WarnsOnlyAboutWhatLastsAndNotAgainAndAgain()
    {
        Assert.AreEqual(0, Run(new AlertRules(), Quiet, Start, 60).Count);
        Assert.AreEqual(0, Run(new AlertRules(), Quiet with { CpuTemperature = 99 }, Start, 1.5).Count);
        Assert.AreEqual(AlertKind.CpuHot, Run(new AlertRules(), Quiet with { CpuTemperature = 99 }, Start, 30).Single().Kind);
        Assert.AreEqual(AlertKind.GpuHot, Run(new AlertRules(), Quiet with { GpuTemperature = 92 }, Start, 30).Single().Kind);
        Assert.AreEqual(0, Run(new AlertRules(), Quiet with { CpuPercent = 97 }, Start, 9).Count);
        Assert.AreEqual(AlertKind.CpuBusy, Run(new AlertRules(), Quiet with { CpuPercent = 97 }, Start, 60).Single().Kind);
        Assert.AreEqual(AlertKind.RamBusy, Run(new AlertRules(), Quiet with { RamPercent = 97 }, Start, 60).Single().Kind);
        Assert.AreEqual(2, Run(new AlertRules(), Quiet with { CpuTemperature = 99 }, Start, 70).Count);
    }

    [TestMethod]
    public void FullDriveIsReportedOncePerWeekAcrossRestarts()
    {
        AlertSample full = Quiet with { FreeBytes = 1_000_000_000 };
        Assert.AreEqual(AlertKind.DriveFull, Run(new AlertRules(), full, Start, 60).Single().Kind);
        Assert.AreEqual(0, Run(new AlertRules(Start.AddDays(-2)), full, Start, 60).Count);
        Assert.AreEqual(1, Run(new AlertRules(Start.AddDays(-8)), full, Start, 60).Count);
        Assert.AreEqual(0, Run(new AlertRules(), Quiet with { FreeBytes = 0, TotalBytes = 0 }, Start, 5).Count);
    }

    [TestMethod]
    public void StaysSilentWhilePlayingAndMentionsHeatAfterwards()
    {
        var rules = new AlertRules();
        AlertSample game = Quiet with { Playing = true, CpuPercent = 99, RamPercent = 95, CpuTemperature = 97, GpuTemperature = 93, FreeBytes = 1 };
        Assert.AreEqual(0, Run(rules, game, Start, 60).Count);
        Alert first = rules.Add(Quiet with { TimeUtc = Start.AddMinutes(60.5) }).Single();
        Assert.AreEqual(new Alert(AlertKind.HotWhilePlaying, 97), first);
        Assert.AreEqual(0, Run(rules, Quiet, Start.AddMinutes(61), 10).Count);
        // Nur Last ohne Hitze ist beim Spielen normal.
        rules = new AlertRules();
        Run(rules, game with { CpuTemperature = 80, GpuTemperature = 80 }, Start, 60);
        Assert.AreEqual(0, Run(rules, Quiet, Start.AddMinutes(60.5), 5).Count);
    }

    [TestMethod]
    public void StandbyDoesNotCountAsLastingHeat()
    {
        var rules = new AlertRules();
        AlertSample hot = Quiet with { CpuTemperature = 99 };
        Assert.AreEqual(0, rules.Add(hot).Count);
        Assert.AreEqual(0, rules.Add(hot with { TimeUtc = Start.AddHours(3) }).Count);
    }

    [TestMethod]
    public void OnlyWindowsCoveringTheWholeScreenCountAsFullScreen()
    {
        var screen = new PlayDetector.Rect { Left = 0, Top = 0, Right = 1920, Bottom = 1080 };
        Assert.IsTrue(PlayDetector.Covers(screen, screen));
        Assert.IsFalse(PlayDetector.Covers(new PlayDetector.Rect { Left = 0, Top = 0, Right = 1920, Bottom = 1032 }, screen));
    }

    // ---- Datenschutz ----
    [TestMethod]
    public void PrivacyShowsEachProgramOnceWithItsLatestUse()
    {
        Assert.IsNull(PrivacyAccess.ToUse("x", true, null, null));
        Assert.IsNull(PrivacyAccess.ToUse("x", true, 0L, 0L));
        Assert.IsNull(PrivacyAccess.ToUse("x", true, long.MaxValue, 0L));
        Assert.IsTrue(PrivacyAccess.ToUse("x", true, Start.ToFileTimeUtc(), 0L)!.InUse);
        Assert.AreEqual(Start.AddMinutes(1), PrivacyAccess.ToUse("x", true, Start.ToFileTimeUtc(), Start.AddMinutes(1).ToFileTimeUtc())!.LastUtc);

        PrivacyUse Use(string id, int day, bool running = false) => new(id, true, Start.AddDays(day), running ? null : Start.AddDays(day));
        var programs = PrivacyAccess.Merge([Use("discord-1", 1), Use("discord-2", 5), Use("teams", 9), Use("obs", 0, running: true)], use => use.Id.Split('-')[0]);
        CollectionAssert.AreEqual(new[] { "obs", "teams", "discord" }, programs.Select(item => item.Name).ToArray());
        Assert.AreEqual("discord-2", programs[2].Use.Id);
        Assert.AreEqual(3, PrivacyAccess.Read().Count);
    }

    // ---- Texte, deren Schlüssel erst zur Laufzeit entstehen ----
    [TestMethod]
    public void EveryRuntimeTextKeyExists()
    {
        var keys = Enum.GetNames<SlowCause>().Select(name => $"Slow.{name}")
            .Concat(["Slow.MemoryUnknown", "Slow.DiskUnknown"])
            .Concat(Enum.GetNames<SlowFix>().Where(name => name != "None").Select(name => $"Slow.Fix.{name}"))
            .Concat(Enum.GetNames<AlertKind>().SelectMany(name => new[] { $"Alert.{name}Title", $"Alert.{name}Text" }))
            .Concat(Enum.GetNames<PrivacyKind>().Select(name => $"Privacy.{name}"))
            .Concat(Enum.GetNames<OutageCause>().Select(name => $"Outage.{name}"))
            .Concat(Enum.GetNames<SpeedPhase>().Select(name => $"Speed.{name}"))
            .Concat(["Boot.Slower", "Boot.Faster", "Traffic.Days1", "Traffic.Days7", "Traffic.Days30"]);
        foreach (string key in keys) Assert.IsTrue(Localization.All.ContainsKey(key), key);
    }
}
