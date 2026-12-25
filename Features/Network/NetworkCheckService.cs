using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace WinVora
{
    /// <summary>
    /// Prüft die Verbindung auf Knopfdruck. Angesprochen werden nur der eigene Router,
    /// der eingetragene DNS-Server und Microsofts Verbindungstest, den auch Windows nutzt.
    /// </summary>
    internal static class NetworkCheckService
    {
        internal const string TestHost = "www.msftconnecttest.com";
        private const string TestAddress = "http://" + TestHost + "/connecttest.txt";
        private const string ExpectedAnswer = "Microsoft Connect Test";
        private const int PingCount = 20, PingPauseMs = 150, PingTimeoutMs = 1000;

        public static async Task<NetworkFacts> RunAsync(CancellationToken token)
        {
            NetworkInterface? adapter = await Task.Run(FindAdapter, token);
            if (adapter == null)
                return new NetworkFacts(false, "", false, null, false, false, PingSeries.None, false, false, PingSeries.None, false, WebCheck.Failed, PingSeries.None);

            IPInterfaceProperties properties = adapter.GetIPProperties();
            bool hasAddress = properties.UnicastAddresses.Any(item => IsUsable(item.Address));
            IPAddress? gateway = properties.GatewayAddresses.Select(item => item.Address)
                .Where(address => !address.Equals(IPAddress.Any) && !address.Equals(IPAddress.IPv6Any))
                .OrderBy(address => address.AddressFamily == AddressFamily.InterNetwork ? 0 : 1).FirstOrDefault();
            IPAddress? dns = properties.DnsAddresses
                .Where(address => !address.IsIPv6SiteLocal)
                .OrderBy(address => address.AddressFamily == AddressFamily.InterNetwork ? 0 : 1).FirstOrDefault();
            bool dnsIsGateway = dns != null && properties.GatewayAddresses.Any(item => item.Address.Equals(dns));

            Task<bool> resolve = Task.Run(ResolvesFresh, token).WaitAsync(TimeSpan.FromSeconds(12), token)
                .ContinueWith(task => { _ = task.Exception; return task.IsCompletedSuccessfully && task.Result; }, CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            Task<WebCheck> web = CheckWebAsync(token);
            Task<PingSeries> gatewayPing = PingAsync(gateway, token);
            Task<PingSeries> dnsPing = dnsIsGateway ? gatewayPing : PingAsync(dns, token);
            Task<PingSeries> internetPing = PingInternetAsync(resolve, token);
            await Task.WhenAll(resolve, web, gatewayPing, dnsPing, internetPing);
            token.ThrowIfCancellationRequested();

            return new NetworkFacts(true, adapter.Name, adapter.NetworkInterfaceType == NetworkInterfaceType.Wireless80211,
                ReadSignalBars(adapter), hasAddress, gateway != null, gatewayPing.Result, dns != null, dnsIsGateway,
                dnsPing.Result, resolve.Result, web.Result, internetPing.Result);
        }

        internal static IPAddress? FindRouter() => FindAdapter()?.GetIPProperties().GatewayAddresses.Select(item => item.Address)
            .Where(address => !address.Equals(IPAddress.Any) && !address.Equals(IPAddress.IPv6Any))
            .OrderBy(address => address.AddressFamily == AddressFamily.InterNetwork ? 0 : 1).FirstOrDefault();

        // Selbst vergebene Adressen (169.254.x.x, fe80::) bedeuten: Der Router hat keine zugeteilt.
        internal static bool IsUsable(IPAddress address) =>
            !IPAddress.IsLoopback(address) && !address.IsIPv6LinkLocal &&
            !(address.AddressFamily == AddressFamily.InterNetwork && address.GetAddressBytes() is [169, 254, ..]);

        private static NetworkInterface? FindAdapter()
        {
            var active = NetworkInterface.GetAllNetworkInterfaces().Where(item => item.OperationalStatus == OperationalStatus.Up &&
                item.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)).ToList();
            // Fragt nur die Routingtabelle ab, dabei wird nichts gesendet.
            if (GetBestInterface(BitConverter.ToUInt32(new byte[] { 1, 0, 0, 1 }), out uint best) == 0 &&
                active.FirstOrDefault(item => GetIndex(item) == best) is { } preferred) return preferred;
            return active.Where(item => item.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211 or
                    NetworkInterfaceType.GigabitEthernet or NetworkInterfaceType.Wwanpp or NetworkInterfaceType.Wwanpp2)
                .OrderByDescending(item => item.GetIPProperties().GatewayAddresses.Count).FirstOrDefault();
        }

        private static uint? GetIndex(NetworkInterface adapter)
        {
            try { return adapter.Supports(NetworkInterfaceComponent.IPv4) ? (uint)adapter.GetIPProperties().GetIPv4Properties().Index : null; }
            catch (NetworkInformationException) { return null; }
        }

        private static async Task<PingSeries> PingAsync(IPAddress? address, CancellationToken token)
        {
            if (address == null) return PingSeries.None;
            var received = new List<double>();
            using var ping = new Ping();
            int sent = 0;
            while (sent < PingCount && !token.IsCancellationRequested)
            {
                sent++;
                var watch = Stopwatch.StartNew();
                try
                {
                    PingReply reply = await ping.SendPingAsync(address, PingTimeoutMs);
                    if (reply.Status == IPStatus.Success)
                        // Windows meldet nur ganze Millisekunden, die eigene Messung ist feiner.
                        received.Add(Math.Min(watch.Elapsed.TotalMilliseconds, reply.RoundtripTime + 1));
                }
                catch (PingException) { }
                // Wer nie antwortet, wird nicht weiter angepingt.
                if (sent == 4 && received.Count == 0) break;
                try { await Task.Delay(PingPauseMs, token); }
                catch (OperationCanceledException) { break; }
            }
            return new PingSeries(sent, received);
        }

        private static async Task<PingSeries> PingInternetAsync(Task<bool> resolve, CancellationToken token)
        {
            if (!await resolve) return PingSeries.None;
            try
            {
                IPAddress[] addresses = await Dns.GetHostAddressesAsync(TestHost, token);
                return await PingAsync(addresses.OrderBy(item => item.AddressFamily == AddressFamily.InterNetwork ? 0 : 1).FirstOrDefault(), token);
            }
            catch (Exception ex) when (ex is SocketException or OperationCanceledException) { return PingSeries.None; }
        }

        private static async Task<WebCheck> CheckWebAsync(CancellationToken token)
        {
            try
            {
                // Eine Umleitung stammt hier immer von einer Anmeldeseite, etwa im Hotel.
                using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(8) };
                using HttpResponseMessage response = await client.GetAsync(TestAddress, HttpCompletionOption.ResponseHeadersRead, token);
                if ((int)response.StatusCode is >= 300 and < 400 or 511) return WebCheck.OtherPage;
                if (!response.IsSuccessStatusCode) return WebCheck.Failed;
                using Stream stream = await response.Content.ReadAsStreamAsync(token);
                var buffer = new byte[256];
                int length = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, token);
                return System.Text.Encoding.ASCII.GetString(buffer, 0, length).Trim() == ExpectedAnswer ? WebCheck.Reachable : WebCheck.OtherPage;
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException) { return WebCheck.Failed; }
        }

        // Umgeht den Zwischenspeicher von Windows, sonst fiele ein DNS-Ausfall nicht auf.
        private static bool ResolvesFresh()
        {
            foreach (ushort type in new ushort[] { 1, 28 })
            {
                int status = DnsQuery(TestHost, type, 0x8, IntPtr.Zero, out IntPtr records, IntPtr.Zero);
                if (records != IntPtr.Zero) DnsRecordListFree(records, 1);
                if (status == 0) return true;
            }
            return false;
        }

        private static int? ReadSignalBars(NetworkInterface adapter)
        {
            if (adapter.NetworkInterfaceType != NetworkInterfaceType.Wireless80211 || !Guid.TryParse(adapter.Id, out Guid id)) return null;
            try
            {
                return Windows.Networking.Connectivity.NetworkInformation.GetConnectionProfiles()
                    .FirstOrDefault(profile => profile.NetworkAdapter?.NetworkAdapterId == id && profile.GetSignalBars() != null)?.GetSignalBars();
            }
            catch (Exception ex)
            {
                Logger.LogErrorOnce("WLAN-Signal lesen", ex);
                return null;
            }
        }

        [DllImport("iphlpapi.dll")]
        private static extern int GetBestInterface(uint destination, out uint index);

        [DllImport("dnsapi.dll", EntryPoint = "DnsQuery_W", CharSet = CharSet.Unicode)]
        private static extern int DnsQuery(string name, ushort type, uint options, IntPtr extra, out IntPtr records, IntPtr reserved);

        [DllImport("dnsapi.dll")]
        private static extern void DnsRecordListFree(IntPtr records, int freeType);
    }
}
