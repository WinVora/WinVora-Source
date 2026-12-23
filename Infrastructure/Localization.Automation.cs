using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetAutomationStrings() =>
            new Dictionary<string, (string De, string En)>
            {
                ["Tray.Open"] = ("WinVora öffnen", "Open WinVora"),
                ["Tray.CheckUpdates"] = ("Updates prüfen", "Check for updates"),
                ["Tray.PcCheck"] = ("PC-Check starten", "Run PC check"),
                ["Tray.Exit"] = ("Beenden", "Exit"),
                ["Tray.HintTitle"] = ("WinVora läuft weiter", "WinVora is still running"),
                ["Tray.HintText"] = ("Das Symbol liegt im Infobereich neben der Uhr. Zum Beenden mit der rechten Maustaste anklicken.", "You can find the icon in the notification area next to the clock. Right-click it to exit."),
                ["Tray.KeepRunning"] = ("Beim Schließen im Infobereich weiterlaufen", "Keep running in the notification area when closed"),
                ["Tray.StartMinimized"] = ("Dabei minimiert im Infobereich starten", "Start minimized in the notification area"),
                ["Automation.Title"] = ("Automatik", "Automation"),
                ["Automation.Intro"] = ("WinVora erledigt einmal pro Woche die gewählten Aufgaben. Das klappt nur, solange WinVora geöffnet ist oder im Infobereich läuft. Einen verpassten Termin holt WinVora kurz nach dem nächsten Start nach.", "WinVora runs the selected tasks once a week. This only works while WinVora is open or running in the notification area. A missed run is caught up shortly after the next start."),
                ["Automation.Enable"] = ("Wöchentliche Automatik", "Weekly automation"),
                ["Automation.Day"] = ("Wochentag", "Day of the week"),
                ["Automation.Time"] = ("Uhrzeit", "Time"),
                ["Automation.CheckUpdates"] = ("Programm-Updates prüfen und melden (nichts installieren)", "Check for program updates and notify (installs nothing)"),
                ["Automation.CleanTemp"] = ("Alte temporäre Dateien entfernen", "Remove old temporary files"),
                ["Automation.CleanTempHint"] = ("Entfernt nur Dateien im Temp-Ordner dieses Benutzerkontos, die älter als 7 Tage sind. Downloads, Papierkorb und Browserdaten bleiben unberührt.", "Only removes files older than 7 days from this user account's temp folder. Downloads, Recycle Bin and browser data are not touched."),
                ["Automation.NextRun"] = ("Nächster Termin: {0}", "Next run: {0}"),
                ["Automation.LastRun"] = ("Zuletzt gelaufen: {0}", "Last run: {0}"),
                ["Automation.NeverRun"] = ("Bisher noch nicht gelaufen", "Has not run yet"),
                ["Automation.ResultTitle"] = ("WinVora-Automatik", "WinVora automation"),

                ["Automation.Automation"] = ("Automatik: {0}", "Automation: {1}"),
            };
    }
}
