using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetSettingsTexts() =>
            new Dictionary<string, (string De, string En)>
            {
                ["Settings.ProgramUpdates"] = ("Programm-Updates", "Program Updates"),
                ["Settings.NoProgramsArePermanentlyIgnored"] = ("Es werden keine Programme dauerhaft ignoriert.", "No programs are permanently ignored."),
                ["Settings.AllowUpdates"] = ("Updates wieder erlauben", "Allow updates"),
                ["Settings.CustomizeWinVoraToSuitYou"] = ("WinVora nach deinen Wünschen anpassen", "Customize WinVora to suit you"),
                ["Settings.SearchSettings"] = ("Einstellungen durchsuchen...", "Search settings..."),
                ["Settings.SearchSettingsLabel"] = ("Einstellungen durchsuchen", "Search settings"),
                ["Settings.NoSettingsFound"] = ("Keine Einstellungen gefunden.", "No settings found."),
                ["Settings.ClearSearch"] = ("Suche leeren", "Clear search"),
                ["Settings.ChangesAreSavedAutomatically"] = ("Änderungen werden automatisch gespeichert.", "Changes are saved automatically."),
                ["Settings.Logs"] = ("Protokolle", "Logs"),
                ["Settings.Restore"] = ("Wiederherstellen", "Restore"),
                ["Settings.LatestSettingsBackup"] = ("Letzte Einstellungssicherung", "Latest settings backup"),
                ["Settings.CreateReport"] = ("Bericht erstellen", "Create report"),
                ["Settings.AnonymizedSupportReport"] = ("Anonymisierter Supportbericht", "Anonymized support report"),
                ["Settings.RestoreSectionDefaults"] = ("Bereich zurücksetzen", "Restore section defaults"),
                ["Settings.Reset"] = ("{0} zurücksetzen?", "Reset {0}?"),
                ["Settings.OnlySettingsInThisSection"] = (
                    "Nur die Einstellungen dieses Bereichs werden auf Standard gesetzt.",
                    "Only the settings in this section will be restored."),
                ["Settings.WasReset"] = ("{0} wurde zurückgesetzt.", "{0} was reset."),
                ["Settings.PreviewAnonymizedSupportReport"] = ("Vorschau des anonymisierten Supportberichts", "Preview anonymized support report"),
                ["Settings.Save"] = ("Speichern", "Save"),
                ["Settings.SupportReportExported"] = ("Supportbericht wurde exportiert.", "Support report exported."),
                ["Settings.RestoreSettingsBackup"] = ("Einstellungssicherung wiederherstellen?", "Restore settings backup?"),
                ["Settings.SettingsBackupRestored"] = ("Einstellungssicherung wurde wiederhergestellt.", "Settings backup restored."),
                ["Settings.StableReleases"] = ("Stabile Versionen", "Stable releases"),
                ["Settings.BetaReleases"] = ("Beta-Versionen", "Beta releases"),
                ["Settings.BetaReleasesMayContainUnfinished"] = (
                    "Beta-Versionen können unfertige Funktionen enthalten. Du kannst jederzeit wieder auf Stabil wechseln.",
                    "Beta releases may contain unfinished features. You can switch back to stable at any time."),
                ["Settings.VersionIsAvailableYouHave"] = ("Version {0} ist verfügbar (du hast {1}).", "Version {0} is available (you have {1})."),
                ["Settings.CurrentVersion"] = ("Aktuelle Version: {0}", "Current version: {0}"),
                ["Settings.OpenBetaCenter"] = ("Beta-Zentrale öffnen", "Open Beta Center"),
                ["Settings.ReportBetaProblem"] = ("Beta-Problem melden", "Report a beta problem"),
                ["Settings.ReturnToStableVersion"] = ("Zur stabilen Version zurückkehren", "Return to the stable version"),
                ["Settings.CheckingForUpdates"] = ("Suche nach Updates...", "Checking for updates..."),
                ["Settings.YouAlreadyHaveLatestVersion"] = ("Du hast bereits die neueste Version ({0}).", "You already have the latest version ({0})."),
                ["Settings.UpdateAvailable"] = ("Update verfügbar", "Update available"),
                ["Settings.VersionIsAvailableYouHaveWinVora"] = (
                    "Version {0} ist verfügbar (du hast {1}). WinVora wird geschlossen und automatisch aktualisiert. Jetzt aktualisieren?",
                    "Version {0} is available (you have {1}). WinVora will close and update automatically. Update now?"),
                ["Settings.UpdateNowButton"] = ("Jetzt aktualisieren", "Update now"),
                ["Settings.UpdateIsAvailableButWas"] = ("Update auf {0} verfügbar, aber nicht installiert.", "Update {0} is available but was not installed."),
                ["Settings.SettingsBackupFailedBetaUpdate"] = (
                    "Die Einstellungssicherung ist fehlgeschlagen. Das Beta-Update wurde nicht gestartet.",
                    "The settings backup failed. The beta update was not started."),
                ["Settings.DownloadingVersion"] = ("Lade Version {0} herunter...", "Downloading version {0}..."),
                ["Settings.DownloadingVersionMB"] = ("Lade Version {0} herunter... ({1:0.0} / {2:0.0} MB)", "Downloading version {0}... ({1:0.0} / {2:0.0} MB)"),
                ["Settings.DownloadingVersionWithoutTotal"] = ("Lade Version {0} herunter... ({1:0.0} MB)", "Downloading version {0}... ({1:0.0} MB)"),
                ["Settings.FindingLatestStableVersion"] = ("Suche die neueste stabile Version...", "Finding the latest stable version..."),
                ["Settings.ReturnToStable"] = ("Zur stabilen Version zurückkehren?", "Return to Stable?"),
                ["Settings.CurrentBetaAvailableStableVersion"] = (
                    "Aktuelle Beta: {0}\nVerfügbare Stable-Version: {1}\n\nReine Beta-Einstellungen können von der stabilen Version ignoriert oder zurückgesetzt werden. WinVora erstellt vorher automatisch eine Einstellungssicherung.",
                    "Current beta: {0}\nAvailable stable version: {1}\n\nBeta-only settings may be ignored or reset by the stable version. WinVora creates an automatic settings backup before continuing."),
                ["Settings.InstallStable"] = ("Stable installieren", "Install Stable"),
                ["Settings.DownloadingStableVersion"] = ("Lade stabile Version {0} herunter...", "Downloading stable version {0}..."),
            };
    }
}
