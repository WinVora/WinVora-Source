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
        private async void StartUpdate_Click(object sender, RoutedEventArgs e) => await RunUpdatesAsync();

        // Mit einer Liste werden Programme aus dem PC-Umzug neu installiert. Die
        // Auswahl ist dann schon bestätigt.
        private async Task RunUpdatesAsync(IReadOnlyList<TransferProgram>? install = null)
        {
            if (_isUpdatingWinget || _isLoadingWinget) return;

            bool completedNormally = false;
            try
            {
                foreach (TransferProgram program in install ?? Array.Empty<TransferProgram>())
                    _wingetUpdateService.InstallSources[program.Id] = program.Source;
                await StartUpdateCoreAsync(install);
                completedNormally = true;
            }
            catch (OperationCanceledException)
            {
                ShowInfo(Localization.CurrentLanguage == "en"
                        ? "The update process was cancelled."
                        : "Der Updatevorgang wurde abgebrochen.",
                    InfoBarSeverity.Warning);
            }
            catch (Exception ex)
            {
                Logger.LogError("Updatevorgang", ex);
                ShowInfo(Localization.CurrentLanguage == "en"
                        ? "The update process ended unexpectedly. WinVora has reset the update controls."
                        : "Der Updatevorgang wurde unerwartet beendet. WinVora hat die Update-Steuerung zurückgesetzt.",
                    InfoBarSeverity.Error);
            }
            finally
            {
                _updateOperations.CompleteInstall();
                _wingetUpdateService.InstallSources.Clear();
                try
                {
                    RefreshButton.IsEnabled = true;
                    CancelUpdateButton.IsEnabled = false;
                    CancelUpdateButton.Visibility = Visibility.Collapsed;
                    SetGlobalStatus(null);
                    UpdateWingetSelectionButton();
                    if (!completedNormally)
                    {
                        UpdateProgressPanel.Visibility = Visibility.Collapsed;
                        CurrentPackageProgressBar.IsIndeterminate = false;
                    }
                }
                catch (Exception ex)
                {
                    Logger.LogErrorOnce("Update-Oberfläche zurücksetzen", ex);
                }
            }
        }

        private async Task StartUpdateCoreAsync(IReadOnlyList<TransferProgram>? install)
        {
            if (!_updateOperations.TryBeginInstall()) return;
            var selected = install != null
                ? install.Select(program => new WingetPackage { Id = program.Id, Name = program.Name, Source = program.Source }).ToList()
                : _wingetRows.Where(r => _viewState.IsUpdateSelected(r.Package.Id)).Select(r => r.Package).ToList();

            if (selected.Count == 0)
            {
                UpdateProgressPanel.Visibility = Visibility.Visible;
                UpdateProgressText.Text = Localization.CurrentLanguage == "en" ? "No packages selected." : "Keine Pakete ausgewählt.";
                UpdateProgressBar.Value = 0;
                UpdateWingetSelectionButton();
                return;
            }

            bool en = Localization.CurrentLanguage == "en";
            var battery = await Task.Run(UpdatePowerGuard.ReadBatteryState);
            if (battery.HasBattery && battery.ChargePercent <= 20 && !battery.Charging)
            {
                var batteryWarning = CommonUiBuilder.CreateConfirmation(
                    RootGrid.XamlRoot,
                    en ? "Low battery" : "Niedriger Akkustand",
                    en
                        ? $"The battery is at {battery.ChargePercent}%. Connect the PC to power before installing updates."
                        : $"Der Akkustand liegt bei {battery.ChargePercent} %. Schließe den PC vor der Updateinstallation an das Stromnetz an.",
                    en ? "Continue anyway" : "Trotzdem fortfahren",
                    en ? "Cancel" : "Abbrechen");
                if (await batteryWarning.ShowThemedAsync() != ContentDialogResult.Primary)
                {
                    UpdateWingetSelectionButton();
                    return;
                }
            }
            bool containsEaApp = selected.Any(package =>
                package.Id.Equals("ElectronicArts.EADesktop", StringComparison.OrdinalIgnoreCase));
            var confirmation = CommonUiBuilder.CreateConfirmation(
                RootGrid.XamlRoot,
                en ? "Install selected updates?" : "Ausgewählte Updates installieren?",
                containsEaApp
                    ? (en
                        ? "The EA app is selected. Its installer previously restarted this PC without warning. WinVora will now open installers visibly, but a publisher installer may still request or initiate a restart. Save your work before continuing."
                        : "Die EA App ist ausgewählt. Ihr Installer hat diesen PC bereits ohne Warnung neu gestartet. WinVora öffnet Installer jetzt sichtbar, trotzdem kann ein Hersteller-Installer einen Neustart anfordern oder auslösen. Speichere vor dem Fortfahren deine Arbeit.")
                    : (en
                        ? "Publisher installers will be shown visibly. Some installers may request a restart. Save your work before continuing."
                        : "Die Installer der Hersteller werden sichtbar geöffnet. Einige Installer können einen Neustart verlangen. Speichere vor dem Fortfahren deine Arbeit."),
                en ? "Install" : "Installieren",
                en ? "Cancel" : "Abbrechen");

            var confirmationFocus = FocusManager.GetFocusedElement(RootGrid.XamlRoot) as Control;
            var confirmationResult = install != null ? ContentDialogResult.Primary : await confirmation.ShowThemedAsync();
            confirmationFocus?.Focus(FocusState.Programmatic);
            if (confirmationResult != ContentDialogResult.Primary ||
                (selected.Count > 1 && !await OfferRestorePointAsync()))
            {
                UpdateWingetSelectionButton();
                return;
            }

            using var updatePowerGuard = new UpdatePowerGuard();
            updatePowerGuard.Start();

            RefreshButton.IsEnabled = false;
            StartUpdateButton.IsEnabled = false;
            CancelUpdateButton.Visibility = Visibility.Visible;
            CancelUpdateButton.IsEnabled = true;
            UpdateProgressPanel.Visibility = Visibility.Visible;
            UpdateProgressBar.Maximum = selected.Count;
            UpdateProgressBar.Value = 0;
            if (RootGrid.Resources["AppAccentBrush"] is SolidColorBrush progressAccent)
                UpdateProgressBar.Foreground = progressAccent;

            var results = new List<(WingetPackage Package, WingetUpdateResult Result)>();
            string? activePackageId = null;

            var progress = new Progress<WingetUpdateProgress>(p =>
            {
                string phaseText = p.Phase switch
                {
                    WingetUpdatePhase.Downloading => en ? "Downloading" : "Wird heruntergeladen",
                    WingetUpdatePhase.Installing => en ? "Installer is running" : "Installer läuft",
                    _ => en ? "Waiting for completion" : "Warte auf Abschluss"
                };
                CurrentPackageStatusText.Text = string.IsNullOrWhiteSpace(p.Text)
                    ? phaseText
                    : $"{phaseText} · {p.Text}" +
                      (string.IsNullOrWhiteSpace(p.Speed) ? "" : $" · {p.Speed}") +
                      (string.IsNullOrWhiteSpace(p.Eta) ? "" : $" · {(en ? "Remaining" : "Restzeit")} {p.Eta}");

                if (activePackageId != null)
                    SetWingetCardStatus(activePackageId, phaseText, "AppWarningBrush");

                if (p.Percent.HasValue)
                {
                    CurrentPackageProgressBar.IsIndeterminate = false;
                    CurrentPackageProgressBar.Value = p.Percent.Value;
                }
                else
                {
                    CurrentPackageProgressBar.IsIndeterminate = true;
                }
                if (activePackageId != null)
                    SetWingetCardProgress(activePackageId, p.Percent, visible: true);
            });

            for (int i = 0; i < selected.Count; i++)
            {
                var pkg = selected[i];
                activePackageId = pkg.Id;
                SetWingetCardStatus(pkg.Id, en ? "Installing" : "Wird installiert", "AppWarningBrush");
                SetWingetCardProgress(pkg.Id, null, visible: true);
                SetWingetCardProgressColor(pkg.Id, "AppAccentBrush");
                SetGlobalStatus(install != null
                    ? (en ? $"Installing {pkg.Name}..." : $"{pkg.Name} wird installiert...")
                    : (en ? $"Updating {pkg.Name}..." : $"{pkg.Name} wird aktualisiert..."));
                UpdateProgressText.Text = en
                    ? $"Installing {pkg.Name} ({i + 1}/{selected.Count})..."
                    : $"Installiere {pkg.Name} ({i + 1}/{selected.Count})...";
                CurrentPackageStatusText.Text = "";
                CurrentPackageProgressBar.IsIndeterminate = true;
                CurrentPackageProgressBar.Value = 0;

                if (_updateOperations.Token.IsCancellationRequested)
                    break;

                Logger.Log($"{(install != null ? "Installation" : "Programm-Update")} gestartet: {pkg.Name} [{pkg.Id}] {pkg.Version} -> {pkg.Available}");
                bool pendingRestartBefore = RestartDetectionService.IsRestartPending();
                var result = await UpgradeWithElevationAsync(
                    pkg.Id,
                    pkg.Name,
                    progress,
                    _updateOperations.Token,
                    en);
                bool pendingRestartAfter = RestartDetectionService.IsRestartPending();
                if (!pendingRestartBefore && pendingRestartAfter && result.Status == WingetUpdateStatus.Successful)
                    result = result with
                    {
                        Status = WingetUpdateStatus.RestartRequired,
                        RestartRequired = true,
                        Message = en ? "Installed; Windows reports that a restart is required." : "Installiert; Windows meldet einen erforderlichen Neustart."
                    };

                results.Add((pkg, result));
                SetWingetCardStatus(pkg.Id,
                    result.Status switch
                    {
                        WingetUpdateStatus.Successful => en ? "✓ Installed" : "✓ Installiert",
                        WingetUpdateStatus.RestartRequired => en ? "Restart required" : "Neustart erforderlich",
                        WingetUpdateStatus.Cancelled => en ? "Cancelled" : "Abgebrochen",
                        WingetUpdateStatus.Unverified => en ? "Not confirmed" : "Nicht bestätigt",
                        _ => en ? "Failed" : "Fehlgeschlagen"
                    },
                    result.Status switch
                    {
                        WingetUpdateStatus.Successful => "AppSuccessBrush",
                        WingetUpdateStatus.RestartRequired => "AppWarningBrush",
                        WingetUpdateStatus.Cancelled => "AppNeutralStatusBrush",
                        WingetUpdateStatus.Unverified => "AppWarningBrush",
                        _ => "AppErrorBrush"
                    });
                Logger.Log($"Programm-Update beendet: {pkg.Name} [{pkg.Id}], Status={result.Status}, " +
                           $"ExitCode=0x{unchecked((uint)result.ExitCode):X8}, Meldung={result.Message}");

                CurrentPackageProgressBar.IsIndeterminate = false;
                CurrentPackageProgressBar.Value = 100;
                SetWingetCardProgress(pkg.Id, 100, visible: true);
                SetWingetCardProgressColor(pkg.Id, result.Status switch
                {
                    WingetUpdateStatus.Successful or WingetUpdateStatus.RestartRequired => "AppSuccessBrush",
                    WingetUpdateStatus.Failed => "AppErrorBrush",
                    WingetUpdateStatus.Cancelled => "AppNeutralStatusBrush",
                    _ => "AppWarningBrush"
                });
                UpdateProgressBar.Value = i + 1;
            }
            activePackageId = null;

            bool cancelled = _updateOperations.Token.IsCancellationRequested;
            if (!cancelled)
            {
                CurrentPackageStatusText.Text = en
                    ? "Verifying installed versions..."
                    : "Installierte Versionen werden überprüft...";
                foreach (var item in results.Where(item =>
                             item.Result.Status is WingetUpdateStatus.Successful or WingetUpdateStatus.RestartRequired))
                {
                    SetWingetCardStatus(item.Package.Id, en ? "Verifying" : "Wird geprüft", "AppWarningBrush");
                    SetWingetCardProgress(item.Package.Id, null, visible: true);
                    SetWingetCardProgressColor(item.Package.Id, "AppAccentBrush");
                }
                results = await VerifyUpdateResultsAsync(results, en, _updateOperations.Token);
            }

            foreach (var item in results)
                LogWingetUpdateActivity(item.Package, item.Result);

            int successCount = results.Count(item => item.Result.Status == WingetUpdateStatus.Successful);
            int failedCount = results.Count(item => item.Result.Status == WingetUpdateStatus.Failed);
            int cancelledCount = results.Count(item => item.Result.Status == WingetUpdateStatus.Cancelled) +
                                 Math.Max(0, selected.Count - results.Count);
            int restartCount = results.Count(item => item.Result.RestartRequired);
            int unverifiedCount = results.Count(item => item.Result.Status == WingetUpdateStatus.Unverified);
            LogUpdateSession(results, selected.Count - results.Count, en);
            UpdateProgressText.Text = cancelled
                ? (en ? "Update process cancelled." : "Updatevorgang abgebrochen.")
                : failedCount > 0
                    ? (en ? $"Finished with {failedCount} error(s)." : $"Mit {failedCount} Fehler(n) beendet.")
                    : cancelledCount > 0 || unverifiedCount > 0
                        ? (en ? "Finished. Not every update was installed or confirmed." : "Beendet. Nicht jedes Update wurde installiert oder bestätigt.")
                        : install != null
                            ? (en ? "All selected programs were installed." : "Alle ausgewählten Programme wurden installiert.")
                            : (en ? "All selected updates were installed." : "Alle ausgewählten Updates wurden installiert.");
            CurrentPackageStatusText.Text = "";
            string overallProgressBrush = cancelled
                ? "AppNeutralStatusBrush"
                : failedCount > 0
                    ? "AppErrorBrush"
                    : unverifiedCount > 0 || restartCount > 0
                        ? "AppWarningBrush"
                        : "AppSuccessBrush";
            if (RootGrid.Resources[overallProgressBrush] is SolidColorBrush overallBrush)
                UpdateProgressBar.Foreground = overallBrush;

            if (successCount > 0)
            {
                LogActivity("\uE895",
                    install != null ? $"{successCount} Programm(e) installiert" : $"{successCount} Programm(e) aktualisiert",
                    install != null ? $"{successCount} program(s) installed" : $"{successCount} program(s) updated");
            }

            if (_settings.NotifyUpdateCompletion || (restartCount > 0 && _settings.NotifyRestartRequired))
            {
                bool notificationShown = NotificationService.ShowUpdateSummary(
                    successCount, failedCount, cancelledCount,
                    _settings.NotifyRestartRequired ? restartCount : 0,
                    unverifiedCount);
                if (!notificationShown)
                {
                    ShowInfo(Localization.CurrentLanguage == "en"
                            ? "Updates finished. The Windows notification was unavailable, so this message is shown in WinVora."
                            : "Updates abgeschlossen. Die Windows-Benachrichtigung war nicht verfügbar; deshalb erscheint diese Meldung in WinVora.",
                        failedCount > 0 ? InfoBarSeverity.Warning : InfoBarSeverity.Success);
                }
            }

            // Die Seite bereits vor dem Bericht mit dem geprüften Stand
            // aktualisieren. So zeigt der Hintergrund nicht weiter die alte
            // Auswahl und ein Exitcode 0 wird nicht blind als Erfolg gewertet.
            if (_cachedPackages != null)
            {
                RenderWingetPackagesPreservingState(_cachedPackages);
                RestoreVerifiedCardStatuses(results, en);
            }

            await ShowUpdateSummaryAsync(results, selected.Count - results.Count);

            // Kurz die Abschlussmeldung stehen lassen, dann automatisch neu laden
            await Task.Delay(2000);
            UpdateProgressPanel.Visibility = Visibility.Collapsed;
            CancelUpdateButton.Visibility = Visibility.Collapsed;
            SetGlobalStatus(null);

            // Nach einer Installation ist der Cache veraltet - erzwungener Reload.
            _cachedPackages = null;
            _updateOperations.CompleteInstall();
            await LoadWinget(forceRefresh: true);
        }

        private void SetWingetCardStatus(string packageId, string text, string brushKey)
        {
            if (!_wingetStatusBadges.TryGetValue(packageId, out var badge)) return;
            badge.Text = text;
            if (RootGrid.Resources[brushKey] is SolidColorBrush brush)
                badge.Foreground = brush;
        }

        private void CancelUpdate_Click(object sender, RoutedEventArgs e)
        {
            CancelUpdateButton.IsEnabled = false;
            CurrentPackageStatusText.Text = Localization.CurrentLanguage == "en"
                ? "Cancelling current installer..."
                : "Aktueller Installer wird abgebrochen...";
            _updateOperations.Cancel();
            Logger.Log("Programm-Update wurde vom Benutzer abgebrochen.");
        }

        private void SetWingetCardProgress(string packageId, double? percent, bool visible)
        {
            if (!_wingetCardProgressBars.TryGetValue(packageId, out var progressBar)) return;
            progressBar.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            progressBar.IsIndeterminate = visible && !percent.HasValue;
            if (percent.HasValue)
                progressBar.Value = Math.Clamp(percent.Value, 0, 100);
        }

        private void SetWingetCardProgressColor(string packageId, string brushKey)
        {
            if (_wingetCardProgressBars.TryGetValue(packageId, out var progressBar) &&
                RootGrid.Resources[brushKey] is SolidColorBrush brush)
                progressBar.Foreground = brush;
        }

        private void RenderWingetPackagesPreservingState(List<WingetPackage> packages)
        {
            double scrollOffset = MainContentScrollViewer.VerticalOffset;
            // WinGet kann dieselbe Paket-ID mehrfach liefern, wenn ein Programm in
            // mehreren Versionen parallel installiert ist.
            var selections = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in _wingetRows)
                selections[row.Package.Id] = row.Toggle.IsChecked == true;
            RenderWingetPackages(packages);
            foreach (var row in _wingetRows)
                if (selections.TryGetValue(row.Package.Id, out bool selected))
                    row.Toggle.IsChecked = selected;
            UpdateWingetSelectionButton();
            MainContentScrollViewer.ChangeView(null, scrollOffset, null, disableAnimation: true);
        }

        private WingetPackage? Parse(string line, int[]? columns = null)
        {
            columns ??= _wingetColumns;
            return WingetTableParser.Parse(line, columns);
        }

        private void WingetClearSearch_Click(object sender, RoutedEventArgs e)
        {
            WingetSearchBox.Text = "";
            WingetSearchBox.Focus(FocusState.Programmatic);
        }
    }
}
