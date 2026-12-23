using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WinVora;

internal enum ProcessAttentionLevel
{
    Normal,
    Elevated,
    High
}

internal sealed record ProcessUsageItem(
    int ProcessId,
    long StartTimeUtcTicks,
    string Name,
    double CpuPercent,
    long WorkingSetBytes,
    double DiskBytesPerSecond,
    int NetworkConnectionCount,
    ProcessAttentionLevel AttentionLevel,
    double ActivityScore);

internal sealed record ProcessDetails(
    int ProcessId,
    long StartTimeUtcTicks,
    string Name,
    string? FilePath,
    string? Publisher,
    string? Description,
    string? ProductVersion,
    bool CanTerminate);

internal enum ProcessTerminationResult
{
    Terminated,
    AlreadyExited,
    IdentityChanged,
    Protected,
    AccessDenied,
    Failed
}

internal sealed class ProcessAnalysisService
{
    private readonly object _sync = new();
    private Dictionary<ProcessIdentity, RawProcessSample> _previous = [];
    private DateTime _previousCapturedAtUtc;

    public async Task<IReadOnlyList<ProcessUsageItem>> CaptureAsync(CancellationToken cancellationToken)
    {
        RawCapture capture = await Task.Run(() => CaptureRaw(cancellationToken), cancellationToken)
            .ConfigureAwait(false);

        Dictionary<ProcessIdentity, RawProcessSample> previous;
        DateTime previousCapturedAtUtc;
        lock (_sync)
        {
            previous = _previous;
            previousCapturedAtUtc = _previousCapturedAtUtc;
            _previous = capture.Samples.ToDictionary(sample => sample.Identity);
            _previousCapturedAtUtc = capture.CapturedAtUtc;
        }

        double elapsedSeconds = (capture.CapturedAtUtc - previousCapturedAtUtc).TotalSeconds;
        bool hasBaseline = previousCapturedAtUtc != default && elapsedSeconds >= 0.2;
        int processorCount = Math.Max(1, Environment.ProcessorCount);
        var result = new List<ProcessUsageItem>(capture.Samples.Count);

        foreach (RawProcessSample sample in capture.Samples)
        {
            cancellationToken.ThrowIfCancellationRequested();
            double cpu = 0;
            double disk = 0;
            if (hasBaseline && previous.TryGetValue(sample.Identity, out RawProcessSample? old))
            {
                cpu = Math.Clamp(
                    (sample.TotalProcessorTime - old.TotalProcessorTime).TotalSeconds /
                    elapsedSeconds / processorCount * 100d,
                    0,
                    100);
                ulong oldIo = old.ReadTransferBytes + old.WriteTransferBytes;
                ulong newIo = sample.ReadTransferBytes + sample.WriteTransferBytes;
                if (newIo >= oldIo)
                    disk = (newIo - oldIo) / elapsedSeconds;
            }

            ProcessAttentionLevel level = EvaluateAttention(cpu, sample.WorkingSetBytes, disk,
                sample.NetworkConnectionCount);
            double score = CalculateActivityScore(cpu, sample.WorkingSetBytes, disk,
                sample.NetworkConnectionCount);
            result.Add(new ProcessUsageItem(sample.Identity.ProcessId, sample.Identity.StartTimeUtcTicks,
                sample.Name, cpu, sample.WorkingSetBytes, disk, sample.NetworkConnectionCount, level, score));
        }

        return result.OrderByDescending(item => item.ActivityScore).ToArray();
    }

    public async Task<IReadOnlyList<ProcessUsageItem>> CaptureWithWarmupAsync(
        CancellationToken cancellationToken)
    {
        bool needsWarmup;
        lock (_sync) needsWarmup = _previousCapturedAtUtc == default;
        if (!needsWarmup) return await CaptureAsync(cancellationToken).ConfigureAwait(false);

        await CaptureAsync(cancellationToken).ConfigureAwait(false);
        await Task.Delay(TimeSpan.FromMilliseconds(750), cancellationToken).ConfigureAwait(false);
        return await CaptureAsync(cancellationToken).ConfigureAwait(false);
    }

    public void ResetBaseline()
    {
        lock (_sync)
        {
            _previous.Clear();
            _previousCapturedAtUtc = default;
        }
    }

