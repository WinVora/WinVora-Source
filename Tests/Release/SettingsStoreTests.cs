using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinVora.Tests;

// Arbeitet nur in einem eigenen temporären Ordner, nie an der echten settings.json.
[TestClass]
public class SettingsStoreTests
{
    private string _directory = "";
    private string FilePath => Path.Combine(_directory, "settings.json");
    private string BackupPath => FilePath + ".bak";
    private string[] DamagedCopies => Directory.GetFiles(_directory, "settings.damaged-*.json");

    [TestInitialize]
    public void CreateDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(), "WinVora.Tests." + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    private SettingsStore NewStore() => new(FilePath, AppSettings.Parse, (_, _) => { }, retryDelayMs: 1);

    private static AppSettings WithHistory(string text) => new()
    {
        Language = "en",
        HasChosenLanguage = true,
        IgnoredUpdateIds = { "Vendor.App" },
        ActivityLog = { new ActivityLogEntry { TextDe = text, TextEn = text } }
    };

    // Datei mit "neu", Sicherung mit "alt".
    private void SaveTwoVersions()
    {
        SettingsStore store = NewStore();
        Assert.IsTrue(store.Save(WithHistory("alt")));
        Assert.IsTrue(store.Save(WithHistory("neu")));
    }

    [TestMethod]
    public void FirstStartUsesDefaultsWithoutNotice()
    {
        SettingsStore store = NewStore();
        Assert.IsFalse(store.Load().HasChosenLanguage);
        Assert.AreEqual(SettingsLoadOutcome.Normal, store.LoadOutcome);
        Assert.AreEqual(0, Directory.GetFiles(_directory).Length);
    }

    [TestMethod]
    public void SavingKeepsHistoryAndThePreviousVersion()
    {
        SaveTwoVersions();
        SettingsStore store = NewStore();
        AppSettings loaded = store.Load();
        Assert.AreEqual(SettingsLoadOutcome.Normal, store.LoadOutcome);
        Assert.AreEqual("neu", loaded.ActivityLog.Single().TextDe);
        Assert.AreEqual("Vendor.App", loaded.IgnoredUpdateIds.Single());
        Assert.AreEqual("alt", AppSettings.Parse(File.ReadAllText(BackupPath)).ActivityLog.Single().TextDe);
        Assert.AreEqual(0, Directory.GetFiles(_directory, "*.tmp").Length);
    }

    [TestMethod]
    public void SavingUnchangedSettingsKeepsTheOlderBackup()
    {
        SaveTwoVersions();
        SettingsStore store = NewStore();
        Assert.IsTrue(store.Save(store.Load()));
        Assert.AreEqual("alt", AppSettings.Parse(File.ReadAllText(BackupPath)).ActivityLog.Single().TextDe);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("null")]
    [DataRow("[]")]
    [DataRow("42")]
    [DataRow("{\"Language\":\"en\",\"Activ")]
    [DataRow("{\"WindowWidth\":\"breit\"}")]
    [DataRow("{\"ActivityLog\":7}")]
    [DataRow("\0\0\0\0\0\0")]
    public void DamagedFileIsRestoredFromTheBackup(string damaged)
    {
        SaveTwoVersions();
        File.WriteAllText(FilePath, damaged);

        SettingsStore store = NewStore();
        AppSettings loaded = store.Load();
        Assert.AreEqual(SettingsLoadOutcome.Restored, store.LoadOutcome);
        Assert.AreEqual("alt", loaded.ActivityLog.Single().TextDe);
        Assert.AreEqual("en", loaded.Language);
        Assert.AreEqual(damaged, File.ReadAllText(DamagedCopies.Single()));

        // Der nächste Start ist wieder normal und meldet nichts mehr.
        SettingsStore next = NewStore();
        Assert.AreEqual("alt", next.Load().ActivityLog.Single().TextDe);
        Assert.AreEqual(SettingsLoadOutcome.Normal, next.LoadOutcome);
    }

    [TestMethod]
    public void DamagedFileAndDamagedBackupFallBackToDefaults()
    {
        SaveTwoVersions();
        File.WriteAllText(FilePath, "{kaputt");
        File.WriteAllText(BackupPath, "");
        SettingsStore store = NewStore();
        Assert.AreEqual(0, store.Load().ActivityLog.Count);
        Assert.AreEqual(SettingsLoadOutcome.Defaults, store.LoadOutcome);
        Assert.AreEqual("{kaputt", File.ReadAllText(DamagedCopies.Single()));
        Assert.IsTrue(store.Save(WithHistory("danach")));
        Assert.AreEqual("danach", NewStore().Load().ActivityLog.Single().TextDe);
    }

    [TestMethod]
    public void DamagedFileNeverOverwritesTheGoodBackup()
    {
        SaveTwoVersions();
        SettingsStore store = NewStore();
        store.Load();
        File.WriteAllText(FilePath, "{kaputt");
        Assert.IsTrue(store.Save(WithHistory("danach")));
        Assert.AreEqual("alt", AppSettings.Parse(File.ReadAllText(BackupPath)).ActivityLog.Single().TextDe);
        Assert.AreEqual("{kaputt", File.ReadAllText(DamagedCopies.Single()));
        Assert.AreEqual("danach", NewStore().Load().ActivityLog.Single().TextDe);
    }

