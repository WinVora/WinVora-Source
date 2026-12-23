using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetDashboardStrings() =>
            new Dictionary<string, (string De, string En)>
            {
                ["Stat.Cpu"] = ("CPU", "CPU"),
                ["Stat.CpuLabel"] = ("Auslastung", "Usage"),
                ["Stat.Ram"] = ("RAM", "RAM"),
                ["Stat.Gpu"] = ("GPU", "GPU"),
                ["Stat.GpuLabel"] = ("Auslastung", "Usage"),
                ["Stat.Security"] = ("Sicherheit", "Security"),
                ["Stat.SecurityLabel"] = ("Defender / Firewall", "Defender / Firewall"),
                ["Stat.Updates"] = ("Updates", "Updates"),
                ["Stat.UpdatesLabel"] = ("Update-Pakete", "Update packages"),
                ["Dash.Header"] = ("Live-Dashboard", "Live Dashboard"),
                ["Dash.Disk"] = ("Speicherplatz", "Storage"),
                ["Dash.Gpu"] = ("GPU-Auslastung", "GPU Usage"),
                ["Dash.Temp"] = ("Temperatur", "Temperature"),
                ["Dash.Programs"] = ("Programme", "Programs"),
                ["Dash.Cleanup"] = ("Zuletzt bereinigt", "Last cleaned"),
                ["Dash.UpdatesAvailable"] = ("Verfügbare Updates", "Available updates"),
                ["Dash.Ram"] = ("Arbeitsspeicher", "Memory"),
                ["Dash.Status"] = ("Gesamtstatus", "Overall status"),
                ["Dash.HistoryHeader"] = ("Verlauf", "History"),
                ["Dash.ActivityHeader"] = ("Letzte Aktionen", "Recent Actions"),
                ["Dash.NotAvailable"] = ("Nicht verfügbar", "Not available"),
                ["Dash.Checking"] = ("Wird geprüft...", "Checking..."),
                ["Dash.AllUpToDate"] = ("Alles aktuell", "Everything up to date"),
                ["Dash.AllGood"] = ("Alles in Ordnung", "Everything looks good"),
                ["Dash.UsageHistory"] = ("Verlauf von Auslastung und Temperatur", "Usage and temperature history"),
                ["Dash.WindowsVersion"] = ("Windows-Version", "Windows version"),
                ["Dash.Detecting"] = ("Wird ermittelt...", "Detecting..."),
                ["Dash.PreparingComparison"] = ("Vergleich wird vorbereitet...", "Preparing comparison..."),
                ["Dash.CheckingUpdatesStatus"] = ("Updates werden geprüft", "Checking updates"),
                ["Dash.CheckingSecurityStatus"] = ("Sicherheit wird geprüft", "Checking security"),
                ["Dash.SystemMonitoring"] = ("Systemüberwachung läuft", "System monitoring running"),
                ["Dash.SystemPerformance"] = ("Systemleistung", "System performance"),
                ["Dash.SystemPerformanceDescription"] = ("Live-Werte für Prozessor, Arbeitsspeicher und Grafik", "Live values for processor, memory and graphics"),
                ["Dash.LoadError"] = ("Fehler beim Laden der Übersicht", "Error loading the dashboard"),

                ["Dashboard.DragCardsToChangeTheir"] = ("Ziehe Karten, um ihre Reihenfolge zu ändern.", "Drag cards to change their order."),
                ["Dashboard.ShowCard"] = ("{0} anzeigen", "Show {0}"),
                ["Dashboard.MoveCardUp"] = ("{0} nach oben verschieben", "Move {0} up"),
                ["Dashboard.MoveCardDown"] = ("{0} nach unten verschieben", "Move {0} down"),
                ["Dashboard.MoveCard"] = ("Karte verschieben", "Move card"),
                ["Dashboard.DragToReorder"] = ("Ziehen zum Sortieren", "Drag to reorder"),
                ["Dashboard.RestoreDefaults"] = ("Standard wiederherstellen", "Restore defaults"),
                ["Dashboard.Done"] = ("Fertig", "Done"),
                ["Dashboard.LoadingSystemStatus"] = ("Systemstatus wird geladen...", "Loading system status..."),
                ["Dashboard.CheckingUpdates"] = ("Updates werden geprüft", "Checking updates"),
                ["Dashboard.UpdatesNotChecked"] = ("Updates nicht geprüft", "Updates not checked"),
                ["Dashboard.NoUpdates"] = ("Keine Updates", "No updates"),
                ["Dashboard.Update"] = ("{0} Update(s)", "{0} update(s)"),
                ["Dashboard.SecurityActive"] = ("Sicherheit aktiv", "Security active"),
                ["Dashboard.SecurityNotVerifiable"] = ("Sicherheit nicht prüfbar", "Security not verifiable"),
                ["Dashboard.CheckSecurity"] = ("Sicherheit prüfen", "Check security"),
                ["Dashboard.SystemMonitoringRunning"] = ("Systemüberwachung läuft", "System monitoring running"),
            };
    }
}
