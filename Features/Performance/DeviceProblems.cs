using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Threading;

namespace WinVora
{
    internal sealed record DeviceProblem(string? Name, string DeviceId, int Code)
    {
        public string? Vendor => DeviceProblemCatalog.FindVendor(DeviceId);

        // Kurze Hardware-ID ohne die Nummer der einzelnen Instanz.
        public string ShortId
        {
            get
            {
                string[] parts = DeviceId.Split('\\');
                return parts.Length < 2 ? DeviceId : parts[0] + "\\" + string.Join('&', parts[1].Split('&').Take(2));
            }
        }
    }

    internal static class DeviceProblemCatalog
    {
        /// <summary>
        /// Ordnet einen ConfigManagerErrorCode einer verständlichen Erklärung zu.
        /// Zu jedem Namen gibt es die Texte "Device.{Name}" und "Device.{Name}Step".
        /// </summary>
        public static string GetReason(int code) => code switch
        {
            28 => "NoDriver",
            1 or 18 or 19 or 31 or 32 or 37 or 39 or 40 or 41 => "Driver",
            10 => "Start",
            43 => "Reported",
            14 or 21 or 38 or 50 or 54 => "Restart",
            3 or 12 or 16 or 33 or 34 or 35 or 36 => "Resources",
            24 or 45 => "Missing",
            29 => "Firmware",
            47 => "Removed",
            48 or 52 => "Blocked",
            _ => "Other"
        };

        public static readonly IReadOnlyList<string> Reasons = new[]
        {
            "NoDriver", "Driver", "Start", "Reported", "Restart", "Resources", "Missing", "Firmware", "Removed", "Blocked", "Other"
        };

        // Ein ausstehender Neustart oder ein sicher entferntes Gerät ist kein Fehler.
        public static ProblemUrgency Rate(int code) => GetReason(code) switch
        {
            "Restart" or "Removed" or "Missing" => ProblemUrgency.Low,
            _ => ProblemUrgency.Medium
        };

        public static string? FindVendor(string deviceId)
        {
            string id = deviceId.ToUpperInvariant();
            if (id.StartsWith(@"PCI\", StringComparison.Ordinal) || id.StartsWith(@"HDAUDIO\", StringComparison.Ordinal))
            {
                int start = id.IndexOf("VEN_", StringComparison.Ordinal);
                if (start < 0 || id.Length < start + 8) return null;
                return id.Substring(start + 4, 4) switch
                {
                    "8086" => "Intel",
                    "10DE" => "NVIDIA",
                    "1002" or "1022" => "AMD",
                    "10EC" => "Realtek",
                    "14C3" => "MediaTek",
                    "168C" or "17CB" => "Qualcomm",
                    "14E4" => "Broadcom",
                    "1B21" => "ASMedia",
                    _ => null
                };
            }
            if (id.StartsWith(@"ACPI\INTC", StringComparison.Ordinal)) return "Intel";
            if (id.StartsWith(@"ACPI\AMDI", StringComparison.Ordinal)) return "AMD";
            return null;
        }

        // Namenlose Geräte des Prozessorherstellers ohne Treiber gehören meist zum Chipsatz.
        public static bool LooksLikeChipset(DeviceProblem device) =>
            device.Code == 28 && (device.Vendor is "Intel" or "AMD");
    }

    internal static class DeviceProblemReader
    {
        private static readonly string[] Properties = { "Name", "PNPDeviceID", "ConfigManagerErrorCode" };

        /// <summary>Geräte mit Fehlercode. 22 heißt: bewusst deaktiviert, 45: gerade nicht angeschlossen.</summary>
        public static IReadOnlyList<DeviceProblem> Read(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            return SystemAccess.Wmi.Query(@"root\CIMV2",
                    "SELECT Name, PNPDeviceID, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0 " +
                    "AND ConfigManagerErrorCode <> 22 AND ConfigManagerErrorCode <> 45", Properties)
                .Select(row => new DeviceProblem(
                    row["Name"]?.ToString()?.Trim() is { Length: > 0 } name ? name : null,
                    row["PNPDeviceID"]?.ToString() ?? "",
                    Convert.ToInt32(row["ConfigManagerErrorCode"] ?? 0)))
                .OrderByDescending(device => DeviceProblemCatalog.Rate(device.Code))
                .ThenBy(device => device.Name ?? "~", StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        /// <summary>
        /// Name eines Anschlusses und der Geräte, die direkt daran hängen. Passt die
        /// Hardware-ID auf mehrere Geräte, bleibt beides leer statt geraten.
        /// </summary>
        public static (string? Name, IReadOnlyList<string> Attached) DescribeConnection(string? hardwareId)
        {
            var none = (Name: (string?)null, Attached: (IReadOnlyList<string>)Array.Empty<string>());
            // Der Wert kommt aus dem Ereignisprotokoll und wandert in eine Abfrage.
            if (string.IsNullOrWhiteSpace(hardwareId) || hardwareId.Length > 200 ||
                !hardwareId.All(character => char.IsAsciiLetterOrDigit(character) || character is '\\' or '&' or '_')) return none;
            try
            {
                string pattern = hardwareId.Replace(@"\", @"\\").Replace("_", "[_]");
                using var searcher = new ManagementObjectSearcher(@"root\CIMV2",
                    $"SELECT * FROM Win32_PnPEntity WHERE PNPDeviceID LIKE '{pattern}%'");
                searcher.Options.Timeout = TimeSpan.FromSeconds(4);
                var found = searcher.Get().Cast<ManagementObject>().Take(2).ToList();
                if (found.Count != 1) return none;
                using ManagementObject device = found[0];
                return (device["Name"]?.ToString(), ReadChildren(device));
            }
            catch (Exception ex)
            {
                Logger.LogErrorOnce("Gerät zum Hardwarefehler bestimmen", ex);
                return none;
            }
        }

        private static IReadOnlyList<string> ReadChildren(ManagementObject device)
        {
            using ManagementBaseObject input = device.GetMethodParameters("GetDeviceProperties");
            input["devicePropertyKeys"] = new[] { "DEVPKEY_Device_Children" };
            using ManagementBaseObject output = device.InvokeMethod("GetDeviceProperties", input, null);
            if (output["deviceProperties"] is not ManagementBaseObject[] { Length: > 0 } properties ||
                !properties[0].Properties.Cast<PropertyData>().Any(property => property.Name == "Data") ||
                properties[0]["Data"] is not string[] children) return Array.Empty<string>();
            var names = new List<string>();
            foreach (string child in children.Take(6))
            {
                string id = child.Replace(@"\", @"\\").Replace("'", @"\'");
                foreach (var row in SystemAccess.Wmi.Query(@"root\CIMV2",
                             $"SELECT Name FROM Win32_PnPEntity WHERE PNPDeviceID = '{id}'", "Name"))
                    if (row["Name"]?.ToString() is { Length: > 0 } name) names.Add(name);
            }
            return names;
        }
    }
}
