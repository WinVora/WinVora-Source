using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinVora.Tests;

[TestClass]
public class ProblemTests
{
    private static string Xml(int id, int level, string data = "", string time = "2026-12-23T10:33:45.8213016Z") =>
        "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System>" +
        $"<EventID>{id}</EventID><Level>{level}</Level><TimeCreated SystemTime='{time}'/></System><EventData>{data}</EventData></Event>";

    private const string PcieData =
        "<Data Name='ErrorSource'>4</Data><Data Name='Bus'>0x0</Data><Data Name='Device'>0x1</Data><Data Name='Function'>0x0</Data>" +
        "<Data Name='CorrectableErrorStatus'>0x1001</Data><Data Name='PrimaryDeviceName'>PCI\\VEN_8086&amp;DEV_460D</Data>";

    [TestMethod]
    public void PcieEventIsReadCompletely()
    {
        HardwareErrorEvent item = HardwareErrorParser.Parse(Xml(17, 3, PcieData))!;
        Assert.AreEqual(HardwareErrorComponent.Pcie, item.Component);
        Assert.AreEqual(HardwareErrorOutcome.Corrected, item.Outcome);
        Assert.AreEqual(4, item.ErrorSource);
        Assert.AreEqual("0:1:0", item.Location);
        Assert.AreEqual(@"PCI\VEN_8086&DEV_460D", item.DeviceId);
        Assert.AreEqual(DateTimeKind.Utc, item.TimeUtc.Kind);
        Assert.AreEqual(10, item.TimeUtc.Hour);
        CollectionAssert.AreEqual(new[] { "Problems.PcieReceiver", "Problems.PcieReplay" },
            HardwareErrorEvaluator.DescribePcieStatusKeys(item.CorrectableStatus).ToArray());
    }

    [TestMethod]
    public void ComponentAndOutcomeFollowTheEventId()
    {
        HardwareErrorEvent Read(int id, int level) => HardwareErrorParser.Parse(Xml(id, level))!;
        Assert.AreEqual((HardwareErrorComponent.Processor, HardwareErrorOutcome.Fatal), (Read(18, 2).Component, Read(18, 2).Outcome));
        Assert.AreEqual((HardwareErrorComponent.Memory, HardwareErrorOutcome.Corrected), (Read(47, 3).Component, Read(47, 3).Outcome));
        Assert.AreEqual(HardwareErrorOutcome.Fatal, Read(29, 3).Outcome);
        Assert.AreEqual((HardwareErrorComponent.Unknown, HardwareErrorOutcome.Fatal), (Read(1, 2).Component, Read(1, 2).Outcome));
        Assert.AreEqual(HardwareErrorOutcome.Information, Read(3, 4).Outcome);
        Assert.IsNull(HardwareErrorParser.Parse("kein xml"));
        Assert.IsNull(HardwareErrorParser.Parse("<Event/>"));
    }

    [TestMethod]
    public void ProcessorErrorTypeComesFromWindowsDescription()
    {
        Assert.AreEqual("Cache Hierarchy Error", HardwareErrorParser.Parse(Xml(19, 3),
            "A corrected hardware error has occurred.\r\nError Type: Cache Hierarchy Error\r\nProcessor APIC ID: 4")!.ErrorType);
        Assert.IsNull(HardwareErrorParser.Parse(Xml(19, 3))!.ErrorType);
    }

