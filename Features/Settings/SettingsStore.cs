using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace WinVora
{
    internal enum SettingsLoadOutcome
    {
        // Gelesen oder erster Start ohne Datei.
        Normal,
        // Datei beschädigt, letzte gültige Fassung übernommen.
        Restored,
        // Datei beschädigt und keine brauchbare Sicherung vorhanden.
        Defaults,
        // Datei vorhanden, aber gerade nicht lesbar. Bis zum nächsten Start wird
        // nicht gespeichert, damit die gute Datei erhalten bleibt.
        Unavailable
    }

    // Liest und schreibt settings.json. Neben der Datei liegt immer die vorherige
    // gültige Fassung. Beschädigte Dateien werden aufgehoben, nie als Sicherung benutzt.
    internal sealed class SettingsStore
    {
        internal const int MaxDamagedCopies = 3;
        private const int ReadAttempts = 5;
        private const int WriteAttempts = 3;

        private readonly object _sync = new();
        private readonly string _path;
        private readonly Func<string, AppSettings> _parse;
        private readonly int _retryDelayMs;
        private readonly Action<string, Exception?> _log;
        private bool _saveBlocked;

        internal SettingsStore(string path, Func<string, AppSettings> parse, Action<string, Exception?> log, int retryDelayMs = 100)
        {
            _path = path;
            _parse = parse;
            _log = log;
            _retryDelayMs = retryDelayMs;
        }

        internal string BackupPath => _path + ".bak";
        internal SettingsLoadOutcome LoadOutcome { get; private set; }

        internal AppSettings Load()
        {
            lock (_sync)
            {
                _saveBlocked = false;
                LoadOutcome = SettingsLoadOutcome.Normal;
                try
                {
                    // Fehlt die Datei, ist es ein erster Start oder sie wurde bewusst
                    // gelöscht. Beim Speichern verschwindet sie zu keinem Zeitpunkt.
                    if (!File.Exists(_path)) return new AppSettings();
                    if (TryParse(ReadWithRetry(_path), out AppSettings? settings)) return settings!;

                    string? backup = File.Exists(BackupPath) ? ReadWithRetry(BackupPath) : null;
                    bool restored = TryParse(backup, out settings);
                    settings ??= new AppSettings();
                    LoadOutcome = restored ? SettingsLoadOutcome.Restored : SettingsLoadOutcome.Defaults;
                    _log(restored
                        ? "settings.json war beschädigt und wurde aus der Sicherung wiederhergestellt."
                        : "settings.json war beschädigt, eine brauchbare Sicherung fehlt. Standardwerte werden verwendet.", null);

                    KeepDamagedCopy();
                    TryWrite(_path, restored ? backup! : settings.SerializeForStorage());
                    return settings;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    _log("Einstellungen sind gerade nicht lesbar; bis zum nächsten Start wird nicht gespeichert", ex);
                    LoadOutcome = SettingsLoadOutcome.Unavailable;
                    _saveBlocked = true;
                    return LoadBackupForSession();
                }
            }
        }

        internal bool Save(AppSettings settings)
        {
            lock (_sync)
            {
                if (_saveBlocked) return false;
                try
                {
                    string json = settings.SerializeForStorage();
                    if (File.Exists(_path))
                    {
                        string current = ReadWithRetry(_path);
                        if (current == json) return true;
                        if (TryParse(current, out _)) TryWrite(BackupPath, current);
                        else KeepDamagedCopy();
                    }
                    return TryWrite(_path, json);
                }
                catch (Exception ex)
                {
                    _log("Einstellungen konnten nicht gespeichert werden", ex);
                    return false;
                }
            }
        }

        // Für bewusstes Zurücksetzen oder Wiederherstellen: Der alte Stand darf auch
        // über die Sicherung nicht zurückkommen.
        internal bool Replace(AppSettings settings)
        {
            lock (_sync)
            {
                try
                {
                    string json = settings.SerializeForStorage();
                    if (!TryWrite(_path, json)) return false;
                    _saveBlocked = false;
                    if (!TryWrite(BackupPath, json)) File.Delete(BackupPath);
                    return true;
                }
                catch (Exception ex)
                {
                    _log("Einstellungen konnten nicht ersetzt werden", ex);
                    return false;
                }
            }
        }

        private AppSettings LoadBackupForSession()
        {
            try
            {
                if (File.Exists(BackupPath) && TryParse(File.ReadAllText(BackupPath), out AppSettings? settings))
                    return settings!;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _log("Einstellungssicherung lesen", ex);
            }
            // Kein erster Start, also weder Sprachauswahl noch Einführung zeigen.
            return new AppSettings { HasChosenLanguage = true, IntroductionDone = true };
        }

        private bool TryParse(string? json, out AppSettings? settings)
        {
            settings = null;
            if (string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                settings = _parse(json);
                return true;
            }
            catch (Exception ex)
            {
                _log("Einstellungsdatei auswerten", ex);
                return false;
            }
        }

        private string ReadWithRetry(string path)
        {
            for (int attempt = 1; ; attempt++)
            {
                try { return File.ReadAllText(path); }
                catch (Exception ex) when (attempt < ReadAttempts && (ex is IOException or UnauthorizedAccessException))
                {
                    Thread.Sleep(_retryDelayMs);
                }
            }
        }

        // Erst vollständig auf den Datenträger schreiben, dann in einem Schritt ersetzen.
        private bool TryWrite(string path, string content)
        {
            string tempPath = path + ".tmp";
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        stream.Write(Encoding.UTF8.GetBytes(content));
                        stream.Flush(flushToDisk: true);
                    }
                    File.Move(tempPath, path, overwrite: true);
                    return true;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    if (attempt < WriteAttempts)
                    {
                        Thread.Sleep(_retryDelayMs);
                        continue;
                    }
                    _log($"{Path.GetFileName(path)} schreiben", ex);
                    return false;
                }
            }
        }

        private void KeepDamagedCopy()
        {
            try
            {
                string directory = Path.GetDirectoryName(_path)!;
                string name = Path.GetFileNameWithoutExtension(_path);
                File.Copy(_path, Path.Combine(directory, $"{name}.damaged-{DateTime.UtcNow:yyyyMMdd-HHmmss-fffffff}.json"));
                foreach (string old in Directory.GetFiles(directory, name + ".damaged-*.json")
                             .OrderByDescending(file => file, StringComparer.Ordinal).Skip(MaxDamagedCopies))
                    File.Delete(old);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _log("Beschädigte Einstellungsdatei aufheben", ex);
            }
        }
    }
}
