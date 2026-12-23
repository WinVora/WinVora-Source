using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace WinVora
{
    internal static class WingetTableParser
    {
        // "Publisher Url" und "Publisher Support Url" folgen in der Ausgabe
        // danach und hätten den Namen sonst durch eine Adresse ersetzt.
        public static bool IsPublisherKey(string key) =>
            key.Equals("Publisher", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Herausgeber", StringComparison.OrdinalIgnoreCase);

        public static WingetPackage? Parse(string line, int[]? columns)
        {
            if (columns == null) return null;

            string Slice(int index)
            {
                if (index >= columns.Length) return "";
                int start = columns[index];
                int end = index + 1 < columns.Length ? columns[index + 1] : line.Length;
                if (start < 0 || start >= line.Length) return "";
                end = Math.Max(start, Math.Min(end, line.Length));
                return line.Substring(start, end - start).Trim();
            }

            var package = new WingetPackage
            {
                Name = Slice(0),
                Id = Slice(1),
                Version = Slice(2),
                Available = Slice(3),
                Source = Slice(4)
            };
            return string.IsNullOrWhiteSpace(package.Name) ? null : package;
        }

        // Paket-IDs, Versionen und Quellen enthalten keine Leerzeichen. Dadurch
        // lässt sich eine Zeile notfalls auch ohne exakte Spaltenpositionen lesen.
        private static readonly Regex RowWithSource = new(
            @"^(?<name>\S.*?)\s+(?<id>\S+)\s+(?<version>(?:[<>] )?\S+)\s+(?<available>\S*\d\S*)\s+(?<source>[A-Za-z]\S*)$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex RowWithoutSource = new(
            @"^(?<name>\S.*?)\s+(?<id>\S+)\s+(?<version>(?:[<>] )?\S*\d\S*)\s+(?<available>\S*\d\S*)$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>
        /// Liest eine Zeile der Updatetabelle. Hinweise wie "2 Aktualisierungen
        /// verfügbar" ergeben null, weil sie keine vollständigen Paketdaten enthalten.
        /// </summary>
        public static WingetPackage? ParseUpgradeRow(string line, int[]? columns)
        {
            if (columns == null) return null;
            if (columns.Length >= 4 && StartsAtColumns(line, columns))
            {
                WingetPackage? package = Parse(line, columns);
                if (package != null && IsComplete(package)) return package;
            }

            var match = (columns.Length >= 5 ? RowWithSource : RowWithoutSource).Match(line.Trim());
            if (!match.Success) return null;
            var fallback = new WingetPackage
            {
                Name = match.Groups["name"].Value.Trim(),
                Id = match.Groups["id"].Value,
                Version = match.Groups["version"].Value,
                Available = match.Groups["available"].Value,
                Source = match.Groups["source"].Value
            };
            return IsComplete(fallback) ? fallback : null;
        }

        private static bool StartsAtColumns(string line, int[] columns) =>
            columns.Skip(1).Take(3).All(start =>
                start > 0 && start < line.Length && line[start] != ' ' && line[start - 1] == ' ');

        private static bool IsComplete(WingetPackage package) =>
            package.Name.Length > 0 && package.Version.Length > 0 &&
            package.Id.Length > 0 && !package.Id.Any(char.IsWhiteSpace) &&
            package.Available.Any(char.IsDigit) && !package.Available.Any(char.IsWhiteSpace);
    }
}
