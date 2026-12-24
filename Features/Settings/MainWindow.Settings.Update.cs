using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private (Border Card, StackPanel Content) CreateUpdateSettings(Window settingsWindow)
        {
            // ---- Auto-Update (ganz oben, damit ein verfügbares Update sofort
            //      ins Auge fällt statt unten in der Wartung versteckt zu sein) ----
            var updateCard = MakeSettingsCard(Localization.T("Nav.Updates"), out var updateContent);

            var updateChannelCombo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
            updateChannelCombo.Items.Add(new ComboBoxItem
            {
                Content = Localization.T("Settings.StableReleases"),
                Tag = "Stable"
            });
            updateChannelCombo.Items.Add(new ComboBoxItem
            {
                Content = Localization.T("Settings.BetaReleases"),
                Tag = "Beta"
            });
            updateChannelCombo.SelectedIndex = _settings.UpdateChannel == "Beta" ? 1 : 0;
            PreventClosedComboBoxWheelChange(updateChannelCombo);
            updateChannelCombo.SelectionChanged += (_, __) =>
            {
                if (updateChannelCombo.SelectedItem is not ComboBoxItem item) return;
                _settings.UpdateChannel = item.Tag?.ToString() == "Beta" ? "Beta" : "Stable";
                _settings.Save();
                // Das zuvor gefundene Update kann aus dem anderen Kanal stammen.
                _pendingUpdateInfo = null;
                UpdateAvailableBadge.Visibility = Visibility.Collapsed;
                UpdateNavigationAccessibility();
                UpdateUpdateChannelUi();
            };
            updateContent.Children.Add(MakeLabeledControl(
                Localization.T("Common.UpdateChannel"),
                updateChannelCombo));
            updateContent.Children.Add(new TextBlock
            {
                Text = Localization.T("Settings.BetaReleasesMayContainUnfinished"),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"]
            });

            var updateStatusText = new TextBlock
            {
                Text = _pendingUpdateInfo != null
                    ? Localization.F("Settings.VersionIsAvailableYouHave", _pendingUpdateInfo.Version, CurrentVersion)
                    : Localization.F("Settings.CurrentVersion", CurrentVersion),
                Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundBrush"],
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap
            };
            updateContent.Children.Add(updateStatusText);

            var updateProgressBar = new ProgressBar
            {
                Minimum = 0,
                Maximum = 100,
                Visibility = Visibility.Collapsed,
                Foreground = (SolidColorBrush)RootGrid.Resources["AppAccentBrush"]
            };
            updateContent.Children.Add(updateProgressBar);

            var updateButton = new Button
            {
                // Falls der Hintergrund-Check bereits ein Update gefunden hat,
                // direkt zum Aktualisieren einladen statt erneut suchen zu lassen.
                Content = _pendingUpdateInfo != null
                    ? Localization.T("Settings.UpdateNow")
                    : Localization.T("Settings.CheckUpdate"),
                Style = (Style)Application.Current.Resources["WinVoraAccentButtonStyle"]
            };
            updateButton.Click += async (_, __) =>
                await InstallAppUpdateAsync(settingsWindow, updateButton, updateStatusText, updateProgressBar);
            updateContent.Children.Add(updateButton);

            if (IsBetaBuild)
            {
                var betaHubButton = new Button
                {
                    Content = Localization.T("Settings.OpenBetaCenter")
                };
                betaHubButton.Click += async (_, __) => await ShowBetaHubAsync();

                var betaFeedbackButton = new Button
                {
                    Content = Localization.T("Settings.ReportBetaProblem")
                };
                betaFeedbackButton.Click += async (_, __) => await OpenBetaFeedbackAsync(settingsWindow);
                updateContent.Children.Add(SettingsUiBuilder.CreateButtonRow(betaHubButton, betaFeedbackButton));
            }

            if (IsBetaBuild)
            {
                var returnToStableButton = new Button
                {
                    Content = Localization.T("Settings.ReturnToStableVersion")
                };
                returnToStableButton.Click += async (_, __) => await ReturnToStableAsync(
                    settingsWindow, returnToStableButton, updateButton, updateStatusText, updateProgressBar);
                updateContent.Children.Add(returnToStableButton);
            }

            updateContent.Children.Add(SettingsUiBuilder.CreateGroupTitle(Localization.T("Settings.ProgramUpdates"), RootGrid.Resources));
            AddSettingToggle(updateContent, "Common.NotificationAfterUpdates", _settings.NotifyUpdateCompletion, on => _settings.NotifyUpdateCompletion = on);
            AddSettingToggle(updateContent, "Common.RestartNotifications", _settings.NotifyRestartRequired, on => _settings.NotifyRestartRequired = on);
            AddIgnoredUpdatesSettings(updateContent);
            return (updateCard, updateContent);
        }

        // Sucht bei Bedarf, fragt nach, lädt herunter und übergibt an den Installer.
        private async Task InstallAppUpdateAsync(
            Window settingsWindow,
            Button updateButton,
            TextBlock updateStatusText,
            ProgressBar updateProgressBar)
        {
            bool updateUiEnglish = Localization.CurrentLanguage == "en";
            updateButton.IsEnabled = false;

            UpdateInfo? update = _pendingUpdateInfo;

            if (update == null)
            {
                updateStatusText.Text = Localization.T("Settings.CheckingForUpdates");
                try
                {
                    update = await UpdateService.CheckForUpdateAsync(
                        CurrentVersion,
                        _settings.UpdateChannel == "Beta",
                        _startupCancellation.Token);
                }
                catch (Exception ex)
                {
                    Logger.LogError("CheckForUpdateAsync", ex);
                    updateStatusText.Text = UpdateErrorMessageService.ForCheck(ex, updateUiEnglish);
                    updateButton.IsEnabled = true;
                    return;
                }
            }

            if (update == null)
            {
                updateStatusText.Text = Localization.F("Settings.YouAlreadyHaveLatestVersion", CurrentVersion);
                updateButton.IsEnabled = true;
                return;
            }

            var confirmed = await ConfirmAsync(
                Localization.T("Settings.UpdateAvailable"),
                Localization.F("Settings.VersionIsAvailableYouHaveWinVora", update.Version, CurrentVersion),
                primaryButtonText: Localization.T("Settings.UpdateNowButton"),
                respectDeleteConfirmationSetting: false,
                dialogRoot: (settingsWindow.Content as FrameworkElement)?.XamlRoot);

            if (!confirmed)
            {
                updateStatusText.Text = Localization.F("Settings.UpdateIsAvailableButWas", update.Version);
                updateButton.IsEnabled = true;
                return;
            }

            if (update.IsPrerelease)
            {
                try
                {
                    SettingsBackupService.CreateAutomatic(_settings, "before-beta-update");
                }
                catch (Exception ex)
                {
                    Logger.LogError("Beta-Einstellungssicherung", ex);
                    updateStatusText.Text = Localization.T("Settings.SettingsBackupFailedBetaUpdate");
                    updateButton.IsEnabled = true;
                    return;
                }
            }

            updateProgressBar.Visibility = Visibility.Visible;
            updateProgressBar.Value = 0;
            updateStatusText.Text = Localization.F("Settings.DownloadingVersion", update.Version);

            var progress = new Progress<DownloadProgressInfo>(info =>
            {
                double downloadedMb = info.BytesReceived / 1024.0 / 1024.0;

                if (info.TotalBytes > 0)
                {
                    double percent = (double)info.BytesReceived / info.TotalBytes * 100;
                    double totalMb = info.TotalBytes / 1024.0 / 1024.0;
                    updateProgressBar.IsIndeterminate = false;
                    updateProgressBar.Value = percent;
                    updateStatusText.Text = Localization.F("Settings.DownloadingVersionMB", update.Version, downloadedMb, totalMb);
                }
                else
                {
                    // Server liefert keine Gesamtgröße - trotzdem sichtbar
                    // machen, dass Daten ankommen, statt einen stehenden Text
                    // zu zeigen, der wie ein Hänger aussieht.
                    updateProgressBar.IsIndeterminate = true;
                    updateStatusText.Text = Localization.F("Settings.DownloadingVersionWithoutTotal", update.Version, downloadedMb);
                }
            });

            try
            {
                var installerPath = await UpdateService.DownloadUpdateAsync(
                    update,
                    progress,
                    _startupCancellation.Token);
                Logger.Log($"Update auf Version {update.Version} heruntergeladen, starte Installer.");

                await UpdateService.RunInstallerAsync(update, installerPath, CurrentVersion, _startupCancellation.Token);

                // App schließt sich selbst, damit der Installer die Dateien
                // ungehindert überschreiben kann.
                ExitForInstaller();
            }
            catch (Exception ex)
            {
                Logger.LogError("DownloadUpdateAsync/RunInstaller", ex);
                updateStatusText.Text = UpdateErrorMessageService.ForInstall(ex, updateUiEnglish);
                updateProgressBar.Visibility = Visibility.Collapsed;
                updateButton.IsEnabled = true;
            }
        }

        // Installiert die neueste stabile Version über eine Beta.
        private async Task ReturnToStableAsync(
            Window settingsWindow,
            Button returnToStableButton,
            Button updateButton,
            TextBlock updateStatusText,
            ProgressBar updateProgressBar)
        {
            bool updateUiEnglish = Localization.CurrentLanguage == "en";
            returnToStableButton.IsEnabled = false;
            updateButton.IsEnabled = false;
            updateStatusText.Text = Localization.T("Settings.FindingLatestStableVersion");

            string previousChannel = _settings.UpdateChannel;
            try
            {
                var stableRelease = await UpdateService.GetLatestStableReleaseAsync(
                    _startupCancellation.Token);
                bool confirmed = await ConfirmAsync(
                    Localization.T("Settings.ReturnToStable"),
                    Localization.F("Settings.CurrentBetaAvailableStableVersion", CurrentVersion, stableRelease.Version),
                    primaryButtonText: Localization.T("Settings.InstallStable"),
                    respectDeleteConfirmationSetting: false,
                    dialogRoot: (settingsWindow.Content as FrameworkElement)?.XamlRoot);
                if (!confirmed)
                {
                    updateStatusText.Text = Localization.F("Settings.CurrentVersion", CurrentVersion);
                    returnToStableButton.IsEnabled = true;
                    updateButton.IsEnabled = true;
                    return;
                }

                SettingsBackupService.CreateAutomatic(_settings, "before-stable-return");
                updateProgressBar.Visibility = Visibility.Visible;
                updateProgressBar.Value = 0;
                updateStatusText.Text = Localization.F("Settings.DownloadingStableVersion", stableRelease.Version);

                var progress = new Progress<DownloadProgressInfo>(info =>
                {
                    if (info.TotalBytes > 0)
                    {
                        updateProgressBar.IsIndeterminate = false;
                        updateProgressBar.Value = (double)info.BytesReceived / info.TotalBytes * 100;
                    }
                    else
                    {
                        updateProgressBar.IsIndeterminate = true;
                    }
                });

                var installerPath = await UpdateService.DownloadUpdateAsync(
                    stableRelease,
                    progress,
                    _startupCancellation.Token);
                _settings.UpdateChannel = "Stable";
                _settings.Save();
                Logger.Log($"Rückkehr zur stabilen Version {stableRelease.Version}: Installer wird gestartet.");
                await UpdateService.RunInstallerAsync(
                    stableRelease, installerPath, CurrentVersion, _startupCancellation.Token);
                ExitForInstaller();
            }
            catch (Exception ex)
            {
                _settings.UpdateChannel = previousChannel;
                _settings.Save();
                Logger.LogError("ReturnToStable", ex);
                updateStatusText.Text = UpdateErrorMessageService.ForInstall(ex, updateUiEnglish);
                updateProgressBar.IsIndeterminate = false;
                updateProgressBar.Visibility = Visibility.Collapsed;
                returnToStableButton.IsEnabled = true;
                updateButton.IsEnabled = true;
            }
        }
    }
}
