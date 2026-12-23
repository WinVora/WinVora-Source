using Microsoft.Win32;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace WinVora
{
    internal static class RecycleBinService
    {
        private const string BucketKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket\Volume\";
        private const string PolicyKey = @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer";
        private const uint FoDelete = 3;
        private const ushort FofSilent = 0x0004, FofNoConfirmation = 0x0010, FofAllowUndo = 0x0040, FofWantNukeWarning = 0x4000;

        // Windows löscht ohne Papierkorb sonst endgültig. Solche Dateien fasst
        // WinVora deshalb gar nicht erst an.
        public static bool CanRecycle(string path, long size)
        {
            try
            {
                string? root = Path.GetPathRoot(Path.GetFullPath(path));
                if (root == null || root.StartsWith(@"\\", StringComparison.Ordinal) || path.Length >= 260) return false;
                if (new DriveInfo(root).DriveType != DriveType.Fixed) return false;
                foreach (RegistryKey hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
                {
                    using RegistryKey? policy = hive.OpenSubKey(PolicyKey);
                    if (policy?.GetValue("NoRecycleFiles") is int disabled && disabled != 0) return false;
                }

                var volume = new StringBuilder(64);
                if (!GetVolumeNameForVolumeMountPoint(root, volume, (uint)volume.Capacity)) return false;
                string name = volume.ToString();
                int start = name.IndexOf('{'), end = name.IndexOf('}');
                if (start < 0 || end < start) return false;
                using RegistryKey? bucket = Registry.CurrentUser.OpenSubKey(BucketKey + name[start..(end + 1)]);
                if (bucket?.GetValue("NukeOnDelete") is int nuke && nuke != 0) return false;
                return bucket?.GetValue("MaxCapacity") is not int capacity || size < capacity * 1024L * 1024L;
            }
            catch (Exception ex)
            {
                Logger.LogErrorOnce("Papierkorb prüfen", ex);
                return false;
            }
        }

        public static bool Recycle(string path)
        {
            int result = -1;
            bool aborted = true;
            // Shell-Funktionen brauchen einen STA-Thread.
            var thread = new Thread(() =>
            {
                var operation = new ShellFileOperation
                {
                    Function = FoDelete,
                    From = Path.GetFullPath(path) + "\0\0",
                    Flags = FofAllowUndo | FofNoConfirmation | FofSilent | FofWantNukeWarning
                };
                result = SHFileOperation(ref operation);
                aborted = operation.Aborted;
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (result != 0) Logger.Log($"In den Papierkorb verschieben fehlgeschlagen (Code 0x{result:X}).");
            return result == 0 && !aborted && !File.Exists(path) && !Directory.Exists(path);
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ShellFileOperation
        {
            public IntPtr Window;
            public uint Function;
            [MarshalAs(UnmanagedType.LPWStr)] public string From;
            [MarshalAs(UnmanagedType.LPWStr)] public string? To;
            public ushort Flags;
            [MarshalAs(UnmanagedType.Bool)] public bool Aborted;
            public IntPtr NameMappings;
            [MarshalAs(UnmanagedType.LPWStr)] public string? ProgressTitle;
        }

        [DllImport("shell32.dll", EntryPoint = "SHFileOperationW", CharSet = CharSet.Unicode)]
        private static extern int SHFileOperation(ref ShellFileOperation operation);

        [DllImport("kernel32.dll", EntryPoint = "GetVolumeNameForVolumeMountPointW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetVolumeNameForVolumeMountPoint(string mountPoint, StringBuilder volumeName, uint length);
    }
}
