using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetUpdateStrings() =>
            new Dictionary<string, (string De, string En)>
            {
                ["Update.ForceCloseTitle"] = ("Programm reagiert nicht", "App is not responding"),
                ["Update.ForceCloseMessage"] = (
                    "{0} konnte nicht normal geschlossen werden. Möchtest du das Programm jetzt zwangsweise beenden? Nicht gespeicherte Eingaben können verloren gehen.",
                    "{0} could not be closed normally. Do you want to force close it now? Unsaved work may be lost."),
                ["Update.ForceCloseAction"] = ("Zwangsweise beenden", "Force close"),
                ["Update.CloseCancelled"] = ("Das Programm wurde nicht beendet. Das Update wurde abgebrochen.", "The app was not closed. The update was cancelled."),
                ["Update.CloseFailed"] = ("{0} konnte nicht geschlossen werden. Schließe das Programm manuell und versuche es erneut.", "{0} could not be closed. Close the app manually and try again."),
                ["Update.IncomparableVersions"] = (
                    "{0}: Installiert ist {1}. WinGet nennt {2}, das ist die Nummer von Googles Installationsprogramm und kein neueres Update. Die App aktualisiert sich selbst über den Google Updater.",
                    "{0}: Version {1} is installed. WinGet lists {2}, which is the number of Google's installer and not a newer update. The app updates itself through Google Updater."),
                ["Settings.IntervalSecond"] = ("{0} Sekunde", "{0} second"),
                ["Settings.IntervalSeconds"] = ("{0} Sekunden", "{0} seconds"),
            };
    }
}
