using System;
using System.Runtime.InteropServices;

namespace WinVora
{
    // Erkennt Spiele, Filme und Präsentationen daran, dass sie den ganzen Bildschirm füllen.
    internal static class PlayDetector
    {
        private const int Busy = 2, FullScreenGame = 3, Presentation = 4;

        public static bool IsPlaying() =>
            SHQueryUserNotificationState(out int state) == 0 && state is Busy or FullScreenGame or Presentation || CoversScreen(GetForegroundWindow());

        // Randlose Spielfenster meldet Windows nicht immer selbst.
        private static bool CoversScreen(IntPtr window)
        {
            if (window == IntPtr.Zero || window == GetShellWindow() || IsZoomed(window)) return false;
            var name = new char[32];
            string windowClass = new(name, 0, GetClassName(window, name, name.Length));
            if (windowClass is "Progman" or "WorkerW" || !GetWindowRect(window, out Rect area)) return false;
            var screen = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            return GetMonitorInfo(MonitorFromWindow(window, 2), ref screen) && Covers(area, screen.Monitor);
        }

        internal static bool Covers(Rect window, Rect screen) =>
            window.Left <= screen.Left && window.Top <= screen.Top && window.Right >= screen.Right && window.Bottom >= screen.Bottom;

        [StructLayout(LayoutKind.Sequential)]
        internal struct Rect { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo { public int Size; public Rect Monitor, Work; public uint Flags; }

        [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr window);
        [DllImport("user32.dll", EntryPoint = "GetClassNameW", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, [Out] char[] name, int length);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect area);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    }
}
