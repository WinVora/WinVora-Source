using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private CancellationTokenSource? _performanceAnalysisCancellation;

        private async void Performance_Click(object sender, RoutedEventArgs e)
        {
            if (!TrySetPage("Performance")) return;
            await AnalyzePerformanceAsync();
        }

        private async void PerformanceRefresh_Click(object sender, RoutedEventArgs e) =>
            await AnalyzePerformanceAsync();

        private async Task AnalyzePerformanceAsync()
        {
            _performanceAnalysisCancellation?.Cancel();
            _performanceAnalysisCancellation?.Dispose();
            _performanceAnalysisCancellation = CancellationTokenSource.CreateLinkedTokenSource(_startupCancellation.Token);
            CancellationToken token = _performanceAnalysisCancellation.Token;

            PerformanceRefreshButton.IsEnabled = false;
            PerformanceSummaryText.Text = Localization.T("Performance.Analyzing");
            PerformanceIntroText.Text = Localization.T("Performance.Intro");
            PerformanceCheckedAtText.Text = string.Empty;
            PerformanceFindingsPanel.Children.Clear();
            PerformanceFindingsPanel.Children.Add(LoadingStateUiBuilder.Create(
                RootGrid.Resources, 4, FullMotion));
            SetGlobalStatus(Localization.T("Performance.Analyzing"));

            try
            {
                // Für den PC-Check werden nur Windows-, Sicherheits- und
                // Akkudaten benötigt. Das vollständige Systeminfo-Paket würde
                // unnötig GPU, Netzwerk, Mainboard und Laufwerke laden und den
                // Nutzer länger im Ladezustand halten.
                var snapshot = (_cachedSnapshot ?? new SystemInfoSnapshot()).Clone();
                await Task.WhenAll(
                    SystemInfoProvider.RefreshSectionAsync(snapshot, SystemInfoSection.OperatingSystem, token),
                    SystemInfoProvider.RefreshSectionAsync(snapshot, SystemInfoSection.LastUpdate, token),
                    SystemInfoProvider.RefreshSectionAsync(snapshot, SystemInfoSection.Security, token),
                    SystemInfoProvider.RefreshSectionAsync(snapshot, SystemInfoSection.Battery, token));
                var result = await PerformanceAnalysisService.AnalyzeAsync(
                    GetVisibleUpdateCount() ?? 0, _securityHealthState, snapshot, token);
                if (token.IsCancellationRequested || _currentPageKey != "Performance") return;
                RenderPerformanceResult(result);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                Logger.Log("PC-Check abgebrochen.");
            }
            catch (Exception ex)
            {
                Logger.LogError("PC-Check", ex);
                PerformanceFindingsPanel.Children.Clear();
                PerformanceSummaryText.Text = Localization.T("Performance.AnalysisFailed");
                PerformanceFindingsPanel.Children.Add(MakeEmptyState(
                    "\uEA39", Localization.T("Performance.AnalysisFailed"),
                    Localization.T("Performance.Intro"), Localization.T("Performance.Analyze"), AnalyzePerformanceAsync));
            }
            finally
            {
                if (_performanceAnalysisCancellation?.Token == token)
                {
                    _performanceAnalysisCancellation.Dispose();
                    _performanceAnalysisCancellation = null;
                    PerformanceRefreshButton.IsEnabled = true;
                    SetGlobalStatus(null);
                }
            }
        }

        private void RenderPerformanceResult(PerformanceAnalysisResult result)
        {
            _lastPerformanceResult = result;
            PerformanceFindingsPanel.Children.Clear();
            PerformanceRefreshButton.Content = Localization.T("Performance.Analyze");
            PerformanceIntroText.Text = Localization.T("Performance.Intro");
            PerformanceCheckedAtText.Text = Localization.F("Performance.CheckedAt", result.CheckedAt.ToString("g"));

            var recommendations = result.Findings.Where(f => f.Severity != PerformanceFindingSeverity.Info).ToList();
            var notes = result.Findings.Where(f => f.Severity == PerformanceFindingSeverity.Info).ToList();
            PerformanceSummaryText.Text = Localization.F("Performance.Summary", recommendations.Count, result.ChecksCompleted);

            if (recommendations.Count == 0 && notes.Count == 0)
            {
                PerformanceFindingsPanel.Children.Add(MakeEmptyState(
                    "\uE73E", Localization.T("Performance.AllGood"),
                    Localization.T("Performance.AllGoodDetail")));
            }
            else
            {
                if (recommendations.Count > 0)
                {
                    PerformanceFindingsPanel.Children.Add(CreatePerformanceHeading("Performance.RecommendationsHeading"));
                    foreach (var finding in recommendations)
                        PerformanceFindingsPanel.Children.Add(CreatePerformanceFindingCard(finding));
                }
                if (notes.Count > 0)
                {
                    PerformanceFindingsPanel.Children.Add(CreatePerformanceHeading("Performance.NotesHeading"));
                    foreach (var finding in notes)
                        PerformanceFindingsPanel.Children.Add(CreatePerformanceFindingCard(finding));
                }
            }
            if (result.PassedChecks.Count > 0)
            {
                PerformanceFindingsPanel.Children.Add(CreatePerformanceHeading("Performance.PassedHeading"));
                var passedPanel = new StackPanel { Spacing = 8 };
                foreach (string passed in result.PassedChecks)
                    passedPanel.Children.Add(new TextBlock { Text = $"✓  {passed}", FontSize = 13, TextWrapping = TextWrapping.Wrap });
                PerformanceFindingsPanel.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(UiMetrics.CardRadius), Padding = new Thickness(18),
                    Background = (SolidColorBrush)RootGrid.Resources["AppCardSurfaceBrush"], Child = passedPanel
                });
            }
            ListGroup.Refresh(PerformanceFindingsPanel);
        }


        private TextBlock CreatePerformanceHeading(string key) => new()
        {
            Text = Localization.T(key), FontSize = 17,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Margin = new Thickness(2, 18, 0, 8)
        };

        private Border CreatePerformanceFindingCard(PerformanceFinding finding)
        {
            string brushKey = finding.Severity switch
            {
                PerformanceFindingSeverity.Critical => "AppErrorBrush",
                PerformanceFindingSeverity.Warning => "AppWarningBrush",
                _ => "AppAccentBrushLight"
            };
            var color = (SolidColorBrush)RootGrid.Resources[brushKey];
            var card = new Border
            {
                CornerRadius = new CornerRadius(UiMetrics.CardRadius),
                Padding = new Thickness(18),
                Background = (SolidColorBrush)RootGrid.Resources["AppCardSurfaceBrush"]
            };

            var grid = new Grid { ColumnSpacing = 16 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var iconHost = new Border
            {
                Width = 42,
                Height = 42,
                CornerRadius = new CornerRadius(UiMetrics.ControlRadius),
                Background = (SolidColorBrush)RootGrid.Resources["AppAccentOverlay10"],
                Child = new FontIcon { Glyph = finding.Glyph, FontSize = 19, Foreground = color }
            };
            grid.Children.Add(iconHost);

            var text = new StackPanel { Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock
            {
                Text = finding.Title,
                FontSize = 16,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap
            });
            text.Children.Add(new TextBlock
            {
                Text = finding.Description,
                FontSize = 13,
                Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"],
                TextWrapping = TextWrapping.Wrap
            });
            text.Children.Add(new TextBlock
            {
                Text = Localization.F("Performance.RecommendedAction", finding.ActionText),
                FontSize = 12,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = color,
                TextWrapping = TextWrapping.Wrap
            });
            Grid.SetColumn(text, 1);
            grid.Children.Add(text);

            var action = new Button
            {
                Content = finding.ActionText,
                Padding = new Thickness(12, 7, 12, 7),
                VerticalAlignment = VerticalAlignment.Center
            };
            action.Click += async (_, __) => await OpenPerformanceTargetAsync(finding);
            Grid.SetColumn(action, 2);
            grid.Children.Add(action);

            card.SizeChanged += (_, args) =>
            {
                bool compact = args.NewSize.Width < 720;
                Grid.SetRow(action, compact ? 1 : 0);
                Grid.SetColumn(action, compact ? 1 : 2);
                action.HorizontalAlignment = compact
                    ? HorizontalAlignment.Left
                    : HorizontalAlignment.Stretch;
                action.Margin = compact
                    ? new Thickness(0, 10, 0, 0)
                    : new Thickness(0);
            };

            card.Child = grid;
            return card;
        }

        private async Task OpenPerformanceTargetAsync(PerformanceFinding finding)
        {
            string targetPage = finding.TargetPage;
            if (targetPage == "RemoveMissingStartup" && finding.StartupEntry is { } startupEntry)
            {
                bool confirmed = await ConfirmAsync(
                    Localization.T("Performance.RemoveStartupConfirmTitle"),
                    Localization.F("Performance.RemoveStartupConfirmMessage", startupEntry.Name),
                    Localization.T("Performance.RemoveStartupEntry"),
                    respectDeleteConfirmationSetting: false);
                if (!confirmed) return;

                if (RemoveStartupEntryWithUndo(startupEntry))
                {
                    ShowInfo(Localization.F("Performance.RemoveStartupSuccess", startupEntry.Name));
                    await AnalyzePerformanceAsync();
                }
                else
                {
                    ShowInfo(Localization.F("Performance.RemoveStartupFailed", startupEntry.Name), InfoBarSeverity.Error);
                }
                return;
            }

            if (targetPage is "HardwareErrors" or "DeviceProblems")
            {
                ShowProblemDetails(finding);
                return;
            }
            if (targetPage == "WindowsUpdate")
            {
                OpenPerformanceTool("ms-settings:windowsupdate");
                return;
            }
            if (targetPage == "Restart")
            {
                bool confirmed = await ConfirmAsync(
                    Localization.T("Performance.RestartConfirmTitle"),
                    Localization.T("Performance.RestartConfirmMessage"),
                    Localization.T("Performance.RestartNow"),
                    respectDeleteConfirmationSetting: false);
                if (!confirmed) return;
                try
                {
                    var startInfo = new ProcessStartInfo
                    {
                        FileName = "shutdown.exe",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    startInfo.ArgumentList.Add("/r");
                    startInfo.ArgumentList.Add("/t");
                    startInfo.ArgumentList.Add("0");
                    SystemAccess.Process.Start(startInfo);
                }
                catch (Exception ex)
                {
                    Logger.LogError("Windows-Neustart starten", ex);
                    ShowInfo(Localization.T("Performance.RestartFailed"), InfoBarSeverity.Error);
                }
                return;
            }

            if (PerformanceActionCatalog.TryGetExternalTool(targetPage, out PerformanceToolCommand tool))
            {
                OpenPerformanceTool(tool.FileName, tool.Arguments);
                return;
            }

            if (!TrySetPage(targetPage)) return;
            switch (targetPage)
            {
                case "Autostart": await RenderAutostartPageAsync(); break;
                case "Storage": await LoadStorage(); break;
                case "Updates": await LoadWinget(forceRefresh: false); break;
                case "Uninstall": await LoadInstalledPrograms(); break;
            }
        }

        private void OpenPerformanceTool(string fileName, string? arguments = null)
        {
            try
            {
                var startInfo = new ProcessStartInfo(fileName)
                {
                    UseShellExecute = true
                };
                if (!string.IsNullOrWhiteSpace(arguments))
                    startInfo.Arguments = arguments;
                SystemAccess.Process.Start(startInfo);
            }
            catch (Exception ex)
            {
                Logger.LogError($"PC-Check-Aktion öffnen: {fileName}", ex);
                ShowInfo(Localization.T("Performance.ActionFailed"), InfoBarSeverity.Error);
            }
        }
    }
}
