using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace WinVora
{
    /// <summary>
    /// Sammelt Autostart-Einträge aus Registrierung, Startup-Ordnern und
    /// Aufgabenplanung. Umgeschaltet wird über denselben Mechanismus wie im
    /// Task-Manager; die Einträge selbst bleiben dabei unverändert.
    /// </summary>
    internal static class StartupSourceService
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ApprovedRoot =
            @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

        public static IReadOnlyList<StartupItem> GetAll()
        {
            var items = new List<StartupItem>();
            foreach (StartupSource source in Enum.GetValues<StartupSource>())
                items.AddRange(Read(source));
            return items;
        }

        public static IReadOnlyList<StartupItem> Read(StartupSource source)
        {
            try
            {
                return source switch
                {
                    StartupSource.UserRun => AutostartService.GetEntries()
                        .Select(entry => new StartupItem(source, entry.Name, entry.Name, entry.Command, entry.Enabled))
                        .ToList(),
                    StartupSource.MachineRun or StartupSource.MachineRun32 => ReadMachineRun(source),
                    StartupSource.UserFolder or StartupSource.MachineFolder => ReadFolder(source),
                    StartupSource.ScheduledTask => ReadTasks(),
                    _ => Array.Empty<StartupItem>()
                };
            }
            catch (Exception ex)
            {
                // Eine gesperrte Quelle darf die übrigen Einträge nicht verdecken.
                Logger.LogErrorOnce($"Autostart-Quelle {source} lesen", ex);
                return Array.Empty<StartupItem>();
            }
        }

        /// <summary>Schaltet einen Eintrag im aktuellen Prozess um.</summary>
        /// <exception cref="UnauthorizedAccessException">Windows verlangt Administratorrechte.</exception>
        public static StartupToggleResult SetEnabled(StartupItem item, bool enabled)
        {
            // Zwischen Anzeige und Klick kann der Eintrag verschwunden sein.
            StartupItem? current = Find(item.Source, item.Id);
            if (current == null) return StartupToggleResult.NotFound;
            if (current.ReadOnly) return StartupToggleResult.Failed;

            switch (item.Source)
            {
                case StartupSource.UserRun:
                    return AutostartService.SetEnabled(
                        new AutostartEntry(current.Name, current.Command, current.Enabled), enabled)
                        ? StartupToggleResult.Success
                        : StartupToggleResult.Failed;
                case StartupSource.ScheduledTask:
                    SetTaskEnabled(current.Id, enabled);
                    break;
                default:
                    WriteApproval(current, enabled);
                    break;
            }
            return Find(item.Source, item.Id)?.Enabled == enabled
                ? StartupToggleResult.Success
                : StartupToggleResult.Failed;
        }

        internal static StartupItem? Find(StartupSource source, string id) =>
            Read(source).FirstOrDefault(item => item.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

        private static List<StartupItem> ReadMachineRun(StartupSource source)
        {
            var result = new List<StartupItem>();
            RegistryView view = source == StartupSource.MachineRun32 ? RegistryView.Registry32 : RegistryView.Registry64;
            using RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
            using RegistryKey? key = machine.OpenSubKey(RunKey);
            if (key == null) return result;
            foreach (string name in key.GetValueNames())
            {
                string command = key.GetValue(name)?.ToString() ?? "";
                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(command)) continue;
                result.Add(new StartupItem(source, name, name, command, IsApproved(source, name)));
            }
            return result;
        }

        private static List<StartupItem> ReadFolder(StartupSource source)
        {
            var result = new List<StartupItem>();
            string folder = GetStartupFolder(source);
            if (folder.Length == 0 || !Directory.Exists(folder)) return result;
            foreach (string path in Directory.EnumerateFiles(folder))
            {
                string fileName = Path.GetFileName(path);
                if (fileName.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                result.Add(new StartupItem(source, fileName, Path.GetFileNameWithoutExtension(path),
                    $"\"{ResolveShortcut(path)}\"", IsApproved(source, fileName)));
            }
            return result;
        }

        internal static string GetStartupFolder(StartupSource source) =>
            Environment.GetFolderPath(source == StartupSource.MachineFolder
                ? Environment.SpecialFolder.CommonStartup
                : Environment.SpecialFolder.Startup);

        private static string ResolveShortcut(string path)
        {
            if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return path;
            object? shell = null;
            object? shortcut = null;
            try
            {
                Type? type = Type.GetTypeFromProgID("WScript.Shell");
                if (type == null) return path;
                shell = Activator.CreateInstance(type);
                shortcut = ((dynamic)shell!).CreateShortcut(path);
                string? target = ((dynamic)shortcut!).TargetPath;
                return string.IsNullOrWhiteSpace(target) ? path : target;
            }
            catch (Exception ex)
            {
                Logger.LogErrorOnce("Autostart-Verknüpfung auflösen", ex);
                return path;
            }
            finally
            {
                Release(shortcut);
                Release(shell);
            }
        }

        private static (RegistryHive Hive, string Path) GetApprovalLocation(StartupSource source) => source switch
        {
            StartupSource.MachineRun => (RegistryHive.LocalMachine, ApprovedRoot + "Run"),
            StartupSource.MachineRun32 => (RegistryHive.LocalMachine, ApprovedRoot + "Run32"),
            StartupSource.MachineFolder => (RegistryHive.LocalMachine, ApprovedRoot + "StartupFolder"),
            StartupSource.UserFolder => (RegistryHive.CurrentUser, ApprovedRoot + "StartupFolder"),
            _ => throw new ArgumentOutOfRangeException(nameof(source))
        };

        private static bool IsApproved(StartupSource source, string name)
        {
            (RegistryHive hive, string path) = GetApprovalLocation(source);
            using RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using RegistryKey? key = root.OpenSubKey(path);
            return !AutostartService.IsDisabledByWindows(key?.GetValue(name) as byte[]);
        }

        private static void WriteApproval(StartupItem item, bool enabled)
        {
            (RegistryHive hive, string path) = GetApprovalLocation(item.Source);
            using RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using RegistryKey key = root.CreateSubKey(path, writable: true);
            key.SetValue(item.Id,
                StartupApproval.Build(enabled, DateTime.UtcNow, key.GetValue(item.Id) as byte[]),
                RegistryValueKind.Binary);
        }

        private static List<StartupItem> ReadTasks()
        {
            var result = new List<StartupItem>();
            WithTaskService(service =>
            {
                var pending = new Stack<object>();
                pending.Push(((dynamic)service).GetFolder(@"\"));
                while (pending.Count > 0)
                {
                    object folder = pending.Pop();
                    try
                    {
                        // 1 = auch ausgeblendete Aufgaben einbeziehen.
                        foreach (object task in ((dynamic)folder).GetTasks(1))
                        {
                            try { AddTask(result, task); }
                            catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or FileNotFoundException)
                            {
                                Logger.LogErrorOnce("Autostart-Aufgabe lesen", ex);
                            }
                            finally { Release(task); }
                        }
                        foreach (object child in ((dynamic)folder).GetFolders(0)) pending.Push(child);
                    }
                    catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
                    {
                        Logger.LogErrorOnce("Aufgabenordner lesen", ex);
                    }
                    finally { Release(folder); }
                }
            });
            return result;
        }

        private static void AddTask(List<StartupItem> result, object task)
        {
            dynamic registered = task;
            string path = registered.Path;
            StartupTaskInfo? info = StartupTaskParser.Parse((string)registered.Xml);
            if (info is not { StartsAutomatically: true }) return;
            result.Add(new StartupItem(StartupSource.ScheduledTask, path, (string)registered.Name,
                info.Command, (bool)registered.Enabled, ReadOnly: StartupTaskParser.IsMicrosoftTask(path)));
        }

        private static void SetTaskEnabled(string path, bool enabled) => WithTaskService(service =>
        {
            int separator = path.LastIndexOf('\\');
            object folder = ((dynamic)service).GetFolder(separator <= 0 ? @"\" : path[..separator]);
            object? task = null;
            try
            {
                task = ((dynamic)folder).GetTask(path[(separator + 1)..]);
                ((dynamic)task!).Enabled = enabled;
            }
            finally
            {
                Release(task);
                Release(folder);
            }
        });

        private static void WithTaskService(Action<object> action)
        {
            Type type = Type.GetTypeFromProgID("Schedule.Service")
                ?? throw new InvalidOperationException("Aufgabenplanung ist nicht verfügbar.");
            object service = Activator.CreateInstance(type)!;
            try
            {
                ((dynamic)service).Connect();
                action(service);
            }
            finally { Release(service); }
        }

        private static void Release(object? value)
        {
            if (value != null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value);
        }
    }
}
