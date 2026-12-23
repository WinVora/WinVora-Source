using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private const int AutomationMaxAttempts = 3;
        private DispatcherTimer? _automationTimer;
        private bool _automationRunning;
        private int _automationAttempts;
        private DateTime _automationRetryAfterUtc;

        // Der Minutentakt läuft nur, solange die Automatik eingeschaltet ist.
        private void ApplyAutomationSettings()
        {
            if (!_settings.AutomationEnabled)
            {
                _automationTimer?.Stop();
                _automationTimer = null;
                return;
            }
            if (_automationTimer != null) return;
            _automationTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            _automationTimer.Tick += async (_, __) =>
            {
                try { await CheckAutomationAsync(); }
                catch (OperationCanceledException) { }
                catch (Exception ex) { Logger.LogError("Automatik", ex); }
            };
            _automationTimer.Start();
        }

        private async Task CheckAutomationAsync()
        {
            DateTime now = DateTime.UtcNow;
            if (!_settings.AutomationEnabled || _automationRunning || now < _automationRetryAfterUtc ||
                _startupCancellation.IsCancellationRequested) return;

            // Nach einer Reise oder Umstellung sonst noch die alte Zeitzone.
            TimeZoneInfo.ClearCachedData();
            DateTime anchor = AutomationSchedule.NormalizeAnchor(_settings.AutomationAnchorUtc, now);
            if (anchor != _settings.AutomationAnchorUtc)
            {
                _settings.AutomationAnchorUtc = anchor;
                _settings.Save();
            }
            if (!AutomationSchedule.IsDue(now, anchor, (DayOfWeek)_settings.AutomationDay,
                    _settings.AutomationMinuteOfDay, TimeZoneInfo.Local)) return;
            // Läuft gerade etwas anderes, versucht es die nächste Minute erneut.
            if (_updateOperations.IsBusy || _storageOperations.IsBusy || _uninstallOperations.IsBusy) return;

            _automationRunning = true;
            try { await RunAutomationAsync(now); }
            finally { _automationRunning = false; }
        }

        private async Task RunAutomationAsync(DateTime startedUtc)
        {
            CancellationToken token = _startupCancellation.Token;
            var german = new List<string>();
            var english = new List<string>();
            bool failed = false;
            long? freedBytes = null;

            if (_settings.AutomationCheckUpdates)
            {
                int? count = await CheckUpdatesForAutomationAsync(token);
                // Direkt nach dem Aufwachen fehlt oft noch das Netzwerk.
                if (count == null && ++_automationAttempts < AutomationMaxAttempts)
                {
                    _automationRetryAfterUtc = DateTime.UtcNow.AddMinutes(10);
                    return;
                }
                failed = count == null;
                german.Add(count switch
                {
                    null => "Updates konnten nicht geprüft werden",
                    0 => "keine Programm-Updates",
                    1 => "1 Programm-Update verfügbar",
                    _ => $"{count} Programm-Updates verfügbar"
                });
                english.Add(count switch
                {
                    null => "updates could not be checked",
                    0 => "no program updates",
                    1 => "1 program update available",
                    _ => $"{count} program updates available"
                });
            }

            if (_settings.AutomationCleanTemp && _storageOperations.TryBeginDelete())
            {
                try
                {
                    string root = Path.GetTempPath();
                    var result = await Task.Run(() => OldTempFileCleaner.Clean(root, startedUtc, token), token);
                    string size = StorageService.FormatBytes(result.FreedBytes);
                    german.Add($"{result.DeletedFiles} alte temporäre Dateien entfernt ({size})");
                    english.Add($"{result.DeletedFiles} old temporary files removed ({size})");
                    if (result.DeletedFiles > 0)
                    {
                        _settings.LastCleanupUtc = DateTime.UtcNow;
                        freedBytes = result.FreedBytes;
                    }
                }
                finally { _storageOperations.CompleteDelete(); }
            }

            _automationAttempts = 0;
            _automationRetryAfterUtc = default;
            _settings.AutomationAnchorUtc = startedUtc;
            _settings.AutomationLastRunUtc = startedUtc;
            if (german.Count == 0)
            {
                _settings.Save();
                return;
            }

            // Speichert die Einstellungen gleich mit.
            LogActivity("\uE823",
                $"Automatik: {string.Join(", ", german)}",
                $"Automation: {string.Join(", ", english)}",
                failed ? "Failed" : "Successful",
                freedBytes.HasValue ? WeeklyReportBuilder.CleanupCategory : null, freedBytes);
            if (_currentPageKey == "History") RenderHistoryPage();
            bool en = Localization.CurrentLanguage == "en";
            string text = string.Join(", ", en ? english : german);
            ShowBackgroundNotification(Localization.T("Automation.ResultTitle"),
                char.ToUpper(text[0], CultureInfo.CurrentCulture) + text[1..] + ".",
                failed ? InfoBarSeverity.Warning : InfoBarSeverity.Success);
        }

        // Nur prüfen, niemals installieren. null bedeutet: Prüfung fehlgeschlagen.
        private async Task<int?> CheckUpdatesForAutomationAsync(CancellationToken token)
        {
            if (!_updateOperations.TryBeginDiscovery()) return null;
            try
            {
                ApplyDiscoveredUpdates(await WingetDiscoveryService.GetUpgradesAsync(token));
                return GetVisibleUpdateCount();
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                Logger.LogError("Automatik: Updates prüfen", ex);
                return null;
            }
            finally { _updateOperations.CompleteDiscovery(); }
        }

        private Border CreateAutomationSettingsCard(out StackPanel content)
        {
            var card = MakeSettingsCard(Localization.T("Automation.Title"), out content);
            var culture = CultureInfo.GetCultureInfo(Localization.CurrentLanguage == "en" ? "en-US" : "de-DE");
            var muted = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"];

            content.Children.Add(new TextBlock
            {
                Text = Localization.T("Automation.Intro"),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Foreground = muted
            });

            var enabled = new ToggleSwitch
            {
                Header = Localization.T("Automation.Enable"),
                IsOn = _settings.AutomationEnabled,
                OnContent = Localization.T("Settings.On"),
                OffContent = Localization.T("Settings.Off")
            };
            var options = new StackPanel { Spacing = UiMetrics.SpaceLg };
            var nextRun = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = muted };

            void Refresh()
            {
                options.Visibility = _settings.AutomationEnabled ? Visibility.Visible : Visibility.Collapsed;
                DateTime next = AutomationSchedule.NextUtc(DateTime.UtcNow, (DayOfWeek)_settings.AutomationDay,
                    _settings.AutomationMinuteOfDay, TimeZoneInfo.Local).ToLocalTime();
                nextRun.Text = Localization.F("Automation.NextRun", next.ToString("dddd, d. MMMM, HH:mm", culture)) + "\n" +
                    (_settings.AutomationLastRunUtc is { } last
                        ? Localization.F("Automation.LastRun", last.ToLocalTime().ToString("g", culture))
                        : Localization.T("Automation.NeverRun"));
            }

            // Ein geänderter Termin zählt erst ab jetzt und löst nichts nachträglich aus.
            void ScheduleChanged()
            {
                _settings.AutomationAnchorUtc = DateTime.UtcNow;
                _automationAttempts = 0;
                _automationRetryAfterUtc = default;
                _settings.Save();
                ApplyAutomationSettings();
                Refresh();
            }

            enabled.Toggled += (_, __) =>
            {
                _settings.AutomationEnabled = enabled.IsOn;
                ScheduleChanged();
            };

            var day = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
            PreventClosedComboBoxWheelChange(day);
            for (int offset = 1; offset <= 7; offset++)
            {
                int value = offset % 7;
                day.Items.Add(new ComboBoxItem { Content = culture.DateTimeFormat.GetDayName((DayOfWeek)value), Tag = value });
                if (value == _settings.AutomationDay) day.SelectedIndex = offset - 1;
            }
            day.SelectionChanged += (_, __) =>
            {
                if (day.SelectedItem is not ComboBoxItem { Tag: int value }) return;
                _settings.AutomationDay = value;
                ScheduleChanged();
            };

            var time = new TimePicker
            {
                ClockIdentifier = "24HourClock",
                MinuteIncrement = 5,
                Time = TimeSpan.FromMinutes(_settings.AutomationMinuteOfDay),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            time.TimeChanged += (_, args) =>
            {
                _settings.AutomationMinuteOfDay = (int)args.NewTime.TotalMinutes;
                ScheduleChanged();
            };

            var updates = new CheckBox { Content = Localization.T("Automation.CheckUpdates"), IsChecked = _settings.AutomationCheckUpdates };
            updates.Click += (_, __) => { _settings.AutomationCheckUpdates = updates.IsChecked == true; _settings.Save(); };
            var temp = new CheckBox { Content = Localization.T("Automation.CleanTemp"), IsChecked = _settings.AutomationCleanTemp };
            temp.Click += (_, __) => { _settings.AutomationCleanTemp = temp.IsChecked == true; _settings.Save(); };

            options.Children.Add(MakeLabeledControl(Localization.T("Automation.Day"), day));
            options.Children.Add(MakeLabeledControl(Localization.T("Automation.Time"), time));
            options.Children.Add(updates);
            options.Children.Add(temp);
            options.Children.Add(new TextBlock
            {
                Text = Localization.T("Automation.CleanTempHint"),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Foreground = muted
            });
            options.Children.Add(nextRun);
            content.Children.Add(enabled);
            content.Children.Add(options);
            Refresh();
            return card;
        }

        private void AddTraySettings(StackPanel content, ToggleSwitch autoStartToggle)
        {
            var keepRunning = new ToggleSwitch
            {
                Header = Localization.T("Tray.KeepRunning"),
                IsOn = _settings.KeepRunningInTray,
                OnContent = Localization.T("Settings.On"),
                OffContent = Localization.T("Settings.Off")
            };
            var minimized = new ToggleSwitch
            {
                Header = Localization.T("Tray.StartMinimized"),
                IsOn = _settings.AutoStartMinimized,
                IsEnabled = autoStartToggle.IsOn,
                OnContent = Localization.T("Settings.On"),
                OffContent = Localization.T("Settings.Off")
            };
            autoStartToggle.Toggled += (_, __) =>
            {
                minimized.IsEnabled = autoStartToggle.IsOn;
                ApplyTraySettings();
            };
            minimized.Toggled += (_, __) =>
            {
                _settings.AutoStartMinimized = minimized.IsOn;
                _settings.Save();
                if (_settings.AutoStartWithWindows) ApplyAutoStart(true);
                ApplyTraySettings();
            };
            keepRunning.Toggled += (_, __) =>
            {
                _settings.KeepRunningInTray = keepRunning.IsOn;
                _settings.Save();
                ApplyTraySettings();
            };
            content.Children.Add(minimized);
            content.Children.Add(keepRunning);
        }
    }
}
