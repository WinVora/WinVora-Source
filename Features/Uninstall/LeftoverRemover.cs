using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace WinVora
{
    internal enum LeftoverRemoval { Removed, Changed, InUse, NotRecyclable, BackupFailed, Failed }

    /// <summary>Die Eingriffe selbst. Tests ersetzen sie, damit nichts wirklich gelöscht wird.</summary>
    internal sealed record LeftoverActions(
        Func<string, bool> IsInUse,
        Func<string, long, bool> CanRecycle,
        Func<string, bool> Recycle,
        Func<Leftover, bool> BackUpRegistry,
        Func<Leftover, bool> RemoveRegistry);

    internal static class LeftoverRemover
    {
        private const int MaximumPathLength = 260;

        // Sucht unmittelbar vor jedem Schritt neu. Was dann nicht mehr eindeutig
        // zum Programm gehört, bleibt unangetastet.
        public static IReadOnlyList<(Leftover Item, LeftoverRemoval Result)> Remove(
            InstalledProgram program, IReadOnlyCollection<Leftover> selected, LeftoverEnvironment environment, LeftoverActions actions)
        {
            var results = new List<(Leftover, LeftoverRemoval)>();
            // Der Uninstall-Eintrag kommt zuletzt. Er ist der Beleg für die übrigen Funde.
            foreach (Leftover item in selected.OrderBy(item => item.Kind == LeftoverKind.UninstallEntry))
            {
                LeftoverRemoval result;
                try { result = RemoveOne(program, item, environment, actions); }
                catch (Exception ex)
                {
                    Logger.LogError("Rest einer Deinstallation entfernen", ex);
                    result = LeftoverRemoval.Failed;
                }
                results.Add((item, result));
            }
            return results;
        }

        private static LeftoverRemoval RemoveOne(InstalledProgram program, Leftover item, LeftoverEnvironment environment, LeftoverActions actions)
        {
            if (!item.CanRemove || !LeftoverScanner.Find(program, environment).Any(current => current.CanRemove && current.IsSameItem(item)))
                return LeftoverRemoval.Changed;
            if (!item.IsFileSystem)
                return !actions.BackUpRegistry(item) ? LeftoverRemoval.BackupFailed
                    : actions.RemoveRegistry(item) ? LeftoverRemoval.Removed : LeftoverRemoval.Failed;

            if (item.Kind != LeftoverKind.Shortcut && actions.IsInUse(item.Location)) return LeftoverRemoval.InUse;
            if (MeasureForRecycleBin(item.Location) is not { } size || !actions.CanRecycle(item.Location, size))
                return LeftoverRemoval.NotRecyclable;
            return actions.Recycle(item.Location) ? LeftoverRemoval.Removed : LeftoverRemoval.Failed;
        }

        // null: Größe unbekannt oder ein Pfad ist zu lang für den Papierkorb. Windows
        // würde dann womöglich endgültig löschen.
        internal static long? MeasureForRecycleBin(string path)
        {
            try
            {
                if (File.Exists(path)) return new FileInfo(path).Length;
                long size = 0;
                var pending = new Stack<DirectoryInfo>();
                pending.Push(new DirectoryInfo(path));
                while (pending.TryPop(out DirectoryInfo? folder))
                {
                    foreach (FileSystemInfo entry in folder.EnumerateFileSystemInfos())
                    {
                        if (entry.FullName.Length >= MaximumPathLength) return null;
                        // Verknüpfte Ordner wandern als Verknüpfung mit, ihr Ziel bleibt unberührt.
                        if (entry is DirectoryInfo child)
                        {
                            if ((child.Attributes & FileAttributes.ReparsePoint) == 0) pending.Push(child);
                        }
                        else size += ((FileInfo)entry).Length;
                    }
                }
                return size;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        }
    }
}
