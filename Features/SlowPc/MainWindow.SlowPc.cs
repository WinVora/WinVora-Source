using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace WinVora
{
    // „Warum ist mein PC langsam?“: ein Klick, ein Satz, ein Knopf. Als Testfunktion gekennzeichnet.
    public sealed partial class MainWindow
    {
        private readonly StackPanel _slowPcHost = new();
        private CancellationTokenSource? _slowPcCancellation;
        private SlowPcFacts? _slowPcFacts;
        private string? _slowPcProgram;

        private void RenderSlowPc()
        {
            _slowPcHost.Children.Clear();
            bool running = _slowPcCancellation != null;
            var content = new StackPanel { Spacing = UiMetrics.SpaceMd };
            var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = UiMetrics.SpaceSm };
            title.Children.Add(CreateFeatureHeading(Localization.T("Slow.Title")));
            title.Children.Add(CommonUiBuilder.CreateStatusBadge(Localization.T("Slow.Badge"), true, RootGrid.Resources));
            content.Children.Add(title);

            if (!running && _slowPcFacts is { } facts) AddSlowVerdict(content, facts);
            else content.Children.Add(CreateMutedText(Localization.T(running ? "Slow.Running" : "Slow.Intro")));

            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = UiMetrics.SpaceSm };
            if (!running && _slowPcFacts is { } done)
            {
                SlowVerdict verdict = SlowPcEvaluator.Evaluate(done);
                if (verdict.Fix != SlowFix.None)
                {
                    Button fix = CreateActionButton(verdict.Fix == SlowFix.CloseProgram
                        ? Localization.F("Slow.Fix.CloseProgram", _slowPcProgram) : Localization.T($"Slow.Fix.{verdict.Fix}"), () => FixSlowPcAsync(verdict));
                    fix.Style = (Style)Application.Current.Resources["WinVoraAccentButtonStyle"];
                    actions.Children.Add(fix);
                }
            }
            var start = new Button { Content = Localization.T(_slowPcFacts == null ? "Slow.Start" : "Slow.Again"), IsEnabled = !running };
            AutomationProperties.SetAutomationId(start, "SlowPcStart");
            start.Click += async (_, __) => await RunSlowPcAsync();
            actions.Children.Add(start);
            if (running) actions.Children.Add(new ProgressRing { Width = 20, Height = 20, IsActive = true, VerticalAlignment = VerticalAlignment.Center });
            content.Children.Add(actions);
            _slowPcHost.Children.Add(CommonUiBuilder.CreateCard(content));
        }

        private void AddSlowVerdict(StackPanel content, SlowPcFacts facts)
        {
            SlowVerdict verdict = SlowPcEvaluator.Evaluate(facts);
            string key = verdict.Program == null && verdict.Cause is (SlowCause.Memory or SlowCause.Disk)
                ? $"Slow.{verdict.Cause}Unknown" : $"Slow.{verdict.Cause}";
            string text = verdict.Cause switch
            {
                SlowCause.Heat => Localization.F(key, facts.CpuTemperature),
                SlowCause.Memory => Localization.F(key, facts.RamPercent, _slowPcProgram, FormatMegabytes((verdict.Program?.Value ?? 0) / 1048576)),
                SlowCause.CpuProgram => Localization.F(key, _slowPcProgram, verdict.Program?.Value),
                SlowCause.CpuMany => Localization.F(key, facts.CpuPercent),
                SlowCause.Disk => Localization.F(key, facts.DiskPercent, _slowPcProgram),
                SlowCause.Gpu => Localization.F(key, facts.GpuPercent),
                SlowCause.DriveFull => Localization.F(key, StorageService.FormatBytes((long)facts.FreeBytes)),
                SlowCause.LongRunning => Localization.F(key, (int)facts.SinceRestart.TotalDays),
                _ => Localization.T(key)
            };
            var sentence = CreateFeatureHeading(text);
            sentence.FontSize = 18;
            sentence.IsTextSelectionEnabled = true;
            AutomationProperties.SetAutomationId(sentence, "SlowPcVerdict");
            AutomationProperties.SetLiveSetting(sentence, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
            content.Children.Add(sentence);
            string disk = facts.DiskPercent is { } load ? Localization.F("Slow.Percent", load) : Localization.T("Network.NotAvailable");
            content.Children.Add(CreateMutedText(Localization.F("Slow.Measured", facts.CpuPercent, facts.RamPercent, disk)));
        }

        private async Task RunSlowPcAsync()
        {
            if (_slowPcCancellation != null) return;
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_startupCancellation.Token);
            _slowPcCancellation = cancellation;
            RenderSlowPc();
            try
            {
                SlowPcFacts facts = await SlowPcService.MeasureAsync(cancellation.Token);
                string? key = SlowPcEvaluator.Evaluate(facts).Program?.Key;
                _slowPcProgram = key == null ? null : await Task.Run(() => ReadProgramLabel(key) ?? key);
                _slowPcFacts = facts;
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Logger.LogError("Langsamen PC untersuchen", ex);
                ShowInfo(Localization.T("Slow.Failed"), InfoBarSeverity.Error);
            }
            finally { _slowPcCancellation = null; }
            if (!_startupCancellation.IsCancellationRequested) RenderSlowPc();
        }

        private async Task FixSlowPcAsync(SlowVerdict verdict)
        {
            switch (verdict.Fix)
            {
                case SlowFix.CloseProgram when verdict.Program is { } program:
                    await CloseSlowProgramAsync(program.Key, _slowPcProgram ?? program.Key);
                    break;
                case SlowFix.ShowProcesses: OpenPage("Processes"); break;
                case SlowFix.ShowUsage: OpenPage("Usage"); break;
                case SlowFix.FreeSpace: OpenPage("Storage"); break;
                case SlowFix.PowerSettings: await OpenAddress("ms-settings:batterysaver")(); break;
                case SlowFix.Restart:
                    if (HasRunningWork) { ShowInfo(Localization.T("Care.Busy"), InfoBarSeverity.Warning); break; }
                    ContentDialog restart = CommonUiBuilder.CreateConfirmation(RootGrid.XamlRoot, Localization.T("Slow.RestartTitle"),
                        Localization.T("Slow.RestartText"), Localization.T("Slow.Fix.Restart"), Localization.T("Common.Cancel"));
                    if (await restart.ShowThemedAsync() == ContentDialogResult.Primary)
                        Process.Start(new ProcessStartInfo("shutdown.exe") { ArgumentList = { "/r", "/t", "0" }, CreateNoWindow = true, UseShellExecute = false })?.Dispose();
                    break;
            }
        }

        // Bittet das Programm, sich zu schließen, wie ein Klick auf das Kreuz. Erzwungen wird nichts,
        // damit es noch nach ungespeicherten Dateien fragen kann.
        private async Task CloseSlowProgramAsync(string key, string label)
        {
            ContentDialog dialog = CommonUiBuilder.CreateConfirmation(RootGrid.XamlRoot, Localization.F("Slow.CloseTitle", label),
                Localization.T("Slow.CloseText"), Localization.T("Slow.CloseConfirm"), Localization.T("Common.Cancel"));
            if (await dialog.ShowThemedAsync() != ContentDialogResult.Primary) return;
            bool closed = await Task.Run(async () =>
            {
                bool asked = false;
                foreach (Process process in Process.GetProcessesByName(key))
                    using (process)
                        try { asked |= process.CloseMainWindow(); }
                        catch (InvalidOperationException) { }
                for (int wait = 0; asked && wait < 16; wait++)
                {
                    await Task.Delay(500);
                    Process[] left = Process.GetProcessesByName(key);
                    foreach (Process process in left) process.Dispose();
                    if (left.Length == 0) return true;
                }
                return false;
            });
            if (closed)
            {
                ShowInfo(Localization.F("Slow.Closed", label), InfoBarSeverity.Success);
                await RunSlowPcAsync();
                return;
            }
            ShowInfo(Localization.F("Slow.StillOpen", label), InfoBarSeverity.Warning);
            OpenPage("Processes");
        }
    }
}