    public static async Task<ProcessDetails?> GetDetailsAsync(
        int processId,
        long startTimeUtcTicks,
        CancellationToken cancellationToken)
    {
        return await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                using Process process = Process.GetProcessById(processId);
                long actualStart = GetStartTimeUtcTicks(process);
                if (actualStart != startTimeUtcTicks) return null;

                string name = SafeProcessName(process, processId);
                string? path = null;
                string? publisher = null;
                string? description = null;
                string? version = null;
                try
                {
                    path = process.MainModule?.FileName;
                    if (!string.IsNullOrWhiteSpace(path))
                    {
                        FileVersionInfo info = FileVersionInfo.GetVersionInfo(path);
                        publisher = NullIfWhiteSpace(info.CompanyName);
                        description = NullIfWhiteSpace(info.FileDescription);
                        version = NullIfWhiteSpace(info.ProductVersion);
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception
                                           or NotSupportedException)
                {
                    Logger.LogErrorOnce($"Prozessdetails nicht zugreifbar: {name} ({processId})", ex);
                }

                return new ProcessDetails(processId, actualStart, name, path, publisher, description, version,
                    CanTerminateProcess(processId, name, Environment.ProcessId));
            }
            catch (ArgumentException)
            {
                return null;
            }
        }, cancellationToken).ConfigureAwait(false);
    }

    public static async Task<ProcessTerminationResult> TerminateAsync(
        ProcessDetails details,
        CancellationToken cancellationToken)
    {
        if (!details.CanTerminate || !CanTerminateProcess(details.ProcessId, details.Name, Environment.ProcessId))
            return ProcessTerminationResult.Protected;

        try
        {
            using Process process = Process.GetProcessById(details.ProcessId);
            if (GetStartTimeUtcTicks(process) != details.StartTimeUtcTicks)
                return ProcessTerminationResult.IdentityChanged;
            process.Kill(entireProcessTree: false);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            return ProcessTerminationResult.Terminated;
        }
        catch (ArgumentException)
        {
            return ProcessTerminationResult.AlreadyExited;
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 5)
        {
            return ProcessTerminationResult.AccessDenied;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ProcessTerminationResult.Failed;
        }
        catch (Exception ex)
        {
            Logger.LogError($"Prozess beenden: {details.Name} ({details.ProcessId})", ex);
            return ProcessTerminationResult.Failed;
        }
    }

    internal static ProcessAttentionLevel EvaluateAttention(
        double cpuPercent,
        long workingSetBytes,
        double diskBytesPerSecond,
        int networkConnectionCount)
    {
        const long gib = 1024L * 1024 * 1024;
        const double mib = 1024d * 1024;
        if (cpuPercent >= 50 || workingSetBytes >= 3 * gib || diskBytesPerSecond >= 80 * mib ||
            networkConnectionCount >= 80)
            return ProcessAttentionLevel.High;
        if (cpuPercent >= 15 || workingSetBytes >= gib || diskBytesPerSecond >= 10 * mib ||
            networkConnectionCount >= 30)
            return ProcessAttentionLevel.Elevated;
        return ProcessAttentionLevel.Normal;
    }

    internal static bool CanTerminateProcess(int processId, string processName, int currentProcessId)
    {
        if (processId <= 4 || processId == currentProcessId || string.IsNullOrWhiteSpace(processName))
            return false;

        string normalized = Path.GetFileNameWithoutExtension(processName).Trim();
        return !ProtectedProcessNames.Contains(normalized);
    }

    private static readonly HashSet<string> ProtectedProcessNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "System", "Registry", "Idle", "Secure System", "Memory Compression",
        "smss", "csrss", "wininit", "services", "lsass", "winlogon",
        "svchost", "fontdrvhost", "dwm", "audiodg", "sihost", "taskhostw"
    };

    private static double CalculateActivityScore(double cpu, long ram, double disk, int connections)
    {
        double ramGiB = ram / (1024d * 1024 * 1024);
        double diskMiB = disk / (1024d * 1024);
        return cpu * 2 + ramGiB * 4 + Math.Min(diskMiB, 200) + Math.Min(connections, 50) * 0.2;
    }

    private static RawCapture CaptureRaw(CancellationToken cancellationToken)
    {
        DateTime capturedAt = DateTime.UtcNow;
        IReadOnlyDictionary<int, int> connections = TcpConnectionCounter.GetCounts();
        var samples = new List<RawProcessSample>();
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    int pid = process.Id;
                    long startTicks = GetStartTimeUtcTicks(process);
                    if (startTicks == 0) continue;
                    IO_COUNTERS io = default;
                    try { NativeMethods.GetProcessIoCounters(process.Handle, out io); }
                    catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
                    {
                        // Geschützte Windows-Prozesse verweigern diese Momentaufnahme regulär.
                        // Das ist kein Anwendungsfehler und darf das Protokoll nicht fluten.
                    }

                    samples.Add(new RawProcessSample(
                        new ProcessIdentity(pid, startTicks),
                        SafeProcessName(process, pid),
                        process.TotalProcessorTime,
                        process.WorkingSet64,
                        io.ReadTransferCount,
                        io.WriteTransferCount,
                        connections.TryGetValue(pid, out int count) ? count : 0));
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception
                                           or NotSupportedException)
                {
                    // Prozesse können genau während der Momentaufnahme enden oder geschützt sein.
                }
            }
        }
        return new RawCapture(capturedAt, samples);
    }

    private static long GetStartTimeUtcTicks(Process process)
    {
        try { return process.StartTime.ToUniversalTime().Ticks; }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception
                                   or NotSupportedException) { return 0; }
    }

    private static string SafeProcessName(Process process, int processId)
    {
        try { return process.ProcessName; }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        { return $"PID {processId}"; }
    }

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed record RawCapture(DateTime CapturedAtUtc, IReadOnlyList<RawProcessSample> Samples);
    private sealed record ProcessIdentity(int ProcessId, long StartTimeUtcTicks);
    private sealed record RawProcessSample(
        ProcessIdentity Identity,
        string Name,
        TimeSpan TotalProcessorTime,
        long WorkingSetBytes,
        ulong ReadTransferBytes,
        ulong WriteTransferBytes,
        int NetworkConnectionCount);

    [StructLayout(LayoutKind.Sequential)]
    private struct IO_COUNTERS
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    private static class NativeMethods
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetProcessIoCounters(IntPtr processHandle, out IO_COUNTERS ioCounters);
    }

    private static class TcpConnectionCounter
    {
        private const int AfInet = 2;
        private const int AfInet6 = 23;
        private const int OwnerPidAll = 5;
        private const int ErrorInsufficientBuffer = 122;

        public static IReadOnlyDictionary<int, int> GetCounts()
        {
            var counts = new Dictionary<int, int>();
            TryReadTable(AfInet, Marshal.SizeOf<MibTcpRowOwnerPid>(), row =>
                Marshal.PtrToStructure<MibTcpRowOwnerPid>(row).OwningPid, counts);
            TryReadTable(AfInet6, Marshal.SizeOf<MibTcp6RowOwnerPid>(), row =>
                Marshal.PtrToStructure<MibTcp6RowOwnerPid>(row).OwningPid, counts);
            return counts;
        }

        private static void TryReadTable(
            int addressFamily,
            int rowSize,
            Func<IntPtr, uint> getPid,
            Dictionary<int, int> counts)
        {
            IntPtr buffer = IntPtr.Zero;
            try
            {
                int size = 0;
                int first = GetExtendedTcpTable(IntPtr.Zero, ref size, true, addressFamily, OwnerPidAll, 0);
                if (first != ErrorInsufficientBuffer || size <= 0) return;
                buffer = Marshal.AllocHGlobal(size);
                if (GetExtendedTcpTable(buffer, ref size, true, addressFamily, OwnerPidAll, 0) != 0) return;
                int rows = Marshal.ReadInt32(buffer);
                IntPtr current = IntPtr.Add(buffer, sizeof(uint));
                for (int index = 0; index < rows; index++)
                {
                    int pid = unchecked((int)getPid(current));
                    if (pid > 0) counts[pid] = counts.GetValueOrDefault(pid) + 1;
                    current = IntPtr.Add(current, rowSize);
                }
            }
            catch (Exception ex)
            {
                Logger.LogErrorOnce($"TCP-Verbindungen lesen (AF {addressFamily})", ex);
            }
            finally
            {
                if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
            }
        }

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern int GetExtendedTcpTable(
            IntPtr table,
            ref int size,
            [MarshalAs(UnmanagedType.Bool)] bool order,
            int addressFamily,
            int tableClass,
            uint reserved);

        [StructLayout(LayoutKind.Sequential)]
        private struct MibTcpRowOwnerPid
        {
            public uint State;
            public uint LocalAddress;
            public uint LocalPort;
            public uint RemoteAddress;
            public uint RemotePort;
            public uint OwningPid;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MibTcp6RowOwnerPid
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
            public byte[] LocalAddress;
            public uint LocalScopeId;
            public uint LocalPort;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
            public byte[] RemoteAddress;
            public uint RemoteScopeId;
            public uint RemotePort;
            public uint State;
            public uint OwningPid;
        }
    }
}
