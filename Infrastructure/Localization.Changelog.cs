using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetChangelogTexts() =>
            new Dictionary<string, (string De, string En)>
            {
                ["Changelog.BugFixes"] = ("Bugfixes", "Bug fixes"),
                ["Changelog.Safety"] = ("Sicherheit", "Safety"),
                ["Changelog.Interface"] = ("Oberfläche", "Interface"),
                ["Changelog.Improvements"] = ("Verbesserungen", "Improvements"),
                ["Changelog.WhatNewInWinVora"] = ("Das ist neu in WinVora", "What's new in WinVora"),
                ["Changelog.ViewOlderReleasesOnGitHub"] = ("Ältere Versionen auf GitHub ansehen", "View older releases on GitHub"),
                ["Changelog.Current"] = ("Aktuell", "Current"),
                ["Changelog.AdditionalTechnicalAndQualityImprovements"] = (
                    "{0} weitere technische und qualitative Verbesserungen",
                    "{0} additional technical and quality improvements"),
            };
    }
}
