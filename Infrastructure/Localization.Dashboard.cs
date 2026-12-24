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
                ["Stat.UpdatesLabel"] = ("Programme mit Update", "Programs with an update"),
                ["Dash.Disk"] = ("Speicherplatz", "Storage"),
                ["Dash.NotAvailable"] = ("Nicht verfügbar", "Not available"),
                ["Dash.AllGood"] = ("Alles in Ordnung", "Everything looks good"),
                ["Dash.UsageHistory"] = ("Verlauf von Auslastung und Temperatur", "Usage and temperature history"),
                ["Dash.PreparingComparison"] = ("Vergleich wird vorbereitet...", "Preparing comparison..."),
                ["Dash.CheckingUpdatesStatus"] = ("Updates werden geprüft", "Checking updates"),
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
            };
    }
}
