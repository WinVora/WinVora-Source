using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetIntroductionStrings() =>
            new Dictionary<string, (string De, string En)>
            {
                ["Intro.Setting"] = ("Einführung", "Introduction"),
                ["Intro.Open"] = ("Einführung ansehen", "View introduction"),
                ["Intro.Skip"] = ("Überspringen", "Skip"),
                ["Intro.Next"] = ("Weiter", "Next"),
                ["Intro.Back"] = ("Zurück", "Back"),
                ["Intro.Done"] = ("Los geht’s", "Get started"),
                ["Intro.Progress"] = ("Schritt {0} von {1}", "Step {0} of {1}"),
                ["Intro.Title1"] = ("Willkommen bei WinVora", "Welcome to WinVora"),
                ["Intro.Text1"] = ("Links findest du alle Bereiche. Die wichtigsten:", "All areas are on the left. The main ones:"),
                ["Intro.AreaUpdates"] = ("Updates: Programme auf den neuesten Stand bringen", "Updates: bring your programs up to date"),
                ["Intro.AreaStorage"] = ("Dateien: aufräumen, Platzfresser und doppelte Dateien finden", "Files: clean up, find large and duplicate files"),
                ["Intro.AreaPrograms"] = ("Deinstallieren: Programme entfernen und nach Resten suchen", "Uninstall: remove programs and look for leftovers"),
                ["Intro.AreaCheck"] = ("PC-Check: Probleme finden und verständlich erklärt bekommen", "PC Check: find problems and get clear explanations"),
                ["Intro.AreaSystem"] = ("Systeminfo: Hardware, Temperaturen und Netzwerk-Check", "System Info: hardware, temperatures and network check"),
                ["Intro.Title2"] = ("Alles schnell finden", "Find anything quickly"),
                ["Intro.Text2"] = ("Drücke Strg+K und tippe, was du suchst. Die Suche findet Seiten, Funktionen, Einstellungen und Programme.", "Press Ctrl+K and type what you are looking for. Search covers pages, functions, settings and programs."),
                ["Intro.SearchExamples"] = ("Zum Beispiel: „Netzwerk“, „doppelte Dateien“ oder „Glaseffekt“.", "For example: “network”, “duplicate files” or “glass”."),
                ["Intro.Title3"] = ("So soll es aussehen", "Choose the look"),
                ["Intro.Text3"] = ("Du kannst das jetzt anpassen oder alles so lassen, wie es ist.", "You can adjust this now or leave everything as it is."),
                ["Intro.SchemeSystem"] = ("Wie Windows", "Same as Windows"),
                ["Intro.SchemeDark"] = ("Dunkel", "Dark"),
                ["Intro.SchemeLight"] = ("Hell", "Light"),
                ["Intro.Title4"] = ("Du behältst die Kontrolle", "You stay in control"),
                ["Intro.Text4"] = ("WinVora fragt nach, bevor es Programme entfernt oder deine Dateien löscht. Diese Einführung findest du später in den Einstellungen unter Wartung.", "WinVora asks before it removes programs or deletes your files. You can find this introduction later in Settings under Maintenance."),
            };
    }
}
