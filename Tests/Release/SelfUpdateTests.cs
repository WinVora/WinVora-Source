using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.ComponentModel;

namespace WinVora.Tests;

[TestClass]
public sealed class SelfUpdateTests
{
    private string _directory = "";
    private bool _installerRunning;

    [TestInitialize]
    public void Setup() =>
        _directory = Path.Combine(Path.GetTempPath(), "WinVora.Tests." + Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
    }

    private SelfUpdateTracker CreateTracker() =>
        new(Path.Combine(_directory, "pending-update.json"), _ => _installerRunning);

    private static PendingSelfUpdate Update(string from = "0.8.6", string target = "0.8.7") =>
        new(from, target, @"C:\Temp\WinVora-Setup-0.8.7_x.exe", DateTime.UtcNow);

    [TestMethod]
    public void NoAttemptReportsNothing() =>
        Assert.AreEqual(SelfUpdateOutcome.None, CreateTracker().Resolve("0.8.6").Outcome);

    [DataTestMethod]
    [DataRow("0.8.7", "Installed")]
    [DataRow("0.8.6", "Failed")]
    [DataRow("0.9.0", "None")]
    public void OutcomeFollowsTheVersionAfterRestartAndIsReportedOnce(string current, string expected)
    {
        CreateTracker().Begin(Update());
        Assert.AreEqual(expected, CreateTracker().Resolve(current).Outcome.ToString());
        Assert.AreEqual(SelfUpdateOutcome.None, CreateTracker().Resolve(current).Outcome);
    }

    [TestMethod]
    public void ReturningToAnOlderStableVersionCountsAsInstalled()
    {
        CreateTracker().Begin(Update("0.8.7-beta.1", "0.8.6"));
        Assert.AreEqual(SelfUpdateOutcome.Installed, CreateTracker().Resolve("0.8.6").Outcome);
    }

    [TestMethod]
    public void RunningInstallerIsNotReportedAsFailure()
    {
        CreateTracker().Begin(Update());
        _installerRunning = true;
        Assert.AreEqual(SelfUpdateOutcome.Running, CreateTracker().Resolve("0.8.6").Outcome);
        _installerRunning = false;
        Assert.AreEqual(SelfUpdateOutcome.Failed, CreateTracker().Resolve("0.8.6").Outcome);
    }

    [TestMethod]
    public void DamagedMarkerIsIgnoredAndRemoved()
    {
        Directory.CreateDirectory(_directory);
        string path = Path.Combine(_directory, "pending-update.json");
        File.WriteAllText(path, "{ kaputt");
        Assert.AreEqual(SelfUpdateOutcome.None, CreateTracker().Resolve("0.8.6").Outcome);
        Assert.IsFalse(File.Exists(path));
    }

    [DataTestMethod]
    [DataRow("https://github.com/WinVora/WinVora-Releases/releases/download/v1/a.exe", true)]
    [DataRow("http://github.com/a.exe", false)]
    [DataRow("https://github.com.example.org/a.exe", false)]
    [DataRow("http://127.0.0.1:8000/a.exe", false)]
    public void OnlyGitHubIsATrustedSource(string url, bool expected) =>
        Assert.AreEqual(expected, UpdateFeed.IsTrustedSource(new Uri(url)));

    [DataTestMethod]
    [DataRow("https://release-assets.githubusercontent.com/a", true)]
    [DataRow("https://github.com/a", true)]
    [DataRow("http://release-assets.githubusercontent.com/a", false)]
    [DataRow("https://evilgithubusercontent.com/a", false)]
    public void OnlyGitHubServersAreTrustedRedirectTargets(string url, bool expected) =>
        Assert.AreEqual(expected, UpdateFeed.IsTrustedTarget(new Uri(url)));

    [TestMethod]
    public void MissingRedirectTargetIsNotTrusted() => Assert.IsFalse(UpdateFeed.IsTrustedTarget(null));

    [TestMethod]
    public void InstallerRunsSilentlyAndQuotesItsLogPath() =>
        Assert.AreEqual(
            "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LOG=\"C:\\Users\\Max Muster\\update.log\"",
            UpdateService.BuildInstallerArguments(@"C:\Users\Max Muster\update.log"));

    [TestMethod]
    public async Task TamperedInstallerIsNeverStarted()
    {
        Directory.CreateDirectory(_directory);
        string installer = Path.Combine(_directory, "WinVora-Setup-1.exe");
        File.WriteAllText(installer, "verändert");
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => UpdateService.RunInstallerAsync(
            new UpdateInfo { Version = "9.9.9", Sha256 = new string('0', 64) }, installer, "0.8.6"));
    }

    [TestMethod]
    public async Task StalledDownloadIsStopped()
    {
        using var source = new StallingStream();
        await Assert.ThrowsExceptionAsync<TimeoutException>(() => UpdateService.CopyWithStallTimeoutAsync(
            source, Stream.Null, -1, TimeSpan.FromMilliseconds(100), null, CancellationToken.None));
    }

    [TestMethod]
    public async Task CancelledDownloadIsNotReportedAsStalled()
    {
        using var source = new StallingStream();
        using var cancellation = new CancellationTokenSource(50);
        try
        {
            await UpdateService.CopyWithStallTimeoutAsync(
                source, Stream.Null, -1, TimeSpan.FromMinutes(1), null, cancellation.Token);
            Assert.Fail("Der Abbruch wurde ignoriert.");
        }
        catch (OperationCanceledException) { }
    }

    [TestMethod]
    public async Task DownloadCopiesEverything()
    {
        byte[] content = new byte[200_000];
        Random.Shared.NextBytes(content);
        using var target = new MemoryStream();
        Assert.AreEqual(content.Length, await UpdateService.CopyWithStallTimeoutAsync(
            new MemoryStream(content), target, content.Length, TimeSpan.FromSeconds(10), null, CancellationToken.None));
        CollectionAssert.AreEqual(content, target.ToArray());
    }

    [TestMethod]
    public void DeclinedWindowsPromptIsExplained()
    {
        string message = UpdateErrorMessageService.ForInstall(new Win32Exception(1223), english: false);
        StringAssert.Contains(message, "abgelehnt");
        Assert.AreNotEqual(message, UpdateErrorMessageService.ForInstall(new Win32Exception(5), english: false));
    }

    private sealed class StallingStream : MemoryStream
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }
    }
}
