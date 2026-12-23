using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private const string BetaIssueUrl = "https://github.com/WinVora/WinVora-Source/issues/new";

        private void UpdateUpdateChannelUi()
        {
            if (UpdateChannelLabel == null) return;
            UpdateChannelLabel.Text = _settings.UpdateChannel == "Beta"
                ? Localization.T("Diagnostics.ChannelBeta")
                : Localization.T("Diagnostics.ChannelStable");
        }

        private void UpdateChannelButton_Click(object sender, RoutedEventArgs e)
        {
            SettingsButton_Click(sender, e);
        }

        private async Task OpenBetaFeedbackAsync(Window? owner = null)
        {
            SystemInfoSnapshot snapshot;
            try
            {
                snapshot = await EnsureFullSystemSnapshotAsync(_startupCancellation.Token);
            }
            catch (Exception ex)
            {
                // Feedback muss auch dann funktionieren, wenn gerade eine WMI-
                // oder Systemabfrage ausfällt. Der Bericht enthält dann nur
                // die sicher verfügbaren Basisangaben.
                Logger.LogError("Systeminformationen für Beta-Feedback", ex);
                snapshot = new SystemInfoSnapshot
                {
                    WindowsEdition = Environment.OSVersion.Platform.ToString(),
                    WindowsVersion = Environment.OSVersion.VersionString,
                    Architecture = System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString()
                };
            }
            string log = await Task.Run(() => Logger.ReadForDiagnostics());
            string shortLog = DiagnosticReportBuilder.SelectRelevantLogLines(log);
            string report = DiagnosticReportBuilder.Build(snapshot, CurrentVersion, shortLog);
            var stepsBox = new TextBox
            {
                Header = Localization.T("Diagnostics.StepsToReproduce"),
                PlaceholderText = Localization.T("Diagnostics.1Opened2Clicked"),
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                MinHeight = 80
            };
            var expectedBox = new TextBox
            {
                Header = Localization.T("Diagnostics.ExpectedBehavior"),
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                MinHeight = 60
            };
            AutomationProperties.SetName(stepsBox, Localization.T("Diagnostics.StepsToReproduceBetaProblem"));
            AutomationProperties.SetName(expectedBox, Localization.T("Diagnostics.ExpectedBetaBehavior"));

            FrameworkElement? ownerContent = owner?.Content as FrameworkElement;
            var preview = new ContentDialog
            {
                XamlRoot = ownerContent?.XamlRoot ?? RootGrid.XamlRoot,
                Title = Localization.T("Diagnostics.PrepareBetaFeedback"),
                Content = new StackPanel
                {
                    Spacing = 10,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = Localization.T("Diagnostics.ReviewAnonymizedInformationBelowGitHub"),
                            TextWrapping = TextWrapping.Wrap
                        },
                        stepsBox,
                        expectedBox,
                        new TextBox
                        {
                            Text = report,
                            IsReadOnly = true,
                            AcceptsReturn = true,
                            TextWrapping = TextWrapping.NoWrap,
                            MinWidth = 500,
                            MaxHeight = 320
                        }
                    }
                },
                PrimaryButtonText = Localization.T("Diagnostics.SaveZIPAndOpenGitHub"),
                CloseButtonText = Localization.T("Common.Cancel"),
                DefaultButton = ContentDialogButton.Close
            };
            if (await preview.ShowThemedAsync() != ContentDialogResult.Primary) return;

            bool zipSaved = await ReportExportService.SaveSupportZipAsync(
                owner ?? this,
                $"WinVora-Beta-Diagnose-{CurrentVersion}",
                report);
            if (!zipSaved)
            {
                ShowInfo(Localization.T("Diagnostics.NoDiagnosticZIPWasSaved"),
                    InfoBarSeverity.Warning);
                return;
            }

            string issueBody = Localization.F("Diagnostics.ProblemDescribeWhatHappenedSteps", stepsBox.Text, expectedBox.Text);
            string url = $"{BetaIssueUrl}?labels=bug,beta&title={Uri.EscapeDataString($"[Beta {CurrentVersion}] ")}&body={Uri.EscapeDataString(issueBody)}";
            try
            {
                bool opened = await Windows.System.Launcher.LaunchUriAsync(new Uri(url));
                if (!opened)
                    ShowInfo(Localization.T("Diagnostics.GitHubCouldNotBeOpened"), InfoBarSeverity.Error);
            }
            catch (Exception ex)
            {
                Logger.LogError("GitHub-Feedback öffnen", ex);
                ShowInfo(Localization.T("Diagnostics.GitHubCouldNotBeOpened"), InfoBarSeverity.Error);
            }
        }
    }
}
