using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetPcChangesTexts() =>
            new Dictionary<string, (string De, string En)>
            {
                ["PcChanges.StorageHogDetectedGrewBy"] = ("Speicherfresser erkannt: {0} ist um {1} gewachsen.", "Storage hog detected: {0} grew by {1}."),
                ["PcChanges.ChangesCouldNotBeChecked"] = ("Veränderungen konnten nicht geprüft werden", "Changes could not be checked"),
                ["PcChanges.BaselineSavedForNextComparison"] = ("Vergleichspunkt für den nächsten Start gespeichert", "Baseline saved for the next comparison"),
                ["PcChanges.NextStartWillShowChanges"] = ("Beim nächsten Start zeigt WinVora die Veränderungen an.", "The next start will show changes."),
                ["PcChanges.BaselineCreated"] = ("Vergleichspunkt erstellt", "Baseline created"),
                ["PcChanges.FromNextCheck"] = ("Ab nächster Prüfung", "From next check"),
                ["PcChanges.NoEarlierStateWasAvailable"] = ("Es war noch kein früherer Stand vorhanden.", "No earlier state was available."),
                ["PcChanges.NoComparisonYet"] = ("Noch kein Vergleich", "No comparison yet"),
                ["PcChanges.StorageGrowthWillBeVisible"] = (
                    "Speicherwachstum wird nach der nächsten Prüfung sichtbar.",
                    "Storage growth will be visible after the next check."),
                ["PcChanges.ComparedWith"] = ("Verglichen mit {0:g}", "Compared with {0:g}"),
                ["PcChanges.Installed"] = ("{0} installiert", "{0} installed"),
                ["PcChanges.Removed"] = ("{0} entfernt", "{0} removed"),
                ["PcChanges.Updated"] = ("{0} aktualisiert", "{0} updated"),
                ["PcChanges.NewStartupItems"] = ("{0} neue Autostarts", "{0} new startup items"),
                ["PcChanges.LessFree"] = ("{0} weniger frei", "{0} less free"),
                ["PcChanges.NoNotableChanges"] = ("Keine auffälligen Veränderungen", "No notable changes"),
                ["PcChanges.NoChanges"] = ("Keine Änderungen", "No changes"),
                ["PcChanges.Seen"] = ("Gesehen", "Seen"),
                ["PcChanges.Changes"] = ("{0} Änderungen", "{0} changes"),
                ["PcChanges.ChangesReviewed"] = ("Änderungen angesehen", "Changes reviewed"),
                ["PcChanges.RemovedLabel"] = ("Entfernt", "Removed"),
                ["PcChanges.UpdatedLabel"] = ("Aktualisiert", "Updated"),
                ["PcChanges.NewStartupItemsLabel"] = ("Neue Autostarts", "New startup items"),
                ["PcChanges.RemovedStartupItems"] = ("Entfernte Autostarts", "Removed startup items"),
                ["PcChanges.FreeSpace"] = ("Freier Speicher", "Free space"),
                ["PcChanges.NoAlert"] = ("Keine Warnung", "No alert"),
                ["PcChanges.NoStorageHogDetected"] = ("Kein Speicherfresser erkannt", "No storage hog detected"),
                ["PcChanges.NoWatchedFolderGrewBy"] = ("Keiner der überwachten Ordner ist um mehr als 1 GB gewachsen.", "No watched folder grew by more than 1 GB."),
                ["PcChanges.Alerts"] = ("{0} Warnungen", "{0} alerts"),
                ["PcChanges.FolderNoLongerExists"] = ("Der Ordner ist nicht mehr vorhanden.", "The folder no longer exists."),
                ["PcChanges.MarkChangesAsSeen"] = ("Änderungen als gesehen markieren", "Mark changes as seen"),
                ["PcChanges.ChangesMarkedAsSeen"] = ("Änderungen als gesehen markiert.", "Changes marked as seen."),
                ["PcChanges.OpenFolder"] = ("Ordner öffnen", "Open folder"),
                ["PcChanges.SinceLastCheckTotal"] = ("+{0} seit letzter Prüfung · {1} insgesamt", "+{0} since last check · {1} total"),
            };
    }
}