    [TestMethod]
    public void LockedFileIsNeverReplacedByDefaults()
    {
        SaveTwoVersions();
        string before = File.ReadAllText(FilePath);
        SettingsStore store = NewStore();
        AppSettings loaded;
        using (new FileStream(FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            loaded = store.Load();

        Assert.AreEqual(SettingsLoadOutcome.Unavailable, store.LoadOutcome);
        Assert.AreEqual("alt", loaded.ActivityLog.Single().TextDe);
        Assert.IsFalse(store.Save(new AppSettings()));
        Assert.AreEqual(before, File.ReadAllText(FilePath));
        Assert.AreEqual(0, DamagedCopies.Length);
        Assert.AreEqual("neu", NewStore().Load().ActivityLog.Single().TextDe);
    }

    [TestMethod]
    public void LockedFileWithoutBackupIsNotTreatedAsFirstStart()
    {
        Assert.IsTrue(NewStore().Save(WithHistory("neu")));
        SettingsStore store = NewStore();
        using (new FileStream(FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Assert.IsTrue(store.Load().HasChosenLanguage);
        Assert.IsFalse(store.Save(new AppSettings()));
        Assert.AreEqual("neu", NewStore().Load().ActivityLog.Single().TextDe);
    }

    [TestMethod]
    public void LockedBackupDoesNotTurnADamagedFileIntoDefaults()
    {
        SaveTwoVersions();
        File.WriteAllText(FilePath, "{kaputt");
        SettingsStore store = NewStore();
        using (new FileStream(BackupPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            store.Load();
        Assert.AreEqual(SettingsLoadOutcome.Unavailable, store.LoadOutcome);
        Assert.AreEqual("alt", NewStore().Load().ActivityLog.Single().TextDe);
    }

    [TestMethod]
    public void BrieflyLockedFileIsReadNormally()
    {
        SaveTwoVersions();
        var store = new SettingsStore(FilePath, AppSettings.Parse, (_, _) => { }, retryDelayMs: 200);
        var stream = new FileStream(FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        using var release = new System.Threading.Timer(_ => stream.Dispose(), null, 100, System.Threading.Timeout.Infinite);
        Assert.AreEqual("neu", store.Load().ActivityLog.Single().TextDe);
        Assert.AreEqual(SettingsLoadOutcome.Normal, store.LoadOutcome);
    }

    [TestMethod]
    public void ResetDoesNotBringTheOldStateBack()
    {
        SaveTwoVersions();
        SettingsStore store = NewStore();
        store.Load();
        Assert.IsTrue(store.Replace(new AppSettings { IntroductionDone = true }));
        File.WriteAllText(FilePath, "{kaputt");
        AppSettings loaded = NewStore().Load();
        Assert.AreEqual(0, loaded.ActivityLog.Count);
        Assert.AreEqual(0, loaded.IgnoredUpdateIds.Count);
        Assert.IsTrue(loaded.IntroductionDone);
    }

    [TestMethod]
    public void ResetWorksAfterTheFileWasLocked()
    {
        SaveTwoVersions();
        SettingsStore store = NewStore();
        using (new FileStream(FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            store.Load();
        Assert.IsTrue(store.Replace(new AppSettings()));
        Assert.IsTrue(store.Save(WithHistory("danach")));
        Assert.AreEqual("danach", NewStore().Load().ActivityLog.Single().TextDe);
    }

    [TestMethod]
    public void OnlyAFewDamagedCopiesAreKept()
    {
        SaveTwoVersions();
        for (int index = 0; index < SettingsStore.MaxDamagedCopies + 3; index++)
        {
            File.WriteAllText(FilePath, "{kaputt " + index);
            NewStore().Load();
        }
        string[] copies = DamagedCopies.OrderBy(file => file, StringComparer.Ordinal).ToArray();
        Assert.AreEqual(SettingsStore.MaxDamagedCopies, copies.Length);
        Assert.AreEqual("{kaputt " + (SettingsStore.MaxDamagedCopies + 2), File.ReadAllText(copies[^1]));
    }

    [TestMethod]
    public void OldSettingsFilesStillLoad()
    {
        File.WriteAllText(FilePath, "{\"DarkMode\":false,\"ReducedMotion\":true,\"Unbekannt\":1}");
        SettingsStore store = NewStore();
        AppSettings loaded = store.Load();
        Assert.AreEqual(SettingsLoadOutcome.Normal, store.LoadOutcome);
        Assert.AreEqual("Light", loaded.ColorScheme);
        Assert.AreEqual("Reduced", loaded.AnimationMode);
        Assert.IsTrue(store.Save(loaded));
        Assert.IsFalse(File.ReadAllText(FilePath).Contains("Unbekannt"));
    }
}
