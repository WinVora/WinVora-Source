using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace WinVora
{
    internal enum SelfUpdateOutcome
    {
        None,
        // Der Installer arbeitet noch, das Ergebnis steht nicht fest.
        Running,
        Installed,
        Failed
    }

    internal sealed record PendingSelfUpdate(
        string FromVersion,
        string TargetVersion,
        string InstallerPath,
        DateTime StartedUtc);

    // WinVora beendet sich für den Installer und kann dessen Ergebnis nicht selbst
    // abwarten. Deshalb merkt es sich den Versuch und vergleicht beim nächsten Start
    // die Version. Sonst bliebe ein gescheitertes Update unbemerkt.
    internal sealed class SelfUpdateTracker
    {
        private readonly string _path;
        private readonly Func<string, bool> _isInstallerRunning;

        internal SelfUpdateTracker(string path, Func<string, bool> isInstallerRunning)
        {
            _path = path;
            _isInstallerRunning = isInstallerRunning;
        }

        internal static SelfUpdateTracker Default { get; } =
            new(AppDataPaths.File("pending-update.json"), IsInstallerRunning);

        internal static string InstallerLogPath => AppDataPaths.File("update-install.log");

        internal void Begin(PendingSelfUpdate update)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, JsonSerializer.Serialize(update));
        }

        internal void Clear()
        {
            try { File.Delete(_path); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Logger.LogError("Merker für das WinVora-Update löschen", ex);
            }
        }

        // Liefert jedes Ergebnis nur einmal. Solange der Installer läuft, bleibt der
        // Merker für den nächsten Start liegen.
        internal (SelfUpdateOutcome Outcome, PendingSelfUpdate? Update) Resolve(string currentVersion)
        {
            PendingSelfUpdate? update;
            try
            {
                if (!File.Exists(_path)) return (SelfUpdateOutcome.None, null);
                update = JsonSerializer.Deserialize<PendingSelfUpdate>(File.ReadAllText(_path));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                Logger.LogError("Merker für das WinVora-Update lesen", ex);
                Clear();
                return (SelfUpdateOutcome.None, null);
            }

            if (update == null || string.IsNullOrWhiteSpace(update.TargetVersion))
            {
                Clear();
                return (SelfUpdateOutcome.None, null);
            }

            // Der Installer startet WinVora selbst neu und läuft dann oft noch kurz.
            if (SameVersion(currentVersion, update.TargetVersion))
            {
                Clear();
                return (SelfUpdateOutcome.Installed, update);
            }
            if (_isInstallerRunning(update.InstallerPath)) return (SelfUpdateOutcome.Running, update);

            Clear();
            // Eine dritte Version wurde von Hand installiert, der alte Versuch zählt nicht mehr.
            return SameVersion(currentVersion, update.FromVersion)
                ? (SelfUpdateOutcome.Failed, update)
                : (SelfUpdateOutcome.None, null);
        }

        private static bool SameVersion(string left, string right) =>
            string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

        // Der Dateiname enthält eine zufällige Kennung und ist dadurch eindeutig.
        private static bool IsInstallerRunning(string installerPath)
        {
            string name = Path.GetFileNameWithoutExtension(installerPath);
            if (string.IsNullOrEmpty(name)) return false;
            Process[] processes = Process.GetProcessesByName(name);
            foreach (Process process in processes) process.Dispose();
            return processes.Length > 0;
        }
    }
}
