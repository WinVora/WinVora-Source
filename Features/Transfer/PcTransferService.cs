using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace WinVora
{
    internal static class PcTransferService
    {
        private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(90);

        public static async Task<PcTransferData> CollectAsync(CancellationToken cancellationToken)
        {
            string folder = Path.Combine(Path.GetTempPath(), $"WinVora-Umzug-{Guid.NewGuid():N}");
            Directory.CreateDirectory(folder);
            try
            {
                string file = Path.Combine(folder, "winget.json");
                Task<string> listTask = RunAsync(cancellationToken, "list", "--accept-source-agreements", "--disable-interactivity");
                Task<string> exportTask = RunAsync(cancellationToken, "export", "-o", file, "--accept-source-agreements", "--disable-interactivity");
                await Task.WhenAll(listTask, exportTask).ConfigureAwait(false);
                var packages = ParseWingetExport(await File.ReadAllTextAsync(file, cancellationToken).ConfigureAwait(false));
                var installed = InstalledProgramsService.GetInstalledPrograms(resolveIcons: false);
                return Combine(packages, await listTask, installed, DateTime.UtcNow);
            }
            finally
            {
                try { Directory.Delete(folder, recursive: true); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Logger.LogError("Temporären Umzugsordner entfernen", ex);
                }
            }
        }

        public static async Task<HashSet<string>> GetInstalledIdsAsync(
            IEnumerable<TransferProgram> programs, CancellationToken cancellationToken)
        {
            string list = await RunAsync(cancellationToken, "list", "--accept-source-agreements", "--disable-interactivity").ConfigureAwait(false);
            programs = programs.ToList();
            var names = FindNames(list, programs.Select(program => program.Id));
            return programs.Where(program => names.ContainsKey(program.Id)).Select(program => program.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        internal static List<(string Id, string Source)> ParseWingetExport(string json)
        {
            var result = new List<(string, string)>();
            using var document = JsonDocument.Parse(json);
            foreach (JsonElement source in document.RootElement.GetProperty("Sources").EnumerateArray())
            {
                string name = source.GetProperty("SourceDetails").GetProperty("Name").GetString() ?? "";
                foreach (JsonElement package in source.GetProperty("Packages").EnumerateArray())
                {
                    string? id = package.GetProperty("PackageIdentifier").GetString();
                    if (PcTransferFile.IsValidPackage(id, name)) result.Add((id!, name));
                }
            }
            return result;
        }

        internal static PcTransferData Combine(IReadOnlyList<(string Id, string Source)> packages, string wingetList,
            IEnumerable<InstalledProgram> installed, DateTime nowUtc)
        {
            Dictionary<string, string> names = FindNames(wingetList, packages.Select(package => package.Id));
            var programs = packages
                .Select(package => new TransferProgram(package.Id, names.GetValueOrDefault(package.Id, package.Id), package.Source))
                .OrderBy(program => program.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            var covered = programs.Select(program => program.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var manual = installed
                .Where(program => !covered.Contains(program.DisplayName.Trim()))
                .Select(program => new ManualProgram(program.DisplayName.Trim(), program.Version, program.Publisher))
                .DistinctBy(program => program.Name, StringComparer.OrdinalIgnoreCase)
                .OrderBy(program => program.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            return new PcTransferData(nowUtc, programs, manual, null);
        }

        // Die Spaltenbreiten und Überschriften wechseln je nach Sprache und Inhalt.
        // Paket-IDs enthalten nie Leerzeichen, deshalb genügt ein Blick auf die
        // Wörter: Vor der ID steht der Name, am Zeilenende die Quelle.
        internal static Dictionary<string, string> FindNames(string wingetList, IEnumerable<string> ids)
        {
            var wanted = ids.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string rawLine in wingetList.Split('\n'))
            {
                string line = rawLine.TrimEnd();
                line = line[(line.LastIndexOf('\r') + 1)..];
                string source = line[(line.LastIndexOf(' ') + 1)..];
                if (source is not ("winget" or "msstore")) continue;

                // Von rechts suchen: Der Name kann selbst wie die ID aussehen.
                int end = line.Length - source.Length;
                while (end > 0)
                {
                    int stop = end;
                    while (stop > 0 && line[stop - 1] == ' ') stop--;
                    int start = stop;
                    while (start > 0 && line[start - 1] != ' ') start--;
                    if (start == 0) break;
                    string word = line[start..stop];
                    if (wanted.Contains(word))
                    {
                        result.TryAdd(word, line[..start].Trim());
                        break;
                    }
                    end = start;
                }
            }
            return result;
        }

        private static async Task<string> RunAsync(CancellationToken cancellationToken, params string[] arguments)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "winget",
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            foreach (string argument in arguments) startInfo.ArgumentList.Add(argument);
            var result = await SystemAccess.ProcessRunner.RunAsync(startInfo, CommandTimeout, cancellationToken).ConfigureAwait(false);
            if (result.TimedOut) throw new TimeoutException($"winget {arguments[0]} hat nicht rechtzeitig geantwortet.");
            if (result.ExitCode != 0)
                throw new InvalidOperationException($"winget {arguments[0]} wurde mit Code 0x{unchecked((uint)result.ExitCode):X8} beendet.");
            return result.StandardOutput;
        }
    }
}
