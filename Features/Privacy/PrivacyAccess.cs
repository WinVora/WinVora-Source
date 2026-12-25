using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace WinVora
{
    internal enum PrivacyKind { Camera, Microphone, Location }

    // Zugriff ohne Endzeit bedeutet: Das Programm benutzt das Gerät gerade.
    internal sealed record PrivacyUse(string Id, bool Desktop, DateTime StartUtc, DateTime? StopUtc)
    {
        public bool InUse => StopUtc == null;
        public DateTime LastUtc => StopUtc ?? StartUtc;
    }

    internal sealed record PrivacyProgram(string Name, PrivacyUse Use);

    // Enabled gilt für alle Programme, DesktopEnabled nur für Desktop-Programme.
    internal sealed record PrivacyReport(PrivacyKind Kind, bool Enabled, bool DesktopEnabled, IReadOnlyList<PrivacyProgram> Programs);

    // Windows merkt sich selbst, wer Kamera, Mikrofon und Standort zuletzt benutzt hat.
    // WinVora liest das nur und ändert nichts daran.
    internal static class PrivacyAccess
    {
        private const string Store = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";

        internal static string KeyFor(PrivacyKind kind) => kind switch
        {
            PrivacyKind.Camera => "webcam",
            PrivacyKind.Microphone => "microphone",
            _ => "location"
        };

        public static string SettingsAddress(PrivacyKind kind) => "ms-settings:privacy-" + KeyFor(kind);

        public static IReadOnlyList<PrivacyReport> Read() => Enum.GetValues<PrivacyKind>().Select(Read).ToList();

        private static PrivacyReport Read(PrivacyKind kind)
        {
            var uses = new List<PrivacyUse>();
            bool enabled = true, desktop = true;
            foreach (RegistryKey root in new[] { Registry.CurrentUser, Registry.LocalMachine })
                try
                {
                    using RegistryKey? store = root.OpenSubKey(Store + KeyFor(kind));
                    if (store == null) continue;
                    enabled &= !IsDenied(store);
                    foreach (string name in store.GetSubKeyNames())
                    {
                        using RegistryKey? entry = store.OpenSubKey(name);
                        if (entry == null) continue;
                        if (name != "NonPackaged") { Add(uses, name, false, entry); continue; }
                        desktop &= !IsDenied(entry);
                        foreach (string path in entry.GetSubKeyNames())
                            using (RegistryKey? program = entry.OpenSubKey(path))
                                if (program != null) Add(uses, path.Replace('#', '\\'), true, program);
                    }
                }
                catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
                {
                    Logger.LogErrorOnce($"Datenschutz lesen ({kind})", ex);
                }
            return new PrivacyReport(kind, enabled, enabled && desktop, Merge(uses, NameOf));
        }

        private static bool IsDenied(RegistryKey key) => key.GetValue("Value") is "Deny";

        private static void Add(List<PrivacyUse> uses, string id, bool desktop, RegistryKey key)
        {
            if (ToUse(id, desktop, key.GetValue("LastUsedTimeStart"), key.GetValue("LastUsedTimeStop")) is { } use) uses.Add(use);
        }

        internal static PrivacyUse? ToUse(string id, bool desktop, object? start, object? stop)
        {
            if (start is not long from || from <= 0) return null;
            try
            {
                return new PrivacyUse(id, desktop, DateTime.FromFileTimeUtc(from),
                    stop is long until && until > 0 ? DateTime.FromFileTimeUtc(until) : null);
            }
            catch (ArgumentOutOfRangeException) { return null; }
        }

        // Programme wie Discord wechseln mit jeder Version den Ordner und stünden sonst mehrfach da.
        internal static IReadOnlyList<PrivacyProgram> Merge(IEnumerable<PrivacyUse> uses, Func<PrivacyUse, string> name) =>
            uses.Select(use => new PrivacyProgram(name(use), use))
                .GroupBy(program => program.Name, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.OrderByDescending(program => program.Use.InUse).ThenByDescending(program => program.Use.LastUtc).First())
                .OrderByDescending(program => program.Use.InUse).ThenByDescending(program => program.Use.LastUtc).ToList();

        private static string NameOf(PrivacyUse use) => use.Desktop ? ProgramNames.ForFile(use.Id) : ProgramNames.ForPackage(use.Id);
    }
}
