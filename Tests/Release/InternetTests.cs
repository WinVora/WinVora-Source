using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinVora.Tests;

[TestClass]
public sealed class InternetTests
{
    private static readonly DateTime Start = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    [TestMethod]
    public void OneLostCheckIsNoOutageButTwoAre()
    {
        var log = new OutageLog(null);
        Assert.IsFalse(log.Report(Start, true, OutageCause.Internet));
        Assert.IsFalse(log.Report(Start.AddSeconds(20), false, OutageCause.Local));
        Assert.IsTrue(log.Suspicious);
        Assert.IsFalse(log.Report(Start.AddSeconds(24), true, OutageCause.Internet));
        Assert.AreEqual(0, log.Items.Count);

        log.Report(Start.AddSeconds(44), false, OutageCause.Local);
        Assert.IsTrue(log.Report(Start.AddSeconds(48), false, OutageCause.Local));
        Assert.IsNotNull(log.Current);
        Assert.IsTrue(log.Report(Start.AddSeconds(68), true, OutageCause.Internet));
        Outage outage = log.Items.Single();
        Assert.AreEqual((Start.AddSeconds(44), Start.AddSeconds(68), OutageCause.Local), (outage.StartUtc, outage.EndUtc!.Value, outage.Cause));
        Assert.AreEqual(TimeSpan.FromSeconds(68), log.Watched);
    }

    [TestMethod]
    public void StandbyEndsAnOutageAndIsNotWatchedTime()
    {
        var log = new OutageLog(null);
        log.Report(Start, false, OutageCause.Internet);
        log.Report(Start.AddSeconds(4), false, OutageCause.Internet);
        log.Report(Start.AddHours(8), true, OutageCause.Internet);
        Assert.AreEqual(Start.AddSeconds(4), log.Items.Single().EndUtc);
        Assert.AreEqual(TimeSpan.FromSeconds(4), log.Watched);
    }

    [TestMethod]
    public void OutagesSurviveARestartAndCanBeDeleted()
    {
        string path = AppDataPaths.File("outages-" + Guid.NewGuid() + ".json");
        var log = new OutageLog(path);
        log.Report(Start, false, OutageCause.Internet);
        log.Report(Start.AddSeconds(4), false, OutageCause.Internet);
        log.Pause();
        log.Save();
        Assert.AreEqual(1, new OutageLog(path).Items.Count);
        log.Clear();
        Assert.IsNull(new OutageLog(path).SinceUtc);
        File.WriteAllText(path, "{kaputt");
        Assert.AreEqual(0, new OutageLog(path).Items.Count);
    }

    [TestMethod]
    public void TrafficIsSummedPerProgram()
    {
        var merged = AppTraffic.Merge([new("a1", 10, 1), new("b", 50, 0), new("A2", 100, 5), new("", 0, 0)], id => id.Length == 0 ? "" : id[..1]);
        CollectionAssert.AreEqual(new[] { new ProgramTraffic("a", 110, 6), new ProgramTraffic("b", 50, 0) }, merged.ToArray());
    }

    [TestMethod]
    public void DevicePathsBecomeDriveLetters()
    {
        Assert.AreEqual(@"C:\x.exe", ProgramNames.FromDevicePath(@"C:\x.exe"));
        Assert.AreEqual(@"\device\nirgendwo\x.exe", ProgramNames.FromDevicePath(@"\device\nirgendwo\x.exe"));
        Assert.AreEqual("Gibtsnicht", ProgramNames.ForFile(@"C:\fehlt\gibtsnicht.exe"));
    }

