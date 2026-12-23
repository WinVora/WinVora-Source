using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Win32;

namespace WinVora.Tests;

[TestClass]
public class LeftoverTests
{
    private string _root = "";
    private string _data = "", _start = "", _apps = "";
    private readonly List<InstalledProgram> _installed = new();
    private readonly List<LeftoverAutostart> _autostart = new();
    private readonly Dictionary<string, string> _targets = new(StringComparer.OrdinalIgnoreCase);

    [TestInitialize]
    public void CreateSandbox()
    {
        _root = Path.Combine(Path.GetTempPath(), $"WinVoraTests-{Guid.NewGuid():N}");
        _data = Directory.CreateDirectory(Path.Combine(_root, "AppData")).FullName;
        _start = Directory.CreateDirectory(Path.Combine(_root, "Startmenue")).FullName;
        _apps = Directory.CreateDirectory(Path.Combine(_root, "Programme")).FullName;
    }

    [TestCleanup]
    public void RemoveSandbox() => Directory.Delete(_root, recursive: true);

    private LeftoverEnvironment Environment(params string[] forbidden) => new(
        new[] { _data }, new[] { _start }, new[] { _data, _start, _apps }, forbidden,
        () => _installed, () => _autostart, path => _targets.GetValueOrDefault(Path.GetFileName(path)));

    private static InstalledProgram Program(string name, string publisher = "", string location = "", string key = "", bool perUser = true) => new()
    {
        DisplayName = name, Publisher = publisher, InstallLocation = location, RegistryKeyName = key.Length > 0 ? key : name,
        RegistryPath = key.Length > 0 ? key : name, IsPerUserInstall = perUser,
        UninstallString = location.Length > 0 ? $"\"{Path.Combine(location, "uninstall.exe")}\"" : ""
    };

