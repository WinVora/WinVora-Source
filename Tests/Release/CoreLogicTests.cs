using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics;

namespace WinVora.Tests;

[TestClass]
public sealed class CoreLogicTests
{
    private sealed class FakeProcessRunner(ProcessRunResult result) : IProcessRunner
    {
        public Task<ProcessRunResult> RunAsync(
            ProcessStartInfo startInfo,
            TimeSpan timeout,
            CancellationToken cancellationToken = default) => Task.FromResult(result);
    }

    [DataTestMethod]
    [DataRow(5d, 256L * 1024 * 1024, 1d * 1024 * 1024, 2, "Normal")]
    [DataRow(20d, 256L * 1024 * 1024, 1d * 1024 * 1024, 2, "Elevated")]
    [DataRow(5d, 4L * 1024 * 1024 * 1024, 1d * 1024 * 1024, 2, "High")]
    public void ProcessAttentionUsesUnderstandableThresholds(
        double cpu,
        long ram,
        double disk,
        int connections,
        string expected)
    {
        Assert.AreEqual(expected,
            ProcessAnalysisService.EvaluateAttention(cpu, ram, disk, connections).ToString());
    }

    [TestMethod]
    public void ProcessTerminationPolicyProtectsWindowsAndWinVora()
    {
        Assert.IsFalse(ProcessAnalysisService.CanTerminateProcess(4, "System", 999));
        Assert.IsFalse(ProcessAnalysisService.CanTerminateProcess(123, "svchost", 999));
        Assert.IsFalse(ProcessAnalysisService.CanTerminateProcess(999, "WinVora", 999));
        Assert.IsTrue(ProcessAnalysisService.CanTerminateProcess(1234, "ExampleApp", 999));
    }

    [TestMethod]
    public async Task ProcessAnalysisCapturesTheCurrentProcess()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        var service = new ProcessAnalysisService();
        IReadOnlyList<ProcessUsageItem> items = await service.CaptureWithWarmupAsync(timeout.Token);