    [TestMethod]
    public void GroupsSeparateRecentFromEarlierEvents()
    {
        DateTime now = new(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);
        HardwareErrorEvent Pcie(double days) => new(17, now.AddDays(-days), HardwareErrorComponent.Pcie, HardwareErrorOutcome.Corrected, DeviceId: "A");
        var events = new[]
        {
            Pcie(1), Pcie(2), Pcie(20),
            new HardwareErrorEvent(18, now.AddDays(-1), HardwareErrorComponent.Processor, HardwareErrorOutcome.Fatal),
            new HardwareErrorEvent(47, now.AddDays(-9), HardwareErrorComponent.Memory, HardwareErrorOutcome.Corrected),
            new HardwareErrorEvent(3, now, HardwareErrorComponent.Unknown, HardwareErrorOutcome.Information)
        };
        var groups = HardwareErrorEvaluator.Group(events, now);
        Assert.AreEqual(2, groups.Count);
        Assert.AreEqual(ProblemUrgency.High, groups[0].Urgency);
        Assert.AreEqual(2, groups[1].Events.Count);
        Assert.AreEqual(1, groups[1].EarlierCount);
        Assert.AreEqual(now.AddDays(-1), groups[1].LastUtc);
    }

    [TestMethod]
    public void UrgencyGrowsWithSeverityAndNumber()
    {
        Assert.AreEqual(ProblemUrgency.Low, HardwareErrorEvaluator.Rate(HardwareErrorComponent.Pcie, HardwareErrorOutcome.Corrected, 9));
        Assert.AreEqual(ProblemUrgency.Medium, HardwareErrorEvaluator.Rate(HardwareErrorComponent.Pcie, HardwareErrorOutcome.Corrected, 25));
        Assert.AreEqual(ProblemUrgency.Medium, HardwareErrorEvaluator.Rate(HardwareErrorComponent.Memory, HardwareErrorOutcome.Corrected, 1));
        Assert.AreEqual(ProblemUrgency.High, HardwareErrorEvaluator.Rate(HardwareErrorComponent.Pcie, HardwareErrorOutcome.Fatal, 1));
    }

    [TestMethod]
    public void EveryExplanationExists()
    {
        foreach (string reason in Enumerable.Range(1, 60).Select(DeviceProblemCatalog.GetReason).Distinct())
        {
            CollectionAssert.Contains(DeviceProblemCatalog.Reasons.ToArray(), reason);
            Assert.IsTrue(Localization.All.ContainsKey($"Device.{reason}"), reason);
            Assert.IsTrue(Localization.All.ContainsKey($"Device.{reason}Step"), reason);
        }
        foreach (HardwareErrorComponent component in Enum.GetValues<HardwareErrorComponent>())
            foreach (string part in new[] { "Corrected", "Fatal", "Steps", "Limits" })
                Assert.IsTrue(Localization.All.ContainsKey($"Problems.{component}{part}"), $"{component}{part}");
        foreach (string key in HardwareErrorEvaluator.DescribePcieStatusKeys(uint.MaxValue)
                     .Concat(Enum.GetNames<ProblemUrgency>().Select(name => $"Problems.Urgency{name}")))
            Assert.IsTrue(Localization.All.ContainsKey(key), key);
    }

    [TestMethod]
    public void DeviceVendorAndChipsetAreRecognisedCarefully()
    {
        var smbus = new DeviceProblem("SM-Bus-Controller", @"PCI\VEN_8086&DEV_7A23&SUBSYS_88821043&REV_11\3&1&0&FC", 28);
        Assert.AreEqual("Intel", smbus.Vendor);
        Assert.AreEqual(@"PCI\VEN_8086&DEV_7A23", smbus.ShortId);
        Assert.IsTrue(DeviceProblemCatalog.LooksLikeChipset(smbus));
        Assert.IsFalse(DeviceProblemCatalog.LooksLikeChipset(smbus with { Code = 10 }));
        Assert.IsNull(new DeviceProblem("Stick", @"USB\VID_8086&PID_0001\1", 28).Vendor);
        Assert.IsFalse(DeviceProblemCatalog.LooksLikeChipset(new DeviceProblem(null, @"PCI\VEN_10DE&DEV_1\1", 28)));
    }

    [TestMethod]
    public void ConnectionLookupRejectsUnexpectedText()
    {
        Assert.IsNull(DeviceProblemReader.DescribeConnection("PCI' OR Name LIKE '%").Name);
        Assert.IsNull(DeviceProblemReader.DescribeConnection(null).Name);
    }
}
