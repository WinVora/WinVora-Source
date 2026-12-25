using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Collections.Generic;
using System.Reflection;

namespace WinVora
{
    // Ein einzelner Eintrag im Aktivitätsverlauf auf dem Dashboard.
    public class ActivityLogEntry
    {
        public DateTime TimestampUtc { get; set; }
        public string IconGlyph { get; set; } = "\uE73E";
        public string TextDe { get; set; } = "";
        public string TextEn { get; set; } = "";
        public string? PackageId { get; set; }
        public string? OldVersion { get; set; }
        public string? NewVersion { get; set; }
        public string? Result { get; set; }
        public int? ExitCode { get; set; }
        public string? SessionId { get; set; }
        public string? DetailsDe { get; set; }
        public string? DetailsEn { get; set; }
        // Nur für Einträge, die der Wochenbericht auswertet.
        public string? Category { get; set; }
        public long? FreedBytes { get; set; }
    }

    public class DeferredUpdateEntry
    {
        public string PackageId { get; set; } = "";
        public DateTime? HiddenUntilUtc { get; set; }
    }

    public class AppSettings
    {
        private static readonly JsonSerializerOptions CompactValueOptions = new()
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault
        };
        // Stärke des Glaseffekts (0-64). 0 schaltet ihn aus, die Stufen legt
        // GlassRules fest.
        public int GlassIntensity { get; set; } = 18;

        // Ob das Mica-Backdrop des Fensters genutzt werden soll.
        public bool UseMica { get; set; } = true;

        // Ob Animationen in der App, einschließlich Ladebildschirm und
        // Seitenwechsel, reduziert werden sollen.
        [System.Text.Json.Serialization.JsonIgnore]
        public bool ReducedMotion => AnimationMode != "Full";

        // "Full", "Reduced" oder "Off". ReducedMotion bleibt für ältere
        // Einstellungsdateien kompatibel und wird daraus abgeleitet.
        public string AnimationMode { get; set; } = "Full";

        // "System", "Dark" oder "Light".
        public string ColorScheme { get; set; } = "System";

        // "Stable" installiert nur reguläre Releases. "Beta" darf zusätzlich
        // als Vorabversion markierte GitHub-Releases anbieten.
        public string UpdateChannel { get; set; } = "Stable";

        public System.Collections.Generic.List<string> WatchedFolders { get; set; } = new();
        public long StorageGrowthWarningBytes { get; set; } = 1024L * 1024 * 1024;

        // Ob WinVora automatisch mit Windows starten soll.
        public bool AutoStartWithWindows { get; set; } = false;

        // Beim Start mit Windows nur das Symbol im Infobereich zeigen.
        public bool AutoStartMinimized { get; set; } = false;

        // Ob das Schließen-Kreuz WinVora nur in den Infobereich verkleinert.
        public bool KeepRunningInTray { get; set; } = false;

        // Wöchentliche Automatik. Der Anker ist der letzte Lauf oder der
        // Zeitpunkt des Einschaltens, siehe AutomationSchedule.
        public bool AutomationEnabled { get; set; } = false;
        public int AutomationDay { get; set; } = (int)DayOfWeek.Sunday;
        public int AutomationMinuteOfDay { get; set; } = 18 * 60;
        public bool AutomationCheckUpdates { get; set; } = true;
        public bool AutomationCleanTemp { get; set; } = false;
        public DateTime? AutomationAnchorUtc { get; set; }
        public DateTime? AutomationLastRunUtc { get; set; }

        // Welche Seite beim Start angezeigt wird, siehe StartupPages.
        public string StartupPage { get; set; } = "Übersicht";

        // Intervall in Sekunden für die Live-CPU/RAM-Anzeige.
        public int LiveUpdateIntervalSeconds { get; set; } = 2;

        // Ob vor dem Löschen von Storage-Kategorien ein Bestätigungsdialog erscheint.
        public bool ShowDeleteConfirmations { get; set; } = true;

        // Zeitpunkt (UTC) der letzten erfolgreichen Speicher-Bereinigung. Null,
        // falls noch nie bereinigt wurde.
        public DateTime? LastCleanupUtc { get; set; }
        public DateTime? LastSeenPcChangesUtc { get; set; }

        // Sprache der Oberfläche: "de" oder "en".
        public string Language { get; set; } = "de";

        // Ob die Sprachauswahl beim allerersten Start schon gezeigt wurde.
        public bool HasChosenLanguage { get; set; } = false;

        // Wird nur direkt nach der ersten Sprachauswahl abgefragt. Wer WinVora
        // schon benutzt, bekommt die Einführung deshalb nicht ungefragt.
        public bool IntroductionDone { get; set; } = false;

