using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;

namespace WinVora
{
    internal enum ElevatedRestartResult { Started, Cancelled, Failed }

    /// <summary>
    /// Startet WinVora auf ausdrücklichen Wunsch einmalig mit Administratorrechten neu.
    /// Die neue Instanz wartet, bis die alte beendet ist. Erst dann übernimmt sie die
    /// Einzelinstanz-Sperre, sonst würde sie sich selbst wieder beenden.
    /// </summary>
    internal static class ElevatedRestart
    {
        private const string Argument = "--restart-elevated";
        private static readonly TimeSpan HandoverTimeout = TimeSpan.FromSeconds(20);

        public static bool IsElevated { get; } = ReadElevation();

        public static Task<ElevatedRestartResult> StartAsync() => Task.Run(() =>
        {
            try
            {
                string executable = Environment.ProcessPath
                    ?? throw new InvalidOperationException("Eigener Programmpfad konnte nicht ermittelt werden.");
                var startInfo = new ProcessStartInfo(executable) { UseShellExecute = true, Verb = "runas" };
                startInfo.ArgumentList.Add(Argument);
                startInfo.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
                using Process? started = SystemAccess.Process.Start(startInfo);
                return started != null ? ElevatedRestartResult.Started : ElevatedRestartResult.Failed;
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == ElevatedActionService.UserCancelledExitCode)
            {
                Logger.Log("Neustart als Administrator abgebrochen (UAC verweigert).");
                return ElevatedRestartResult.Cancelled;
            }
            catch (Exception ex)
            {
                Logger.LogError("Neustart als Administrator", ex);
                return ElevatedRestartResult.Failed;
            }
        });

        internal static bool TryGetPreviousProcess(IReadOnlyList<string> arguments, out int processId)
        {
            processId = 0;
            for (int index = 0; index + 1 < arguments.Count; index++)
                if (string.Equals(arguments[index], Argument, StringComparison.Ordinal))
                    return int.TryParse(arguments[index + 1], NumberStyles.None, CultureInfo.InvariantCulture, out processId) &&
                           processId > 0 && processId != Environment.ProcessId;
            return false;
        }

        /// <summary>Wartet auf das Ende der alten Instanz. Fremde Prozesse werden nie abgewartet.</summary>
        public static async Task WaitForPreviousInstanceAsync(IReadOnlyList<string> arguments)
        {
            if (!TryGetPreviousProcess(arguments, out int processId)) return;
            try
            {
                using Process previous = Process.GetProcessById(processId);
                using Process current = Process.GetCurrentProcess();
                if (!string.Equals(previous.ProcessName, current.ProcessName, StringComparison.OrdinalIgnoreCase)) return;
                using var timeout = new CancellationTokenSource(HandoverTimeout);
                await previous.WaitForExitAsync(timeout.Token);
            }
            catch (ArgumentException) { /* Die alte Instanz ist schon beendet. */ }
            catch (OperationCanceledException) { Logger.Log("Die vorherige Instanz wurde nicht rechtzeitig beendet."); }
            catch (Exception ex) { Logger.LogError("Auf vorherige Instanz warten", ex); }
        }

        public static bool IsAnotherInstanceRunning()
        {
            using Process current = Process.GetCurrentProcess();
            bool found = false;
            foreach (Process process in Process.GetProcessesByName(current.ProcessName))
            {
                using (process) found |= process.Id != current.Id && process.SessionId == current.SessionId;
            }
            return found;
        }

        private static bool ReadElevation()
        {
            try
            {
                using WindowsIdentity identity = WindowsIdentity.GetCurrent();
                return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch (Exception ex)
            {
                Logger.LogErrorOnce("Administratorstatus lesen", ex);
                return false;
            }
        }
    }
}
