using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetLeftoverStrings() =>
            new Dictionary<string, (string De, string En)>
            {
                ["Leftover.Search"] = ("Reste suchen", "Find leftovers"),
                ["Leftover.SearchFor"] = ("Reste von {0} suchen", "Find leftovers from {0}"),
                ["Leftover.SearchAgain"] = ("Erneut suchen", "Search again"),
                ["Leftover.SearchFailed"] = ("Die Suche nach Resten ist fehlgeschlagen. Details stehen im Protokoll.", "The search for leftovers failed. See the log for details."),
                ["Leftover.None"] = ("Keine eindeutigen Reste von {0} gefunden.", "No clear leftovers from {0} were found."),
                ["Leftover.Title"] = ("Mögliche Reste von {0}", "Possible leftovers from {0}"),
                ["Leftover.Intro"] = ("Wähle aus, was weg soll. Programmordner können Einstellungen, Profile oder Spielstände enthalten, sieh also vorher hinein.", "Choose what should go. Program folders can contain settings, profiles or saved games, so look inside first."),
                ["Leftover.StillRegistered"] = ("Das Programm ist noch in Windows eingetragen und könnte weiter benutzt werden. Deshalb zeigt WinVora die Funde nur an. Nutze zuerst die normale Deinstallation.", "The program is still registered in Windows and may still be in use, so WinVora only lists what it found. Use the normal uninstall first."),
                ["Leftover.KindInstallFolder"] = ("Installationsordner", "Installation folder"),
                ["Leftover.KindDataFolder"] = ("Programmdaten", "Program data"),
                ["Leftover.KindShortcut"] = ("Startmenü-Verknüpfung", "Start menu shortcut"),
                ["Leftover.KindAutostart"] = ("Autostart-Eintrag", "Startup entry"),
                ["Leftover.KindUninstallEntry"] = ("Eintrag in der Programmliste", "Entry in the program list"),
                ["Leftover.ReasonLine"] = ("{0} Zuordnung: {1}.", "{0} Match: {1}."),
                ["Leftover.ReasonInstallFolder"] = ("Diesen Ordner hat das Programm als Installationsort angegeben.", "The program registered this folder as its install location."),
                ["Leftover.ReasonProductFolder"] = ("Der Ordner heißt genau wie das Programm.", "The folder has exactly the same name as the program."),
                ["Leftover.ReasonPublisherFolder"] = ("Der Ordner heißt genau wie das Programm und liegt im Ordner des Herstellers.", "The folder has exactly the same name as the program and is inside the publisher’s folder."),
                ["Leftover.ReasonShortcutTarget"] = ("Das Ziel lag im Installationsordner und fehlt.", "Its target was in the installation folder and is missing."),
                ["Leftover.ReasonShortcutName"] = ("Die Verknüpfung heißt genau wie das Programm, ihr Ziel fehlt.", "The shortcut has exactly the same name as the program and its target is missing."),
                ["Leftover.ReasonAutostartTarget"] = ("Der Eintrag startet eine Datei aus dem Installationsordner.", "The entry starts a file from the installation folder."),
                ["Leftover.ReasonAutostartName"] = ("Der Eintrag heißt genau wie das Programm, seine Datei fehlt.", "The entry has exactly the same name as the program and its file is missing."),
                ["Leftover.ReasonUninstallEntry"] = ("Installationsordner und Deinstaller fehlen.", "The installation folder and uninstaller are missing."),
                ["Leftover.ConfidenceHigh"] = ("sehr wahrscheinlich", "very likely"),
                ["Leftover.ConfidenceMedium"] = ("wahrscheinlich, bitte prüfen", "likely, please check"),
                ["Leftover.BlockNameDiffers"] = ("Nur Anzeige: Der Ordner heißt anders als das Programm und könnte auch anderes enthalten.", "View only: the folder is named differently from the program and may contain other things."),
                ["Leftover.BlockNeedsAdministrator"] = ("Nur Anzeige: Der Eintrag gilt für alle Benutzer dieses PCs.", "View only: this entry applies to all users of this PC."),
                ["Leftover.CopyName"] = ("Namen kopieren", "Copy name"),
                ["Leftover.RemoveSelected"] = ("Auswahl entfernen", "Remove selected"),
                ["Leftover.Remove"] = ("Entfernen", "Remove"),
                ["Leftover.ConfirmTitle"] = ("Ausgewählte Reste entfernen?", "Remove selected leftovers?"),
                ["Leftover.ConfirmText"] = ("Ausgewählt: {0}, Programm: {1}", "Selected: {0}, program: {1}"),
                ["Leftover.ConfirmFiles"] = ("Ordner und Verknüpfungen kommen in den Papierkorb und lassen sich von dort wiederherstellen.", "Folders and shortcuts go to the Recycle Bin and can be restored from there."),
                ["Leftover.ConfirmRegistry"] = ("Registry-Einträge werden vorher als .reg-Datei gesichert. Ein Doppelklick auf die Datei stellt den Eintrag wieder her. Ordner: {0}", "Registry entries are saved as a .reg file first. Double-click the file to restore the entry. Folder: {0}"),
                ["Leftover.Busy"] = ("Gerade läuft noch eine Deinstallation. Versuche es danach erneut.", "An uninstall is still running. Try again afterwards."),
                ["Leftover.Removed"] = ("{0} von {1} Resten entfernt.", "{0} of {1} leftovers removed."),
                ["Leftover.ResultChanged"] = ("Mindestens ein Fund hat sich inzwischen geändert und blieb unberührt.", "At least one item has changed in the meantime and was left alone."),
                ["Leftover.ResultInUse"] = ("Aus mindestens einem Ordner läuft noch ein Programm.", "A program is still running from at least one folder."),
                ["Leftover.ResultNotRecyclable"] = ("Mindestens ein Fund passt nicht sicher in den Papierkorb und blieb deshalb liegen.", "At least one item could not safely go to the Recycle Bin and was left in place."),
                ["Leftover.ResultBackupFailed"] = ("Ein Registry-Eintrag ließ sich nicht sichern und blieb deshalb erhalten.", "A registry entry could not be backed up and was therefore kept."),
                ["Leftover.ResultFailed"] = ("Mindestens ein Fund ließ sich nicht entfernen, zum Beispiel wegen fehlender Rechte.", "At least one item could not be removed, for example due to missing permissions."),
            };
    }
}
