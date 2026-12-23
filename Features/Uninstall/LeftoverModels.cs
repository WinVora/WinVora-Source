using System;
using System.Collections.Generic;

namespace WinVora
{
    internal enum LeftoverKind { InstallFolder, DataFolder, Shortcut, Autostart, UninstallEntry }

    internal enum LeftoverConfidence { Medium, High }

    // Alles außer "None" wird nur angezeigt und lässt sich in WinVora nicht entfernen.
    internal enum LeftoverBlock { None, NameDiffers, MayStillBeInstalled, NeedsAdministrator }

    /// <param name="Location">Voller Pfad oder Name des Registrierungseintrags.</param>
    /// <param name="ReasonKey">Textschlüssel: Warum gehört der Fund zum Programm?</param>
    internal sealed record Leftover(
        LeftoverKind Kind,
        string Location,
        string ReasonKey,
        LeftoverConfidence Confidence,
        LeftoverBlock Block = LeftoverBlock.None)
    {
        public bool CanRemove => Block == LeftoverBlock.None;
        public bool IsFileSystem => Kind is LeftoverKind.InstallFolder or LeftoverKind.DataFolder or LeftoverKind.Shortcut;
        public bool IsSameItem(Leftover other) =>
            Kind == other.Kind && Location.Equals(other.Location, StringComparison.OrdinalIgnoreCase);
    }

    internal sealed record LeftoverAutostart(string Name, string Command, bool IsPerUser);

    /// <summary>Alles, was die Suche vom PC liest. Tests setzen hier Ordner im Temp-Verzeichnis ein.</summary>
    internal sealed record LeftoverEnvironment(
        IReadOnlyList<string> DataRoots,
        IReadOnlyList<string> StartMenuRoots,
        IReadOnlyList<string> ProtectedFolders,
        IReadOnlyList<string> ForbiddenTrees,
        Func<IReadOnlyList<InstalledProgram>> ReadPrograms,
        Func<IReadOnlyList<LeftoverAutostart>> ReadAutostart,
        Func<string, string?> ReadShortcutTarget);
}
