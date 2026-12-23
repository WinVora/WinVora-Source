using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinVora.Tests;

[TestClass]
public sealed class SpeedTests
{
    private const long Gigabyte = 1024L * 1024 * 1024;
    private const string Folder = @"C:\Users\Demo\Downloads";

    private static PcStateSnapshot State(long bytes, int method) =>
        new() { FolderSizeMethod = method, WatchedFolderBytes = new() { [Folder] = bytes } };

    [TestMethod]
    public void FolderSizesAreOnlyComparedWhenMeasuredTheSameWay()
    {
        int current = PcChangesService.AllocatedFolderSize;
        Assert.AreEqual(1, PcChangesService.Compare(State(0, current), State(3 * Gigabyte, current)).StorageGrowth.Count);
        Assert.AreEqual(0, PcChangesService.Compare(State(0, 0), State(3 * Gigabyte, current)).StorageGrowth.Count);
    }

    [TestMethod]
    public void StateFromAnOlderVersionCountsAsTheOldMeasurement()
    {
        var state = System.Text.Json.JsonSerializer.Deserialize<PcStateSnapshot>("{\"WatchedFolderBytes\":{\"C:\\\\X\":5}}")!;
        Assert.AreEqual(0, state.FolderSizeMethod);
    }

    [TestMethod]
    public void WatchedFolderIncludesSubfoldersAndReportsUnreadableAsUnknown()
    {
        string root = Path.Combine(Path.GetTempPath(), "WinVora.Tests." + Guid.NewGuid().ToString("N"));
        Assert.IsNull(PcChangesService.MeasureFolder(root, CancellationToken.None));
        Directory.CreateDirectory(Path.Combine(root, "a", "b"));
        try
        {
            File.WriteAllBytes(Path.Combine(root, "1.bin"), new byte[512 * 1024]);
            File.WriteAllBytes(Path.Combine(root, "a", "b", "2.bin"), new byte[1024 * 1024]);
            Assert.AreEqual(1536 * 1024, PcChangesService.MeasureFolder(root, CancellationToken.None));
            Assert.ThrowsException<OperationCanceledException>(
                () => PcChangesService.MeasureFolder(root, new CancellationToken(canceled: true)));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [TestMethod]
    public void LastUpdateDateIsItsOwnSection()
    {
        var source = new SystemInfoSnapshot { WindowsEdition = "Windows 11", LastUpdate = "2026-12-09" };
        var target = new SystemInfoSnapshot { LastUpdate = "vorher" };
        target.CopySectionFrom(source, SystemInfoSection.OperatingSystem);
        Assert.AreEqual("Windows 11", target.WindowsEdition);
        Assert.AreEqual("vorher", target.LastUpdate);
        Assert.AreEqual("2026-12-09", source.Clone().LastUpdate);
    }
}
