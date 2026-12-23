using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetCommandsTexts() =>
            new Dictionary<string, (string De, string En)>
            {
                ["Commands.OpenSettings"] = ("Einstellungen öffnen", "Open settings"),
                ["Commands.SearchForProgramUpdatesAgain"] = ("Programm-Updates neu suchen", "Search for program updates again"),
                ["Commands.CtrlR"] = ("Strg+R", "Ctrl+R"),
                ["Commands.FindDuplicateFiles"] = ("Doppelte Dateien suchen", "Find duplicate files"),
                ["Commands.OpenDiskUsage"] = ("Speicherplatz-Übersicht öffnen", "Open disk usage"),
                ["Commands.OpenNetworkCheck"] = ("Netzwerk-Check öffnen", "Open network check"),
                ["Commands.ViewIntroduction"] = ("Einführung ansehen", "View introduction"),
                ["Commands.CreateRestorePoint"] = ("Wiederherstellungspunkt erstellen", "Create restore point"),
                ["Commands.CheckWinVoraStatus"] = ("WinVora-Status prüfen", "Check WinVora status"),
                ["Commands.CreateDiagnosticReport"] = ("Diagnosebericht erstellen", "Create diagnostic report"),
                ["Commands.CreatePCReport"] = ("PC-Bericht erstellen", "Create PC report"),
                ["Commands.ViewWeeklyReport"] = ("Wochenbericht ansehen", "View weekly report"),
                ["Commands.PCTransferCreateTransferFile"] = ("PC-Umzug: Umzugsdatei erstellen", "PC transfer: create transfer file"),
                ["Commands.PCTransferOpenTransferFile"] = ("PC-Umzug: Umzugsdatei öffnen", "PC transfer: open transfer file"),
                ["Commands.ExportProgramList"] = ("Programmliste exportieren", "Export program list"),
                ["Commands.ViewChangelog"] = ("Changelog anzeigen", "View changelog"),
                ["Commands.Contact"] = ("Kontakt", "Contact"),
                ["Commands.SupportWinVoraOnKoFi"] = ("WinVora auf Ko-fi unterstützen", "Support WinVora on Ko-fi"),
            };
    }
}
