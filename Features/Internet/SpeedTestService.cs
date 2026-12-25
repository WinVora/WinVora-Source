using System;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace WinVora
{
    internal enum SpeedPhase { Connecting, Download, Upload }

    internal sealed record SpeedProgress(SpeedPhase Phase, double Mbit);

    internal sealed class SpeedResult
    {
        public DateTime TimeUtc { get; set; }
        public double DownloadMbit { get; set; }
        public double UploadMbit { get; set; }
        public double? PingMs { get; set; }
    }

    // M-Lab hat gerade keinen freien Server oder die Tagesgrenze ist erreicht.
    internal sealed class SpeedTestBusyException : Exception { }

    /// <summary>
    /// Geschwindigkeitsmessung mit dem offenen Verfahren ndt7 von Measurement Lab (M-Lab).
    /// M-Lab veröffentlicht jede Messung samt IP-Adresse, deshalb startet sie nur nach Zustimmung.
    /// </summary>
    internal sealed class SpeedTestService
    {
        public const string PrivacyAddress = "https://www.measurementlab.net/privacy/";
        private const string LocateAddress = "https://locate.measurementlab.net/v2/nearest/ndt/ndt7";
        private const string Protocol = "net.measurementlab.ndt.v7";
        private const int LargestMessage = 1 << 20;
        private static readonly TimeSpan ConnectTime = TimeSpan.FromSeconds(10), UploadTime = TimeSpan.FromSeconds(10), LongestTest = TimeSpan.FromSeconds(13);
        private readonly string _locateAddress, _agent;

        public SpeedTestService(string version, string locateAddress = LocateAddress)
        {
            _agent = $"WinVora/{version}";
            _locateAddress = locateAddress;
        }

        public async Task<SpeedResult> RunAsync(IProgress<SpeedProgress> progress, CancellationToken token)
        {
            progress.Report(new SpeedProgress(SpeedPhase.Connecting, 0));
            var (download, upload) = await LocateAsync(token);
            var (downloadMbit, ping) = await DownloadAsync(download, progress, token);
            double uploadMbit = await UploadAsync(upload, progress, token);
            return new SpeedResult { TimeUtc = DateTime.UtcNow, DownloadMbit = downloadMbit, UploadMbit = uploadMbit, PingMs = ping };
        }

        private async Task<(Uri Download, Uri Upload)> LocateAsync(CancellationToken token)
        {
            using var client = new HttpClient { Timeout = ConnectTime };
            client.DefaultRequestHeaders.UserAgent.ParseAdd(_agent);
            using HttpResponseMessage response = await client.GetAsync(_locateAddress, token);
            if (response.StatusCode is HttpStatusCode.NoContent or HttpStatusCode.TooManyRequests) throw new SpeedTestBusyException();
            response.EnsureSuccessStatusCode();
            return ParseServers(await response.Content.ReadAsStringAsync(token));
        }

        internal static (Uri Download, Uri Upload) ParseServers(string json)
        {
            using JsonDocument document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("results", out JsonElement results) || results.GetArrayLength() == 0) throw new SpeedTestBusyException();
            Uri? download = null, upload = null;
            foreach (JsonProperty address in results[0].GetProperty("urls").EnumerateObject())
            {
                // Verschlüsselt, sofern der Server nicht auf diesem PC läuft (Tests).
                if (!Uri.TryCreate(address.Value.GetString(), UriKind.Absolute, out Uri? target) || target.Scheme != "wss" && !target.IsLoopback) continue;
                if (address.Name.EndsWith("/ndt/v7/download", StringComparison.Ordinal)) download = target;
                else if (address.Name.EndsWith("/ndt/v7/upload", StringComparison.Ordinal)) upload = target;
            }
            return download != null && upload != null ? (download, upload) : throw new SpeedTestBusyException();
        }

        private async Task<ClientWebSocket> ConnectAsync(Uri address, CancellationToken token)
        {
            var socket = new ClientWebSocket();
            try
            {
                socket.Options.AddSubProtocol(Protocol);
                socket.Options.SetRequestHeader("User-Agent", _agent);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(ConnectTime);
                await socket.ConnectAsync(address, timeout.Token);
                return socket;
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        private async Task<(double Mbit, double? PingMs)> DownloadAsync(Uri address, IProgress<SpeedProgress> progress, CancellationToken token)
        {
            using ClientWebSocket socket = await ConnectAsync(address, token);
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
            limit.CancelAfter(LongestTest);
            var watch = Stopwatch.StartNew();
            var buffer = new byte[LargestMessage];
            var text = new StringBuilder();
            long bytes = 0;
            double? ping = null;
            TimeSpan reported = TimeSpan.Zero, end = TimeSpan.Zero;
            try
            {
                while (true)
                {
                    ValueWebSocketReceiveResult part = await socket.ReceiveAsync(buffer.AsMemory(), limit.Token);
                    if (part.MessageType == WebSocketMessageType.Close) break;
                    bytes += part.Count;
                    end = watch.Elapsed;
                    if (part.MessageType == WebSocketMessageType.Text)
                    {
                        text.Append(Encoding.UTF8.GetString(buffer, 0, part.Count));
                        if (part.EndOfMessage)
                        {
                            ping = ReadServer(text.ToString()).PingMs ?? ping;
                            text.Clear();
                        }
                    }
                    if (end - reported < TimeSpan.FromMilliseconds(250)) continue;
                    reported = end;
                    progress.Report(new SpeedProgress(SpeedPhase.Download, ToMbit(bytes, end)));
                }
            }
            // Ein abruptes Ende gehört laut ndt7 zum Alltag, das bis dahin Gemessene zählt.
            catch (Exception ex) when (ex is WebSocketException or OperationCanceledException) { }
            token.ThrowIfCancellationRequested();
            if (bytes == 0) throw new WebSocketException("Der Server hat keine Daten geschickt.");
            return (ToMbit(bytes, end), ping);
        }

        private async Task<double> UploadAsync(Uri address, IProgress<SpeedProgress> progress, CancellationToken token)
        {
            using ClientWebSocket socket = await ConnectAsync(address, token);
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
            limit.CancelAfter(LongestTest);
            double received = 0;
            // Nur der Server weiß, was wirklich angekommen ist, der eigene Puffer täuscht.
            Task listen = Task.Run(async () =>
            {
                var buffer = new byte[16384];
                var text = new StringBuilder();
                try
                {
                    while (true)
                    {
                        ValueWebSocketReceiveResult part = await socket.ReceiveAsync(buffer.AsMemory(), limit.Token);
                        if (part.MessageType == WebSocketMessageType.Close) return;
                        text.Append(Encoding.UTF8.GetString(buffer, 0, part.Count));
                        if (!part.EndOfMessage) continue;
                        if (ReadServer(text.ToString()).ReceivedMbit is { } mbit)
                        {
                            Volatile.Write(ref received, mbit);
                            progress.Report(new SpeedProgress(SpeedPhase.Upload, mbit));
                        }
                        text.Clear();
                    }
                }
                catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or ObjectDisposedException) { }
            }, CancellationToken.None);

            var watch = Stopwatch.StartNew();
            long sent = 0;
            var message = new byte[LargestMessage];
            Random.Shared.NextBytes(message);
            int size = 1 << 13;
            try
            {
                while (watch.Elapsed < UploadTime && socket.State == WebSocketState.Open)
                {
                    await socket.SendAsync(message.AsMemory(0, size), WebSocketMessageType.Binary, true, limit.Token);
                    sent += size;
                    if (size < LargestMessage && size < sent / 16) size *= 2;
                }
            }
            catch (Exception ex) when (ex is WebSocketException or OperationCanceledException) { }
            TimeSpan elapsed = watch.Elapsed;
            token.ThrowIfCancellationRequested();
            try
            {
                using var closing = CancellationTokenSource.CreateLinkedTokenSource(token);
                closing.CancelAfter(TimeSpan.FromSeconds(2));
                if (socket.State == WebSocketState.Open) await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, closing.Token);
                await listen.WaitAsync(closing.Token);
            }
            catch (Exception ex) when (ex is WebSocketException or OperationCanceledException) { }
            token.ThrowIfCancellationRequested();
            double server = Volatile.Read(ref received);
            if (server <= 0 && sent == 0) throw new WebSocketException("Der Server hat keine Daten angenommen.");
            return server > 0 ? server : ToMbit(sent, elapsed);
        }

        internal static (double? PingMs, double? ReceivedMbit) ReadServer(string json)
        {
            try
            {
                using JsonDocument document = JsonDocument.Parse(json);
                if (!document.RootElement.TryGetProperty("TCPInfo", out JsonElement info) || info.ValueKind != JsonValueKind.Object) return default;
                double? Get(string name) => info.TryGetProperty(name, out JsonElement value) && value.TryGetDouble(out double number) ? number : null;
                double? ping = Get("MinRTT") is > 0 and { } rtt ? rtt / 1000 : null;
                double? mbit = Get("BytesReceived") is > 0 and { } bytes && Get("ElapsedTime") is > 0 and { } micros ? bytes * 8 / micros : null;
                return (ping, mbit);
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException) { return default; }
        }

        internal static double ToMbit(long bytes, TimeSpan time) => time <= TimeSpan.Zero ? 0 : bytes * 8 / time.TotalSeconds / 1e6;
    }
}
