using System.Collections.Generic;

namespace WinVora
{
    // Zentrale deutsch/englische Übersetzungen für die sichtbare Oberfläche.
    // Technische Protokolle bleiben davon unabhängig, weil sie nicht Teil der UI sind.
    internal readonly record struct LocalizedText(string De, string En);

    public static partial class Localization
    {
        // Wird beim Start bzw. bei jedem Sprachwechsel gesetzt.
        public static string CurrentLanguage { get; set; } = "de";

        private static readonly Dictionary<string, (string De, string En)> Strings = new Dictionary<string, (string De, string En)>
        {
            // ---- Sidebar-Navigation ----
            ["Nav.Dashboard"] = ("Dashboard", "Dashboard"),
            ["Nav.System"] = ("Systeminfo", "System Info"),
            ["Nav.Updates"] = ("Updates", "Updates"),
            ["Nav.Files"] = ("Dateien", "Files"),
            ["Nav.Uninstall"] = ("Deinstallieren", "Uninstall"),
            ["Nav.Settings"] = ("Einstellungen", "Settings"),
            ["Nav.Contact"] = ("Kontakt", "Contact"),
            ["Nav.Kofi"] = ("Ko-fi", "Ko-fi"),
            ["Nav.ChangelogHint"] = ("Changelog anzeigen", "View changelog"),
            ["Nav.History"] = ("Verlauf", "History"),
            ["Nav.Changes"] = ("Veränderungen", "Changes"),

            // ---- Große Seiten-Überschrift ----
            ["PageTitle.Dashboard"] = ("Dashboard", "Dashboard"),
            ["PageTitle.System"] = ("Systeminfo", "System Info"),
            ["PageTitle.Updates"] = ("Programm-Updates", "Program Updates"),
            ["PageTitle.Storage"] = ("Dateien", "Files"),
            ["PageTitle.Uninstall"] = ("Deinstallieren", "Uninstall"),

            // ---- Schnellzugriff ----
            ["Quick.Header"] = ("Schnellzugriff", "Quick Access"),
            ["Quick.Hardware"] = ("Hardware anzeigen", "View Hardware"),
            ["Quick.UpdatePrograms"] = ("Programme aktualisieren", "Update Programs"),
            ["Quick.Clean"] = ("System bereinigen", "Clean System"),
            ["Quick.Settings"] = ("Einstellungen öffnen", "Open Settings"),

            // ---- Einstellungen-Fenster ----
            ["Settings.Title"] = ("Einstellungen", "Settings"),
            ["Settings.WindowTitle"] = ("WinVora Einstellungen", "WinVora Settings"),
            ["Settings.Appearance"] = ("Darstellung", "Appearance"),
            ["Settings.LightMode"] = ("Heller Modus", "Light Mode"),
            ["Settings.ColorScheme"] = ("Farbschema", "Color scheme"),
            ["Settings.UseMica"] = ("Mica-Hintergrund verwenden", "Use Mica background"),
            ["Settings.Glass"] = ("Glaseffekt", "Glass effect"),
            ["Settings.Glass.Off"] = ("Aus", "Off"),
            ["Settings.Glass.Subtle"] = ("Dezent", "Subtle"),
            ["Settings.Glass.Strong"] = ("Stark", "Strong"),
            ["Settings.Glass.Hint"] = ("Bei ausgeschalteter Windows-Transparenz, hohem Kontrast oder Energiesparmodus zeigt WinVora deckende Flächen.", "With Windows transparency off, high contrast or energy saver, WinVora shows solid surfaces."),
            ["Settings.Animations"] = ("App-Animationen", "App animations"),
            ["Settings.On"] = ("An", "On"),
            ["Settings.Off"] = ("Aus", "Off"),
            ["Settings.Behavior"] = ("Verhalten", "Behavior"),
            ["Settings.StartupPage"] = ("Startseite", "Startup Page"),
            ["Settings.UpdateInterval"] = ("Aktualisierungsintervall (CPU/RAM/GPU)", "Update Interval (CPU/RAM/GPU)"),
            ["Settings.AutoStart"] = ("Mit Windows starten", "Start with Windows"),
            ["Settings.DeleteConfirm"] = ("Bestätigung vor dem Löschen", "Confirm before deleting"),
            ["Settings.Language"] = ("Sprache", "Language"),
            ["Settings.LanguageLabel"] = ("Sprache der Oberfläche", "Interface Language"),
            ["Settings.Maintenance"] = ("Wartung", "Maintenance"),
            ["Settings.OpenLog"] = ("Log-Datei öffnen", "Open Log File"),
            ["Settings.ClearLog"] = ("Log leeren", "Clear Log"),
            ["Settings.CheckUpdate"] = ("Nach Updates suchen", "Check for Updates"),
            ["Settings.UpdateSection"] = ("Update", "Update"),
            ["Settings.UpdateNow"] = ("Jetzt aktualisieren", "Update Now"),
            ["Settings.ResetSettings"] = ("Einstellungen zurücksetzen", "Reset Settings"),
            ["Settings.Close"] = ("Schließen", "Close"),

            // ---- Changelog-Fenster (nur Fenster-Titel, Einträge bleiben Deutsch) ----
            ["Changelog.WindowTitle"] = ("WinVora Changelog", "WinVora Changelog"),

            // ---- Erststart Sprachauswahl ----
            ["FirstRun.Title"] = ("Sprache wählen", "Choose Language"),
            ["FirstRun.Message"] = ("In welcher Sprache soll WinVora angezeigt werden?",
                                     "In which language should WinVora be displayed?"),
            ["FirstRun.German"] = ("Deutsch", "German"),
            ["FirstRun.English"] = ("Englisch", "English"),

            // ---- Allgemein ----
            ["Common.SelectAll"] = ("Alle auswählen", "Select All"),
            ["Common.DeselectAll"] = ("Alle abwählen", "Deselect All"),
            ["Common.Refresh"] = ("Aktualisieren", "Refresh"),
            ["Common.None"] = ("Keine", "None"),
            ["Common.Checking"] = ("Prüfe...", "Checking..."),
            ["Common.Loading"] = ("Wird geladen...", "Loading..."),
            ["Common.LoadingSystemInfo"] = ("Systeminfos werden geladen...", "Loading system info..."),
            ["Common.CheckingUpdates"] = ("Updates werden geprüft...", "Checking for updates..."),
            ["Common.Cancel"] = ("Abbrechen", "Cancel"),
            ["Common.Close"] = ("Schließen", "Close"),
            ["Common.Export"] = ("Exportieren", "Export"),
            ["Common.Open"] = ("Öffnen", "Open"),
            ["Common.Action"] = ("Aktion", "Action"),
            ["System.LoadError"] = ("Fehler beim Laden der Systeminfos", "Could not load system information"),
            ["Uninstall.LoadError"] = ("Fehler beim Laden der installierten Programme: {0}", "Could not load installed programs: {0}"),

            // ---- Verlauf ----
            ["History.All"] = ("Alle", "All"),
            ["History.Successful"] = ("Erfolgreich", "Successful"),
            ["History.Failed"] = ("Fehler", "Failed"),
            ["History.Cancelled"] = ("Abgebrochen", "Cancelled"),
            ["History.Restart"] = ("Neustart", "Restart"),
            ["History.ResetFilters"] = ("Filter zurücksetzen", "Reset filters"),
            ["History.Clear"] = ("Verlauf leeren", "Clear history"),
            ["History.ExportText"] = ("Verlauf als Textdatei", "History as text file"),
            ["History.ExportSystem"] = ("Systembericht als Textdatei", "System report as text file"),
            ["History.Search"] = ("Verlauf durchsuchen...", "Search history..."),
            ["History.From"] = ("Von", "From"),
            ["History.To"] = ("Bis", "To"),

            // ---- Weitere Seiten ----
            ["Changes.Title"] = ("Was hat sich verändert?", "What has changed?"),
            ["Changes.SinceLastCheck"] = ("Seit der letzten Prüfung", "Since the last check"),
            ["Changes.Details"] = ("Details", "Details"),
            ["Changes.StorageGrowth"] = ("Speicherfresser", "Storage growth"),
            ["Changes.StorageGrowthDescription"] = ("Auffälliges Wachstum in Downloads, Desktop und Dokumenten ab 1 GB.", "Unusual growth of 1 GB or more in Downloads, Desktop, and Documents."),

            // ---- Winget-Seite ----
            ["Winget.SearchPlaceholder"] = ("Update suchen...", "Search updates..."),

            // ---- Kontakt ----
            ["Contact.Body"] = (
                "Fragen, Feedback oder Bugs?\n\n" +
                "E-Mail: winvoraadmin@gmail.com\n" +
                "GitHub (Downloads): github.com/WinVora/WinVora-Releases\n" +
                "Website: winvora.github.io/WinVora-Releases\n" +
                "TikTok: tiktok.com/@winvora6\n\n" +
                "Bei Problemen gerne einen Blick in die Logdatei werfen\n" +
                "(Einstellungen -> Log-Datei öffnen) und mit anhängen.",
                "Questions, feedback or bugs?\n\n" +
                "Email: winvoraadmin@gmail.com\n" +
                "GitHub (Downloads): github.com/WinVora/WinVora-Releases\n" +
                "Website: winvora.github.io/WinVora-Releases\n" +
                "TikTok: tiktok.com/@winvora6\n\n" +
                "If you run into problems, feel free to check the log file\n" +
                "(Settings -> Open Log File) and attach it."
            ),

            // ---- Systeminfo-Seite: Action-Bar ----
            ["System.Refresh"] = ("Aktualisieren", "Refresh"),
            ["System.ExpandAll"] = ("Alles aufklappen", "Expand All"),
            ["System.CollapseAll"] = ("Alles einklappen", "Collapse All"),

            // ---- Systeminfo-Seite: Abschnitts-Überschriften ----
            ["System.Device"] = ("Gerät", "Device"),
            ["System.Os"] = ("Betriebssystem", "Operating System"),
            ["System.Cpu"] = ("Prozessor", "Processor"),
            ["System.Ram"] = ("Arbeitsspeicher", "Memory"),
            ["System.Board"] = ("Mainboard und BIOS", "Motherboard and BIOS"),
            ["System.Security"] = ("Sicherheit", "Security"),
            ["System.Gpu"] = ("Grafik", "Graphics"),
            ["System.Drives"] = ("Laufwerke", "Drives"),
            ["System.Network"] = ("Netzwerk", "Network"),
            ["System.Battery"] = ("Akku", "Battery"),

            // ---- Systeminfo-Seite: innere Karten-Überschriften ----
            ["System.Card.Device"] = ("Geräteinformationen", "Device Information"),
            ["System.Card.Os"] = ("Windows", "Windows"),
            ["System.Card.Cpu"] = ("CPU", "CPU"),
            ["System.Card.Ram"] = ("RAM", "RAM"),
            ["System.Card.Board"] = ("Hardware", "Hardware"),
            ["System.Card.Security"] = ("Sicherheitsstatus", "Security Status"),
            ["System.Card.Gpu"] = ("Grafikkarten", "Graphics Cards"),
            ["System.Card.Drives"] = ("Speicherlaufwerke", "Storage Drives"),
            ["System.Card.Network"] = ("Aktive Netzwerkadapter", "Active Network Adapters"),
            ["System.Card.Battery"] = ("Energie", "Power"),
            ["System.SecurityLoading"] = ("Sicherheitsdetails werden geprüft...", "Checking security details..."),
            ["System.BatteryStatus"] = ("Akkustatus", "Battery status"),

            // ---- Winget-Seite: Action-Bar ----
            ["Winget.StartUpdate"] = ("Updates installieren", "Install updates"),

            // ---- Storage-Seite: Gruppen + Action-Bar ----
            ["Storage.TempFiles"] = ("Temporäre Dateien", "Temporary Files"),
            ["Storage.RecycleDownloads"] = ("Papierkorb & Windows-Updates", "Recycle Bin & Windows Updates"),
            ["Storage.SystemCaches"] = ("System-Caches", "System Caches"),
            ["Storage.ErrorLogs"] = ("Fehlerberichte & Logs", "Error Reports & Logs"),
            ["Storage.Browser"] = ("Browser", "Browser"),
            ["Storage.DeleteSelected"] = ("Alle ausgewählten löschen", "Delete All Selected"),

            // ---- Deinstaller-Seite ----
            ["Uninstall.SearchPlaceholder"] = ("Programm suchen...", "Search program..."),
            ["Uninstall.ExportList"] = ("Liste exportieren", "Export list"),
            ["Uninstall.Selected"] = ("Ausgewählte deinstallieren", "Uninstall selected"),
            ["Uninstall.ExportTxt"] = ("Als TXT exportieren", "Export as TXT"),
            ["Uninstall.ExportCsvComma"] = ("Als CSV exportieren (Komma)", "Export as CSV (comma)"),
            ["Uninstall.ExportCsvSemicolon"] = ("Als CSV für deutsches Excel (Semikolon)", "Export as CSV for German Excel (semicolon)"),
        }.Concat(GetDashboardStrings()).Concat(GetAutostartStrings()).Concat(GetDialogStrings())
         .Concat(GetPerformanceStrings()).Concat(GetProcessStrings()).Concat(GetUpdateStrings())
         .Concat(GetAutomationStrings()).Concat(GetFileStrings()).Concat(GetMonitoringStrings()).Concat(GetTransferStrings()).Concat(GetSearchStrings())
         .Concat(GetProblemStrings()).Concat(GetSensorStrings()).Concat(GetSettingsFileStrings()).Concat(GetDiskUsageStrings())
                .Concat(GetLeftoverStrings()).Concat(GetNetworkStrings()).Concat(GetIntroductionStrings()).Concat(GetUndoStrings())
         .Concat(GetAppTexts()).Concat(GetCommonTexts()).Concat(GetChangelogTexts()).Concat(GetCommandsTexts())
         .Concat(GetDiagnosticsTexts()).Concat(GetHistoryTexts()).Concat(GetPcChangesTexts()).Concat(GetRestorePointTexts())
         .Concat(GetSettingsTexts()).Concat(GetStorageTexts()).Concat(GetSystemInfoTexts()).Concat(GetUninstallTexts())

