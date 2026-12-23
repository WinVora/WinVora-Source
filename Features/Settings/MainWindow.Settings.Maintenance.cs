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
        private (Border Card, StackPanel Content) CreateMaintenanceSettings(Window settingsWindow, Grid root)
        {
            bool en = Localization.CurrentLanguage == "en";
            var maintenanceCard = MakeSettingsCard(Localization.T("Settings.Maintenance"), out var maintenanceContent);
            maintenanceContent.Children.Add(CreateTransferSettings());

            var introductionButton = new Button { Content = Localization.T("Intro.Open") };
            introductionButton.Click += async (_, __) =>
            {
                settingsWindow.Close();
                Activate();
                await ShowIntroductionAsync();
            };
            maintenanceContent.Children.Add(MakeLabeledControl(Localization.T("Intro.Setting"), introductionButton));

            var openLogButton = new Button { Content = Localization.T("Settings.OpenLog") };
            openLogButton.Click += (_, __) =>
            {
                try
                {
                    var path = Logger.GetLogFilePath();
                    if (File.Exists(path))
                    {
                        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                    }
                }
                catch (Exception ex)
                {
                    Logger.LogError("OpenLogButton", ex);
                }
            };

            var clearLogButton = new Button { Content = Localization.T("Settings.ClearLog") };
            clearLogButton.Click += (_, __) =>
            {
                Logger.Clear();
            };
            maintenanceContent.Children.Add(MakeLabeledControl(en ? "Logs" : "Protokolle",
                SettingsUiBuilder.CreateButtonRow(openLogButton, clearLogButton)));

            string backupDirectory = System.IO.Path.Combine(
                System.IO.Path.GetDirectoryName(AppSettings.GetSettingsFilePath())!, "Backups");
            if (Directory.Exists(backupDirectory))
            {
                var backups = Directory.GetFiles(backupDirectory, "settings-*.json")
                    .OrderByDescending(File.GetLastWriteTimeUtc).Take(1).ToList();
                if (backups.Count > 0)
                {
                    foreach (string backup in backups)
                    {
                        var restoreBackup = new Button
                        {
                            Content = $"{(en ? "Restore" : "Wiederherstellen")} · {File.GetLastWriteTime(backup):g}",
                            Tag = backup
                        };
                        restoreBackup.Click += async (_, __) => await RestoreSettingsBackupAsync(backup);
                        maintenanceContent.Children.Add(MakeLabeledControl(
                            en ? "Latest settings backup" : "Letzte Einstellungssicherung", restoreBackup));
                    }
                }
            }

            var diagnosticButton = new Button
            {
                Content = en ? "Create report" : "Bericht erstellen"
            };
            diagnosticButton.Click += async (_, __) => await ExportDiagnosticReportAsync(settingsWindow);
            maintenanceContent.Children.Add(MakeLabeledControl(
                en ? "Anonymized support report" : "Anonymisierter Supportbericht", diagnosticButton));

            var resetButton = new Button
            {
                Content = Localization.T("Settings.ResetSettings"),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, UiMetrics.SpaceSm, 0, 0),
                Background = (SolidColorBrush)RootGrid.Resources["AppDangerSurfaceBrush"],
                Foreground = (SolidColorBrush)RootGrid.Resources["AppErrorBrush"],
                BorderThickness = new Thickness(0)
            };
            resetButton.Click += async (_, __) =>
            {
                var confirmed = await ConfirmResetAsync(root.XamlRoot);
                if (!confirmed) return;

                ApplyAutoStart(false);

                _settings = new AppSettings { IntroductionDone = true };
                _settings.SaveAsReplacement();

                ApplyConfiguredColorScheme();
                StartLiveUsageTimer();
                ApplyTraySettings();
                ApplyAutomationSettings();

                _settingsWindow?.Close();
                await Task.Delay(120);
                DispatcherQueue.TryEnqueue(() => SettingsButton_Click(this, new RoutedEventArgs()));
            };
            maintenanceContent.Children.Add(resetButton);
            return (maintenanceCard, maintenanceContent);
        }

        private void AddSectionReset(Window settingsWindow, Grid root, StackPanel target, string sectionName, Action reset)
        {
            bool en = Localization.CurrentLanguage == "en";
            var sectionReset = new Button
            {
                Content = Localization.T("Settings.ResetSection"),
                FontSize = 12,
                Padding = new Thickness(10, 5, 10, 5),
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderThickness = new Thickness(0),
                Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"]
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(sectionReset, Localization.F("Settings.ResetSectionName", sectionName));
            ToolTipService.SetToolTip(sectionReset, en ? "Restore section defaults" : "Bereich zurücksetzen");
            sectionReset.Click += async (_, __) =>
            {
                var confirmation = CommonUiBuilder.CreateConfirmation(
                    root.XamlRoot,
                    en ? $"Reset {sectionName}?" : $"{sectionName} zurücksetzen?",
                    en ? "Only the settings in this section will be restored." : "Nur die Einstellungen dieses Bereichs werden auf Standard gesetzt.",
                    en ? "Reset" : "Zurücksetzen",
                    en ? "Cancel" : "Abbrechen");
                if (await confirmation.ShowThemedAsync() != ContentDialogResult.Primary) return;
                reset();
                _settings.Validate();
                _settings.Save();
                ApplyConfiguredColorScheme(false);
                StartLiveUsageTimer();
                settingsWindow.Close();
                ShowInfo(en ? $"{sectionName} was reset." : $"{sectionName} wurde zurückgesetzt.", InfoBarSeverity.Success);
                await Task.Delay(120);
                DispatcherQueue.TryEnqueue(() => SettingsButton_Click(this, new RoutedEventArgs()));
            };
            SettingsUiBuilder.AddHeaderAction(target, sectionReset);
            SettingsUiBuilder.ArrangeRows(target, RootGrid.Resources);
        }

        private void AddSettingsSectionResets(
            Window settingsWindow,
            Grid root,
            StackPanel updateContent,
            StackPanel cardContent,
            StackPanel behaviorContent,
            StackPanel automationContent,
            StackPanel securityContent,
            StackPanel maintenanceContent)
        {
            bool en = Localization.CurrentLanguage == "en";
            AddSectionReset(settingsWindow, root, updateContent, en ? "Updates" : "Updates", () =>
            {
                _settings.NotifyUpdateCompletion = true;
                _settings.NotifyRestartRequired = true;
                _settings.UpdateChannel = "Stable";
                _settings.IgnoredUpdateIds.Clear();
                _settings.ElevatedUpdateIds.Clear();
                _settings.ShutdownUpdateIds.Clear();
            });
            AddSectionReset(settingsWindow, root, cardContent, en ? "Appearance" : "Darstellung", () =>
            {
                _settings.ColorScheme = "System";
                _settings.UseMica = true;
                _settings.GlassIntensity = GlassRules.SubtleIntensity;
                _settings.AnimationMode = "Full";
            });
            AddSectionReset(settingsWindow, root, behaviorContent, en ? "Behavior" : "Verhalten", () =>
            {
                ApplyAutoStart(false);
                _settings.AutoStartWithWindows = false;
                _settings.AutoStartMinimized = false;
                _settings.KeepRunningInTray = false;
                _settings.StartupPage = "Übersicht";
                _settings.LiveUpdateIntervalSeconds = 2;
                _settings.ShowSensorHint = true;
                ApplyTraySettings();
            });
            AddSectionReset(settingsWindow, root, automationContent, Localization.T("Automation.Title"), () =>
            {
                _settings.AutomationEnabled = false;
                _settings.AutomationDay = (int)DayOfWeek.Sunday;
                _settings.AutomationMinuteOfDay = 18 * 60;
                _settings.AutomationCheckUpdates = true;
                _settings.AutomationCleanTemp = false;
                ApplyAutomationSettings();
            });
            AddSectionReset(settingsWindow, root, securityContent, en ? "Security" : "Sicherheit", () =>
            {
                _settings.ShowDeleteConfirmations = true;
                _settings.ConfirmDownloadsCleanup = true;
                _settings.ConfirmRecycleBinCleanup = true;
                _settings.ConfirmBrowserCleanup = true;
                _settings.OfferUninstallLeftoverScan = true;
                _settings.OfferRestorePoint = false;
                _settings.StorageGrowthWarningBytes = 1024L * 1024 * 1024;
            });
            AddSectionReset(settingsWindow, root, maintenanceContent, en ? "Maintenance" : "Wartung", () =>
            {
                _settings.SettingsWindowWidth = 560;
                _settings.SettingsWindowHeight = 680;
                _settings.ChangelogWindowWidth = 560;
                _settings.ChangelogWindowHeight = 720;
            });
        }

        private async Task ExportDiagnosticReportAsync(Window owner)
        {
            SystemInfoSnapshot snapshot;
            try
            {
                snapshot = await EnsureFullSystemSnapshotAsync(_startupCancellation.Token);
            }
            catch (Exception ex)
            {
                Logger.LogError("Systeminformationen für Supportbericht", ex);
                snapshot = new SystemInfoSnapshot
                {
                    WindowsEdition = Environment.OSVersion.Platform.ToString(),
                    WindowsVersion = Environment.OSVersion.VersionString,
                    Architecture = System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString()
                };
            }
            string log = await Task.Run(() => Logger.ReadForDiagnostics());
            var report = DiagnosticReportBuilder.Build(snapshot, CurrentVersion, log);
            bool en = Localization.CurrentLanguage == "en";
            var previewDialog = new ContentDialog
            {
                XamlRoot = (owner.Content as FrameworkElement)?.XamlRoot ?? RootGrid.XamlRoot,
                Title = en ? "Preview anonymized support report" : "Vorschau des anonymisierten Supportberichts",
                Content = new TextBox
                {
                    Text = report,
                    IsReadOnly = true,
                    AcceptsReturn = true,
                    TextWrapping = TextWrapping.NoWrap,
                    MinWidth = 520,
                    MaxHeight = 420
                },
                PrimaryButtonText = en ? "Save" : "Speichern",
                CloseButtonText = en ? "Cancel" : "Abbrechen",
                DefaultButton = ContentDialogButton.Close
            };
            if (await previewDialog.ShowThemedAsync() != ContentDialogResult.Primary) return;
            bool saved = await ReportExportService.SaveSupportZipAsync(owner, $"WinVora-Supportbericht-{CurrentVersion}", report);
            if (saved)
                ShowInfo(Localization.CurrentLanguage == "en" ? "Support report exported." : "Supportbericht wurde exportiert.", InfoBarSeverity.Success);
        }

        private async Task RestoreSettingsBackupAsync(string backupPath)
        {
            bool en = Localization.CurrentLanguage == "en";
            if (!await ConfirmAsync(
                en ? "Restore settings backup?" : "Einstellungssicherung wiederherstellen?",
                $"{File.GetLastWriteTime(backupPath):G}",
                en ? "Restore" : "Wiederherstellen",
                respectDeleteConfirmationSetting: false,
                dialogRoot: (_settingsWindow?.Content as FrameworkElement)?.XamlRoot)) return;
            try
            {
                var restored = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(await File.ReadAllTextAsync(backupPath))
                    ?? throw new InvalidDataException("Ungültige Sicherung.");
                restored.Validate();
                _settings = restored;
                _settings.SaveAsReplacement();
                ApplyConfiguredColorScheme();
                ApplyLanguage();
                StartLiveUsageTimer();
                ApplyTraySettings();
                ApplyAutomationSettings();
                ShowInfo(en ? "Settings backup restored." : "Einstellungssicherung wurde wiederhergestellt.", InfoBarSeverity.Success);
                _settingsWindow?.Close();
            }
            catch (Exception ex)
            {
                Logger.LogError("Einstellungssicherung wiederherstellen", ex);
                ShowInfo(ex.Message, InfoBarSeverity.Error);
            }
        }
    }
}
