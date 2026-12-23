using System;
using System.Collections.Generic;
using System.Linq;

namespace WinVora
{
    internal enum NetworkVerdict
    {
        Fine, NoAdapter, NoAddress, RouterUnreachable, DnsFails, DnsOrInternet, InternetDown, SignInPage, UnstableLocal, UnstableInternet
    }

    internal enum WebCheck { Failed, Reachable, OtherPage }

    /// <param name="Received">Laufzeiten der angekommenen Antworten in Millisekunden.</param>
    internal sealed record PingSeries(int Sent, IReadOnlyList<double> Received)
    {
        public static readonly PingSeries None = new(0, Array.Empty<double>());
        public bool Answered => Received.Count > 0;
        public double LossPercent => Sent == 0 ? 0 : 100d * (Sent - Received.Count) / Sent;
        public double Average => Answered ? Received.Average() : 0;
        /// <summary>Mittlere Abweichung zwischen zwei aufeinanderfolgenden Antworten.</summary>
        public double Jitter => Received.Count < 2 ? 0
            : Received.Zip(Received.Skip(1), (left, right) => Math.Abs(right - left)).Average();
    }

    internal sealed record NetworkFacts(
        bool HasAdapter,
        string AdapterName,
        bool IsWireless,
        int? SignalBars,
        bool HasAddress,
        bool HasGateway,
        PingSeries Gateway,
        bool HasDnsServer,
        bool DnsIsGateway,
        PingSeries DnsServer,
        bool DnsResolves,
        WebCheck Web,
        PingSeries Internet);

    internal static class NetworkEvaluator
    {
        private const double NoticeableLoss = 10;
        private const double LocalLatency = 50, NoticeableJitter = 50;

        // Geht vom PC nach außen und nennt die erste Stelle, an der es nachweislich hakt.
        public static NetworkVerdict Evaluate(NetworkFacts facts)
        {
            if (!facts.HasAdapter) return NetworkVerdict.NoAdapter;
            if (facts.Web == WebCheck.Reachable)
            {
                // Antwortet der Router gar nicht auf Ping, ist das nur eine Einstellung.
                if (facts.Gateway.Answered && (facts.Gateway.LossPercent >= NoticeableLoss ||
                    facts.Gateway.Average > LocalLatency || facts.Gateway.Jitter > NoticeableJitter)) return NetworkVerdict.UnstableLocal;
                return new[] { facts.Internet, facts.DnsServer }.Any(series => series.Answered &&
                    (series.LossPercent >= NoticeableLoss || series.Jitter > NoticeableJitter))
                    ? NetworkVerdict.UnstableInternet : NetworkVerdict.Fine;
            }
            if (!facts.HasAddress || !facts.HasGateway) return NetworkVerdict.NoAddress;
            if (facts.Web == WebCheck.OtherPage) return NetworkVerdict.SignInPage;
            if (facts.DnsResolves) return NetworkVerdict.InternetDown;
            if (!facts.Gateway.Answered && !facts.DnsServer.Answered) return NetworkVerdict.RouterUnreachable;
            // Fragt der Router selbst im Internet nach, lässt sich beides nicht trennen.
            return facts.DnsServer.Answered && !facts.DnsIsGateway ? NetworkVerdict.DnsFails : NetworkVerdict.DnsOrInternet;
        }
    }
}
