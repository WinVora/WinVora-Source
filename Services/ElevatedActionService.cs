using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;

namespace WinVora
{
    /// <summary>
    /// Eng begrenzte Schnittstelle zwischen der normal gestarteten Oberfläche
    /// und einem kurzlebigen, per UAC erhöhten WinVora-Hilfsprozess.
    /// Der Helper akzeptiert ausschließlich die hier aufgeführten Aktionen und
    /// prüft jede Angabe erneut. Freie Pfade oder Befehle nimmt er nicht an.
    /// </summary>
    internal static class ElevatedActionService
    {
        private const string StorageDeleteArgument = "--elevated-storage-delete";
        private const string StartupToggleArgument = "--elevated-startup-toggle";
        private const string RestorePointArgument = "--elevated-restore-point";
        internal const int UserCancelledExitCode = 1223;
        private const int InvalidRequestExitCode = 2;
        private const int NotFoundExitCode = 3;
        private const int MaxStartupIdLength = 512;

        public static bool IsHelperInvocation(IReadOnlyList<string> arguments) =>
            FindAction(arguments) >= 0;

        private static int FindAction(IReadOnlyList<string> arguments)
        {
            for (int index = 0; index < arguments.Count; index++)
                if (arguments[index] is StorageDeleteArgument or StartupToggleArgument or RestorePointArgument)
                    return index;
            return -1;
        }

        public static Task<int> RunStorageDeleteElevatedAsync(IEnumerable<string> categoryKeys)
        {
            string[] keys = categoryKeys
                .Where(key => !string.IsNullOrWhiteSpace(key))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (!TryValidateStorageKeys(keys, out _))
            {
                Logger.Log("Die angeforderte Admin-Aktion enthält ungültige Kategorien.");
                return Task.FromResult(-1);
            }
            return RunElevatedAsync(StorageDeleteArgument, string.Join(';', keys));
        }

        public static async Task<StartupToggleResult> RunStartupToggleElevatedAsync(StartupItem item, bool enabled)
        {
            string[] values = BuildStartupToggleArguments(item.Source, item.Id, enabled);
            if (!TryParseStartupToggle(values, out _, out _, out _)) return StartupToggleResult.Failed;
            int exitCode = await RunElevatedAsync(StartupToggleArgument, values);
            return exitCode switch
            {
                0 => StartupToggleResult.Success,
                UserCancelledExitCode => StartupToggleResult.Cancelled,
                NotFoundExitCode => StartupToggleResult.NotFound,
                _ => StartupToggleResult.Failed
            };
        }

        public static async Task<RestorePointResult> RunCreateRestorePointElevatedAsync() =>
            RestorePointEvaluator.FromExitCode(await RunElevatedAsync(RestorePointArgument));

        private static async Task<int> RunElevatedAsync(string action, params string[] values)
        {
            try
            {
                string? executable = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(executable))
                    throw new InvalidOperationException("Eigener Programmpfad konnte nicht ermittelt werden.");

                var startInfo = new ProcessStartInfo
                {
                    FileName = executable,
                    UseShellExecute = true,
                    Verb = "runas"
                };
                startInfo.ArgumentList.Add(action);
                foreach (string value in values) startInfo.ArgumentList.Add(value);

                using Process? helper = Process.Start(startInfo);
                if (helper == null) return -1;
                await helper.WaitForExitAsync();
                return helper.ExitCode;
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == UserCancelledExitCode)
            {
                Logger.Log($"Admin-Aktion {action} vom Nutzer abgebrochen (UAC verweigert).");
                return UserCancelledExitCode;
            }
            catch (Exception ex)
            {
                Logger.LogError($"Admin-Helper starten ({action})", ex);
                return -1;
            }
        }

        public static async Task<int> ExecuteHelperAsync(IReadOnlyList<string> arguments)
        {
            if (!IsProcessElevated())
            {
                Logger.Log("Admin-Helper ohne erhöhtes Zugriffstoken abgelehnt.");
                return InvalidRequestExitCode;
            }

            int actionIndex = FindAction(arguments);
            if (actionIndex < 0)
            {
                Logger.Log("Ungültiger Aufruf des Admin-Helpers abgelehnt.");
                return InvalidRequestExitCode;
            }

            string[] values = arguments.Skip(actionIndex + 1).ToArray();
            try
            {
                return arguments[actionIndex] switch
                {
                    StorageDeleteArgument => await ExecuteStorageDeleteAsync(values).ConfigureAwait(false),
                    StartupToggleArgument => ExecuteStartupToggle(values),
                    RestorePointArgument when values.Length == 0 =>
                        RestorePointEvaluator.ToExitCode(RestorePointService.Create()),
                    _ => InvalidRequestExitCode
                };
            }
            catch (Exception ex)
            {
                Logger.LogError($"Admin-Helper ausführen ({arguments[actionIndex]})", ex);
                return 1;
            }
        }

