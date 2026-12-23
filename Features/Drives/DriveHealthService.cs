using Microsoft.Win32.SafeHandles;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;

namespace WinVora
{
    // Liest nur. Das Laufwerk wird ohne Lese- und Schreibrecht geöffnet, das
    // erlaubt Windows auch ohne Administratorrechte.
    internal static class DriveHealthService
    {
        private const string Scope = @"\\.\root\Microsoft\Windows\Storage";
        private const uint IoctlStorageQueryProperty = 0x002D1400;
        private const int HeaderLength = 48, LogLength = 512;

        public static IReadOnlyList<DriveHealth> Read()
        {
            var drives = new List<DriveHealth>();
            try
            {
                foreach (var row in SystemAccess.Wmi.Query(Scope,
                             "SELECT DeviceId, FriendlyName, MediaType, BusType, HealthStatus, Size FROM MSFT_PhysicalDisk",
                             "DeviceId", "FriendlyName", "MediaType", "BusType", "HealthStatus", "Size"))
                {
                    if (!int.TryParse(row["DeviceId"]?.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out int number)) continue;
                    int bus = ToInt(row["BusType"]) ?? 0, media = ToInt(row["MediaType"]) ?? 0;
                    var drive = new DriveHealth(number, row["FriendlyName"]?.ToString()?.Trim() ?? "",
                        DescribeKind(bus, media), Convert.ToInt64(row["Size"] ?? 0L, CultureInfo.InvariantCulture),
                        ToInt(row["HealthStatus"]) is { } health and <= 2 ? health : null);
                    drives.Add(ReadDevice(drive));
                }
            }
            catch (Exception ex) when (ex is ManagementException or COMException or UnauthorizedAccessException or InvalidCastException or OverflowException)
            {
                Logger.LogErrorOnce("Laufwerkszustand lesen", ex);
            }
            return drives.Count == 0 ? drives : AddReliabilityCounters(drives).OrderBy(drive => drive.Number).ToList();
        }

        // Diese Zähler gibt Windows nur Administratoren. Sie füllen Lücken, zum
        // Beispiel bei SATA-Laufwerken.
        private static List<DriveHealth> AddReliabilityCounters(List<DriveHealth> drives)
        {
            if (!Environment.IsPrivilegedProcess) return drives;
            try
            {
                foreach (var row in SystemAccess.Wmi.Query(Scope,
                             "SELECT DeviceId, Temperature, Wear, PowerOnHours FROM MSFT_StorageReliabilityCounter",
                             "DeviceId", "Temperature", "Wear", "PowerOnHours"))
                {
                    int index = drives.FindIndex(drive =>
                        drive.Number.ToString(CultureInfo.InvariantCulture) == row["DeviceId"]?.ToString());
                    if (index < 0) continue;
                    DriveHealth drive = drives[index];
                    drives[index] = drive with
                    {
                        Temperature = drive.Temperature ?? DriveHealthEvaluator.ValidTemperature(ToInt(row["Temperature"])),
                        // Festplatten melden hier immer 0. Das ist kein Messwert.
                        UsedPercent = drive.UsedPercent ?? (ToInt(row["Wear"]) is > 0 and <= 100 and var wear ? wear : null),
                        PowerOnHours = drive.PowerOnHours ?? (ToInt(row["PowerOnHours"]) is > 0 and var hours ? hours : null)
                    };
                }
            }
            catch (Exception ex) when (ex is ManagementException or COMException or UnauthorizedAccessException)
            {
                Logger.LogErrorOnce("Zuverlässigkeitszähler lesen", ex);
            }
            return drives;
        }

        private static DriveHealth ReadDevice(DriveHealth drive)
        {
            try
            {
                using SafeFileHandle handle = CreateFile($@"\\.\PhysicalDrive{drive.Number}", 0,
                    FileShare.ReadWrite, IntPtr.Zero, FileMode.Open, 0, IntPtr.Zero);
                if (handle.IsInvalid) return drive;

                // StorageDeviceTemperatureProperty: der erste Sensor steht hinter dem Kopf.
                byte[] temperature = new byte[256];
                BitConverter.GetBytes(52).CopyTo(temperature, 0);
                if (DeviceIoControl(handle, IoctlStorageQueryProperty, temperature, 12, temperature, temperature.Length,
                        out int length, IntPtr.Zero) && length >= 40 && BitConverter.ToInt16(temperature, 12) > 0)
                    drive = drive with { Temperature = DriveHealthEvaluator.ValidTemperature(BitConverter.ToInt16(temperature, 26)) };

                // StorageDeviceProtocolSpecificProperty: NVMe, Protokollseite, Seite 2.
                byte[] buffer = new byte[HeaderLength + LogLength];
                int[] query = { 50, 0, 3, 2, 2, 0, 40, LogLength };
                Buffer.BlockCopy(query, 0, buffer, 0, query.Length * sizeof(int));
                if (!DeviceIoControl(handle, IoctlStorageQueryProperty, buffer, buffer.Length, buffer, buffer.Length,
                        out length, IntPtr.Zero)) return drive;
                int offset = 8 + BitConverter.ToInt32(buffer, 24);
                int size = Math.Min(BitConverter.ToInt32(buffer, 28), length - offset);
                return offset < HeaderLength || size < 144
                    ? drive
                    : DriveHealthEvaluator.ApplyNvmeLog(drive, buffer.AsSpan(offset, size));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Logger.LogErrorOnce($"Laufwerkswerte lesen ({drive.Name})", ex);
                return drive;
            }
        }

        private static int? ToInt(object? value) =>
            value == null ? null : (int)Math.Min(int.MaxValue, Convert.ToInt64(value, CultureInfo.InvariantCulture));

        private static string DescribeKind(int bus, int media) => (bus, media) switch
        {
            (17, _) => "NVMe SSD",
            (7, _) => "USB",
            (_, 4) => "SSD",
            (_, 3) => "HDD",
            _ => ""
        };

        [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string name, uint access, FileShare share, IntPtr security,
            FileMode mode, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, int inputLength,
            byte[] output, int outputLength, out int returned, IntPtr overlapped);
    }
}
