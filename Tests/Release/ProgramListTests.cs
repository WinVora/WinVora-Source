using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinVora.Tests;

[TestClass]
public sealed class ProgramListTests
{
    private static InstalledProgram Program(string location = @"C:\Tools\Demo", string size = "5 MB") => new()
    {
        DisplayName = "Demo", Publisher = "Firma", InstallLocation = location, SizeDisplay = size, UninstallString = "u.exe"
    };

    [TestMethod]
    public void UnchangedProgramKeepsItsKey()
    {
        var first = ProgramListRows.Create(new List<InstalledProgram> { Program() }, _ => true).Single();
        var second = ProgramListRows.Create(new List<InstalledProgram> { Program() }, _ => true).Single();
        Assert.AreEqual(first.Key, second.Key);
        Assert.IsFalse(first.InstallFolderMissing);
    }

    [TestMethod]
    public void ChangedDetailsOrMissingFolderCreateANewCard()
    {
        string key = ProgramListRows.Create(new List<InstalledProgram> { Program() }, _ => true).Single().Key;
        Assert.AreNotEqual(key, ProgramListRows.Create(new List<InstalledProgram> { Program(size: "6 MB") }, _ => true).Single().Key);
        var missing = ProgramListRows.Create(new List<InstalledProgram> { Program() }, _ => false).Single();
        Assert.IsTrue(missing.InstallFolderMissing);
        Assert.AreNotEqual(key, missing.Key);
    }

    [TestMethod]
    public void UnusableInstallLocationDoesNotStopTheList()
    {
        var rows = ProgramListRows.Create(new List<InstalledProgram> { Program(""), Program("relativ"), Program() }, _ => throw new IOException());
        Assert.AreEqual(3, rows.Count);
        Assert.IsTrue(rows.All(row => !row.InstallFolderMissing));
    }

    [TestMethod]
    public void TranslationsUseTheSamePlaceholders()
    {
        static string Placeholders(string text) => string.Join(',',
            Regex.Matches(text, @"(?<!\{)\{(\d+)").Select(match => match.Groups[1].Value).Distinct().Order());
        foreach (var (key, (de, en)) in Localization.All)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(de) || string.IsNullOrWhiteSpace(en), key);
            // Bekommt je Sprache eine eigene Liste.
            if (key is "Automation.Automation" or "Care.Activity") continue;
            Assert.AreEqual(Placeholders(de), Placeholders(en), key);
        }
    }
}
