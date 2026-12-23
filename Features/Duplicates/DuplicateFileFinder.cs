using Microsoft.Win32.SafeHandles;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;

namespace WinVora
{
    internal sealed record DuplicateFile(string Path, long Size, DateTime CreatedUtc, DateTime LastWriteUtc);

    internal sealed record DuplicateGroup(long Size, string Hash, IReadOnlyList<DuplicateFile> Files)
    {
        public long WastedBytes => Size * (Files.Count - 1);
    }

    internal enum DuplicatePhase { Listing, Comparing }

    internal sealed record DuplicateProgress(DuplicatePhase Phase, int Files, int TotalFiles);

    internal sealed record DuplicateScanResult(IReadOnlyList<DuplicateGroup> Groups, int CheckedFiles, int SkippedFiles);

    internal static class DuplicateFileFinder
    {
        private const int PartLength = 64 * 1024;
        private const FileAttributes RecallOnOpen = (FileAttributes)0x00040000;
        private const FileAttributes RecallOnDataAccess = (FileAttributes)0x00400000;

        // Größe zuerst, dann Anfang und Ende, zuletzt der ganze Inhalt. So wird
        // nur gelesen, was wirklich gleich sein könnte.
        public static DuplicateScanResult Find(string root, long minimumSize,
            IProgress<DuplicateProgress>? progress, CancellationToken token)
        {
            var clock = Stopwatch.StartNew();
            void Report(DuplicatePhase phase, int files, int total, bool force = false)
            {
                if (!force && clock.ElapsedMilliseconds < 150) return;
                clock.Restart();
                progress?.Report(new DuplicateProgress(phase, files, total));
            }

            int skipped = 0;
            var files = new List<DuplicateFile>();
            foreach (DuplicateFile? file in Enumerate(root, Math.Max(1, minimumSize), token))
            {
                if (file == null) skipped++;
                else files.Add(file);
                Report(DuplicatePhase.Listing, files.Count, 0);
            }

            var candidates = files.GroupBy(file => file.Size).Where(group => group.Count() > 1)
                .OrderByDescending(group => group.Key).ToList();
            int total = candidates.Sum(group => group.Count());
            int done = 0;
            Report(DuplicatePhase.Comparing, 0, total, force: true);

            var groups = new List<DuplicateGroup>();
            foreach (var sameSize in candidates)
            {
                var samePart = new Dictionary<string, List<DuplicateFile>>(StringComparer.Ordinal);
                foreach (DuplicateFile file in sameSize)
                {
                    token.ThrowIfCancellationRequested();
                    string? part = HasSeveralNames(file.Path) ? null : TryHash(file, PartLength, token);
                    if (part == null) skipped++;
                    else Add(samePart, part, file);
                    done++;
                    Report(DuplicatePhase.Comparing, done, total);
                }

                foreach (var bucket in samePart.Where(bucket => bucket.Value.Count > 1))
                {
                    var sameContent = new Dictionary<string, List<DuplicateFile>>(StringComparer.Ordinal);
                    foreach (DuplicateFile file in bucket.Value)
                    {
                        string? hash = TryHash(file, 0, token);
                        if (hash == null) skipped++;
                        else Add(sameContent, hash, file);
                        Report(DuplicatePhase.Comparing, done, total);
                    }
                    groups.AddRange(sameContent.Where(content => content.Value.Count > 1)
                        .Select(content => new DuplicateGroup(sameSize.Key, content.Key,
                            content.Value.OrderBy(file => file.LastWriteUtc)
                                .ThenBy(file => file.Path, StringComparer.OrdinalIgnoreCase).ToList())));
                }
            }
            return new DuplicateScanResult(
                groups.OrderByDescending(group => group.WastedBytes).ToList(), files.Count, skipped);
        }

        // Ganze Laufwerke sind erlaubt, Windows- und Programmordner nicht.
        public static bool IsAllowedRoot(string path) =>
            !string.IsNullOrWhiteSpace(path) && Path.IsPathFullyQualified(path) && Directory.Exists(path) &&
            !IsSystemFolder(path);

