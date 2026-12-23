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
        private async Task<WingetUpdateResult> UpgradeWithElevationAsync(
            string packageId,
            string packageName,
            IProgress<WingetUpdateProgress> progress,
            CancellationToken cancellationToken,
            bool english)
        {
            bool knownElevation = WingetElevationPolicy.RequiresElevationBeforeInstall(packageId) ||
                                  _settings.ElevatedUpdateIds.Contains(packageId, StringComparer.OrdinalIgnoreCase);
            bool knownShutdown = WingetElevationPolicy.RequiresApplicationShutdown(packageId) ||
                                 _settings.ShutdownUpdateIds.Contains(packageId, StringComparer.OrdinalIgnoreCase);
            if (knownElevation || knownShutdown)
            {
                bool approved = await ConfirmUpdateRequirementsAsync(
                    packageName, english, knownElevation, knownShutdown);
                if (!approved)
                {
                    return new WingetUpdateResult(
                        WingetUpdateStatus.Cancelled,
                        1223,
                        Localization.In(english, "Updates.InstallationAsAdministratorWasNot"),
                        false);
                }

                if (knownShutdown)
                {
                    ApplicationCloseDecision closeDecision = await EnsureApplicationClosedForUpdateAsync(
                        packageId, packageName, cancellationToken);
                    if (closeDecision != ApplicationCloseDecision.Closed)
                    {
                        bool cancelled = closeDecision == ApplicationCloseDecision.Cancelled;
                        return new WingetUpdateResult(
                            cancelled ? WingetUpdateStatus.Cancelled : WingetUpdateStatus.Failed,
                            cancelled ? 1223 : unchecked((int)0x80073D02),
                            cancelled
                                ? Localization.T("Update.CloseCancelled")
                                : Localization.F("Update.CloseFailed", packageName),
                            false);
                    }
                }

                return knownElevation
                    ? await RunElevatedUpdateAsync(packageId, packageName, progress, cancellationToken, english, knownShutdown)
                    : await _wingetUpdateService.UpgradeAsync(packageId, progress, cancellationToken);
            }

            var result = await _wingetUpdateService.UpgradeAsync(packageId, progress, cancellationToken);
            if (cancellationToken.IsCancellationRequested ||
                (!result.RequiresElevation && !result.RequiresApplicationShutdown))
                return result;

            if (result.RequiresElevation && !_settings.ElevatedUpdateIds.Contains(packageId, StringComparer.OrdinalIgnoreCase))
                _settings.ElevatedUpdateIds.Add(packageId);
            if (result.RequiresApplicationShutdown && !_settings.ShutdownUpdateIds.Contains(packageId, StringComparer.OrdinalIgnoreCase))
                _settings.ShutdownUpdateIds.Add(packageId);
            _settings.Save();

            bool retryApproved = await ConfirmUpdateRequirementsAsync(
                packageName, english, result.RequiresElevation, result.RequiresApplicationShutdown);
            if (!retryApproved)
            {
                return result with
                {
                    Status = WingetUpdateStatus.Cancelled,
                    Message = Localization.In(english, "Updates.InstallationAsAdministratorWasNot")
                };
            }

            if (result.RequiresApplicationShutdown)
            {
                ApplicationCloseDecision closeDecision = await EnsureApplicationClosedForUpdateAsync(
                    packageId, packageName, cancellationToken);
                if (closeDecision != ApplicationCloseDecision.Closed)
                {
                    bool cancelled = closeDecision == ApplicationCloseDecision.Cancelled;
                    return result with
                    {
                        Status = cancelled ? WingetUpdateStatus.Cancelled : WingetUpdateStatus.Failed,
                        ExitCode = cancelled ? 1223 : result.ExitCode,
                        Message = cancelled
                            ? Localization.T("Update.CloseCancelled")
                            : Localization.F("Update.CloseFailed", packageName)
                    };
                }
            }

            return result.RequiresElevation
                ? await RunElevatedUpdateAsync(packageId, packageName, progress, cancellationToken, english, result.RequiresApplicationShutdown)
                : await _wingetUpdateService.UpgradeAsync(packageId, progress, cancellationToken);
        }

        private async Task<bool> ConfirmUpdateRequirementsAsync(
            string packageName,
            bool english,
            bool needsElevation,
            bool closesApplication)
        {
            var confirmation = CommonUiBuilder.CreateConfirmation(
                RootGrid.XamlRoot,
                needsElevation
                    ? Localization.In(english, "Updates.AdministratorPermissionRequired")
                    : Localization.In(english, "Updates.AppMustBeClosed"),
                closesApplication
                    ? needsElevation
                        ? Localization.In(english, "Updates.WinVoraWillCloseForThis", packageName)
                        : Localization.In(english, "Updates.WinVoraWillCloseForThisUpdate", packageName)
                    : Localization.In(english, "Updates.CanOnlyBeUpdatedWith", packageName),
                needsElevation
                    ? Localization.In(english, "Updates.InstallAsAdministrator")
                    : Localization.In(english, "Updates.CloseAndInstall"),
                Localization.In(english, "Common.Cancel"));
            var previousFocus = FocusManager.GetFocusedElement(RootGrid.XamlRoot) as Control;
            var result = await confirmation.ShowThemedAsync();
            previousFocus?.Focus(FocusState.Programmatic);
            return result == ContentDialogResult.Primary;
        }

        private async Task<WingetUpdateResult> RunElevatedUpdateAsync(
            string packageId,
            string packageName,
            IProgress<WingetUpdateProgress> progress,
            CancellationToken cancellationToken,
            bool english,
            bool forceApplicationShutdown)
        {
            Logger.Log($"Administratorrechte für Programm-Update erforderlich: {packageName} [{packageId}].");
            SetWingetCardStatus(
                packageId,
                Localization.In(english, "Updates.AdministratorApproval"),
                "AppWarningBrush");
            SetGlobalStatus(Localization.In(english, "Updates.NeedsAdministratorApproval", packageName));

            return await _wingetUpdateService.UpgradeElevatedAsync(
                packageId,
                progress,
                cancellationToken,
                forceApplicationShutdown);
        }
    }
}
