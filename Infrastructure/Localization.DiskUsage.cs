using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetDiskUsageStrings() =>
            new Dictionary<string, (string De, string En)>
            {
                ["Disk.Header"] = ("Speicherplatz-Übersicht", "Disk usage"),
                ["Disk.Intro"] = ("Zeigt, welche Ordner und Dateien den meisten Platz belegen. Klicke auf einen Ordner, um hineinzusehen. Hier wird nichts gelöscht, und reine Online-Dateien werden nicht heruntergeladen.", "Shows which folders and files take up the most space. Click a folder to look inside. Nothing is deleted here, and online-only files are not downloaded."),
                ["Disk.Target"] = ("Laufwerk oder Ordner", "Drive or folder"),
                ["Disk.Drive"] = ("{0} · {1} von {2} frei", "{0} · {1} of {2} free"),
                ["Disk.Start"] = ("Speicherplatz messen", "Measure disk usage"),
                ["Disk.Progress"] = ("{0:N0} Dateien in {1:N0} Ordnern gelesen · bisher {2}", "{0:N0} files in {1:N0} folders read · {2} so far"),
                ["Disk.Done"] = ("{0} in {1:N0} Dateien, gemessen in {2:0.#} Sekunden.", "{0} in {1:N0} files, measured in {2:0.#} seconds."),
                ["Disk.Partial"] = ("Abgebrochen, das Ergebnis ist unvollständig. Bis dahin: {0} in {1:N0} Dateien nach {2:0.#} Sekunden.", "Cancelled, the result is incomplete. So far: {0} in {1:N0} files after {2:0.#} seconds."),
                ["Disk.SkippedCloud"] = ("Nur online vorhandene Einträge: {0:N0}, nicht mitgezählt.", "Online-only items: {0:N0}, not counted."),
                ["Disk.SkippedHardLinks"] = ("Weitere Namen für bereits gezählte Dateien: {0:N0}, nur einmal gezählt.", "Additional names for files already counted: {0:N0}, counted only once."),
                ["Disk.SkippedLinks"] = ("Verknüpfte Ordner und Dateien: {0:N0}, übersprungen.", "Linked folders and files: {0:N0}, skipped."),
                ["Disk.Failed"] = ("Der Speicherplatz konnte nicht gemessen werden. Details stehen im Protokoll.", "Disk usage could not be measured. See the log for details."),
                ["Disk.Back"] = ("Eine Ebene zurück", "Up one level"),
                ["Disk.OwnFiles"] = ("Dateien direkt in diesem Ordner ({0:N0})", "Files directly in this folder ({0:N0})"),
                ["Disk.Smaller"] = ("Kleinere Ordner ({0:N0})", "Smaller folders ({0:N0})"),
                ["Disk.SizeShare"] = ("{0} · {1:0.#} %", "{0} · {1:0.#}%"),
                ["Disk.Empty"] = ("In diesem Ordner wurde nichts gefunden, das Platz belegt.", "Nothing that takes up space was found in this folder."),
                ["Disk.LargestFiles"] = ("Größte Dateien in diesem Ordner und darunter", "Largest files in this folder and below"),
                ["Disk.Unreadable"] = ("Nicht oder nur teilweise lesbar", "Not readable or only partly readable"),
                ["Disk.UnreadableCount"] = ("Nicht lesbare Ordner: {0:N0}", "Unreadable folders: {0:N0}"),
                ["Disk.UnreadableHint"] = ("Windows verweigert hier den Zugriff, meist zum Schutz von System- oder anderen Benutzerdaten. Ihre Größe fehlt in der Summe.", "Windows denies access here, usually to protect system data or other users’ data. Their size is missing from the total."),
                ["Disk.OpenExplorer"] = ("Im Explorer öffnen", "Open in Explorer"),
                ["Disk.CopyPath"] = ("Pfad kopieren", "Copy path"),
                ["Disk.PathCopied"] = ("Pfad kopiert.", "Path copied."),
                ["Disk.Gone"] = ("Der Eintrag ist nicht mehr vorhanden.", "The item no longer exists."),
            };
    }
}
