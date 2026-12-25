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
        private Border CreateDataSettings(Window settingsWindow, Grid root)
        {
            var maintenanceCard = MakeSettingsCard(Localization.T("Settings.Data"), out var maintenanceContent);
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
            maintenanceContent.Children.Add(MakeLabeledControl(Localization.T("Settings.Logs"),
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
                            Content = $"{Localization.T("Settings.Restore")} · {File.GetLastWriteTime(backup):g}",
                            Tag = backup
                        };
                        restoreBackup.Click += async (_, __) => await RestoreSettingsBackupAsync(backup);
                        maintenanceContent.Children.Add(MakeLabeledControl(
                            Localization.T("Settings.LatestSettingsBackup"), restoreBackup));
                    }
                }
            }

            var diagnosticButton = new Button
            {
                Content = Localization.T("Settings.CreateReport")
            };
            diagnosticButton.Click += async (_, __) => await ExportDiagnosticReportAsync(settingsWindow);
            maintenanceContent.Children.Add(MakeLabeledControl(
                Localization.T("Settings.AnonymizedSupportReport"), diagnosticButton));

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
                RefreshDayMeasuring();
                ApplyAutomationSettings();

                _settingsWindow?.Close();
                await Task.Delay(120);
                DispatcherQueue.TryEnqueue(() => SettingsButton_Click(this, new RoutedEventArgs()));
            };
            maintenanceContent.Children.Add(resetButton);
            return maintenanceCard;
        }

        private void AddSectionReset(Window settingsWindow, Grid root, StackPanel target, string sectionName, Action reset)
        {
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
            ToolTipService.SetToolTip(sectionReset, Localization.T("Settings.RestoreSectionDefaults"));
            sectionReset.Click += async (_, __) =>
            {
                var confirmation = CommonUiBuilder.CreateConfirmation(
                    root.XamlRoot,
                    Localization.F("Settings.Reset", sectionName),
                    Localization.T("Settings.OnlySettingsInThisSection"),
                    Localization.T("Settings.ResetSection"),
                    Localization.T("Common.Cancel"));
                if (await confirmation.ShowThemedAsync() != ContentDialogResult.Primary) return;
                reset();
                _settings.Validate();
                _settings.Save();
                ApplyConfiguredColorScheme(false);
                StartLiveUsageTimer();
                settingsWindow.Close();
                ShowInfo(Localization.F("Settings.WasReset", sectionName), InfoBarSeverity.Success);
                await Task.Delay(120);
                DispatcherQueue.TryEnqueue(() => SettingsButton_Click(this, new RoutedEventArgs()));
            };
            SettingsUiBuilder.AddHeaderAction(target, sectionReset);
            SettingsUiBuilder.ArrangeRows(target, RootGrid.Resources);
        }

        private void AddSettingsSectionResets(
            Window settingsWindow,
            Grid root,
            StackPanel generalContent,
            StackPanel cardContent,
            StackPanel updateContent,
            StackPanel cleanupContent,
            StackPanel monitoringContent,
            StackPanel automationContent)
        {
            AddSectionReset(settingsWindow, root, updateContent, "Updates", () =>
            {
                _settings.NotifyUpdateCompletion = true;
                _settings.NotifyRestartRequired = true;
                _settings.UpdateChannel = "Stable";
                _settings.IgnoredUpdateIds.Clear();
                _settings.ElevatedUpdateIds.Clear();
                _settings.ShutdownUpdateIds.Clear();
            });
            AddSectionReset(settingsWindow, root, cardContent, Localization.T("Settings.Appearance"), () =>
            {
                _settings.ColorScheme = "System";
                _settings.UseMica = true;
                _settings.GlassIntensity = GlassRules.SubtleIntensity;
                _settings.AnimationMode = "Full";
                _settings.GreetWithName = true;
            });
            AddSectionReset(settingsWindow, root, generalContent, Localization.T("Settings.General"), () =>
            {
                ApplyAutoStart(false);
                _settings.AutoStartWithWindows = false;
                _settings.AutoStartMinimized = false;
                _settings.KeepRunningInTray = false;
                _settings.ShowTrayIcon = true;
                _settings.StartupPage = "Übersicht";
                ApplyTraySettings();
            });
            AddSectionReset(settingsWindow, root, monitoringContent, Localization.T("Settings.Monitoring"), () =>
            {
                _settings.LiveUpdateIntervalSeconds = 2;
                _settings.ShowSensorHint = true;
                _settings.MeasureDayUsage = true;
                RefreshDayMeasuring();
                _settings.WarnAboutProblems = true;
                ApplyAlerts();
                _settings.StorageGrowthWarningBytes = 1024L * 1024 * 1024;
                _settings.WatchedFolders = new AppSettings().WatchedFolders;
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
            AddSectionReset(settingsWindow, root, cleanupContent, Localization.T("Settings.Cleanup"), () =>
            {
                _settings.ShowDeleteConfirmations = true;
                _settings.ConfirmRecycleBinCleanup = true;
                _settings.ConfirmBrowserCleanup = true;
                _settings.OfferUninstallLeftoverScan = true;
                _settings.OfferRestorePoint = false;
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
            var previewDialog = new ContentDialog
            {
                XamlRoot = (owner.Content as FrameworkElement)?.XamlRoot ?? RootGrid.XamlRoot,
                Title = Localization.T("Settings.PreviewAnonymizedSupportReport"),
                Content = new TextBox
                {
                    Text = report,
                    IsReadOnly = true,
                    AcceptsReturn = true,
                    TextWrapping = TextWrapping.NoWrap,
                    MinWidth = 520,
                    MaxHeight = 420
                },
                PrimaryButtonText = Localization.T("Settings.Save"),
                CloseButtonText = Localization.T("Common.Cancel"),
                DefaultButton = ContentDialogButton.Close
            };
            if (await previewDialog.ShowThemedAsync() != ContentDialogResult.Primary) return;
            bool saved = await ReportExportService.SaveSupportZipAsync(owner, $"WinVora-Supportbericht-{CurrentVersion}", report);
            if (saved)
                ShowInfo(Localization.T("Settings.SupportReportExported"), InfoBarSeverity.Success);
        }

        private async Task RestoreSettingsBackupAsync(string backupPath)
        {
            if (!await ConfirmAsync(
                Localization.T("Settings.RestoreSettingsBackup"),
                $"{File.GetLastWriteTime(backupPath):G}",
                Localization.T("Settings.Restore"),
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
                RefreshDayMeasuring();
                ApplyAutomationSettings();
                ShowInfo(Localization.T("Settings.SettingsBackupRestored"), InfoBarSeverity.Success);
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
