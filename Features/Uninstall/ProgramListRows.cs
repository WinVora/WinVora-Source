using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace WinVora
{
    // Eine Zeile der Programmliste. Der Schlüssel enthält alles, was auf der Karte steht.
    // Ist er unverändert, bleibt die vorhandene Karte beim nächsten Einlesen stehen.
    internal sealed record ProgramListRow(string Key, InstalledProgram Program, bool InstallFolderMissing);

    internal static class ProgramListRows
    {
        // Fragt für jedes Programm die Festplatte ab und gehört deshalb nicht in den UI-Thread.
        public static List<ProgramListRow> Create(IEnumerable<InstalledProgram> programs) =>
            Create(programs, Directory.Exists);

        internal static List<ProgramListRow> Create(IEnumerable<InstalledProgram> programs, Func<string, bool> folderExists) =>
            programs.Select(program =>
            {
                bool missing = false;
                try { missing = LeftoverScanner.GetInstallFolder(program) is { } folder && !folderExists(folder); }
                catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException)
                {
                    Logger.LogErrorOnce("Installationspfad prüfen", ex);
                }
                return new ProgramListRow(BuildKey(program, missing), program, missing);
            }).ToList();

        private static string BuildKey(InstalledProgram program, bool folderMissing) => string.Join('|',
            InstalledProgramsService.BuildProgramIdentity(program), program.DisplayName, program.Publisher,
            program.InstallDate, program.SizeDisplay, program.QuietUninstallString, folderMissing ? "missing" : "present");
    }
}
