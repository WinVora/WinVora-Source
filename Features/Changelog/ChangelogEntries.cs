using System.Collections.Generic;

namespace WinVora
{
    internal sealed record ChangelogEntry(string Title, string De, string? En = null);

    // Texte des Changelog-Fensters, neueste Version zuerst. Bei einer neuen Version
    // bekommt der bisher oberste Eintrag seine feste Nummer.
    internal static class ChangelogEntries
    {
        public static IReadOnlyList<ChangelogEntry> For(string currentVersion) => new ChangelogEntry[]
        {
            new(
                $"Version {currentVersion}",
                "• Oberfläche: WinVora hat ein neues Logo, ein weißes und ein violettes V bilden zusammen das W",
                "• Interface: WinVora has a new logo, a white and a violet V together form the W"),
            new(
                "Version 0.8.7-beta.8",
                "• Neu: Die Übersicht zeigt, wie lange dein PC zum Starten braucht, ob er langsamer wird und welche Programme ihn dabei beschäftigen\n" +
                "• Neu: „Warum ist mein PC langsam?“ im „PC-Check“ nennt die Ursache in einem Satz und bietet den passenden Knopf an (Testfunktion)\n" +
                "• Neu: WinVora warnt bei großer Hitze, bei Dauerlast über 90 % und wenn das Windows-Laufwerk fast voll ist. Beim Spielen im Vollbild bleibt es still\n" +
                "• Neu: „Datenschutz“ unter „Systeminfo“ zeigt, welche Programme zuletzt Kamera, Mikrofon und Standort benutzt haben\n" +
                "• Neu: „Internet“ unter „Systeminfo“ misst die Geschwindigkeit, merkt sich auf Wunsch Aussetzer und zeigt, welche Programme am meisten laden\n" +
                "• Verbesserungen: Die Verbindungsprüfung steht jetzt auf der Seite „Internet“\n" +
                "• Bugfixes: Benachrichtigungen kommen auch an, wenn WinVora kein Symbol neben der Uhr hat",
                "• New: The overview shows how long your PC takes to start, whether it is getting slower and which programs keep it busy\n" +
                "• New: “Why is my PC slow?” in “PC Check” names the cause in one sentence and offers the right button (experimental)\n" +
                "• New: WinVora warns about high heat, constant load above 90% and an almost full Windows drive. It stays silent during full-screen games\n" +
                "• New: “Privacy” under “System Info” shows which programs last used your camera, microphone and location\n" +
                "• New: “Internet” under “System Info” measures your speed, remembers dropouts if you want and shows which programs download the most\n" +
                "• Improvements: The network check is now on the “Internet” page\n" +
                "• Bug fixes: Notifications also arrive when WinVora has no icon next to the clock"),
            new(
                "Version 0.8.7-beta.7",
                "• Neu: CPU, RAM und GPU zeigen ihre Auslastung in Farbe: grün bei wenig, gelb bei mittel und rot ab etwa 90 %\n" +
                "• Verbesserungen: In großen Fenstern steht in der Seitenleiste der Name neben jedem Symbol, in kleinen bleiben nur die Symbole\n" +
                "• Verbesserungen: Symbole und die ausgewählte Seite sind wieder violett\n" +
                "• Verbesserungen: Der Ring auf der Übersicht leuchtet dezenter, im hellen Design ist er violett mit weichem Schatten",
                "• New: CPU, RAM and GPU show their load in color: green when low, yellow when medium and red from about 90%\n" +
                "• Improvements: In large windows the sidebar shows the name next to each icon, in small ones only the icons\n" +
                "• Improvements: Icons and the selected page are violet again\n" +
                "• Improvements: The ring on the overview glows more subtly, in the light design it is violet with a soft shadow"),
            new(
                "Version 0.8.7-beta.6",
                "• Neu: Neues Aussehen mit gläsernen Kacheln auf Schwarz, feinerer Schrift und weichen Bewegungen auf allen Seiten\n" +
                "• Neu: Das Licht der Übersicht lebt mit dem PC: morgens kühl, abends warm, und es strahlt stärker, wenn der PC arbeitet\n" +
                "• Neu: WinVora begrüßt dich passend zur Uhrzeit und mit deinem Namen\n" +
                "• Neu: Ein Klick auf das Symbol neben der Uhr zeigt Zustand, CPU, RAM und GPU in einem kleinen Fenster\n" +
                "• Neu: „Dein Tag“ unter „Leistung“ zeigt, welche Programme am meisten gerechnet und Speicher belegt haben\n" +
                "• Neu: „PC pflegen“ auf der Übersicht sieht nach Datenmüll, defekten Autostart-Einträgen und Updates und erledigt nur, was du anhakst\n" +
                "• Neu: Die Auslastung der letzten Minuten steht zusammen mit den Prozessen unter „Leistung“\n" +
                "• Verbesserungen: Die Seitenleiste ist jetzt eine schmale, schwebende Leiste mit Symbolen, verwandte Seiten sind jetzt Reiter\n" +
                "• Verbesserungen: Die Übersicht zeigt jeden Wert nur noch einmal\n" +
                "• Verbesserungen: Speicher trennt Unbedenkliches von dem, was du mit Bedacht löschen solltest\n" +
                "• Verbesserungen: Prozesse mit gleichem Namen stehen in einer Zeile mit ihrer Summe\n" +
                "• Verbesserungen: Die Einstellungen sind neu geordnet, überwachte Ordner stehen jetzt dort\n" +
                "• Verbesserungen: Systeminfo zeigt das Wichtigste schon vor dem Aufklappen\n" +
                "• Verbesserungen: Browser-Zwischenspeicher wird in allen Profilen gefunden, auch bei Brave und Firefox\n" +
                "• Verbesserungen: Fast jede Seite lässt sich als Startseite wählen\n" +
                "• Entfernt: Der Downloads-Ordner lässt sich nicht mehr versehentlich mit bereinigen\n" +
                "• Bugfixes: Programme und Speicher laden ihren Inhalt auch, wenn sie die Startseite sind",
                "• New: A new look with glass tiles on black, finer type and soft motion on every page\n" +
                "• New: The light on the overview lives with the PC: cool in the morning, warm in the evening, and brighter when the PC is busy\n" +
                "• New: WinVora greets you by name and by the time of day\n" +
                "• New: One click on the icon next to the clock shows the PC’s health, CPU, RAM and GPU in a small window\n" +
                "• New: “Your day” under “Performance” shows which programs used the most processing power and memory\n" +
                "• New: “PC care” on the overview looks for junk, broken startup entries and updates and only does what you tick\n" +
                "• New: Usage over the last minutes is now next to the processes under “Performance”\n" +
                "• Improvements: The sidebar is now a slim floating bar with icons, related pages are now tabs\n" +
                "• Improvements: The overview shows every value only once\n" +
                "• Improvements: Storage separates safe items from those to delete with care\n" +
                "• Improvements: Processes with the same name share one row with their sum\n" +
                "• Improvements: Settings are sorted anew and now include the watched folders\n" +
                "• Improvements: System Info shows the key facts before you expand a section\n" +
                "• Improvements: Browser caches are found in all profiles, including Brave and Firefox\n" +
                "• Improvements: Almost every page can be the start page\n" +
                "• Removed: The Downloads folder can no longer be cleaned up by accident\n" +
                "• Bug fixes: Programs and Storage load their content when they are the start page"),
            new(
                "Version 0.8.7-beta.5",
                "• Verbesserungen: Einstellungen, Changelog und Beta-Bereich schließen sich mit der Esc-Taste\n" +
                "• Verbesserungen: Der Changelog lässt sich mit den Pfeiltasten lesen\n" +
                "• Bugfixes: Beim Anpassen des Dashboards bleibt die Tastaturauswahl auf der verschobenen Karte, und Vorleseprogramme nennen die Karte\n" +
                "• Bugfixes: Nach dem Schließen der Prozessdetails bleibt die Tastaturauswahl in der Liste, und bei großer Schrift sind die Knöpfe nicht mehr abgeschnitten\n" +
                "• Bugfixes: Der Knopf zum Deinstallieren der ausgewählten Programme ist im hellen Farbschema wieder gut lesbar\n" +
                "• Bugfixes: Auf Englisch steht das Installationsdatum in englischer Schreibweise",
                "• Improvements: Settings, changelog and beta center close with the Esc key\n" +
                "• Improvements: The changelog can be read with the arrow keys\n" +
                "• Bug fixes: While customizing the dashboard the keyboard selection stays on the moved card, and screen readers announce the card\n" +
                "• Bug fixes: After closing the process details the keyboard selection stays in the list, and with large text the buttons are no longer cut off\n" +
                "• Bug fixes: The button for uninstalling the selected programs is easy to read again in the light color scheme\n" +
                "• Bug fixes: In English the installation date uses the English format"),
            new(
                "Version 0.8.7-beta.4",
                "• Verbesserungen: Deinstallieren behält die Programmliste und baut nur geänderte Karten neu auf\n" +
                "• Verbesserungen: Die Oberfläche passt sich an die Textgröße an, die in Windows eingestellt ist\n" +
                "• Verbesserungen: Mit der Tabulatortaste erreichst du die Knöpfe in der Kopfzeile in der sichtbaren Reihenfolge\n" +
                "• Bugfixes: Bei Full HD und 150 % Skalierung sind alle Einträge der Seitenleiste zu sehen, und der Changelog wird nicht mehr abgeschnitten\n" +
                "• Bugfixes: Auf der Seite Prozesse geht die Tastaturauswahl nicht mehr verloren, wenn neu gemessen wird\n" +
                "• Bugfixes: Vorleseprogramme erkennen jetzt auch die Dashboard-Karten und Knöpfe, die nur ein Symbol zeigen\n" +
                "• Bugfixes: Einige Texte und Vorlesetexte erschienen trotz englischer Sprache auf Deutsch",
                "• Improvements: Uninstall keeps the program list and only rebuilds cards that changed\n" +
                "• Improvements: The interface adapts to the text size set in Windows\n" +
                "• Improvements: The Tab key reaches the header buttons in their visible order\n" +
                "• Bug fixes: On Full HD at 150 % scaling all sidebar entries are visible and the changelog is no longer cut off\n" +
                "• Bug fixes: On the Processes page the keyboard selection is no longer lost when values are measured again\n" +
                "• Bug fixes: Screen readers now recognize the dashboard cards and buttons that only show an icon\n" +
                "• Bug fixes: Some texts and screen reader labels appeared in German although English was selected"),
            new(
                "Version 0.8.7-beta.3",
                "• Verbesserungen: WinVora startet schneller, der Startbildschirm bleibt nur noch etwa eine Sekunde stehen\n" +
                "• Verbesserungen: Die Systeminfo wartet nicht mehr auf das Datum des letzten Windows-Updates, es wird nachgereicht\n" +
                "• Verbesserungen: Die Sicherheitsdetails warten ohne Adminrechte nicht mehr fünf Sekunden auf TPM und BitLocker\n" +
                "• Verbesserungen: Veränderungen am PC werden nach dem Start deutlich schneller geprüft",
                "• Improvements: WinVora starts faster, the start screen only stays for about one second\n" +
                "• Improvements: System info no longer waits for the date of the last Windows update, it is filled in afterwards\n" +
                "• Improvements: Without administrator rights, security details no longer wait five seconds for TPM and BitLocker\n" +
                "• Improvements: Changes on the PC are checked much faster after starting"),
            new(
                "Version 0.8.7-beta.2",
                "• Neue Funktionen: WinVora erkennt Updates, nach denen die Version gleich bleibt, sagt dir das und bietet sie nicht immer wieder an\n" +
                "• Neue Funktionen: Auf der Seite Rückgängig siehst du Änderungen an Autostart und Einstellungen und kannst sie zurücknehmen\n" +
                "• Neue Funktionen: Der Wochenbericht unter Veränderungen zeigt, was aktualisiert und bereinigt wurde und was sich am PC geändert hat\n" +
                "• Bugfixes: Ein Update, das noch auf einen Windows-Neustart wartet, gilt nicht mehr als unbestätigt\n" +
                "• Bugfixes: Veränderungen am PC werden auch erfasst, wenn du direkt nach dem Start die Seite Deinstallieren öffnest\n" +
                "• Bugfixes: WinVora stürzt beim Beenden für ein eigenes Update nicht mehr gelegentlich ab",
                "• New features: WinVora recognizes updates that leave the version unchanged, tells you and no longer offers them over and over\n" +
                "• New features: The Undo page lists changes to startup and settings and lets you take them back\n" +
                "• New features: The weekly report under Changes shows what was updated and cleaned and what changed on the PC\n" +
                "• Bug fixes: An update that is still waiting for a Windows restart no longer counts as unconfirmed\n" +
                "• Bug fixes: Changes on the PC are also recorded when you open the Uninstall page right after starting\n" +
                "• Bug fixes: WinVora no longer occasionally crashes while closing for its own update"),
            new(
                "Version 0.8.7-beta.1",
                "• Verbesserungen: Nach einem WinVora-Update sagt dir WinVora beim nächsten Start, ob es geklappt hat\n" +
                "• Verbesserungen: Lehnst du die Windows-Abfrage beim Update ab, erklärt WinVora das verständlich\n" +
                "• Verbesserungen: Der Installer wird direkt vor dem Start noch einmal auf Veränderungen geprüft\n" +
                "• Bugfixes: Ein Update-Download ohne Verbindung bleibt nicht mehr endlos hängen",
                "• Improvements: After a WinVora update, WinVora tells you at the next start whether it worked\n" +
                "• Improvements: If you decline the Windows prompt during an update, WinVora explains this clearly\n" +
                "• Improvements: The installer is checked for changes once more right before it starts\n" +
                "• Bug fixes: An update download that loses its connection no longer hangs forever"),
            new(
                "Version 0.8.6",
                "• Neue Funktionen: Suche mit Strg+K findet Seiten, Funktionen, Einstellungen, Programme und verfügbare Updates\n" +
                "• Neue Funktionen: Speicherplatz-Übersicht, Suche nach doppelten Dateien und Reste-Suche nach einer Deinstallation\n" +
                "• Neue Funktionen: Netzwerk-Check, PC-Bericht, PC-Umzug und Wiederherstellungspunkte\n" +
                "• Neue Funktionen: Autostart zeigt auch Autostart-Ordner, geplante Aufgaben und Einträge für alle Benutzer\n" +
                "• Neue Funktionen: Auf Wunsch läuft WinVora im Infobereich weiter und erledigt einmal pro Woche gewählte Aufgaben\n" +
                "• Verbesserungen: Neue Oberfläche mit gruppierter Seitenleiste, ruhigen Karten und einstellbarem Glaseffekt\n" +
                "• Verbesserungen: Das Dashboard nennt den wichtigsten Punkt zuerst und zeigt Verlaufskurven für Auslastung und Temperatur\n" +
                "• Verbesserungen: Einstellungen und Verlauf sind besser geschützt und werden bei einer beschädigten Datei wiederhergestellt\n" +
                "• Verbesserungen: WinVora läuft jetzt mit .NET 10, das Microsoft bis November 2028 mit Sicherheitsupdates versorgt\n" +
                "• Bugfixes: WinVora läuft nach dem Schließen nicht mehr unsichtbar weiter, wenn Einstellungen oder Changelog noch offen waren\n" +
                "• Bugfixes: Updates werden zuverlässiger erkannt, und ein nötiger Neustart zählt nicht mehr als Fehler\n" +
                "• Bugfixes: Abstürze durch gleichzeitig geöffnete Dialoge wurden behoben",
                "• New features: Search with Ctrl+K finds pages, functions, settings, programs and available updates\n" +
                "• New features: Disk usage overview, duplicate file finder and a leftover search after uninstalling\n" +
                "• New features: Network check, PC report, PC transfer and restore points\n" +
                "• New features: Startup also shows startup folders, scheduled tasks and entries for all users\n" +
                "• New features: WinVora can keep running in the notification area and handle chosen tasks once a week\n" +
                "• Improvements: New look with a grouped sidebar, calm cards and an adjustable glass effect\n" +
                "• Improvements: The dashboard names the most important point first and shows charts for usage and temperature\n" +
                "• Improvements: Settings and history are better protected and are restored if the file is damaged\n" +
                "• Improvements: WinVora now runs on .NET 10, which Microsoft supports with security updates until November 2028\n" +
                "• Bug fixes: WinVora no longer keeps running invisibly after closing while Settings or the changelog were still open\n" +
                "• Bug fixes: Updates are detected more reliably, and a required restart no longer counts as an error\n" +
                "• Bug fixes: Crashes caused by dialogs opening at the same time were fixed"),
            new(
                "Version 0.8.6-beta.10",
                "• Verbesserungen: Einstellungen und Verlauf sind besser geschützt. Ist die Datei beschädigt, stellt WinVora die letzte gültige Fassung wieder her und sagt dir Bescheid\n" +
                "• Verbesserungen: WinVora läuft jetzt mit .NET 10, das Microsoft bis November 2028 mit Sicherheitsupdates versorgt\n" +
                "• Bugfixes: Eine kurz gesperrte Einstellungsdatei wird nicht mehr mit Standardwerten überschrieben",
                "• Improvements: Settings and history are better protected. If the file is damaged, WinVora restores the last valid version and lets you know\n" +
                "• Improvements: WinVora now runs on .NET 10, which Microsoft supports with security updates until November 2028\n" +
                "• Bug fixes: A briefly locked settings file is no longer overwritten with defaults"),
            new(
                "Version 0.8.6-beta.9",
                "• Bugfixes: Google Play Spiele wird nicht mehr endlos als Update angeboten. WinGet nennt dort die Nummer des Installationsprogramms statt der App-Version, die Updates-Seite erklärt das jetzt",
                "• Bug fixes: Google Play Games is no longer offered as an update over and over. WinGet lists the installer's number there instead of the app version, and the Updates page now explains this"),
            new(
                "Version 0.8.6-beta.8",
                "• Bugfixes: In der Seitenleiste reagiert wieder genau der Eintrag unter dem Mauszeiger, bisher war es der darüber",
                "• Bug fixes: The sidebar again responds to exactly the entry under the mouse pointer, not the one above it"),
            new(
                "Version 0.8.6-beta.7",
                "• Neue Funktionen: Der PC-Check erklärt Hardwarefehler und Geräte mit Problemen verständlich und nennt ungefährliche nächste Schritte\n" +
                "• Neue Funktionen: Die Speicherplatz-Übersicht zeigt für Laufwerke und Ordner, was den meisten Platz belegt, samt der größten Dateien\n" +
                "• Neue Funktionen: Nach einer Deinstallation findet WinVora auch Reste in AppData, ProgramData und im Startmenü, Ordner kommen nur nach Bestätigung in den Papierkorb\n" +
                "• Neue Funktionen: Der Netzwerk-Check sagt, ob es am PC, am Router, an DNS oder am Internetzugang hakt\n" +
                "• Neue Funktionen: Eine kurze, überspringbare Einführung für neue Nutzer, jederzeit in den Einstellungen unter Wartung\n" +
                "• Verbesserungen: Fehlen CPU-Temperatur, Takt oder Leistung, erklärt WinVora den Grund und bietet einen Neustart als Administrator an, wenn der helfen kann\n" +
                "• Bugfixes: „Installationspfad fehlt“ erscheint nicht mehr, wenn der Pfad in Anführungszeichen eingetragen ist\n" +
                "• Bugfixes: Dialoge zeigen die runden Knöpfe jetzt zuverlässig, auch im hellen Farbschema",
                "• New features: PC check explains hardware errors and problem devices in plain language and suggests safe next steps\n" +
                "• New features: Disk usage shows what takes up the most space on drives and in folders, including the largest files\n" +
                "• New features: After an uninstall, WinVora also finds leftovers in AppData, ProgramData and the Start menu. Folders only go to the Recycle Bin after you confirm\n" +
                "• New features: Network check tells you whether the problem is the PC, the router, DNS or the internet connection\n" +
                "• New features: A short introduction for new users that can be skipped and is always available in Settings under Maintenance\n" +
                "• Improvements: If CPU temperature, clock or power is missing, WinVora explains why and offers to restart as administrator when that can help\n" +
                "• Bug fixes: “Install path missing” no longer appears when the path is registered in quotation marks\n" +
                "• Bug fixes: Dialogs now reliably show their rounded buttons, including in the light theme"),
            new(
                "Version 0.8.6-beta.6",
                "• Verbesserungen: Dezentere Farben, Hintergrund, Karten und Seitenleiste sind wieder nahezu neutral\n" +
                "• Verbesserungen: Violett steht nur noch für Wichtiges wie den aktiven Eintrag, Hauptknöpfe, Schalter und Links\n" +
                "• Verbesserungen: Im hellen Farbschema sind Karten weiß und der Hintergrund hellgrau",
                "• Improvements: More subtle colors, the background, cards and sidebar are almost neutral again\n" +
                "• Improvements: Violet is now reserved for what matters, such as the active entry, main buttons, switches and links\n" +
                "• Improvements: In the light theme, cards are white and the background is light gray"),
            new(
                "Version 0.8.6-beta.5",
                "• Verbesserungen: Abgerundete Ecken sind überall weich, eine sanfte Lichtkante ersetzt die dünne Linie am Rand\n" +
                "• Verbesserungen: Ein ruhiger, fließender Hintergrund in den bekannten Violetttönen verbindet alle Fenster\n" +
                "• Verbesserungen: Karten sind leichter, Listen hängen zusammen und Knöpfe haben eine einheitliche runde Form\n" +
                "• Verbesserungen: Seiten, Markierung und Werte bewegen sich weicher und richten sich nach den Animationseffekten von Windows\n" +
                "• Verbesserungen: Farbige Texte sind auf Karten besser lesbar\n" +
                "• Bugfixes: Autostart, Prozesse und Verlauf springen beim Scrollen nicht mehr zum Suchfeld zurück",
                "• Improvements: Rounded corners are smooth everywhere, a soft light edge replaces the thin outline\n" +
                "• Improvements: A calm, flowing background in the familiar violet tones connects all windows\n" +
                "• Improvements: Cards are lighter, lists belong together and buttons share one rounded shape\n" +
                "• Improvements: Pages, marker and values move more smoothly and follow the animation effects setting in Windows\n" +
                "• Improvements: Colored text is easier to read on cards\n" +
                "• Bug fixes: Startup, Processes and History no longer jump back to the search box while scrolling"),
            new(
                "Version 0.8.6-beta.4",
                "• Neue Funktionen: Seitenleiste, Kopfzeilen, Suche, Dialoge und Hinweise erscheinen als schwebendes Glas, die Farben bleiben gleich\n" +
                "• Neue Funktionen: Unter Darstellung lässt sich der Glaseffekt auf Aus, Dezent oder Stark stellen\n" +
                "• Verbesserungen: Der Inhalt scrollt weich unter der Kopfzeile durch und nutzt das Fenster bis zum unteren Rand\n" +
                "• Verbesserungen: Die Markierung in der Seitenleiste und in den Einstellungen gleitet zum neuen Eintrag\n" +
                "• Verbesserungen: Ohne Windows-Transparenz, bei hohem Kontrast und im Energiesparmodus bleiben alle Flächen deckend\n" +
                "• Bugfixes: Der Fokusrahmen erscheint nur noch bei Bedienung mit der Tastatur\n" +
                "• Bugfixes: Der mögliche Speichergewinn entspricht jetzt der Summe der angezeigten Gruppen\n" +
                "• Bugfixes: Dialoge folgen dem in WinVora gewählten Farbschema\n" +
                "• Bugfixes: Häkchen, der Knopf „PC-Bericht“ und „Öffnen“ auf den Dashboard-Karten sind einheitlich",
                "• New features: The sidebar, page headers, search, dialogs and notices appear as floating glass while the colors stay the same\n" +
                "• New features: The glass effect can be set to Off, Subtle or Strong under Appearance\n" +
                "• Improvements: Content scrolls softly beneath the page header and uses the window down to its bottom edge\n" +
                "• Improvements: The marker in the sidebar and in Settings glides to the new entry\n" +
                "• Improvements: Without Windows transparency, in high contrast and in energy saver, all surfaces stay solid\n" +
                "• Bug fixes: The focus frame only appears when using the keyboard\n" +
                "• Bug fixes: The possible storage gain now matches the sum of the groups shown\n" +
                "• Bug fixes: Dialogs follow the color scheme chosen in WinVora\n" +
                "• Bug fixes: Check marks, the “PC report” button and “Open” on the dashboard cards are consistent"),
            new(
                "Version 0.8.6-beta.3",
                "• Verbesserungen: Das Dashboard nennt oben zuerst den wichtigsten Punkt und bietet direkt den passenden nächsten Schritt an\n" +
                "• Verbesserungen: Die Karte „Speicherplatz“ zeigt die Belegung als Balken und fällt bei wenig freiem Platz auf\n" +
                "• Verbesserungen: Einstellungen stehen kompakt in Zeilen, zurücksetzen lässt sich jeder Bereich in seiner Kopfzeile\n" +
                "• Verbesserungen: Updates und installierte Programme lassen sich als ruhige Listen mit Kästchen an fester Stelle überfliegen\n" +
                "• Verbesserungen: Autostart zeigt aktive Einträge zuerst und braucht weniger Platz\n" +
                "• Verbesserungen: Im Verlauf sind Filter und Aktionen getrennt, die Uhrzeit steht ohne doppeltes Datum\n" +
                "• Verbesserungen: Je Bereich ist nur noch die wichtigste Aktion farbig hervorgehoben\n" +
                "• Verbesserungen: Dashboard-Karten sind mit der Tastatur erreichbar, Kontakt und Ko-fi auch im schmalen Fenster\n" +
                "• Bugfixes: Hinweise wie „Administratorbestätigung“ verschwinden bei Updates nicht mehr nach dem Laden der Details",
                "• Improvements: The dashboard names the most important point first and offers the matching next step\n" +
                "• Improvements: The storage card shows usage as a bar and stands out when little space is left\n" +
                "• Improvements: Settings are arranged in compact rows, and each section can be reset from its header\n" +
                "• Improvements: Updates and installed programs are calm lists with checkboxes in a fixed place\n" +
                "• Improvements: Startup lists active entries first and needs less space\n" +
                "• Improvements: History separates filters from actions and shows the time without repeating the date\n" +
                "• Improvements: Only the most important action in each area is highlighted in color\n" +
                "• Improvements: Dashboard cards can be reached by keyboard, and Contact and Ko-fi also in narrow windows\n" +
                "• Bug fixes: Notes such as “Administrator approval” no longer disappear from updates once details have loaded"),
            new(
                "Version 0.8.6-beta.2",
                "• Neue Funktionen: Suche mit Strg+K findet Seiten, Funktionen, Einstellungen, Programme und verfügbare Updates\n" +
                "• Neue Funktionen: Autostart zeigt auch Einträge für alle Benutzer, Autostart-Ordner und geplante Aufgaben\n" +
                "• Neue Funktionen: Auf Wunsch läuft WinVora im Infobereich weiter und erledigt einmal pro Woche gewählte Aufgaben\n" +
                "• Neue Funktionen: Wiederherstellungspunkt erstellen, auf Wunsch auch als Angebot vor größeren Änderungen\n" +
                "• Neue Funktionen: Doppelte Dateien finden und in den Papierkorb verschieben\n" +
                "• Neue Funktionen: Verlaufskurven für Auslastung und Temperatur sowie Zustandskarten für Laufwerke\n" +
                "• Neue Funktionen: PC-Umzug mit Programmliste und PC-Bericht als HTML-Datei\n" +
                "• Verbesserungen: Seitenleiste mit Gruppen, in der alle Seiten ohne Scrollen Platz finden\n" +
                "• Verbesserungen: Einheitliche Karten, Lade- und Leerzustände sowie besser lesbare Farben im Hellmodus\n" +
                "• Verbesserungen: Namen für die Sprachausgabe in der Seitenleiste, auch in der schmalen Symbolleiste\n" +
                "• Bugfixes: Bei Updates steht wieder der Herausgeber statt einer Webadresse\n" +
                "• Bugfixes: Einstellungen lassen sich auch über den Namen von Auswahlfeldern finden",
                "• New features: Search with Ctrl+K finds pages, functions, settings, programs and available updates\n" +
                "• New features: Startup also shows entries for all users, startup folders and scheduled tasks\n" +
                "• New features: WinVora can keep running in the notification area and handle chosen tasks once a week\n" +
                "• New features: Create a restore point, optionally offered before larger changes\n" +
                "• New features: Find duplicate files and move them to the Recycle Bin\n" +
                "• New features: Usage and temperature charts plus health cards for drives\n" +
                "• New features: PC transfer with a program list, and a PC report as an HTML file\n" +
                "• Improvements: Grouped sidebar that fits all pages without scrolling\n" +
                "• Improvements: Consistent cards, loading and empty states, and more readable colors in light mode\n" +
                "• Improvements: Screen reader names in the sidebar, including the narrow icon bar\n" +
                "• Bug fixes: Updates show the publisher again instead of a web address\n" +
                "• Bug fixes: Settings can also be found by the name of a selection box"),
            new(
                "Version 0.8.6-beta.1",
                "• Updates: Ein einzelnes verfügbares Update wird jetzt zuverlässig erkannt\n" +
                "• Updates: Ein nötiger Neustart zählt bei Administrator-Installationen nicht mehr als Fehler\n" +
                "• Updates: Erneute Versuche laufen geordnet innerhalb des Updatevorgangs\n" +
                "• Dashboard: „Alles in Ordnung“ erscheint erst nach einer erfolgreichen Update-Prüfung\n" +
                "• Live-Werte: GPU-Auslastung und Temperaturen frieren bei kurzen Intervallen nicht mehr ein\n" +
                "• Live-Werte: Fehler bei der Sensormessung nach dem PC-Check behoben\n" +
                "• Bereinigung: Delivery Optimization verwendet den richtigen Ordner; Windows.old lässt sich auch auf deutschem Windows bereinigen\n" +
                "• Autostart: Im Task-Manager deaktivierte Programme werden richtig angezeigt und lassen sich wieder aktivieren\n" +
                "• Deinstallation: MSI-Programme öffnen die Deinstallation statt der Reparatur\n" +
                "• Sicherheit: Virenschutz anderer Hersteller wird bei deaktiviertem Defender erkannt\n" +
                "• Bugfixes: Abstürze durch gleichzeitig geöffnete Dialoge wurden behoben",
                "• Updates: A single available update is now detected reliably\n" +
                "• Updates: A required restart no longer counts as an error for administrator installations\n" +
                "• Updates: Retries now run in order within the update process\n" +
                "• Dashboard: “Everything looks good” only appears after a successful update check\n" +
                "• Live values: GPU usage and temperatures no longer freeze at short intervals\n" +
                "• Live values: Fixed an error in sensor readings after the PC check\n" +
                "• Cleanup: Delivery Optimization uses the correct folder; Windows.old can also be cleaned up on German Windows\n" +
                "• Startup: Programs disabled in Task Manager are shown correctly and can be enabled again\n" +
                "• Uninstall: MSI programs open the uninstaller instead of the repair dialog\n" +
                "• Security: Third-party antivirus software is detected when Defender is disabled\n" +
                "• Bug fixes: Crashes caused by dialogs opening at the same time were fixed"),
            new(
                "Version 0.8.5-beta.4",
                "• Sicherheit: Systembefehle und geschützte Bereinigungen prüfen jetzt zuverlässig Timeout, Abbruch und Rückgabecode\n" +
                "• Sicherheit: Firewall, Defender und Windows-Aktivierung werden genauer und unabhängig voneinander bewertet\n" +
                "• Zuverlässigkeit: WinGet-Fehler werden auch dann erkannt, wenn keine technische Fehlermeldung ausgegeben wird\n" +
                "• Zuverlässigkeit: Updates, Speicherbereinigung und Eigenupdates lassen sich kontrolliert abbrechen\n" +
                "• Zuverlässigkeit: Eine zweite gestartete WinVora-Instanz führt zurück zum bereits geöffneten Fenster\n" +
                "• Leistung: Hardwarewerte werden vollständig im Hintergrund gemessen und blockieren die Oberfläche nicht mehr\n" +
                "• Leistung: PC-Check und Systemabfragen lesen nur noch die tatsächlich benötigten Daten\n" +
                "• Verbesserungen: Startanzeige und Fortschritt entsprechen jetzt den wirklich ausgeführten Startphasen\n" +
                "• Bugfixes: Desktop-PCs ohne Akku erzeugen keine falsche Akku-Fehlermeldung mehr\n" +
                "• Qualität: Automatische Tests prüfen Versionsvergleich, Sicherheit, WinGet, Speicherpfade und Diagnose-Anonymisierung",
                "• Security: System commands and protected cleanup now reliably verify timeouts, cancellation and exit codes\n" +
                "• Security: Firewall, Defender and Windows activation are evaluated more accurately and independently\n" +
                "• Reliability: WinGet errors are detected even when no technical error message is returned\n" +
                "• Reliability: Updates, storage cleanup and WinVora self-updates can be cancelled cleanly\n" +
                "• Reliability: Starting WinVora twice now returns to the already open window\n" +
                "• Performance: Hardware values are measured fully in the background without blocking the interface\n" +
                "• Performance: PC Check and system queries now read only the data they actually need\n" +
                "• Improvements: Startup status and progress now match the phases that are actually performed\n" +
                "• Bug fixes: Desktop PCs without a battery no longer show a false battery error\n" +
                "• Quality: Automated tests cover version comparison, security, WinGet, storage paths and diagnostic anonymization"),
            new(
                "Version 0.8.5-beta.2",
                "• Beta: In den Einstellungen kann zwischen stabilen und Beta-Updates gewechselt werden\n" +
                "• Beta: Sichtbare Kennzeichnung, Updatekanal-Anzeige und vorbereitete Problemmeldung\n" +
                "• Übersetzung: Dashboard, Verlauf, Autostart, Dialoge und Benachrichtigungen sind vollständig auf Deutsch und Englisch verfügbar\n" +
                "• Qualität: Ein automatischer Test erkennt fehlende Übersetzungen, feste XAML-Texte und ungeschützte dynamische Meldungen\n" +
                "• Autostart: Status, Dateipfade, Signaturen und Rückmeldungen wechseln zuverlässig mit der Sprache\n" +
                "• Ladebildschirm: Die violette Wabenanimation leuchtet im Dunkelmodus jetzt genauso deutlich wie im Hellmodus\n" +
                "• Code: Doppelte WinGet-Auswertung und nicht verwendete UI-Reste wurden entfernt\n" +
                "• Sicherheit: Einstellungen werden vor Beta-Updates und der Rückkehr zu Stable automatisch gesichert\n" +
                "• Diagnose: Supportberichte werden anonymisiert als ZIP gespeichert\n" +
                "• Speicher: Eigene Ordner können auf ungewöhnliches Wachstum überwacht werden\n" +
                "• Updates: Bei Fehlern führt ein neuer Hinweis zu Reparatur- und Rollback-Optionen\n" +
                "• Neue Funktionen: Dashboard-Karten lassen sich per Drag-and-drop anordnen\n" +
                "• Neue Funktionen: Speicheranalyse sortiert nach Größe, Name oder Risiko und erklärt die Einstufung\n" +
                "• Verbesserungen: Einstellungen lassen sich einzeln pro Bereich zurücksetzen und öffnen danach automatisch neu\n" +
                "• Verbesserungen: Deinstallationen zeigen eine sichtbare Prüfung mit Countdown und erneutem Prüfen\n" +
                "• Verbesserungen: Der Verlauf merkt sich geöffnete Details und bleibt dadurch übersichtlich\n" +
                "• Leistung: WinGet und Programmliste laden erst nach dem sichtbaren Hauptfenster; Programmsymbole nur bei Bedarf\n" +
                "• Sicherheit: Ausführliche Sicherheitsdetails zeigen beim Nachladen einen klaren Status\n" +
                "• Einstellungen: Gespeichert werden nur noch vom Standard abweichende Werte\n" +
                "• Zuverlässigkeit: Laufende Aufgaben werden beim Schließen einheitlich erklärt und abgebrochen\n" +
                "• Benachrichtigungen: Falls Windows keine Meldung anzeigen kann, erscheint ein Hinweis direkt in WinVora\n" +
                "• Oberfläche: Skeleton-Lader, Tooltips, Sidebar-Scrollhinweise und kleine Fenster wurden verfeinert\n" +
                "• Barrierefreiheit: Reduzierte Bewegung stoppt Skeleton-Animationen; Tastatur- und Fokuszustände wurden vereinheitlicht\n" +
                "• Bugfixes: Titelleisten, Hellmodus-Kontraste, Systemwerte und Programmlisten wurden stabilisiert",
                "• Beta: Settings can switch between stable and beta update channels\n" +
                "• Beta: Visible badges, update-channel status and prepared issue reports\n" +
                "• Localization: Dashboard, History, Startup, dialogs and notifications are fully available in German and English\n" +
                "• Quality: An automated test detects missing translations, fixed XAML text and unprotected dynamic messages\n" +
                "• Startup: Status, file paths, signatures and feedback now switch languages reliably\n" +
                "• Loading screen: The purple honeycomb animation is now equally visible in dark and light mode\n" +
                "• Code: Duplicate WinGet parsing and unused UI remnants were removed\n" +
                "• Safety: Settings are backed up automatically before beta updates and returning to Stable\n" +
                "• Diagnostics: Anonymized support reports are saved as ZIP files\n" +
                "• Storage: Custom folders can be monitored for unusual growth\n" +
                "• Updates: Failed updates now link to repair and rollback options\n" +
                "• New features: Dashboard cards can be reordered using drag and drop\n" +
                "• New features: Storage analysis sorts by size, name or risk and explains each rating\n" +
                "• Improvements: Settings can be reset per section and reopen automatically afterwards\n" +
                "• Improvements: Uninstalls show a visible verification countdown with a retry action\n" +
                "• Improvements: History remembers expanded details while keeping the list compact\n" +
                "• Performance: WinGet and program lists load after the main window; program icons load only when needed\n" +
                "• Security: Extended security details show a clear loading state\n" +
                "• Settings: Only values that differ from the defaults are stored\n" +
                "• Reliability: Running tasks are explained and cancelled consistently when closing\n" +
                "• Notifications: WinVora shows an in-app fallback if Windows notifications are unavailable\n" +
                "• Interface: Skeleton loaders, tooltips, sidebar scroll hints and small-window layouts were refined\n" +
                "• Accessibility: Reduced motion disables skeleton animation; keyboard and focus states are consistent\n" +
                "• Bug fixes: Title bars, light-mode contrast, system values and program lists were stabilized"),
            new(
                "Version 0.8.4.1",
                ReleaseNotes.CurrentGerman,
                ReleaseNotes.CurrentEnglish),
            new(
                "Version 0.8.4",
                "• Verbesserungen: Die neue Seite Veränderungen zeigt installierte, entfernte und aktualisierte Programme\n" +
                "• Verbesserungen: Autostart-Änderungen und ungewöhnliches Speicherwachstum werden erkannt\n" +
                "• Verbesserungen: Systeminformationen werden bereichsweise gespeichert und aktualisiert\n" +
                "• Verbesserungen: Programmlisten lassen sich als TXT oder CSV sichern\n" +
                "• Sicherheit: TPM, Defender, Firewall, Secure Boot und BitLocker werden unabhängig geprüft\n" +
                "• Sicherheit: Supportberichte werden vor dem Speichern angezeigt und anonymisiert\n" +
                "• Oberfläche: Zustände und Systeminformationen sind verständlicher beschriftet\n" +
                "• Bugfixes: Verlauf, TPM-Erkennung, Deinstallation und parallele Ladevorgänge wurden stabilisiert",
                "• Improvements: The new Changes page shows installed, removed and updated programs\n" +
                "• Improvements: Startup changes and unusual storage growth are detected\n" +
                "• Improvements: System information is cached and refreshed by category\n" +
                "• Improvements: Program lists can be saved as TXT or CSV\n" +
                "• Security: TPM, Defender, Firewall, Secure Boot and BitLocker are checked independently\n" +
                "• Security: Support reports are previewed and anonymized before saving\n" +
                "• Interface: States and system information use clearer wording\n" +
                "• Bug fixes: History, TPM detection, uninstall and parallel loading were stabilized"),
            new(
                "Version 0.8.3",
                "• Verbesserungen: Update-Details zeigen Quelle, Herausgeber und weitere Programminformationen übersichtlicher\n" +
                "• Verbesserungen: Programme können dauerhaft von Updates ausgenommen und später wieder zugelassen werden\n" +
                "• Verbesserungen: Fehlgeschlagene Updates lassen sich einzeln erneut versuchen\n" +
                "• Verbesserungen: Der Verlauf bietet Suche, Datumsfilter und kopierbare Fehlerdetails\n" +
                "• Verbesserungen: Programmlisten lassen sich als TXT oder CSV exportieren\n" +
                "• Verbesserungen: Einstellungen können gesichert, importiert und aus einer Sicherung wiederhergestellt werden\n" +
                "• Sicherheit: Downloads, Papierkorb und Browserdaten besitzen eigene Schutzoptionen\n" +
                "• Sicherheit: Diagnoseberichte werden vor dem Speichern angezeigt und persönliche Angaben anonymisiert\n" +
                "• Systeminfo: Akkuzustand, BIOS, TPM, Secure Boot und Windows-Aktivierung wurden ergänzt\n" +
                "• Oberfläche: Ladephasen und Fortschritt beim Start werden verständlicher angezeigt\n" +
                "• Oberfläche: Das Dashboard passt sich kleinen Fenstern besser an\n" +
                "• Bugfixes: Sicherheitsstatus unterscheidet aktiv, nicht prüfbar und tatsächliche Probleme zuverlässiger\n" +
                "• Bugfixes: Laufende Hintergrundabfragen werden beim Schließen sauber beendet\n" +
                "• Bugfixes: TPM-Erkennung, Verlauf, Deinstallation und parallele Ladevorgänge wurden stabilisiert",
                "• Improvements: Update details present source, publisher and additional program information more clearly\n" +
                "• Improvements: Programs can be permanently excluded from updates and allowed again later\n" +
                "• Improvements: Failed updates can be retried individually\n" +
                "• Improvements: History includes search, date filters and copyable error details\n" +
                "• Improvements: Program lists can be exported as TXT or CSV\n" +
                "• Improvements: Settings can be exported, imported and restored from backups\n" +
                "• Safety: Downloads, Recycle Bin and browser data have separate protection options\n" +
                "• Safety: Diagnostic reports are previewed and personal details are anonymized\n" +
                "• System info: Battery health, BIOS, TPM, Secure Boot and Windows activation were added\n" +
                "• Interface: Startup phases and progress are explained more clearly\n" +
                "• Interface: The dashboard adapts better to small windows\n" +
                "• Bug fixes: Security status now distinguishes active, unverifiable and actual problems more reliably\n" +
                "• Bug fixes: Running background checks are cancelled cleanly when closing\n" +
                "• Bug fixes: TPM detection, history, uninstall and parallel loading were stabilized"),
            new(
                "Version 0.8.2",
                "• Verbesserungen: Programm-Updates zeigen Download-, Installations- und Abschlussphase verständlicher\n" +
                "• Verbesserungen: Updateverlauf speichert Programm, Versionen, Zeitpunkt und Ergebnis\n" +
                "• Verbesserungen: Abschlussberichte unterscheiden erfolgreich, fehlgeschlagen, abgebrochen und Neustart erforderlich\n" +
                "• Sicherheit: Neustarts durch Installer werden nach Möglichkeit unterdrückt und klar angekündigt\n" +
                "• Oberfläche: Dashboard, Navigation, Systeminfo, Dateien und Deinstallation wurden vereinheitlicht\n" +
                "• Bugfixes: Ladebildschirm, Fenstergröße, Suchfelder und Deinstallationsstatus wurden stabilisiert",
                "• Improvements: Program updates explain download, installation and completion phases more clearly\n" +
                "• Improvements: Update history stores program, versions, time and result\n" +
                "• Improvements: Completion reports distinguish success, failure, cancellation and restart required\n" +
                "• Safety: Installer restarts are suppressed where possible and clearly announced\n" +
                "• Interface: Dashboard, navigation, system info, files and uninstall were unified\n" +
                "• Bug fixes: Loading screen, window sizing, search fields and uninstall status were stabilized"),
            new(
                "Version 0.8.1",
                "• Neue Suche: Verfügbare Programm-Updates lassen sich jetzt schnell nach\n" +
                "  Name oder Paket durchsuchen\n" +
                "• Suche zeigt Trefferzahlen und einen freundlichen Hinweis, wenn nichts passt\n" +
                "• Der Update-Button zeigt direkt, wie viele Programme ausgewählt sind\n" +
                "• Nach abgeschlossenen Programm-Updates wird die Liste automatisch erneuert\n" +
                "• Die Programmsuche beim Deinstallieren zeigt jetzt ebenfalls Trefferzahlen\n" +
                "• Programmgrößen werden deutlich häufiger angezeigt statt nur als N/A\n" +
                "• Herausgeber, Größe und Ladehinweise auf der Winget-Seite wechseln jetzt\n" +
                "  korrekt zwischen Deutsch und Englisch\n" +
                "• Der komplette WinVora-Updatebereich ist jetzt auch auf Englisch verfügbar\n" +
                "• Heruntergeladene WinVora-Updates werden vor der Installation geprüft\n" +
                "• Beschädigte oder unvollständige Downloads werden automatisch entfernt\n" +
                "• Die Bereinigung geschützter Windows-Dateien wurde sicherer gemacht\n" +
                "• Mehrfachklicks starten keine doppelten Lade- oder Bereinigungsvorgänge mehr\n" +
                "• WinVora merkt sich Größe und Position des Hauptfensters\n" +
                "• Neue Tastenkürzel: Strg+F für die Suche und Strg+R zum Aktualisieren\n" +
                "• Verbesserte Tastaturbedienung und Beschriftungen für Bildschirmleser\n" +
                "• Versionsanzeige in der App und im Installer bleibt automatisch gleich\n" +
                "• Fehler beim Laden oder Speichern von Einstellungen sind leichter zu finden",
                "• New search: quickly filter available program updates by name or package\n" +
                "• Search now shows result counts and a friendly message when nothing matches\n" +
                "• The update button directly shows how many programs are selected\n" +
                "• The list refreshes automatically after program updates finish\n" +
                "• Program search on the uninstall page now also shows result counts\n" +
                "• Program sizes are now shown much more often instead of only displaying N/A\n" +
                "• Publisher, size and loading text on the Winget page now switch correctly\n" +
                "  between German and English\n" +
                "• The complete WinVora update section is now available in English\n" +
                "• Downloaded WinVora updates are checked before installation\n" +
                "• Damaged or incomplete downloads are removed automatically\n" +
                "• Cleanup of protected Windows files is now safer\n" +
                "• Repeated clicks no longer start duplicate loading or cleanup operations\n" +
                "• WinVora remembers the main window size and position\n" +
                "• New shortcuts: Ctrl+F for search and Ctrl+R to refresh\n" +
                "• Improved keyboard navigation and screen reader labels\n" +
                "• Version numbers in the app and installer now always stay in sync\n" +
                "• Problems loading or saving settings are easier to diagnose"),
            new(
                "Version 0.8.0",
                "• Update-Bereich in den Einstellungen jetzt ganz oben statt unten -\n" +
                "  zeigt sofort \"Jetzt aktualisieren\", falls schon eins gefunden wurde\n" +
                "• Einstellungen- und Changelog-Fenster kommen jetzt zuverlässig in\n" +
                "  den Vordergrund, statt manchmal hinter dem Hauptfenster zu bleiben\n" +
                "• Scrollbar-Abstand in Einstellungen/Changelog behoben\n" +
                "• GPU-Statuskarte in der oberen Reihe jetzt mit echten Werten\n" +
                "• Neue Mini-Verlaufsdiagramme für CPU/RAM/GPU (letzte 30 Werte),\n" +
                "  mit adaptiver Skalierung und aktuellem Wert direkt daneben\n" +
                "• Neuer Aktivitätsverlauf (Bereinigungen, Updates, Deinstallationen)\n" +
                "• Tooltips für alle Schnellzugriff-Buttons\n" +
                "• CPU/RAM/GPU zeigen jetzt sofort beim Start echte Werte, statt\n" +
                "  erst nach dem ersten Aktualisierungsintervall zu laden\n" +
                "• Aktualisierungsintervall-Einstellung erwähnt jetzt auch GPU\n" +
                "• Ladebildschirm komplett neu gestaltet: Hex-Grid-Muster mit\n" +
                "  durchlaufender Lila-Leuchtwelle, deckt jetzt zuverlässig den\n" +
                "  ganzen Bildschirm ab und ist mittig zentriert\n" +
                "• Ladebildschirm-Text im Hellmodus gefixt (war unsichtbar)\n" +
                "• Alle Karten und Kacheln auf einheitlichen Eckenradius vereinheitlicht\n" +
                "• Bugfix: Verlaufsdiagramme saßen wegen eines SettingsCard-\n" +
                "  Layout-Bugs immer nur schmal am rechten Rand statt in voller Breite",
                "• Update section in Settings now at the top instead of the bottom -\n" +
                "  shows \"Update Now\" immediately if one was already found\n" +
                "• Settings and Changelog windows now reliably come to the front\n" +
                "  instead of sometimes staying behind the main window\n" +
                "• Fixed scrollbar spacing in Settings/Changelog windows\n" +
                "• GPU status card in the top row now shows real values\n" +
                "• New mini history charts for CPU/RAM/GPU (last 30 values),\n" +
                "  with adaptive scaling and the current value shown right next to it\n" +
                "• New activity log (cleanups, updates, uninstalls)\n" +
                "• Tooltips for all Quick Access buttons\n" +
                "• CPU/RAM/GPU now show real values immediately at startup instead\n" +
                "  of only after the first update interval\n" +
                "• Update interval setting now also mentions GPU\n" +
                "• Loading screen completely redesigned: hex grid pattern with a\n" +
                "  flowing purple light wave, now reliably covers the whole screen\n" +
                "  and is centered\n" +
                "• Fixed loading screen text being invisible in light mode\n" +
                "• Unified corner radius across all cards and tiles\n" +
                "• Bugfix: history charts were stuck narrow on the right edge due to\n" +
                "  a SettingsCard layout quirk instead of using the full width"),
            new(
                "Version 0.7.7",
                "• Storage- und Winget-Karten zeigen jetzt einen akzentfarbenen Rand,\n" +
                "  solange die Kategorie bzw. das Paket ausgewählt ist",
                "• Storage and Winget cards now show an accent-colored border\n" +
                "  while the category or package is selected"),
            new(
                "Version 0.7.6",
                "• Fluent-Design-Konsistenz: Mica-Effekt jetzt auch in Einstellungen-\n" +
                "  und Changelog-Fenster sichtbar (Root-Hintergrund dafür leicht\n" +
                "  durchscheinend statt komplett opak)\n" +
                "• Weiche Schatten + Akzent-Hover jetzt auch auf Einstellungen-Karten,\n" +
                "  Changelog-Karten und Systeminfo-Karten (GPU/Laufwerke/Netzwerk)\n" +
                "• Akzentfarbe jetzt auf allen Fortschrittsbalken (Winget-Update,\n" +
                "  Storage-Bereinigung, App-Update)",
                "• Fluent Design consistency: Mica effect now also visible in the\n" +
                "  Settings and Changelog windows (root background slightly\n" +
                "  translucent instead of fully opaque)\n" +
                "• Soft shadows + accent hover now also on Settings cards,\n" +
                "  Changelog cards and System Info cards (GPU/drives/network)\n" +
                "• Accent color now on all progress bars (Winget update,\n" +
                "  storage cleanup, app update)"),
            new(
                "Version 0.7.5",
                "• Bugfix: Systeminfo-Feldbezeichnungen wurden über FindName() gesucht,\n" +
                "  was nicht zuverlässig funktionierte - jetzt direkter Feldzugriff\n" +
                "• Alle 20 Storage-Kategorienamen und -Beschreibungen übersetzt\n" +
                "  (Benutzer Temp, Papierkorb, Prefetch, Windows Update Cache, etc.)",
                "• Bugfix: System Info field labels were looked up via FindName(),\n" +
                "  which wasn't reliable - now uses direct field access instead\n" +
                "• All 20 storage category names and descriptions translated\n" +
                "  (User Temp, Recycle Bin, Prefetch, Windows Update Cache, etc.)"),
            new(
                "Version 0.7.4",
                "• Alle 26 Systeminfo-Feldbezeichnungen übersetzt (Computername,\n" +
                "  Hersteller/Modell, BIOS-Version, Secure Boot, TPM, etc.)\n" +
                "• GPU-/Laufwerks-/Netzwerk-Karten auf der Systeminfo-Seite übersetzt\n" +
                "• Deinstaller: \"installiert am\" und \"Deinstallieren\"-Button übersetzt\n" +
                "• Bugfix: doppelte Variablendeklaration verhinderte den Build",
                "• All 26 System Info field labels translated (Computer Name,\n" +
                "  Manufacturer/Model, BIOS Version, Secure Boot, TPM, etc.)\n" +
                "• GPU/drive/network cards on the System Info page translated\n" +
                "• Uninstaller: \"installed on\" and \"Uninstall\" button translated\n" +
                "• Bugfix: duplicate variable declaration prevented the build"),
            new(
                "Version 0.7.3",
                "• Bugfix: Dashboard-Werte (Speicherplatz, Zuletzt bereinigt, Gesamtstatus)\n" +
                "  blieben beim Sprachwechsel in der ursprünglichen Sprache stehen -\n" +
                "  werden jetzt sofort neu berechnet\n" +
                "• \"Changelog anzeigen\"-Hinweistext in der Sidebar übersetzt\n" +
                "• Winget: \"Keine Updates gefunden\"-Meldung übersetzt",
                "• Bugfix: dashboard values (storage space, last cleaned, overall status)\n" +
                "  stayed in the original language after switching - now recalculated\n" +
                "  immediately\n" +
                "• \"View changelog\" hint text in the sidebar translated\n" +
                "• Winget: \"No updates found\" message translated"),
            new(
                "Version 0.7.2",
                "• Weitere Lücken in der Übersetzung geschlossen: Speicherplatz-Anzeige,\n" +
                "  \"Zuletzt bereinigt\", Sicherheits-Status, Update-Zähler,\n" +
                "  alle Seiten-Untertitel (Winget/Storage/Deinstaller)",
                "• Closed further translation gaps: storage space display,\n" +
                "  \"Last cleaned\", security status, update counter,\n" +
                "  all page subtitles (Winget/Storage/Uninstall)"),
            new(
                "Version 0.7.1",
                "• Sprachauswahl (Erststart + Einstellungen) jetzt als Dropdown\n" +
                "• Übersetzung deutlich erweitert: Systeminfo-Abschnittsüberschriften,\n" +
                "  Storage-Gruppennamen, Action-Bars (Winget/Storage/Deinstaller),\n" +
                "  Kontakt-Dialog\n" +
                "• Bugfix: Sprachauswahl-Dialog blockierte den App-Start komplett\n" +
                "  (schwarzer Bildschirm) - läuft jetzt erst nach dem normalen Laden",
                "• Language selection (first run + settings) is now a dropdown\n" +
                "• Translation significantly expanded: System Info section headers,\n" +
                "  Storage group names, action bars (Winget/Storage/Uninstall),\n" +
                "  Contact dialog\n" +
                "• Bugfix: language selection dialog completely blocked app startup\n" +
                "  (black screen) - now runs only after normal loading"),
            new(
                "Version 0.7.0",
                "• Neu: Englische Sprachversion, umschaltbar in den Einstellungen\n" +
                "• Sprachauswahl erscheint einmalig beim allerersten Start\n" +
                "• Übersetzt: Sidebar, Dashboard, Schnellzugriff, Einstellungen-Fenster\n" +
                "• Tiefer liegende Bereiche (Systeminfo-Details, Storage/Winget/\n" +
                "  Deinstaller-Interna, Changelog-Einträge, Log-Meldungen) bleiben\n" +
                "  vorerst Deutsch",
                "• New: English language version, switchable in settings\n" +
                "• Language selection appears once on the very first start\n" +
                "• Translated: sidebar, dashboard, quick access, settings window\n" +
                "• Deeper areas (System Info details, Storage/Winget/Uninstall\n" +
                "  internals, changelog entries, log messages) remain German\n" +
                "  for now"),
            new(
                "Version 0.6.2",
                "• \"Übersicht\" in der Sidebar heißt jetzt \"Dashboard\"\n" +
                "• Bugfix: Große Seiten-Überschrift zeigte teils den internen englischen\n" +
                "  Namen statt der deutschen Bezeichnung (z.B. \"Uninstall\" statt\n" +
                "  \"Deinstallieren\", \"Storage\" statt \"Dateien\") - jetzt überall konsistent\n" +
                "• Startseiten-Auswahl in den Einstellungen an Sidebar-Namen angeglichen",
                "• \"Übersicht\" in the sidebar is now called \"Dashboard\"\n" +
                "• Bugfix: the large page heading sometimes showed the internal English\n" +
                "  routing name instead of the proper label (e.g. \"Uninstall\" instead\n" +
                "  of \"Deinstallieren\", \"Storage\" instead of \"Dateien\") - now consistent\n" +
                "  everywhere\n" +
                "• Startup page selection in settings aligned with sidebar names"),
            new(
                "Version 0.6.1",
                "• Weiche Schatten auf allen Dashboard-/Statuskarten (Übersicht)\n" +
                "• CPU-/RAM-Fortschrittsbalken auf der Systeminfo-Seite nutzen jetzt die Akzentfarbe\n" +
                "• Aktive Sidebar-Navigation wird jetzt farblich hervorgehoben",
                "• Soft shadows on all dashboard/status cards (overview)\n" +
                "• CPU/RAM progress bars on the System Info page now use the accent color\n" +
                "• The active sidebar navigation item is now highlighted"),
            new(
                "Version 0.6.0",
                "• Übersichtsseite komplett überarbeitet: größere Statuskarten mit Icons\n" +
                "• Neues Live-Dashboard: Speicherplatz, installierte Programme,\n" +
                "  letzte Bereinigung, verfügbare Updates, Gesamtstatus\n" +
                "• GPU-Auslastung und CPU-/GPU-Temperatur jetzt über LibreHardwareMonitor\n" +
                "• Neue Akzentfarbe (Violett-Blau) für aktive Elemente und Hover-Effekte\n" +
                "• Schnellzugriff überarbeitet, jetzt mit Icons und Einstellungen-Button\n" +
                "• Dezente Hover-Animationen auf allen Dashboard-Karten",
                "• Overview page completely redesigned: bigger status cards with icons\n" +
                "• New live dashboard: storage space, installed programs, last cleanup,\n" +
                "  available updates, overall status\n" +
                "• GPU usage and CPU/GPU temperature now via LibreHardwareMonitor\n" +
                "• New accent color (violet-blue) for active elements and hover effects\n" +
                "• Quick access redesigned, now with icons and a settings button\n" +
                "• Subtle hover animations on all dashboard cards"),
            new(
                "Version 0.5.0",
                "• Admin-pflichtige Bereiche auf der Dateien-Seite fragen jetzt gezielt\n" +
                "  per UAC-Prompt nach Rechten, statt stumm mit Fehler abzubrechen\n" +
                "• Sammel-Löschung bündelt alle Admin-Bereiche in einem einzigen UAC-Prompt\n" +
                "• Bugfix: Deadlock beim elevierten Löschvorgang behoben\n" +
                "• Bugfix: Windows Upgrade Logs ($WINDOWS.~BT) ließen sich wegen einer\n" +
                "  einzelnen geschützten Datei (Boot-Konfiguration) gar nicht löschen -\n" +
                "  jetzt wird Datei für Datei einzeln versucht statt alles-oder-nichts",
                "• Admin-required areas on the Files page now specifically request\n" +
                "  elevation via a UAC prompt instead of silently failing\n" +
                "• Bulk deletion now bundles all admin-required areas into a single UAC prompt\n" +
                "• Bugfix: fixed a deadlock in the elevated deletion process\n" +
                "• Bugfix: Windows Upgrade Logs ($WINDOWS.~BT) couldn't be deleted at all\n" +
                "  because of a single protected file (boot configuration) - now each\n" +
                "  file is attempted individually instead of all-or-nothing"),
            new(
                "Version 0.4.9",
                "• Kontakt-Button in der Sidebar verkleinert\n" +
                "• Neuer Ko-fi-Button daneben zur Unterstützung von WinVora",
                "• Contact button in the sidebar made smaller\n" +
                "• New Ko-fi button next to it to support WinVora"),
            new(
                "Version 0.4.8",
                "• Neuer Update-Hinweis: kleiner roter Badge am Einstellungen-Button,\n" +
                "  falls ein neues Update verfügbar ist\n" +
                "• Prüfung läuft still im Hintergrund beim App-Start, ohne zu stören",
                "• New update indicator: small red badge on the settings button if a\n" +
                "  new update is available\n" +
                "• Check runs quietly in the background at app startup without being intrusive"),
            new(
                "Version 0.4.7",
                "• Publish-Größe von 1,9 GB auf 53 MB reduziert\n" +
                "  (PublishSingleFile verursachte einen Bündelungs-Bug mit der WindowsAppSDK)\n" +
                "• Ungenutzte KI/ML-Laufzeitkomponenten (ONNX Runtime u.a.) vom Build ausgeschlossen\n" +
                "• Update-Installation läuft jetzt komplett still (kein Assistenten-Fenster mehr)\n" +
                "• WinVora startet nach einem Update automatisch wieder\n" +
                "• Update-Bestätigungsdialog zeigt jetzt \"Jetzt aktualisieren\" statt \"Löschen\"",
                "• Publish size reduced from 1.9 GB to 53 MB\n" +
                "  (PublishSingleFile caused a bundling bug with the Windows App SDK)\n" +
                "• Unused AI/ML runtime components (ONNX Runtime etc.) excluded from the build\n" +
                "• Update installation now runs completely silently (no more wizard window)\n" +
                "• WinVora automatically restarts after an update\n" +
                "• Update confirmation dialog now shows \"Update Now\" instead of \"Delete\""),
            new(
                "Version 0.4.6",
                "• Update-Download: eindeutiger Temp-Dateiname pro Versuch\n" +
                "  (verhindert Konflikt mit noch laufendem Installer aus vorherigem Versuch)\n" +
                "• Update-Fortschritt zeigt jetzt immer heruntergeladene MB an,\n" +
                "  auch wenn der Server keine Gesamtgröße mitliefert\n" +
                "• Mehr Logging beim Update-Download für einfachere Fehlersuche",
                "• Update download: unique temp file name per attempt\n" +
                "  (prevents conflicts with a still-running installer from a previous attempt)\n" +
                "• Update progress now always shows downloaded MB, even if the server\n" +
                "  doesn't provide a total size\n" +
                "• More logging during update downloads for easier troubleshooting"),
            new(
                "Version 0.4.5",
                "• Test-Release zur Überprüfung des Auto-Update-Mechanismus",
                "• Test release to verify the auto-update mechanism"),
            new(
                "Version 0.4.4",
                "• Neu: Automatisches Update direkt aus den Einstellungen\n" +
                "  (prüft GitHub-Releases, lädt Installer herunter, aktualisiert automatisch)\n" +
                "• Ladebildschirm: Liquid-Glass-Bänder laufen jetzt wieder etwas ruhiger\n" +
                "• Bugfix: Bänder starteten fälschlicherweise alle mittig übereinander\n" +
                "• Cutouts der Glas-Bänder sind jetzt zufällig statt immer identisch",
                "• New: automatic update directly from settings\n" +
                "  (checks GitHub releases, downloads the installer, updates automatically)\n" +
                "• Loading screen: liquid glass bands now move a bit more calmly again\n" +
                "• Bugfix: bands incorrectly all started stacked in the center\n" +
                "• Cutouts in the glass bands are now random instead of always identical"),
            new(
                "Version 0.4.3",
                "• Dateien-Seite zeigt jetzt \"Zuletzt bereinigt: vor X Tagen\" an\n" +
                "• Startbildschirm: Logo jetzt über dem \"WinVora\"-Schriftzug\n" +
                "• Startbildschirm: animierter Glas-Balken läuft im Hintergrund durch",
                "• Files page now shows \"Last cleaned: X days ago\"\n" +
                "• Loading screen: logo now sits above the \"WinVora\" wordmark\n" +
                "• Loading screen: animated glass bar runs through the background"),
            new(
                "Version 0.4.2",
                "• Sidebar-Navigation: scrollbar, falls mehr Kategorien nicht mehr auf einmal reinpassen",
                "• Sidebar navigation: now scrollable if more categories don't fit at once"),
            new(
                "Version 0.4.1",
                "• Kontakt-Seite mit echten Kontaktdaten aktualisiert\n" +
                "• Winget: Fix für durchgängiges \"N/A\" bei Herausgeber/Größe auf manchen PCs\n" +
                "  (älteres winget kannte ein verwendetes Flag nicht - jetzt entfernt)\n" +
                "• Fehler beim Abrufen von Winget-Details werden jetzt geloggt,\n" +
                "  damit sich sowas beim nächsten Mal leichter nachvollziehen lässt",
                "• Contact page updated with real contact details\n" +
                "• Winget: fixed persistent \"N/A\" for publisher/size on some PCs\n" +
                "  (older winget versions didn't recognize a flag we used - now removed)\n" +
                "• Errors while fetching Winget details are now logged, making it\n" +
                "  easier to diagnose next time"),
            new(
                "Version 0.4.0",
                "• Neue Seite: Programme deinstallieren (Registry-Scan, Suche/Filter)\n" +
                "• Deinstallation startet den originalen Uninstaller jedes Programms\n" +
                "• Echte App-Icons statt Platzhalter-Symbolen bei Winget und Deinstaller\n" +
                "• Icons werden im Hintergrund nachgeladen, ohne die Liste zu blockieren\n" +
                "• Titelleisten-Fix: dünne Trennlinie liegt nicht mehr über dem Logo\n" +
                "• Richtiger Windows-Installer (Inno Setup) mit Sprachauswahl,\n" +
                "  wählbarem Installationsort und optionaler Desktop-Verknüpfung\n" +
                "• Installer erkennt vorhandene Installation automatisch und aktualisiert sie\n" +
                "• Installer schließt WinVora bei Bedarf automatisch vor einem Update\n" +
                "• Quellcode und Downloads jetzt in getrennten GitHub-Repos organisiert",
                "• New page: uninstall programs (registry scan, search/filter)\n" +
                "• Uninstalling launches each program's original uninstaller\n" +
                "• Real app icons instead of placeholder symbols for Winget and Uninstall\n" +
                "• Icons load in the background without blocking the list\n" +
                "• Title bar fix: thin divider line no longer overlaps the logo\n" +
                "• Proper Windows installer (Inno Setup) with language selection,\n" +
                "  choosable install location, and optional desktop shortcut\n" +
                "• Installer automatically detects an existing installation and updates it\n" +
                "• Installer automatically closes WinVora if needed before an update\n" +
                "• Source code and downloads now organized in separate GitHub repos"),
            new(
                "Version 0.3.3",
                "• Dateien-Seite: 20 Kategorien in 5 ausklappbare Gruppen sortiert\n" +
                "• Neue Einstellung: Startseite frei wählbar (Übersicht/System/Apps/Dateien)\n" +
                "• Neue Einstellung: Aktualisierungsintervall für CPU/RAM (1/2/5 Sekunden)\n" +
                "• Neue Einstellung: Mit Windows starten (Autostart)\n" +
                "• Neue Einstellung: Bestätigung vor dem Löschen ein-/ausschaltbar\n" +
                "• Neu: Log-Datei direkt aus den Einstellungen öffnen/leeren\n" +
                "• Neu: Einstellungen mit einem Klick zurücksetzen\n" +
                "• Neuer Kontakt-Button in der Sidebar (unter Version)\n" +
                "• Glas-Intensität jetzt fest auf 18 statt einstellbar\n" +
                "• Einstellungs- und Changelog-Fenster: passende Größe + scrollbar",
                "• Files page: 20 categories sorted into 5 collapsible groups\n" +
                "• New setting: freely choosable startup page (Dashboard/System/Apps/Files)\n" +
                "• New setting: update interval for CPU/RAM (1/2/5 seconds)\n" +
                "• New setting: start with Windows (autostart)\n" +
                "• New setting: toggle confirmation before deleting\n" +
                "• New: open/clear the log file directly from settings\n" +
                "• New: reset settings with one click\n" +
                "• New contact button in the sidebar (below version)\n" +
                "• Glass intensity now fixed at 18 instead of adjustable\n" +
                "• Settings and changelog windows: proper size + scrollable"),
            new(
                "Version 0.3.2",
                "• Projekt komplett auf WinVora umbenannt (Namespace, exe, Fenstertitel)\n" +
                "• Eigenes App-Icon für Titelleiste und Taskleiste\n" +
                "• Dünne Trennlinie unter der Titelleiste für einen saubereren oberen Rand\n" +
                "• Glas-Karten starten jetzt unterhalb der Fenster-Buttons statt darunter\n" +
                "• Winget: Downloadgröße hat jetzt Vorrang vor Installationsgröße\n" +
                "• Warnhinweis, falls Chrome/Edge beim Löschen des Browser-Cache noch laufen\n" +
                "• Neues Logging (%LOCALAPPDATA%\\WinVora\\log.txt) für Fehler und Aktionen\n" +
                "• Globaler Fehler-Handler, damit stille Abstürze nachvollziehbar werden\n" +
                "• Self-Contained Single-File-Publish (keine Installation beim Testen nötig)\n" +
                "• Admin-Manifest entfernt - App startet ohne UAC-Abfrage\n" +
                "• publish.bat: baut und zippt die Testversion automatisch",
                "• Project completely renamed to WinVora (namespace, exe, window title)\n" +
                "• Custom app icon for title bar and taskbar\n" +
                "• Thin divider line below the title bar for a cleaner top edge\n" +
                "• Glass cards now start below the window buttons instead of overlapping them\n" +
                "• Winget: download size now takes priority over install size\n" +
                "• Warning if Chrome/Edge are still running when clearing browser cache\n" +
                "• New logging (%LOCALAPPDATA%\\WinVora\\log.txt) for errors and actions\n" +
                "• Global error handler so silent crashes become traceable\n" +
                "• Self-contained single-file publish (no installation needed for testing)\n" +
                "• Admin manifest removed - app starts without a UAC prompt\n" +
                "• publish.bat: automatically builds and zips the test version"),
            new(
                "Version 0.3.1",
                "• Neu: Heller Modus (Umschalter in den Einstellungen)\n" +
                "• Einstellungen-Button jetzt über statt neben der Versions-Karte\n" +
                "• Winget-Liste läuft im Hintergrund - Oberfläche ruckelt beim Laden nicht mehr\n" +
                "• Refresh- und Start-Update-Button bei Winget einheitlich groß",
                "• New: light mode (toggle in settings)\n" +
                "• Settings button now above instead of next to the version card\n" +
                "• Winget list now loads in the background - the UI no longer stutters while loading\n" +
                "• Refresh and Start Update buttons on the Winget page are now a consistent size"),
            new(
                "Version 0.3.0",
                "• Neue Dateien-Seite (Speicherbereinigung) mit 19 Kategorien\n" +
                "• Auswahl per Toggle, Einzel- und Sammel-Löschung\n" +
                "• \"Alle auswählen\"-Button auf der Dateien-Seite\n" +
                "• Bestätigungsdialog vor jeder Löschung\n" +
                "• Fortschrittsanzeige mit Live-Status beim Bereinigen\n" +
                "• Winget: Herausgeber und Größe werden automatisch nachgeladen\n" +
                "• Winget: Download-Fortschritt in MB beim Installieren\n" +
                "• Winget: klare Fehlermeldung, falls winget nicht installiert ist\n" +
                "• App startet automatisch mit Administratorrechten\n" +
                "• Eigene dunkle Titelleiste statt weißer System-Leiste\n" +
                "• Hintergrund auf reines Schwarz umgestellt\n" +
                "• Karten in kräftigerem Liquid-Glass-Weiß\n" +
                "• Echtes Mica-Backdrop mit Acrylic-Fallback\n" +
                "• Hover-Effekte auf den Info-Karten\n" +
                "• Sanftes Einblenden beim Seitenwechsel\n" +
                "• Ladebildschirm beim App-Start\n" +
                "• Diverse Bugfixes (doppeltes Laden der Systeminfos behoben)",
                "• New Files page (storage cleanup) with 19 categories\n" +
                "• Selection via toggles, single and bulk deletion\n" +
                "• \"Select All\" button on the Files page\n" +
                "• Confirmation dialog before every deletion\n" +
                "• Progress display with live status while cleaning\n" +
                "• Winget: publisher and size are fetched automatically\n" +
                "• Winget: download progress in MB while installing\n" +
                "• Winget: clear error message if winget isn't installed\n" +
                "• App now starts automatically with administrator rights\n" +
                "• Custom dark title bar instead of the white system bar\n" +
                "• Background switched to pure black\n" +
                "• Cards now use a stronger liquid-glass white\n" +
                "• Real Mica backdrop with Acrylic fallback\n" +
                "• Hover effects on info cards\n" +
                "• Smooth fade-in when switching pages\n" +
                "• Loading screen at app startup\n" +
                "• Various bugfixes (fixed system info loading twice)"),
            new(
                "Version 0.2.0",
                "• Neue Übersicht als Startseite\n" +
                "• Systeminfo, Winget und Dateien als eigene Bereiche\n" +
                "• Große Health-Karten für CPU, RAM, Sicherheit und Updates\n" +
                "• Modernisierte Liquid-Glass-Oberfläche\n" +
                "• Größere Sidebar-Navigation\n" +
                "• Neue große Systeminfo-Dropdowns\n" +
                "• Alle Systeminfo-Kategorien sind einklappbar\n" +
                "• Alles-aufklappen- und Alles-einklappen-Buttons\n" +
                "• Systeminfo-Karten pro Kategorie zusammengefasst\n" +
                "• Größere Schrift, mehr Abstand und bessere Lesbarkeit\n" +
                "• Changelog-Fenster im Liquid-Glass-Stil\n" +
                "• Winget-Prozesshandling verbessert",
                "• New overview as the startup page\n" +
                "• System Info, Winget, and Files as separate sections\n" +
                "• Large health cards for CPU, RAM, security, and updates\n" +
                "• Modernized liquid-glass interface\n" +
                "• Larger sidebar navigation\n" +
                "• New large System Info dropdowns\n" +
                "• All System Info categories are collapsible\n" +
                "• \"Expand All\" and \"Collapse All\" buttons\n" +
                "• System Info cards grouped by category\n" +
                "• Larger text, more spacing, better readability\n" +
                "• Changelog window in liquid-glass style\n" +
                "• Improved Winget process handling"),
            new(
                "Version 0.1.0",
                "• Schnellere Ladezeit\n" +
                "• CPU-Optimierung\n" +
                "• Live-Systeminfos\n" +
                "• Winget-Updateübersicht\n" +
                "• Erstes Changelog-Fenster",
                "• Faster load time\n" +
                "• CPU optimization\n" +
                "• Live system info\n" +
                "• Winget update overview\n" +
                "• First changelog window"
                )
        };
    }
}
