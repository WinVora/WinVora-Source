using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetCommonTexts() =>
            new Dictionary<string, (string De, string En)>
            {
                ["Common.CustomizeDashboard"] = ("Dashboard anpassen", "Customize dashboard"),
                ["Common.Delete"] = ("Löschen", "Delete"),
                ["Common.Security"] = ("Sicherheit", "Security"),
                ["Common.UpdateChannel"] = ("Updatekanal", "Update channel"),
                ["Common.NotificationAfterUpdates"] = ("Benachrichtigung nach Updates", "Notification after updates"),
                ["Common.RestartNotifications"] = ("Neustart-Benachrichtigungen", "Restart notifications"),
                ["Common.ProtectDownloads"] = ("Downloads besonders schützen", "Protect Downloads"),
                ["Common.ProtectRecycleBin"] = ("Papierkorb besonders schützen", "Protect Recycle Bin"),
                ["Common.ProtectBrowserData"] = ("Browserdaten besonders schützen", "Protect browser data"),
                ["Common.OfferLeftoverScanAfterUninstall"] = ("Nach Deinstallation nach Resten suchen", "Offer leftover scan after uninstall"),
                ["Common.FolderGrowthWarning"] = ("Warnung bei Ordnerwachstum", "Folder growth warning"),
                ["Common.PermanentlyIgnoredUpdates"] = ("Dauerhaft ignorierte Updates", "Permanently ignored updates"),
                ["Common.CopyTechnicalDetails"] = ("Technische Details kopieren", "Copy technical details"),
                ["Common.Copied"] = ("Kopiert", "Copied"),
                ["Common.NotAvailable"] = ("Nicht verfügbar", "Not available"),
                ["Common.RestartRequired"] = ("Neustart erforderlich", "Restart required"),
                ["Common.Failed"] = ("Fehlgeschlagen", "Failed"),
                ["Common.TechnicalDetailsCopied"] = ("Technische Details kopiert.", "Technical details copied."),
                ["Common.Installed"] = ("Installiert", "Installed"),
                ["Common.Select"] = ("{0} auswählen", "Select {0}"),
                ["Common.Unknown"] = ("Unbekannt", "Unknown"),
                ["Common.CheckAgain"] = ("Erneut prüfen", "Check again"),
                ["Common.Cancelled"] = ("Abgebrochen", "Cancelled"),
                ["Common.SuccessfulFailedUnchangedCancelledRestart"] = (
                    "Erfolgreich: {0} · Fehlgeschlagen: {1} · Unverändert: {2} · Abgebrochen: {3} · Neustart erforderlich: {4}",
                    "Successful: {0} · Failed: {1} · Unchanged: {2} · Cancelled: {3} · Restart required: {4}"),
                ["Common.WinVoraUpdatesCompleted"] = ("WinVora-Updates abgeschlossen", "WinVora updates completed"),
                ["Common.InstallSource"] = ("Installationsquelle: ", "Install source: "),
                ["Common.Publisher"] = ("Herausgeber: ", "Publisher: "),
                ["Common.DownloadSize"] = ("Downloadgröße: ", "Download size: "),
                ["Common.VersionChange"] = ("Versionsänderung: ", "Version change: "),
                ["Common.ChangeNotesWinGetDoesNot"] = (
                    "Änderungsinformationen: WinGet stellt für dieses Paket keine Versionshinweise bereit.",
                    "Change notes: WinGet does not provide release notes for this package."),
                ["Common.PackageID"] = ("Paket-ID: ", "Package ID: "),
            };
    }
}
