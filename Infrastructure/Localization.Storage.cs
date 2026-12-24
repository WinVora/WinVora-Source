using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetStorageTexts() =>
            new Dictionary<string, (string De, string En)>
            {
                ["Storage.Never"] = ("noch nie", "never"),
                ["Storage.JustNow"] = ("gerade eben", "just now"),
                ["Storage.MinuteAgo"] = ("vor {0} Minute", "{0} minute ago"),
                ["Storage.HourAgo"] = ("vor {0} Stunde", "{0} hour ago"),
                ["Storage.DayAgo"] = ("vor {0} Tag", "{0} day ago"),
                ["Storage.AnalyzingStorage"] = ("Speicher wird analysiert...", "Analyzing storage..."),
                ["Storage.LastCleaned"] = ("Zuletzt bereinigt: {0}", "Last cleaned: {0}"),
                ["Storage.PotentialStorageGain"] = ("Ohne Bedenken freizugeben", "Safe to free up"),
                ["Storage.CleanupWasCancelled"] = ("Die Bereinigung wurde abgebrochen.", "The cleanup was cancelled."),
                ["Storage.CleanupEndedUnexpectedlyWinVoraHas"] = (
                    "Die Bereinigung wurde unerwartet beendet. WinVora hat die Steuerung zurückgesetzt.",
                    "Cleanup ended unexpectedly. WinVora has reset the cleanup controls."),
                ["Storage.NoCategoriesSelected"] = ("Keine Bereiche ausgewählt.", "No categories selected."),
                ["Storage.DeleteSelectedCategories"] = ("Ausgewählte Bereiche löschen?", "Delete selected categories?"),
                ["Storage.CategoryCategoriesWillBeCleaned"] = ("Folgendes wird bereinigt ({0}): {1}. Das kann nicht rückgängig gemacht werden. Fortfahren?", "The following will be cleaned ({0}): {1}. This cannot be undone. Continue?"),
                ["Storage.Deleting"] = ("Lösche {0} ({1}/{2})...", "Deleting {0} ({1}/{2})..."),
                ["Storage.DeletingAdministratorCategoryCategoriesApproval"] = ("Lösche geschützte Bereiche ({0}). Windows fragt nach Administratorrechten.", "Deleting protected areas ({0}). Windows will ask for administrator rights."),
                ["Storage.CleanedArea"] = ("{0} Bereiche bereinigt ({1})", "Cleaned {0} areas ({1})"),
                ["Storage.CleanupFailed"] = ("Bereinigung fehlgeschlagen", "Cleanup failed"),
                ["Storage.AdministratorRightsRequired"] = ("  •  Administratorrechte erforderlich", "  •  Administrator rights required"),
                ["Storage.And"] = (" und ", " and "),
                ["Storage.NoteIsCurrentlyRunningSome"] = (
                    "\n\nHinweis: {0} läuft gerade - einige Cache-Dateien sind dadurch in Benutzung und werden übersprungen. Für eine vollständige Bereinigung den Browser vorher schließen.",
                    "\n\nNote: {0} is currently running - some cache files are in use and will be skipped. Close the browser first for a complete cleanup."),
                ["Storage.WindowsRollbackFilesWillBe"] = (
                    "Windows-Rollback-Dateien werden endgültig entfernt; die Rückkehr zur vorherigen Windows-Version ist danach möglicherweise nicht mehr möglich",
                    "Windows rollback files will be permanently removed; returning to the previous Windows version may no longer be possible"),
                ["Storage.RecycleBinFilesWillBe"] = ("Dateien im Papierkorb werden endgültig gelöscht", "Recycle Bin files will be permanently deleted"),
                ["Storage.BrowserDataMayAffectSign"] = (
                    "Browserdaten können Anmeldungen oder Offline-Inhalte beeinflussen",
                    "Browser data may affect sign-ins or offline content"),
                ["Storage.ProtectedCleanup"] = ("\n\nBesonders geschützt: ", "\n\nProtected cleanup: "),
                ["Storage.UserTemp"] = ("Benutzer Temp", "User Temp"),
                ["Storage.TemporaryFilesOfCurrentUser"] = ("Temporäre Dateien des aktuellen Benutzerkontos", "Temporary files of the current user account"),
                ["Storage.TemporarySystemFilesFromWindows"] = ("Temporäre Systemdateien von Windows", "Temporary system files from Windows"),
                ["Storage.CachedStartupDataForFaster"] = (
                    "Zwischengespeicherte Startdaten für schnelleren Programmstart",
                    "Cached startup data for faster program launches"),
                ["Storage.RecycleBin"] = ("Papierkorb", "Recycle Bin"),
                ["Storage.PermanentlyRemoveDeletedFilesFrom"] = (
                    "Endgültig gelöschte Dateien aus dem Papierkorb entfernen",
                    "Permanently remove deleted files from the Recycle Bin"),
                ["Storage.CachedGraphicsShaders"] = ("Zwischengespeicherte Grafik-Shader", "Cached graphics shaders"),
                ["Storage.DownloadedUpdateFilesIncludingOld"] = (
                    "Heruntergeladene Update-Dateien (inkl. alter, nicht mehr benötigter Downloads)",
                    "Downloaded update files (including old, no longer needed downloads)"),
                ["Storage.DeliveryOptimizationFiles"] = ("Delivery Optimization Dateien", "Delivery Optimization Files"),
                ["Storage.CachedUpdateChunksForPeer"] = ("Zwischengespeicherte Update-Teile für die Peer-Verteilung", "Cached update chunks for peer distribution"),
                ["Storage.CrashReportsSentToMicrosoft"] = (
                    "Absturzberichte, die an Microsoft gesendet oder lokal gespeichert wurden",
                    "Crash reports sent to Microsoft or stored locally"),
                ["Storage.MiniDumpFiles"] = ("MiniDump Dateien", "MiniDump Files"),
                ["Storage.SmallCrashMemoryDumpsFrom"] = (
                    "Kleine Absturz-Speicherabbilder von Systemabstürzen (Bluescreens)",
                    "Small crash memory dumps from system crashes (blue screens)"),
                ["Storage.FullCrashMemoryDumpsFrom"] = ("Vollständige Absturz-Speicherabbilder von Anwendungen", "Full crash memory dumps from applications"),
                ["Storage.CachedThumbnailPreviewsFromExplorer"] = (
                    "Zwischengespeicherte Miniaturansichten des Explorers",
                    "Cached thumbnail previews from Explorer"),
                ["Storage.CacheFromChromeAndEdge"] = ("Zwischenspeicher von Chrome, Edge, Brave und Firefox in allen Profilen. Anmeldungen bleiben erhalten.", "Cache of Chrome, Edge, Brave and Firefox in all profiles. Sign-ins are kept."),
                ["Storage.GeneralWindowsLogFiles"] = ("Allgemeine Windows-Protokolldateien", "General Windows log files"),
                ["Storage.LogsFromWindowsSetupAnd"] = ("Protokolle von Windows-Setup und Feature-Updates", "Logs from Windows Setup and feature updates"),
                ["Storage.DefenderTemporaryFiles"] = ("Defender temporäre Dateien", "Defender Temporary Files"),
                ["Storage.TemporarySupportAndLogFiles"] = (
                    "Temporäre Support- und Protokolldateien von Windows Defender",
                    "Temporary support and log files from Windows Defender"),
                ["Storage.CachedWebContentFromInternet"] = (
                    "Zwischengespeicherte Webinhalte des Internet Explorer / WebView",
                    "Cached web content from Internet Explorer / WebView"),
                ["Storage.ResetsMicrosoftStoreCache"] = ("Setzt den Zwischenspeicher des Microsoft Store zurück", "Resets the Microsoft Store cache"),
                ["Storage.CachedDNSResolutions"] = ("Zwischengespeicherte DNS-Auflösungen", "Cached DNS resolutions"),
                ["Storage.LogsFromPreviousWindowsFeature"] = ("Protokolle eines vorherigen Windows-Feature-Updates", "Logs from a previous Windows feature update"),
                ["Storage.NoLongerNeededInstallationFiles"] = ("Nicht mehr benötigte Installationsdateien", "No Longer Needed Installation Files"),
                ["Storage.OldWindowsInstallationAfterUpgrade"] = (
                    "Alte Windows-Installation nach einem Upgrade (Windows.old) - benötigt Admin-Rechte, ggf. nicht vollständig löschbar",
                    "Old Windows installation after an upgrade (Windows.old) - requires admin rights, may not be fully deletable"),
                ["Storage.Delete"] = ("{0} löschen · {1}", "Delete {0} · {1}"),
            };
    }
}
