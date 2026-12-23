using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ToolkitControls = CommunityToolkit.WinUI.Controls;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private async void UninstallSelected_Click(object sender, RoutedEventArgs e)
        {
            if (_isUninstalling) return;
            var selected = _uninstallRows
                .Where(row => _viewState.IsProgramSelected(InstalledProgramsService.BuildProgramIdentity(row.Program)))
                .Select(row => row.Program)
                .ToList();
            if (selected.Count == 0) return;
            var confirmation = CommonUiBuilder.CreateConfirmation(
                RootGrid.XamlRoot,
                Localization.F(selected.Count == 1 ? "Uninstall.UninstallOneProgram" : "Uninstall.UninstallPrograms", selected.Count),
                Localization.T("Uninstall.WinVoraStartsEveryPublisherUninstaller"),
                Localization.T("Uninstall.Start"),
                Localization.T("Common.Cancel"));
            if (await confirmation.ShowThemedAsync() != ContentDialogResult.Primary) return;
            if (!await OfferRestorePointAsync()) return;

            if (!_uninstallOperations.TryBeginUninstall()) return;
            try
            {
            UpdateUninstallSelectionAction();
            UninstallRefreshButton.IsEnabled = false;
            int started = 0;
            int failed = 0;
            int skipped = 0;
            int confirmedRemoved = 0;

            for (int index = 0; index < selected.Count; index++)
            {
                var program = selected[index];
                var itemDialog = new ContentDialog
                {
                    XamlRoot = RootGrid.XamlRoot,
                    Title = Localization.F("Uninstall.Next", program.DisplayName),
                    Content = Localization.T("Uninstall.StartThisProgramUninstallerSkip"),
                    PrimaryButtonText = Localization.T("Uninstall.UninstallButton"),
                    SecondaryButtonText = Localization.T("Uninstall.Skip"),
                    CloseButtonText = Localization.T("Uninstall.StopQueue"),
                    DefaultButton = ContentDialogButton.Primary
                };
                var itemChoice = await itemDialog.ShowThemedAsync();
                if (itemChoice == ContentDialogResult.None) break;
                if (itemChoice == ContentDialogResult.Secondary)
                {
                    skipped++;
                    continue;
                }
                UninstallStatusPanel.Visibility = Visibility.Visible;
                UninstallStatusRing.IsActive = true;
                UninstallStatusRing.Visibility = Visibility.Visible;
                UninstallStatusIcon.Visibility = Visibility.Collapsed;
                UninstallStatusText.Text = Localization.F("Uninstall.Starting", program.DisplayName, index + 1, selected.Count);
                UninstallStatusDetailText.Text = Localization.T("Uninstall.WaitingForPublisherUninstaller");

                (bool success, string message) result;
                try
                {
                    result = await Task.Run(() => InstalledProgramsService.Uninstall(program));
                }
                catch (Exception ex)
                {
                    Logger.LogError($"Deinstaller für '{program.DisplayName}' starten", ex);
                    result = (false, Localization.T("Uninstall.UninstallerCouldNotBeStartedSee"));
                }
                if (result.success) started++; else failed++;
                if (!result.success)
                    Logger.Log($"Deinstallation '{program.DisplayName}' nicht gestartet: {result.message}");
                LogActivity(
                    result.success ? "\uE74D" : "\uEA39",
                    result.success ? Localization.Both("Uninstall.UninstallerForStarted", program.DisplayName) : Localization.Both("Uninstall.UninstallingFailed", program.DisplayName),
                    result.success ? "Successful" : "Failed");

                if (result.success && index < selected.Count - 1)
                {
                    var nextDialog = CommonUiBuilder.CreateConfirmation(
                        RootGrid.XamlRoot,
                        Localization.T("Uninstall.ContinueWithNextProgram"),
                        Localization.T("Uninstall.FinishCurrentUninstallWizardFirst"),
                        Localization.T("Uninstall.StartNext"),
                        Localization.T("Uninstall.StopQueue"));
                    if (await nextDialog.ShowThemedAsync() != ContentDialogResult.Primary) break;
                }
                else if (result.success)
                {
                    var finishedDialog = CommonUiBuilder.CreateConfirmation(
                        RootGrid.XamlRoot,
                        Localization.T("Uninstall.FinishUninstall"),
                        Localization.T("Uninstall.CompleteAndClosePublisherUninstall"),
                        Localization.T("Uninstall.Verify"),
                        Localization.T("Uninstall.SkipVerification"));
                    if (await finishedDialog.ShowThemedAsync() != ContentDialogResult.Primary)
                        continue;
                }
                if (result.success && await IsProgramRemovedAsync(program))
                    confirmedRemoved++;
            }

            UninstallRefreshButton.IsEnabled = true;
            UninstallStatusRing.IsActive = false;
            UninstallStatusRing.Visibility = Visibility.Collapsed;
            UninstallStatusIcon.Visibility = Visibility.Visible;
            UninstallStatusIcon.Glyph = failed == 0 ? "\uE73E" : "\uEA39";
            UninstallStatusText.Text = Localization.F("Uninstall.StartedRemovedSkippedFailed", started, confirmedRemoved, skipped, failed);
            UninstallStatusDetailText.Text = Localization.T("Uninstall.ProgramListIsBeingRefreshed");
            _uninstallOperations.CompleteUninstall();
            await LoadInstalledPrograms();
            }
            finally
            {
                _uninstallOperations.CompleteUninstall();
                UninstallRefreshButton.IsEnabled = true;
                UpdateUninstallSelectionAction();
            }
        }

        private static async Task<bool> IsProgramRemovedAsync(InstalledProgram program, IProgress<int>? countdown = null)
        {
            for (int attempt = 0; attempt < 6; attempt++)
            {
                countdown?.Report(6 - attempt);
                await Task.Delay(1000);
                var programs = await Task.Run(() => InstalledProgramsService.GetInstalledPrograms(resolveIcons: false));
                if (!programs.Any(item =>
                    item.DisplayName.Equals(program.DisplayName, StringComparison.OrdinalIgnoreCase) &&
                    item.UninstallString.Equals(program.UninstallString, StringComparison.OrdinalIgnoreCase)))
                    return true;
            }
            return false;
        }

        private async Task UninstallProgramAsync(InstalledProgram program, Button sourceButton)
        {
            if (_isUninstalling) return;
            bool confirmed = await ConfirmAsync(
                Localization.T("Uninstall.UninstallProgram"),
                Localization.F("Uninstall.WillBeUninstalledPersonalSettings", program.DisplayName),
                Localization.T("Uninstall.UninstallButton"));

            if (!confirmed) return;
            if (!await OfferRestorePointAsync()) return;

            if (!_uninstallOperations.TryBeginUninstall()) return;
            try
            {
            sourceButton.IsEnabled = false;
            UninstallRefreshButton.IsEnabled = false;
            UninstallStatusPanel.Visibility = Visibility.Visible;
            UninstallStatusRing.IsActive = true;
            UninstallStatusRing.Visibility = Visibility.Visible;
            UninstallStatusIcon.Visibility = Visibility.Collapsed;
            UninstallStatusText.Text = Localization.F("Uninstall.Preparing", program.DisplayName);
            UninstallStatusDetailText.Text = Localization.T("Uninstall.WaitingForProgramUninstaller");

            bool success;
            bool waitedForExit = false;
            string message;
            try
            {
                var launch = await InstalledProgramsService.UninstallAndWaitAsync(
                    program,
                    _uninstallOperations.Token);
                success = launch.Success;
                message = launch.Message;
                waitedForExit = launch.WaitedForExit;
            }
            catch (Exception ex)
            {
                Logger.LogError($"Deinstaller für '{program.DisplayName}' starten", ex);
                success = false;
                message = Localization.T("Uninstall.UninstallerCouldNotBeStartedSee");
            }
            Logger.Log($"Deinstallation '{program.DisplayName}': {(success ? "gestartet" : "Fehler")} - {message}");

            UninstallStatusRing.IsActive = false;
            UninstallStatusRing.Visibility = Visibility.Collapsed;
            UninstallStatusIcon.Visibility = Visibility.Visible;
            UninstallStatusIcon.Glyph = success ? "\uE73E" : "\uEA39";
            UninstallStatusIcon.Foreground = (SolidColorBrush)RootGrid.Resources[success ? "AppSuccessBrush" : "AppErrorBrush"];
            UninstallStatusText.Text = success
                ? Localization.T("Uninstall.UninstallerStarted")
                : Localization.T("Uninstall.UninstallCouldNotBeStarted");
            UninstallStatusDetailText.Text = message;

            if (success)
            {
                LogActivity("\uE74D",
                    Localization.Both("Uninstall.UninstallerForStarted", program.DisplayName));
                ScheduleDashboardRefresh();

                bool verify = waitedForExit;
                if (!waitedForExit)
                {
                    var finishedDialog = CommonUiBuilder.CreateConfirmation(
                        RootGrid.XamlRoot,
                        Localization.T("Uninstall.FinishUninstall"),
                        Localization.T("Uninstall.CompleteAndClosePublisherUninstallWizard"),
                        Localization.T("Uninstall.VerifyNow"),
                        Localization.T("Uninstall.Later"));
                    verify = await finishedDialog.ShowThemedAsync() == ContentDialogResult.Primary;
                }
                bool removed = false;
                if (verify)
                {
                    UninstallStatusRing.IsActive = true;
                    UninstallStatusRing.Visibility = Visibility.Visible;
                    UninstallStatusIcon.Visibility = Visibility.Collapsed;
                    UninstallStatusText.Text = Localization.T("Uninstall.VerifyingUninstall");
                    UninstallStatusDetailText.Text = Localization.T("Uninstall.RefreshingInstalledProgramRegistry");
                    var countdown = new Progress<int>(seconds =>
                    {
                        UninstallStatusDetailText.Text = Localization.F("Uninstall.RefreshingProgramRegistryRemaining", seconds);
                    });
                    removed = await IsProgramRemovedAsync(program, countdown);
                    _uninstallOperations.CompleteUninstall();
                    await LoadInstalledPrograms();
                    if (removed)
                    {
                        ShowInfo(Localization.F("Uninstall.WasRemoved", program.DisplayName), InfoBarSeverity.Success);
                        if (_settings.OfferUninstallLeftoverScan) await SearchLeftoversAsync(program, reportNothingFound: false);
                    }
                    else
                    {
                        OfferUninstallRecheck(program);
                    }
                }
                else if (_currentPageKey == "Uninstall")
                {
                    _uninstallOperations.CompleteUninstall();
                    await LoadInstalledPrograms();
                }
            }
            else
            {
                LogActivity("\uEA39",
                    Localization.Both("Uninstall.CouldNotStartUninstalling", program.DisplayName),
                    "Failed");
            }

            if (sourceButton.XamlRoot != null)
                sourceButton.IsEnabled = true;
            UninstallRefreshButton.IsEnabled = true;
            if (success)
            {
                await Task.Delay(4000);
                if (_currentPageKey == "Uninstall")
                    UninstallStatusPanel.Visibility = Visibility.Collapsed;
            }
            }
            finally
            {
                _uninstallOperations.CompleteUninstall();
                if (sourceButton.XamlRoot != null)
                    sourceButton.IsEnabled = true;
                UninstallRefreshButton.IsEnabled = true;
                UpdateUninstallSelectionAction();
            }
        }

        private void OfferUninstallRecheck(InstalledProgram program)
        {
            ShowInfo(Localization.T("Uninstall.ProgramIsStillRegisteredFinish"),
                InfoBarSeverity.Warning);
            var retry = new Button { Content = Localization.T("Common.CheckAgain") };
            retry.Click += async (_, __) =>
            {
                retry.IsEnabled = false;
                UninstallStatusPanel.Visibility = Visibility.Visible;
                UninstallStatusRing.IsActive = true;
                UninstallStatusRing.Visibility = Visibility.Visible;
                var countdown = new Progress<int>(seconds =>
                {
                    UninstallStatusText.Text = Localization.T("Uninstall.VerifyingUninstall");
                    UninstallStatusDetailText.Text = Localization.F("Uninstall.Remaining", seconds);
                });
                bool removed = await IsProgramRemovedAsync(program, countdown);
                await LoadInstalledPrograms();
                if (removed)
                {
                    AppInfoBar.IsOpen = false;
                    AppInfoBar.ActionButton = null;
                    ShowInfo(Localization.F("Uninstall.WasRemoved", program.DisplayName), InfoBarSeverity.Success);
                    if (_settings.OfferUninstallLeftoverScan) await SearchLeftoversAsync(program, reportNothingFound: false);
                }
                else
                {
                    OfferUninstallRecheck(program);
                }
            };
            AppInfoBar.ActionButton = retry;
        }
    }
}
