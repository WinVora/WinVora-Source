using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;

namespace WinVora
{
    // Reiter „Internet“: Geschwindigkeit, Aussetzer, Verbrauch je Programm und die Verbindungsprüfung.
    public sealed partial class MainWindow
    {
        private const int KeptSpeedTests = 20, ShownOutages = 6, TrafficRows = 8;
        private static readonly TimeSpan OutageInterval = TimeSpan.FromSeconds(20), OutageRetry = TimeSpan.FromSeconds(4);
        private static string SpeedTestPath => AppDataPaths.File("speed-tests.json");

        private readonly StackPanel _internetPanel = new() { Spacing = UiMetrics.SpaceLg, Visibility = Visibility.Collapsed };
        private readonly StackPanel _speedHost = new(), _networkCheckHost = new(), _outageHost = new(), _trafficHost = new();
        private readonly OutageLog _outages = new(AppDataPaths.File("internet-outages.json"));
        private CancellationTokenSource? _speedCancellation, _outageCancellation;
        private List<SpeedResult>? _speedResults;
        private string? _speedErrorKey;
        private ToggleSwitch? _outageToggle;
        private IReadOnlyList<ProgramTraffic>? _traffic;
        private int _trafficDays = 7, _trafficRequest;
        private bool _trafficFailed;

        private void BuildInternetPanel()
        {
            foreach (StackPanel host in new[] { _speedHost, _networkCheckHost, _outageHost, _trafficHost }) _internetPanel.Children.Add(host);
        }

        private async Task RenderInternetAsync()
        {
            _speedResults ??= (await Task.Run(() => JsonFile.Load<List<SpeedResult>>(SpeedTestPath))).OfType<SpeedResult>().ToList();
            RenderSpeedTest();
            RenderOutages();
            RenderTraffic();
            await LoadTrafficAsync();
        }

        // ---- Geschwindigkeit ----
        private void RenderSpeedTest(SpeedProgress? progress = null)
        {
            _speedHost.Children.Clear();
            var content = new StackPanel { Spacing = UiMetrics.SpaceMd };
            content.Children.Add(CreateFeatureHeading(Localization.T("Speed.Title")));
            SpeedResult? last = _speedResults?.LastOrDefault();
            bool running = _speedCancellation != null;
            if (running)
            {
                progress ??= new SpeedProgress(SpeedPhase.Connecting, 0);
                content.Children.Add(progress.Phase == SpeedPhase.Connecting
                    ? CreateMutedText(Localization.T("Speed.Connecting"))
                    : CreateSpeedValues((Localization.T($"Speed.{progress.Phase}"), FormatMbit(progress.Mbit))));
            }
            else if (_speedErrorKey != null) content.Children.Add(CreateMutedText(Localization.T(_speedErrorKey)));
            else if (last != null)
            {
                content.Children.Add(CreateSpeedValues(
                    (Localization.T("Speed.Download"), FormatMbit(last.DownloadMbit)), (Localization.T("Speed.Upload"), FormatMbit(last.UploadMbit)),
                    (Localization.T("Speed.Ping"), last.PingMs is { } ping ? Localization.F("Speed.Milliseconds", ping) : "–")));
                content.Children.Add(CreateMutedText(Localization.F("Speed.Measured", FormatWhen(last.TimeUtc.ToLocalTime()))));
            }
            else content.Children.Add(CreateMutedText(Localization.T("Speed.Intro")));

            Button button;
            if (running)
            {
                button = new Button { Content = Localization.T("Common.Cancel") };
                button.Click += (_, __) => _speedCancellation?.Cancel();
            }
            else
            {
                button = new Button { Content = Localization.T(last == null ? "Speed.Start" : "Speed.Again") };
                button.Click += async (_, __) => await RunSpeedTestAsync();
            }
            AutomationProperties.SetAutomationId(button, "SpeedTestButton");
            content.Children.Add(button);
            SpeedResult[] earlier = running ? [] : (_speedResults ?? []).AsEnumerable().Reverse().Skip(1).Take(3).ToArray();
            if (earlier.Length > 0)
                content.Children.Add(CreateMutedText(Localization.T("Speed.Earlier") + "\n" + string.Join("\n", earlier.Select(item =>
                    Localization.F("Speed.EarlierRow", FormatWhen(item.TimeUtc.ToLocalTime()), FormatMbit(item.DownloadMbit), FormatMbit(item.UploadMbit))))));
            _speedHost.Children.Add(CommonUiBuilder.CreateCard(content));
        }

        private static string FormatMbit(double value) => Localization.F(value >= 10 ? "Speed.Mbit" : "Speed.MbitSmall", value);

        private StackPanel CreateSpeedValues(params (string Label, string Value)[] values)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 36 };
            foreach (var (label, value) in values)
                row.Children.Add(new StackPanel
                {
                    Children =
                    {
                        CreateMutedText(label),
                        new TextBlock { Text = value, Style = GlassMaterial.Style("WinVoraNumberStyle"), FontSize = 30, Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundBrush"] }
                    }
                });
            return row;
        }

