using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Xml;
using System.Xml.Linq;

namespace WinVora
{
    internal enum HardwareErrorComponent { Pcie, Processor, Memory, Unknown }

    internal enum HardwareErrorOutcome { Corrected, Fatal, Information }

    internal enum ProblemUrgency { Low, Medium, High }

    internal sealed record HardwareErrorEvent(
        int Id,
        DateTime TimeUtc,
        HardwareErrorComponent Component,
        HardwareErrorOutcome Outcome,
        int? ErrorSource = null,
        string? DeviceId = null,
        string? Location = null,
        uint CorrectableStatus = 0,
        string? ErrorType = null);

    /// <summary>Gleichartige Ereignisse: gleiche Komponente, gleicher Ausgang, gleiches Gerät.</summary>
    internal sealed record HardwareErrorGroup(
        HardwareErrorComponent Component,
        HardwareErrorOutcome Outcome,
        string? DeviceId,
        string? Location,
        IReadOnlyList<HardwareErrorEvent> Events,
        int EarlierCount = 0,
        string? DeviceName = null,
        IReadOnlyList<string>? AttachedDevices = null)
    {
        public ProblemUrgency Urgency => HardwareErrorEvaluator.Rate(Component, Outcome, Events.Count);
        public DateTime LastUtc => Events.Max(item => item.TimeUtc);
        public DateTime FirstUtc => Events.Min(item => item.TimeUtc);
        public uint CorrectableStatus => Events.Aggregate(0u, (bits, item) => bits | item.CorrectableStatus);
    }

    internal static class HardwareErrorParser
    {
        /// <summary>Liest ein Ereignis der Quelle Microsoft-Windows-WHEA-Logger aus seinem XML.</summary>
        public static HardwareErrorEvent? Parse(string? xml, string? description = null)
        {
            if (string.IsNullOrWhiteSpace(xml)) return null;
            XElement? root;
            try { root = XDocument.Parse(xml).Root; }
            catch (XmlException) { return null; }
            XElement? system = Child(root, "System");
            if (!int.TryParse(Child(system, "EventID")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id)) return null;
            if (!DateTime.TryParse(Child(system, "TimeCreated")?.Attribute("SystemTime")?.Value, CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime time)) return null;
            int.TryParse(Child(system, "Level")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int level);

            var data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (XElement item in Child(root, "EventData")?.Elements() ?? Enumerable.Empty<XElement>())
                if (item.Attribute("Name")?.Value is { Length: > 0 } name) data[name] = item.Value.Trim();
            string? Text(string name) => data.TryGetValue(name, out string? value) && value.Length > 0 ? value : null;

            HardwareErrorComponent component = GetComponent(id);
            string? location = component == HardwareErrorComponent.Pcie && Text("Bus") != null
                ? string.Join(':', new[] { "Bus", "Device", "Function" }.Select(name => Number(Text(name)) ?? 0))
                : null;
            return new HardwareErrorEvent(id, time, component, GetOutcome(id, level),
                Number(Text("ErrorSource")) is uint source ? (int)source : null,
                component == HardwareErrorComponent.Pcie ? Text("PrimaryDeviceName") : null,
                location,
                Number(Text("CorrectableErrorStatus")) ?? 0,
                component == HardwareErrorComponent.Processor ? FindErrorType(description) : null);
        }

        // Die Zuordnung folgt den Ereignisbeschreibungen, die Windows selbst zu
        // dieser Quelle mitliefert (wevtutil gp Microsoft-Windows-WHEA-Logger /ge /gm).
        internal static HardwareErrorComponent GetComponent(int id) => id switch
        {
            16 or 17 or (>= 24 and <= 27) or (>= 40 and <= 45) => HardwareErrorComponent.Pcie,
            (>= 18 and <= 21) or 28 or 29 => HardwareErrorComponent.Processor,
            22 or 23 or (>= 46 and <= 49) => HardwareErrorComponent.Memory,
            _ => HardwareErrorComponent.Unknown
        };

        internal static HardwareErrorOutcome GetOutcome(int id, int level) => id switch
        {
            // 29 ist schwerwiegend, obwohl Windows nur "Warnung" als Stufe vergibt.
            29 => HardwareErrorOutcome.Fatal,
            3 => HardwareErrorOutcome.Information,
            _ => level switch
            {
                1 or 2 => HardwareErrorOutcome.Fatal,
                3 => HardwareErrorOutcome.Corrected,
                _ => HardwareErrorOutcome.Information
            }
        };

        // Beim Prozessor steht die Art des Fehlers nur als Zahl im Ereignis. Den
        // Namen dazu kennt die Beschreibung, die Windows in seiner Sprache ausgibt.
        private static string? FindErrorType(string? description)
        {
            foreach (string line in (description ?? "").Split('\r', '\n'))
            {
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                string label = line[..colon].Trim();
                if (label.Equals("Fehlertyp", StringComparison.OrdinalIgnoreCase) ||
                    label.Equals("Error Type", StringComparison.OrdinalIgnoreCase))
                    return line[(colon + 1)..].Trim() is { Length: > 0 and < 80 } value ? value : null;
            }
            return null;
        }

