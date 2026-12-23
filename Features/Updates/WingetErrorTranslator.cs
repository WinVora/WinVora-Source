using System;

namespace WinVora
{
    internal static class WingetErrorTranslator
    {
        public static bool RequiresElevation(int exitCode, string output)
        {
            string normalized = output.ToLowerInvariant();
            uint code = unchecked((uint)exitCode);
            return code is 0x80070005 or 0x80073D28 ||
                   normalized.Contains("access denied") ||
                   normalized.Contains("zugriff verweigert") ||
                   normalized.Contains("administrator privileges") ||
                   normalized.Contains("administratorrechte");
        }

        // 3010/1641 stammen vom Windows Installer. WinGet meldet dieselben Fälle
        // mit eigenen Codes (Neustart zum Abschließen nötig bzw. eingeleitet).
        public static bool IsRestartRequiredCode(int exitCode) =>
            exitCode is 3010 or 1641 || unchecked((uint)exitCode) is 0x8A150109 or 0x8A15010B;

        // 1602 = Windows Installer, 0x8A15010C = WinGet: vom Benutzer abgebrochen.
        public static bool IsCancelledCode(int exitCode) =>
            exitCode == 1602 || unchecked((uint)exitCode) == 0x8A15010C;

        public static WingetUpdateStatus GetStatus(int exitCode, bool restartRequired) =>
            restartRequired || IsRestartRequiredCode(exitCode)
                ? WingetUpdateStatus.RestartRequired
                : exitCode == 0
                    ? WingetUpdateStatus.Successful
                    : IsCancelledCode(exitCode)
                        ? WingetUpdateStatus.Cancelled
                        : WingetUpdateStatus.Failed;

        public static bool ContainsRestartRequired(string output) =>
            output.Contains("restart required", StringComparison.OrdinalIgnoreCase) ||
            output.Contains("reboot required", StringComparison.OrdinalIgnoreCase) ||
            output.Contains("neustart erforderlich", StringComparison.OrdinalIgnoreCase) ||
            output.Contains("restart is needed", StringComparison.OrdinalIgnoreCase);

        public static string GetFriendlyMessage(int exitCode, string output, WingetUpdateStatus status)
        {
            bool en = Localization.CurrentLanguage == "en";
            string normalized = output.ToLowerInvariant();

            // Erfolge zuerst: Die Ausgabe enthält auch den Programmnamen. Bei
            // "Internet Download Manager" darf daraus kein Verbindungsfehler werden.
            if (exitCode == 0 && status == WingetUpdateStatus.Successful)
                return en ? "Installed successfully." : "Erfolgreich installiert.";

            if (status == WingetUpdateStatus.RestartRequired)
                return en ? "Installed successfully. A Windows restart is required." : "Erfolgreich installiert. Ein Windows-Neustart ist erforderlich.";

            if (status == WingetUpdateStatus.Cancelled || normalized.Contains("cancelled") ||
                normalized.Contains("canceled") || normalized.Contains("abgebrochen") || IsCancelledCode(exitCode))
                return en ? "The installer was cancelled." : "Der Installer wurde abgebrochen.";

            if (unchecked((uint)exitCode) is 0x8A150061 or 0x8A15010D)
                return en ? "The program is already installed." : "Das Programm ist bereits installiert.";

            if (normalized.Contains("0x80072") || normalized.Contains("internet") ||
                normalized.Contains("network") || normalized.Contains("netzwerk") ||
                normalized.Contains("name resolution"))
                return en ? "No connection to the download server. Check your internet connection." : "Keine Verbindung zum Downloadserver. Prüfe deine Internetverbindung.";

            if (RequiresElevation(exitCode, output))
                return en ? "Administrator permission is required." : "Für dieses Update werden Administratorrechte benötigt.";

            if (normalized.Contains("hash") && (normalized.Contains("match") || normalized.Contains("stimm")))
                return en ? "The downloaded installer failed its security check." : "Der heruntergeladene Installer hat die Sicherheitsprüfung nicht bestanden.";

            if (unchecked((uint)exitCode) == 0x80073D02 || normalized.Contains("0x80073d02"))
                return en
                    ? "The app must be closed before it can be updated."
                    : "Die App muss vor dem Update geschlossen werden.";

            if (normalized.Contains("no applicable installer") || normalized.Contains("kein zutreffendes installationsprogramm"))
                return en ? "No compatible installer is available for this PC." : "Für diesen PC ist kein passender Installer verfügbar.";

            // APPINSTALLER_CLI_ERROR_SHELLEXEC_INSTALL_FAILED: Der Download
            // kann bereits erfolgreich gewesen sein, Windows konnte den
            // Hersteller-Installer anschließend aber nicht starten.
            if (unchecked((uint)exitCode) == 0x8A150006 || normalized.Contains("0x8a150006") ||
                normalized.Contains("shellexecute failed") || normalized.Contains("running shellexecute failed"))
                return en
                    ? "Windows could not start the installer. Close the affected app, try again and approve an administrator prompt if one appears."
                    : "Windows konnte den Installer nicht starten. Schließe das betroffene Programm, versuche es erneut und bestätige eine mögliche Administratorabfrage.";

            return en
                ? $"The installation failed (code 0x{unchecked((uint)exitCode):X8})."
                : $"Die Installation ist fehlgeschlagen (Code 0x{unchecked((uint)exitCode):X8}).";
        }
    }
}
