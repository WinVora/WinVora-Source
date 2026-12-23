using System;
using System.Collections.Generic;
using System.Linq;

namespace WinVora
{
    // Ein Update, nach dem die installierte Version gleich geblieben ist.
    public class IneffectiveUpdateEntry
    {
        public string PackageId { get; set; } = "";
        public string Version { get; set; } = "";
        public string Available { get; set; } = "";
        public DateTime RecordedUtc { get; set; }
        // Der Installer verlangte einen Neustart, bis dahin ist die alte Version normal.
        public bool AwaitingRestart { get; set; }
    }

    // Merkt sich wirkungslose Updates, damit WinVora sie nicht immer wieder anbietet.
    // Sobald sich die installierte oder die angebotene Version ändert, gilt das nicht mehr.
    internal static class IneffectiveUpdates
    {
        internal const int MaxEntries = 100;

        public static void Remember(List<IneffectiveUpdateEntry> entries, WingetPackage package, bool awaitingRestart, DateTime nowUtc)
        {
            // Neuinstallationen aus dem PC-Umzug haben keine Ausgangsversion.
            if (string.IsNullOrWhiteSpace(package.Id) || string.IsNullOrWhiteSpace(package.Version)) return;
            entries.RemoveAll(entry => Matches(entry, package));
            entries.Insert(0, new IneffectiveUpdateEntry
            {
                PackageId = package.Id,
                Version = package.Version,
                Available = package.Available,
                RecordedUtc = nowUtc,
                AwaitingRestart = awaitingRestart
            });
            if (entries.Count > MaxEntries) entries.RemoveRange(MaxEntries, entries.Count - MaxEntries);
        }

        public static void Forget(List<IneffectiveUpdateEntry> entries, string packageId) =>
            entries.RemoveAll(entry => IsSameId(entry, packageId));

        public static IneffectiveUpdateEntry? Find(IEnumerable<IneffectiveUpdateEntry> entries, WingetPackage package) =>
            entries.FirstOrDefault(entry => Matches(entry, package));

        // Fehlt ein Programm in der Abfrage, bleibt der Eintrag stehen. Eine Paketquelle
        // kann vorübergehend ausgefallen sein.
        public static void Prune(List<IneffectiveUpdateEntry> entries, IReadOnlyCollection<WingetPackage> offered) =>
            entries.RemoveAll(entry =>
                offered.Any(package => IsSameId(entry, package.Id)) &&
                !offered.Any(package => Matches(entry, package)));

        public static bool IsWaitingForRestart(IneffectiveUpdateEntry entry, DateTime windowsStartedUtc) =>
            entry.AwaitingRestart && windowsStartedUtc <= entry.RecordedUtc;

        private static bool IsSameId(IneffectiveUpdateEntry entry, string packageId) =>
            entry.PackageId.Equals(packageId, StringComparison.OrdinalIgnoreCase);

        private static bool Matches(IneffectiveUpdateEntry entry, WingetPackage package) =>
            IsSameId(entry, package.Id) &&
            WingetUpdateVerifier.VersionsEqual(entry.Version, package.Version) &&
            WingetUpdateVerifier.VersionsEqual(entry.Available, package.Available);
    }
}
