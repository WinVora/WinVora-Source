using Microsoft.VisualStudio.TestTools.UnitTesting;
using Windows.Graphics;
using Windows.UI;

namespace WinVora.Tests;

[TestClass]
public sealed class LightAndDayTests
{
    [TestMethod]
    [DataRow("Max Mustermann", "maxmu", "Max")]
    [DataRow("Weber, Anna", "aweber", "Anna")]
    [DataRow("", "Robert", "Robert")]
    [DataRow("", "PETER", "Peter")]
    [DataRow("anna-lena Meier", "x", "Anna-Lena")]
    [DataRow("", "user01", "")]
    [DataRow("", "Administrator", "")]
    [DataRow("name@example.com", "k7x", "")]
    [DataRow("", "xkcd", "")]
    [DataRow("李 小龙", "li", "李")]
    [DataRow(null, null, "")]
    public void GreetingUsesOnlyRealNames(string? full, string? user, string expected)
    {
        // Ein einzelnes Schriftzeichen reicht nicht sicher als Vorname, dann zählt der Anmeldename.
        Assert.AreEqual(expected == "李" ? "Li" : expected, Greeting.PickName(full, user));
    }

    [TestMethod]
    public void GreetingFollowsTheClock()
    {
        Assert.AreEqual("Dash.GoodMorning", Greeting.KeyFor(5));
        Assert.AreEqual("Dash.GoodNoon", Greeting.KeyFor(12));
        Assert.AreEqual("Dash.GoodDay", Greeting.KeyFor(14));
        Assert.AreEqual("Dash.GoodEvening", Greeting.KeyFor(18));
        Assert.AreEqual("Dash.GoodEvening", Greeting.KeyFor(2));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void DaylightIsCoolInTheMorningWarmInTheEveningAndNeverJumps(bool dark)
    {
        Color morning = CoronaRules.LightAt(TimeSpan.FromHours(8), dark), evening = CoronaRules.LightAt(TimeSpan.FromHours(19), dark);
        Assert.IsTrue(morning.B > morning.R);
        Assert.IsTrue(evening.R > evening.B);
        Color last = CoronaRules.LightAt(TimeSpan.Zero, dark);
        for (int minute = 0; minute <= 24 * 60; minute += 10)
        {
            Color now = CoronaRules.LightAt(TimeSpan.FromMinutes(minute), dark);
            Assert.IsTrue(Math.Abs(now.R - last.R) + Math.Abs(now.G - last.G) + Math.Abs(now.B - last.B) < 40, $"Sprung um {minute} min");
            // Nicht violett: Grün liegt nie deutlich unter Rot und Blau zugleich.
            Assert.IsTrue(now.G >= Math.Min(now.R, now.B) - 2, $"Violett um {minute} min: {now}");
            last = now;
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void CoronaFadesOutBeforeItsEdgeAndKeepsTheDiscClear(bool dark)
    {
        const int size = 360;
        byte[] pixels = CoronaRules.Render(size, CoronaRules.LightAt(TimeSpan.FromHours(12), dark), dark, seed: 5);
        int Alpha(int x, int y) => pixels[(y * size + x) * 4 + 3];
        Assert.AreEqual(0, Alpha(size / 2, size / 2));
        for (int index = 0; index < size; index++)
            foreach (int alpha in new[] { Alpha(index, 0), Alpha(0, index), Alpha(index, size - 1), Alpha(size - 1, index) })
                Assert.IsTrue(alpha <= 1);
        int rim = (int)(size / 2 * (1 + 1.02 / CoronaRules.Reach));
        Assert.IsTrue(Alpha(rim, size / 2) > 90, $"Rand {Alpha(rim, size / 2)}");
        for (int offset = 0; offset < pixels.Length; offset += 4)
            Assert.IsTrue(pixels[offset] <= pixels[offset + 3] && pixels[offset + 1] <= pixels[offset + 3] && pixels[offset + 2] <= pixels[offset + 3]);
    }

    [TestMethod]
    public void ReadingProcessTimesFindsThisProcess()
    {
        using var self = System.Diagnostics.Process.GetCurrentProcess();
        ProcessTime own = ProcessTimes.Read().Single(process => process.Id == self.Id);
        Assert.AreEqual(self.StartTime.ToFileTime(), own.Created);
        Assert.IsTrue(own.Name.StartsWith(self.ProcessName, StringComparison.OrdinalIgnoreCase), own.Name);
        Assert.IsTrue(Math.Abs(self.TotalProcessorTime.TotalSeconds - own.CpuSeconds) < 5);
        Assert.IsTrue(own.PrivateBytes > 1_000_000);
    }

    private static string NewPath() => Path.Combine(Path.GetTempPath(), "winvora-" + Guid.NewGuid(), "day.json");

    [TestMethod]
    public void DayReviewCountsOnlyWhatHappenedSinceTheLastMeasurement()
    {
        string path = NewPath();
        try
        {
            var log = DayUsageLog.Load(path);
            DateTime now = DateTime.Today.AddHours(12);
            long old = now.AddHours(-3).ToFileTime(), fresh = now.AddSeconds(30).ToFileTime();
            const long mb = 1048576;
            log.Add([new(1, old, "chrome.exe", 500, 100 * mb), new(2, old, "svchost.exe", 80, 10 * mb)], now);
            Assert.AreEqual(0, log.Summarize(now, now).ByCpu.Count);
            log.Add([new(1, old, "chrome.exe", 530, 300 * mb), new(2, old, "svchost.exe", 85, 10 * mb), new(3, old, "dwm.exe", 900, 20 * mb),
                new(4, fresh, "Chrome.exe", 15, 100 * mb)], now.AddMinutes(1));
            DaySummary summary = log.Summarize(now, now);
            Assert.AreEqual("chrome", summary.ByCpu[0].Key, ignoreCase: true);
            Assert.AreEqual(90, summary.ByCpu[0].CpuShare, 0.01);
            Assert.AreEqual(400, summary.ByRam[0].AverageRamMb, 0.01);
            Assert.AreEqual("Windows", summary.ByCpu[1].Key);
            Assert.AreEqual(10, summary.ByCpu[1].CpuShare, 0.01);
            Assert.AreEqual(1, summary.Measured.TotalMinutes, 0.01);

            log.SetLabel("chrome", "Google Chrome");
            log.Save();
            Assert.AreEqual("Google Chrome", DayUsageLog.Load(path).Summarize(now, now).ByCpu[0].Label);
            log.Clear();
            Assert.IsFalse(File.Exists(path));
        }
        finally { if (Directory.Exists(Path.GetDirectoryName(path))) Directory.Delete(Path.GetDirectoryName(path)!, true); }
    }

    [TestMethod]
    public void DayReviewSurvivesStandbyAndForgetsOldDays()
    {
        var log = DayUsageLog.Load(NewPath());
        DateTime first = DateTime.Today.AddDays(-9).AddHours(10);
        long old = first.AddHours(-1).ToFileTime();
        for (int day = 0; day <= 9; day++)
        {
            log.Add([new(1, old, "app.exe", day * 10, 1048576)], first.AddDays(day));
            log.Add([new(1, old, "app.exe", day * 10 + 5, 1048576)], first.AddDays(day).AddHours(8));
        }
        DaySummary all = log.Summarize(first, DateTime.Today);
        Assert.AreEqual(DateTime.Today.AddDays(1 - DayUsageLog.KeepDays), all.Since!.Value.Date);
        // Acht Stunden Pause zählen nicht als acht Stunden Messung.
        Assert.IsTrue(log.Summarize(DateTime.Today, DateTime.Today).Measured < TimeSpan.FromMinutes(10));
    }

    [TestMethod]
    public void BrokenDayFileStartsEmpty()
    {
        string path = NewPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try
        {
            File.WriteAllText(path, "[null,{\"Programs\":null},{kaputt");
            Assert.AreEqual(0, DayUsageLog.Load(path).Summarize(DateTime.Today, DateTime.Today).ByCpu.Count);
            File.WriteAllText(path, "[null,{\"Programs\":null}]");
            Assert.AreEqual(0, DayUsageLog.Load(path).Summarize(DateTime.MinValue, DateTime.Today).ByCpu.Count);
        }
        finally { Directory.Delete(Path.GetDirectoryName(path)!, true); }
    }

    [TestMethod]
    public void TrayPanelStaysInsideTheScreen()
    {
        var area = new RectInt32(0, 0, 1920, 1032);
        var corner = TrayPanelPlacement.Find(area, new RectInt32(1890, 1040, 24, 24), 330, 452, 12);
        Assert.AreEqual(new RectInt32(1578, 568, 330, 452), corner);
        var top = TrayPanelPlacement.Find(new RectInt32(0, 48, 1920, 1032), new RectInt32(1500, 10, 24, 24), 330, 452, 12);
        Assert.AreEqual(60, top.Y);
        var unknown = TrayPanelPlacement.Find(area, default, 330, 452, 12);
        Assert.AreEqual(1578, unknown.X);
        var tiny = TrayPanelPlacement.Find(new RectInt32(-800, 0, 800, 400), default, 660, 904, 24);
        Assert.IsTrue(tiny.Y == 24 && tiny.Height == 352 && tiny.X >= -776);
    }
}