    [TestMethod]
    public void SpeedTestAcceptsOnlyEncryptedServers()
    {
        string Json(string address) => $$$"""{"results":[{"urls":{"wss:///ndt/v7/download":"{{{address}}}/d","wss:///ndt/v7/upload":"{{{address}}}/u"}}]}""";
        Assert.AreEqual("example.org", SpeedTestService.ParseServers(Json("wss://example.org")).Download.Host);
        Assert.ThrowsException<SpeedTestBusyException>(() => SpeedTestService.ParseServers(Json("ws://example.org")));
        Assert.ThrowsException<SpeedTestBusyException>(() => SpeedTestService.ParseServers("""{"results":[]}"""));
        Assert.AreEqual((12.5, 80d), SpeedTestService.ReadServer("""{"TCPInfo":{"MinRTT":12500,"BytesReceived":10000000,"ElapsedTime":1000000}}"""));
        Assert.AreEqual((null, null), SpeedTestService.ReadServer("kein json"));
        Assert.AreEqual(8, SpeedTestService.ToMbit(1_000_000, TimeSpan.FromSeconds(1)));
    }

    // Ersatz für M-Lab auf dem eigenen PC, damit kein Test etwas veröffentlicht.
    private static async Task ServeAsync(HttpListener listener, string host, HttpStatusCode locate)
    {
        while (listener.IsListening)
        {
            HttpListenerContext context;
            try { context = await listener.GetContextAsync(); }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException) { return; }
            if (!context.Request.IsWebSocketRequest)
            {
                context.Response.StatusCode = (int)locate;
                if (locate == HttpStatusCode.OK)
                    await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(
                        $$$"""{"results":[{"urls":{"ws:///ndt/v7/download":"ws://{{{host}}}/ndt/v7/download","ws:///ndt/v7/upload":"ws://{{{host}}}/ndt/v7/upload"}}]}"""));
                context.Response.Close();
                continue;
            }
            WebSocket socket = (await context.AcceptWebSocketAsync("net.measurementlab.ndt.v7")).WebSocket;
            Task Say(string text) => socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, default);
            if (context.Request.Url!.AbsolutePath.EndsWith("download"))
            {
                for (int i = 0; i < 20; i++) await socket.SendAsync(new byte[100_000], WebSocketMessageType.Binary, true, default);
                await Say("""{"TCPInfo":{"MinRTT":9000}}""");
            }
            else
            {
                await socket.ReceiveAsync(new byte[1 << 20], default);
                await Say("""{"TCPInfo":{"BytesReceived":5000000,"ElapsedTime":1000000}}""");
            }
            using var limit = new CancellationTokenSource(3000);
            try
            {
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, limit.Token);
                while ((await socket.ReceiveAsync(new byte[1 << 20], limit.Token)).MessageType != WebSocketMessageType.Close) { }
            }
            catch (Exception ex) when (ex is WebSocketException or OperationCanceledException) { }
            socket.Dispose();
        }
    }

    private static async Task<SpeedResult> MeasureAsync(HttpStatusCode locate, List<SpeedProgress> seen)
    {
        var free = new TcpListener(IPAddress.Loopback, 0);
        free.Start();
        string host = $"localhost:{((IPEndPoint)free.LocalEndpoint).Port}";
        free.Stop();
        using var listener = new HttpListener { Prefixes = { $"http://{host}/" } };
        listener.Start();
        _ = ServeAsync(listener, host, locate);
        return await new SpeedTestService("1.0", $"http://{host}/locate").RunAsync(new Collect(seen), new CancellationTokenSource(30000).Token);
    }

    private sealed class Collect(List<SpeedProgress> seen) : IProgress<SpeedProgress>
    {
        public void Report(SpeedProgress value) { lock (seen) seen.Add(value); }
    }

    [TestMethod]
    public async Task SpeedTestMeasuresBothDirections()
    {
        var seen = new List<SpeedProgress>();
        SpeedResult result = await MeasureAsync(HttpStatusCode.OK, seen);
        Assert.IsTrue(result.DownloadMbit > 0);
        Assert.AreEqual(40, result.UploadMbit);
        Assert.AreEqual(9, result.PingMs);
        Assert.IsTrue(seen.Any(item => item.Phase == SpeedPhase.Upload));
    }

    [TestMethod]
    public async Task SpeedTestSaysWhenNoServerIsFree() =>
        await Assert.ThrowsExceptionAsync<SpeedTestBusyException>(() => MeasureAsync(HttpStatusCode.NoContent, []));
}
