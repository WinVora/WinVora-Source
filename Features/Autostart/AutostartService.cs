using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Security.Cryptography.X509Certificates;

namespace WinVora
{
    internal sealed record AutostartEntry(string Name, string Command, bool Enabled);

    // Befehl so, wie er in der Registrierung steht, also mit nicht aufgelösten Variablen.
    internal sealed record StoredStartupCommand(string Command, bool Expand);

    internal static class AutostartService
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string DisabledKey = @"Software\WinVora\DisabledStartup";
        // Hier merkt sich Windows Einträge, die im Task-Manager oder in den
        // Windows-Einstellungen deaktiviert wurden. Der Run-Eintrag bleibt dabei stehen.
        private const string StartupApprovedKey =
            @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

        public static List<AutostartEntry> GetEntries()
        {
            var result = new List<AutostartEntry>();
            ReadRunEntries(result);
            ReadDisabledEntries(result);
            result.Sort((left, right) => string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase));
            return result;
        }

        public static bool SetEnabled(AutostartEntry entry, bool enabled)
        {
            try
            {
                string sourcePath = enabled ? DisabledKey : RunKey;
                string targetPath = enabled ? RunKey : DisabledKey;
                using var source = Registry.CurrentUser.OpenSubKey(sourcePath, writable: true);
                using var target = Registry.CurrentUser.CreateSubKey(targetPath, writable: true);

                // Beim Aktivieren kann der Eintrag noch unter Run stehen, wenn er
                // nur im Task-Manager deaktiviert wurde. Dann bleibt er unverändert.
                if (!enabled || target.GetValue(entry.Name) == null)
                {
                    object? stored = source?.GetValue(entry.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    RegistryValueKind kind = stored != null && source!.GetValueKind(entry.Name) == RegistryValueKind.ExpandString
                        ? RegistryValueKind.ExpandString
                        : RegistryValueKind.String;
                    target.SetValue(entry.Name, stored?.ToString() ?? entry.Command, kind);
                }
                if (target.GetValue(entry.Name) == null) return false;
                source?.DeleteValue(entry.Name, throwOnMissingValue: false);
                if (enabled) ClearWindowsApproval(entry.Name);
                return true;
            }
            catch (Exception ex)
            {
                Logger.LogError($"AutostartService.SetEnabled({entry.Name})", ex);
                return false;
            }
        }

        public static StoredStartupCommand? ReadStored(string name)
        {
            foreach (string keyPath in new[] { RunKey, DisabledKey })
            {
                using var key = Registry.CurrentUser.OpenSubKey(keyPath);
                if (key?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames)?.ToString() is { } command)
                    return new StoredStartupCommand(command, key.GetValueKind(name) == RegistryValueKind.ExpandString);
            }
            return null;
        }

        // Legt einen entfernten Eintrag wieder an. Ein inzwischen neu vorhandener bleibt unberührt.
        public static bool Restore(string name, StoredStartupCommand stored, bool enabled)
        {
            try
            {
                if (ReadStored(name) != null) return false;
                using var key = Registry.CurrentUser.CreateSubKey(enabled ? RunKey : DisabledKey, writable: true);
                key.SetValue(name, stored.Command, stored.Expand ? RegistryValueKind.ExpandString : RegistryValueKind.String);
                return ReadStored(name) != null;
            }
            catch (Exception ex)
            {
                Logger.LogError($"AutostartService.Restore({name})", ex);
                return false;
            }
        }

        public static bool RemoveEntry(AutostartEntry entry)
        {
            try
            {
                // Der Eintrag kann seit dem Laden der Liste umgeschaltet worden
                // sein. Deshalb an beiden möglichen Speicherorten entfernen.
                bool removed = true;
                foreach (string keyPath in new[] { RunKey, DisabledKey })
                {
                    using var key = Registry.CurrentUser.OpenSubKey(keyPath, writable: true);
                    if (key == null) continue;
                    key.DeleteValue(entry.Name, throwOnMissingValue: false);
                    removed &= key.GetValue(entry.Name) == null;
                }
                if (removed) ClearWindowsApproval(entry.Name);
                return removed;
            }
            catch (Exception ex)
            {
                Logger.LogError($"AutostartService.RemoveEntry({entry.Name})", ex);
                return false;
            }
        }

        public static bool CommandTargetExists(string command)
            => TryGetCommandTargetPath(command, out string path) &&
               // Lässt sich ein Befehl ohne vollständigen Pfad nicht auflösen, ist
               // das kein Beleg für eine fehlende Datei. Nicht zum Löschen anbieten.
               (File.Exists(path) || !Path.IsPathFullyQualified(path));

        public static bool TryGetCommandTargetPath(string command, out string path)
        {
            path = string.Empty;
            if (string.IsNullOrWhiteSpace(command)) return false;
            string expanded = Environment.ExpandEnvironmentVariables(command.Trim());
            if (expanded.StartsWith('"'))
            {
                path = expanded[1..].Split('"')[0];
            }
            else
            {
                path = Regex.Match(expanded, @"^.*?\.(exe|cmd|bat|com)(?=\s|$)", RegexOptions.IgnoreCase).Value;
                if (path.Length == 0) path = FindPathWithoutExtension(expanded);
            }
            if (string.IsNullOrWhiteSpace(path)) return false;
            path = ResolveExecutable(path);
            return true;
        }

        // Windows ergänzt ".exe" selbst und probiert bei Pfaden mit Leerzeichen
        // ohne Anführungszeichen jede mögliche Trennstelle.
        private static string FindPathWithoutExtension(string command)
        {
            for (int end = command.IndexOf(' '); end >= 0; end = command.IndexOf(' ', end + 1))
            {
                string candidate = command[..end];
                if (File.Exists(candidate) || File.Exists(candidate + ".exe")) return candidate;
            }
            if (File.Exists(command) || File.Exists(command + ".exe")) return command;
            return command.Split(' ', 2)[0];
        }

        private static string ResolveExecutable(string path)
        {
            string[] names = Path.HasExtension(path) ? new[] { path } : new[] { path, path + ".exe" };
            var folders = new List<string>();
            if (Path.IsPathFullyQualified(path))
            {
                folders.Add(string.Empty);
            }
            else
            {
                folders.Add(Environment.SystemDirectory);
                folders.Add(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
                folders.AddRange((Environment.GetEnvironmentVariable("PATH") ?? "")
                    .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            }
            foreach (string folder in folders)
            {
                foreach (string name in names)
                {
                    string candidate = Path.Combine(folder, name);
                    if (File.Exists(candidate)) return candidate;
                }
            }
            return path;
        }

        public static (string Publisher, bool Signed) GetFileIdentity(string command)
        {
            if (!TryGetCommandTargetPath(command, out string path) || !File.Exists(path))
                return ("-", false);
            string publisher = FileVersionInfo.GetVersionInfo(path).CompanyName ?? "-";
            try
            {
                using X509Certificate2? certificate = FileSignature.TryGetSigner(path);
                if (certificate == null) return (publisher, false);
                return (string.IsNullOrWhiteSpace(publisher) ? certificate.GetNameInfo(X509NameType.SimpleName, false) : publisher, true);
            }
            catch { return (publisher, false); }
        }

        private static void ReadRunEntries(List<AutostartEntry> result)
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            if (key == null) return;
            using var approved = Registry.CurrentUser.OpenSubKey(StartupApprovedKey);
            foreach (string name in key.GetValueNames())
                result.Add(new AutostartEntry(name, key.GetValue(name)?.ToString() ?? "",
                    !IsDisabledByWindows(approved?.GetValue(name) as byte[])));
        }

        private static void ReadDisabledEntries(List<AutostartEntry> result)
        {
            using var key = Registry.CurrentUser.OpenSubKey(DisabledKey);
            if (key == null) return;
            foreach (string name in key.GetValueNames())
            {
                // Manche Programme tragen sich selbst erneut unter Run ein. Dann
                // zählt nur der aktuelle Eintrag und nicht die alte Kopie.
                if (result.Exists(entry => entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) continue;
                result.Add(new AutostartEntry(name, key.GetValue(name)?.ToString() ?? "", false));
            }
        }

        // Das erste Byte ist gerade (2, 6) für aktiv und ungerade (3, 7) für deaktiviert.
        internal static bool IsDisabledByWindows(byte[]? approval) =>
            approval is { Length: > 0 } && (approval[0] & 1) == 1;

        internal static void ClearWindowsApproval(string name)
        {
            using var approved = Registry.CurrentUser.OpenSubKey(StartupApprovedKey, writable: true);
            approved?.DeleteValue(name, throwOnMissingValue: false);
        }
    }
}
