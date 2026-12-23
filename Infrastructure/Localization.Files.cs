using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetFileStrings() =>
            new Dictionary<string, (string De, string En)>
            {
                ["Restore.Setting"] = ("Vor Deinstallation und mehreren Updates einen Wiederherstellungspunkt anbieten", "Offer a restore point before uninstalling and before multiple updates"),
                ["Restore.Button"] = ("Wiederherstellungspunkt jetzt erstellen", "Create a restore point now"),
                ["Restore.Running"] = ("Wiederherstellungspunkt wird erstellt. Das kann einige Minuten dauern.", "Creating a restore point. This can take a few minutes."),
                ["Restore.Created"] = ("Der Wiederherstellungspunkt wurde erstellt.", "The restore point was created."),
                ["Restore.Recent"] = ("Windows hat keinen neuen Punkt angelegt, weil es schon einen aus der letzten Zeit gibt. Üblich ist höchstens einer in 24 Stunden.", "Windows did not create a new point because a recent one already exists. Usually only one is allowed every 24 hours."),
                ["Restore.Off"] = ("Der Computerschutz ist in Windows ausgeschaltet. Es wurde kein Wiederherstellungspunkt erstellt. Einschalten lässt er sich unter „Wiederherstellungspunkt erstellen“ in der Windows-Suche.", "System protection is turned off in Windows. No restore point was created. You can turn it on under “Create a restore point” in Windows Search."),
                ["Restore.Cancelled"] = ("Die Administratorabfrage wurde abgebrochen. Es wurde kein Wiederherstellungspunkt erstellt.", "The administrator prompt was cancelled. No restore point was created."),
                ["Restore.Failed"] = ("Windows konnte keinen Wiederherstellungspunkt erstellen. Details stehen im Protokoll.", "Windows could not create a restore point. See the log for details."),
                ["Restore.OfferTitle"] = ("Vorher einen Wiederherstellungspunkt erstellen?", "Create a restore point first?"),
                ["Restore.OfferText"] = ("Damit lassen sich Windows-Einstellungen und Programme später auf den jetzigen Stand zurücksetzen. Windows fragt dafür nach Administratorrechten.", "This lets you return Windows settings and programs to their current state later. Windows will ask for administrator rights."),
                ["Restore.OfferCreate"] = ("Erstellen und fortfahren", "Create and continue"),
                ["Restore.OfferSkip"] = ("Ohne fortfahren", "Continue without"),
                ["Restore.ProceedTitle"] = ("Ohne Wiederherstellungspunkt fortfahren?", "Continue without a restore point?"),
                ["Restore.Proceed"] = ("Trotzdem fortfahren", "Continue anyway"),
                ["Duplicates.Header"] = ("Doppelte Dateien", "Duplicate files"),
                ["Duplicates.Intro"] = ("Findet Dateien mit genau gleichem Inhalt. Windows- und Programmordner, versteckte Dateien und reine Online-Dateien aus OneDrive werden übersprungen. Entfernt wird nur, was hier ausgewählt und bestätigt wird, und nur in den Papierkorb.", "Finds files with exactly the same content. Windows and program folders, hidden files and online-only OneDrive files are skipped. Only files selected and confirmed here are removed, and only to the Recycle Bin."),
                ["Duplicates.NoFolder"] = ("Noch kein Ordner gewählt", "No folder selected yet"),
                ["Duplicates.ChooseFolder"] = ("Ordner wählen", "Choose folder"),
                ["Duplicates.SystemFolder"] = ("Windows- und Programmordner werden nicht durchsucht. Bitte einen anderen Ordner wählen.", "Windows and program folders are not searched. Please choose another folder."),
                ["Duplicates.MinimumSize"] = ("Mindestgröße", "Minimum size"),
                ["Duplicates.SizeAll"] = ("Alle Größen", "All sizes"),
                ["Duplicates.Size1"] = ("Ab 1 MB", "1 MB and larger"),
                ["Duplicates.Size100"] = ("Ab 100 MB", "100 MB and larger"),
                ["Duplicates.Start"] = ("Suche starten", "Start search"),
                ["Duplicates.Listing"] = ("Dateien werden erfasst: {0}", "Listing files: {0}"),
                ["Duplicates.Comparing"] = ("Inhalte werden verglichen: {0} von {1}", "Comparing contents: {0} of {1}"),
                ["Duplicates.None"] = ("Keine doppelten Dateien gefunden. {0} Dateien geprüft.", "No duplicate files found. {0} files checked."),
                ["Duplicates.Found"] = ("Gefundene Gruppen: {0} · doppelt belegt: {1} · geprüfte Dateien: {2}.", "Groups found: {0} · used by copies: {1} · files checked: {2}."),
                ["Duplicates.Skipped"] = ("{0} Dateien übersprungen.", "{0} files skipped."),
                ["Duplicates.Cancelled"] = ("Suche abgebrochen.", "Search cancelled."),
                ["Duplicates.Failed"] = ("Das hat nicht geklappt. Details stehen im Protokoll.", "That did not work. See the log for details."),
                ["Duplicates.SelectCopies"] = ("Kopien auswählen, älteste behalten", "Select copies, keep oldest"),
                ["Duplicates.ClearSelection"] = ("Auswahl aufheben", "Clear selection"),
                ["Duplicates.Remove"] = ("In den Papierkorb: {0} ({1})", "Move to Recycle Bin: {0} ({1})"),
                ["Duplicates.GroupTitle"] = ("{0} gleiche Dateien, je {1} · {2} doppelt belegt", "{0} identical files, {1} each · {2} used by copies"),
                ["Duplicates.More"] = ("Die {0} größten von {1} Gruppen werden angezeigt.", "Showing the {0} largest of {1} groups."),
                ["Duplicates.ConfirmTitle"] = ("Doppelte Dateien in den Papierkorb verschieben?", "Move duplicate files to the Recycle Bin?"),
                ["Duplicates.ConfirmText"] = ("{0} Dateien ({1}) kommen in den Papierkorb. Von jeder Gruppe bleibt mindestens eine Datei erhalten. Jede Datei wird unmittelbar vorher noch einmal geprüft.", "{0} files ({1}) will be moved to the Recycle Bin. At least one file of each group is kept. Each file is checked again right before it is moved."),
                ["Duplicates.ConfirmAction"] = ("Verschieben", "Move"),
                ["Duplicates.Removing"] = ("Doppelte Dateien werden geprüft und verschoben...", "Checking and moving duplicate files..."),
                ["Duplicates.Removed"] = ("{0} Dateien ({1}) in den Papierkorb verschoben.", "Moved {0} files ({1}) to the Recycle Bin."),
                ["Duplicates.ResultChanged"] = ("{0} wurden seit der Suche verändert und bleiben erhalten.", "{0} changed since the search and were kept."),
                ["Duplicates.ResultNoCopyLeft"] = ("{0} bleiben erhalten, weil keine gleiche Datei mehr da ist.", "{0} were kept because no identical file is left."),
                ["Duplicates.ResultNotRecyclable"] = ("{0} passen nicht in den Papierkorb und bleiben erhalten.", "{0} do not fit in the Recycle Bin and were kept."),
                ["Duplicates.ResultFailed"] = ("{0} konnten nicht verschoben werden.", "{0} could not be moved."),

                ["Duplicates.MovedDuplicateFilesToRecycle"] = (
                    "{0} doppelte Dateien in den Papierkorb verschoben ({1})",
                    "Moved {0} duplicate files to the Recycle Bin ({1})"),
            };
    }
}
