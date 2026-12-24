using System.Collections.Generic;

namespace WinVora;

public static partial class Localization
{
    private static IReadOnlyDictionary<string, (string De, string En)> GetProcessStrings() =>
        new Dictionary<string, (string De, string En)>
        {
            ["Nav.Processes"] = ("Prozesse", "Processes"),
            ["Processes.Loading"] = ("Prozesse werden gemessen...", "Measuring processes..."),
            ["Processes.NetworkNote"] = ("Datenträger zählt alle Datei- und Gerätezugriffe. Netzwerk zählt offene TCP-Verbindungen, keine Geschwindigkeit.", "Disk counts all file and device access. Network counts open TCP connections, not speed."),
            ["Processes.Search"] = ("Prozess suchen...", "Search process..."),
            ["Processes.LivePause"] = ("Live pausieren", "Pause live view"),
            ["Processes.LiveResume"] = ("Live fortsetzen", "Resume live view"),
            ["Processes.Refresh"] = ("Jetzt aktualisieren", "Refresh now"),
            ["Processes.Summary"] = ("{0} Programme · {1} Prozesse · {2} auffällig · Stand {3}", "{0} programs · {1} processes · {2} notable · as of {3}"),
            ["Processes.EmptyTitle"] = ("Keine Prozesse gefunden", "No processes found"),
            ["Processes.EmptyDetail"] = ("Passe die Suche an oder aktualisiere die Messung.", "Adjust the search or refresh the measurement."),
            ["Processes.Details"] = ("Details", "Details"),
            ["Processes.Cpu"] = ("CPU", "CPU"),
            ["Processes.Ram"] = ("RAM", "RAM"),
            ["Processes.Disk"] = ("Datenträger", "Disk"),
            ["Processes.Network"] = ("Netzwerk", "Network"),
            ["Processes.ReasonCpu"] = ("hohe CPU-Nutzung", "high CPU usage"),
            ["Processes.ReasonRam"] = ("hoher RAM-Verbrauch", "high memory usage"),
            ["Processes.ReasonDisk"] = ("starke Datenträgeraktivität", "heavy disk activity"),
            ["Processes.ReasonNetwork"] = ("viele Netzwerkverbindungen", "many network connections"),
            ["Processes.ReasonFallback"] = ("überdurchschnittliche Aktivität", "above-average activity"),
            ["Processes.Pid"] = ("PID {0}", "PID {0}"),
            ["Processes.SortLabel"] = ("Prozesse sortieren", "Sort processes"),
            ["Processes.Sort.Activity"] = ("Sortierung: Gesamtaktivität", "Sort: overall activity"),
            ["Processes.Sort.Cpu"] = ("Sortierung: CPU", "Sort: CPU"),
            ["Processes.Sort.Ram"] = ("Sortierung: RAM", "Sort: memory"),
            ["Processes.Sort.Disk"] = ("Sortierung: Datenträger", "Sort: disk"),
            ["Processes.Sort.Network"] = ("Sortierung: Netzwerk", "Sort: network"),
            ["Processes.Sort.Name"] = ("Sortierung: Name", "Sort: name"),
            ["Processes.DetailsTitle"] = ("Prozessdetails", "Process details"),
            ["Processes.Name"] = ("Name", "Name"),
            ["Processes.Path"] = ("Dateipfad", "File path"),
            ["Processes.Publisher"] = ("Hersteller", "Publisher"),
            ["Processes.Description"] = ("Beschreibung", "Description"),
            ["Processes.Version"] = ("Version", "Version"),
            ["Processes.Unavailable"] = ("Nicht zugänglich", "Not accessible"),
            ["Processes.OpenLocation"] = ("Dateipfad öffnen", "Open file location"),
            ["Processes.ResearchOnline"] = ("Online recherchieren", "Research online"),
            ["Processes.Terminate"] = ("Prozess beenden", "End process"),
            ["Processes.Close"] = ("Schließen", "Close"),
            ["Processes.TerminateConfirmTitle"] = ("Prozess wirklich beenden?", "End this process?"),
            ["Processes.TerminateConfirmMessage"] = ("{0} wird sofort beendet. Nicht gespeicherte Daten in diesem Programm können verloren gehen.", "{0} will close immediately. Unsaved data in this program may be lost."),
            ["Processes.Terminated"] = ("{0} wurde beendet.", "{0} was ended."),
            ["Processes.AlreadyExited"] = ("Der Prozess läuft bereits nicht mehr.", "The process is no longer running."),
            ["Processes.IdentityChanged"] = ("Der Prozess hat sich inzwischen geändert. Die Aktion wurde sicherheitshalber abgebrochen.", "The process changed in the meantime. The action was cancelled for safety."),
            ["Processes.Protected"] = ("Dieser Windows- oder WinVora-Prozess kann hier nicht beendet werden.", "This Windows or WinVora process cannot be ended here."),
            ["Processes.AccessDenied"] = ("Windows hat das Beenden dieses Prozesses verweigert.", "Windows denied permission to end this process."),
            ["Processes.TerminateFailed"] = ("Der Prozess konnte nicht beendet werden.", "The process could not be ended."),
            ["Processes.DetailsUnavailable"] = ("Der Prozess läuft nicht mehr oder wurde neu gestartet.", "The process is no longer running or was restarted."),
            ["Processes.OpenFailed"] = ("Der Dateipfad konnte nicht geöffnet werden.", "The file location could not be opened."),
            ["Processes.ResearchFailed"] = ("Die Onlinesuche konnte nicht geöffnet werden.", "The online search could not be opened."),
            ["Processes.LoadFailed"] = ("Die Prozessanalyse konnte nicht geladen werden.", "The process analysis could not be loaded.")
        };
}
