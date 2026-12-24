using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinVora.Tests;

[TestClass]
public sealed class PageOrderTests
{
    private static ProcessUsageItem Item(int id, string name, double cpu, long ram) =>
        new(id, id, name, cpu, ram, 0, 1, default, cpu);

    [TestMethod]
    public void ProcessesWithTheSameNameBecomeOneRowWithTheirSum()
    {
        var groups = ProcessGroup.Create([Item(1, "chrome", 2, 100), Item(2, "word", 1, 250), Item(3, "Chrome", 3, 200)], "Ram");
        Assert.AreEqual(2, groups.Count);
        Assert.AreEqual(300, groups[0].Total.WorkingSetBytes);
        Assert.AreEqual(5, groups[0].Total.CpuPercent);
        Assert.AreEqual(3, groups[0].Items[0].ProcessId);
        Assert.AreEqual("word", ProcessGroup.Create(groups.SelectMany(group => group.Items), "Name")[1].Total.Name);
    }

    [TestMethod]
    public void OnlyHarmlessAreasCountAsSafe()
    {
        var categories = StorageService.GetCategoryDefinitions();
        Assert.IsTrue(categories.Single(category => category.Key == "recycle_bin").NeedsCare);
        Assert.IsFalse(categories.Single(category => category.Key == "dx_shader_cache").NeedsCare);
        Assert.IsTrue(categories.Any(category => category.IsReset));
    }

    [TestMethod]
    public void BrowserCacheCoversEveryProfileButNoUserData()
    {
        string root = Path.Combine(Path.GetTempPath(), "winvora-" + Guid.NewGuid());
        try
        {
            string data = Path.Combine(root, "Google", "Chrome", "User Data");
            foreach (string profile in new[] { "Default", "Profile 1" })
            {
                Directory.CreateDirectory(Path.Combine(data, profile, "Cache"));
                Directory.CreateDirectory(Path.Combine(data, profile, "Network"));
            }
            string[] paths = StorageService.GetBrowserCachePaths(root);
            Assert.IsTrue(paths.Any(path => path.Contains("Default")) && paths.Any(path => path.Contains("Profile 1")));
            Assert.IsTrue(paths.All(path => path.Contains("cache", StringComparison.OrdinalIgnoreCase)));
        }
        finally { Directory.Delete(root, true); }
    }

    [TestMethod]
    public void MeasuringOldTempFilesDeletesNothing()
    {
        string root = Path.Combine(Path.GetTempPath(), "winvora-" + Guid.NewGuid(), "Temp");
        Directory.CreateDirectory(root);
        try
        {
            string file = Path.Combine(root, "old.tmp");
            File.WriteAllBytes(file, new byte[500]);
            File.SetCreationTimeUtc(file, DateTime.UtcNow.AddDays(-30));
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(-30));
            Assert.AreEqual(500, OldTempFileCleaner.Clean(root, DateTime.UtcNow, default, measureOnly: true).FreedBytes);
            Assert.IsTrue(File.Exists(file));
        }
        finally { Directory.Delete(Path.GetDirectoryName(root)!, true); }
    }

    [TestMethod]
    public void EveryStartupPageSurvivesValidation()
    {
        foreach (string page in AppSettings.StartupPages)
        {
            var settings = new AppSettings { StartupPage = page };
            settings.Validate();
            Assert.AreEqual(page, settings.StartupPage);
        }
    }
}
