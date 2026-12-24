using System;
using System.Linq;
using System.Runtime.InteropServices;

namespace WinVora
{
    // Begrüßung nach der Uhr des PCs, wenn möglich mit dem Vornamen aus dem
    // Windows-Konto. Der Name bleibt auf dem PC und wird nirgends gespeichert.
    internal static class Greeting
    {
        private static readonly Lazy<string> WindowsName = new(() => PickName(ReadFullName(), Environment.UserName));
        private static readonly string[] NotNames =
            ["admin", "administrator", "user", "benutzer", "gast", "guest", "owner", "besitzer", "test", "windows", "desktop", "laptop", "home", "office"];

        public static string TextFor(DateTime now, bool withName)
        {
            string greeting = Localization.T(KeyFor(now.Hour));
            string name = withName ? WindowsName.Value : "";
            return name.Length == 0 ? greeting : $"{greeting}, {name}";
        }

        public static string KeyFor(int hour) => hour switch
        {
            >= 5 and < 11 => "Dash.GoodMorning",
            >= 11 and < 14 => "Dash.GoodNoon",
            >= 14 and < 18 => "Dash.GoodDay",
            _ => "Dash.GoodEvening"
        };

        // Der Anzeigename des Kontos geht vor. Der Anmeldename zählt nur, wenn er wie
        // ein Name aussieht, denn oft ist er ein Kürzel oder eine gekürzte Adresse.
        internal static string PickName(string? fullName, string? userName)
        {
            string full = (fullName ?? "").Trim();
            // Firmenkonten schreiben oft „Nachname, Vorname“.
            if (full.Split(',') is [_, var after, ..] && after.Trim().Length > 0) full = after.Trim();
            string first = full.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
            if (LooksLikeName(first)) return Capitalize(first);
            string user = (userName ?? "").Trim();
            return LooksLikeName(user) ? Capitalize(user) : "";
        }

        private static bool LooksLikeName(string text) =>
            text.Length is >= 2 and <= 20 && char.IsLetter(text[0]) && char.IsLetter(text[^1]) &&
            text.All(letter => char.IsLetter(letter) || letter is '-' or '\'' or '’') &&
            (text.Length < 3 || text.Any(letter => "aeiouyäöüáàâãåéèêëíìîïóòôõøúùûæœ".Contains(char.ToLowerInvariant(letter))) || text.Any(letter => letter > 0x24F)) &&
            !NotNames.Contains(text.ToLowerInvariant());

        private static string Capitalize(string name) =>
            name.Any(char.IsUpper) && name.Any(char.IsLower) ? name
            : string.Join('-', name.Split('-').Select(part => part.Length == 0 ? part : char.ToUpper(part[0]) + part[1..].ToLower()));

        private static string? ReadFullName()
        {
            IntPtr buffer = IntPtr.Zero;
            try
            {
                if (NetUserGetInfo(null, Environment.UserName, 10, out buffer) == 0)
                {
                    string? name = Marshal.PtrToStructure<UserInfo10>(buffer).FullName;
                    if (!string.IsNullOrWhiteSpace(name)) return name;
                }
                // Firmen- und Schulkonten stehen nicht in der Benutzerliste des PCs.
                var text = new char[256];
                uint length = (uint)text.Length;
                const int nameDisplay = 3;
                return GetUserNameEx(nameDisplay, text, ref length) ? new string(text, 0, (int)length).TrimEnd('\0') : null;
            }
            catch (Exception ex)
            {
                Logger.LogErrorOnce("Anzeigenamen des Kontos lesen", ex);
                return null;
            }
            finally
            {
                if (buffer != IntPtr.Zero) _ = NetApiBufferFree(buffer);
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct UserInfo10
        {
            [MarshalAs(UnmanagedType.LPWStr)] public string Name;
            [MarshalAs(UnmanagedType.LPWStr)] public string Comment;
            [MarshalAs(UnmanagedType.LPWStr)] public string UserComment;
            [MarshalAs(UnmanagedType.LPWStr)] public string FullName;
        }

        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int NetUserGetInfo(string? server, string user, int level, out IntPtr buffer);

        [DllImport("netapi32.dll")]
        private static extern int NetApiBufferFree(IntPtr buffer);

        [DllImport("secur32.dll", EntryPoint = "GetUserNameExW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool GetUserNameEx(int format, [Out] char[] name, ref uint length);
    }
}
