using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace WinVora
{
    // Startzeit des PCs auf der Übersicht, Einzelheiten stehen im Dialog dahinter.
    public sealed partial class MainWindow
    {
        private const int KeptStartupLoads = 10, ShownStarts = 10;
        private static string StartupLoadPath => AppDataPaths.File("startup-load.json");

        private BootSummary? _bootSummary;
        private bool _bootLoaded, _bootDialogOpen;
        private Timer? _startupLoadTimer;

        private void OpenBootDetails() => _ = ObserveBackgroundTaskAsync(ShowBootDetailsAsync(), "Startzeit anzeigen");

        private async Task LoadBootTimeAsync()
        {
            try { _bootSummary = await Task.Run(BootTimeService.Read, _startupCancellation.Token); }
            catch (OperationCanceledException) { return; }
            catch (Exception ex) { Logger.LogErrorOnce("Startzeit lesen", ex); }
            _bootLoaded = true;
            UpdateBootCard();
        }

        private void UpdateBootCard()
        {
            LblDashBoot.Text = Localization.T("Boot.Title");
            DashBootText.Text = !_bootLoaded ? Localization.T("Common.Loading") : BootSentence(_bootSummary);
        }

        private static string BootSentence(BootSummary? summary)
        {
            if (summary == null) return Localization.T("Boot.Unavailable");
            string now = FormatSeconds(summary.Latest.TotalSeconds);
            if (summary.Trend is BootTrend.Slower or BootTrend.Faster) return Localization.F($"Boot.{summary.Trend}", now);
            if (summary.Usual is not { } usual) return Localization.F("Boot.Plain", now);
            return Math.Abs(summary.Latest.TotalSeconds - usual) < Math.Max(2, usual * 0.15)
                ? Localization.F("Boot.AsUsual", now)
                : Localization.F("Boot.Different", now, FormatSeconds(usual));
        }

        private static string FormatSeconds(double seconds) => Localization.F("Boot.Seconds", Math.Round(seconds));

        // Misst einmal kurz nach der Anmeldung, welche Programme den PC beschäftigen.
        private void ScheduleStartupLoad() => _ = ObserveBackgroundTaskAsync(Task.Run(() =>
        {
            if (StartupLoadEvaluator.FindSignIn(ProcessTimes.Read()) is not { } signIn ||
                StartupLoadEvaluator.DelayUntilMeasure(signIn, DateTime.UtcNow) is not { } delay) return;
            _startupLoadTimer = new Timer(_ =>
            {
                try
                {
                    StartupLoad load = StartupLoadEvaluator.Measure(ProcessTimes.Read(), signIn);
                    foreach (StartupProgram program in load.Programs) program.Label = ReadProgramLabel(program.Key) ?? program.Key;
                    var all = JsonFile.Load<List<StartupLoad>>(StartupLoadPath);
                    all.RemoveAll(item => item == null || Math.Abs((item.SignInUtc - signIn).TotalSeconds) < 5);
                    all.Add(load);
                    JsonFile.Save(StartupLoadPath, all.TakeLast(KeptStartupLoads).ToList());
                }
                catch (Exception ex) { Logger.LogErrorOnce("Programme beim Start messen", ex); }
            }, null, delay, Timeout.InfiniteTimeSpan);
        }), "Programme beim Start messen");

        private async Task ShowBootDetailsAsync()
        {
            if (_bootDialogOpen) return;
            _bootDialogOpen = true;
            try
            {
                List<StartupLoad> loads = await Task.Run(() => JsonFile.Load<List<StartupLoad>>(StartupLoadPath));
                var content = new StackPanel { Spacing = UiMetrics.SpaceLg };
                content.Children.Add(CreateMutedText(BootSentence(_bootSummary)));
                if (_bootSummary is { } summary) AddBootHistory(content, summary);
                AddStartupPrograms(content, loads.LastOrDefault());
                ContentDialog dialog = CommonUiBuilder.CreateConfirmation(RootGrid.XamlRoot, Localization.T("Boot.Title"),
                    new ScrollViewer { Content = content, Padding = new Thickness(0, 0, UiMetrics.SpaceLg, 0) },
                    Localization.T("Boot.OpenAutostart"), Localization.T("Common.Close"));
                if (await dialog.ShowThemedAsync() == ContentDialogResult.Primary) OpenPage("Autostart");
            }
            finally { _bootDialogOpen = false; }
        }

        private void AddBootHistory(StackPanel content, BootSummary summary)
        {
            if (summary.Latest.FirmwareSeconds is { } firmware)
            {
                content.Children.Add(CreateMutedText(Localization.F("Boot.Parts", FormatSeconds(firmware), FormatSeconds(Math.Round(summary.Latest.TotalSeconds) - Math.Round(firmware)))));
                if (firmware > summary.Latest.WindowsSeconds * 2 && firmware >= 8) content.Children.Add(CreateMutedText(Localization.T("Boot.FirmwareSlow")));
            }
            content.Children.Add(CreateFeatureHeading(Localization.T(summary.Latest.FastStart ? "Boot.HistoryFast" : "Boot.HistoryFull")));
            BootRecord[] shown = summary.SameKind.TakeLast(ShownStarts).Reverse().ToArray();
            content.Children.Add(CreateBarRows(shown.Select(item => (
                item.TimeUtc.ToLocalTime().ToString("g", FeatureCulture), FormatSeconds(item.TotalSeconds), item.TotalSeconds))));
            content.Children.Add(CreateMutedText(Localization.T("Boot.Note")));
        }

        private void AddStartupPrograms(StackPanel content, StartupLoad? load)
        {
            content.Children.Add(CreateFeatureHeading(Localization.T("Boot.Programs")));
            if (load == null)
            {
                content.Children.Add(CreateMutedText(Localization.T("Boot.ProgramsMissing")));
                return;
            }
            if (load.Programs.Count == 0)
            {
                content.Children.Add(CreateMutedText(Localization.T("Boot.ProgramsNone")));
                return;
            }
            content.Children.Add(CreateBarRows(load.Programs.Take(5).Select(item => (item.Label, FormatSeconds(item.CpuSeconds), item.CpuSeconds))));
            content.Children.Add(CreateMutedText(Localization.F("Boot.ProgramsNote", load.SignInUtc.ToLocalTime().ToString("g", FeatureCulture))));
        }

        // ---- Gemeinsame Bausteine der neuen Seiten ----
        private static System.Globalization.CultureInfo FeatureCulture => System.Globalization.CultureInfo.GetCultureInfo(Localization.CultureName);

        private TextBlock CreateFeatureHeading(string text) => new()
        {
            Text = text, FontSize = 15, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap,
            Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundBrush"]
        };

        private StackPanel CreateBarRows(IEnumerable<(string Name, string Value, double Amount)> rows)
        {
            var list = rows.ToList();
            double top = Math.Max(1e-6, list.Max(row => row.Amount));
            var panel = new StackPanel { Spacing = UiMetrics.SpaceMd };
            foreach (var (name, value, amount) in list)
            {
                var row = new Grid { ColumnSpacing = UiMetrics.SpaceMd, RowSpacing = 6 };
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                row.Children.Add(new TextBlock { Text = name, FontSize = 14, TextTrimming = TextTrimming.CharacterEllipsis });
                var text = new TextBlock { Text = value, FontSize = 14 };
                Grid.SetColumn(text, 1);
                row.Children.Add(text);
                var bar = new ProgressBar
                {
                    Maximum = top, Value = amount, MinHeight = 4, CornerRadius = new CornerRadius(2),
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppAccentBrushLight"], Background = (SolidColorBrush)RootGrid.Resources["AppOverlay18"]
                };
                AutomationProperties.SetAccessibilityView(bar, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
                Grid.SetRow(bar, 1);
                Grid.SetColumnSpan(bar, 2);
                row.Children.Add(bar);
                panel.Children.Add(row);
            }
            return panel;
        }

        private static Button CreateActionButton(string text, Func<Task> action)
        {
            var button = new Button { Content = text };
            button.Click += async (_, __) =>
            {
                button.IsEnabled = false;
                try { await action(); }
                catch (OperationCanceledException) { }
                catch (Exception ex) { Logger.LogError($"Aktion „{text}“", ex); }
                finally { button.IsEnabled = true; }
            };
            return button;
        }

        private static Func<Task> OpenAddress(string address) => async () => await Windows.System.Launcher.LaunchUriAsync(new Uri(address));
    }
}
