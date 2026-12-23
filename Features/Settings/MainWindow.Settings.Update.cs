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
            var updateCard = MakeSettingsCard(Localization.T("Settings.UpdateSection"), out var updateContent);
            bool updateUiEnglish = Localization.CurrentLanguage == "en";

            var updateChannelCombo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
            updateChannelCombo.Items.Add(new ComboBoxItem
            {
                Content = updateUiEnglish ? "Stable releases" : "Stabile Versionen",
                Tag = "Stable"
            });
            updateChannelCombo.Items.Add(new ComboBoxItem
            {
                Content = updateUiEnglish ? "Beta releases" : "Beta-Versionen",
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
                updateUiEnglish ? "Update channel" : "Updatekanal",
                updateChannelCombo));
            updateContent.Children.Add(new TextBlock
            {
                Text = updateUiEnglish
                    ? "Beta releases may contain unfinished features. You can switch back to stable at any time."
                    : "Beta-Versionen können unfertige Funktionen enthalten. Du kannst jederzeit wieder auf Stabil wechseln.",
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"]
            });

            var updateStatusText = new TextBlock
            {
                Text = _pendingUpdateInfo != null
                    ? (updateUiEnglish
                        ? $"Version {_pendingUpdateInfo.Version} is available (you have {CurrentVersion})."
                        : $"Version {_pendingUpdateInfo.Version} ist verfügbar (du hast {CurrentVersion}).")
                    : (updateUiEnglish ? $"Current version: {CurrentVersion}" : $"Aktuelle Version: {CurrentVersion}"),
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
                    Content = updateUiEnglish ? "Open Beta Center" : "Beta-Zentrale öffnen"
                };
                betaHubButton.Click += async (_, __) => await ShowBetaHubAsync();

                var betaFeedbackButton = new Button
                {
                    Content = updateUiEnglish ? "Report a beta problem" : "Beta-Problem melden"
                };
                betaFeedbackButton.Click += async (_, __) => await OpenBetaFeedbackAsync(settingsWindow);
                updateContent.Children.Add(SettingsUiBuilder.CreateButtonRow(betaHubButton, betaFeedbackButton));
            }

            if (IsBetaBuild)
            {
                var returnToStableButton = new Button
                {
                    Content = updateUiEnglish
                        ? "Return to the stable version"
                        : "Zur stabilen Version zurückkehren"
                };
                returnToStableButton.Click += async (_, __) => await ReturnToStableAsync(
                    settingsWindow, returnToStableButton, updateButton, updateStatusText, updateProgressBar);
                updateContent.Children.Add(returnToStableButton);
            }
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
                updateStatusText.Text = updateUiEnglish ? "Checking for updates..." : "Suche nach Updates...";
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
                updateStatusText.Text = updateUiEnglish
                    ? $"You already have the latest version ({CurrentVersion})."
                    : $"Du hast bereits die neueste Version ({CurrentVersion}).";
                updateButton.IsEnabled = true;
                return;
            }

            var confirmed = await ConfirmAsync(
                updateUiEnglish ? "Update available" : "Update verfügbar",
                updateUiEnglish
                    ? $"Version {update.Version} is available (you have {CurrentVersion}). WinVora will close and update automatically. Update now?"
                    : $"Version {update.Version} ist verfügbar (du hast {CurrentVersion}). WinVora wird geschlossen und automatisch aktualisiert. Jetzt aktualisieren?",
                primaryButtonText: updateUiEnglish ? "Update now" : "Jetzt aktualisieren",
                respectDeleteConfirmationSetting: false,
                dialogRoot: (settingsWindow.Content as FrameworkElement)?.XamlRoot);

            if (!confirmed)
            {
                updateStatusText.Text = updateUiEnglish
                    ? $"Update {update.Version} is available but was not installed."
                    : $"Update auf {update.Version} verfügbar, aber nicht installiert.";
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
                    updateStatusText.Text = updateUiEnglish
                        ? "The settings backup failed. The beta update was not started."
                        : "Die Einstellungssicherung ist fehlgeschlagen. Das Beta-Update wurde nicht gestartet.";
                    updateButton.IsEnabled = true;
                    return;
                }
            }

            updateProgressBar.Visibility = Visibility.Visible;
            updateProgressBar.Value = 0;
            updateStatusText.Text = updateUiEnglish
                ? $"Downloading version {update.Version}..."
                : $"Lade Version {update.Version} herunter...";

            var progress = new Progress<DownloadProgressInfo>(info =>
            {
                double downloadedMb = info.BytesReceived / 1024.0 / 1024.0;

                if (info.TotalBytes > 0)
                {
                    double percent = (double)info.BytesReceived / info.TotalBytes * 100;
                    double totalMb = info.TotalBytes / 1024.0 / 1024.0;
                    updateProgressBar.IsIndeterminate = false;
                    updateProgressBar.Value = percent;
                    updateStatusText.Text = updateUiEnglish
                        ? $"Downloading version {update.Version}... ({downloadedMb:0.0} / {totalMb:0.0} MB)"
                        : $"Lade Version {update.Version} herunter... ({downloadedMb:0.0} / {totalMb:0.0} MB)";
                }
                else
                {
                    // Server liefert keine Gesamtgröße - trotzdem sichtbar
                    // machen, dass Daten ankommen, statt einen stehenden Text
                    // zu zeigen, der wie ein Hänger aussieht.
                    updateProgressBar.IsIndeterminate = true;
                    updateStatusText.Text = updateUiEnglish
                        ? $"Downloading version {update.Version}... ({downloadedMb:0.0} MB)"
                        : $"Lade Version {update.Version} herunter... ({downloadedMb:0.0} MB)";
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
            updateStatusText.Text = updateUiEnglish
                ? "Finding the latest stable version..."
                : "Suche die neueste stabile Version...";

            string previousChannel = _settings.UpdateChannel;
            try
            {
                var stableRelease = await UpdateService.GetLatestStableReleaseAsync(
                    _startupCancellation.Token);
                bool confirmed = await ConfirmAsync(
                    updateUiEnglish ? "Return to Stable?" : "Zur stabilen Version zurückkehren?",
                    updateUiEnglish
                        ? $"Current beta: {CurrentVersion}\nAvailable stable version: {stableRelease.Version}\n\nBeta-only settings may be ignored or reset by the stable version. WinVora creates an automatic settings backup before continuing."
                        : $"Aktuelle Beta: {CurrentVersion}\nVerfügbare Stable-Version: {stableRelease.Version}\n\nReine Beta-Einstellungen können von der stabilen Version ignoriert oder zurückgesetzt werden. WinVora erstellt vorher automatisch eine Einstellungssicherung.",
                    primaryButtonText: updateUiEnglish ? "Install Stable" : "Stable installieren",
                    respectDeleteConfirmationSetting: false,
                    dialogRoot: (settingsWindow.Content as FrameworkElement)?.XamlRoot);
                if (!confirmed)
                {
                    updateStatusText.Text = updateUiEnglish
                        ? $"Current version: {CurrentVersion}"
                        : $"Aktuelle Version: {CurrentVersion}";
                    returnToStableButton.IsEnabled = true;
                    updateButton.IsEnabled = true;
                    return;
                }

                SettingsBackupService.CreateAutomatic(_settings, "before-stable-return");
                updateProgressBar.Visibility = Visibility.Visible;
                updateProgressBar.Value = 0;
                updateStatusText.Text = updateUiEnglish
                    ? $"Downloading stable version {stableRelease.Version}..."
                    : $"Lade stabile Version {stableRelease.Version} herunter...";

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
