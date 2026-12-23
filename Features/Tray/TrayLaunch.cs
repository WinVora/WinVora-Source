using System;
using System.Collections.Generic;
using System.Linq;

namespace WinVora
{
    // Startparameter für den minimierten Start mit Windows.
    internal static class TrayLaunch
    {
        public const string Argument = "--tray";

        public static bool IsRequested(IEnumerable<string>? arguments) =>
            arguments?.Any(argument => string.Equals(argument, Argument, StringComparison.OrdinalIgnoreCase)) == true;

        // Bei einem zweiten Start liefert Windows nur die ganze Befehlszeile.
        public static bool IsRequested(string? commandLine) =>
            IsRequested((commandLine ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));

        public static string BuildRunCommand(string executablePath, bool minimized) =>
            minimized ? $"\"{executablePath}\" {Argument}" : $"\"{executablePath}\"";
    }
}