        // M-Lab verlangt eine Zustimmung vor der ersten Messung, weil es die Ergebnisse veröffentlicht.
        private async Task<bool> ConfirmSpeedTestAsync()
        {
            if (_settings.SpeedTestAccepted) return true;
            var text = new StackPanel { Spacing = UiMetrics.SpaceMd };
            text.Children.Add(new TextBlock { Text = Localization.T("Speed.ConsentText"), TextWrapping = TextWrapping.Wrap });
            text.Children.Add(new HyperlinkButton { Content = Localization.T("Speed.ConsentLink"), NavigateUri = new Uri(SpeedTestService.PrivacyAddress), Padding = new Thickness(0) });
            ContentDialog dialog = CommonUiBuilder.CreateConfirmation(RootGrid.XamlRoot, Localization.T("Speed.ConsentTitle"),
                text, Localization.T("Speed.ConsentAccept"), Localization.T("Common.Cancel"));
            if (await dialog.ShowThemedAsync() != ContentDialogResult.Primary) return false;
            _settings.SpeedTestAccepted = true;
            _settings.Save();
            return true;
        }

        private async Task RunSpeedTestAsync()
        {
            if (_speedCancellation != null || !await ConfirmSpeedTestAsync() || _speedCancellation != null) return;
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_startupCancellation.Token);
            _speedCancellation = cancellation;
            _speedErrorKey = null;
            RenderSpeedTest();
            try
            {
                var progress = new Progress<SpeedProgress>(value => { if (_speedCancellation == cancellation) RenderSpeedTest(value); });
                SpeedResult result = await Task.Run(() => CreateSpeedTest().RunAsync(progress, cancellation.Token));
                _speedResults = (_speedResults ?? []).Append(result).TakeLast(KeptSpeedTests).ToList();
                JsonFile.Save(SpeedTestPath, _speedResults);
            }
            catch (SpeedTestBusyException) { _speedErrorKey = "Speed.Busy"; }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
            catch (Exception ex) when (ex is HttpRequestException or WebSocketException or OperationCanceledException)
            {
                Logger.Log($"Geschwindigkeitsmessung fehlgeschlagen: {ex.Message}");
                _speedErrorKey = "Speed.Failed";
            }
            catch (Exception ex)
            {
                Logger.LogError("Geschwindigkeit messen", ex);
                _speedErrorKey = "Speed.Failed";
            }
            finally { _speedCancellation = null; }
            if (!_startupCancellation.IsCancellationRequested) RenderSpeedTest();
        }

        private SpeedTestService CreateSpeedTest()
        {
#if WINVORA_UPDATE_TEST
            // Automatische Tests messen gegen einen Server auf demselben PC, damit nichts veröffentlicht wird.
            if (Environment.GetEnvironmentVariable("WINVORA_TEST_SPEED_SERVER") is { Length: > 0 } server) return new SpeedTestService(CurrentVersion, server);
#endif
            return new SpeedTestService(CurrentVersion);
        }

        // ---- Aussetzer ----
        private void ApplyOutageWatch()
        {
            if (!_settings.WatchInternet)
            {
                _outageCancellation?.Cancel();
                _outageCancellation = null;
                return;
            }
            if (_outageCancellation != null) return;
            var cancellation = _outageCancellation = CancellationTokenSource.CreateLinkedTokenSource(_startupCancellation.Token);
            _ = ObserveBackgroundTaskAsync(Task.Run(() => WatchInternetAsync(cancellation)), "Internet beobachten");
        }

        private async Task WatchInternetAsync(CancellationTokenSource owner)
        {
            CancellationToken token = owner.Token;
            var probe = new OutageProbe();
            int checks = 0;
            try
            {
                while (true)
                {
                    var (online, cause) = await probe.CheckAsync(token);
                    bool changed = _outages.Report(DateTime.UtcNow, online, cause);
                    if (changed || ++checks % 15 == 0) _outages.Save();
                    if (changed || checks == 1) DispatcherQueue.TryEnqueue(() => { if (_currentPageKey == "Internet" && !_hiddenInTray) RenderOutages(); });
                    await Task.Delay(_outages.Suspicious ? OutageRetry : OutageInterval, token);
                }
            }
            catch (OperationCanceledException) { }
            finally
            {
                _outages.Pause();
                _outages.Save();
                owner.Dispose();
            }
        }

        private void RenderOutages()
        {
            _outageHost.Children.Clear();
            var content = new StackPanel { Spacing = UiMetrics.SpaceMd };
            var header = new Grid { ColumnSpacing = UiMetrics.SpaceMd };
            header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var texts = new StackPanel { Spacing = 2 };
            texts.Children.Add(CreateFeatureHeading(Localization.T("Outage.Title")));
            texts.Children.Add(CreateMutedText(OutageSentence()));
            header.Children.Add(texts);
            var toggle = new ToggleSwitch { IsOn = _settings.WatchInternet, OnContent = Localization.T("Settings.On"), OffContent = Localization.T("Settings.Off"), MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(toggle, Localization.T("Outage.Setting"));
            AutomationProperties.SetAutomationId(toggle, "OutageToggle");
            toggle.Toggled += (_, __) =>
            {
                bool focused = toggle.FocusState != FocusState.Unfocused;
                _settings.WatchInternet = toggle.IsOn;
                _settings.Save();
                ApplyOutageWatch();
                RenderOutages();
                // Die Kachel ist neu, der Tastaturfokus soll am Schalter bleiben.
                if (focused) _outageToggle?.Focus(FocusState.Programmatic);
            };
            _outageToggle = toggle;
            Grid.SetColumn(toggle, 1);
            header.Children.Add(toggle);
            content.Children.Add(header);

            foreach (Outage outage in _outages.Items.Take(ShownOutages))
            {
                string length = outage.EndUtc is { } end ? FormatLength(end - outage.StartUtc) : Localization.T("Outage.Ongoing");
                DateTime start = outage.StartUtc.ToLocalTime();
                content.Children.Add(MakeSystemInfoRow(start.ToString("g", FeatureCulture) + "  ·  " + length, Localization.T($"Outage.{outage.Cause}")));
            }
            content.Children.Add(CreateMutedText(Localization.F("Outage.Note", NetworkCheckService.TestHost)));
            if (_outages.SinceUtc != null && !_settings.WatchInternet)
                content.Children.Add(CreateActionButton(Localization.T("Outage.Clear"), () => { _outages.Clear(); RenderOutages(); return Task.CompletedTask; }));
            _outageHost.Children.Add(CommonUiBuilder.CreateCard(content));
        }

        private string OutageSentence()
        {
            if (_outages.SinceUtc is not { } since) return Localization.T(_settings.WatchInternet ? "Outage.Starting" : "Outage.Intro");
            IReadOnlyList<Outage> items = _outages.Items;
            string watched = FormatDuration(_outages.Watched);
            return items.Count == 0 ? Localization.F("Outage.None", watched)
                : Localization.F(items.Count == 1 ? "Outage.One" : "Outage.Many", items.Count, watched);
        }

        private static string FormatLength(TimeSpan time) =>
            time.TotalMinutes < 1 ? Localization.F("Boot.Seconds", Math.Max(1, Math.Round(time.TotalSeconds))) : FormatDuration(time);

        // ---- Verbrauch je Programm ----
        private async Task LoadTrafficAsync()
        {
            int request = ++_trafficRequest;
            IReadOnlyList<ProgramTraffic>? traffic = null;
            try { traffic = await AppTraffic.ReadAsync(TimeSpan.FromDays(_trafficDays)); }
            catch (Exception ex) { Logger.LogErrorOnce("Datenverbrauch der Programme lesen", ex); }
            if (request != _trafficRequest) return;
            _traffic = traffic;
            _trafficFailed = traffic == null;
            if (_currentPageKey == "Internet") RenderTraffic();
        }

        private void RenderTraffic()
        {
            // Die Auswahl bleibt stehen, sonst ginge beim Laden der Tastaturfokus verloren.
            if (_trafficHost.Children.Count == 0)
            {
                var frame = new StackPanel { Spacing = UiMetrics.SpaceMd };
                var ranges = new StackPanel { Orientation = Orientation.Horizontal, Spacing = UiMetrics.SpaceMd };
                foreach (int days in new[] { 1, 7, 30 })
                {
                    var button = new RadioButton { GroupName = "TrafficRange", MinWidth = 0, Tag = days, IsChecked = days == _trafficDays };
                    AutomationProperties.SetAutomationId(button, $"TrafficRange{days}");
                    button.Checked += (_, __) =>
                    {
                        _trafficDays = days;
                        _ = ObserveBackgroundTaskAsync(LoadTrafficAsync(), "Datenverbrauch lesen");
                    };
                    ranges.Children.Add(button);
                }
                frame.Children.Add(CreateFeatureHeading(""));
                frame.Children.Add(ranges);
                frame.Children.Add(new StackPanel { Spacing = UiMetrics.SpaceMd });
                _trafficHost.Children.Add(CommonUiBuilder.CreateCard(frame));
            }
            var parts = ((StackPanel)((Border)_trafficHost.Children[0]).Child).Children;
            ((TextBlock)parts[0]).Text = Localization.T("Traffic.Title");
            foreach (RadioButton button in ((StackPanel)parts[1]).Children.OfType<RadioButton>()) button.Content = Localization.T($"Traffic.Days{button.Tag}");
            var body = (StackPanel)parts[2];
            body.Children.Clear();
            if (_traffic is not { Count: > 0 } traffic)
            {
                body.Children.Add(CreateMutedText(Localization.T(_trafficFailed ? "Traffic.Failed" : _traffic == null ? "Common.Loading" : "Traffic.Empty")));
                return;
            }
            body.Children.Add(CreateBarRows(traffic.Take(TrafficRows).Select(item => (item.Name.Length == 0 ? Localization.T("Traffic.Other") : item.Name,
                Localization.F("Traffic.Row", StorageService.FormatBytes((long)item.Received), StorageService.FormatBytes((long)item.Sent)), item.Received + item.Sent))));
            body.Children.Add(CreateMutedText(Localization.T("Traffic.Note")));
        }

        private void StopInternetWatch()
        {
            _outages.Pause();
            _outages.Save();
        }
    }
}
