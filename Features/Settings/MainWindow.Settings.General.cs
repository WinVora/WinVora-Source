using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Linq;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private (Border Card, StackPanel Content) CreateGeneralSettings()
        {
            var card = MakeSettingsCard(Localization.T("Settings.General"), out var content);
            AddSettingChoice(content, "Settings.LanguageLabel", _settings.Language,
                [("de", "Deutsch"), ("en", "English")], language =>
                {
                    _settings.Language = Localization.CurrentLanguage = language;
                    ApplyLanguage();
                    RefreshLoadedPagesForLanguageChange();
                });
            AddSettingChoice(content, "Settings.StartupPage", _settings.StartupPage,
                AppSettings.StartupPages.Select(page => (page, (object)GetPageDisplayTitle(page))),
                page => _settings.StartupPage = page);
            var autoStart = AddSettingToggle(content, "Settings.AutoStart", _settings.AutoStartWithWindows, on =>
            {
                _settings.AutoStartWithWindows = on;
                ApplyAutoStart(on);
            });
            AddTraySettings(content, autoStart);
            return (card, content);
        }

        private (Border Card, StackPanel Content) CreateCleanupSettings()
        {
            var card = MakeSettingsCard(Localization.T("Settings.Cleanup"), out var content);
            AddSettingToggle(content, "Settings.DeleteConfirm", _settings.ShowDeleteConfirmations, on => _settings.ShowDeleteConfirmations = on);
            AddSettingToggle(content, "Common.ProtectRecycleBin", _settings.ConfirmRecycleBinCleanup, on => _settings.ConfirmRecycleBinCleanup = on);
            AddSettingToggle(content, "Common.ProtectBrowserData", _settings.ConfirmBrowserCleanup, on => _settings.ConfirmBrowserCleanup = on);
            AddSettingToggle(content, "Common.OfferLeftoverScanAfterUninstall", _settings.OfferUninstallLeftoverScan, on => _settings.OfferUninstallLeftoverScan = on);
            AddRestorePointSettings(content);
            return (card, content);
        }

        private (Border Card, StackPanel Content) CreateMonitoringSettings(Window settingsWindow)
        {
            var card = MakeSettingsCard(Localization.T("Settings.Monitoring"), out var content);
            AddSettingChoice(content, "Settings.UpdateInterval", _settings.LiveUpdateIntervalSeconds,
                new[] { 1, 2, 5, 10 }.Select(seconds => (seconds,
                    (object)Localization.F(seconds == 1 ? "Settings.IntervalSecond" : "Settings.IntervalSeconds", seconds))),
                seconds =>
                {
                    _settings.LiveUpdateIntervalSeconds = seconds;
                    if (ShowsLiveUsage) StartLiveUsageTimer();
                });
            AddSettingToggle(content, "Day.Setting", _settings.MeasureDayUsage, on =>
            {
                _settings.MeasureDayUsage = on;
                // Wer nicht messen lassen will, möchte auch die alten Werte nicht behalten.
                if (!on) _dayUsage.Clear();
                RefreshDayMeasuring();
            });
            AddSettingToggle(content, "Alert.Setting", _settings.WarnAboutProblems, on =>
            {
                _settings.WarnAboutProblems = on;
                ApplyAlerts();
            });
            content.Children.Add(CreateMutedText(Localization.T("Alert.Hint")));
            AddSettingToggle(content, "Sensor.Setting", _settings.ShowSensorHint, on => _settings.ShowSensorHint = on);
            const long megabyte = 1024 * 1024;
            long[] limits = [500 * megabyte, 1024 * megabyte, 5 * 1024 * megabyte];
            AddSettingChoice(content, "Common.FolderGrowthWarning",
                limits.LastOrDefault(limit => limit <= _settings.StorageGrowthWarningBytes, limits[0]),
                limits.Select(limit => (limit, (object)StorageService.FormatBytes(limit))),
                limit => _settings.StorageGrowthWarningBytes = limit);
            AddWatchedFolderSettings(content, settingsWindow);
            return (card, content);
        }

        private void AddWatchedFolderSettings(StackPanel content, Window owner)
        {
            content.Children.Add(SettingsUiBuilder.CreateGroupTitle(Localization.T("Diagnostics.WatchedFolders"), RootGrid.Resources));
            content.Children.Add(CreateMutedText(Localization.T("Settings.AlwaysWatched")));
            var list = new StackPanel { Spacing = 6 };
            void Refresh()
            {
                list.Children.Clear();
                foreach (string path in _settings.WatchedFolders)
                {
                    var row = new Grid { ColumnSpacing = 8 };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    row.Children.Add(new TextBlock { Text = path, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
                    var remove = new Button { Content = Localization.T("Diagnostics.Remove") };
                    AutomationProperties.SetName(remove, Localization.F("Diagnostics.StopWatching", path));
                    remove.Click += (_, __) =>
                    {
                        _settings.WatchedFolders.Remove(path);
                        _settings.Save();
                        Refresh();
                    };
                    Grid.SetColumn(remove, 1);
                    row.Children.Add(remove);
                    list.Children.Add(row);
                }
            }
            Refresh();
            content.Children.Add(list);
            var add = new Button { Content = Localization.T("Diagnostics.AddFolder"), HorizontalAlignment = HorizontalAlignment.Left };
            AutomationProperties.SetName(add, Localization.T("Diagnostics.AddFolderToStorageMonitoring"));
            add.Click += async (_, __) =>
            {
                try
                {
                    string? folder = await FolderPickerService.PickAsync(owner);
                    if (folder == null || _settings.WatchedFolders.Contains(folder, StringComparer.OrdinalIgnoreCase)) return;
                    _settings.WatchedFolders.Add(folder);
                    _settings.Save();
                    Refresh();
                }
                catch (Exception ex) { Logger.LogError("Überwachten Ordner hinzufügen", ex); }
            };
            content.Children.Add(add);
        }

        private void AddIgnoredUpdatesSettings(StackPanel content)
        {
            content.Children.Add(SettingsUiBuilder.CreateGroupTitle(Localization.T("Common.PermanentlyIgnoredUpdates"), RootGrid.Resources));
            if (_settings.IgnoredUpdateIds.Count == 0)
            {
                content.Children.Add(new TextBlock
                {
                    Text = Localization.T("Settings.NoProgramsArePermanentlyIgnored"),
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"]
                });
            }
            else
            {
                foreach (string ignoredId in _settings.IgnoredUpdateIds.ToList())
                {
                    var ignoredPackage = _cachedPackages?.FirstOrDefault(package =>
                        package.Id.Equals(ignoredId, StringComparison.OrdinalIgnoreCase));
                    var row = new Grid { ColumnSpacing = 10 };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    row.Children.Add(new TextBlock
                    {
                        Text = ignoredPackage == null
                            ? ignoredId
                            : $"{ignoredPackage.Name}\n{ignoredId} · {ignoredPackage.Version} → {ignoredPackage.Available}",
                        VerticalAlignment = VerticalAlignment.Center,
                        TextWrapping = TextWrapping.Wrap
                    });
                    var restore = new Button { Content = Localization.T("Settings.AllowUpdates") };
                    restore.Click += (_, __) =>
                    {
                        _settings.IgnoredUpdateIds.RemoveAll(id => id.Equals(ignoredId, StringComparison.OrdinalIgnoreCase));
                        _settings.Save();
                        row.Visibility = Visibility.Collapsed;
                        if (_currentPageKey == "Updates" && _cachedPackages != null && !_isUpdatingWinget && !_isLoadingWinget)
                            RenderWingetPackages(_cachedPackages);
                        else
                            UpdateDashboardStatusSummary();
                    };
                    Grid.SetColumn(restore, 1); row.Children.Add(restore);
                    content.Children.Add(row);
                }
            }
        }
    }
}
