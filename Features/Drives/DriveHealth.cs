using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace WinVora
{
    internal enum DriveHealthState { Unknown, Healthy, Warning, Critical }

    internal enum DriveIssue { None, FailurePredicted, SpareLow, ReadOnly, Worn, Hot, WindowsWarning }

    // null heißt immer: Das Laufwerk oder Windows liefert den Wert nicht.
    internal sealed record DriveHealth(
        int Number,
        string Name,
        string Kind,
        long SizeBytes,
        int? WindowsHealth,
        double? Temperature = null,
        double? UsedPercent = null,
        double? SparePercent = null,
        double? SpareThreshold = null,
        double? PowerOnHours = null,
        byte? NvmeWarnings = null)
    {
        public double? RemainingLife => UsedPercent is { } used ? Math.Clamp(100 - used, 0, 100) : null;
    }

    internal static class DriveHealthEvaluator
    {
        public const double HotTemperature = 70;
        public const double WornRemainingLife = 10;

        // Nur eindeutige Signale zählen. Ohne Angaben bleibt der Zustand unbekannt.
        public static (DriveHealthState State, DriveIssue Issue) Evaluate(DriveHealth drive)
        {
            byte flags = drive.NvmeWarnings ?? 0;
            if (drive.WindowsHealth == 2 || (flags & 0x04) != 0) return (DriveHealthState.Critical, DriveIssue.FailurePredicted);
            if ((flags & 0x08) != 0) return (DriveHealthState.Critical, DriveIssue.ReadOnly);
            if ((flags & 0x01) != 0 || (drive.SparePercent is { } spare && drive.SpareThreshold is > 0 and var limit && spare < limit))
                return (DriveHealthState.Critical, DriveIssue.SpareLow);
            if (drive.RemainingLife is <= WornRemainingLife) return (DriveHealthState.Warning, DriveIssue.Worn);
            if ((flags & 0x02) != 0 || drive.Temperature >= HotTemperature) return (DriveHealthState.Warning, DriveIssue.Hot);
            if (drive.WindowsHealth == 1) return (DriveHealthState.Warning, DriveIssue.WindowsWarning);
            return drive.WindowsHealth == 0 || drive.NvmeWarnings == 0
                ? (DriveHealthState.Healthy, DriveIssue.None)
                : (DriveHealthState.Unknown, DriveIssue.None);
        }

        // SMART-Protokollseite 2 nach der NVMe-Spezifikation.
        public static DriveHealth ApplyNvmeLog(DriveHealth drive, ReadOnlySpan<byte> log)
        {
            if (log.Length < 144) return drive;
            // Manche Gehäuse antworten mit einer leeren Seite. Das sind keine Messwerte.
            if (log[..144].IndexOfAnyExcept((byte)0) < 0 || log[..144].IndexOfAnyExcept((byte)0xFF) < 0) return drive;
            ulong hours = BinaryPrimitives.ReadUInt64LittleEndian(log[128..]);
            return drive with
            {
                NvmeWarnings = log[0],
                Temperature = ToCelsius(BinaryPrimitives.ReadUInt16LittleEndian(log[1..])) ?? drive.Temperature,
                SparePercent = log[3] <= 100 ? log[3] : null,
                SpareThreshold = log[4] <= 100 ? log[4] : null,
                UsedPercent = log[5],
                PowerOnHours = hours is > 0 and < 1_000_000 ? hours : drive.PowerOnHours
            };
        }

        public static double? ToCelsius(int kelvin) => ValidTemperature(kelvin - 273);

        public static double? ValidTemperature(double? celsius) => celsius is > 0 and < 120 ? celsius : null;
    }
}
