using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetSensorStrings() =>
            new Dictionary<string, (string De, string En)>
            {
                ["Sensor.NeedsElevation"] = ("Temperatur, Takt oder Leistung des Prozessors fehlen, weil Windows sie nur mit Administratorrechten herausgibt.", "The processor temperature, clock or power is missing because Windows only provides it with administrator rights."),
                ["Sensor.DriverMissing"] = ("Temperatur, Takt oder Leistung des Prozessors fehlen, weil dafür der Zusatztreiber PawnIO nötig ist. Er ist auf diesem PC nicht installiert. WinVora installiert ihn nicht selbst, und ein Neustart als Administrator würde daran nichts ändern.", "The processor temperature, clock or power is missing because the additional PawnIO driver is required. It is not installed on this PC. WinVora does not install it, and restarting as administrator would not change that."),
                ["Sensor.NotReported"] = ("WinVora läuft bereits als Administrator, trotzdem liefert dieser PC nicht alle Werte für Temperatur, Takt und Leistung des Prozessors. Vermutlich wird das Modell von der Sensorbibliothek nicht vollständig unterstützt.", "WinVora is already running as administrator, but this PC still does not provide all values for processor temperature, clock and power. The sensor library probably does not fully support this model."),
                ["Sensor.Restart"] = ("Als Administrator neu starten", "Restart as administrator"),
                ["Sensor.Hide"] = ("Hinweis ausblenden", "Hide this note"),
                ["Sensor.Hidden"] = ("Der Hinweis ist ausgeblendet. In den Einstellungen unter „Verhalten“ lässt er sich wieder einschalten.", "The note is hidden. You can turn it back on in Settings under “Behavior”."),
                ["Sensor.Busy"] = ("Es läuft noch ein Vorgang. Danach kann WinVora neu starten.", "Something is still running. WinVora can restart afterwards."),
                ["Sensor.Cancelled"] = ("Neustart abgebrochen. WinVora läuft normal weiter.", "Restart cancelled. WinVora keeps running as before."),
                ["Sensor.Failed"] = ("WinVora konnte nicht als Administrator starten. Details stehen im Protokoll.", "WinVora could not start as administrator. See the log for details."),
                ["Sensor.Setting"] = ("Hinweis bei fehlenden Sensorwerten", "Note when sensor readings are missing"),
            };
    }
}