    private string Folder(params string[] parts)
    {
        string path = Path.Combine(parts.Prepend(_data).ToArray());
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "daten.txt"), "x");
        return path;
    }

    private string[] Locations(InstalledProgram program) =>
        LeftoverScanner.Find(program, Environment()).Select(item => item.Location).ToArray();

    [TestMethod]
    public void OnlyExactNamesMatch()
    {
        string exact = Folder("Beispiel Editor");
        Folder("Beispiel Editor Pro");
        Folder("Beispiel");
        Folder("Editor");
        CollectionAssert.AreEqual(new[] { exact }, Locations(Program("Beispiel Editor 2.10.1 (x64)", "Muster GmbH")));
    }

    [TestMethod]
    public void PublisherFolderItselfIsNeverOffered()
    {
        string product = Folder("Muster", "Editor");
        Folder("Muster", "Anderes");
        var found = LeftoverScanner.Find(Program("Muster Editor", "Muster GmbH"), Environment());
        Assert.AreEqual(product, found.Single().Location);
        Assert.AreEqual(LeftoverConfidence.High, found.Single().Confidence);
        Assert.IsTrue(found.Single().CanRemove);
    }

    [TestMethod]
    public void SharedAndVendorNamesAreBlocked()
    {
        foreach (string name in new[] { "Microsoft", "Packages", "Temp", "Common Files", "Google", "NVIDIA", "WinVora", "Java" })
        {
            Folder(name);
            Assert.AreEqual(0, Locations(Program(name, "Muster")).Length, name);
        }
        Folder("Microsoft", "Editor");
        Assert.AreEqual(0, Locations(Program("Editor", "Microsoft Corporation")).Length);
        Assert.AreEqual(0, Locations(Program("..", "..")).Length);
        Assert.AreEqual(0, Locations(Program(@"..\Programme", "Muster")).Length);
    }

    [TestMethod]
    public void FoldersOfOtherInstalledProgramsAreBlocked()
    {
        Folder("Beispiel");
        InstalledProgram removed = Program("Beispiel", "Muster", key: "alt");
        _installed.Add(Program("Beispiel 3.0.1", "Muster", key: "neu"));
        Assert.AreEqual(0, Locations(removed).Length, "gleicher Name");
        _installed[0] = Program("Ganz anders", "Beispiel Inc.");
        Assert.AreEqual(0, Locations(removed).Length, "Herstellerordner eines anderen Programms");
        _installed[0] = Program("Ganz anders", "Firma", Path.Combine(_data, "Beispiel", "Unterordner"));
        Assert.AreEqual(0, Locations(removed).Length, "anderes Programm liegt darin");
        _installed.Clear();
        Assert.AreEqual(1, Locations(removed).Length);
    }

    [TestMethod]
    public void ProtectedAndForbiddenFoldersAreNeverFindings()
    {
        Assert.AreEqual(0, Locations(Program("Programme", "Muster", _apps)).Length);
        Assert.AreEqual(0, Locations(Program("Alles", "Muster", _root)).Length);
        Assert.AreEqual(0, Locations(Program("Laufwerk", "Muster", Path.GetPathRoot(_root)!)).Length);
        string folder = Folder("Beispiel");
        Assert.AreEqual(0, LeftoverScanner.Find(Program("Beispiel", "", folder), Environment(_data)).Count);
    }

    [TestMethod]
    public void InstallFolderWithForeignNameIsOnlyShown()
    {
        string folder = Directory.CreateDirectory(Path.Combine(_apps, "Sammlung")).FullName;
        Leftover item = LeftoverScanner.Find(Program("Beispiel", "Muster", folder), Environment()).Single();
        Assert.AreEqual(LeftoverBlock.NameDiffers, item.Block);
        string own = Directory.CreateDirectory(Path.Combine(_apps, "BeispielApp")).FullName;
        Assert.IsTrue(LeftoverScanner.Find(Program("Beispiel App", "Muster", own), Environment()).Single().CanRemove);
    }

    [TestMethod]
    public void ShortcutsAndAutostartNeedAMissingTargetOrTheInstallFolder()
    {
        string location = Path.Combine(_apps, "Beispiel");
        string alive = Path.Combine(_root, "da.exe");
        File.WriteAllText(alive, "x");
        foreach (string name in new[] { "Beispiel.lnk", "Hilfe.lnk", "Lebt.lnk", "Fremd.lnk" }) File.WriteAllText(Path.Combine(_start, name), "x");
        _targets["Beispiel.lnk"] = Path.Combine(_root, "weg.exe");
        _targets["Hilfe.lnk"] = Path.Combine(location, "hilfe.exe");
        _targets["Lebt.lnk"] = alive;
        _targets["Fremd.lnk"] = Path.Combine(_apps, "Beispiel2", "fremd.exe");
        _autostart.Add(new("Beispiel", $"\"{alive}\"", true));
        _autostart.Add(new("Hilfsdienst", $"\"{Path.Combine(location, "dienst.exe")}\" /start", true));
        _autostart.Add(new("Beispiel Plus", $"\"{Path.Combine(_root, "weg.exe")}\"", true));
        _autostart.Add(new("PC-weit", $"\"{Path.Combine(location, "dienst.exe")}\"", false));
        var found = LeftoverScanner.Find(Program("Beispiel", "Muster", location), Environment());
        CollectionAssert.AreEquivalent(new[] { "Beispiel.lnk", "Hilfe.lnk" },
            found.Where(item => item.Kind == LeftoverKind.Shortcut).Select(item => Path.GetFileName(item.Location)).ToArray());
        CollectionAssert.AreEquivalent(new[] { "Hilfsdienst", "PC-weit" },
            found.Where(item => item.Kind == LeftoverKind.Autostart).Select(item => item.Location).ToArray());
        Assert.IsFalse(found.Single(item => item.Location == "PC-weit").CanRemove);
    }

    [TestMethod]
    public void RegisteredProgramsAreOnlyOrphanedWithoutFolderAndUninstaller()
    {
        string data = Folder("Beispiel");
        InstalledProgram program = Program("Beispiel", "Muster", Path.Combine(_apps, "Beispiel"), "Schluessel");
        _installed.Add(program);
        var orphaned = LeftoverScanner.Find(program, Environment());
        Assert.IsTrue(orphaned.All(item => item.CanRemove));
        CollectionAssert.AreEquivalent(new[] { data, "Schluessel" }, orphaned.Select(item => item.Location).ToArray());

        program.UninstallString = "MsiExec.exe /X{00000000-0000-0000-0000-000000000000}";
        Assert.IsTrue(LeftoverScanner.Find(program, Environment()).All(item => item.Block == LeftoverBlock.MayStillBeInstalled));

        InstalledProgram machine = Program("Beispiel", "Muster", Path.Combine(_apps, "Beispiel"), "Schluessel", perUser: false);
        _installed[0] = machine;
        Assert.AreEqual(LeftoverBlock.NeedsAdministrator,
            LeftoverScanner.Find(machine, Environment()).Single(item => item.Kind == LeftoverKind.UninstallEntry).Block);
    }

    [TestMethod]
    public void RemovalChecksAgainAndKeepsEverythingUnclear()
    {
        string folder = Folder("Beispiel");
        InstalledProgram program = Program("Beispiel", "Muster", Path.Combine(_apps, "Beispiel"), "Schluessel");
        _installed.Add(program);
        LeftoverEnvironment environment = Environment();
        var found = LeftoverScanner.Find(program, environment);
        var calls = new List<string>();
        var actions = new LeftoverActions(_ => false, (_, _) => true, path => { calls.Add(path); return true; },
            item => { calls.Add("Sicherung"); return true; }, item => { calls.Add(item.Location); return true; });

        var results = LeftoverRemover.Remove(program, found.ToList(), environment, actions);
        Assert.IsTrue(results.All(entry => entry.Result == LeftoverRemoval.Removed));
        CollectionAssert.AreEqual(new[] { folder, "Sicherung", "Schluessel" }, calls);

        LeftoverRemoval Single(LeftoverActions used, LeftoverKind kind) =>
            LeftoverRemover.Remove(program, found.Where(item => item.Kind == kind).ToList(), environment, used).Single().Result;
        Assert.AreEqual(LeftoverRemoval.InUse, Single(actions with { IsInUse = _ => true }, LeftoverKind.DataFolder));
        Assert.AreEqual(LeftoverRemoval.NotRecyclable, Single(actions with { CanRecycle = (_, _) => false }, LeftoverKind.DataFolder));
        calls.Clear();
        Assert.AreEqual(LeftoverRemoval.BackupFailed, Single(actions with { BackUpRegistry = _ => false }, LeftoverKind.UninstallEntry));
        // Inzwischen wurde ein gleichnamiges Programm installiert.
        _installed.Add(Program("Beispiel", "Muster", key: "neu"));
        Assert.AreEqual(LeftoverRemoval.Changed, Single(actions, LeftoverKind.DataFolder));
        Assert.AreEqual(0, calls.Count);
        Assert.IsTrue(Directory.Exists(folder));
    }

    [TestMethod]
    public void RegistryBackupUsesTheRegFileFormat()
    {
        Assert.AreEqual(@"""Pfad""=""\""C:\\Test\\a.exe\"" /x""", LeftoverRegistry.FormatValue("Pfad", RegistryValueKind.String, "\"C:\\Test\\a.exe\" /x"));
        Assert.AreEqual("@=dword:0000000a", LeftoverRegistry.FormatValue("", RegistryValueKind.DWord, 10));
        Assert.AreEqual("\"A\"=dword:ffffffff", LeftoverRegistry.FormatValue("A", RegistryValueKind.DWord, -1));
        Assert.AreEqual("\"A\"=hex(2):25,00,41,00,25,00,00,00", LeftoverRegistry.FormatValue("A", RegistryValueKind.ExpandString, "%A%"));
        Assert.AreEqual("\"A\"=hex(7):61,00,00,00,62,00,00,00,00,00", LeftoverRegistry.FormatValue("A", RegistryValueKind.MultiString, new[] { "a", "b" }));
        Assert.AreEqual("\"A\"=hex:02,00", LeftoverRegistry.FormatValue("A", RegistryValueKind.Binary, new byte[] { 2, 0 }));
        foreach (string name in new[] { "", " ", @"a\b", "a/b" }) Assert.IsFalse(LeftoverRegistry.IsPlainKeyName(name));
    }

    [TestMethod]
    public void RealShortcutsAreReadWithoutChangingThem()
    {
        string root = System.Environment.GetFolderPath(System.Environment.SpecialFolder.CommonPrograms);
        string[] links = Directory.GetFiles(root, "*.lnk", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true });
        if (links.Length == 0) Assert.Inconclusive("Keine Verknüpfungen vorhanden.");
        Assert.IsTrue(links.Take(30).Any(link => ShortcutReader.ReadTarget(link) is { } target && Path.IsPathFullyQualified(target)));
    }
}
