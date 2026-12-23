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
            string normalized = output.ToLowerInvariant();

            // Erfolge zuerst: Die Ausgabe enthält auch den Programmnamen. Bei
            // "Internet Download Manager" darf daraus kein Verbindungsfehler werden.
            if (exitCode == 0 && status == WingetUpdateStatus.Successful)
                return Localization.T("Updates.InstalledSuccessfully");

            if (status == WingetUpdateStatus.RestartRequired)
                return Localization.T("Updates.InstalledSuccessfullyWindowsRestartIs");

            if (status == WingetUpdateStatus.Cancelled || normalized.Contains("cancelled") ||
                normalized.Contains("canceled") || normalized.Contains("abgebrochen") || IsCancelledCode(exitCode))
                return Localization.T("Updates.InstallerWasCancelled");

            if (unchecked((uint)exitCode) is 0x8A150061 or 0x8A15010D)
                return Localization.T("Updates.ProgramIsAlreadyInstalled");

            if (normalized.Contains("0x80072") || normalized.Contains("internet") ||
                normalized.Contains("network") || normalized.Contains("netzwerk") ||
                normalized.Contains("name resolution"))
                return Localization.T("Updates.NoConnectionToDownloadServer");

            if (RequiresElevation(exitCode, output))
                return Localization.T("Updates.AdministratorPermissionIsRequired");

            if (normalized.Contains("hash") && (normalized.Contains("match") || normalized.Contains("stimm")))
                return Localization.T("Updates.DownloadedInstallerFailedItsSecurity");

            if (unchecked((uint)exitCode) == 0x80073D02 || normalized.Contains("0x80073d02"))
                return Localization.T("Updates.AppMustBeClosedBefore");

            if (normalized.Contains("no applicable installer") || normalized.Contains("kein zutreffendes installationsprogramm"))
                return Localization.T("Updates.NoCompatibleInstallerIsAvailable");

            // APPINSTALLER_CLI_ERROR_SHELLEXEC_INSTALL_FAILED: Der Download
            // kann bereits erfolgreich gewesen sein, Windows konnte den
            // Hersteller-Installer anschließend aber nicht starten.
            if (unchecked((uint)exitCode) == 0x8A150006 || normalized.Contains("0x8a150006") ||
                normalized.Contains("shellexecute failed") || normalized.Contains("running shellexecute failed"))
                return Localization.T("Updates.WindowsCouldNotStartInstaller");

            return Localization.F("Updates.InstallationFailedCode0x", unchecked((uint)exitCode));
        }
    }
}
