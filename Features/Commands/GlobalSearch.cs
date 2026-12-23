using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace WinVora
{
    // Die Reihenfolge entscheidet bei gleich guten Treffern.
    internal enum SearchKind { Page, Function, Setting, Update, Program }

    internal sealed record SearchEntry(
        string Key,
        SearchKind Kind,
        string Title,
        string Glyph,
        Func<Task> Run,
        string Detail = "",
        string Keywords = "",
        string Shortcut = "");

    // Sucht nur in bereits geladenen Einträgen und kennt keine Oberfläche.
    internal static class GlobalSearch
    {
        public const int MaxResults = 40;
        private const int MaxPerKind = 12;
        private const int NoMatch = int.MaxValue;
        private const CompareOptions Options = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

        public static IReadOnlyList<SearchEntry> Find(
            IEnumerable<SearchEntry> entries, string? query, IReadOnlyList<string> recentKeys)
        {
            string[] words = (query ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

            int Recent(SearchEntry entry)
            {
                for (int index = 0; index < recentKeys.Count; index++)
                    if (recentKeys[index].Equals(entry.Key, StringComparison.OrdinalIgnoreCase)) return index;
                return int.MaxValue;
            }

            if (words.Length == 0)
            {
                // Ohne Eingabe: zuletzt Benutztes, danach Seiten und Funktionen.
                return entries
                    .Where(entry => entry.Kind is SearchKind.Page or SearchKind.Function || Recent(entry) != int.MaxValue)
                    .OrderBy(Recent).ThenBy(entry => entry.Kind)
                    .Take(MaxResults).ToList();
            }

            var counts = new Dictionary<SearchKind, int>();
            return entries
                .Select(entry => (Entry: entry, Rank: Rank(entry, words)))
                .Where(match => match.Rank != NoMatch)
                .OrderBy(match => match.Rank)
                .ThenBy(match => match.Entry.Kind)
                .ThenBy(match => Recent(match.Entry))
                .ThenBy(match => StartsWith(match.Entry.Title, words[0]) ? 0 : 1)
                .ThenBy(match => match.Entry.Title, StringComparer.CurrentCultureIgnoreCase)
                .Select(match => match.Entry)
                .Where(entry =>
                {
                    int used = counts.GetValueOrDefault(entry.Kind);
                    counts[entry.Kind] = used + 1;
                    return used < MaxPerKind;
                })
                .Take(MaxResults).ToList();
        }

        // Kleiner ist besser. Jedes eingegebene Wort muss irgendwo vorkommen.
        private static int Rank(SearchEntry entry, string[] words)
        {
            string query = string.Join(' ', words);
            CompareInfo compare = CultureInfo.InvariantCulture.CompareInfo;
            if (compare.Compare(entry.Title, query, Options) == 0) return 0;
            int worst = 0;
            foreach (string word in words)
            {
                int rank = AtWordStart(entry.Title, word) ? 2
                    : compare.IndexOf(entry.Title, word, Options) >= 0 ? 3
                    : AtWordStart(entry.Keywords, word) ? 4
                    : compare.IndexOf(entry.Detail, word, Options) >= 0 ? 5
                    : NoMatch;
                if (rank == NoMatch) return NoMatch;
                worst = Math.Max(worst, rank);
            }
            return worst;
        }

        private static bool StartsWith(string text, string word) =>
            CultureInfo.InvariantCulture.CompareInfo.IsPrefix(text, word, Options);

        private static bool AtWordStart(string text, string word)
        {
            CompareInfo compare = CultureInfo.InvariantCulture.CompareInfo;
            for (int start = 0; start < text.Length;)
            {
                int index = compare.IndexOf(text, word, start, Options);
                if (index < 0) return false;
                if (index == 0 || !char.IsLetterOrDigit(text[index - 1])) return true;
                start = index + 1;
            }
            return false;
        }

        // Nächste Zeile für die Pfeiltasten, am Ende geht es von vorn weiter.
        public static int Move(int current, int offset, int count) =>
            count == 0 ? -1
            : current < 0 ? (offset > 0 ? 0 : count - 1)
            : ((current + offset) % count + count) % count;
    }
}
