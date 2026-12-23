using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private CancellationTokenSource? _networkCheckCancellation;
        private NetworkFacts? _networkFacts;

        private void RenderNetworkCheck()
        {
            NetworkCheckHost.Children.Clear();
            bool running = _networkCheckCancellation != null;
            var content = new StackPanel { Spacing = UiMetrics.SpaceMd };
            content.Children.Add(new TextBlock
            {
                Text = Localization.T("Network.Title"),
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
            });
            content.Children.Add(CreateMutedText(Localization.F("Network.Intro", NetworkCheckService.TestHost)));

            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = UiMetrics.SpaceSm };
            var start = new Button { Content = Localization.T(_networkFacts == null ? "Network.Start" : "Network.Again"), IsEnabled = !running };
            start.Click += async (_, __) => await RunNetworkCheckAsync();
            actions.Children.Add(start);
            if (running)
            {
                var cancel = new Button { Content = Localization.T("Common.Cancel") };
                cancel.Click += (_, __) => _networkCheckCancellation?.Cancel();
                actions.Children.Add(cancel);
                actions.Children.Add(new ProgressRing { Width = 20, Height = 20, IsActive = true, VerticalAlignment = VerticalAlignment.Center });
                TextBlock wait = CreateMutedText(Localization.T("Network.Running"));
                wait.VerticalAlignment = VerticalAlignment.Center;
                AutomationProperties.SetLiveSetting(wait, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
                actions.Children.Add(wait);
            }
            content.Children.Add(actions);
            if (!running && _networkFacts is { } facts) AddNetworkResult(content, facts);
            NetworkCheckHost.Children.Add(CommonUiBuilder.CreateCard(content, RootGrid.Resources, UiMetrics.CardPadding));
        }

        private async Task RunNetworkCheckAsync()
        {
            if (_networkCheckCancellation != null) return;
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_startupCancellation.Token);
            _networkCheckCancellation = cancellation;
            RenderNetworkCheck();
            try { _networkFacts = await NetworkCheckService.RunAsync(cancellation.Token); }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Logger.LogError("Netzwerk prüfen", ex);
                ShowInfo(Localization.T("Network.Failed"), InfoBarSeverity.Error);
            }
            finally { _networkCheckCancellation = null; }
            if (!_startupCancellation.IsCancellationRequested) RenderNetworkCheck();
        }

        private void AddNetworkResult(StackPanel content, NetworkFacts facts)
        {
            NetworkVerdict verdict = NetworkEvaluator.Evaluate(facts);
            var headline = new TextBlock
            {
                Text = Localization.T($"Network.{verdict}"),
                FontSize = 16,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                Foreground = (SolidColorBrush)RootGrid.Resources[verdict switch
                {
                    NetworkVerdict.Fine => "AppSuccessBrush",
                    NetworkVerdict.UnstableLocal or NetworkVerdict.UnstableInternet or NetworkVerdict.SignInPage => "AppWarningBrush",
                    _ => "AppErrorBrush"
                }]
            };
            AutomationProperties.SetLiveSetting(headline, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
            content.Children.Add(headline);
            content.Children.Add(CreateMutedText(Localization.T($"Network.{verdict}Step")));
            if (!facts.HasAdapter) return;

            static string Series(PingSeries series) => series.Answered
                ? Localization.F("Network.PingResult", series.Average, series.LossPercent, series.Jitter)
                : Localization.T("Network.PingNoAnswer");
            var rows = new StackPanel { Spacing = UiMetrics.SpaceSm };
            rows.Children.Add(MakeSystemInfoRow(Localization.T("Network.RowAdapter"), Localization.T(facts.IsWireless ? "Network.Wireless" : "Network.Wired")));
            if (facts.IsWireless)
                rows.Children.Add(MakeSystemInfoRow(Localization.T("Network.RowSignal"),
                    facts.SignalBars is { } bars ? Localization.F("Network.Signal", bars) : Localization.T("Network.NotAvailable")));
            rows.Children.Add(MakeSystemInfoRow(Localization.T("Network.RowRouter"),
                facts.HasGateway ? Series(facts.Gateway) : Localization.T("Network.NoRouter")));
            rows.Children.Add(MakeSystemInfoRow(Localization.T("Network.RowDns"),
                Localization.T(facts.DnsResolves ? "Network.DnsWorks" : "Network.DnsBroken")));
            if (facts.HasDnsServer)
                rows.Children.Add(MakeSystemInfoRow(Localization.T("Network.RowDnsServer"),
                    facts.DnsIsGateway ? Localization.T("Network.DnsIsRouter") : Series(facts.DnsServer)));
            rows.Children.Add(MakeSystemInfoRow(Localization.T("Network.RowInternet"), Localization.T($"Network.Web{facts.Web}")));
            if (facts.Internet.Sent > 0)
                rows.Children.Add(MakeSystemInfoRow(Localization.T("Network.RowInternetPing"), Series(facts.Internet)));
            content.Children.Add(rows);
        }
    }
}
