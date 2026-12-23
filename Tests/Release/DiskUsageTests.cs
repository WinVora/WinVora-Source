using System.Runtime.InteropServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinVora.Tests;

[TestClass]
public class DiskUsageTests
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

    private string Write(string name, int kilobytes)
    {
        string path = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, new byte[kilobytes * 1024]);
        return path;
    }

    private DiskUsageResult Scan() => DiskUsageScanner.Scan(_root, null, CancellationToken.None);

    [TestMethod]
    public void TreeAddsUpAndIsSortedBySize()
    {
        string largest = Write(@"gross\tief\a.bin", 2048);
        Write(@"gross\b.bin", 512);
        Write(@"mittel\c.bin", 1024);
        Write("direkt.bin", 64);
        DiskUsageResult result = Scan();

        CollectionAssert.AreEqual(new[] { "gross", "mittel" }, result.Root.Folders.Select(folder => folder.Name).ToArray());
        DiskFolder big = result.Root.Folders[0];
        Assert.AreEqual(2560 * 1024, big.Size);
        Assert.AreEqual(512 * 1024, big.OwnSize);
        Assert.AreEqual("tief", big.Folders.Single().Name);
        Assert.AreEqual(64 * 1024, result.Root.OwnSize);
        Assert.AreEqual(result.Root.Size, result.Root.OwnSize + result.Root.SmallerSize + result.Root.Folders.Sum(folder => folder.Size));
        Assert.AreEqual(4, result.Root.Files);
        Assert.AreEqual(largest, result.LargestFiles[0].Path);
        Assert.IsFalse(result.Cancelled);
        Assert.AreEqual(0, result.UnreadableFolders);
    }

    [TestMethod]
    public void HardLinksCountOnlyOnce()
    {
        string original = Write("original.bin", 1024);
        Assert.IsTrue(CreateHardLink(Path.Combine(_root, "zweiter-name.bin"), original, IntPtr.Zero));
        DiskUsageResult result = Scan();
        Assert.AreEqual(1024 * 1024, result.Root.Size);
        Assert.AreEqual(1, result.SkippedHardLinks);
    }

    [TestMethod]
    public void JunctionsAreSkippedAndOnlineFilesAreNotCounted()
    {
        Write(@"echt\datei.bin", 1024);
        File.SetAttributes(Write("nur-online.bin", 1024), FileAttributes.Offline);
        using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
            "cmd.exe", $"/c mklink /J \"{_root}\\verweis\" \"{_root}\\echt\"") { CreateNoWindow = true })!;
        process.WaitForExit();
        Assert.IsTrue(Directory.Exists(Path.Combine(_root, "verweis")));
        try
        {
            DiskUsageResult result = Scan();
            Assert.AreEqual(1024 * 1024, result.Root.Size);
            Assert.AreEqual(1, result.SkippedLinks);
            Assert.AreEqual(1, result.SkippedCloudFiles);
        }
        finally { Directory.Delete(Path.Combine(_root, "verweis")); }
    }

    [TestMethod]
    public void NumberOfFoldersAndFilesStaysBounded()
    {
        for (int index = 0; index < DiskUsageScanner.MaximumFoldersPerLevel + 20; index++)
            Write($@"viele\{index:000}\x.bin", 1);
        for (int index = 0; index < DiskUsageScanner.MaximumFiles + 30; index++)
            Write($@"dateien\{index:000}.bin", 1);
        DiskUsageResult result = Scan();
        Assert.AreEqual(DiskUsageScanner.MaximumFiles, result.LargestFiles.Count);
        DiskFolder many = result.Root.Folders.Single(folder => folder.Name == "viele");
        Assert.AreEqual(DiskUsageScanner.MaximumFoldersPerLevel + 20, many.SmallerFolders + many.Folders.Count);
        Assert.IsTrue(many.Folders.Count <= DiskUsageScanner.MaximumFoldersPerLevel);
        Assert.AreEqual(many.Size, many.SmallerSize + many.OwnSize + many.Folders.Sum(folder => folder.Size));
    }

    [TestMethod]
    public void CancelKeepsWhatWasAlreadyMeasured()
    {
        Write("a.bin", 64);
        Write(@"unter\b.bin", 64);
        using var source = new CancellationTokenSource();
        source.Cancel();
        DiskUsageResult result = DiskUsageScanner.Scan(_root, null, source.Token);
        Assert.IsTrue(result.Cancelled);
        Assert.AreEqual(64 * 1024, result.Root.Size);
    }

    [TestMethod]
    public void MissingFolderIsReportedAsUnreadable()
    {
        DiskUsageResult result = DiskUsageScanner.Scan(Path.Combine(_root, "fehlt"), null, CancellationToken.None);
        Assert.AreEqual(1, result.UnreadableFolders);
        Assert.IsTrue(result.Root.Unreadable);
        Assert.AreEqual(0, result.Root.Size);
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateHardLinkW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateHardLink(string newName, string existing, IntPtr security);
}
