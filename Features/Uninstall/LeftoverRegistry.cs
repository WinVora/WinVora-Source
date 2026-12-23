using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace WinVora
{
    /// <summary>
    /// Registry-Teil der Restebereinigung. Schreibt nur unter HKEY_CURRENT_USER und
    /// nur, nachdem der Eintrag als .reg-Datei gesichert wurde.
    /// </summary>
    internal static class LeftoverRegistry
    {
        private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
        private static readonly string[] AutostartKeys =
        {
            @"Software\Microsoft\Windows\CurrentVersion\Run",
            @"Software\WinVora\DisabledStartup",
            @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"
        };

        public static string BackupFolder => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinVora", "RegistryBackups");

        public static LeftoverActions CreateActions() => new(
            IsInUse, RecycleBinService.CanRecycle, RecycleBinService.Recycle, BackUp, Remove);

        private static bool BackUp(Leftover item)
        {
            try
            {
                var text = new StringBuilder("Windows Registry Editor Version 5.00\r\n");
                bool any = false;
                if (item.Kind == LeftoverKind.UninstallEntry && IsPlainKeyName(item.Location))
                {
                    using RegistryKey? key = Registry.CurrentUser.OpenSubKey($@"{UninstallKey}\{item.Location}");
                    if (key != null) { AppendKey(text, key); any = true; }
                }
                else if (item.Kind == LeftoverKind.Autostart)
                {
                    foreach (string path in AutostartKeys)
                    {
                        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(path);
                        if (key?.GetValue(item.Location) == null) continue;
                        AppendValues(text, key, new[] { item.Location });
                        any = true;
                    }
                }
                if (!any) return false;
                Directory.CreateDirectory(BackupFolder);
                string content = text.ToString();
                string name = string.Concat(item.Location.Select(c => char.IsLetterOrDigit(c) || c is '-' or '.' ? c : '_'));
                string file = Path.Combine(BackupFolder,
                    $"{DateTime.Now:yyyyMMdd-HHmmss-fff}-{item.Kind}-{(name.Length > 60 ? name[..60] : name)}.reg");
                File.WriteAllText(file, content, Encoding.Unicode);
                // Ohne lesbare Sicherung wird nichts entfernt.
                return File.ReadAllText(file, Encoding.Unicode) == content;
            }
            catch (Exception ex)
            {
                Logger.LogError("Registry-Eintrag sichern", ex);
                return false;
            }
        }

        private static bool Remove(Leftover item)
        {
            if (item.Kind == LeftoverKind.Autostart) return AutostartService.RemoveEntry(new AutostartEntry(item.Location, "", false));
            if (item.Kind != LeftoverKind.UninstallEntry || !IsPlainKeyName(item.Location)) return false;
            using RegistryKey? parent = Registry.CurrentUser.OpenSubKey(UninstallKey, writable: true);
            if (parent == null) return false;
            parent.DeleteSubKeyTree(item.Location, throwOnMissingSubKey: false);
            using RegistryKey? remaining = parent.OpenSubKey(item.Location);
            return remaining == null;
        }

        // Ein leerer Name oder ein Trennzeichen würde einen anderen Schlüssel treffen.
        internal static bool IsPlainKeyName(string name) =>
            !string.IsNullOrWhiteSpace(name) && !name.Contains('\\') && !name.Contains('/');

        private static bool IsInUse(string folder)
        {
            foreach (Process process in Process.GetProcesses())
            {
                using (process)
                {
                    try
                    {
                        if (process.MainModule?.FileName is { } file && LeftoverScanner.IsInside(file, folder)) return true;
                    }
                    // Geschützte Prozesse verraten ihren Pfad nicht.
                    catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
                }
            }
            return false;
        }

        private static void AppendKey(StringBuilder text, RegistryKey key)
        {
            AppendValues(text, key, key.GetValueNames());
            foreach (string name in key.GetSubKeyNames())
            {
                using RegistryKey child = key.OpenSubKey(name) ?? throw new IOException("Unterschlüssel nicht lesbar.");
                AppendKey(text, child);
            }
        }

        private static void AppendValues(StringBuilder text, RegistryKey key, IEnumerable<string> names)
        {
            text.Append("\r\n[").Append(key.Name).Append("]\r\n");
            foreach (string name in names)
            {
                object value = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames)
                    ?? throw new IOException("Registry-Wert nicht lesbar.");
                text.Append(FormatValue(name, key.GetValueKind(name), value)).Append("\r\n");
            }
        }

        internal static string FormatValue(string name, RegistryValueKind kind, object value)
        {
            static string Escape(string text) => text.Replace("\\", "\\\\").Replace("\"", "\\\"");
            static string Hex(byte[] bytes) => string.Join(",", bytes.Select(item => item.ToString("x2", CultureInfo.InvariantCulture)));
            string left = name.Length == 0 ? "@" : $"\"{Escape(name)}\"";
            return left + "=" + kind switch
            {
                // Zeilenumbrüche kennt das Textformat nicht, deshalb dann hexadezimal.
                RegistryValueKind.String when ((string)value).IndexOfAny(new[] { '\r', '\n' }) < 0 => $"\"{Escape((string)value)}\"",
                RegistryValueKind.String => "hex(1):" + Hex(Encoding.Unicode.GetBytes((string)value + "\0")),
                RegistryValueKind.ExpandString => "hex(2):" + Hex(Encoding.Unicode.GetBytes((string)value + "\0")),
                RegistryValueKind.MultiString => "hex(7):" + Hex(Encoding.Unicode.GetBytes(string.Concat(((string[])value).Select(item => item + "\0")) + "\0")),
                RegistryValueKind.DWord => "dword:" + ((int)value).ToString("x8", CultureInfo.InvariantCulture),
                RegistryValueKind.QWord => "hex(b):" + Hex(BitConverter.GetBytes((long)value)),
                RegistryValueKind.Binary => "hex:" + Hex((byte[])value),
                RegistryValueKind.None => "hex(0):" + Hex(value as byte[] ?? Array.Empty<byte>()),
                _ => throw new NotSupportedException($"Registry-Typ {kind} lässt sich nicht sichern.")
            };
        }
    }
}
