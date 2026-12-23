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
        private (Border Card, StackPanel Content) CreateBehaviorSettings()
        {
            bool en = Localization.CurrentLanguage == "en";
            var behaviorCard = MakeSettingsCard(Localization.T("Settings.Behavior"), out var behaviorContent);

            // Startseite
            var startupCombo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
            PreventClosedComboBoxWheelChange(startupCombo);
            var startupOptions = new (string Value, string Label)[]
            {
                ("Übersicht", "Dashboard"),
                ("System", "Systeminfo"),
                ("Updates", Localization.CurrentLanguage == "en" ? "Program Updates" : "Programm-Updates"),
                ("Storage", "Dateien"),
            };
            foreach (var opt in startupOptions)
                startupCombo.Items.Add(new ComboBoxItem { Content = opt.Label, Tag = opt.Value });

            startupCombo.SelectedIndex = Array.FindIndex(startupOptions, o => o.Value == _settings.StartupPage);
            if (startupCombo.SelectedIndex < 0) startupCombo.SelectedIndex = 0;

            startupCombo.SelectionChanged += (_, __) =>
            {
                if (startupCombo.SelectedItem is ComboBoxItem item && item.Tag is string value)
                {
                    _settings.StartupPage = value;
                    _settings.Save();
                }
            };
            behaviorContent.Children.Add(MakeLabeledControl(Localization.T("Settings.StartupPage"), startupCombo));

            // Sprache
            var languageCombo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
            PreventClosedComboBoxWheelChange(languageCombo);
            var languageOptions = new (string Value, string Label)[]
            {
                ("de", "Deutsch"),
                ("en", "English"),
            };
            foreach (var opt in languageOptions)
                languageCombo.Items.Add(new ComboBoxItem { Content = opt.Label, Tag = opt.Value });

            languageCombo.SelectedIndex = Array.FindIndex(languageOptions, o => o.Value == _settings.Language);
            if (languageCombo.SelectedIndex < 0) languageCombo.SelectedIndex = 0;

            languageCombo.SelectionChanged += (_, __) =>
            {
                if (languageCombo.SelectedItem is ComboBoxItem item && item.Tag is string value)
                {
                    _settings.Language = value;
                    _settings.Save();
                    Localization.CurrentLanguage = value;
                    ApplyLanguage();
                    RefreshLoadedPagesForLanguageChange();
                }
            };
            behaviorContent.Children.Add(MakeLabeledControl(Localization.T("Settings.LanguageLabel"), languageCombo));

            // Live-Update-Intervall
            var intervalCombo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
            PreventClosedComboBoxWheelChange(intervalCombo);
            var intervalOptions = new[] { 1, 2, 5 };
            foreach (var s in intervalOptions)
                intervalCombo.Items.Add(new ComboBoxItem
                {
                    Content = Localization.F(s == 1 ? "Settings.IntervalSecond" : "Settings.IntervalSeconds", s),
                    Tag = s
                });

            intervalCombo.SelectedIndex = Array.IndexOf(intervalOptions, _settings.LiveUpdateIntervalSeconds);
            if (intervalCombo.SelectedIndex < 0) intervalCombo.SelectedIndex = 1;

            intervalCombo.SelectionChanged += (_, __) =>
            {
                if (intervalCombo.SelectedItem is ComboBoxItem item && item.Tag is int seconds)
                {
                    _settings.LiveUpdateIntervalSeconds = seconds;
                    _settings.Save();
                    StartLiveUsageTimer();
                }
            };
            behaviorContent.Children.Add(MakeLabeledControl(Localization.T("Settings.UpdateInterval"), intervalCombo));

            behaviorContent.Children.Add(SettingsUiBuilder.CreateGroupTitle(Localization.T("Settings.GroupStart"), RootGrid.Resources));
            // Autostart mit Windows
            var autoStartToggle = new ToggleSwitch
            {
                Header = Localization.T("Settings.AutoStart"),
                IsOn = _settings.AutoStartWithWindows,
                OnContent = Localization.T("Settings.On"),
                OffContent = Localization.T("Settings.Off")
            };
            autoStartToggle.Toggled += (_, __) =>
            {
                _settings.AutoStartWithWindows = autoStartToggle.IsOn;
                _settings.Save();
                ApplyAutoStart(_settings.AutoStartWithWindows);
            };
            behaviorContent.Children.Add(autoStartToggle);
            AddTraySettings(behaviorContent, autoStartToggle);
            behaviorContent.Children.Add(SettingsUiBuilder.CreateGroupTitle(Localization.T("Settings.GroupNotices"), RootGrid.Resources));

            // Bestätigungsdialoge beim Löschen
            var confirmToggle = new ToggleSwitch
            {
                Header = Localization.T("Settings.DeleteConfirm"),
                IsOn = _settings.ShowDeleteConfirmations,
                OnContent = Localization.T("Settings.On"),
                OffContent = Localization.T("Settings.Off")
            };
            confirmToggle.Toggled += (_, __) =>
            {
                _settings.ShowDeleteConfirmations = confirmToggle.IsOn;
                _settings.Save();
            };
            behaviorContent.Children.Add(confirmToggle);

            var completionNotificationToggle = new ToggleSwitch
            {
                Header = en ? "Notification after updates" : "Benachrichtigung nach Updates",
                IsOn = _settings.NotifyUpdateCompletion,
                OnContent = Localization.T("Settings.On"),
                OffContent = Localization.T("Settings.Off")
            };
            completionNotificationToggle.Toggled += (_, __) =>
            {
                _settings.NotifyUpdateCompletion = completionNotificationToggle.IsOn;
                _settings.Save();
            };
            behaviorContent.Children.Add(completionNotificationToggle);

            var restartNotificationToggle = new ToggleSwitch
            {
                Header = en ? "Restart notifications" : "Neustart-Benachrichtigungen",
                IsOn = _settings.NotifyRestartRequired,
                OnContent = Localization.T("Settings.On"),
                OffContent = Localization.T("Settings.Off")
            };
            restartNotificationToggle.Toggled += (_, __) =>
            {
                _settings.NotifyRestartRequired = restartNotificationToggle.IsOn;
                _settings.Save();
            };
            behaviorContent.Children.Add(restartNotificationToggle);

            var sensorHintToggle = new ToggleSwitch
            {
                Header = Localization.T("Sensor.Setting"),
                IsOn = _settings.ShowSensorHint,
                OnContent = Localization.T("Settings.On"),
                OffContent = Localization.T("Settings.Off")
            };
            sensorHintToggle.Toggled += (_, __) =>
            {
                _settings.ShowSensorHint = sensorHintToggle.IsOn;
                _settings.Save();
            };
            behaviorContent.Children.Add(sensorHintToggle);
            return (behaviorCard, behaviorContent);
        }

        private (Border Card, StackPanel Content) CreateSecuritySettings()
        {
            bool en = Localization.CurrentLanguage == "en";
            var securityCard = MakeSettingsCard(en ? "Security" : "Sicherheit", out var securityContent);
            foreach (var protection in new[]
            {
                (Header: en ? "Protect Downloads" : "Downloads besonders schützen", Get: (Func<bool>)(() => _settings.ConfirmDownloadsCleanup), Set: (Action<bool>)(value => _settings.ConfirmDownloadsCleanup = value)),
                (Header: en ? "Protect Recycle Bin" : "Papierkorb besonders schützen", Get: (Func<bool>)(() => _settings.ConfirmRecycleBinCleanup), Set: (Action<bool>)(value => _settings.ConfirmRecycleBinCleanup = value)),
                (Header: en ? "Protect browser data" : "Browserdaten besonders schützen", Get: (Func<bool>)(() => _settings.ConfirmBrowserCleanup), Set: (Action<bool>)(value => _settings.ConfirmBrowserCleanup = value)),
                (Header: en ? "Offer leftover scan after uninstall" : "Nach Deinstallation nach Resten suchen", Get: (Func<bool>)(() => _settings.OfferUninstallLeftoverScan), Set: (Action<bool>)(value => _settings.OfferUninstallLeftoverScan = value))
            })
            {
                var toggle = new ToggleSwitch
                {
                    Header = protection.Header,
                    IsOn = protection.Get(),
                    OnContent = Localization.T("Settings.On"),
                    OffContent = Localization.T("Settings.Off")
                };
                toggle.Toggled += (_, __) =>
                {
                    protection.Set(toggle.IsOn);
                    _settings.Save();
                };
                securityContent.Children.Add(toggle);
            }

            var growthThreshold = new ComboBox { Header = en ? "Folder growth warning" : "Warnung bei Ordnerwachstum", HorizontalAlignment = HorizontalAlignment.Stretch };
            foreach (var option in new[] { 500L * 1024 * 1024, 1024L * 1024 * 1024, 5L * 1024 * 1024 * 1024 })
                growthThreshold.Items.Add(new ComboBoxItem { Content = StorageService.FormatBytes(option), Tag = option });
            growthThreshold.SelectedIndex = _settings.StorageGrowthWarningBytes >= 5L * 1024 * 1024 * 1024 ? 2 : _settings.StorageGrowthWarningBytes >= 1024L * 1024 * 1024 ? 1 : 0;
            growthThreshold.SelectionChanged += (_, __) =>
            {
                if (growthThreshold.SelectedItem is ComboBoxItem item && item.Tag is long bytes)
                { _settings.StorageGrowthWarningBytes = bytes; _settings.Save(); }
            };
            PreventClosedComboBoxWheelChange(growthThreshold);
            securityContent.Children.Add(growthThreshold);
            AddRestorePointSettings(securityContent);
            return (securityCard, securityContent);
        }

        private Border CreateIgnoredUpdatesSettings()
        {
            bool en = Localization.CurrentLanguage == "en";
            var ignoredUpdatesCard = MakeSettingsCard(
                en ? "Permanently ignored updates" : "Dauerhaft ignorierte Updates",
                out var ignoredUpdatesContent);
            if (_settings.IgnoredUpdateIds.Count == 0)
            {
                ignoredUpdatesContent.Children.Add(new TextBlock
                {
                    Text = en ? "No programs are permanently ignored." : "Es werden keine Programme dauerhaft ignoriert.",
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
                    var restore = new Button { Content = en ? "Allow updates" : "Updates wieder erlauben" };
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
                    ignoredUpdatesContent.Children.Add(row);
                }
            }
            return ignoredUpdatesCard;
        }
    }
}
