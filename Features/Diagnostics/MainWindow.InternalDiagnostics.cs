using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private async Task ShowInternalDiagnosticsAsync()
        {
            bool en = Localization.CurrentLanguage == "en";
            CancellationToken token = _startupCancellation.Token;
            var checks = await Task.WhenAll(
                CheckWingetAsync(en, token),
                CheckWmiAsync(en, token),
                Task.FromResult(CheckDefender(en)),
                Task.FromResult(CheckNotifications(en)));
            var panel = new StackPanel { Spacing = 8, Width = 480 };
            foreach (var check in checks)
            {
                var row = new Grid { ColumnSpacing = 12 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.Children.Add(new TextBlock { Text = check.Name, VerticalAlignment = VerticalAlignment.Center });
                var status = new TextBlock
                {
                    Text = check.Message,
                    Foreground = (SolidColorBrush)RootGrid.Resources[check.Ok ? "AppSuccessBrush" : "AppWarningBrush"]
                };
                Grid.SetColumn(status, 1); row.Children.Add(status);
                panel.Children.Add(new Border
                {
                    Padding = new Thickness(12, 9, 12, 9),
                    CornerRadius = new CornerRadius(UiMetrics.ControlRadius),
                    Background = (SolidColorBrush)RootGrid.Resources["AppOverlay18"],
                    Child = row
                });
                if (!check.Ok)
                {
                    panel.Children.Add(new TextBlock
                    {
                        Text = Localization.T("Diagnostics.RecommendationRestartWinVoraAndWindows"),
                        TextWrapping = TextWrapping.Wrap,
                        FontSize = 11,
                        Opacity = 0.75
                    });
                }
            }
            string technicalDetails = string.Join("\n", checks.Select(check =>
                check.Name + ": " + check.Message + " (" + (check.Ok ? "OK" : "Problem") + ")"));
            var copyDetails = new Button
            {
                Content = Localization.T("Common.CopyTechnicalDetails"),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            copyDetails.Click += (_, __) =>
            {
                var data = new Windows.ApplicationModel.DataTransfer.DataPackage();
                data.SetText(technicalDetails);
                Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(data);
                copyDetails.Content = Localization.T("Common.Copied");
            };
            panel.Children.Add(copyDetails);
            var dialog = CommonUiBuilder.CreateConfirmation(
                RootGrid.XamlRoot,
                Localization.T("Diagnostics.WinVoraStatus"),
                panel,
                null,
                Localization.T("Common.Close"));
            await dialog.ShowThemedAsync();
        }

        private static async Task<(string Name, bool Ok, string Message)> CheckWingetAsync(
            bool en,
            CancellationToken cancellationToken)
        {
            try
            {
                ProcessRunResult result = await SystemAccess.ProcessRunner.RunAsync(
                    new ProcessStartInfo("winget", "--version"),
                    TimeSpan.FromSeconds(5),
                    cancellationToken).ConfigureAwait(false);
                string version = result.StandardOutput.Trim();
                bool ok = !result.TimedOut && result.ExitCode == 0 && !string.IsNullOrWhiteSpace(version);
                return ("WinGet", ok, result.TimedOut
                    ? Localization.In(en, "Diagnostics.TimedOut")
                    : string.IsNullOrWhiteSpace(version) ? Localization.In(en, "Common.NotAvailable") : version);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                Logger.LogErrorOnce("Interne Diagnose: WinGet", ex);
                return ("WinGet", false, Localization.In(en, "Common.NotAvailable"));
            }
        }

        private static async Task<(string Name, bool Ok, string Message)> CheckWmiAsync(
            bool en,
            CancellationToken cancellationToken)
        {
            try
            {
                var result = await Task.Run(
                    () => SystemAccess.Wmi.Query(
                        @"root\CIMV2",
                        "SELECT Caption FROM Win32_OperatingSystem",
                        "Caption"),
                    cancellationToken).WaitAsync(TimeSpan.FromSeconds(6), cancellationToken).ConfigureAwait(false);
                return ("WMI", result.Count > 0, result.Count > 0 ? "OK" : Localization.In(en, "Diagnostics.NoResponse"));
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                Logger.LogErrorOnce("Interne Diagnose: WMI", ex);
                return ("WMI", false, Localization.In(en, "Common.NotAvailable"));
            }
        }

        private (string Name, bool Ok, string Message) CheckDefender(bool en)
        {
            string value = _cachedSnapshot?.DefenderStatus ?? "";
            bool ok = value.Contains("Aktiv", StringComparison.OrdinalIgnoreCase) || value.Contains("Active", StringComparison.OrdinalIgnoreCase);
            return ("Defender", ok, string.IsNullOrWhiteSpace(value) ? Localization.In(en, "Diagnostics.NotChecked") : value);
        }

        private static (string Name, bool Ok, string Message) CheckNotifications(bool en)
        {
            try
            {
                bool supported = Microsoft.Windows.AppNotifications.AppNotificationManager.IsSupported();
                return (Localization.In(en, "Diagnostics.Notifications"), supported,
                    supported ? "OK" : Localization.In(en, "Diagnostics.NotSupported"));
            }
            catch { return (Localization.In(en, "Diagnostics.Notifications"), false, Localization.In(en, "Common.NotAvailable")); }
        }
    }
}
