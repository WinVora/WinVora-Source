using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace WinVora
{
    public class UpdateInfo
    {
        public string Version { get; set; } = "";
        public string DownloadUrl { get; set; } = "";
        public string AssetName { get; set; } = "";
        public string Sha256 { get; set; } = "";
        public string ReleaseNotes { get; set; } = "";
        public bool IsPrerelease { get; set; }
    }

    public static class UpdateService
    {
        // Ohne diese Grenze würde ein Download bei hängender Verbindung ewig warten:
        // HttpClient.Timeout gilt nur bis zum Eintreffen der Antwortkopfzeilen.
        internal static readonly TimeSpan DownloadStallTimeout = TimeSpan.FromSeconds(60);

        public static async Task<UpdateInfo?> CheckForUpdateAsync(
            string currentVersion,
            bool includePrerelease = false,
            CancellationToken cancellationToken = default)
        {
            using var client = new HttpClient();
            // GitHub verlangt zwingend einen User-Agent-Header, sonst kommt 403.
            client.DefaultRequestHeaders.UserAgent.ParseAdd("WinVora-UpdateChecker");
            client.Timeout = TimeSpan.FromSeconds(15);

            var json = await client.GetStringAsync(
                includePrerelease ? UpdateFeed.AllReleasesUrl : UpdateFeed.LatestReleaseUrl,
                cancellationToken).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            if (includePrerelease)
            {
                return SelectNewestRelease(doc.RootElement, currentVersion);
            }
            return ParseRelease(doc.RootElement, currentVersion, allowPrerelease: false, requireNewer: true);
        }

        // GitHub sortiert nach Datum, nicht nach Version. Außerdem darf ein gerade
        // angelegtes Release ohne hochgeladenen Installer ältere, installierbare
        // Versionen nicht verdecken.
        internal static UpdateInfo? SelectNewestRelease(JsonElement releases, string currentVersion)
        {
            UpdateInfo? newest = null;
            InvalidDataException? missingInstaller = null;
            foreach (var release in releases.EnumerateArray())
            {
                try
                {
                    var candidate = ParseRelease(release, currentVersion, allowPrerelease: true, requireNewer: true);
                    if (candidate != null && (newest == null || IsNewerVersion(candidate.Version, newest.Version)))
                        newest = candidate;
                }
                catch (InvalidDataException ex)
                {
                    missingInstaller ??= ex;
                }
            }
            if (newest == null && missingInstaller != null) throw missingInstaller;
            return newest;
        }

        public static async Task<UpdateInfo> GetLatestStableReleaseAsync(
            CancellationToken cancellationToken = default)
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("WinVora-UpdateChecker");
            client.Timeout = TimeSpan.FromSeconds(15);

            var json = await client.GetStringAsync(UpdateFeed.LatestReleaseUrl, cancellationToken).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            return ParseRelease(doc.RootElement, "0.0.0", allowPrerelease: false, requireNewer: false)
                ?? throw new InvalidDataException("Es wurde keine stabile WinVora-Version mit Installer gefunden.");
        }

        private static UpdateInfo? ParseRelease(
            JsonElement root,
            string currentVersion,
            bool allowPrerelease,
            bool requireNewer)
        {
            if (root.TryGetProperty("draft", out var draft) && draft.GetBoolean()) return null;
            bool prerelease = root.TryGetProperty("prerelease", out var prereleaseProperty) && prereleaseProperty.GetBoolean();
            if (prerelease && !allowPrerelease) return null;

            var tagName = root.GetProperty("tag_name").GetString() ?? "";
            var latestVersion = tagName.TrimStart('v', 'V');

            if (requireNewer && !IsNewerVersion(latestVersion, currentVersion))
                return null;

            string? downloadUrl = null;
            string? assetName = null;
            string? sha256 = null;

            if (root.TryGetProperty("assets", out var assets))
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    var name = asset.GetProperty("name").GetString() ?? "";
                    if (name.Contains("Setup", StringComparison.OrdinalIgnoreCase) &&
                        name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        downloadUrl = asset.GetProperty("browser_download_url").GetString();
                        assetName = name;
                        if (asset.TryGetProperty("digest", out var digestProperty))
                        {
                            var digest = digestProperty.GetString();
                            if (digest?.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) == true)
                                sha256 = digest[7..];
                        }
                        break;
                    }
                }
            }

            if (downloadUrl == null || assetName == null)
                throw new InvalidDataException("Für die neue Version wurde kein passender Installer veröffentlicht.");

            var notes = root.TryGetProperty("body", out var bodyProp) ? bodyProp.GetString() ?? "" : "";

            return new UpdateInfo
            {
                Version = latestVersion,
                DownloadUrl = downloadUrl,
                AssetName = assetName,
                Sha256 = sha256 ?? "",
                ReleaseNotes = notes,
                IsPrerelease = prerelease
            };
        }

        internal static bool IsNewerVersion(string latest, string current)
        {
            try
            {
                var latestParts = ParseSemanticVersion(latest);
                var currentParts = ParseSemanticVersion(current);

                int coreComparison = latestParts.Core.CompareTo(currentParts.Core);
                if (coreComparison != 0)
                    return coreComparison > 0;

                return ComparePrerelease(latestParts.Prerelease, currentParts.Prerelease) > 0;
            }
            catch
            {
                // Falls sich eine der Versionsnummern nicht sauber parsen lässt,
                // vorsichtshalber nur bei echtem Unterschied ein Update anbieten.
                return !string.Equals(latest, current, StringComparison.OrdinalIgnoreCase);
            }
        }

        private static (Version Core, string[] Prerelease) ParseSemanticVersion(string value)
        {
            string withoutMetadata = value.Trim().TrimStart('v', 'V').Split('+', 2)[0];
            string[] versionParts = withoutMetadata.Split('-', 2);
            string[] prerelease = versionParts.Length == 2
                ? versionParts[1].Split('.', StringSplitOptions.RemoveEmptyEntries)
                : Array.Empty<string>();
            var core = new Version(versionParts[0]);

            // Frühere 0.8.5-Betas wurden kurzzeitig als 0.8.5.1-beta.x
            // veröffentlicht. Die zusätzliche ".1" war kein neuerer
            // Produktstand, sondern ein Versionsschemafehler. Ohne diese eng
            // begrenzte Migration würde z. B. 0.8.5.1-beta.2 fälschlich als
            // neuer als eine regulär nummerierte 0.8.5-Beta gelten und könnte
            // deshalb nie auf Beta 3, Beta 4 oder einen späteren Stand wechseln.
            if (core.Major == 0 && core.Minor == 8 && core.Build == 5 && core.Revision == 1 &&
                prerelease.Length > 0 && prerelease[0].Equals("beta", StringComparison.OrdinalIgnoreCase))
            {
                core = new Version(core.Major, core.Minor, core.Build);
            }

            return (core, prerelease);
        }

        private static int ComparePrerelease(string[] left, string[] right)
        {
            // Eine stabile Version ist neuer als jede Vorabversion mit demselben Kern.
            if (left.Length == 0) return right.Length == 0 ? 0 : 1;
            if (right.Length == 0) return -1;

            for (int i = 0; i < Math.Max(left.Length, right.Length); i++)
            {
                if (i >= left.Length) return -1;
                if (i >= right.Length) return 1;

                bool leftNumeric = int.TryParse(left[i], out int leftNumber);
                bool rightNumeric = int.TryParse(right[i], out int rightNumber);
                int comparison;

                if (leftNumeric && rightNumeric)
                    comparison = leftNumber.CompareTo(rightNumber);
                else if (leftNumeric != rightNumeric)
                    comparison = leftNumeric ? -1 : 1;
                else
                    comparison = string.Compare(left[i], right[i], StringComparison.OrdinalIgnoreCase);

                if (comparison != 0) return comparison;
            }

            return 0;
        }

        public static async Task<string> DownloadUpdateAsync(
            UpdateInfo update,
            IProgress<DownloadProgressInfo>? progress,
            CancellationToken cancellationToken = default)
        {
            if (!Uri.TryCreate(update.DownloadUrl, UriKind.Absolute, out var downloadUri) ||
                !UpdateFeed.IsTrustedSource(downloadUri))
            {
                throw new InvalidOperationException("Die Update-Adresse ist nicht vertrauenswürdig.");
            }

            if (string.IsNullOrWhiteSpace(update.Sha256) || update.Sha256.Length != 64 ||
                !update.Sha256.All(Uri.IsHexDigit))
                throw new InvalidOperationException("GitHub liefert keine gültige SHA-256-Prüfsumme für dieses Update.");

            var safeAssetName = Path.GetFileName(update.AssetName);
            if (string.IsNullOrWhiteSpace(safeAssetName) ||
                !safeAssetName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Der Dateiname des Updates ist ungültig.");
            }

            // Eindeutiger Dateiname pro Versuch - verhindert, dass ein noch
            // laufender Installer aus einem vorherigen Update-Versuch die Datei
            // für den nächsten Download blockiert ("wird von einem anderen
            // Prozess verwendet").
            var uniqueName = $"{Path.GetFileNameWithoutExtension(safeAssetName)}_{Guid.NewGuid():N}{Path.GetExtension(safeAssetName)}";
            var tempPath = Path.Combine(Path.GetTempPath(), uniqueName);

            using var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("WinVora-UpdateChecker");
            client.Timeout = TimeSpan.FromMinutes(5);

            Logger.Log($"Update-Download startet: {update.DownloadUrl}");

            try
            {
                using var response = await client.GetAsync(
                    downloadUri,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();

                if (!UpdateFeed.IsTrustedTarget(response.RequestMessage?.RequestUri))
                {
                    throw new InvalidOperationException("Das Update wurde auf ein nicht vertrauenswürdiges Downloadziel umgeleitet.");
                }

                var totalBytes = response.Content.Headers.ContentLength ?? -1;
                Logger.Log($"Update-Download: HTTP {(int)response.StatusCode}, Content-Length: {(totalBytes > 0 ? totalBytes.ToString() : "unbekannt")}");

                await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                await using (var fileStream = new FileStream(
                    tempPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    81920,
                    useAsync: true))
                {
                    long totalRead = await CopyWithStallTimeoutAsync(
                        contentStream, fileStream, totalBytes, DownloadStallTimeout, progress, cancellationToken)
                        .ConfigureAwait(false);
                    Logger.Log($"Update-Download abgeschlossen: {totalRead} Bytes -> {tempPath}");
                }

                string actualHash = await VerifySha256Async(
                    tempPath,
                    update.Sha256,
                    cancellationToken).ConfigureAwait(false);

                Logger.Log($"Update-Prüfsumme bestätigt: {actualHash.ToLowerInvariant()}");
                return tempPath;
            }
            catch
            {
                try
                {
                    if (File.Exists(tempPath)) File.Delete(tempPath);
                }
                catch (Exception cleanupException)
                {
                    Logger.LogError("Temporäre Update-Datei konnte nicht gelöscht werden", cleanupException);
                }

                throw;
            }
        }

        internal static async Task<long> CopyWithStallTimeoutAsync(
            Stream source,
            Stream destination,
            long totalBytes,
            TimeSpan stallTimeout,
            IProgress<DownloadProgressInfo>? progress,
            CancellationToken cancellationToken)
        {
            using var stall = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var buffer = new byte[81920];
            long totalRead = 0;
            while (true)
            {
                int bytesRead;
                stall.CancelAfter(stallTimeout);
                try
                {
                    bytesRead = await source.ReadAsync(buffer, stall.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    throw new TimeoutException("Der Update-Download liefert keine Daten mehr.");
                }
                if (bytesRead == 0) return totalRead;

                await destination.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken).ConfigureAwait(false);
                totalRead += bytesRead;
                progress?.Report(new DownloadProgressInfo(totalRead, totalBytes));
            }
        }

        internal static async Task<string> VerifySha256Async(
            string filePath,
            string expectedHash,
            CancellationToken cancellationToken = default)
        {
            await using var verificationStream = File.OpenRead(filePath);
            return await VerifySha256Async(verificationStream, expectedHash, cancellationToken).ConfigureAwait(false);
        }

        private static async Task<string> VerifySha256Async(
            Stream verificationStream,
            string expectedHash,
            CancellationToken cancellationToken)
        {
            string actualHash = Convert.ToHexString(
                await SHA256.HashDataAsync(verificationStream, cancellationToken).ConfigureAwait(false));
            if (!actualHash.Equals(expectedHash, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Die SHA-256-Prüfsumme des Downloads stimmt nicht mit GitHub überein.");
            return actualHash;
        }

        // Startet den heruntergeladenen Installer im komplett stillen Modus
        // (/VERYSILENT) - kein Assistenten-Fenster, keine Klicks nötig. Nur der
        // Windows-UAC-Hinweis für die Admin-Rechte lässt sich nicht umgehen,
        // das ist Windows-Sicherheit, keine Installer-Einstellung.
        // Der Installer übernimmt dank "CloseApplications=yes" automatisch das
        // Schließen von WinVora und aktualisiert die bestehende Installation
        // in-place, und startet WinVora danach automatisch neu.
        //
        // Die Datei bleibt von der letzten Prüfung bis zum Start gegen Änderungen
        // gesperrt, denn der Installer läuft gleich mit Administratorrechten.
        public static async Task RunInstallerAsync(
            UpdateInfo update,
            string installerPath,
            string currentVersion,
            CancellationToken cancellationToken = default)
        {
            await using var guard = new FileStream(
                installerPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
            await VerifySha256Async(guard, update.Sha256, cancellationToken).ConfigureAwait(false);

            SelfUpdateTracker.Default.Begin(new PendingSelfUpdate(
                currentVersion, update.Version, installerPath, DateTime.UtcNow));
            try
            {
                // Wartet auf die Windows-Abfrage und darf die Oberfläche nicht blockieren.
                using Process? started = await Task.Run(() => Process.Start(new ProcessStartInfo
                {
                    FileName = installerPath,
                    Arguments = BuildInstallerArguments(SelfUpdateTracker.InstallerLogPath),
                    UseShellExecute = true
                }), CancellationToken.None).ConfigureAwait(false);
                if (started == null) throw new InvalidOperationException("Der Installer wurde nicht gestartet.");
            }
            catch
            {
                SelfUpdateTracker.Default.Clear();
                throw;
            }
        }

        internal static string BuildInstallerArguments(string logPath) =>
            $"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LOG=\"{logPath}\"";

        public static void CleanupOldDownloads()
        {
            try
            {
                foreach (var file in Directory.EnumerateFiles(Path.GetTempPath(), "WinVora-Setup-*.exe"))
                {
                    try
                    {
                        if (File.GetLastWriteTimeUtc(file) < DateTime.UtcNow.AddDays(-1))
                            File.Delete(file);
                    }
                    catch (Exception ex)
                    {
                        Logger.LogError($"Alte Update-Datei konnte nicht entfernt werden: {file}", ex);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("Alte Update-Downloads konnten nicht geprüft werden", ex);
            }
        }
    }

    // Fortschrittsinformation für den Update-Download. TotalBytes ist -1,
    // falls der Server keine Content-Length mitliefert.
    public readonly record struct DownloadProgressInfo(long BytesReceived, long TotalBytes);
}
