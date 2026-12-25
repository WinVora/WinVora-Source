using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.Networking.Connectivity;

namespace WinVora
{
    internal readonly record struct TrafficEntry(string Id, ulong Received, ulong Sent);

    // Name ist leer, wenn Windows den Verkehr keinem Programm zuordnet.
    internal sealed record ProgramTraffic(string Name, double Received, double Sent);

    // Windows zählt den Verbrauch je Programm selbst mit. WinVora muss dafür nichts mitlesen.
    internal static class AppTraffic
    {
        public static async Task<IReadOnlyList<ProgramTraffic>> ReadAsync(TimeSpan period)
        {
            var entries = new List<TrafficEntry>();
            DateTimeOffset now = DateTimeOffset.Now;
            var states = new NetworkUsageStates { Roaming = TriStates.DoNotCare, Shared = TriStates.DoNotCare };
            foreach (ConnectionProfile profile in NetworkInformation.GetConnectionProfiles())
                foreach (AttributedNetworkUsage usage in await profile.GetAttributedNetworkUsageAsync(now - period, now, states))
                    entries.Add(new TrafficEntry(usage.AttributionId ?? "", usage.BytesReceived, usage.BytesSent));
            return await Task.Run(() => Merge(entries, NameOf));
        }

        internal static IReadOnlyList<ProgramTraffic> Merge(IEnumerable<TrafficEntry> entries, Func<string, string> name) =>
            entries.GroupBy(entry => name(entry.Id), StringComparer.OrdinalIgnoreCase)
                .Select(group => new ProgramTraffic(group.Key, group.Sum(entry => (double)entry.Received), group.Sum(entry => (double)entry.Sent)))
                .Where(item => item.Received + item.Sent > 0)
                .OrderByDescending(item => item.Received + item.Sent).ToList();

        private static string NameOf(string id) =>
            string.IsNullOrWhiteSpace(id) ? ""
            : id.Contains('\\') ? ProgramNames.ForFile(ProgramNames.FromDevicePath(id))
            : id.Contains('_') ? ProgramNames.ForPackage(id) : id;
    }
}
