using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinVora.Tests;

[TestClass]
public class WingetVersionSchemeTests
{
    private static WingetPackage Package(string id, string installed, string available) =>
        new() { Name = "Demo", Id = id, Version = installed, Available = available };

    [DataTestMethod]
    [DataRow("Google.PlayGames", "26.12.154.2", "160.0.8193.0", true)]
    [DataRow("google.playgames", "26.7.855.1", "152.0.7933.0", true)]
    [DataRow("Google.PlayGames.Beta", "25.7.774.0", "142.0.7416.0", true)]
    [DataRow("Google.PlayGames", "< 26.12.154.2", "160.0.8193.0", true)]
    [DataRow("Google.PlayGames", "160.0.8193.0", "26.12.154.2", true)]
    [DataRow("Google.PlayGames", "26.10.842.1", "26.11.1167.1", false)]
    [DataRow("Google.PlayGames", "157.0.8089.0", "160.0.8193.0", false)]
    [DataRow("Google.PlayGames", "26.13.1.0", "160.0.8193.0", false)]
    [DataRow("Google.PlayGames", "Unknown", "160.0.8193.0", false)]
    [DataRow("Google.Chrome", "26.12.154.2", "160.0.8193.0", false)]
    [DataRow("Vendor.Google.PlayGames", "26.12.154.2", "160.0.8193.0", false)]
    public void OnlyMixedPlayGamesVersionsAreIncomparable(string id, string installed, string available, bool expected) =>
        Assert.AreEqual(expected, WingetVersionSchemes.AreIncomparable(Package(id, installed, available)));

    // Ausgabe von "winget upgrade" vom 23.12.2026.
    private const string RealOutput =
        "Name                       ID                   Version       Verfügbar     Quelle\r\n" +
        "----------------------------------------------------------------------------------\r\n" +
        "Google Play Games          Google.PlayGames     26.12.154.2   160.0.8193.0  winget\r\n" +
        "Modrinth App               Modrinth.ModrinthApp 0.25.0        0.25.1        winget\r\n" +
        "Opera Stable 142.0.6098.45 Opera.Opera          142.0.6098.45 142.0.6098.63 winget\r\n" +
        "3 Aktualisierungen verfügbar.\r\n";

    [TestMethod]
    public void DiscoveryCountsOnlyRealUpdatesAndKeepsTheOtherVisible()
    {
        WingetDiscoveryResult result = WingetDiscoveryService.ParseOutput(RealOutput);
        CollectionAssert.AreEqual(new[] { "Modrinth.ModrinthApp", "Opera.Opera" },
            result.Packages.Select(package => package.Id).ToArray());
        Assert.AreEqual("Google.PlayGames", result.IncomparablePackages.Single().Id);
        Assert.AreEqual(3, result.AllPackages.Count());
    }

    [TestMethod]
    public void DiscoveryStillOffersARealPlayGamesUpdate()
    {
        WingetDiscoveryResult result = WingetDiscoveryService.ParseOutput(RealOutput.Replace("160.0.8193.0", "26.12.200.1 "));
        Assert.AreEqual(3, result.Packages.Count);
        Assert.AreEqual(0, result.IncomparablePackages.Count);
    }

    [TestMethod]
    public void VerificationDoesNotConfirmAnUnchangedIncomparableVersion()
    {
        WingetDiscoveryResult result = WingetDiscoveryService.ParseOutput(RealOutput);
        WingetPackage attempt = Package("Google.PlayGames", "26.12.154.2", "26.12.200.1");
        Assert.IsTrue(WingetUpdateVerifier.IsStillUnchanged(attempt, result.AllPackages));
        Assert.IsFalse(WingetUpdateVerifier.IsStillUnchanged(Package("Google.PlayGames", "26.11.1167.1", "26.12.154.2"), result.AllPackages));
        Assert.IsTrue(WingetUpdateVerifier.NeedsExtendedVerification(attempt));
    }

    [TestMethod]
    public void NoteNamesBothVersionsInBothLanguages()
    {
        var (de, en) = Localization.All["Update.IncomparableVersions"];
        foreach (string text in new[] { de, en })
            foreach (string placeholder in new[] { "{0}", "{1}", "{2}" })
                StringAssert.Contains(text, placeholder);
    }
}
