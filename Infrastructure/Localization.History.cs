using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetHistoryTexts() =>
            new Dictionary<string, (string De, string En)>
            {
                ["History.ClearCompleteHistory"] = ("Gesamten Verlauf leeren?", "Clear complete history?"),
                ["History.AllEntriesWillBePermanently"] = ("Alle {0} Einträge werden dauerhaft entfernt.", "All {0} entries will be permanently removed."),
                ["History.OneEntry"] = ("{0} Eintrag", "{0} entry"),
                ["History.Entries"] = ("{0} Einträge", "{0} entries"),
                ["History.Today"] = ("Heute", "Today"),
                ["History.Yesterday"] = ("Gestern", "Yesterday"),
                ["History.OpenSummary"] = ("Abschlussbericht öffnen", "Open summary"),
                ["History.UpdateSession"] = ("Update-Sitzung", "Update session"),
                ["History.DeleteEntry"] = ("Eintrag löschen", "Delete entry"),
                ["History.DeleteHistoryEntry"] = ("Verlaufseintrag löschen?", "Delete history entry?"),
                ["History.HistoryEntryDeleted"] = ("Verlaufseintrag gelöscht.", "History entry deleted."),
                ["History.HideDetails"] = ("Details ausblenden", "Hide details"),
                ["History.ShowDetails"] = ("Details anzeigen", "Show details"),
                ["History.NoMatchingEntries"] = ("Keine passenden Einträge", "No matching entries"),
                ["History.ChooseAnotherFilterToSee"] = ("Wähle einen anderen Filter, um weitere Einträge zu sehen.", "Choose another filter to see more entries."),
                ["History.HistoryExported"] = ("Verlauf wurde exportiert.", "History exported."),
                ["History.SystemReportExported"] = ("Systembericht wurde exportiert.", "System report exported."),
            };
    }
}