        // Verlauf der letzten Aktionen (Bereinigung, Updates, Deinstallation) -
        // wird auf der Dashboard-Seite als kleine Liste angezeigt.
        public System.Collections.Generic.List<ActivityLogEntry> ActivityLog { get; set; } = new();
        public System.Collections.Generic.List<DeferredUpdateEntry> DeferredUpdates { get; set; } = new();
        public System.Collections.Generic.List<string> IgnoredUpdateIds { get; set; } = new();
        public System.Collections.Generic.List<IneffectiveUpdateEntry> IneffectiveUpdates { get; set; } = new();
        public System.Collections.Generic.List<string> ElevatedUpdateIds { get; set; } = new();
        public System.Collections.Generic.List<string> ShutdownUpdateIds { get; set; } = new();
        public System.Collections.Generic.List<string> HiddenDashboardCards { get; set; } = new();
        public System.Collections.Generic.List<string> DashboardCardOrder { get; set; } = new()
        {
            "Updates", "Security", "Storage", "Cpu", "Ram", "Gpu"
        };
        public System.Collections.Generic.List<string> RecentCommands { get; set; } = new();

        public bool NotifyUpdateCompletion { get; set; } = true;
        public bool NotifyRestartRequired { get; set; } = true;
        public bool ConfirmRecycleBinCleanup { get; set; } = true;
        public bool ConfirmBrowserCleanup { get; set; } = true;
        public bool OfferUninstallLeftoverScan { get; set; } = true;
        public bool OfferRestorePoint { get; set; } = false;
        public bool ShowSensorHint { get; set; } = true;
        public bool GreetWithName { get; set; } = true;
        public bool ShowTrayIcon { get; set; } = true;
        public bool MeasureDayUsage { get; set; } = true;
        // Warnungen vor Hitze, Dauerlast und voller Festplatte.
        public bool WarnAboutProblems { get; set; } = true;
        public DateTime? LastLowSpaceWarningUtc { get; set; }
        // Aussetzer des Internets aufzeichnen. Das fragt regelmäßig einen Server ab, deshalb nur auf Wunsch.
        public bool WatchInternet { get; set; } = false;
        // Zustimmung zur Messung über M-Lab, das die Ergebnisse veröffentlicht.
        public bool SpeedTestAccepted { get; set; } = false;

        public int? WindowX { get; set; }
        public int? WindowY { get; set; }
        public int WindowWidth { get; set; } = 1280;
        public int WindowHeight { get; set; } = 800;
        public int? SettingsWindowX { get; set; }
        public int? SettingsWindowY { get; set; }
        public int SettingsWindowWidth { get; set; } = 560;
        public int SettingsWindowHeight { get; set; } = 680;
        public int? ChangelogWindowX { get; set; }
        public int? ChangelogWindowY { get; set; }
        public int ChangelogWindowWidth { get; set; } = 560;
        public int ChangelogWindowHeight { get; set; } = 720;

        private static string SettingsFilePath => AppDataPaths.File("settings.json");

        private static readonly SettingsStore Store = new(SettingsFilePath, Parse, (message, ex) =>
        {
            if (ex == null) Logger.Log(message);
            else Logger.LogError(message, ex);
        });

        internal static SettingsLoadOutcome LoadOutcome => Store.LoadOutcome;

        public static AppSettings Load() => Store.Load();

        // Wirft, wenn der Inhalt keine gültigen Einstellungen enthält.
        internal static AppSettings Parse(string json)
        {
            using var document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("Einstellungen sind kein JSON-Objekt.");

            var loaded = JsonSerializer.Deserialize<AppSettings>(json)
                ?? throw new InvalidDataException("Einstellungen sind leer.");
            if (!root.TryGetProperty(nameof(ColorScheme), out _) && ReadLegacyFlag(root, "DarkMode") is bool dark)
                loaded.ColorScheme = dark ? "Dark" : "Light";
            if (!root.TryGetProperty(nameof(AnimationMode), out _) && ReadLegacyFlag(root, "ReducedMotion") is bool reduced)
                loaded.AnimationMode = reduced ? "Reduced" : "Full";
            loaded.Validate();
            return loaded;
        }

        private static bool? ReadLegacyFlag(JsonElement root, string name) =>
            root.TryGetProperty(name, out JsonElement value) && value.ValueKind is (JsonValueKind.True or JsonValueKind.False)
                ? value.GetBoolean()
                : null;

        internal static readonly string[] StartupPages =
            ["Übersicht", "Updates", "Uninstall", "Autostart", "Storage", "Performance", "Processes", "System", "History"];

