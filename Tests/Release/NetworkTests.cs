using System.Net;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinVora.Tests;

[TestClass]
public class NetworkTests
{
    private static readonly PingSeries Good = new(10, Enumerable.Repeat(5d, 10).ToArray());
    private static readonly PingSeries Lossy = new(10, Enumerable.Repeat(5d, 7).ToArray());
    private static readonly PingSeries Silent = new(4, Array.Empty<double>());
    private static readonly NetworkFacts Healthy = new(true, "Netz", true, 4, true, true, Good, true, false, Good, true, WebCheck.Reachable, Good);
    private static readonly NetworkFacts Offline = Healthy with { Web = WebCheck.Failed, DnsResolves = false, Internet = PingSeries.None };

    [TestMethod]
    public void VerdictNamesTheFirstProvenProblem()
    {
        void Check(NetworkVerdict expected, NetworkFacts facts) => Assert.AreEqual(expected, NetworkEvaluator.Evaluate(facts));
        Check(NetworkVerdict.Fine, Healthy);
        Check(NetworkVerdict.Fine, Healthy with { Gateway = Silent, DnsServer = Silent, Internet = Silent });
        Check(NetworkVerdict.UnstableLocal, Healthy with { Gateway = Lossy, Internet = Lossy });
        Check(NetworkVerdict.UnstableInternet, Healthy with { Internet = Lossy });
        Check(NetworkVerdict.NoAdapter, Healthy with { HasAdapter = false });
        Check(NetworkVerdict.NoAddress, Offline with { HasAddress = false });
        Check(NetworkVerdict.NoAddress, Offline with { HasGateway = false });
        Check(NetworkVerdict.RouterUnreachable, Offline with { Gateway = Silent, DnsServer = Silent });
        Check(NetworkVerdict.DnsFails, Offline);
        Check(NetworkVerdict.DnsOrInternet, Offline with { DnsIsGateway = true });
        Check(NetworkVerdict.DnsOrInternet, Offline with { DnsServer = Silent });
        Check(NetworkVerdict.InternetDown, Offline with { DnsResolves = true });
        Check(NetworkVerdict.SignInPage, Offline with { DnsResolves = true, Web = WebCheck.OtherPage });
        // Ein VPN ohne eingetragenes Gateway ist kein Fehler, solange das Internet geht.
        Check(NetworkVerdict.Fine, Healthy with { HasGateway = false, Gateway = PingSeries.None });
    }

    [TestMethod]
    public void PingSeriesCalculatesLossAndJitter()
    {
        var series = new PingSeries(4, new[] { 10d, 20d, 10d });
        Assert.AreEqual(25, series.LossPercent);
        Assert.AreEqual(10, series.Jitter);
        Assert.AreEqual(0, PingSeries.None.LossPercent);
        Assert.IsFalse(Silent.Answered);
    }

    [TestMethod]
    public void SelfAssignedAddressesAreNotUsable()
    {
        Assert.IsFalse(NetworkCheckService.IsUsable(IPAddress.Parse("169.254.10.1")));
        Assert.IsFalse(NetworkCheckService.IsUsable(IPAddress.Parse("fe80::1")));
        Assert.IsTrue(NetworkCheckService.IsUsable(IPAddress.Parse("192.168.0.2")));
        Assert.IsTrue(NetworkCheckService.IsUsable(IPAddress.Parse("2001:db8::1")));
    }

    // Die Schlüssel entstehen erst zur Laufzeit, die Skriptprüfung sieht sie nicht.
    [TestMethod]
    public void EveryRuntimeTextKeyExists()
    {
        var keys = Enum.GetNames<NetworkVerdict>().SelectMany(name => new[] { $"Network.{name}", $"Network.{name}Step" })
            .Concat(Enum.GetNames<WebCheck>().Select(name => $"Network.Web{name}"))
            .Concat(Enum.GetNames<LeftoverKind>().Select(name => $"Leftover.Kind{name}"))
            .Concat(Enum.GetNames<LeftoverConfidence>().Select(name => $"Leftover.Confidence{name}"))
            .Concat(Enum.GetNames<LeftoverRemoval>().Where(name => name != "Removed").Select(name => $"Leftover.Result{name}"));
        foreach (string key in keys) Assert.IsTrue(Localization.All.ContainsKey(key), key);
    }
}
