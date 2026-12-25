using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace WinVora
{
    internal readonly record struct ProcessTime(long Id, long Created, string Name, double CpuSeconds, long PrivateBytes, long TransferBytes = 0);

    // Rechenzeit und Arbeitsspeicher aller Programme in einer einzigen Abfrage. Das kostet
    // nur wenige Millisekunden und braucht keinen Zugriff auf die einzelnen Prozesse.
    internal static class ProcessTimes
    {
        private const int SystemProcessInformation = 5;
        private const int LengthMismatch = unchecked((int)0xC0000004);

        public static List<ProcessTime> Read()
        {
            int size = 1 << 20;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                IntPtr buffer = Marshal.AllocHGlobal(size);
                try
                {
                    int status = NtQuerySystemInformation(SystemProcessInformation, buffer, size, out int needed);
                    if (status == LengthMismatch)
                    {
                        size = Math.Max(size * 2, needed + (1 << 16));
                        continue;
                    }
                    if (status != 0) throw new Win32Exception(RtlNtStatusToDosError(status));
                    return Parse(buffer);
                }
                finally { Marshal.FreeHGlobal(buffer); }
            }
            throw new InvalidOperationException("Die Prozessliste passt in keinen Puffer.");
        }

        // Aufbau von SYSTEM_PROCESS_INFORMATION auf 64-Bit-Windows.
        private static List<ProcessTime> Parse(IntPtr buffer)
        {
            var result = new List<ProcessTime>(256);
            for (IntPtr entry = buffer; ;)
            {
                long id = Marshal.ReadInt64(entry, 80);
                int nameLength = (ushort)Marshal.ReadInt16(entry, 56) / 2;
                IntPtr name = Marshal.ReadIntPtr(entry, 64);
                // Kennung 0 ist der Leerlauf und kein Programm.
                if (id != 0)
                    result.Add(new ProcessTime(id, Marshal.ReadInt64(entry, 32),
                        nameLength > 0 && name != IntPtr.Zero ? Marshal.PtrToStringUni(name, nameLength) : "System",
                        (Marshal.ReadInt64(entry, 40) + Marshal.ReadInt64(entry, 48)) / 1e7, Marshal.ReadInt64(entry, 8),
                        Marshal.ReadInt64(entry, 232) + Marshal.ReadInt64(entry, 240)));
                int next = Marshal.ReadInt32(entry);
                if (next == 0) return result;
                entry += next;
            }
        }

        [DllImport("ntdll.dll")]
        private static extern int NtQuerySystemInformation(int information, IntPtr buffer, int length, out int needed);

        [DllImport("ntdll.dll")]
        private static extern int RtlNtStatusToDosError(int status);
    }
}
