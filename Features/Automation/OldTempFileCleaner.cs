using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace WinVora
{
    internal sealed record OldTempCleanupResult(int DeletedFiles, int SkippedFiles, long FreedBytes);

    // Vorsichtige Bereinigung ohne Aufsicht: nur der Temp-Ordner des Benutzers
    // und nur Dateien, die seit einer Woche niemand angefasst hat.
    internal static class OldTempFileCleaner
    {
        public static readonly TimeSpan MinimumAge = TimeSpan.FromDays(7);

        // TEMP lässt sich verbiegen. Zeigt es auf etwas anderes als einen
        // Temp-Ordner, wird nichts gelöscht.
        public static bool IsSafeRoot(string? path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path)) return false;
            string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
            string? parent = Path.GetDirectoryName(full);
            if (parent == null || Path.GetDirectoryName(parent) == null) return false;
            string name = Path.GetFileName(full);
            // Remote-Sitzungen verwenden "Temp\1", "Temp\2" und so weiter.
            if (int.TryParse(name, out _)) name = Path.GetFileName(parent);
            return name.Equals("Temp", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("Tmp", StringComparison.OrdinalIgnoreCase);
        }

        public static OldTempCleanupResult Clean(string root, DateTime nowUtc, CancellationToken cancellationToken, bool measureOnly = false)
        {
            if (!IsSafeRoot(root) || !Directory.Exists(root) || StorageService.IsReparsePoint(root))
                return new OldTempCleanupResult(0, 0, 0);

            DateTime limit = nowUtc - MinimumAge;
            int deleted = 0, skipped = 0;
            long freed = 0;
            var pending = new Stack<string>();
            var visited = new List<string>();
            pending.Push(root);

            while (pending.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string current = pending.Pop();
                if (current != root) visited.Add(current);
                try
                {
                    foreach (string file in Directory.EnumerateFiles(current))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        try
                        {
                            var info = new FileInfo(file);
                            if ((info.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                            if (info.LastWriteTimeUtc > limit || info.CreationTimeUtc > limit) continue;
                            long size = info.Length;
                            if (!measureOnly)
                            {
                                if (info.IsReadOnly) info.IsReadOnly = false;
                                info.Delete();
                            }
                            deleted++;
                            freed += size;
                        }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { skipped++; }
                    }
                    foreach (string directory in Directory.EnumerateDirectories(current))
                        if (!StorageService.IsReparsePoint(directory)) pending.Push(directory);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { skipped++; }
            }

            if (measureOnly) return new OldTempCleanupResult(deleted, skipped, freed);

            // Von innen nach außen nur leere, ebenfalls alte Ordner entfernen.
            for (int index = visited.Count - 1; index >= 0; index--)
            {
                try
                {
                    if (Directory.GetCreationTimeUtc(visited[index]) <= limit &&
                        !Directory.EnumerateFileSystemEntries(visited[index]).GetEnumerator().MoveNext())
                        Directory.Delete(visited[index]);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
            return new OldTempCleanupResult(deleted, skipped, freed);
        }
    }
}