        public static bool IsSystemFolder(string path)
        {
            string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)) + Path.DirectorySeparatorChar;
            return SystemFolders.Any(folder => full.StartsWith(folder, StringComparison.OrdinalIgnoreCase));
        }

        private static readonly string[] SystemFolders = new[]
            {
                Environment.SpecialFolder.Windows, Environment.SpecialFolder.ProgramFiles,
                Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.CommonApplicationData
            }
            .Select(Environment.GetFolderPath)
            .Where(folder => folder.Length > 0)
            .Select(folder => Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        // Liefert SHA-256 in Kurzform. partLength > 0 liest nur Anfang und Ende.
        // null: nicht lesbar oder während des Lesens verändert.
        internal static string? TryHash(DuplicateFile file, int partLength, CancellationToken token)
        {
            try
            {
                using var stream = new FileStream(file.Path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete, 1 << 16, FileOptions.SequentialScan);
                if (stream.Length != file.Size) return null;
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                byte[] buffer = new byte[1 << 16];
                if (partLength == 0 || file.Size <= 2L * partLength)
                {
                    Append(stream, hash, buffer, long.MaxValue, token);
                }
                else
                {
                    Append(stream, hash, buffer, partLength, token);
                    stream.Seek(-partLength, SeekOrigin.End);
                    Append(stream, hash, buffer, partLength, token);
                }
                var info = new FileInfo(file.Path);
                if (info.Length != file.Size || info.LastWriteTimeUtc != file.LastWriteUtc) return null;
                return Convert.ToHexString(hash.GetHashAndReset());
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        }

        private static void Append(Stream stream, IncrementalHash hash, byte[] buffer, long limit, CancellationToken token)
        {
            while (limit > 0)
            {
                token.ThrowIfCancellationRequested();
                int read = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, limit));
                if (read == 0) return;
                hash.AppendData(buffer, 0, read);
                limit -= read;
            }
        }

        private static void Add(Dictionary<string, List<DuplicateFile>> groups, string key, DuplicateFile file)
        {
            if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<DuplicateFile>();
            list.Add(file);
        }

        // null steht für eine absichtlich oder wegen fehlender Rechte übersprungene Datei.
        private static IEnumerable<DuplicateFile?> Enumerate(string root, long minimumSize, CancellationToken token)
        {
            var pending = new Stack<string>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                FileSystemInfo[] entries;
                try { entries = new DirectoryInfo(pending.Pop()).GetFileSystemInfos(); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }

                foreach (FileSystemInfo entry in entries)
                {
                    token.ThrowIfCancellationRequested();
                    if (entry is DirectoryInfo directory)
                    {
                        // Versteckte Ordner wie AppData oder .git gehören Programmen.
                        // Fehlt dort eine "doppelte" Datei, geht das Programm kaputt.
                        if ((directory.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0 &&
                            !IsLink(directory) && !IsSystemFolder(directory.FullName))
                            pending.Push(directory.FullName);
                        continue;
                    }

                    var file = (FileInfo)entry;
                    DuplicateFile? found = null;
                    try
                    {
                        if (file.Length < minimumSize) continue;
                        if (IsReadable(file.Attributes) && !IsLink(file))
                            found = new DuplicateFile(file.FullName, file.Length, file.CreationTimeUtc, file.LastWriteTimeUtc);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                    yield return found;
                }
            }
        }

        // Cloud-Platzhalter liegen nur online. Schon das Lesen würde sie herunterladen.
        internal static bool IsReadable(FileAttributes attributes) =>
            (attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.Offline |
                           RecallOnOpen | RecallOnDataAccess)) == 0;

        // Heruntergeladene OneDrive-Dateien tragen ebenfalls einen Analysepunkt,
        // sind aber normale Dateien. Alles andere (Verknüpfungen) wird übersprungen.
        private static bool IsLink(FileSystemInfo entry) =>
            (entry.Attributes & FileAttributes.ReparsePoint) != 0 && IsLink(entry.FullName);

        // Nur für Einträge mit Analysepunkt.
        internal static bool IsLink(string path)
        {
            using SafeFindHandle handle = FindFirstFile(path, out FindData data);
            return handle.IsInvalid || !IsCloudTag(data.ReparseTag);
        }

        internal static bool IsCloudTag(uint tag) => (tag & 0xFFFF0FFF) == 0x9000001A;

        // Mehrere Namen für denselben Inhalt (Hardlinks) belegen den Platz nur einmal.
        private static bool HasSeveralNames(string path)
        {
            try
            {
                using SafeFileHandle handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);
                return !GetFileInformationByHandle(handle, out FileInformation information) || information.Links != 1;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return true; }
        }

        private sealed class SafeFindHandle : SafeHandleZeroOrMinusOneIsInvalid
        {
            public SafeFindHandle() : base(true) { }
            protected override bool ReleaseHandle() => FindClose(handle);
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
        private struct FindData
        {
            public uint Attributes;
            public long CreationTime, AccessTime, WriteTime;
            public uint SizeHigh, SizeLow;
            public uint ReparseTag;
            public uint Reserved;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string FileName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string AlternateName;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private struct FileInformation
        {
            public uint Attributes;
            public long CreationTime, AccessTime, WriteTime;
            public uint VolumeSerial;
            public uint SizeHigh, SizeLow;
            public uint Links;
            public uint IndexHigh, IndexLow;
        }

        [DllImport("kernel32.dll", EntryPoint = "FindFirstFileW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFindHandle FindFirstFile(string path, out FindData data);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool FindClose(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetFileInformationByHandle(SafeFileHandle file, out FileInformation information);
    }
}
