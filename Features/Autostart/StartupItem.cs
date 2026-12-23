using System;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace WinVora
{
    internal enum StartupSource
    {
        UserRun,
        MachineRun,
        MachineRun32,
        UserFolder,
        MachineFolder,
        ScheduledTask
    }

    internal enum StartupToggleResult { Success, Failed, NotFound, Cancelled }

    /// <summary>
    /// Ein Autostart-Eintrag aus einer beliebigen Windows-Quelle. <see cref="Id"/> ist
    /// der Name in der Quelle: Registrierungswert, Dateiname oder Aufgabenpfad.
    /// </summary>
    internal sealed record StartupItem(
        StartupSource Source,
        string Id,
        string Name,
        string Command,
        bool Enabled,
        bool ReadOnly = false)
    {
        // Diese Quellen gelten für alle Benutzer und lassen sich nur mit
        // Administratorrechten ändern. Aufgaben entscheidet Windows einzeln.
        public bool AlwaysNeedsAdmin =>
            Source is StartupSource.MachineRun or StartupSource.MachineRun32 or StartupSource.MachineFolder;
    }

    internal static class StartupApproval
    {
        private const int ApprovalLength = 12;

        /// <summary>
        /// Erzeugt den Wert, den auch der Task-Manager schreibt: gerades erstes Byte
        /// für aktiv, ungerades für deaktiviert, danach der Zeitpunkt der Deaktivierung.
        /// </summary>
        public static byte[] Build(bool enabled, DateTime nowUtc, byte[]? previous)
        {
            byte state = previous is { Length: > 0 } ? (byte)(previous[0] & 0xFE) : (byte)2;
            if (state == 0) state = 2;
            var value = new byte[ApprovalLength];
            value[0] = enabled ? state : (byte)(state | 1);
            if (!enabled)
                BitConverter.GetBytes(nowUtc.ToFileTimeUtc()).CopyTo(value, 4);
            return value;
        }
    }

    internal sealed record StartupTaskInfo(bool StartsAutomatically, string Command);

    internal static class StartupTaskParser
    {
        /// <summary>Liest Start-Auslöser und Befehl aus der XML-Beschreibung einer Aufgabe.</summary>
        public static StartupTaskInfo? Parse(string? xml)
        {
            if (string.IsNullOrWhiteSpace(xml)) return null;
            try
            {
                XElement? root = XDocument.Parse(xml).Root;
                if (root == null) return null;
                XElement? triggers = Child(root, "Triggers");
                bool starts = triggers?.Elements().Any(trigger =>
                    trigger.Name.LocalName is "LogonTrigger" or "BootTrigger" &&
                    !string.Equals(Child(trigger, "Enabled")?.Value.Trim(), "false", StringComparison.OrdinalIgnoreCase)) == true;
                XElement? exec = Child(root, "Actions")?.Elements()
                    .FirstOrDefault(action => action.Name.LocalName == "Exec");
                string command = Child(exec, "Command")?.Value.Trim() ?? "";
                string arguments = Child(exec, "Arguments")?.Value.Trim() ?? "";
                if (command.Contains(' ') && !command.StartsWith('"')) command = $"\"{command}\"";
                return new StartupTaskInfo(starts, arguments.Length == 0 ? command : $"{command} {arguments}");
            }
            catch (XmlException)
            {
                return null;
            }
        }

        public static bool IsMicrosoftTask(string path) =>
            path.StartsWith(@"\Microsoft\", StringComparison.OrdinalIgnoreCase);

        private static XElement? Child(XElement? parent, string name) =>
            parent?.Elements().FirstOrDefault(element => element.Name.LocalName == name);
    }
}
