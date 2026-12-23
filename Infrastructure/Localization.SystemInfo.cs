using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetSystemInfoTexts() =>
            new Dictionary<string, (string De, string En)>
            {
                ["SystemInfo.CoresThreads"] = ("{0} Kerne / {1} Threads / {2}", "{0} Cores / {1} Threads / {2}"),
                ["SystemInfo.InstalledUsedFree"] = ("{0} installiert, {1} belegt, {2} frei", "{0} installed, {1} used, {2} free"),
                ["SystemInfo.NoGPUDetected"] = ("Keine GPU erkannt", "No GPU detected"),
                ["SystemInfo.GraphicsCard"] = ("Grafikkarte", "Graphics Card"),
                ["SystemInfo.Free"] = ("{0} frei", "{0} free"),
                ["SystemInfo.NoActiveNetworkAdapterFound"] = ("Kein aktiver Netzwerkadapter gefunden", "No active network adapter found"),
                ["SystemInfo.GatewayDNS"] = ("Gateway: {0}\nDNS: {1}", "Gateway: {0}\nDNS: {1}"),
                ["SystemInfo.LastChecked"] = ("Zuletzt geprüft: {0:G}", "Last checked: {0:G}"),
                ["SystemInfo.LoadingLiveSensorData"] = ("Live-Sensordaten werden geladen...", "Loading live sensor data..."),
                ["SystemInfo.LiveSensors"] = ("Live-Sensoren", "Live sensors"),
                ["SystemInfo.DriveSensors"] = ("Laufwerkssensoren", "Drive sensors"),
                ["SystemInfo.NetworkDiagnostics"] = ("Netzwerkdiagnose", "Network diagnostics"),
                ["SystemInfo.LiveClock"] = ("Live-Takt", "Live clock"),
                ["SystemInfo.Temperature"] = ("Temperatur", "Temperature"),
                ["SystemInfo.Power"] = ("Leistung", "Power"),
                ["SystemInfo.Fans"] = ("Lüfter", "Fans"),
                ["SystemInfo.FanSensorsNotAvailable"] = ("Lüftersensoren: Nicht verfügbar", "Fan sensors: Not available"),
                ["SystemInfo.Usage"] = ("Auslastung", "Usage"),
                ["SystemInfo.PacketErrorsSinceStartup"] = ("Paketfehler seit dem Start", "Packet errors since startup"),
                ["SystemInfo.PacketErrors"] = ("Paketfehler", "Packet errors"),
                ["SystemInfo.Health"] = ("Gesundheit", "Health"),
                ["SystemInfo.NoBattery"] = ("Kein Akku", "No battery"),
                ["SystemInfo.HealthNotAvailable"] = ("Gesundheit: Nicht verfügbar", "Health: Not available"),
                ["SystemInfo.Active"] = ("Aktiv", "Active"),
                ["SystemInfo.Check"] = ("Prüfen", "Check"),
                ["SystemInfo.NotVerifiable"] = ("Nicht prüfbar", "Not verifiable"),
                ["SystemInfo.NoSecurityProblemWasDetected"] = ("Es wurde kein Sicherheitsproblem erkannt.", "No security problem was detected."),
                ["SystemInfo.AtLeastOneProtectionComponent"] = (
                    "Mindestens eine Schutzkomponente meldet ein Problem.",
                    "At least one protection component reports a problem."),
                ["SystemInfo.AtLeastOneValueCould"] = (
                    "Mindestens ein Wert konnte ohne zusätzliche Rechte nicht zuverlässig geprüft werden.",
                    "At least one value could not be checked reliably without additional permissions."),
                ["SystemInfo.SecurityDetails"] = ("Sicherheitsdetails", "Security details"),
                ["SystemInfo.Antivirus"] = ("Virenschutz", "Antivirus"),
                ["SystemInfo.WindowsVersion"] = ("Windows-Version", "Windows version"),
                ["SystemInfo.CheckingSecurityDetails"] = ("Sicherheitsdetails werden geprüft...", "Checking security details..."),
                ["SystemInfo.Refreshing"] = ("Wird aktualisiert...", "Refreshing..."),
                ["SystemInfo.OpenSystemInformationCategoryFirst"] = ("Öffne zuerst eine Systeminfo-Kategorie.", "Open a system information category first."),
                ["SystemInfo.RefreshingOpenCategories"] = ("Geöffnete Kategorien werden aktualisiert...", "Refreshing open categories..."),
                ["SystemInfo.PartialInactive"] = ("Teilweise/Inaktiv", "Partial/Inactive"),
                ["SystemInfo.Disabled"] = ("Deaktiviert", "Disabled"),
                ["SystemInfo.CopyInformation"] = ("Informationen kopieren", "Copy information"),
                ["SystemInfo.CopySystemInformation"] = ("Systeminformationen kopieren", "Copy system information"),
                ["SystemInfo.CoresThreadsClock"] = ("Kerne / Threads / Takt", "Cores / Threads / Clock"),
                ["SystemInfo.Used"] = ("Belegt", "Used"),
                ["SystemInfo.FreeLabel"] = ("Frei", "Free"),
                ["SystemInfo.AvailableNotActive"] = ("Verfügbar, nicht aktiv", "Available, not active"),
                ["SystemInfo.NoBatteryDetected"] = ("Kein Akku erkannt", "No battery detected"),
                ["SystemInfo.Charging"] = ("(lädt)", "(charging)"),
                ["SystemInfo.Enabled"] = ("Aktiviert", "Enabled"),
                ["SystemInfo.TPMPresent"] = ("TPM vorhanden", "TPM present"),
                ["SystemInfo.NotAvailableAdminRightsRequired"] = ("Nicht verfügbar (Adminrechte nötig)", "Not available (admin rights required)"),
                ["SystemInfo.NotAvailableAdminRightsMay"] = ("Nicht verfügbar (ggf. Adminrechte nötig)", "Not available (admin rights may be required)"),
                ["SystemInfo.TPM20Present"] = ("TPM 2.0 vorhanden", "TPM 2.0 present"),
                ["SystemInfo.NotAvailableAdministratorRightsMay"] = (
                    "Nicht verfügbar (ggf. Administratorrechte erforderlich)",
                    "Not available (administrator rights may be required)"),
                ["SystemInfo.Activated"] = ("Aktiviert", "Activated"),
                ["SystemInfo.NotActivated"] = ("Nicht aktiviert", "Not activated"),
            };
    }
}