         .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);

        private static readonly HashSet<string> MissingKeys = new(StringComparer.Ordinal);

        public static string T(string key)
        {
            if (!Strings.TryGetValue(key, out var value))
            {
                lock (MissingKeys)
                {
                    if (MissingKeys.Add(key)) Logger.Log($"Fehlender Übersetzungsschlüssel: {key}");
                }
                return Strings.TryGetValue("Notification.MissingTextKey", out var fallback)
                    ? (CurrentLanguage == "en" ? fallback.En : fallback.De)
                    : "WinVora";
            }

            return CurrentLanguage == "en" ? value.En : value.De;
        }

        public static string F(string key, params object?[] arguments) =>
            string.Format(System.Globalization.CultureInfo.CurrentCulture, T(key), arguments);

        // Für Berichte und Meldungen, deren Sprache der Aufrufer vorgibt.
        internal static string In(bool english, string key, params object?[] arguments)
        {
            LocalizedText text = Both(key, arguments);
            return english ? text.En : text.De;
        }

        // Für Verlaufseinträge, die nach einem Sprachwechsel mitwechseln sollen.
        internal static LocalizedText Both(string key, params object?[] arguments)
        {
            if (!Strings.TryGetValue(key, out var value))
            {
                string missing = T(key);
                return new LocalizedText(missing, missing);
            }
            string Fill(string text) => arguments.Length == 0
                ? text
                : string.Format(System.Globalization.CultureInfo.CurrentCulture, text, arguments);
            return new LocalizedText(Fill(value.De), Fill(value.En));
        }

