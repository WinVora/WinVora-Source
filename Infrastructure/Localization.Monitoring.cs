using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetMonitoringStrings() =>
            new Dictionary<string, (string De, string En)>
            {
                ["Drive.StateHealthy"] = ("In Ordnung", "Healthy"),
                ["Drive.StateWarning"] = ("Prüfen", "Check"),
                ["Drive.StateCritical"] = ("Ausfallgefahr", "At risk"),
                ["Drive.StateUnknown"] = ("Zustand unbekannt", "Health unknown"),
                ["Drive.Number"] = ("Laufwerk {0}", "Drive {0}"),
                ["Drive.Temperature"] = ("Temperatur", "Temperature"),
                ["Drive.Life"] = ("Restlebensdauer", "Remaining life"),
                ["Drive.Wear"] = ("Verschleiß", "Wear"),
                ["Drive.Hours"] = ("Betriebsstunden", "Power-on hours"),
                ["Drive.NotAvailable"] = ("Nicht verfügbar", "Not available"),
                ["Drive.None"] = ("Laufwerkszustand", "Drive health"),
                ["Drive.WarningTitle"] = ("Laufwerk prüfen", "Check drive"),
                ["Drive.Details"] = ("Details", "Details"),
                ["Drive.IssueFailure"] = ("Das Laufwerk meldet Zuverlässigkeitsprobleme. Bitte wichtige Daten sofort sichern.", "The drive reports reliability problems. Please back up important data right away."),
                ["Drive.IssueReadOnly"] = ("Das Laufwerk hat sich schreibgeschützt. Bitte wichtige Daten sofort sichern.", "The drive has switched to read-only. Please back up important data right away."),
                ["Drive.IssueSpare"] = ("Die Reservezellen sind fast aufgebraucht. Bitte wichtige Daten sichern und Ersatz einplanen.", "The spare cells are almost used up. Please back up important data and plan a replacement."),
                ["Drive.IssueWorn"] = ("Nur noch etwa {0:0} % Restlebensdauer. Bitte Ersatz einplanen.", "Only about {0:0}% of its life remains. Please plan a replacement."),
                ["Drive.IssueHot"] = ("Mit {0:0} °C sehr heiß. Bitte die Kühlung prüfen.", "Very hot at {0:0} °C. Please check the cooling."),
                ["Drive.IssueHotUnknown"] = ("Das Laufwerk meldet eine zu hohe Temperatur. Bitte die Kühlung prüfen.", "The drive reports that it is too hot. Please check the cooling."),
                ["Drive.IssueWindows"] = ("Windows stuft das Laufwerk als auffällig ein. Bitte wichtige Daten sichern.", "Windows flags this drive as needing attention. Please back up important data."),
                ["Drive.CheckTitle"] = ("Laufwerk prüfen: {0}", "Check drive: {0}"),
                ["Chart.Minutes"] = ("{0} min", "{0} min"),
                ["Chart.RangeName"] = ("Zeitraum {0} Minuten", "Range {0} minutes"),
                ["Chart.Summary"] = ("Min {0:0} {3} · Durchschnitt {1:0} {3} · Max {2:0} {3}", "Min {0:0} {3} · Average {1:0} {3} · Max {2:0} {3}"),
                ["Chart.Hint"] = ("Aufgezeichnet wird, solange Übersicht, Leistung oder Systeminfo geöffnet ist. Pausen bleiben als Lücke sichtbar. Nach dem Beenden wird nichts gespeichert.", "Values are recorded while Overview, Performance or System Info is open. Pauses stay visible as gaps. Nothing is kept after closing."),
                ["Chart.Waiting"] = ("Noch keine Messwerte", "No readings yet"),
                ["Chart.NoTemperature"] = ("Keine Temperatur verfügbar", "No temperature available"),
                ["Chart.Temperature"] = ("Temperatur", "Temperature"),
                ["Chart.CpuTemperature"] = ("CPU-Temperatur", "CPU temperature"),
                ["Chart.GpuTemperature"] = ("GPU-Temperatur", "GPU temperature"),
            };
    }
}
