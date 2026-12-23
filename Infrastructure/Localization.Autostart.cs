using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetAutostartStrings() =>
            new Dictionary<string, (string De, string En)>
            {
                ["Autostart.Intro"] = ("Programme, die automatisch mit Windows starten", "Programs that start automatically with Windows"),
                ["Autostart.Loading"] = ("Autostart-Programme werden geladen...", "Loading startup programs..."),
                ["Autostart.Count"] = ("{0} Autostart-Programme", "{0} startup programs"),
                ["Autostart.Active"] = ("Aktiv", "Active"),
                ["Autostart.Disabled"] = ("Deaktiviert", "Disabled"),
                ["Autostart.ChangeFailed"] = ("{0} konnte nicht geändert werden.", "{0} could not be changed."),
                ["Autostart.EnabledMessage"] = ("{0} wurde aktiviert.", "{0} was enabled."),
                ["Autostart.DisabledMessage"] = ("{0} wurde deaktiviert.", "{0} was disabled."),
                ["Autostart.FileMissing"] = ("Datei fehlt", "File missing"),
                ["Autostart.RemoveMissing"] = ("Eintrag entfernen", "Remove entry"),
                ["Autostart.RemoveTitle"] = ("Verwaisten Autostart-Eintrag entfernen?", "Remove orphaned startup entry?"),
                ["Autostart.RemoveMessage"] = ("Der Autostart-Eintrag „{0}“ verweist auf keine vorhandene Datei. Es wird nur der Eintrag entfernt – keine Datei gelöscht.", "The startup entry “{0}” does not point to an existing file. Only the entry is removed; no file is deleted."),
                ["Autostart.RemoveFailed"] = ("Der Autostart-Eintrag konnte nicht entfernt werden.", "The startup entry could not be removed."),
                ["Autostart.Removed"] = ("Der verwaiste Autostart-Eintrag wurde entfernt.", "The orphaned startup entry was removed."),
                ["Autostart.OpenLocation"] = ("Speicherort öffnen", "Open location"),
                ["Autostart.FileGone"] = ("Die Datei ist nicht mehr vorhanden.", "The file no longer exists."),
                ["Autostart.EmptyTitle"] = ("Keine Autostart-Programme", "No startup programs"),
                ["Autostart.EmptyDescription"] = ("Es starten keine Programme automatisch mit Windows.", "No programs start automatically with Windows."),
                ["Autostart.Signed"] = ("Signiert", "Signed"),
                ["Autostart.SignatureUnknown"] = ("Signatur unbekannt", "Signature unknown"),
                ["Autostart.Summary"] = ("{0} Einträge, {1} aktiv", "{0} entries, {1} active"),
                ["Autostart.Search"] = ("Autostart durchsuchen...", "Search startup entries..."),
                ["Autostart.Filter"] = ("Nach Quelle filtern", "Filter by source"),
                ["Autostart.AllSources"] = ("Alle Quellen", "All sources"),
                ["Autostart.ShowMicrosoft"] = ("Aufgaben von Microsoft anzeigen (nur lesen)", "Show Microsoft tasks (read-only)"),
                ["Autostart.SourceUserRun"] = ("Registrierung (dieses Konto)", "Registry (this account)"),
                ["Autostart.SourceMachineRun"] = ("Registrierung (alle Benutzer)", "Registry (all users)"),
                ["Autostart.SourceMachineRun32"] = ("Registrierung (alle Benutzer, 32 Bit)", "Registry (all users, 32-bit)"),
                ["Autostart.SourceUserFolder"] = ("Autostart-Ordner (dieses Konto)", "Startup folder (this account)"),
                ["Autostart.SourceMachineFolder"] = ("Autostart-Ordner (alle Benutzer)", "Startup folder (all users)"),
                ["Autostart.SourceTask"] = ("Aufgabenplanung", "Task Scheduler"),
                ["Autostart.ScopeUser"] = ("Startet nur bei der Anmeldung mit diesem Konto.", "Starts only when signing in with this account."),
                ["Autostart.ScopeMachine"] = ("Startet bei jedem Benutzer. Änderungen brauchen Administratorrechte.", "Starts for every user. Changes require administrator rights."),
                ["Autostart.ScopeTask"] = ("Startet beim Hochfahren oder Anmelden. Manche Änderungen brauchen Administratorrechte.", "Starts at boot or sign-in. Some changes require administrator rights."),
                ["Autostart.AdminHint"] = ("Windows fragt beim Umschalten nach Administratorrechten.", "Windows asks for administrator rights when you switch this."),
                ["Autostart.AdminCancelled"] = ("Nicht geändert: Die Administratorabfrage wurde abgebrochen.", "Not changed: the administrator prompt was cancelled."),
                ["Autostart.Gone"] = ("{0} ist nicht mehr im Autostart vorhanden.", "{0} is no longer a startup entry."),
                ["Autostart.ReadOnly"] = ("nur lesen", "read-only"),
                ["Autostart.PublisherUnknown"] = ("Herausgeber unbekannt", "Unknown publisher"),
                ["Autostart.More"] = ("Weitere Aktionen", "More actions"),
                ["Autostart.MoreFor"] = ("Weitere Aktionen für {0}", "More actions for {0}"),
                ["Autostart.NoMatchTitle"] = ("Keine Treffer", "No matches"),
                ["Autostart.NoMatchDescription"] = ("Suche oder Quellenfilter anpassen.", "Adjust the search or the source filter.")
            };
    }
}
