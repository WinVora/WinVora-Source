using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace WinVora
{
    internal static class ShortcutReader
    {
        // Liest nur das gespeicherte Ziel. Windows sucht dabei nicht nach verschobenen Dateien.
        public static string? ReadTarget(string path)
        {
            object? link = null;
            try
            {
                link = new ShellLink();
                ((IPersistFile)link).Load(path, 0);
                var target = new StringBuilder(1024);
                ((IShellLink)link).GetPath(target, target.Capacity, IntPtr.Zero, 4);
                string text = Environment.ExpandEnvironmentVariables(target.ToString());
                return text.Length > 0 ? text : null;
            }
            catch (Exception ex) when (ex is COMException or System.IO.IOException or UnauthorizedAccessException or InvalidCastException)
            {
                Logger.LogErrorOnce("Verknüpfung lesen", ex);
                return null;
            }
            finally
            {
                if (link != null) Marshal.FinalReleaseComObject(link);
            }
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        private class ShellLink { }

        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        private interface IShellLink
        {
            // Nur die erste Methode wird gebraucht, die übrigen folgen im Original danach.
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int capacity, IntPtr findData, uint flags);
        }
    }
}
