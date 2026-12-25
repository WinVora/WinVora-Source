using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace WinVora
{
    // Einstellungen, deren Änderungen auf der Rückgängig-Seite erscheinen. Fenstergrößen,
    // Zeitpunkte und Listen, die WinVora selbst pflegt, gehören nicht dazu.
    internal static class SettingChanges
    {
        private static readonly Dictionary<string, Func<string>> Labels = new(StringComparer.Ordinal)
        {
            [nameof(AppSettings.UpdateChannel)] = () => Localization.T("Undo.UpdateChannel"),
            [nameof(AppSettings.ColorScheme)] = () => Localization.T("Settings.ColorScheme"),
            [nameof(AppSettings.UseMica)] = () => Localization.T("Settings.UseMica"),
            [nameof(AppSettings.GlassIntensity)] = () => Localization.T("Settings.Glass"),
            [nameof(AppSettings.AnimationMode)] = () => Localization.T("Settings.Animations"),
            [nameof(AppSettings.StartupPage)] = () => Localization.T("Settings.StartupPage"),
            [nameof(AppSettings.Language)] = () => Localization.T("Settings.LanguageLabel"),
            [nameof(AppSettings.LiveUpdateIntervalSeconds)] = () => Localization.T("Settings.UpdateInterval"),
            [nameof(AppSettings.AutoStartWithWindows)] = () => Localization.T("Undo.WinVoraAutostart"),
            [nameof(AppSettings.AutoStartMinimized)] = () => Localization.T("Undo.StartMinimized"),
            [nameof(AppSettings.KeepRunningInTray)] = () => Localization.T("Tray.KeepRunning"),
            [nameof(AppSettings.ShowDeleteConfirmations)] = () => Localization.T("Settings.DeleteConfirm"),
            [nameof(AppSettings.NotifyUpdateCompletion)] = () => Localization.T("Undo.NotifyUpdates"),
            [nameof(AppSettings.NotifyRestartRequired)] = () => Localization.T("Undo.NotifyRestart"),
            [nameof(AppSettings.ShowTrayIcon)] = () => Localization.T("Tray.ShowIcon"),
            [nameof(AppSettings.MeasureDayUsage)] = () => Localization.T("Day.Setting"),
            [nameof(AppSettings.WarnAboutProblems)] = () => Localization.T("Alert.Setting"),
            [nameof(AppSettings.WatchInternet)] = () => Localization.T("Outage.Setting"),
            [nameof(AppSettings.GreetWithName)] = () => Localization.T("Settings.GreetWithName"),
            [nameof(AppSettings.ShowSensorHint)] = () => Localization.T("Sensor.Setting"),
            [nameof(AppSettings.AutomationEnabled)] = () => Localization.T("Automation.Enable"),
            [nameof(AppSettings.AutomationDay)] = () => Localization.T("Undo.AutomationDay"),
            [nameof(AppSettings.AutomationMinuteOfDay)] = () => Localization.T("Undo.AutomationTime"),
            [nameof(AppSettings.AutomationCheckUpdates)] = () => Localization.T("Undo.AutomationUpdates"),
            [nameof(AppSettings.AutomationCleanTemp)] = () => Localization.T("Undo.AutomationClean"),
            [nameof(AppSettings.ConfirmRecycleBinCleanup)] = () => Localization.T("Undo.ProtectRecycleBin"),
            [nameof(AppSettings.ConfirmBrowserCleanup)] = () => Localization.T("Undo.ProtectBrowser"),
            [nameof(AppSettings.OfferUninstallLeftoverScan)] = () => Localization.T("Undo.LeftoverScan"),
            [nameof(AppSettings.OfferRestorePoint)] = () => Localization.T("Undo.RestorePoint"),
            [nameof(AppSettings.StorageGrowthWarningBytes)] = () => Localization.T("Undo.FolderGrowth"),
            [nameof(AppSettings.HiddenDashboardCards)] = () => Localization.T("Undo.DashboardHidden"),
            [nameof(AppSettings.DashboardCardOrder)] = () => Localization.T("Undo.DashboardOrder"),
        };

        public static IReadOnlyCollection<string> Names => Labels.Keys;

        public static bool IsKnown(string name) => Labels.ContainsKey(name);

        public static string Label(string name) => Labels.TryGetValue(name, out var label) ? label() : name;

        public static Dictionary<string, string> Capture(AppSettings settings) =>
            Labels.Keys.ToDictionary(name => name, name =>
            {
                PropertyInfo property = Property(name);
                return JsonSerializer.Serialize(property.GetValue(settings), property.PropertyType);
            }, StringComparer.Ordinal);

        public static IEnumerable<ChangeRecord> Compare(
            IReadOnlyDictionary<string, string> before, IReadOnlyDictionary<string, string> after, DateTime nowUtc) =>
            Labels.Keys.Where(name => before[name] != after[name]).Select(name => new ChangeRecord
            {
                TimestampUtc = nowUtc,
                Kind = ChangeKind.Setting,
                Target = name,
                Name = name,
                OldValue = before[name],
                NewValue = after[name]
            });

        public static void Apply(AppSettings settings, string name, string json)
        {
            PropertyInfo property = Property(name);
            property.SetValue(settings, JsonSerializer.Deserialize(json, property.PropertyType));
            settings.Validate();
        }

        public static string Describe(string name, string json)
        {
            try
            {
                using JsonDocument document = JsonDocument.Parse(json);
                JsonElement value = document.RootElement;
                return value.ValueKind switch
                {
                    JsonValueKind.True => Localization.T("Settings.On"),
                    JsonValueKind.False => Localization.T("Settings.Off"),
                    JsonValueKind.Array => value.GetArrayLength() == 0
                        ? Localization.T("Undo.None")
                        : string.Join(", ", value.EnumerateArray().Select(item => Word("Undo.Card.", item.GetString() ?? ""))),
                    JsonValueKind.Number => DescribeNumber(name, value.GetInt64()),
                    _ => Word($"Undo.{name}.", value.GetString() ?? "")
                };
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
            {
                return json;
            }
        }

        private static string DescribeNumber(string name, long number) => name switch
        {
            nameof(AppSettings.GlassIntensity) => Localization.T($"Settings.Glass.{GlassRules.FromIntensity((int)number)}"),
            nameof(AppSettings.LiveUpdateIntervalSeconds) =>
                Localization.F(number == 1 ? "Settings.IntervalSecond" : "Settings.IntervalSeconds", number),
            nameof(AppSettings.AutomationDay) => CultureInfo.GetCultureInfo(Localization.CultureName)
                .DateTimeFormat.GetDayName((DayOfWeek)Math.Clamp(number, 0, 6)),
            nameof(AppSettings.AutomationMinuteOfDay) => $"{number / 60:00}:{number % 60:00}",
            nameof(AppSettings.StorageGrowthWarningBytes) => StorageService.FormatBytes(number),
            _ => number.ToString(CultureInfo.CurrentCulture)
        };

        private static string Word(string prefix, string value) =>
            Localization.All.ContainsKey(prefix + value) ? Localization.T(prefix + value) : value;

        private static PropertyInfo Property(string name) =>
            typeof(AppSettings).GetProperty(name) ?? throw new ArgumentException($"Unbekannte Einstellung: {name}", nameof(name));
    }
}
