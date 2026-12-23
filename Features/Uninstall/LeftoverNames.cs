using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace WinVora
{
    /// <summary>
    /// Ordnet Ordnernamen Programmen zu. Verglichen wird immer der ganze Name.
    /// Teiltreffer gibt es bewusst nicht, sonst träfe "Code" auch fremde Ordner.
    /// </summary>
    internal static class LeftoverNames
    {
        private const int MinimumLength = 3;

        // Gehören Windows oder vielen Programmen gemeinsam.
        private static readonly HashSet<string> SharedNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "Microsoft", "Microsoft Corporation", "Windows", "Windows NT", "WindowsApps", "Packages", "Package Cache", "Programs",
            "Program Files", "Common Files", "Common", "Temp", "Tmp", "Cache", "Caches", "Data", "Application Data", "Local",
            "LocalLow", "Roaming", "System", "System32", "Users", "Public", "Default", "Desktop", "Documents", "Downloads",
            "Pictures", "Music", "Videos", "Favorites", "Links", "Start Menu", "Startup", "Templates", "Fonts", "Drivers",
            "Driver", "Tools", "Games", "Apps", "Software", "Setup", "Installer", "Update", "Updates", "Updater", "Logs", "Log",
            "Config", "Settings", "Backup", "Backups", "Service", "Services", "Server", "Client", "Launcher", "Runtime",
            "CrashDumps", "Crash Reports", "Comms", "ConnectedDevicesPlatform", "D3DSCache", "PlaceholderTileLogoFolder",
            "Publishers", "VirtualStore", "SoftwareDistribution", "USOPrivate", "USOShared", "regid.1991-06.com.microsoft",
            "Unbekannt", "Unknown", "WinVora", "Python", "Java", "Node", "npm", "npm-cache", "NuGet", "pip", "Git", "dotnet",
            "Docker", "Android", "SSH", "GnuPG"
        };

        // Herstellerordner enthalten oft Daten mehrerer Programme. Als eigener Fund
        // sind sie tabu, ein genau passender Unterordner darin ist erlaubt.
        private static readonly HashSet<string> VendorNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "Google", "Adobe", "Mozilla", "NVIDIA", "NVIDIA Corporation", "Intel", "AMD", "ATI", "Apple", "Apple Computer", "Oracle",
            "JetBrains", "Logitech", "LogiShrd", "Logi", "Corsair", "Razer", "ASUS", "ASUSTeK", "MSI", "Gigabyte", "Dell", "HP", "Hewlett-Packard",
            "Lenovo", "Acer", "Samsung", "Sony", "Canon", "Epson", "Brother", "Realtek", "Valve", "Steam", "Epic", "Epic Games", "EA",
            "Electronic Arts", "Ubisoft", "Riot Games", "Blizzard", "Blizzard Entertainment", "Battle.net", "Rockstar Games", "Autodesk",
            "VMware", "Cisco", "Citrix", "Unity", "Unity3D", "Unreal Engine", "SquirrelTemp", "Amazon", "Meta", "Facebook"
        };

        private static readonly Regex LegalSuffix = new(
            @"[\s,]+(incorporated|inc|llc|l\.l\.c|ltd|limited|gmbh|ag|se|ab|as|a/s|oy|bv|b\.v|srl|s\.r\.l|s\.r\.o|sa|s\.a|sas|corp|corporation|co|company|kg|ug|e\.k|plc)\.?$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // "(x64)", "(64-bit)", "(User)" und dergleichen, aber keine beliebigen Zusätze.
        private static readonly Regex Architecture = new(
            @"\s*[\(\[]?\b(x64|x86|arm64|64[- ]?bit|32[- ]?bit)([\s,]+(x64|x86|64[- ]?bit|32[- ]?bit|[a-z]{2}([-_][a-z]{2})?))*[\)\]]?$|\s+\((user|machine)\)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex VersionNumber = new(
            @"[\s-]+(version\s+)?v?\d+(\.\d+)+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static IReadOnlySet<string> OfProduct(InstalledProgram program)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string name = program.DisplayName.Trim();
            Add(names, name);
            // Reihenfolge der Zusätze ist je Hersteller verschieden: "Name 1.2 (x64)" oder "Name (x64) 1.2".
            for (int step = 0; step < 3; step++)
            {
                string shorter = VersionNumber.Replace(Architecture.Replace(name, ""), "").Trim();
                if (program.Version.Length > 0 && shorter.EndsWith(" " + program.Version, StringComparison.OrdinalIgnoreCase))
                    shorter = shorter[..^program.Version.Length].Trim();
                if (shorter == name) break;
                name = shorter;
                Add(names, name);
            }
            return names;
        }

        public static IReadOnlySet<string> OfPublisher(InstalledProgram program)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string name = program.Publisher.Trim();
            Add(names, name);
            for (int step = 0; step < 2; step++)
            {
                name = LegalSuffix.Replace(name, "").Trim();
                Add(names, name);
            }
            return names;
        }

        // Im Herstellerordner heißt "Google Chrome" meist nur "Chrome".
        public static IReadOnlySet<string> InsidePublisherFolder(InstalledProgram program)
        {
            var names = new HashSet<string>(OfProduct(program), StringComparer.OrdinalIgnoreCase);
            foreach (string product in names.ToList())
                foreach (string publisher in OfPublisher(program))
                    if (product.StartsWith(publisher + " ", StringComparison.OrdinalIgnoreCase))
                        Add(names, product[(publisher.Length + 1)..].Trim());
            return names;
        }

        public static bool IsShared(string name) => SharedNames.Contains(name);
        public static bool IsVendor(string name) => VendorNames.Contains(name);

        /// <summary>Wie <see cref="OfProduct"/>, aber ohne Leer- und Trennzeichen, für den von Windows gemeldeten Installationsordner.</summary>
        public static string Compact(string name) => string.Concat(name.Where(char.IsLetterOrDigit)).ToUpperInvariant();

        private static void Add(HashSet<string> names, string name)
        {
            if (name.Length >= MinimumLength && name.Any(char.IsLetter) && !name.EndsWith('.') &&
                name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0)
                names.Add(name);
        }
    }
}