        private static async Task<int> ExecuteStorageDeleteAsync(string[] values)
        {
            if (values.Length != 1)
            {
                Logger.Log("Ungültiger Aufruf des Admin-Helpers abgelehnt.");
                return InvalidRequestExitCode;
            }
            string[] keys = values[0]
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (!TryValidateStorageKeys(keys, out List<StorageCategory> categories))
            {
                Logger.Log("Admin-Helper hat unbekannte oder nicht administrative Storage-Kategorien abgelehnt.");
                return InvalidRequestExitCode;
            }

            bool succeeded = true;
            foreach (StorageCategory category in categories)
            {
                var (success, message) = await StorageService.DeleteCategoryAsync(category).ConfigureAwait(false);
                Logger.Log($"Elevierte Löschung '{category.Name}': {(success ? "OK" : "FEHLER")} - {message}");
                succeeded &= success;
            }
            return succeeded ? 0 : 1;
        }

        private static int ExecuteStartupToggle(string[] values)
        {
            if (!TryParseStartupToggle(values, out StartupSource source, out string id, out bool enabled))
            {
                Logger.Log("Admin-Helper hat eine ungültige Autostart-Anfrage abgelehnt.");
                return InvalidRequestExitCode;
            }

            // Der Eintrag wird hier neu gesucht. Übergeben wird nur sein Name,
            // Befehl und Speicherort stammen immer aus Windows selbst.
            StartupItem? item = StartupSourceService.Find(source, id);
            if (item == null) return NotFoundExitCode;
            StartupToggleResult result = StartupSourceService.SetEnabled(item, enabled);
            Logger.Log($"Elevierte Autostart-Änderung ({source}, {item.Name}, aktiv={enabled}): {result}");
            return result switch
            {
                StartupToggleResult.Success => 0,
                StartupToggleResult.NotFound => NotFoundExitCode,
                _ => 1
            };
        }

        internal static string[] BuildStartupToggleArguments(StartupSource source, string id, bool enabled) =>
            new[] { source.ToString(), enabled ? "on" : "off", Convert.ToBase64String(Encoding.UTF8.GetBytes(id)) };

        internal static bool TryParseStartupToggle(
            IReadOnlyList<string> values, out StartupSource source, out string id, out bool enabled)
        {
            source = default;
            id = string.Empty;
            enabled = false;
            if (values.Count != 3) return false;

            // Feste Liste statt Enum.Parse: Zahlenwerte und Benutzerquellen
            // gehören nicht in den erhöhten Prozess.
            StartupSource? requested = values[0] switch
            {
                nameof(StartupSource.MachineRun) => StartupSource.MachineRun,
                nameof(StartupSource.MachineRun32) => StartupSource.MachineRun32,
                nameof(StartupSource.MachineFolder) => StartupSource.MachineFolder,
                nameof(StartupSource.ScheduledTask) => StartupSource.ScheduledTask,
                _ => null
            };
            if (requested == null || values[1] is not ("on" or "off")) return false;

            try { id = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(Convert.FromBase64String(values[2])); }
            catch (Exception ex) when (ex is FormatException or ArgumentException) { return false; }
            if (string.IsNullOrWhiteSpace(id) || id.Length > MaxStartupIdLength || id.Any(char.IsControl)) return false;
            if (requested == StartupSource.ScheduledTask &&
                (!id.StartsWith('\\') || StartupTaskParser.IsMicrosoftTask(id))) return false;

            source = requested.Value;
            enabled = values[1] == "on";
            return true;
        }

        internal static bool TryValidateStorageKeys(IEnumerable<string> requestedKeys, out List<StorageCategory> categories)
        {
            categories = new List<StorageCategory>();
            string[] keys = requestedKeys.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (keys.Length == 0 || keys.Length > 32 || keys.Any(key => key.Length > 64)) return false;

            var available = StorageService.GetCategoryDefinitions()
                .Where(category => category.RequiresAdmin)
                .ToDictionary(category => category.Key, StringComparer.OrdinalIgnoreCase);
            foreach (string key in keys)
            {
                if (!available.TryGetValue(key, out StorageCategory? category)) return false;
                categories.Add(category);
            }
            return true;
        }

        private static bool IsProcessElevated()
        {
            try
            {
                using WindowsIdentity identity = WindowsIdentity.GetCurrent();
                return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch (Exception ex)
            {
                Logger.LogErrorOnce("Admin-Helper-Token prüfen", ex);
                return false;
            }
        }
    }
}
