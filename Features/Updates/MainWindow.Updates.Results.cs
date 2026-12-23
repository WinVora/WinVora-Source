using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private void RestoreVerifiedCardStatuses(
            IEnumerable<(WingetPackage Package, WingetUpdateResult Result)> results,
            bool english)
        {
            foreach (var item in results)
            {
                switch (item.Result.Status)
                {
                    case WingetUpdateStatus.Failed:
                        SetWingetCardStatus(item.Package.Id, english ? "Failed" : "Fehlgeschlagen", "AppErrorBrush");
                        break;
                    case WingetUpdateStatus.RestartRequired:
                        SetWingetCardStatus(item.Package.Id, english ? "Restart required" : "Neustart erforderlich", "AppWarningBrush");
                        break;
                    case WingetUpdateStatus.Cancelled:
                        SetWingetCardStatus(item.Package.Id, english ? "Cancelled" : "Abgebrochen", "AppNeutralStatusBrush");
                        break;
                    case WingetUpdateStatus.Unverified:
                        SetWingetCardStatus(item.Package.Id, english ? "Version unchanged" : "Version unverändert", "AppWarningBrush");
                        break;
                }
            }
        }

        private async Task<List<(WingetPackage Package, WingetUpdateResult Result)>> VerifyUpdateResultsAsync(
            List<(WingetPackage Package, WingetUpdateResult Result)> results,
            bool english,
            CancellationToken cancellationToken)
        {
            try
            {
                // Manche Hersteller-Installer kehren mit 0 zurück, obwohl sie
                // nur gestartet wurden oder die installierte Version nicht
                // geändert haben. Eine frische WinGet-Abfrage ist deshalb die
                // verlässliche Abschlusskontrolle.
                // Hersteller-Installer und die WinGet-Quelle benötigen nach dem
                // Prozessende gelegentlich einige Sekunden, bis die neue Version
                // sichtbar ist. Mehrere kurze Prüfungen verhindern falsche
                // Fehlermeldungen und veraltete Karten.
                WingetDiscoveryResult? discovery = null;
                bool needsExtendedVerification = results.Any(item =>
                    item.Result.Status is WingetUpdateStatus.Successful or WingetUpdateStatus.RestartRequired &&
                    WingetUpdateVerifier.NeedsExtendedVerification(item.Package));
                int[] verificationDelaysMs = needsExtendedVerification
                    ? new[] { 1200, 2200, 3500, 5000 }
                    : new[] { 1200, 2200, 3500 };
                foreach (int delayMs in verificationDelaysMs)
                {
                    await Task.Delay(delayMs, cancellationToken);
                    discovery = await WingetDiscoveryService.GetUpgradesAsync(cancellationToken);

                    bool unchangedSuccessfulPackageRemains = results.Any(item =>
                        item.Result.Status == WingetUpdateStatus.Successful &&
                        WingetUpdateVerifier.IsStillUnchanged(item.Package, discovery.AllPackages));
                    if (!unchangedSuccessfulPackageRemains)
                        break;

                    Logger.Log($"Update-Nachprüfung wartet weiter: Versuch mit {delayMs} ms abgeschlossen.");
                }

                if (discovery == null)
                    return results;

                _cachedPackages = discovery.Packages;
                _incomparablePackages = discovery.IncomparablePackages;
                _wingetColumns = discovery.Columns;

                for (int index = 0; index < results.Count; index++)
                {
                    var item = results[index];
                    if (item.Result.Status is not (WingetUpdateStatus.Successful or WingetUpdateStatus.RestartRequired))
                        continue;

                    if (!WingetUpdateVerifier.IsStillUnchanged(item.Package, discovery.AllPackages))
                    {
                        IneffectiveUpdates.Forget(_settings.IneffectiveUpdates, item.Package.Id);
                        continue;
                    }

                    bool awaitingRestart = item.Result.Status == WingetUpdateStatus.RestartRequired;
                    IneffectiveUpdates.Remember(_settings.IneffectiveUpdates, item.Package, awaitingRestart, DateTime.UtcNow);
                    // Vor dem Neustart ist die alte Version noch kein Fehlschlag.
                    if (awaitingRestart) continue;

                    results[index] = (item.Package, item.Result with
                    {
                        Status = WingetUpdateStatus.Unverified,
                        RestartRequired = false,
                        Message = english
                            ? "The installer finished without an error, but the installed version stayed the same. WinVora will offer this update again only when one of the version numbers changes."
                            : "Der Installer lief ohne Fehler durch, die installierte Version ist aber gleich geblieben. WinVora bietet dieses Update erst wieder an, wenn sich eine der Versionsnummern ändert."
                    });
                    Logger.Log($"Update ohne Wirkung: {item.Package.Name} [{item.Package.Id}] bleibt bei Version {item.Package.Version}.");
                }
            }
            catch (OperationCanceledException)
            {
                // Erwarteter Abbruch beim Schließen oder manuellen Abbrechen.
            }
            catch (Exception ex)
            {
                // Die Nachprüfung verbessert die Aussagekraft, darf aber einen
                // bereits abgeschlossenen Installationslauf nicht verdecken.
                Logger.LogError("Update-Nachprüfung", ex);
                _cachedPackages = null;
            }

            return results;
        }

        private void LogWingetUpdateActivity(WingetPackage package, WingetUpdateResult result)
        {
            string resultDe = result.Status switch
            {
                WingetUpdateStatus.Successful => "Erfolgreich",
                WingetUpdateStatus.RestartRequired => "Neustart erforderlich",
                WingetUpdateStatus.Cancelled => "Abgebrochen",
                WingetUpdateStatus.Unverified => "Version unverändert",
                _ => "Fehlgeschlagen"
            };
            string resultEn = result.Status switch
            {
                WingetUpdateStatus.Successful => "Successful",
                WingetUpdateStatus.RestartRequired => "Restart required",
                WingetUpdateStatus.Cancelled => "Cancelled",
                WingetUpdateStatus.Unverified => "Version unchanged",
                _ => "Failed"
            };

            _settings.ActivityLog.Insert(0, new ActivityLogEntry
            {
                TimestampUtc = DateTime.UtcNow,
                IconGlyph = result.Status is WingetUpdateStatus.Successful or WingetUpdateStatus.RestartRequired
                    ? "\uE895"
                    : "\uEA39",
                TextDe = $"{package.Name}: {resultDe}",
                TextEn = $"{package.Name}: {resultEn}",
                PackageId = package.Id,
                OldVersion = package.Version,
                NewVersion = package.Available,
                Result = result.Status.ToString(),
                ExitCode = result.ExitCode
            });

            while (_settings.ActivityLog.Count > 100)
                _settings.ActivityLog.RemoveAt(_settings.ActivityLog.Count - 1);
            _settings.Save();
        }

        private void LogUpdateSession(
            IReadOnlyCollection<(WingetPackage Package, WingetUpdateResult Result)> results,
            int notStartedCount,
            bool english)
        {
            if (results.Count == 0 && notStartedCount == 0) return;
            string sessionId = Guid.NewGuid().ToString("N");
            int successful = results.Count(item => item.Result.Status == WingetUpdateStatus.Successful);
            int failed = results.Count(item => item.Result.Status == WingetUpdateStatus.Failed);
            int cancelled = results.Count(item => item.Result.Status == WingetUpdateStatus.Cancelled) + notStartedCount;
            int restart = results.Count(item => item.Result.Status == WingetUpdateStatus.RestartRequired);
            int unverified = results.Count(item => item.Result.Status == WingetUpdateStatus.Unverified);
            string detailLines = string.Join("\n", results.Select(item =>
                $"{item.Package.Name}: {item.Package.Version} → {item.Package.Available} · {item.Result.Status} · {item.Result.Message}"));
            string summaryDe = $"{successful} erfolgreich · {failed} fehlgeschlagen · {unverified} unverändert · {cancelled} abgebrochen · {restart} Neustart";
            string summaryEn = $"{successful} successful · {failed} failed · {unverified} unchanged · {cancelled} cancelled · {restart} restart";

            _settings.ActivityLog.Insert(0, new ActivityLogEntry
            {
                TimestampUtc = DateTime.UtcNow,
                IconGlyph = "\uE895",
                TextDe = "Update-Sitzung abgeschlossen",
                TextEn = "Update session completed",
                Result = failed > 0 ? "Failed" : cancelled > 0 ? "Cancelled" : restart > 0 ? "RestartRequired" : "Successful",
                SessionId = sessionId,
                DetailsDe = summaryDe + "\n" + detailLines,
                DetailsEn = summaryEn + "\n" + detailLines
            });
            while (_settings.ActivityLog.Count > 100)
                _settings.ActivityLog.RemoveAt(_settings.ActivityLog.Count - 1);
            _settings.Save();
        }

        private async Task ShowUpdateSummaryAsync(
            List<(WingetPackage Package, WingetUpdateResult Result)> results,
            int notStartedCount)
        {
            bool en = Localization.CurrentLanguage == "en";
            var panel = new StackPanel { Spacing = 10, MaxWidth = 560 };
            ContentDialog? dialog = null;
            // Ein erneuter Versuch startet erst, wenn dieser Dialog geschlossen ist.
            // So bleibt er Teil des laufenden Updatevorgangs und kann sich nicht mit
            // dem anschließenden Neuladen der Liste überschneiden.
            List<(WingetPackage Package, WingetUpdateResult Result)>? itemsToRetry = null;
            int successful = results.Count(item => item.Result.Status == WingetUpdateStatus.Successful);
            int failed = results.Count(item => item.Result.Status == WingetUpdateStatus.Failed);
            int cancelled = results.Count(item => item.Result.Status == WingetUpdateStatus.Cancelled) + notStartedCount;
            int restartRequired = results.Count(item => item.Result.Status == WingetUpdateStatus.RestartRequired);
            int unverified = results.Count(item => item.Result.Status == WingetUpdateStatus.Unverified);

            var summaryLine = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 14,
                Margin = new Thickness(0, 0, 0, 4)
            };
            void AddSummary(string text, string brushKey)
            {
                summaryLine.Children.Add(new TextBlock
                {
                    Text = text,
                    FontSize = 13,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Foreground = (SolidColorBrush)RootGrid.Resources[brushKey]
                });
            }
            AddSummary(en ? $"{successful} successful" : $"{successful} erfolgreich", "AppSuccessBrush");
            if (failed > 0) AddSummary(en ? $"{failed} failed" : $"{failed} fehlgeschlagen", "AppErrorBrush");
            if (restartRequired > 0) AddSummary(en ? $"{restartRequired} restart" : $"{restartRequired} Neustart", "AppWarningBrush");
            if (unverified > 0) AddSummary(en ? $"{unverified} unchanged" : $"{unverified} unverändert", "AppWarningBrush");
            if (cancelled > 0) AddSummary(en ? $"{cancelled} cancelled" : $"{cancelled} abgebrochen", "AppNeutralStatusBrush");
            panel.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(UiMetrics.ControlRadius),
                Padding = new Thickness(12, 10, 12, 10),
                Background = (SolidColorBrush)RootGrid.Resources["AppOverlay18"],
                Child = summaryLine
            });
            if (unverified > 0)
            {
                panel.Children.Add(new TextBlock
                {
                    Text = en
                        ? "Unchanged means the installer finished, but the program still has its previous version. WinVora does not keep retrying such an update. You can find it at the end of the Updates page."
                        : "Unverändert bedeutet: Der Installer wurde beendet, das Programm hat aber weiterhin die vorherige Version. WinVora versucht ein solches Update nicht immer wieder. Du findest es am Ende der Updates-Seite.",
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 12,
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppFaintForegroundBrush"]
                });
            }
            var restartNames = results
                .Where(item => item.Result.Status == WingetUpdateStatus.RestartRequired)
                .Select(item => item.Package.Name)
                .ToList();
            if (restartNames.Count > 0)
            {
                panel.Children.Add(new TextBlock
                {
                    Text = (en ? "Restart required: " : "Neustart erforderlich: ") + string.Join(", ", restartNames),
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppWarningBrush"]
                });
            }

            foreach (var item in results)
            {
                string symbol = item.Result.Status switch
                {
                    WingetUpdateStatus.Successful => "✓",
                    WingetUpdateStatus.RestartRequired => "↻",
                    WingetUpdateStatus.Cancelled => "■",
                    WingetUpdateStatus.Unverified => "?",
                    _ => "!"
                };
                Windows.UI.Color statusColor = item.Result.Status switch
                {
                    WingetUpdateStatus.Successful => GetStatusColor("AppSuccessBrush"),
                    WingetUpdateStatus.RestartRequired => GetStatusColor("AppWarningBrush"),
                    WingetUpdateStatus.Cancelled => GetStatusColor("AppNeutralStatusBrush"),
                    WingetUpdateStatus.Unverified => GetStatusColor("AppWarningBrush"),
                    _ => GetStatusColor("AppErrorBrush")
                };
                var resultContent = new StackPanel { Spacing = 8 };
                resultContent.Children.Add(new TextBlock
                {
                    Text = $"{symbol}  {item.Package.Name}" +
                           (item.Package.Available.Length > 0 ? $"  ·  {item.Package.Version} → {item.Package.Available}" : "") +
                           $"\n{item.Result.Message}",
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundBrush"]
                });
                if (item.Result.Status == WingetUpdateStatus.Failed)
                {
                    string recommendation = GetUpdateRecommendation(item.Result, en);
                    resultContent.Children.Add(new TextBlock
                    {
                        Text = (en ? "Recommended: " : "Empfehlung: ") + recommendation,
                        TextWrapping = TextWrapping.Wrap,
                        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                        Foreground = (SolidColorBrush)RootGrid.Resources["AppWarningBrush"]
                    });
                }
                if (item.Result.Status == WingetUpdateStatus.Failed)
                {
                    var retryButton = new Button
                    {
                        Content = en ? "Retry this update" : "Dieses Update erneut versuchen",
                        HorizontalAlignment = HorizontalAlignment.Left
                    };
                    retryButton.Click += (_, __) =>
                    {
                        retryButton.IsEnabled = false;
                        itemsToRetry = new() { item };
                        dialog?.Hide();
                    };
                    resultContent.Children.Add(retryButton);
                    var rollbackButton = new Button
                    {
                        Content = en ? "Open repair / rollback options" : "Reparatur-/Rollback-Optionen öffnen",
                        HorizontalAlignment = HorizontalAlignment.Left
                    };
                    rollbackButton.Click += async (_, __) =>
                    {
                        await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:appsfeatures"));
                    };
                    ToolTipService.SetToolTip(rollbackButton, en
                        ? "Opens Windows Installed apps. Select the affected app for repair, uninstall or rollback options."
                        : "Öffnet die installierten Apps in Windows. Wähle dort das betroffene Programm für Reparatur, Deinstallation oder Rollback.");
                    resultContent.Children.Add(rollbackButton);
                }
                else if (item.Result.Status == WingetUpdateStatus.Unverified)
                {
                    var verifyButton = new Button
                    {
                        Content = en ? "Check version again" : "Version erneut prüfen",
                        HorizontalAlignment = HorizontalAlignment.Left
                    };
                    verifyButton.Click += async (_, __) =>
                    {
                        verifyButton.IsEnabled = false;
                        verifyButton.Content = en ? "Checking..." : "Wird geprüft...";
                        try
                        {
                            var discovery = await WingetDiscoveryService.GetUpgradesAsync(CancellationToken.None);
                            bool unchanged = WingetUpdateVerifier.IsStillUnchanged(item.Package, discovery.AllPackages);
                            _cachedPackages = discovery.Packages;
                            _incomparablePackages = discovery.IncomparablePackages;
                            _wingetColumns = discovery.Columns;
                            verifyButton.Content = unchanged
                                ? (en ? "Still unchanged" : "Weiterhin unverändert")
                                : (en ? "✓ Version confirmed" : "✓ Version bestätigt");
                            if (!unchanged)
                            {
                                IneffectiveUpdates.Forget(_settings.IneffectiveUpdates, item.Package.Id);
                                _settings.Save();
                                SetWingetCardStatus(item.Package.Id, en ? "✓ Installed" : "✓ Installiert", "AppSuccessBrush");
                            }
                        }
                        catch (Exception ex)
                        {
                            Logger.LogError("Installierte Version erneut prüfen", ex);
                            verifyButton.Content = en ? "Check failed" : "Prüfung fehlgeschlagen";
                        }
                    };
                    resultContent.Children.Add(verifyButton);
                }

                panel.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(UiMetrics.ControlRadius),
                    Background = (SolidColorBrush)RootGrid.Resources["AppOverlay18"],
                    Padding = new Thickness(12, 10, 12, 10),
                    Child = resultContent
                });
            }

            if (notStartedCount > 0)
            {
                panel.Children.Add(new TextBlock
                {
                    Text = en ? $"■  {notStartedCount} update(s) were not started." : $"■  {notStartedCount} Update(s) wurden nicht gestartet.",
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppFaintForegroundBrush"]
                });
            }

            var technicalDetails = results
                .Where(item => item.Result.ExitCode != 0 ||
                               !string.IsNullOrWhiteSpace(item.Result.DiagnosticDetails))
                .Select(item =>
                    $"{item.Package.Name} [{item.Package.Id}]\n" +
                    $"Code: 0x{unchecked((uint)item.Result.ExitCode):X8}\n" +
                    $"{item.Result.Message}" +
                    (string.IsNullOrWhiteSpace(item.Result.DiagnosticDetails)
                        ? string.Empty
                        : $"\n{item.Result.DiagnosticDetails}"))
                .ToList();
            if (technicalDetails.Count > 0)
            {
                string technicalText = string.Join("\n", technicalDetails);
                var technicalPanel = new StackPanel { Spacing = 8 };
                technicalPanel.Children.Add(new TextBlock
                {
                    Text = technicalText,
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppFaintForegroundBrush"]
                });
                var copyButton = new Button
                {
                    Content = en ? "Copy error codes" : "Fehlercodes kopieren",
                    HorizontalAlignment = HorizontalAlignment.Left
                };
                copyButton.Click += (_, __) =>
                {
                    var dataPackage = new DataPackage();
                    dataPackage.SetText(technicalText);
                    Clipboard.SetContent(dataPackage);
                    copyButton.Content = en ? "Copied" : "Kopiert";
                };
                technicalPanel.Children.Add(copyButton);
                panel.Children.Add(new Expander
                {
                    Header = en ? "Technical details" : "Technische Details",
                    IsExpanded = false,
                    Content = technicalPanel
                });
            }

            dialog = CommonUiBuilder.CreateConfirmation(
                RootGrid.XamlRoot,
                en ? "Update summary" : "Update-Abschlussbericht",
                new ScrollViewer { Content = panel, MaxHeight = 430 },
                results.Any(item => item.Result.Status == WingetUpdateStatus.Failed)
                    ? (en ? "Retry failed" : "Fehlgeschlagene erneut versuchen")
                    : null,
                en ? "Close" : "Schließen");
            var previousFocus = FocusManager.GetFocusedElement(RootGrid.XamlRoot) as Control;
            var choice = await dialog.ShowThemedAsync();
            previousFocus?.Focus(FocusState.Programmatic);
            if (choice == ContentDialogResult.Primary)
                itemsToRetry = results.Where(item => item.Result.Status == WingetUpdateStatus.Failed).ToList();
            if (itemsToRetry is { Count: > 0 })
            {
                CancellationToken operationToken = _updateOperations.Token;
                var retryResults = await RetryUpdatesAsync(
                    itemsToRetry,
                    en,
                    operationToken.IsCancellationRequested ? CancellationToken.None : operationToken);
                await ShowUpdateSummaryAsync(retryResults, 0);
            }
        }

        private static string GetUpdateRecommendation(WingetUpdateResult result, bool english)
        {
            if (result.RequiresApplicationShutdown || result.Message.Contains("geschlossen", StringComparison.OrdinalIgnoreCase) ||
                result.Message.Contains("closed", StringComparison.OrdinalIgnoreCase))
                return english ? "Close the affected app and retry the update." : "Schließe das betroffene Programm und versuche das Update erneut.";
            if (result.RequiresElevation)
                return english ? "Retry and approve the Windows administrator prompt." : "Versuche es erneut und bestätige die Windows-Administratorabfrage.";
            if (result.Message.Contains("Internet", StringComparison.OrdinalIgnoreCase) ||
                result.Message.Contains("network", StringComparison.OrdinalIgnoreCase) ||
                result.Message.Contains("Netzwerk", StringComparison.OrdinalIgnoreCase))
                return english ? "Check the internet connection and retry." : "Prüfe die Internetverbindung und versuche es erneut.";
            return english ? "Open technical details, then retry this update individually." : "Öffne die technischen Details und versuche dieses Update anschließend einzeln erneut.";
        }

        private async Task<List<(WingetPackage Package, WingetUpdateResult Result)>> RetryUpdatesAsync(
            IEnumerable<(WingetPackage Package, WingetUpdateResult Result)> failedItems,
            bool english,
            CancellationToken cancellationToken)
        {
            var retryResults = new List<(WingetPackage Package, WingetUpdateResult Result)>();
            foreach (var failedItem in failedItems)
            {
                SetGlobalStatus(english
                    ? $"Retrying {failedItem.Package.Name}..."
                    : $"{failedItem.Package.Name} wird erneut versucht...");
                SetWingetCardStatus(failedItem.Package.Id,
                    english ? "Installing" : "Wird installiert",
                    "AppWarningBrush");
                SetWingetCardProgress(failedItem.Package.Id, null, visible: true);
                SetWingetCardProgressColor(failedItem.Package.Id, "AppAccentBrush");

                bool pendingRestartBefore = RestartDetectionService.IsRestartPending();
                var retry = await UpgradeWithElevationAsync(
                    failedItem.Package.Id,
                    failedItem.Package.Name,
                    new Progress<WingetUpdateProgress>(progress =>
                    {
                        CurrentPackageStatusText.Text = progress.Text;
                        CurrentPackageProgressBar.IsIndeterminate = !progress.Percent.HasValue;
                        if (progress.Percent.HasValue)
                            CurrentPackageProgressBar.Value = progress.Percent.Value;
                        SetWingetCardProgress(
                            failedItem.Package.Id,
                            progress.Percent,
                            visible: true);
                    }),
                    cancellationToken,
                    english);
                bool pendingRestartAfter = RestartDetectionService.IsRestartPending();
                if (!pendingRestartBefore && pendingRestartAfter && retry.Status == WingetUpdateStatus.Successful)
                    retry = retry with
                    {
                        Status = WingetUpdateStatus.RestartRequired,
                        RestartRequired = true,
                        Message = english
                            ? "Installed; Windows reports that a restart is required."
                            : "Installiert; Windows meldet einen erforderlichen Neustart."
                    };
                retryResults.Add((failedItem.Package, retry));
                SetWingetCardProgress(failedItem.Package.Id, 100, visible: true);
                SetWingetCardProgressColor(failedItem.Package.Id, retry.Status switch
                {
                    WingetUpdateStatus.Successful or WingetUpdateStatus.RestartRequired => "AppSuccessBrush",
                    WingetUpdateStatus.Failed => "AppErrorBrush",
                    WingetUpdateStatus.Cancelled => "AppNeutralStatusBrush",
                    _ => "AppWarningBrush"
                });
            }

            retryResults = await VerifyUpdateResultsAsync(retryResults, english, cancellationToken);
            foreach (var retryItem in retryResults)
                LogWingetUpdateActivity(retryItem.Package, retryItem.Result);
            if (_cachedPackages != null)
            {
                RenderWingetPackagesPreservingState(_cachedPackages);
                RestoreVerifiedCardStatuses(retryResults, english);
            }
            CurrentPackageStatusText.Text = "";
            SetGlobalStatus(null);
            return retryResults;
        }
    }
}
