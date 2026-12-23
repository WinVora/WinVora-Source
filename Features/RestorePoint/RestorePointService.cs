using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Threading;

namespace WinVora
{
    internal enum RestorePointResult { Created, RecentPointExists, ProtectionOff, Cancelled, Failed }

    internal static class RestorePointEvaluator
    {
        private const uint ServiceDisabled = 1058;
        public const int DefaultFrequencyMinutes = 24 * 60;

        // Windows legt innerhalb der Sperrfrist keinen neuen Punkt an, meldet
        // aber trotzdem Erfolg. Deshalb zählt nur, ob wirklich einer dazukam.
        public static RestorePointResult Evaluate(uint returnCode, uint sequenceBefore, uint sequenceAfter)
        {
            if (returnCode == ServiceDisabled) return RestorePointResult.ProtectionOff;
            if (returnCode != 0) return RestorePointResult.Failed;
            return sequenceAfter > sequenceBefore ? RestorePointResult.Created : RestorePointResult.RecentPointExists;
        }

        public static bool IsWithinFrequency(DateTime? lastPointUtc, DateTime nowUtc, int frequencyMinutes) =>
            lastPointUtc is { } last && last <= nowUtc && nowUtc - last < TimeSpan.FromMinutes(frequencyMinutes);

        public static int ToExitCode(RestorePointResult result) => result switch
        {
            RestorePointResult.Created => 0,
            RestorePointResult.RecentPointExists => 10,
            RestorePointResult.ProtectionOff => 11,
            _ => 1
        };

        public static RestorePointResult FromExitCode(int exitCode) => exitCode switch
        {
            0 => RestorePointResult.Created,
            10 => RestorePointResult.RecentPointExists,
            11 => RestorePointResult.ProtectionOff,
            ElevatedActionService.UserCancelledExitCode => RestorePointResult.Cancelled,
            _ => RestorePointResult.Failed
        };
    }

    // Läuft nur im erhöhten Hilfsprozess. Schaltet den Systemschutz nie ein und
    // ändert auch die Windows-Sperre zwischen zwei Punkten nicht.
    internal static class RestorePointService
    {
        private const string Scope = @"\\.\root\default";
        private const string SettingsKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore";
        private const string PolicyKey = @"SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore";
        private const string Description = "WinVora";
        private const uint ModifySettings = 12;
        private const uint BeginSystemChange = 100;

        public static RestorePointResult Create()
        {
            if (ReadNumber(PolicyKey, "DisableSR") == 1 || ReadNumber(SettingsKey, "RPSessionInterval") == 0)
                return RestorePointResult.ProtectionOff;

            var (before, lastUtc) = ReadLatest();
            int frequency = ReadNumber(SettingsKey, "SystemRestorePointCreationFrequency")
                ?? RestorePointEvaluator.DefaultFrequencyMinutes;
            if (RestorePointEvaluator.IsWithinFrequency(lastUtc, DateTime.UtcNow, frequency))
                return RestorePointResult.RecentPointExists;

            using var restore = new ManagementClass(new ManagementScope(Scope), new ManagementPath("SystemRestore"), null);
            using ManagementBaseObject parameters = restore.GetMethodParameters("CreateRestorePoint");
            parameters["Description"] = Description;
            parameters["RestorePointType"] = ModifySettings;
            parameters["EventType"] = BeginSystemChange;
            using ManagementBaseObject output = restore.InvokeMethod("CreateRestorePoint", parameters,
                new InvokeMethodOptions { Timeout = TimeSpan.FromMinutes(5) });
            uint code = Convert.ToUInt32(output["ReturnValue"]);

            uint after = before;
            // Der neue Punkt erscheint manchmal erst kurz danach in der Liste.
            for (int attempt = 0; code == 0 && attempt < 5; attempt++)
            {
                after = ReadLatest().Sequence;
                if (after > before) break;
                Thread.Sleep(1000);
            }
            Logger.Log($"Wiederherstellungspunkt: Rückgabewert {code}, Nummer vorher {before}, nachher {after}.");
            return RestorePointEvaluator.Evaluate(code, before, after);
        }

        private static (uint Sequence, DateTime? CreatedUtc) ReadLatest()
        {
            uint sequence = 0;
            DateTime? created = null;
            using var searcher = new ManagementObjectSearcher(Scope, "SELECT SequenceNumber, CreationTime FROM SystemRestore");
            using ManagementObjectCollection points = searcher.Get();
            foreach (ManagementBaseObject point in points)
            {
                using (point)
                {
                    uint number = Convert.ToUInt32(point["SequenceNumber"]);
                    if (number <= sequence) continue;
                    sequence = number;
                    try { created = ManagementDateTimeConverter.ToDateTime(point["CreationTime"]?.ToString()).ToUniversalTime(); }
                    catch (Exception ex) when (ex is ArgumentException or FormatException) { created = null; }
                }
            }
            return (sequence, created);
        }

        private static int? ReadNumber(string path, string name)
        {
            using RegistryKey root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using RegistryKey? key = root.OpenSubKey(path);
            return key?.GetValue(name) as int?;
        }
    }
}
