using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetNetworkStrings() =>
            new Dictionary<string, (string De, string En)>
            {
                ["Network.Title"] = ("Netzwerk-Check", "Network check"),
                ["Network.Intro"] = ("Prüft den Weg vom PC über den Router bis ins Internet. WinVora fragt dabei nur deinen Router, deinen eingetragenen DNS-Server und Microsofts Verbindungstest ({0}) an, und nur auf Knopfdruck.", "Checks the path from your PC through the router to the internet. WinVora only contacts your router, your configured DNS server and Microsoft’s connection test ({0}), and only when you click the button."),
                ["Network.Start"] = ("Netzwerk prüfen", "Check network"),
                ["Network.Again"] = ("Erneut prüfen", "Check again"),
                ["Network.Running"] = ("Prüfung läuft, das dauert etwa 5 bis 15 Sekunden...", "Checking, this takes about 5 to 15 seconds..."),
                ["Network.Failed"] = ("Der Netzwerk-Check konnte nicht abgeschlossen werden. Details stehen im Protokoll.", "The network check could not be completed. See the log for details."),
                ["Network.RowAdapter"] = ("Verbindung", "Connection"),
                ["Network.Wireless"] = ("WLAN", "Wi-Fi"),
                ["Network.Wired"] = ("Kabel oder virtueller Adapter", "Cable or virtual adapter"),
                ["Network.RowSignal"] = ("WLAN-Signal", "Wi-Fi signal"),
                ["Network.Signal"] = ("{0} von 5 Balken", "{0} of 5 bars"),
                ["Network.NotAvailable"] = ("Von Windows nicht gemeldet", "Not reported by Windows"),
                ["Network.RowRouter"] = ("Router", "Router"),
                ["Network.NoRouter"] = ("Kein Router eingetragen", "No router configured"),
                ["Network.RowDns"] = ("Namensauflösung (DNS)", "Name resolution (DNS)"),
                ["Network.DnsWorks"] = ("Funktioniert", "Works"),
                ["Network.DnsBroken"] = ("Keine Antwort", "No answer"),
                ["Network.RowDnsServer"] = ("DNS-Server", "DNS server"),
                ["Network.DnsIsRouter"] = ("Übernimmt der Router", "Handled by the router"),
                ["Network.RowInternet"] = ("Internet", "Internet"),
                ["Network.WebReachable"] = ("Erreichbar", "Reachable"),
                ["Network.WebFailed"] = ("Nicht erreichbar", "Not reachable"),
                ["Network.WebOtherPage"] = ("Eine andere Seite antwortet", "A different page responds"),
                ["Network.RowInternetPing"] = ("Ping ins Internet", "Ping to the internet"),
                ["Network.PingResult"] = ("{0:0} ms · {1:0} % Verlust · {2:0.#} ms Schwankung", "{0:0} ms · {1:0}% loss · {2:0.#} ms jitter"),
                ["Network.PingNoAnswer"] = ("Antwortet nicht auf Ping, das ist oft so eingestellt", "Does not answer pings, which is often intentional"),
                ["Network.Fine"] = ("Alles in Ordnung", "Everything looks fine"),
                ["Network.FineStep"] = ("Router, Namensauflösung und Internet funktionieren. Ist nur eine bestimmte Seite oder App gestört, liegt es wahrscheinlich dort.", "Router, name resolution and internet all work. If only one site or app has trouble, the cause is probably there."),
                ["Network.NoAdapter"] = ("Es hakt am PC: keine aktive Netzwerkverbindung", "The problem is on this PC: no active network connection"),
                ["Network.NoAdapterStep"] = ("Prüfe, ob WLAN eingeschaltet, der Flugmodus aus und das Netzwerkkabel eingesteckt ist.", "Check that Wi-Fi is on, airplane mode is off and the network cable is plugged in."),
                ["Network.NoAddress"] = ("Es hakt zwischen PC und Router: keine gültige Adresse", "The problem is between this PC and the router: no valid address"),
                ["Network.NoAddressStep"] = ("Der PC ist verbunden, hat aber keine vollständigen Netzwerkdaten. Trenne die Verbindung kurz und verbinde neu. Hilft das nicht, starte den Router neu.", "The PC is connected but has no complete network settings. Disconnect briefly and reconnect. If that does not help, restart the router."),
                ["Network.RouterUnreachable"] = ("Es hakt wahrscheinlich am Router oder am Weg dorthin", "The problem is probably the router or the way to it"),
                ["Network.RouterUnreachableStep"] = ("Weder der Router noch der DNS-Server antwortet. Prüfe Kabel oder WLAN und ob andere Geräte Internet haben, und starte den Router neu.", "Neither the router nor the DNS server responds. Check the cable or Wi-Fi and whether other devices are online, then restart the router."),
                ["Network.DnsFails"] = ("Es hakt an der Namensauflösung (DNS)", "The problem is name resolution (DNS)"),
                ["Network.DnsFailsStep"] = ("Der DNS-Server ist erreichbar, liefert aber keine Adressen. Prüfe den eingetragenen DNS-Server in den Windows-Netzwerkeinstellungen.", "The DNS server is reachable but returns no addresses. Check the configured DNS server in Windows network settings."),
                ["Network.DnsOrInternet"] = ("Es hakt hinter dem PC: DNS oder Internetzugang", "The problem is beyond this PC: DNS or internet access"),
                ["Network.DnsOrInternetStep"] = ("Das eigene Netz antwortet, aber Namen lassen sich nicht auflösen. Ob nur DNS oder der ganze Internetzugang gestört ist, lässt sich so nicht trennen. Sieh nach, ob der Router eine Internetverbindung meldet, und starte ihn neu.", "Your own network responds, but names cannot be resolved. This check cannot tell whether only DNS or the whole internet connection is down. See whether the router reports an internet connection, then restart it."),
                ["Network.InternetDown"] = ("Es hakt am Internetzugang", "The problem is the internet connection"),
                ["Network.InternetDownStep"] = ("Die Namensauflösung klappt, aber der Verbindungstest ist nicht erreichbar. Möglich sind eine Störung beim Anbieter, eine Firewall, ein VPN oder ein Proxy.", "Name resolution works, but the connection test cannot be reached. Possible causes are a provider outage, a firewall, a VPN or a proxy."),
                ["Network.SignInPage"] = ("Das Netzwerk verlangt wahrscheinlich eine Anmeldung", "The network probably requires a sign-in"),
                ["Network.SignInPageStep"] = ("Statt des Verbindungstests antwortet eine andere Seite, wie bei WLAN im Hotel oder Café. Öffne den Browser und melde dich dort an.", "A different page responds instead of the connection test, as in hotel or café Wi-Fi. Open your browser and sign in there."),
                ["Network.UnstableLocal"] = ("Internet geht, aber die Verbindung zum Router schwankt", "Internet works, but the connection to the router is unstable"),
                ["Network.UnstableLocalStep"] = ("Bei WLAN hilft oft ein kleinerer Abstand zum Router oder das 5-GHz-Band, sonst ein anderes Kabel oder ein anderer Anschluss.", "With Wi-Fi, moving closer to the router or using the 5 GHz band often helps. Otherwise try another cable or port."),
                ["Network.UnstableInternet"] = ("Internet geht, aber die Verbindung nach außen schwankt", "Internet works, but the outside connection is unstable"),
                ["Network.UnstableInternetStep"] = ("Zum Router ist kein deutliches Problem messbar. Prüfe, ob gerade große Downloads laufen, und wiederhole den Check. Bleibt es dabei, liegt es eher am Anschluss oder Anbieter.", "No clear problem was measured on the way to the router. Check for large downloads and run the check again. If it stays like this, the line or provider is the more likely cause."),
            };
    }
}
