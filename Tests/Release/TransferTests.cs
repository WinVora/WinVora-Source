using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinVora.Tests;

[TestClass]
public class TransferTests
{
    private static PcTransferData Parse(string json) => PcTransferFile.Parse(Encoding.UTF8.GetBytes(json));

    private static string FileWith(string programs, string extra = "") =>
        "{\"format\":\"winvora-pc-transfer\",\"version\":1,\"programs\":[" + programs + "]" + extra + "}";

    [TestMethod]
    public void TransferFileRoundTripKeepsProgramsAndSettings()
    {
        var settings = new AppSettings { ColorScheme = "Light", Language = "en" };
        var data = new PcTransferData(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc),
            new[] { new TransferProgram("Git.Git", "Git", "winget"), new TransferProgram("9NBLGGH4NNS1", "Ein Störer <b>", "msstore") },
            new[] { new ManualProgram("Altes Programm", "1.0", "Firma") }, PcTransferFile.ExportSettings(settings));
        PcTransferData read = Parse(PcTransferFile.Write(data));
        CollectionAssert.AreEqual(data.Programs.ToList(), read.Programs.ToList());
        CollectionAssert.AreEqual(data.ManualPrograms.ToList(), read.ManualPrograms.ToList());
        Assert.AreEqual(data.CreatedUtc, read.CreatedUtc);
        var target = new AppSettings();
        PcTransferFile.ApplySettings(target, read.Settings!);
        Assert.AreEqual("Light", target.ColorScheme);
        Assert.AreEqual("en", target.Language);
    }

    [TestMethod]
    public void OnlySafePackageIdsAndKnownSourcesAreAccepted()
    {
        Assert.IsTrue(PcTransferFile.IsValidPackage("Notepad++.Notepad++", "winget"));
        Assert.IsTrue(PcTransferFile.IsValidPackage("vadimgrn.usbip-win2", "winget"));
        foreach (string id in new[] { "--help", "-x.y", "Git", "Git.Git --force", "Git.Git\n", "..\\evil.exe", "a.b&calc", "\"a.b", "a..b", "" })
            Assert.IsFalse(PcTransferFile.IsValidPackage(id, "winget"), id);
        Assert.IsFalse(PcTransferFile.IsValidPackage("Git.Git", "evil"));
        Assert.IsFalse(PcTransferFile.IsValidPackage("Git.Git", "msstore"));
        Assert.IsFalse(PcTransferFile.IsValidPackage("Git.Git", null));
    }

    [TestMethod]
    public void InvalidAndDuplicateProgramsAreSkipped()
    {
        PcTransferData data = Parse(FileWith(
            "{\"id\":\"Git.Git\",\"name\":\"Git\\u202e\\u0007\",\"source\":\"winget\"},{\"id\":\"git.git\",\"source\":\"winget\"}," +
            "{\"id\":\"Foo.Bar\",\"source\":\"http://evil\"},{\"id\":5,\"source\":\"winget\"},7"));
        Assert.AreEqual(new TransferProgram("Git.Git", "Git", "winget"), data.Programs.Single());
        Assert.AreEqual(3, data.RejectedPrograms);
    }

    [TestMethod]
    public void ForeignOrBrokenFilesAreRejected()
    {
        foreach (string json in new[]
                 {
                     "", "[]", "{}", "{\"format\":\"winvora-pc-transfer\",\"version\":2}", "{\"format\":\"x\",\"version\":1}",
                     "{\"format\":\"winvora-pc-transfer\",\"version\":\"1\"}", "{\"format\":\"winvora-pc-transfer\",\"version\":1,\"programs\":{}}",
                     FileWith("", ",\"settings\":[]"), FileWith("", ",\"settings\":{\"GlassIntensity\":\"viel\"}"),
                     FileWith(string.Join(",", Enumerable.Repeat("{}", 2001))), new string('[', 50)
                 })
            Assert.ThrowsException<InvalidDataException>(() => Parse(json), json.Length > 90 ? json[..90] : json);
    }

    [TestMethod]
    public void OversizedFileIsRejected()
    {
        string path = Path.Combine(Path.GetTempPath(), $"WinVoraTests-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllBytes(path, new byte[PcTransferFile.MaxFileBytes + 1]);
            Assert.ThrowsException<InvalidDataException>(() => PcTransferFile.Load(path));
            File.WriteAllText(path, FileWith("{\"id\":\"Git.Git\",\"source\":\"winget\"}"), new UTF8Encoding(true));
            Assert.AreEqual(1, PcTransferFile.Load(path).Programs.Count);
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public void SettingsFromFileCannotTouchProtectedValues()
    {
        PcTransferData data = Parse(FileWith("", ",\"settings\":{\"ColorScheme\":\"Dark\",\"AutoStartWithWindows\":true,\"AutomationEnabled\":true," +
            "\"ShowDeleteConfirmations\":false,\"UpdateChannel\":\"Beta\",\"ElevatedUpdateIds\":[\"x.y\"],\"WatchedFolders\":[\"C:\\\\\"]," +
            "\"HiddenDashboardCards\":[\"Cpu\",\"Unbekannt\"],\"LiveUpdateIntervalSeconds\":999}"));
        var target = new AppSettings { WindowWidth = 1000 };
        PcTransferFile.ApplySettings(target, data.Settings!);
        Assert.AreEqual("Dark", target.ColorScheme);
        Assert.IsFalse(target.AutoStartWithWindows || target.AutomationEnabled);
        Assert.IsTrue(target.ShowDeleteConfirmations);
        Assert.AreEqual("Stable", target.UpdateChannel);
        Assert.AreEqual(0, target.ElevatedUpdateIds.Count + target.WatchedFolders.Count);
        Assert.AreEqual("Cpu", target.HiddenDashboardCards.Single());
        Assert.AreEqual(2, target.LiveUpdateIntervalSeconds);
        Assert.AreEqual(1000, target.WindowWidth);
    }

    [TestMethod]
    public void NoTransferableSettingContainsPathsOrAutomation()
    {
        foreach (string name in PcTransferFile.TransferableSettings)
            Assert.IsFalse(name.Contains("Window", StringComparison.Ordinal) || name.Contains("Folder", StringComparison.Ordinal) ||
                           name.StartsWith("Auto", StringComparison.Ordinal), name);
    }

    [TestMethod]
    public void WingetOutputIsCombinedWithInstalledPrograms()
    {
        const string export = "{\"Sources\":[{\"Packages\":[{\"PackageIdentifier\":\"Git.Git\"},{\"PackageIdentifier\":\"A.B\"}],\"SourceDetails\":{\"Name\":\"winget\"}}," +
                              "{\"Packages\":[{\"PackageIdentifier\":\"X.Y\"}],\"SourceDetails\":{\"Name\":\"firma\"}}]}";
        const string list = "Name           ID           Version  Verfügbar Quelle\r\n--------------\r\n" +
                            "Git für alle   Git.Git      2.1      2.2.0     winget\r\nAltes Tool     ARP\\Altes    1.0                \r\n";
        var packages = PcTransferService.ParseWingetExport(export);
        Assert.AreEqual(2, packages.Count);
        PcTransferData data = PcTransferService.Combine(packages, list, new[]
        {
            new InstalledProgram { DisplayName = "Git für alle" }, new InstalledProgram { DisplayName = "Altes Tool", Version = "1.0" },
            new InstalledProgram { DisplayName = "Altes Tool" }
        }, DateTime.UtcNow);
        Assert.AreEqual("Git für alle", data.Programs.Single(program => program.Id == "Git.Git").Name);
        Assert.AreEqual("A.B", data.Programs.Single(program => program.Id == "A.B").Name);
        Assert.AreEqual("Altes Tool", data.ManualPrograms.Single().Name);
    }

    [TestMethod]
    public void NamesAreFoundIndependentOfColumns()
    {
        var names = PcTransferService.FindNames(
            "Foo.Bar Foo.Bar v1.2.3 winget\nBar 2.0 X.Bar 1.0.0.1 1.0.0.2 winget\nStore App 9NBLGGH4NNS1 1.0 msstore\nLokal ARP\\X 1.0\n7-Zip 7zip.7zip 24.09 winget\nAnderes Q.R 1.0 winget\n",
            new[] { "Foo.Bar", "X.Bar", "9NBLGGH4NNS1", "7zip.7zip", "Fehlt.Hier" });
        Assert.AreEqual("Foo.Bar", names["Foo.Bar"]);
        Assert.AreEqual("Bar 2.0", names["X.Bar"]);
        Assert.AreEqual("Store App", names["9NBLGGH4NNS1"]);
        Assert.AreEqual("7-Zip", names["7zip.7zip"]);
        Assert.AreEqual(4, names.Count);
    }

    [TestMethod]
    public void InstallCommandUsesFixedSourceAndNeverUpgrades()
    {
        CollectionAssert.AreEqual(new[] { "upgrade", "--id", "Git.Git", "--exact", "--interactive", "--accept-package-agreements", "--accept-source-agreements" },
            WingetUpdateService.BuildArguments("Git.Git", null, force: false).ToArray());
        var install = WingetUpdateService.BuildArguments("Git.Git", "winget", force: false).ToArray();
        Assert.AreEqual("install", install[0]);
        Assert.AreEqual("winget", install[Array.IndexOf(install, "--source") + 1]);
        CollectionAssert.Contains(install, "--no-upgrade");
    }

    [TestMethod]
    public void ReportEncodesEveryValueAndContainsNoScript()
    {
        string html = PcReportBuilder.Build("T<itel>", "\"Einleitung\" & mehr", new[]
        {
            new PcReportSection("<h2>", new[] { ("<script>alert(1)</script>", "<img src=x onerror=1>\nZeile 2") }),
            new PcReportSection("Leer", Array.Empty<(string, string)>())
        }, "de\"><script>");
        Assert.IsFalse(html.Contains("<script", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(html.Contains("<img", StringComparison.OrdinalIgnoreCase));
        StringAssert.Contains(html, "&lt;img src=x onerror=1&gt;<br>Zeile 2");
        StringAssert.Contains(html, "default-src 'none'");
        Assert.IsFalse(html.Contains("Leer"));
    }

    [TestMethod]
    public void ReportHidesNamesButKeepsOtherText()
    {
        var sections = PcReportBuilder.Redact(new[]
        {
            new PcReportSection("Autostart", new[] { ("Tool von MAX", @"D:\Users\Max Muster\app.exe fehlt auf BUERO-PC. Maximal 5 Programme, Version 6.7.6.0") })
        }, new[] { "max", "Buero-PC", "", "ab" }, "…");
        var (label, value) = sections[0].Rows[0];
        Assert.AreEqual("Tool von …", label);
        Assert.AreEqual(@"D:\Users\…\app.exe fehlt auf …. Maximal 5 Programme, Version 6.7.6.0", value);
    }
}
