using System;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace WinVora
{
    // Lesbare Namen für Programmdateien und Store-Apps.
    internal static class ProgramNames
    {
        private static readonly ConcurrentDictionary<string, string> Known = new(StringComparer.OrdinalIgnoreCase);

        public static string ForFile(string path) => Known.GetOrAdd(path, static path =>
        {
            string name = Path.GetFileNameWithoutExtension(path);
            try
            {
                if (File.Exists(path) && FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim() is { Length: > 1 and <= 40 } label) return label;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception) { }
            // Von Discord bleiben nach einem Update nur alte Pfade übrig, dann zählt der Dateiname.
            return name.Length == 0 ? path : char.ToUpperInvariant(name[0]) + name[1..];
        });

        public static string ForPackage(string family) => Known.GetOrAdd(family, static family =>
        {
            try
            {
                string? label = new global::Windows.Management.Deployment.PackageManager().FindPackagesForUser("", family)
                    .Select(package => package.DisplayName).FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));
                if (label != null) return label;
            }
            catch (Exception ex) { Logger.LogErrorOnce("App-Namen lesen", ex); }
            string name = family.Split('_')[0];
            return name.Contains('.') ? name[(name.LastIndexOf('.') + 1)..] : name;
        });

        // Aus \Device\HarddiskVolume3\... wird C:\...
        public static string FromDevicePath(string path)
        {
            if (!path.StartsWith(@"\device\", StringComparison.OrdinalIgnoreCase)) return path;
            foreach (string drive in Environment.GetLogicalDrives())
            {
                var target = new StringBuilder(260);
                string letter = drive.TrimEnd('\\');
                if (QueryDosDevice(letter, target, target.Capacity) == 0) continue;
                string device = target + @"\";
                if (path.StartsWith(device, StringComparison.OrdinalIgnoreCase)) return letter + @"\" + path[device.Length..];
            }
            return path;
        }

        [DllImport("kernel32.dll", EntryPoint = "QueryDosDeviceW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int QueryDosDevice(string name, StringBuilder target, int length);
    }
}
