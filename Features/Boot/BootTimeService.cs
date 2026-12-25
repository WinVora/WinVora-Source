using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Linq;
using System.Xml.Linq;

namespace WinVora
{
    // Das Systemprotokoll darf jeder Benutzer lesen, Adminrechte sind nicht nötig.
    internal static class BootTimeService
    {
        private const int MaxEvents = 400;
        private const string Query =
            "*[System[(Provider[@Name='Microsoft-Windows-Kernel-Boot'] and (EventID=27 or EventID=30 or EventID=32)) or " +
            "(Provider[@Name='Microsoft-Windows-Kernel-General'] and EventID=12) or " +
            "(Provider[@Name='EventLog'] and EventID=6005) or " +
            "(Provider[@Name='Microsoft-Windows-Power-Troubleshooter'] and EventID=1)]]";

        public static BootSummary? Read() => BootHistory.Summarize(BootHistory.Read(ReadEvents()));

        private static List<BootEvent> ReadEvents()
        {
            var result = new List<BootEvent>();
            using var reader = new EventLogReader(new EventLogQuery("System", PathType.LogName, Query) { ReverseDirection = true });
            while (result.Count < MaxEvents && reader.ReadEvent() is { } record)
                using (record)
                {
                    if (record.TimeCreated is not { } time) continue;
                    var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (XElement data in XElement.Parse(record.ToXml()).Descendants().Where(item => item.Name.LocalName == "Data"))
                        if (data.Attribute("Name")?.Value is { } name) values[name] = data.Value;
                    result.Add(new BootEvent(record.ProviderName, record.Id, time.ToUniversalTime(), values));
                }
            return result;
        }
    }
}
