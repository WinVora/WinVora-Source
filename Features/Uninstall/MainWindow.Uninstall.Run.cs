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

            bool en = Localization.CurrentLanguage == "en";
            var confirmation = CommonUiBuilder.CreateConfirmation(
                RootGrid.XamlRoot,
                en ? "Uninstall " + selected.Count + " programs?" : selected.Count + " Programme deinstallieren?",
                en
                    ? "WinVora starts every publisher uninstaller separately. Program data and settings may be removed. Review each uninstall wizard before continuing."
                    : "WinVora startet jeden Hersteller-Deinstaller einzeln. Programmdaten und Einstellungen können entfernt werden. Prüfe jeden Assistenten vor dem Fortfahren.",
                en ? "Start" : "Starten",
                en ? "Cancel" : "Abbrechen");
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
                    Title = en ? "Next: " + program.DisplayName : "Als Nächstes: " + program.DisplayName,
                    Content = en
                        ? "Start this program's uninstaller, skip it, or stop the remaining queue."
                        : "Starte den Deinstaller dieses Programms, überspringe es oder beende die restliche Warteschlange.",
                    PrimaryButtonText = en ? "Uninstall" : "Deinstallieren",
                    SecondaryButtonText = en ? "Skip" : "Überspringen",
                    CloseButtonText = en ? "Stop queue" : "Warteschlange beenden",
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
                UninstallStatusText.Text = en
                    ? "Starting " + program.DisplayName + " (" + (index + 1) + "/" + selected.Count + ")"
                    : "Starte " + program.DisplayName + " (" + (index + 1) + "/" + selected.Count + ")";
                UninstallStatusDetailText.Text = en
                    ? "Waiting for the publisher uninstaller."
                    : "Warte auf den Hersteller-Deinstaller.";

                (bool success, string message) result;
                try
                {
                    result = await Task.Run(() => InstalledProgramsService.Uninstall(program));
                }
                catch (Exception ex)
                {
                    Logger.LogError($"Deinstaller für '{program.DisplayName}' starten", ex);
                    result = (false, en
                        ? "The uninstaller could not be started. See the diagnostic log for details."
                        : "Der Deinstaller konnte nicht gestartet werden. Details stehen im Diagnoseprotokoll.");
                }
                if (result.success) started++; else failed++;
                if (!result.success)
                    Logger.Log($"Deinstallation '{program.DisplayName}' nicht gestartet: {result.message}");
                LogActivity(
                    result.success ? "\uE74D" : "\uEA39",
                    result.success ? "Deinstaller für " + program.DisplayName + " gestartet" : "Deinstallation von " + program.DisplayName + " fehlgeschlagen",
                    result.success ? "Uninstaller for " + program.DisplayName + " started" : "Uninstalling " + program.DisplayName + " failed",
                    result.success ? "Successful" : "Failed");

                if (result.success && index < selected.Count - 1)
                {
                    var nextDialog = CommonUiBuilder.CreateConfirmation(
                        RootGrid.XamlRoot,
                        en ? "Continue with the next program?" : "Mit dem nächsten Programm fortfahren?",
                        en
                            ? "Finish the current uninstall wizard first. WinVora waits for your confirmation so multiple uninstallers do not run simultaneously."
                            : "Schließe zuerst den aktuellen Deinstallationsassistenten ab. WinVora wartet auf deine Bestätigung, damit nicht mehrere Deinstaller gleichzeitig laufen.",
                        en ? "Start next" : "Nächstes starten",
                        en ? "Stop queue" : "Warteschlange beenden");
                    if (await nextDialog.ShowThemedAsync() != ContentDialogResult.Primary) break;
                }
                else if (result.success)
                {
                    var finishedDialog = CommonUiBuilder.CreateConfirmation(
                        RootGrid.XamlRoot,
                        en ? "Finish the uninstall" : "Deinstallation abschließen",
                        en
                            ? "Complete and close the publisher uninstall wizard, then let WinVora verify the result."
                            : "Schließe den Hersteller-Assistenten vollständig ab. Danach prüft WinVora das Ergebnis.",
                        en ? "Verify" : "Prüfen",
                        en ? "Skip verification" : "Prüfung überspringen");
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
            UninstallStatusText.Text = en
                ? started + " started · " + confirmedRemoved + " removed · " + skipped + " skipped · " + failed + " failed"
                : started + " gestartet · " + confirmedRemoved + " entfernt · " + skipped + " übersprungen · " + failed + " fehlgeschlagen";
            UninstallStatusDetailText.Text = en
                ? "The program list is being refreshed."
                : "Die Programmliste wird aktualisiert.";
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
            bool confirmEnglish = Localization.CurrentLanguage == "en";
            bool confirmed = await ConfirmAsync(
                confirmEnglish ? "Uninstall program?" : "Programm deinstallieren?",
                confirmEnglish
                    ? $"\"{program.DisplayName}\" will be uninstalled. Personal settings, saved games or program data may be lost. " +
                      "Back up important data and continue only if you really want to remove the program."
                    : $"\"{program.DisplayName}\" wird deinstalliert. Persönliche Einstellungen, Spielstände oder Programmdaten können dabei verloren gehen. " +
                      "Sichere wichtige Daten und fahre nur fort, wenn du das Programm wirklich entfernen möchtest.",
                confirmEnglish ? "Uninstall" : "Deinstallieren");

            if (!confirmed) return;
            if (!await OfferRestorePointAsync()) return;

            if (!_uninstallOperations.TryBeginUninstall()) return;
            try
            {
            sourceButton.IsEnabled = false;
            UninstallRefreshButton.IsEnabled = false;

            bool en = Localization.CurrentLanguage == "en";
            UninstallStatusPanel.Visibility = Visibility.Visible;
            UninstallStatusRing.IsActive = true;
            UninstallStatusRing.Visibility = Visibility.Visible;
            UninstallStatusIcon.Visibility = Visibility.Collapsed;
            UninstallStatusText.Text = en ? $"Preparing {program.DisplayName}..." : $"{program.DisplayName} wird vorbereitet...";
            UninstallStatusDetailText.Text = en ? "Waiting for the program's uninstaller." : "Der Deinstaller des Programms wird aufgerufen.";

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
                message = en
                    ? "The uninstaller could not be started. See the diagnostic log for details."
                    : "Der Deinstaller konnte nicht gestartet werden. Details stehen im Diagnoseprotokoll.";
            }
            Logger.Log($"Deinstallation '{program.DisplayName}': {(success ? "gestartet" : "Fehler")} - {message}");

            UninstallStatusRing.IsActive = false;
            UninstallStatusRing.Visibility = Visibility.Collapsed;
            UninstallStatusIcon.Visibility = Visibility.Visible;
            UninstallStatusIcon.Glyph = success ? "\uE73E" : "\uEA39";
            UninstallStatusIcon.Foreground = (SolidColorBrush)RootGrid.Resources[success ? "AppSuccessBrush" : "AppErrorBrush"];
            UninstallStatusText.Text = success
                ? (en ? "Uninstaller started" : "Deinstaller gestartet")
                : (en ? "Uninstall could not be started" : "Deinstallation konnte nicht gestartet werden");
            UninstallStatusDetailText.Text = message;

            if (success)
            {
                LogActivity("\uE74D",
                    $"Deinstaller für {program.DisplayName} gestartet",
                    $"Uninstaller for {program.DisplayName} started");
                ScheduleDashboardRefresh();

                bool verify = waitedForExit;
                if (!waitedForExit)
                {
                    var finishedDialog = CommonUiBuilder.CreateConfirmation(
                        RootGrid.XamlRoot,
                        en ? "Finish the uninstall" : "Deinstallation abschließen",
                        en
                            ? "Complete and close the publisher uninstall wizard. WinVora can then verify that the program was removed."
                            : "Schließe den Hersteller-Deinstaller vollständig. Danach kann WinVora prüfen, ob das Programm entfernt wurde.",
                        en ? "Verify now" : "Jetzt prüfen",
                        en ? "Later" : "Später");
                    verify = await finishedDialog.ShowThemedAsync() == ContentDialogResult.Primary;
                }
                bool removed = false;
                if (verify)
                {
                    UninstallStatusRing.IsActive = true;
                    UninstallStatusRing.Visibility = Visibility.Visible;
                    UninstallStatusIcon.Visibility = Visibility.Collapsed;
                    UninstallStatusText.Text = en ? "Verifying uninstall..." : "Deinstallation wird geprüft...";
                    UninstallStatusDetailText.Text = en ? "Refreshing the installed program registry." : "Die Liste installierter Programme wird neu eingelesen.";
                    var countdown = new Progress<int>(seconds =>
                    {
                        UninstallStatusDetailText.Text = en
                            ? $"Refreshing the program registry · {seconds}s remaining"
                            : $"Programmliste wird geprüft · noch {seconds} s";
                    });
                    removed = await IsProgramRemovedAsync(program, countdown);
                    _uninstallOperations.CompleteUninstall();
                    await LoadInstalledPrograms();
                    if (removed)
                    {
                        ShowInfo(en ? $"{program.DisplayName} was removed." : $"{program.DisplayName} wurde entfernt.", InfoBarSeverity.Success);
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
                    $"Deinstallation von {program.DisplayName} konnte nicht gestartet werden",
                    $"Could not start uninstalling {program.DisplayName}",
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
            bool en = Localization.CurrentLanguage == "en";
            ShowInfo(en
                ? "The program is still registered. Finish the uninstaller and check again."
                : "Das Programm ist noch registriert. Schließe den Deinstaller und prüfe erneut.",
                InfoBarSeverity.Warning);
            var retry = new Button { Content = en ? "Check again" : "Erneut prüfen" };
            retry.Click += async (_, __) =>
            {
                retry.IsEnabled = false;
                UninstallStatusPanel.Visibility = Visibility.Visible;
                UninstallStatusRing.IsActive = true;
                UninstallStatusRing.Visibility = Visibility.Visible;
                var countdown = new Progress<int>(seconds =>
                {
                    UninstallStatusText.Text = en ? "Verifying uninstall..." : "Deinstallation wird geprüft...";
                    UninstallStatusDetailText.Text = en ? $"{seconds}s remaining" : $"Noch {seconds} s";
                });
                bool removed = await IsProgramRemovedAsync(program, countdown);
                await LoadInstalledPrograms();
                if (removed)
                {
                    AppInfoBar.IsOpen = false;
                    AppInfoBar.ActionButton = null;
                    ShowInfo(en ? $"{program.DisplayName} was removed." : $"{program.DisplayName} wurde entfernt.", InfoBarSeverity.Success);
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
