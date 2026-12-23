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
                ["Update.IneffectiveTitle"] = ("Updates ohne Wirkung", "Updates without effect"),
                ["Update.IneffectiveBadge"] = ("Version unverändert", "Version unchanged"),
                ["Update.IneffectiveDescription"] = (
                    "Das Update auf {1} lief am {2} durch, installiert ist aber weiterhin {0}. WinVora bietet es erst wieder an, wenn sich eine der Versionsnummern ändert.",
                    "The update to {1} ran on {2}, but {0} is still installed. WinVora will offer it again only when one of the version numbers changes."),
                ["Update.WaitingBadge"] = ("Neustart ausstehend", "Restart pending"),
                ["Update.WaitingDescription"] = (
                    "Das Update auf {1} wurde am {2} installiert und wird erst nach einem Windows-Neustart wirksam. Bis dahin meldet Windows noch {0}.",
                    "The update to {1} was installed on {2} and takes effect after a Windows restart. Until then, Windows still reports {0}."),
                ["Update.OfferAgain"] = ("Trotzdem wieder anbieten", "Offer again anyway"),
                ["Update.OfferAgainFor"] = ("Update für {0} wieder anbieten", "Offer the update for {0} again"),
                ["Update.NoOther"] = ("Keine weiteren Updates", "No other updates"),
                ["Update.NoOtherHint"] = ("Unten stehen Updates, die bereits liefen und die Version nicht geändert haben.", "Below are updates that already ran and did not change the version."),
                ["SelfUpdate.Installed"] = (
                    "WinVora wurde auf Version {0} aktualisiert.",
                    "WinVora was updated to version {0}."),
                ["SelfUpdate.Failed"] = (
                    "Das WinVora-Update auf {0} wurde nicht abgeschlossen. Du nutzt weiterhin Version {1}. Versuche es in den Einstellungen noch einmal.",
                    "The WinVora update to {0} was not completed. You are still using version {1}. Try again in Settings."),
                ["Settings.IntervalSecond"] = ("{0} Sekunde", "{0} second"),
                ["Settings.IntervalSeconds"] = ("{0} Sekunden", "{0} seconds"),
            };
    }
}
