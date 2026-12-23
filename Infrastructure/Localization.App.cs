using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetAppTexts() =>
            new Dictionary<string, (string De, string En)>
            {
                ["App.ChangeUpdateChannelInSettings"] = ("Updatekanal in den Einstellungen ändern", "Change the update channel in Settings"),
                ["App.SelectOrDeselectAllVisible"] = ("Alle sichtbaren Updates aus- oder abwählen", "Select or deselect all visible updates"),
                ["App.SelectAllCleanupCategories"] = ("Alle Bereinigungskategorien auswählen", "Select all cleanup categories"),
                ["App.DeleteSelectedFiles"] = ("Ausgewählte Dateien löschen", "Delete selected files"),
                ["App.CurrentCPUUsageInPercent"] = ("Aktuelle CPU-Auslastung in Prozent", "Current CPU usage in percent"),
                ["App.CurrentRAMUsageUsedTotal"] = ("Aktuelle RAM-Auslastung, genutzt / gesamt", "Current RAM usage, used / total"),
                ["App.CurrentGPUUsageIfSupported"] = (
                    "Aktuelle GPU-Auslastung, falls von der Hardware unterstützt",
                    "Current GPU usage, if supported by the hardware"),
                ["App.StatusOfWindowsDefenderAnd"] = ("Status von Windows Defender und Firewall", "Status of Windows Defender and Firewall"),
                ["App.OpenProgramUpdates"] = ("Programm-Updates öffnen", "Open program updates"),
                ["App.OpenFileCleanup"] = ("Dateibereinigung öffnen", "Open file cleanup"),
                ["App.OpenInstalledPrograms"] = ("Installierte Programme öffnen", "Open installed programs"),
                ["App.Customize"] = ("Anpassen", "Customize"),
                ["App.Undo"] = ("Rückgängig", "Undo"),
                ["App.History"] = ("Verlauf", "History"),
                ["App.Changes"] = ("Veränderungen", "Changes"),
                ["App.RefreshUpdates"] = ("Updates aktualisieren", "Refresh updates"),
                ["App.AnalyzeStorageAgain"] = ("Speicher erneut analysieren", "Analyze storage again"),
                ["App.RefreshProgramList"] = ("Programmliste aktualisieren", "Refresh program list"),
                ["App.RefreshSystemInformation"] = ("Systeminformationen aktualisieren", "Refresh system information"),
                ["App.SearchUpdates"] = ("Verfügbare Updates durchsuchen", "Search available updates"),
                ["App.ToggleVisibleUpdates"] = ("Sichtbare Updates auswählen oder abwählen", "Select or clear visible updates"),
                ["App.InstallSelectedUpdates"] = ("Ausgewählte Updates installieren", "Install selected updates"),
                ["App.CancelRunningUpdate"] = ("Laufenden Updatevorgang abbrechen", "Cancel the running update"),
                ["App.SearchPrograms"] = ("Installierte Programme durchsuchen", "Search installed programs"),
                ["App.ExportProgramList"] = ("Liste aller installierten Programme exportieren", "Export the list of all installed programs"),
                ["App.ClearUpdateSearch"] = ("Update-Suche leeren", "Clear update search"),
                ["App.ClearProgramSearch"] = ("Programmsuche leeren", "Clear program search"),
                ["App.PreparingInterface"] = ("Oberfläche wird vorbereitet...", "Preparing interface..."),
                ["App.Step1Of2"] = ("Schritt 1 von 2", "Step 1 of 2"),
                ["App.InterfaceReady"] = ("Oberfläche bereit", "Interface ready"),
                ["App.Step2Of2"] = ("Schritt 2 von 2", "Step 2 of 2"),
            };
    }
}
