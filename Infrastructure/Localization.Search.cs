using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetSearchStrings() =>
            new Dictionary<string, (string De, string En)>
            {
                ["Search.Title"] = ("Suchen", "Search"),
                ["Search.Shortcut"] = ("Strg+K", "Ctrl+K"),
                ["Search.Placeholder"] = ("Seite, Funktion, Einstellung oder Programm", "Page, action, setting or program"),
                ["Search.Hint"] = ("↑ ↓ auswählen  ·  Eingabe öffnen  ·  Esc schließen", "↑ ↓ select  ·  Enter open  ·  Esc close"),
                ["Search.NoResults"] = ("Nichts gefunden", "Nothing found"),
                ["Search.NoResultsHint"] = ("Durchsucht werden Seiten, Funktionen, Einstellungen sowie bereits geladene Programme und Updates.", "Pages, actions, settings and already loaded programs and updates are searched."),
                ["Search.NoPrograms"] = ("Kein passendes Programm", "No matching program"),
                ["Search.NoUpdates"] = ("Kein passendes Update", "No matching update"),
                ["Search.TryOther"] = ("Einen anderen Begriff eingeben oder die Suche leeren.", "Try another term or clear the search."),
                ["Search.Page"] = ("Seite", "Page"),
                ["Search.Function"] = ("Funktion", "Action"),
                ["Search.Setting"] = ("Einstellung", "Setting"),
                ["Search.Update"] = ("Update", "Update"),
                ["Search.Program"] = ("Programm", "Program"),
                ["Nav.GroupPrograms"] = ("Programme", "Programs"),
                ["Nav.GroupPc"] = ("Dieser PC", "This PC"),
                ["Nav.UpdateAvailable"] = ("{0}, WinVora-Update verfügbar", "{0}, WinVora update available"),
                ["Nav.Selected"] = ("Ausgewählt", "Selected"),
                ["PageHint.Dashboard"] = ("Zustand und Auslastung dieses PCs auf einen Blick", "Health and usage of this PC at a glance"),
                ["PageHint.Changes"] = ("Vergleich mit der vorherigen Prüfung", "Comparison with the previous check"),
                ["PageHint.Performance"] = ("Wichtige Bereiche in einem Durchlauf prüfen", "Check important areas in one go"),
                ["PageHint.Processes"] = ("Was den PC gerade beschäftigt", "What is keeping the PC busy right now"),
                ["Dash.OpenCard"] = ("Öffnen  →", "Open  →"),
                ["Dash.TitleSecurity"] = ("Sicherheit prüfen", "Check security"),
                ["Dash.TitleSecurityUnknown"] = ("Sicherheit nicht prüfbar", "Security not verifiable"),
                ["Dash.TitleLowSpace"] = ("Wenig Speicherplatz frei", "Low disk space"),
                ["Dash.TitleOneUpdate"] = ("1 Update verfügbar", "1 update available"),
                ["Dash.TitleUpdates"] = ("{0} Updates verfügbar", "{0} updates available"),
                ["Dash.TitleUnchecked"] = ("Updates nicht geprüft", "Updates not checked"),
                ["Dash.ActionUpdates"] = ("Updates ansehen", "View updates"),
                ["Dash.ActionCheck"] = ("Jetzt prüfen", "Check now"),
                ["Dash.ActionSecurity"] = ("Details ansehen", "View details"),
                ["Dash.ActionSpace"] = ("Speicher freigeben", "Free up space"),
                ["Dash.DetailNoUpdates"] = ("Keine Updates", "No updates"),
                ["Dash.DetailSecurityActive"] = ("Sicherheit aktiv", "Security active"),
                ["Dash.DetailFree"] = ("{0} frei", "{0} free"),
                ["Dash.DiskFreeOf"] = ("{0} frei von {1}", "{0} free of {1}"),
                ["Dash.DiskUsed"] = ("{0:0} % belegt", "{0:0} % used"),
                ["Settings.GroupStart"] = ("Start und Hintergrund", "Startup and background"),
                ["Settings.GroupNotices"] = ("Rückfragen und Hinweise", "Prompts and notifications"),
                ["Settings.ResetSection"] = ("Zurücksetzen", "Reset"),
                ["Settings.ResetSectionName"] = ("{0} zurücksetzen", "Reset {0}"),
                ["Winget.SizeUnknown"] = ("Größe unbekannt", "Size unknown"),
                ["Winget.DetailsLoading"] = ("Details werden geladen", "Loading details"),
                ["Storage.LoadFailed"] = ("Die Speicherbelegung konnte nicht ermittelt werden", "Storage usage could not be determined"),
            };
    }
}
