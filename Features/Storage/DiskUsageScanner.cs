using Microsoft.Win32.SafeHandles;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace WinVora
{
    /// <summary>Ein Ordner im Größenbaum. Kleine Unterordner sind nur als Summe enthalten.</summary>
    internal sealed class DiskFolder
    {
        public DiskFolder(string name) => Name = name;

        public string Name { get; }
        public long Size { get; internal set; }
        public long Files { get; internal set; }
        /// <summary>Belegung der Dateien, die direkt in diesem Ordner liegen.</summary>
        public long OwnSize { get; internal set; }
        public int OwnFiles { get; internal set; }
        public long SmallerSize { get; internal set; }
        public int SmallerFolders { get; internal set; }
        public bool Unreadable { get; internal set; }
        public List<DiskFolder> Folders { get; private set; } = new();

        internal void ForgetFolders() => Folders = new List<DiskFolder>(0);
    }

    internal sealed record DiskFile(string Path, long Size);

    internal sealed record DiskUsageProgress(long Files, long Folders, long Bytes, IReadOnlyList<DiskFolder> LargestFolders);

    internal sealed record DiskUsageResult(
        string RootPath,
        DiskFolder Root,
        IReadOnlyList<DiskFile> LargestFiles,
        IReadOnlyList<string> UnreadableExamples,
        int UnreadableFolders,
        long SkippedLinks,
        long SkippedCloudFiles,
        long SkippedHardLinks,
        bool Cancelled,
        TimeSpan Duration);

    /// <summary>
    /// Misst den belegten Platz unterhalb eines Ordners. Gelesen werden nur die
    /// Verzeichnislisten, keine Datei wird geöffnet. Reine Online-Dateien werden
    /// deshalb nie heruntergeladen.
    /// </summary>
    internal static class DiskUsageScanner
    {
        internal const int MaximumFiles = 200;
        internal const int MaximumFoldersPerLevel = 100;
        private const long MinimumFolderSize = 256 * 1024;
        private const int MaximumUnreadableExamples = 20;
        // Hardlinks zählen nur einmal. Die Liste der gesehenen Dateinummern bleibt
        // begrenzt, damit auch Millionen Dateien nicht den Arbeitsspeicher füllen.
        private const long MinimumHardLinkSize = 16 * 1024;
        private const int MaximumFileIds = 1_500_000;
        private const int ProgressIntervalMs = 300;

        private const FileAttributes RecallOnOpen = (FileAttributes)0x00040000;
        private const FileAttributes RecallOnDataAccess = (FileAttributes)0x00400000;

        private sealed record Frame(DiskFolder Node, string Path)
        {
            public List<string> Pending { get; } = new();
        }

        private sealed class State
        {
            public long Files, Folders, Bytes, Links, CloudFiles, HardLinks;
            public int Unreadable;
            public readonly List<string> UnreadableExamples = new();
            public readonly HashSet<long>? FileIds;
            public readonly PriorityQueue<DiskFile, long> Largest = new();

            public State(bool uniqueFileIds) => FileIds = uniqueFileIds ? new HashSet<long>() : null;
        }

        public static DiskUsageResult Scan(string rootPath, IProgress<DiskUsageProgress>? progress, CancellationToken token)
        {
            string root = Path.GetFullPath(rootPath);
            var watch = Stopwatch.StartNew();
            long nextReport = ProgressIntervalMs;
            var state = new State(HasUniqueFileIds(root));
            var frames = new Stack<Frame>();
            var top = new Frame(new DiskFolder(root), root);
            bool cancelled = false;
            using var buffer = new DirectoryBuffer();
            ReadFolder(top, state, buffer);
            frames.Push(top);
            while (frames.Count > 0)
            {
                Frame frame = frames.Peek();
                cancelled |= token.IsCancellationRequested;
                if (!cancelled && frame.Pending.Count > 0)
                {
                    string name = frame.Pending[^1];
                    frame.Pending.RemoveAt(frame.Pending.Count - 1);
                    var child = new Frame(new DiskFolder(name), Path.Combine(frame.Path, name));
                    ReadFolder(child, state, buffer);
                    frames.Push(child);
                    if (progress != null && watch.ElapsedMilliseconds >= nextReport)
                    {
                        progress.Report(new DiskUsageProgress(state.Files, state.Folders, state.Bytes, GetLargestSoFar(frames, top.Node)));
                        nextReport = watch.ElapsedMilliseconds + ProgressIntervalMs;
                    }
                    continue;
                }
                frames.Pop();
                Complete(frame.Node, isRoot: frames.Count == 0);
                if (frames.Count > 0)
                {
                    DiskFolder parent = frames.Peek().Node;
                    parent.Folders.Add(frame.Node);
                    parent.Size += frame.Node.Size;
                    parent.Files += frame.Node.Files;
                }
            }
            var files = new List<DiskFile>();
            while (state.Largest.TryDequeue(out DiskFile? file, out _)) files.Add(file);
            files.Reverse();
            return new DiskUsageResult(root, top.Node, files, state.UnreadableExamples, state.Unreadable,
                state.Links, state.CloudFiles, state.HardLinks, cancelled, watch.Elapsed);
        }

        // Behält je Ebene nur, was in der Anzeige eine Rolle spielt. Der Rest bleibt als Summe.
        private static void Complete(DiskFolder folder, bool isRoot)
        {
            if (!isRoot && folder.Size < MinimumFolderSize)
            {
                folder.SmallerFolders += folder.Folders.Count;
                folder.SmallerSize += folder.Folders.Sum(child => child.Size);
                folder.ForgetFolders();
                return;
            }
            folder.Folders.Sort((left, right) => right.Size.CompareTo(left.Size));
            int keep = Math.Min(folder.Folders.Count, MaximumFoldersPerLevel);
            if (!isRoot)
                while (keep > 0 && folder.Folders[keep - 1].Size < MinimumFolderSize && !folder.Folders[keep - 1].Unreadable) keep--;
            for (int index = keep; index < folder.Folders.Count; index++)
            {
                folder.SmallerFolders++;
                folder.SmallerSize += folder.Folders[index].Size;
            }
            folder.Folders.RemoveRange(keep, folder.Folders.Count - keep);
            folder.Folders.TrimExcess();
        }

        // Zwischenstand der obersten Ebene, einschließlich des Ordners, der gerade gelesen wird.
        private static List<DiskFolder> GetLargestSoFar(Stack<Frame> frames, DiskFolder root)
        {
            var largest = new List<DiskFolder>(root.Folders);
            Frame? current = frames.Reverse().Skip(1).FirstOrDefault();
            if (current != null)
                largest.Add(new DiskFolder(current.Node.Name) { Size = frames.Where(frame => frame.Node != root).Sum(frame => frame.Node.Size) });
            return largest.OrderByDescending(folder => folder.Size).Take(10)
                .Select(folder => new DiskFolder(folder.Name) { Size = folder.Size }).ToList();
        }

        private static void ReadFolder(Frame frame, State state, DirectoryBuffer buffer)
        {
            state.Folders++;
            bool complete;
            try
            {
                complete = buffer.Read(frame.Path, (name, attributes, size, id) => Count(frame, state, name, attributes, size, id));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { complete = false; }
            if (complete) return;
            frame.Node.Unreadable = true;
            state.Unreadable++;
            if (state.UnreadableExamples.Count < MaximumUnreadableExamples) state.UnreadableExamples.Add(frame.Path);
        }

        private static void Count(Frame frame, State state, string name, FileAttributes attributes, long size, long id)
        {
            bool isFolder = (attributes & FileAttributes.Directory) != 0;
            if ((attributes & FileAttributes.ReparsePoint) != 0 && DuplicateFileFinder.IsLink(Path.Combine(frame.Path, name)))
            {
                state.Links++;
                return;
            }
            if (isFolder)
            {
                // Noch nie geöffnete Online-Ordner müsste Windows erst aus der Cloud holen.
                if ((attributes & RecallOnOpen) != 0) state.CloudFiles++;
                else frame.Pending.Add(name);
                return;
            }
            if ((attributes & (FileAttributes.Offline | RecallOnOpen | RecallOnDataAccess)) != 0)
            {
                state.CloudFiles++;
                return;
            }
            if (state.FileIds != null && id != 0 && size >= MinimumHardLinkSize)
            {
                if (state.FileIds.Contains(id))
                {
                    state.HardLinks++;
                    return;
                }
                if (state.FileIds.Count < MaximumFileIds) state.FileIds.Add(id);
            }
            state.Files++;
            state.Bytes += size;
            frame.Node.Files++;
            frame.Node.OwnFiles++;
            frame.Node.OwnSize += size;
            frame.Node.Size += size;
            if (state.Largest.Count < MaximumFiles) state.Largest.Enqueue(new DiskFile(Path.Combine(frame.Path, name), size), size);
            else if (state.Largest.TryPeek(out _, out long smallest) && size > smallest)
                state.Largest.EnqueueDequeue(new DiskFile(Path.Combine(frame.Path, name), size), size);
        }

        // Nur NTFS vergibt Dateinummern, die auf dem Laufwerk eindeutig bleiben.
        private static bool HasUniqueFileIds(string root)
        {
            try
            {
                return Path.GetPathRoot(root) is { Length: > 0 } drive && !drive.StartsWith(@"\\", StringComparison.Ordinal) &&
                       string.Equals(new DriveInfo(drive).DriveFormat, "NTFS", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
        }

        /// <summary>
        /// Liest Verzeichnislisten blockweise. Windows liefert dabei belegten Platz und
        /// Dateinummer gleich mit, sodass keine Datei einzeln geöffnet werden muss.
        /// </summary>
        private sealed class DirectoryBuffer : IDisposable
        {
            private const int Size = 64 * 1024;
            private const int FileIdBothDirectoryInfo = 10;
            private const int ErrorNoMoreFiles = 18;
            private const int ErrorNotSupported = 50;
            private const int ErrorInvalidParameter = 87;
            private const uint FileListDirectory = 1;
            private const uint BackupSemantics = 0x02000000;
            private readonly IntPtr _memory = Marshal.AllocHGlobal(Size);

            // false: Der Ordner ließ sich nicht oder nicht vollständig lesen.
            public bool Read(string path, Action<string, FileAttributes, long, long> entry)
            {
                using SafeFileHandle folder = CreateFile(ToExtendedPath(path), FileListDirectory,
                    FileShare.ReadWrite | FileShare.Delete, IntPtr.Zero, FileMode.Open, BackupSemantics, IntPtr.Zero);
                if (folder.IsInvalid) return false;
                bool first = true;
                while (GetFileInformationByHandleEx(folder, FileIdBothDirectoryInfo, _memory, Size))
                {
                    first = false;
                    int offset = 0;
                    while (true)
                    {
                        IntPtr item = _memory + offset;
                        int nameLength = Marshal.ReadInt32(item, 60);
                        string name = Marshal.PtrToStringUni(item + 104, nameLength / 2);
                        if (name is not ("." or ".."))
                            entry(name, (FileAttributes)Marshal.ReadInt32(item, 56), Marshal.ReadInt64(item, 48), Marshal.ReadInt64(item, 96));
                        int next = Marshal.ReadInt32(item);
                        if (next == 0) break;
                        offset += next;
                    }
                }
                int error = Marshal.GetLastWin32Error();
                if (error == ErrorNoMoreFiles) return true;
                // Manche Netzlaufwerke kennen diese Abfrage nicht.
                if (first && error is ErrorNotSupported or ErrorInvalidParameter) return ReadSimple(path, entry);
                return false;
            }

            private static bool ReadSimple(string path, Action<string, FileAttributes, long, long> entry)
            {
                foreach (FileSystemInfo item in new DirectoryInfo(path).EnumerateFileSystemInfos())
                    entry(item.Name, item.Attributes, item is FileInfo file ? file.Length : 0, 0);
                return true;
            }

            private static string ToExtendedPath(string path) =>
                path.StartsWith(@"\\?\", StringComparison.Ordinal) ? path
                : path.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + path[2..]
                : @"\\?\" + path;

            public void Dispose() => Marshal.FreeHGlobal(_memory);

            [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
            private static extern SafeFileHandle CreateFile(string path, uint access, FileShare share, IntPtr security,
                FileMode mode, uint flags, IntPtr template);

            [DllImport("kernel32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            private static extern bool GetFileInformationByHandleEx(SafeFileHandle file, int informationClass, IntPtr buffer, int size);
        }
    }
}
