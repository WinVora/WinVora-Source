using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace WinVora
{
    internal enum DuplicateRemoval { Removed, Changed, NoCopyLeft, NotRecyclable, Failed }

    internal static class DuplicateFileRemover
    {
        // Prüft jede Datei unmittelbar vorher erneut. Ohne eine nachweislich
        // gleiche, nicht ausgewählte Datei wird in der Gruppe nichts entfernt.
        public static IReadOnlyDictionary<string, DuplicateRemoval> Remove(
            DuplicateGroup group,
            IReadOnlyCollection<string> selectedPaths,
            Func<string, long, bool> canRecycle,
            Func<string, bool> recycle,
            CancellationToken token)
        {
            var results = new Dictionary<string, DuplicateRemoval>(StringComparer.OrdinalIgnoreCase);
            var selected = new HashSet<string>(selectedPaths, StringComparer.OrdinalIgnoreCase);
            DuplicateFile? keeper = group.Files.FirstOrDefault(file =>
                !selected.Contains(file.Path) && IsUnchanged(file, group.Hash, token));

            foreach (DuplicateFile file in group.Files.Where(file => selected.Contains(file.Path)))
            {
                token.ThrowIfCancellationRequested();
                if (keeper == null || !HasSameSizeAndTime(keeper)) results[file.Path] = DuplicateRemoval.NoCopyLeft;
                else if (!IsUnchanged(file, group.Hash, token)) results[file.Path] = DuplicateRemoval.Changed;
                else if (!canRecycle(file.Path, file.Size)) results[file.Path] = DuplicateRemoval.NotRecyclable;
                else results[file.Path] = recycle(file.Path) ? DuplicateRemoval.Removed : DuplicateRemoval.Failed;
            }
            return results;
        }

        private static bool IsUnchanged(DuplicateFile file, string hash, CancellationToken token) =>
            HasSameSizeAndTime(file) && DuplicateFileFinder.TryHash(file, 0, token) == hash;

        private static bool HasSameSizeAndTime(DuplicateFile file)
        {
            try
            {
                var info = new FileInfo(file.Path);
                return info.Exists && info.Length == file.Size && info.LastWriteTimeUtc == file.LastWriteUtc &&
                       DuplicateFileFinder.IsReadable(info.Attributes);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
        }
    }
}
