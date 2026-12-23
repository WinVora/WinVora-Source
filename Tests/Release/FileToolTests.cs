using System.Runtime.InteropServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinVora.Tests;

[TestClass]
public class FileToolTests
{
    private string _root = "";

    [TestInitialize]
    public void CreateSandbox()
    {
        _root = Path.Combine(Path.GetTempPath(), $"WinVoraTests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_root);
    }

    [TestCleanup]
    public void RemoveSandbox() => Directory.Delete(_root, recursive: true);

    private string Write(string name, byte[] content)
    {
        string path = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
        return path;
    }

    private static byte[] Bytes(int length, byte seed)
    {
        var data = new byte[length];
        new Random(seed).NextBytes(data);
        return data;
    }

    private DuplicateScanResult Scan(long minimum = 1) =>
        DuplicateFileFinder.Find(_root, minimum, null, CancellationToken.None);

    [TestMethod]
    public void FindsOnlyFilesWithIdenticalContent()
    {
        byte[] big = Bytes(400_000, 1);
        byte[] middleDiffers = (byte[])big.Clone();
        middleDiffers[200_000] ^= 1;
        string a = Write("a.bin", big);
        string b = Write(@"unter\b.bin", big);
        Write("mitte.bin", middleDiffers);
        Write("anders.bin", Bytes(400_000, 2));
        Write("leer1.txt", []);
        Write("leer2.txt", []);

        DuplicateScanResult result = Scan();

        Assert.AreEqual(1, result.Groups.Count);
        CollectionAssert.AreEquivalent(new[] { a, b }, result.Groups[0].Files.Select(file => file.Path).ToArray());
        Assert.AreEqual(400_000, result.Groups[0].WastedBytes);
    }

    [TestMethod]
    public void MinimumSizeAndOrderAreRespected()
    {
        Write("k1", Bytes(100, 1)); Write("k2", Bytes(100, 1));
        Write("g1", Bytes(5000, 2)); Write("g2", Bytes(5000, 2));
        Assert.AreEqual(5000, Scan().Groups[0].Size);
        Assert.AreEqual(2, Scan().Groups.Count);
        Assert.AreEqual(1, Scan(1000).Groups.Count);
    }

    [TestMethod]
    public void HardLinksHiddenAndOfflineFilesAreSkipped()
    {
        byte[] content = Bytes(3000, 3);
        string original = Write("original", content);
        Assert.IsTrue(CreateHardLink(Path.Combine(_root, "zweiter-name"), original, IntPtr.Zero));
        File.SetAttributes(Write("versteckt", content), FileAttributes.Hidden);
        File.SetAttributes(Write("offline", content), FileAttributes.Offline);
        string hiddenFolder = Path.GetDirectoryName(Write(@".git\objekt", content))!;
        File.SetAttributes(hiddenFolder, FileAttributes.Hidden | FileAttributes.Directory);
        Write("einzeln", content);

        Assert.AreEqual(0, Scan().Groups.Count);
        Assert.IsTrue(Scan().SkippedFiles >= 4);
    }

    [TestMethod]
    public void JunctionsAreNotFollowed()
    {
        Write(@"echt\datei", Bytes(3000, 4));
        using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
            "cmd.exe", $"/c mklink /J \"{_root}\\verweis\" \"{_root}\\echt\"") { CreateNoWindow = true })!;
        process.WaitForExit();
        Assert.IsTrue(Directory.Exists(Path.Combine(_root, "verweis")));
        try
        {
            Assert.AreEqual(0, Scan().Groups.Count);
            Assert.AreEqual(1, Scan().CheckedFiles);
        }
        finally { Directory.Delete(Path.Combine(_root, "verweis")); }
    }

    [TestMethod]
    public void SystemFoldersAreRejected()
    {
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        Assert.IsFalse(DuplicateFileFinder.IsAllowedRoot(windows));
        Assert.IsFalse(DuplicateFileFinder.IsAllowedRoot(Path.Combine(windows, "System32")));
        Assert.IsFalse(DuplicateFileFinder.IsAllowedRoot(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)));
        Assert.IsFalse(DuplicateFileFinder.IsAllowedRoot("unterordner"));
        Assert.IsTrue(DuplicateFileFinder.IsAllowedRoot(_root));
        Assert.IsFalse(DuplicateFileFinder.IsSystemFolder(windows + "-alt"));
        Assert.IsTrue(DuplicateFileFinder.IsCloudTag(0x9000601A));
        Assert.IsFalse(DuplicateFileFinder.IsCloudTag(0xA000000C));
    }

    [TestMethod]
    public void ScanCanBeCancelled()
    {
        Write("a", Bytes(100, 1));
        using var source = new CancellationTokenSource();
        source.Cancel();
        Assert.ThrowsException<OperationCanceledException>(() => DuplicateFileFinder.Find(_root, 1, null, source.Token));
    }

    // Verschiebt statt zu löschen: Der echte Papierkorb bleibt im Test außen vor.
    private bool FakeRecycle(string path)
    {
        File.Delete(path);
        return true;
    }

    [TestMethod]
    public void RemovalKeepsAtLeastOneCopy()
    {
        Write("a", Bytes(2000, 5)); Write("b", Bytes(2000, 5)); Write("c", Bytes(2000, 5));
        DuplicateGroup group = Scan().Groups.Single();
        string[] all = group.Files.Select(file => file.Path).ToArray();

        var nothing = DuplicateFileRemover.Remove(group, all, (_, _) => true, FakeRecycle, CancellationToken.None);
        Assert.IsTrue(nothing.Values.All(value => value == DuplicateRemoval.NoCopyLeft));
        Assert.IsTrue(all.All(File.Exists));

        var two = DuplicateFileRemover.Remove(group, all[1..], (_, _) => true, FakeRecycle, CancellationToken.None);
        Assert.AreEqual(2, two.Values.Count(value => value == DuplicateRemoval.Removed));
        Assert.IsTrue(File.Exists(all[0]));
    }

    [TestMethod]
    public void RemovalStopsWhenFilesChangedAfterTheScan()
    {
        Write("a", Bytes(2000, 6)); Write("b", Bytes(2000, 6));
        DuplicateGroup group = Scan().Groups.Single();
        string keep = group.Files[0].Path, remove = group.Files[1].Path;

        // Gleiche Größe und gleiche Zeit, aber anderer Inhalt: fällt nur per Prüfsumme auf.
        DateTime time = File.GetLastWriteTimeUtc(keep);
        File.WriteAllBytes(keep, Bytes(2000, 7));
        File.SetLastWriteTimeUtc(keep, time);
        var result = DuplicateFileRemover.Remove(group, new[] { remove }, (_, _) => true, FakeRecycle, CancellationToken.None);
        Assert.AreEqual(DuplicateRemoval.NoCopyLeft, result[remove]);

        File.WriteAllBytes(keep, Bytes(2000, 6));
        File.SetLastWriteTimeUtc(keep, time);
        File.AppendAllText(remove, "x");
        result = DuplicateFileRemover.Remove(group, new[] { remove }, (_, _) => true, FakeRecycle, CancellationToken.None);
        Assert.AreEqual(DuplicateRemoval.Changed, result[remove]);
        Assert.IsTrue(File.Exists(remove));
    }

    [TestMethod]
    public void FilesThatDoNotFitIntoTheRecycleBinStay()
    {
        Write("a", Bytes(2000, 8)); Write("b", Bytes(2000, 8));
        DuplicateGroup group = Scan().Groups.Single();
        var result = DuplicateFileRemover.Remove(group, new[] { group.Files[1].Path }, (_, _) => false, FakeRecycle, CancellationToken.None);
        Assert.AreEqual(DuplicateRemoval.NotRecyclable, result[group.Files[1].Path]);
        Assert.IsTrue(File.Exists(group.Files[1].Path));
        Assert.IsFalse(RecycleBinService.CanRecycle(@"\\server\freigabe\datei.txt", 10));
    }

    [TestMethod]
    public void RestorePointResultIsReportedHonestly()
    {
        Assert.AreEqual(RestorePointResult.Created, RestorePointEvaluator.Evaluate(0, 10, 11));
        Assert.AreEqual(RestorePointResult.RecentPointExists, RestorePointEvaluator.Evaluate(0, 10, 10));
        Assert.AreEqual(RestorePointResult.ProtectionOff, RestorePointEvaluator.Evaluate(1058, 10, 10));
        Assert.AreEqual(RestorePointResult.Failed, RestorePointEvaluator.Evaluate(5, 10, 11));

        DateTime now = new(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);
        Assert.IsTrue(RestorePointEvaluator.IsWithinFrequency(now.AddHours(-23), now, 1440));
        Assert.IsFalse(RestorePointEvaluator.IsWithinFrequency(now.AddHours(-25), now, 1440));
        Assert.IsFalse(RestorePointEvaluator.IsWithinFrequency(now.AddMinutes(-1), now, 0));
        Assert.IsFalse(RestorePointEvaluator.IsWithinFrequency(null, now, 1440));
    }

    [TestMethod]
    public void RestorePointExitCodesRoundTrip()
    {
        foreach (RestorePointResult result in new[]
                 { RestorePointResult.Created, RestorePointResult.RecentPointExists, RestorePointResult.ProtectionOff, RestorePointResult.Failed })
            Assert.AreEqual(result, RestorePointEvaluator.FromExitCode(RestorePointEvaluator.ToExitCode(result)));
        Assert.AreEqual(RestorePointResult.Cancelled, RestorePointEvaluator.FromExitCode(1223));
        Assert.AreEqual(RestorePointResult.Failed, RestorePointEvaluator.FromExitCode(-1));
        Assert.IsFalse(new AppSettings().OfferRestorePoint);
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateHardLinkW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateHardLink(string newName, string existing, IntPtr security);
}