        internal void Validate()
        {
            if (Array.IndexOf(StartupPages, StartupPage) < 0)
                StartupPage = "Übersicht";

            int[] intervals = { 1, 2, 5, 10 };
            if (Array.IndexOf(intervals, LiveUpdateIntervalSeconds) < 0)
                LiveUpdateIntervalSeconds = 2;

            if (Language is not ("de" or "en")) Language = "de";
            if (ColorScheme is not ("System" or "Dark" or "Light"))
                ColorScheme = "System";
            if (UpdateChannel is not ("Stable" or "Beta")) UpdateChannel = "Stable";
            if (AnimationMode is not ("Full" or "Reduced" or "Off"))
                AnimationMode = "Full";
            if (AutomationDay is < 0 or > 6) AutomationDay = (int)DayOfWeek.Sunday;
            if (AutomationMinuteOfDay is < 0 or >= 24 * 60) AutomationMinuteOfDay = 18 * 60;
            GlassIntensity = Math.Clamp(GlassIntensity, 0, 64);
            WindowWidth = Math.Clamp(WindowWidth, 900, 3840);
            WindowHeight = Math.Clamp(WindowHeight, 650, 2160);
            SettingsWindowWidth = Math.Clamp(SettingsWindowWidth, 420, 1920);
            SettingsWindowHeight = Math.Clamp(SettingsWindowHeight, 480, 1440);
            ChangelogWindowWidth = Math.Clamp(ChangelogWindowWidth, 480, 1920);
            ChangelogWindowHeight = Math.Clamp(ChangelogWindowHeight, 520, 1440);
            ActivityLog ??= new();
            HiddenDashboardCards ??= new();
            DashboardCardOrder ??= new();
            RecentCommands ??= new();
            WatchedFolders ??= new();
            WatchedFolders = WatchedFolders.Where(path => !string.IsNullOrWhiteSpace(path))
                .Distinct(StringComparer.OrdinalIgnoreCase).Take(20).ToList();
            StorageGrowthWarningBytes = Math.Clamp(StorageGrowthWarningBytes, 100L * 1024 * 1024, 100L * 1024 * 1024 * 1024);
            foreach (string key in new[] { "Updates", "Security", "Storage", "Cpu", "Ram", "Gpu" })
                if (!DashboardCardOrder.Contains(key, StringComparer.OrdinalIgnoreCase))
                    DashboardCardOrder.Add(key);
            DeferredUpdates ??= new();
            IgnoredUpdateIds ??= new();
            IneffectiveUpdates ??= new();
            IneffectiveUpdates.RemoveAll(entry => string.IsNullOrWhiteSpace(entry?.PackageId) || entry.Version == null || entry.Available == null);
            ElevatedUpdateIds ??= new();
            ShutdownUpdateIds ??= new();
            DeferredUpdates.RemoveAll(entry => string.IsNullOrWhiteSpace(entry.PackageId));
            IgnoredUpdateIds = IgnoredUpdateIds
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            ElevatedUpdateIds = ElevatedUpdateIds.Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            ShutdownUpdateIds = ShutdownUpdateIds.Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static string GetSettingsFilePath() => SettingsFilePath;

        // Meldet jeden Speichervorgang, damit Änderungen auf der Rückgängig-Seite landen.
        internal static Action<AppSettings>? Saved { get; set; }

        public void Save()
        {
            Store.Save(this);
            NotifySaved();
        }

        // Ersetzt den gespeicherten Stand samt Sicherung, etwa beim Zurücksetzen.
        internal void SaveAsReplacement()
        {
            Store.Replace(this);
            NotifySaved();
        }

        private void NotifySaved()
        {
            try { Saved?.Invoke(this); }
            catch (Exception ex) { Logger.LogErrorOnce("Geänderte Einstellungen aufzeichnen", ex); }
        }

        internal void SaveCopy(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, SerializeForStorage());
        }

        internal string SerializeForStorage()
        {
            Validate();
            var defaults = new AppSettings();
            var compact = new JsonObject();
            foreach (var property in typeof(AppSettings).GetProperties(BindingFlags.Instance | BindingFlags.Public)
                         .Where(item => item.CanRead &&
                                        item.GetCustomAttribute<System.Text.Json.Serialization.JsonIgnoreAttribute>() == null))
            {
                JsonNode? currentNode = JsonSerializer.SerializeToNode(
                    property.GetValue(this), property.PropertyType, CompactValueOptions);
                JsonNode? defaultNode = JsonSerializer.SerializeToNode(
                    property.GetValue(defaults), property.PropertyType, CompactValueOptions);
                if (!JsonNode.DeepEquals(currentNode, defaultNode))
                    compact[property.Name] = currentNode;
            }
            return compact.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        }
    }
}