        internal static string CultureName => CurrentLanguage == "en" ? "en-US" : "de-DE";

        internal static IReadOnlyDictionary<string, (string De, string En)> All => Strings;

        // Feldbezeichnungen auf der Systeminfo-Seite (SysLbl01-SysLbl26).
        // Index 0 = SysLbl01, Index 1 = SysLbl02, usw.
        public static readonly (string De, string En)[] SystemFieldLabels =
        {
            ("Computername", "Computer Name"),
            ("Benutzername", "User Name"),
            ("Hersteller / Modell", "Manufacturer / Model"),
            ("Seriennummer", "Serial Number"),
            ("Architektur", "Architecture"),
            ("Windows Edition", "Windows Edition"),
            ("Version / Build", "Version / Build"),
            ("Installationsdatum", "Installation Date"),
            ("Letztes Windows Update", "Last Windows Update"),
            ("Aktivierungsstatus", "Activation Status"),
            ("Uptime", "Uptime"),
            (".NET Version", ".NET Version"),
            ("DirectX Version", "DirectX Version"),
            ("Modell", "Model"),
            ("Kerne / Threads / Takt", "Cores / Threads / Clock"),
            ("Auslastung Live", "Live Usage"),
            ("Installiert / Belegt / Frei", "Installed / Used / Free"),
            ("Auslastung Live", "Live Usage"),
            ("Mainboard", "Motherboard"),
            ("BIOS-Version", "BIOS Version"),
            ("Secure Boot", "Secure Boot"),
            ("TPM", "TPM"),
            ("Virtualisierung", "Virtualization"),
            ("Windows Defender", "Windows Defender"),
            ("Firewall", "Firewall"),
            ("BitLocker", "BitLocker"),
        };
    }
}
