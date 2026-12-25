using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace WinVora
{
    // Öffnet kurz eine Verbindung zu Microsofts Verbindungstest und schließt sie wieder,
    // ohne etwas zu senden. Bei einem Fehler zeigt der Router, auf welcher Seite er liegt.
    internal sealed class OutageProbe
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);
        private IPAddress[] _addresses = [];

        public async Task<(bool Online, OutageCause Cause)> CheckAsync(CancellationToken token)
        {
            if (await ConnectAsync(token)) return (true, OutageCause.Internet);
            token.ThrowIfCancellationRequested();
            IPAddress? router = NetworkCheckService.FindRouter();
            return (false, router != null && await AnswersAsync(router) ? OutageCause.Internet : OutageCause.Local);
        }

        private async Task<bool> ConnectAsync(CancellationToken token)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(Timeout);
            try
            {
                if (_addresses.Length == 0) _addresses = await Dns.GetHostAddressesAsync(NetworkCheckService.TestHost, timeout.Token);
                using var client = new TcpClient();
                await client.ConnectAsync(_addresses, 80, timeout.Token);
                return true;
            }
            catch (Exception ex) when (ex is SocketException or OperationCanceledException)
            {
                // Vielleicht ist nur die gemerkte Adresse veraltet.
                _addresses = [];
                return false;
            }
        }

        private static async Task<bool> AnswersAsync(IPAddress address)
        {
            try
            {
                using var ping = new Ping();
                return (await ping.SendPingAsync(address, 1500)).Status == IPStatus.Success;
            }
            catch (PingException) { return false; }
        }
    }
}