        Assert.IsTrue(items.Count > 0);
        Assert.IsTrue(items.Any(item => item.ProcessId == Environment.ProcessId));
        Assert.IsTrue(items.All(item => item.CpuPercent is >= 0 and <= 100));
        Assert.IsTrue(items.All(item => item.WorkingSetBytes >= 0 && item.DiskBytesPerSecond >= 0));
    }

    [DataTestMethod]
    [DataRow("0.8.5", "0.8.5-beta.2", true)]
    [DataRow("0.8.5-beta.2", "0.8.5-beta.1", true)]
    [DataRow("0.8.5-beta.1", "0.8.5-beta.2", false)]
    [DataRow("0.8.5-beta.3", "0.8.5-beta.2", true)]
    [DataRow("0.8.5-beta.2", "0.8.5-beta.3", false)]
    [DataRow("0.8.5-beta.3", "0.8.5.1-beta.2", true)]
    [DataRow("0.8.5-beta.4", "0.8.5-beta.3", true)]
    [DataRow("0.8.5-beta.3", "0.8.5-beta.4", false)]
    [DataRow("0.8.5-beta.4", "0.8.5.1-beta.2", true)]
    [DataRow("0.8.4", "0.8.5", false)]
    [DataRow("0.8.6-beta.10", "0.8.6-beta.9", true)]
    [DataRow("0.8.6-beta.9", "0.8.6-beta.10", false)]
    [DataRow("0.8.6", "0.8.4.1", true)]
    [DataRow("0.8.6", "0.8.5-beta.4", true)]
    [DataRow("0.8.6", "0.8.6-beta.1", true)]
    [DataRow("0.8.6", "0.8.6-beta.10", true)]
    [DataRow("0.8.6-beta.10", "0.8.6", false)]
    [DataRow("0.8.6", "0.8.6", false)]
    public void VersionComparisonOrdersStableAndPrereleaseCorrectly(
        string latest,
        string current,
        bool expected)
    {
        Assert.AreEqual(expected, UpdateService.IsNewerVersion(latest, current));
    }

    [DataTestMethod]
    [DataRow("Aktiv", "Aktiv", "Active")]
    [DataRow("Active", "Partial/Inactive", "Problem")]
    [DataRow("Unbekannt", "Aktiv", "Unknown")]
    [DataRow("Deaktiviert", "Aktiv", "Problem")]
    public void SecurityStatusIsEvaluatedConservatively(
        string antivirus,
        string firewall,
        string expected)
    {
        Assert.AreEqual(expected, SecurityStatusEvaluator.Evaluate(antivirus, firewall).ToString());
    }

    [TestMethod]
    public void StorageAllowlistAcceptsOnlyUpgradeRoots()
    {
        string root = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows))!;
        Assert.IsTrue(StorageService.IsProtectedFolderPathAllowlisted(Path.Combine(root, "Windows.old")));
        Assert.IsTrue(StorageService.IsProtectedFolderPathAllowlisted(Path.Combine(root, "$WINDOWS.~BT")));
        Assert.IsFalse(StorageService.IsProtectedFolderPathAllowlisted(Path.Combine(root, "Windows")));
        Assert.IsFalse(StorageService.IsProtectedFolderPathAllowlisted(Path.Combine(root, "Windows.old", "Users")));
    }

    [TestMethod]
    public void DiagnosticSanitizerRemovesPersonalData()
    {
        var snapshot = new SystemInfoSnapshot
        {
            ComputerName = "DESKTOP-PRIVATE",
            UserName = "Private User",
            SerialNumber = "SERIAL-123"
        };
        string source = @"C:\Users\Private User\Desktop\file.txt DESKTOP-PRIVATE SERIAL-123 private@example.com 192.168.1.20";
        string sanitized = DiagnosticReportBuilder.Sanitize(source, snapshot);

        Assert.IsFalse(sanitized.Contains("Private User", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(sanitized.Contains("DESKTOP-PRIVATE", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(sanitized.Contains("SERIAL-123", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(sanitized.Contains("private@example.com", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(sanitized.Contains("192.168.1.20", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void WingetParserReadsACompleteRow()
    {
        int[] columns = [0, 24, 50, 66, 82];
        string line = "Example App".PadRight(columns[1]) +
                      "Example.App".PadRight(columns[2] - columns[1]) +
                      "1.0".PadRight(columns[3] - columns[2]) +
                      "2.0".PadRight(columns[4] - columns[3]) +
                      "winget";

        WingetPackage? package = WingetTableParser.Parse(line, columns);
        Assert.IsNotNull(package);
        Assert.AreEqual("Example.App", package.Id);
        Assert.AreEqual("1.0", package.Version);
        Assert.AreEqual("2.0", package.Available);
    }

    [DataTestMethod]
    [DataRow(
        "Name                 Id                   Version     Verfügbar   Quelle\n" +
        "-------------------  -------------------  ----------  ----------  ------\n" +
        "Google Play Games    Google.PlayGames     1.0         2.0         winget\n",
        "Google.PlayGames", "2.0")]
    [DataRow(
        "Nom                  ID                   Version     Disponible  Source\n" +
        "-------------------  -------------------  ----------  ----------  ------\n" +
        "Application Démo     Vendor.Demo          3.1         3.2         winget\n",
        "Vendor.Demo", "3.2")]
    [DataRow(
        "Name                 Id                   Version     Available\n" +
        "-------------------  -------------------  ----------  ----------\n" +
        "Example Tool         Vendor.Tool          4.0         4.1\n",
        "Vendor.Tool", "4.1")]
    public void WingetDiscoveryParsesLocalizedAndFourColumnTables(
        string output,
        string expectedId,
        string expectedAvailable)
    {
        WingetDiscoveryResult result = WingetDiscoveryService.ParseOutput(output);
        Assert.AreEqual(1, result.Packages.Count);
        Assert.AreEqual(expectedId, result.Packages[0].Id);
        Assert.AreEqual(expectedAvailable, result.Packages[0].Available);
    }

    [TestMethod]
    public void WingetDiscoveryReadsSingleUpdateWithNarrowColumns()
    {
        // Bei nur einem Update sind die Spalten gerade so breit wie ihr Inhalt.
        const string output =
            "   - \r   \\ \r                    \r" +
            "Name          Id            Version       Verfügbar     Quelle\r\n" +
            "--------------------------------------------------------------\r\n" +
            "Google Chrome Google.Chrome 139.0.7258.66 139.0.7258.67 winget\r\n" +
            "1 Aktualisierungen verfügbar.\r\n";

        WingetDiscoveryResult result = WingetDiscoveryService.ParseOutput(output);
        Assert.AreEqual(1, result.Packages.Count);
        Assert.AreEqual("Google Chrome", result.Packages[0].Name);
        Assert.AreEqual("Google.Chrome", result.Packages[0].Id);
        Assert.AreEqual("139.0.7258.66", result.Packages[0].Version);
        Assert.AreEqual("139.0.7258.67", result.Packages[0].Available);
        Assert.AreEqual("winget", result.Packages[0].Source);
    }

    [TestMethod]
    public void WingetDiscoverySeparatesNarrowHeadersAndIgnoresNotes()
    {
        const string output =
            "Name                 ID              Version Verfügbar Quelle\n" +
            "---------------------------------------------------------------\n" +
            "Demo App             Vendor.Demo     1.0     2.0       winget\n" +
            "Zweites Programm 64  Vendor.Zweites  < 3.1   3.2       winget\n" +
            "2 Aktualisierungen verfügbar.\n" +
            "1 Pakete haben Versionsnummern, die nicht ermittelt werden können.\n";

        WingetDiscoveryResult result = WingetDiscoveryService.ParseOutput(output);
        CollectionAssert.AreEqual(
            new[] { "Vendor.Demo", "Vendor.Zweites" },
            result.Packages.Select(package => package.Id).ToArray());
        Assert.AreEqual("2.0", result.Packages[0].Available);
        Assert.AreEqual("< 3.1", result.Packages[1].Version);
    }

    [DataTestMethod]
    [DataRow(0, "Successful")]
    [DataRow(3010, "RestartRequired")]
    [DataRow(1641, "RestartRequired")]
    [DataRow(unchecked((int)0x8A150109), "RestartRequired")]
    [DataRow(unchecked((int)0x8A15010C), "Cancelled")]
    [DataRow(1602, "Cancelled")]
    [DataRow(1603, "Failed")]
    public void WingetExitCodesMapToTheRightStatus(int exitCode, string expected)
    {
        Assert.AreEqual(expected, WingetErrorTranslator.GetStatus(exitCode, restartRequired: false).ToString());
    }

    [TestMethod]
    public void SuccessfulUpdateIsNotReportedAsConnectionProblem()
    {
        string success = WingetErrorTranslator.GetFriendlyMessage(
            0, "Internet Download Manager installed", WingetUpdateStatus.Successful);
        Assert.AreEqual(
            WingetErrorTranslator.GetFriendlyMessage(0, "", WingetUpdateStatus.Successful), success);
    }

    [TestMethod]
    public void BetaCheckPicksHighestVersionAndSkipsReleasesWithoutInstaller()
    {
        const string installer = "{\"name\":\"WinVora-Setup.exe\",\"browser_download_url\":\"https://example.invalid/s.exe\"}";
        string json = "[" +
            "{\"tag_name\":\"v0.9.1\",\"prerelease\":true,\"assets\":[]}," +
            "{\"tag_name\":\"v0.8.6\",\"prerelease\":true,\"assets\":[" + installer + "]}," +
            "{\"tag_name\":\"v0.9.0\",\"prerelease\":false,\"assets\":[" + installer + "]}]";
        using var document = System.Text.Json.JsonDocument.Parse(json);
        Assert.AreEqual("0.9.0", UpdateService.SelectNewestRelease(document.RootElement, "0.8.5")?.Version);
        Assert.IsNull(UpdateService.SelectNewestRelease(document.RootElement, "1.0.0"));
    }

    [TestMethod]
    public void AttachedDriveIsNotCountedAsFreedSpace()
    {
        var before = new PcStateSnapshot { DriveFreeBytes = new() { ["C:\\"] = 1000, ["D:\\"] = 7000 } };
        var after = new PcStateSnapshot { DriveFreeBytes = new() { ["C:\\"] = 900, ["E:\\"] = 50000 } };
        Assert.AreEqual(-100, PcChangesService.Compare(before, after).FreeSpaceDifferenceBytes);
    }

    [TestMethod]
    [DoNotParallelize]
    public void InstalledOnIsReadAsUsDateOnGermanWindows()
    {
        var original = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            Assert.IsTrue(SystemInfoProvider.TryParseInstalledOn("8/9/2026", out DateTime first));
            Assert.AreEqual(new DateTime(2026, 8, 9), first);
            Assert.IsTrue(SystemInfoProvider.TryParseInstalledOn("12/13/2026", out DateTime second));
            Assert.AreEqual(new DateTime(2026, 12, 13), second);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = original;
        }
    }

    [DataTestMethod]
    [DataRow("MsiExec.exe", "/I{11111111-2222-3333-4444-555555555555}", "/X{11111111-2222-3333-4444-555555555555}")]
    [DataRow("MsiExec.exe", "/X{11111111-2222-3333-4444-555555555555} /qn", "/X{11111111-2222-3333-4444-555555555555} /qn")]
    [DataRow("setup.exe", "/I{11111111-2222-3333-4444-555555555555}", "/I{11111111-2222-3333-4444-555555555555}")]
    public void MsiUninstallCommandsRemoveInsteadOfRepair(string executable, string arguments, string expected)
    {
        Assert.AreEqual(expected, InstalledProgramsService.NormalizeMsiUninstallArguments(executable, arguments));
    }

    [TestMethod]
    public void SensorValuesExpireByTheirOwnAge()
    {
        var now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var lifetime = TimeSpan.FromSeconds(2);
        Assert.IsFalse(HardwareTelemetryService.AreSensorsFresh(null, now, lifetime));
        Assert.IsTrue(HardwareTelemetryService.AreSensorsFresh(now.AddSeconds(-1), now, lifetime));
        Assert.IsFalse(HardwareTelemetryService.AreSensorsFresh(now.AddSeconds(-3), now, lifetime));
    }

    [TestMethod]
    public void StartupStateOfTheTaskManagerIsRecognized()
    {
        Assert.IsFalse(AutostartService.IsDisabledByWindows(null));
        Assert.IsFalse(AutostartService.IsDisabledByWindows([2, 0, 0, 0]));
        Assert.IsTrue(AutostartService.IsDisabledByWindows([3, 0, 0, 0]));
        Assert.IsTrue(AutostartService.CommandTargetExists("rundll32.exe shell32.dll,Control_RunDLL"));
        Assert.IsFalse(AutostartService.CommandTargetExists("\"C:\\Definitely Missing\\app.exe\" /tray"));
    }

    [TestMethod]
    public void TakeownUsesTheAnswerOfTheWindowsLanguage()
    {
        Assert.AreEqual("J", StorageService.GetTakeownAnswers("de")[0]);
        Assert.AreEqual("Y", StorageService.GetTakeownAnswers("en")[0]);
    }

    [TestMethod]
    public void WingetDiscoveryIgnoresAnsiPreambleAndNoResultText()
    {
        string output = "\u001b[32mSearching sources...\u001b[0m\nNo installed package found matching input criteria.\n";
        WingetDiscoveryResult result = WingetDiscoveryService.ParseOutput(output);
        Assert.AreEqual(0, result.Packages.Count);
    }

    [TestMethod]
    [DoNotParallelize]
    public async Task WingetDiscoveryRejectsEveryNonZeroExitCode()
    {
        IProcessRunner original = SystemAccess.ProcessRunner;
        try
        {
            SystemAccess.ProcessRunner = new FakeProcessRunner(
                new ProcessRunResult(42, "partial table", string.Empty, TimedOut: false));
            await Assert.ThrowsExceptionAsync<InvalidOperationException>(
                () => WingetDiscoveryService.GetUpgradesAsync(CancellationToken.None));
        }
        finally
        {
            SystemAccess.ProcessRunner = original;
        }
    }

    [TestMethod]
    public void NeutralSecurityStatesDriveTheOverallResult()
    {
        Assert.AreEqual(
            SecurityHealthState.Problem,
            SecurityStatusEvaluator.Evaluate(
                SecurityComponentState.Active,
                SecurityComponentState.Partial));
    }
}
