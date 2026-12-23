using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace WinVora
{
    /// <summary>Sucht Reste eines Programms und ändert dabei nichts.</summary>
    internal static class LeftoverScanner
    {
        private const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        private const string RunKey32 = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";

        public static LeftoverEnvironment CreateEnvironment()
        {
            static string Folder(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder);
            string local = Folder(Environment.SpecialFolder.LocalApplicationData);
            string profile = Folder(Environment.SpecialFolder.UserProfile);
            var dataRoots = new[]
            {
                local,
                Path.Combine(local, "Programs"),
                Path.Combine(profile, "AppData", "LocalLow"),
                Folder(Environment.SpecialFolder.ApplicationData),
                Folder(Environment.SpecialFolder.CommonApplicationData)
            };
            var startMenus = new[]
            {
                Folder(Environment.SpecialFolder.Programs),
                Folder(Environment.SpecialFolder.CommonPrograms)
            };
            var protectedFolders = Enum.GetValues<Environment.SpecialFolder>().Select(Folder)
                .Concat(dataRoots).Concat(startMenus)
                .Append(Path.Combine(profile, "Downloads"))
                .Append(Path.Combine(local, "WinVora"))
                .Append(AppContext.BaseDirectory);
            return new LeftoverEnvironment(
                Existing(dataRoots), Existing(startMenus), Existing(protectedFolders),
                Existing(new[]
                {
                    Folder(Environment.SpecialFolder.Windows),
                    Folder(Environment.SpecialFolder.CommonProgramFiles),
                    Folder(Environment.SpecialFolder.CommonProgramFilesX86)
                }),
                () => InstalledProgramsService.GetInstalledPrograms(resolveIcons: false, includeHidden: true),
                ReadAutostart,
                ShortcutReader.ReadTarget);
        }

        private static List<string> Existing(IEnumerable<string> folders) => folders
            .Where(folder => !string.IsNullOrWhiteSpace(folder)).Select(Normalize)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        public static IReadOnlyList<Leftover> Find(InstalledProgram program, LeftoverEnvironment environment)
        {
            IReadOnlyList<InstalledProgram> all = environment.ReadPrograms();
            bool registered = all.Any(other => IsSameEntry(other, program));
            var others = all.Where(other => !IsSameEntry(other, program)).ToList();
            string? installFolder = GetInstallFolder(program);
            // Ist das Laufwerk gerade nicht verbunden, fehlt der Ordner nur scheinbar.
            if (installFolder != null && !Directory.Exists(Path.GetPathRoot(installFolder))) return Array.Empty<Leftover>();

            LeftoverBlock block = registered && MayStillBeInstalled(program, installFolder)
                ? LeftoverBlock.MayStillBeInstalled : LeftoverBlock.None;
            var productNames = LeftoverNames.OfProduct(program);
            // WinVora räumt seine eigenen Dateien nicht unter sich weg.
            if (productNames.Contains("WinVora")) return Array.Empty<Leftover>();
            var found = new List<Leftover>();

            if (installFolder != null && Directory.Exists(installFolder) && IsAllowedFolder(installFolder, others, environment))
            {
                // Manche Programme melden einen Sammelordner. Entfernt werden darf nur
                // ein Ordner, der auch so heißt wie das Programm.
                string folderName = Path.GetFileName(installFolder);
                bool nameFits = LeftoverNames.InsidePublisherFolder(program)
                    .Any(name => LeftoverNames.Compact(name) == LeftoverNames.Compact(folderName)) && !BelongsToOther(folderName, others);
                found.Add(new Leftover(LeftoverKind.InstallFolder, installFolder, "Leftover.ReasonInstallFolder", LeftoverConfidence.High,
                    block != LeftoverBlock.None ? block : nameFits ? LeftoverBlock.None : LeftoverBlock.NameDiffers));
            }

            foreach (string root in environment.DataRoots)
            {
                foreach (string name in productNames)
                    AddDataFolder(Path.Combine(root, name), name, "Leftover.ReasonProductFolder", LeftoverConfidence.Medium, isTopLevel: true);
                foreach (string publisher in LeftoverNames.OfPublisher(program).Where(name => !LeftoverNames.IsShared(name)))
                    if (IsRealFolder(Path.Combine(root, publisher)))
                        foreach (string name in LeftoverNames.InsidePublisherFolder(program))
                            AddDataFolder(Path.Combine(root, publisher, name), name, "Leftover.ReasonPublisherFolder", LeftoverConfidence.High, isTopLevel: false);
            }

            void AddDataFolder(string path, string name, string reason, LeftoverConfidence confidence, bool isTopLevel)
            {
                if (LeftoverNames.IsShared(name) || (isTopLevel && LeftoverNames.IsVendor(name)) || BelongsToOther(name, others)) return;
                if (!IsRealFolder(path) || !IsAllowedFolder(path, others, environment)) return;
                found.Add(new Leftover(LeftoverKind.DataFolder, Normalize(path), reason, confidence, block));
            }

            found.AddRange(FindShortcuts(productNames, installFolder, others, environment, block));
            found.AddRange(FindAutostart(productNames, installFolder, others, environment, block));
            if (registered && block == LeftoverBlock.None && program.RegistryKeyName.Length > 0)
                found.Add(new Leftover(LeftoverKind.UninstallEntry, program.RegistryKeyName, "Leftover.ReasonUninstallEntry",
                    LeftoverConfidence.High, program.IsPerUserInstall ? LeftoverBlock.None : LeftoverBlock.NeedsAdministrator));

            // Derselbe Autostart-Name kann für den Benutzer und für den PC eingetragen sein.
            var distinct = found.DistinctBy(item => item.IsFileSystem
                ? item.Location.ToUpperInvariant() : $"{item.Kind}|{item.Block}|{item.Location.ToUpperInvariant()}").ToList();
            // Ein Ordner innerhalb eines anderen Fundes wäre doppelt aufgeführt.
            return distinct.Where(item => !item.IsFileSystem || !distinct.Any(outer =>
                outer != item && outer.IsFileSystem && outer.Block == item.Block && IsInside(item.Location, outer.Location))).ToList();
        }

        private static IEnumerable<Leftover> FindShortcuts(IReadOnlySet<string> names, string? installFolder,
            List<InstalledProgram> others, LeftoverEnvironment environment, LeftoverBlock block)
        {
            var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
            foreach (string root in environment.StartMenuRoots.Where(Directory.Exists))
            {
                foreach (string path in Directory.EnumerateFiles(root, "*.lnk", options))
                {
                    string? target = environment.ReadShortcutTarget(path);
                    // Nur Verknüpfungen, die nachweislich ins Leere führen.
                    if (target == null || !Path.IsPathFullyQualified(target) || File.Exists(target) || Directory.Exists(target) ||
                        !Directory.Exists(Path.GetPathRoot(target))) continue;
                    string name = Path.GetFileNameWithoutExtension(path);
                    if (installFolder != null && IsSafeAnchor(installFolder, others, environment) && IsInside(target, installFolder))
                        yield return new Leftover(LeftoverKind.Shortcut, path, "Leftover.ReasonShortcutTarget", LeftoverConfidence.High, block);
                    else if (names.Contains(name) && !BelongsToOther(name, others))
                        yield return new Leftover(LeftoverKind.Shortcut, path, "Leftover.ReasonShortcutName", LeftoverConfidence.Medium, block);
                }
            }
        }

        private static IEnumerable<Leftover> FindAutostart(IReadOnlySet<string> names, string? installFolder,
            List<InstalledProgram> others, LeftoverEnvironment environment, LeftoverBlock block)
        {
            foreach (LeftoverAutostart entry in environment.ReadAutostart())
            {
                if (!AutostartService.TryGetCommandTargetPath(entry.Command, out string target) || !Path.IsPathFullyQualified(target)) continue;
                bool inFolder = installFolder != null && IsSafeAnchor(installFolder, others, environment) && IsInside(target, installFolder);
                bool byName = names.Contains(entry.Name) && !BelongsToOther(entry.Name, others) &&
                              !File.Exists(target) && Directory.Exists(Path.GetPathRoot(target));
                if (!inFolder && !byName) continue;
                yield return new Leftover(LeftoverKind.Autostart, entry.Name,
                    inFolder ? "Leftover.ReasonAutostartTarget" : "Leftover.ReasonAutostartName",
                    inFolder ? LeftoverConfidence.High : LeftoverConfidence.Medium,
                    block != LeftoverBlock.None ? block : entry.IsPerUser ? LeftoverBlock.None : LeftoverBlock.NeedsAdministrator);
            }
        }

        // Ein noch eingetragenes Programm gilt nur als verwaist, wenn sowohl sein Ordner
        // als auch sein Deinstaller fehlen. Bei MSI verwaltet Windows das Paket selbst.
        internal static bool MayStillBeInstalled(InstalledProgram program, string? installFolder)
        {
            if (installFolder == null || Directory.Exists(installFolder)) return true;
            if (IsExistingProgramFile(program.DisplayIcon.Split(',')[0].Trim('"', ' '))) return true;
            foreach (string command in new[] { program.UninstallString, program.QuietUninstallString })
            {
                if (string.IsNullOrWhiteSpace(command)) continue;
                if (!InstalledProgramsService.TrySplitCommand(Environment.ExpandEnvironmentVariables(command.Trim()), out string file, out _)) return true;
                if (!Path.IsPathFullyQualified(file) || File.Exists(file) || !Directory.Exists(Path.GetPathRoot(file))) return true;
            }
            return string.IsNullOrWhiteSpace(program.UninstallString);
        }

        private static bool IsExistingProgramFile(string path) =>
            path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(Environment.ExpandEnvironmentVariables(path));

        private static bool IsSameEntry(InstalledProgram left, InstalledProgram right) =>
            left.IsPerUserInstall == right.IsPerUserInstall &&
            left.RegistryPath.Equals(right.RegistryPath, StringComparison.OrdinalIgnoreCase) &&
            left.DisplayName.Equals(right.DisplayName, StringComparison.OrdinalIgnoreCase);

        // Gleichnamige Programme und Hersteller anderer Programme machen einen Ordner tabu.
        private static bool BelongsToOther(string name, List<InstalledProgram> others) => others.Any(other =>
            LeftoverNames.InsidePublisherFolder(other).Contains(name) || LeftoverNames.OfPublisher(other).Contains(name));

        private static bool IsAllowedFolder(string path, List<InstalledProgram> others, LeftoverEnvironment environment) =>
            IsRealFolder(path) && IsSafeAnchor(path, others, environment);

        // Gilt auch für fehlende Ordner: Ein gemeldeter Pfad wie "C:\Program Files" darf
        // weder selbst ein Fund sein noch als Beleg für andere Funde dienen.
        private static bool IsSafeAnchor(string path, List<InstalledProgram> others, LeftoverEnvironment environment)
        {
            string folder = Normalize(path);
            if (folder.StartsWith(@"\\", StringComparison.Ordinal) || Path.GetDirectoryName(folder) == null) return false;
            if (environment.ProtectedFolders.Any(item => IsInside(item, folder))) return false;
            if (environment.ForbiddenTrees.Any(item => IsInside(folder, item))) return false;
            return !others.Any(other => GetKnownPaths(other).Any(known => IsInside(known, folder)));
        }

        private static IEnumerable<string> GetKnownPaths(InstalledProgram program)
        {
            if (GetInstallFolder(program) is { } folder) yield return folder;
            string icon = program.DisplayIcon.Split(',')[0].Trim('"', ' ');
            if (Path.IsPathFullyQualified(icon)) yield return icon;
            if (InstalledProgramsService.TrySplitCommand(Environment.ExpandEnvironmentVariables(program.UninstallString.Trim()), out string file, out _) &&
                Path.IsPathFullyQualified(file)) yield return file;
        }

        internal static string? GetInstallFolder(InstalledProgram program)
        {
            string path = Environment.ExpandEnvironmentVariables(program.InstallLocation.Trim().Trim('"'));
            if (!Path.IsPathFullyQualified(path) || path.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return null;
            return Normalize(path);
        }

        private static bool IsRealFolder(string path)
        {
            try
            {
                var info = new DirectoryInfo(path);
                return info.Exists && (info.Attributes & FileAttributes.ReparsePoint) == 0;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
        }

        private static string Normalize(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

        /// <summary>Wahr, wenn der Pfad der Ordner selbst ist oder darin liegt.</summary>
        internal static bool IsInside(string path, string folder)
        {
            string full = Normalize(path), parent = Normalize(folder);
            return full.Equals(parent, StringComparison.OrdinalIgnoreCase) ||
                   full.StartsWith(Path.EndsInDirectorySeparator(parent) ? parent : parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }

        private static List<LeftoverAutostart> ReadAutostart()
        {
            var entries = AutostartService.GetEntries().Select(entry => new LeftoverAutostart(entry.Name, entry.Command, true)).ToList();
            foreach (string path in new[] { RunKey, RunKey32 })
            {
                try
                {
                    using RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
                    using RegistryKey? run = machine.OpenSubKey(path);
                    if (run == null) continue;
                    entries.AddRange(run.GetValueNames().Select(name => new LeftoverAutostart(name, run.GetValue(name)?.ToString() ?? "", false)));
                }
                catch (Exception ex) { Logger.LogErrorOnce("Autostartreste aus Registry lesen", ex); }
            }
            return entries;
        }
    }
}
