using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetSettingsFileStrings() =>
            new Dictionary<string, (string De, string En)>
            {
                ["SettingsFile.Restored"] = ("Die Einstellungsdatei war beschädigt. WinVora hat deine Einstellungen und den Verlauf aus der letzten Sicherung wiederhergestellt.", "The settings file was damaged. WinVora restored your settings and history from the last backup."),
                ["SettingsFile.Defaults"] = ("Die Einstellungsdatei war beschädigt und es gab keine brauchbare Sicherung. WinVora verwendet die Standardwerte, die beschädigte Datei bleibt aufgehoben.", "The settings file was damaged and there was no usable backup. WinVora is using the defaults and kept the damaged file."),
                ["SettingsFile.Unavailable"] = ("Die Einstellungsdatei ist gerade gesperrt. Damit nichts verloren geht, speichert WinVora Änderungen erst nach einem Neustart wieder.", "The settings file is currently locked. To avoid losing anything, WinVora will only save changes again after a restart."),
            };
    }
}