        private static uint? Number(string? value)
        {
            if (value == null) return null;
            bool hex = value.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
            return uint.TryParse(hex ? value[2..] : value, hex ? NumberStyles.HexNumber : NumberStyles.Integer,
                CultureInfo.InvariantCulture, out uint number) ? number : null;
        }

        private static XElement? Child(XElement? parent, string name) =>
            parent?.Elements().FirstOrDefault(element => element.Name.LocalName == name);
    }

    internal static class HardwareErrorEvaluator
    {
        public const int RecentDays = 7;
        public const int HistoryDays = 30;
        // Einzelne korrigierte PCIe-Fehler sind häufig folgenlos, eine Häufung nicht mehr.
        private const int ManyCorrectedPcieErrors = 25;

        public static ProblemUrgency Rate(HardwareErrorComponent component, HardwareErrorOutcome outcome, int count) =>
            outcome switch
            {
                HardwareErrorOutcome.Fatal => ProblemUrgency.High,
                HardwareErrorOutcome.Information => ProblemUrgency.Low,
                _ => component == HardwareErrorComponent.Pcie && count < ManyCorrectedPcieErrors
                    ? ProblemUrgency.Low : ProblemUrgency.Medium
            };

        /// <summary>Gruppiert die letzten sieben Tage. Ältere Ereignisse zählen nur als Vergleich.</summary>
        public static IReadOnlyList<HardwareErrorGroup> Group(IEnumerable<HardwareErrorEvent> events, DateTime nowUtc)
        {
            DateTime recent = nowUtc.AddDays(-RecentDays);
            return events
                .Where(item => item.Outcome != HardwareErrorOutcome.Information)
                .GroupBy(item => (item.Component, item.Outcome, Device: item.DeviceId?.ToUpperInvariant(), item.Location))
                .Select(group => (group.Key, Recent: group.Where(item => item.TimeUtc >= recent)
                    .OrderByDescending(item => item.TimeUtc).ToList(), All: group.Count()))
                .Where(group => group.Recent.Count > 0)
                .Select(group => new HardwareErrorGroup(group.Key.Component, group.Key.Outcome,
                    group.Recent[0].DeviceId, group.Key.Location, group.Recent, group.All - group.Recent.Count))
                .OrderByDescending(group => group.Urgency).ThenByDescending(group => group.Events.Count)
                .ToList();
        }

        // Bitbelegung des "Correctable Error Status" aus der PCI-Express-Spezifikation.
        public static IReadOnlyList<string> DescribePcieStatusKeys(uint status)
        {
            var keys = new List<string>();
            if ((status & 0x1) != 0) keys.Add("Problems.PcieReceiver");
            if ((status & 0xC0) != 0) keys.Add("Problems.PcieBadPacket");
            if ((status & 0x1100) != 0) keys.Add("Problems.PcieReplay");
            if ((status & 0x2000) != 0) keys.Add("Problems.PcieAdvisory");
            if ((status & 0x4000) != 0) keys.Add("Problems.PcieInternal");
            return keys;
        }
    }

    internal static class HardwareErrorReader
    {
        private const int MaximumEvents = 500;

        public static IReadOnlyList<HardwareErrorGroup> ReadGroups(CancellationToken token)
        {
            var events = new List<HardwareErrorEvent>();
            long milliseconds = (long)TimeSpan.FromDays(HardwareErrorEvaluator.HistoryDays).TotalMilliseconds;
            var query = new EventLogQuery("System", PathType.LogName,
                "*[System[Provider[@Name='Microsoft-Windows-WHEA-Logger'] and " +
                $"TimeCreated[timediff(@SystemTime) <= {milliseconds}]]]") { ReverseDirection = true };
            using (var reader = new EventLogReader(query))
            {
                while (events.Count < MaximumEvents)
                {
                    token.ThrowIfCancellationRequested();
                    using EventRecord? record = reader.ReadEvent();
                    if (record == null) break;
                    string? description = null;
                    if (HardwareErrorParser.GetComponent(record.Id) == HardwareErrorComponent.Processor)
                    {
                        try { description = record.FormatDescription(); }
                        catch (EventLogException) { }
                    }
                    if (HardwareErrorParser.Parse(record.ToXml(), description) is { } item) events.Add(item);
                }
            }
            return HardwareErrorEvaluator.Group(events, DateTime.UtcNow)
                .Select(group =>
                {
                    token.ThrowIfCancellationRequested();
                    var (name, attached) = DeviceProblemReader.DescribeConnection(group.DeviceId);
                    return group with { DeviceName = name, AttachedDevices = attached };
                }).ToList();
        }
    }
}
