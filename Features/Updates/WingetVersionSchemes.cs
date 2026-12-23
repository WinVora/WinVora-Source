using System;
using System.Linq;

namespace WinVora
{
    // Google Play Spiele zählt nach Jahr.Monat.Build (26.12.154.2). WinGet nennt
    // dagegen die Nummer von Googles Installationsprogramm (160.0.8193.0) und
    // bietet das Update deshalb endlos an. Installieren kann das nie auflösen.
    internal static class WingetVersionSchemes
    {
        private static readonly string[] AffectedIds = { "Google.PlayGames", "Google.PlayGames.Beta" };

        public static bool IsAffected(string packageId) =>
            AffectedIds.Contains(packageId, StringComparer.OrdinalIgnoreCase);

        // Haben beide Versionen dieselbe Form, bleibt es ein normales Update.
        public static bool AreIncomparable(WingetPackage package) =>
            IsAffected(package.Id) &&
            ((IsAppVersion(package.Version) && IsInstallerVersion(package.Available)) ||
             (IsInstallerVersion(package.Version) && IsAppVersion(package.Available)));

        private static bool IsAppVersion(string version) =>
            Parse(version) is { Length: 4 } parts && parts[0] is >= 20 and <= 99 && parts[1] is >= 1 and <= 12;

        private static bool IsInstallerVersion(string version) =>
            Parse(version) is { Length: > 1 } parts && parts[0] >= 100;

        private static int[]? Parse(string version)
        {
            // WinGet stellt ungenauen Angaben "<" oder ">" voran.
            string[] parts = version.TrimStart('<', '>', ' ').Trim().Split('.');
            var numbers = new int[parts.Length];
            for (int index = 0; index < parts.Length; index++)
                if (!int.TryParse(parts[index], System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out numbers[index])) return null;
            return numbers;
        }
    }
}
