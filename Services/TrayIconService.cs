using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace WinVora
{
    internal enum TrayCommand { None = 0, Open = 1, CheckUpdates = 2, PcCheck = 3, Exit = 4, Panel = 5 }

    // Symbol im Infobereich über Shell_NotifyIcon. Ein eigenes unsichtbares
    // Fenster nimmt die Klicks entgegen. Es muss ein normales Fenster der
    // obersten Ebene sein: Reine Nachrichtenfenster bekommen weder
    // "TaskbarCreated" noch das Abmelden von Windows mitgeteilt.
    internal sealed class TrayIconService : IDisposable
    {
        private const string WindowClassName = "WinVoraTrayWindow";
        private const uint IconId = 1;
        private const int WmTrayCallback = 0x8000 + 1; // WM_APP + 1
        private const int WmNull = 0x0000;
        private const int WmQueryEndSession = 0x0011;
        private const int WmEndSession = 0x0016;
        private const int WmContextMenu = 0x007B;
        private const int NinSelect = 0x0400;
        private const int NinKeySelect = 0x0401;
        private const int NinBalloonUserClick = 0x0405;
        private const int EndSessionCloseApp = 0x0001;

        private const uint NimAdd = 0, NimModify = 1, NimDelete = 2, NimSetVersion = 4;
        private const uint NifMessage = 0x01, NifIcon = 0x02, NifTip = 0x04, NifInfo = 0x10, NifShowTip = 0x80;
        private const uint NotifyIconVersion4 = 4;
        private const uint NiifInfo = 0x01;

        private const uint MfString = 0x0000, MfSeparator = 0x0800;
        private const uint TpmRightButton = 0x0002, TpmNonotify = 0x0080, TpmReturnCmd = 0x0100;
        private const uint ImageIcon = 1, LrLoadFromFile = 0x0010;
        private const int SmCxSmIcon = 49, SmCySmIcon = 50;

        // Der Delegat muss so lange leben wie das Fenster, sonst räumt ihn die
        // Speicherbereinigung ab und Windows ruft ins Leere.
        private readonly WndProc _wndProc;
        private readonly Func<IReadOnlyList<(TrayCommand Command, string Text)>> _menuProvider;
        private readonly uint _taskbarCreatedMessage;
        private IntPtr _window;
        private IntPtr _icon;
        private string _tooltip = "WinVora";
        private bool _wanted;
        private bool _disposed;

        public event Action<TrayCommand>? CommandInvoked;

        // true: Windows beendet die Sitzung oder ein Installer schließt WinVora.
        // false: Das Abmelden wurde wieder abgebrochen.
        public event Action<bool>? SessionEnding;

        // Der Neustart-Manager (Installer) erwartet, dass sich die App selbst beendet.
        public event Action? CloseRequestedByInstaller;

        public bool IsVisible { get; private set; }

        public TrayIconService(Func<IReadOnlyList<(TrayCommand Command, string Text)>> menuProvider)
        {
            _menuProvider = menuProvider;
            _wndProc = WindowProcedure;
            _taskbarCreatedMessage = RegisterWindowMessage("TaskbarCreated");
        }

        public bool Show(string tooltip)
        {
            if (_disposed) return false;
            _tooltip = tooltip.Length > 127 ? tooltip[..127] : tooltip;
            _wanted = true;
            if (!EnsureWindow()) return false;
            if (IsVisible)
            {
                var update = CreateData(NifTip | NifShowTip);
                ShellNotifyIcon(NimModify, ref update);
                return true;
            }
            return AddIcon();
        }

        // Lage des Symbols auf dem Bildschirm, auch wenn es im ausgeklappten Bereich steckt.
        public Windows.Graphics.RectInt32? GetIconArea()
        {
            if (!IsVisible) return null;
            var icon = new NotifyIconIdentifier { Size = (uint)Marshal.SizeOf<NotifyIconIdentifier>(), Window = _window, Id = IconId };
            return ShellNotifyIconGetRect(ref icon, out NativeRect area) == 0
                ? new Windows.Graphics.RectInt32(area.Left, area.Top, area.Right - area.Left, area.Bottom - area.Top) : null;
        }

        public void Hide()
        {
            _wanted = false;
            RemoveIcon();
        }

        public bool ShowNotification(string title, string text)
        {
            if (!IsVisible) return false;
            var data = CreateData(NifInfo);
            data.InfoTitle = title.Length > 63 ? title[..63] : title;
            data.Info = text.Length > 255 ? text[..255] : text;
            data.InfoFlags = NiifInfo;
            return ShellNotifyIcon(NimModify, ref data);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _wanted = false;
            RemoveIcon();
            _disposed = true;
            if (_window != IntPtr.Zero)
            {
                DestroyWindow(_window);
                _window = IntPtr.Zero;
                UnregisterClass(WindowClassName, GetModuleHandle(null));
            }
            if (_icon != IntPtr.Zero)
            {
                DestroyIcon(_icon);
                _icon = IntPtr.Zero;
            }
        }

        private bool EnsureWindow()
        {
            if (_window != IntPtr.Zero) return true;
            IntPtr instance = GetModuleHandle(null);
            var windowClass = new WindowClass
            {
                Procedure = Marshal.GetFunctionPointerForDelegate(_wndProc),
                Instance = instance,
                ClassName = WindowClassName
            };
            RegisterClass(ref windowClass);
            _window = CreateWindowEx(0, WindowClassName, "WinVora", 0, 0, 0, 0, 0,
                IntPtr.Zero, IntPtr.Zero, instance, IntPtr.Zero);
            if (_window == IntPtr.Zero)
            {
                Logger.Log($"Tray-Fenster konnte nicht erstellt werden (Fehler {Marshal.GetLastWin32Error()}).");
                return false;
            }
            // Läuft WinVora mit Administratorrechten, würde Windows die Meldung
            // des normalen Explorers sonst herausfiltern.
            ChangeWindowMessageFilterEx(_window, _taskbarCreatedMessage, 1, IntPtr.Zero);

            string iconPath = Path.Combine(AppContext.BaseDirectory, "app.ico");
            _icon = LoadImage(IntPtr.Zero, iconPath, ImageIcon,
                GetSystemMetrics(SmCxSmIcon), GetSystemMetrics(SmCySmIcon), LrLoadFromFile);
            if (_icon == IntPtr.Zero)
                Logger.Log("Tray-Symbolbild konnte nicht geladen werden.");
            return true;
        }

        private bool AddIcon()
        {
            var data = CreateData(NifMessage | NifIcon | NifTip | NifShowTip);
            IsVisible = ShellNotifyIcon(NimAdd, ref data);
            if (!IsVisible)
            {
                // Kurz nach der Anmeldung antwortet die Taskleiste manchmal noch
                // nicht. "TaskbarCreated" holt das Symbol dann später nach.
                Logger.Log("Tray-Symbol konnte nicht angezeigt werden.");
                return false;
            }
            data.Version = NotifyIconVersion4;
            ShellNotifyIcon(NimSetVersion, ref data);
            return true;
        }

        private void RemoveIcon()
        {
            if (!IsVisible) return;
            var data = CreateData(0);
            ShellNotifyIcon(NimDelete, ref data);
            IsVisible = false;
        }

        private NotifyIconData CreateData(uint flags) => new()
        {
            Size = (uint)Marshal.SizeOf<NotifyIconData>(),
            Window = _window,
            Id = IconId,
            Flags = flags,
            CallbackMessage = WmTrayCallback,
            Icon = _icon,
            Tip = _tooltip,
            Info = "",
            InfoTitle = ""
        };

        private IntPtr WindowProcedure(IntPtr window, uint message, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (message == _taskbarCreatedMessage && _taskbarCreatedMessage != 0)
                {
                    // Der Explorer wurde neu gestartet und kennt das Symbol nicht mehr.
                    // Windows meldet das auch nach einer Skalierungsänderung, dann
                    // ist das alte Symbol noch da und muss zuerst weg.
                    RemoveIcon();
                    if (_wanted) AddIcon();
                    return IntPtr.Zero;
                }

                switch ((int)message)
                {
                    case WmTrayCallback:
                        HandleIconEvent((int)(lParam.ToInt64() & 0xFFFF), wParam);
                        return IntPtr.Zero;
                    case WmQueryEndSession:
                        SessionEnding?.Invoke(true);
                        return new IntPtr(1);
                    case WmEndSession:
                        bool ending = wParam != IntPtr.Zero;
                        SessionEnding?.Invoke(ending);
                        if (ending)
                        {
                            RemoveIcon();
                            if ((lParam.ToInt64() & EndSessionCloseApp) != 0) CloseRequestedByInstaller?.Invoke();
                        }
                        return IntPtr.Zero;
                }
            }
            catch (Exception ex)
            {
                // Eine Ausnahme darf nie in den Windows-Code zurücklaufen.
                Logger.LogError("Tray-Nachricht verarbeiten", ex);
            }
            return DefWindowProc(window, message, wParam, lParam);
        }

        private void HandleIconEvent(int eventId, IntPtr position)
        {
            switch (eventId)
            {
                case NinSelect:
                case NinKeySelect:
                    CommandInvoked?.Invoke(TrayCommand.Panel);
                    break;
                case NinBalloonUserClick:
                    CommandInvoked?.Invoke(TrayCommand.Open);
                    break;
                case WmContextMenu:
                    long packed = position.ToInt64();
                    ShowMenu((short)(packed & 0xFFFF), (short)((packed >> 16) & 0xFFFF));
                    break;
            }
        }

        private void ShowMenu(int x, int y)
        {
            IntPtr menu = CreatePopupMenu();
            if (menu == IntPtr.Zero) return;
            int selected;
            try
            {
                foreach (var (command, text) in _menuProvider())
                {
                    if (command == TrayCommand.None) AppendMenu(menu, MfSeparator, UIntPtr.Zero, null);
                    else AppendMenu(menu, MfString, new UIntPtr((uint)command), text);
                }
                // Ohne Vordergrundfenster bliebe das Menü nach einem Klick daneben offen.
                SetForegroundWindow(_window);
                selected = TrackPopupMenuEx(menu, TpmRightButton | TpmNonotify | TpmReturnCmd, x, y, _window, IntPtr.Zero);
                PostMessage(_window, WmNull, IntPtr.Zero, IntPtr.Zero);
            }
            finally { DestroyMenu(menu); }

            if (Enum.IsDefined((TrayCommand)selected) && selected != 0)
                CommandInvoked?.Invoke((TrayCommand)selected);
        }

        private delegate IntPtr WndProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WindowClass
        {
            public uint Style;
            public IntPtr Procedure;
            public int ClassExtra;
            public int WindowExtra;
            public IntPtr Instance;
            public IntPtr Icon;
            public IntPtr Cursor;
            public IntPtr Background;
            [MarshalAs(UnmanagedType.LPWStr)] public string? MenuName;
            [MarshalAs(UnmanagedType.LPWStr)] public string ClassName;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NotifyIconData
        {
            public uint Size;
            public IntPtr Window;
            public uint Id;
            public uint Flags;
            public uint CallbackMessage;
            public IntPtr Icon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
            public uint State;
            public uint StateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
            public uint Version;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
            public uint InfoFlags;
            public Guid Item;
            public IntPtr BalloonIcon;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NotifyIconIdentifier
        {
            public uint Size;
            public IntPtr Window;
            public uint Id;
            public Guid Item;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left, Top, Right, Bottom;
        }

        [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconGetRect")]
        private static extern int ShellNotifyIconGetRect(ref NotifyIconIdentifier icon, out NativeRect area);

        [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShellNotifyIcon(uint message, ref NotifyIconData data);

        [DllImport("user32.dll", EntryPoint = "RegisterClassW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern ushort RegisterClass(ref WindowClass windowClass);

        [DllImport("user32.dll", EntryPoint = "UnregisterClassW", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnregisterClass(string className, IntPtr instance);

        [DllImport("user32.dll", EntryPoint = "CreateWindowExW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowEx(uint extendedStyle, string className, string windowName, uint style,
            int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr parameter);

        [DllImport("user32.dll", EntryPoint = "DefWindowProcW")]
        private static extern IntPtr DefWindowProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyWindow(IntPtr window);

        [DllImport("user32.dll", EntryPoint = "RegisterWindowMessageW", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessage(string text);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ChangeWindowMessageFilterEx(IntPtr window, uint message, uint action, IntPtr changeInfo);

        [DllImport("user32.dll", EntryPoint = "LoadImageW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadImage(IntPtr instance, string name, uint type, int width, int height, uint flags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyIcon(IntPtr icon);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        [DllImport("user32.dll")]
        private static extern IntPtr CreatePopupMenu();

        [DllImport("user32.dll", EntryPoint = "AppendMenuW", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AppendMenu(IntPtr menu, uint flags, UIntPtr id, string? text);

        [DllImport("user32.dll")]
        private static extern int TrackPopupMenuEx(IntPtr menu, uint flags, int x, int y, IntPtr window, IntPtr parameters);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyMenu(IntPtr menu);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetForegroundWindow(IntPtr window);

        [DllImport("user32.dll", EntryPoint = "PostMessageW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string? moduleName);
    }
}
