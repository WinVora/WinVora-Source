using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using ToolkitControls = CommunityToolkit.WinUI.Controls;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private enum UndoState { Available, Undone, Superseded, Missing }

        private readonly ChangeLog _changeLog = ChangeLog.Load(AppDataPaths.File("changes.json"));
        private Dictionary<string, string>? _trackedSettings;
        private int _undoLoadVersion;

        private void SetupChangeTracking()
        {
            // Vor der ersten Sprachauswahl hat noch niemand etwas geändert.
            if (_settings.HasChosenLanguage) _trackedSettings = SettingChanges.Capture(_settings);
            AppSettings.Saved = RecordSettingChanges;
        }

        private void RecordSettingChanges(AppSettings saved)
        {
            if (!ReferenceEquals(saved, _settings) || (_trackedSettings == null && !saved.HasChosenLanguage)) return;
            var current = SettingChanges.Capture(saved);
            if (_trackedSettings is { } before)
                foreach (ChangeRecord change in SettingChanges.Compare(before, current, DateTime.UtcNow).ToList())
                    _changeLog.Add(change);
            _trackedSettings = current;
        }

        private void RecordStartupToggle(StartupItem item, bool enabled) => _changeLog.Add(new ChangeRecord
        {
            TimestampUtc = DateTime.UtcNow,
            Kind = ChangeKind.StartupToggle,
            Target = item.Id,
            Source = item.Source,
            Name = item.Name,
            OldValue = (!enabled).ToString(),
            NewValue = enabled.ToString()
        });

        // Entfernt einen Eintrag aus HKCU Run und merkt sich, wie er wiederherzustellen ist.
        private bool RemoveStartupEntryWithUndo(AutostartEntry entry)
        {
            StoredStartupCommand? stored = AutostartService.ReadStored(entry.Name);
            if (!AutostartService.RemoveEntry(entry)) return false;
            if (stored != null)
                _changeLog.Add(new ChangeRecord
                {
                    TimestampUtc = DateTime.UtcNow,
                    Kind = ChangeKind.StartupRemoved,
                    Target = entry.Name,
                    Source = StartupSource.UserRun,
                    Name = entry.Name,
                    OldValue = stored.Command,
                    ExpandCommand = stored.Expand,
                    WasEnabled = entry.Enabled
                });
            return true;
        }

        private async Task RenderUndoPageAsync()
        {
            int version = ++_undoLoadVersion;
            IReadOnlyList<ChangeRecord> records = _changeLog.Records;
            var sources = records.Where(record => record.Kind != ChangeKind.Setting && record.UndoneUtc == null)
                .Select(record => record.Source).Distinct().ToList();
            var startup = new List<StartupItem>();
            if (sources.Count > 0)
            {
                if (UndoListPanel.Children.Count == 0)
                    UndoListPanel.Children.Add(LoadingStateUiBuilder.Create(
                        RootGrid.Resources, animate: _settings.AnimationMode == "Full"));
                try { startup = await Task.Run(() => sources.SelectMany(StartupSourceService.Read).ToList()); }
                catch (Exception ex) { Logger.LogError("Autostart für Rückgängig lesen", ex); }
                if (version != _undoLoadVersion) return;
            }

            UndoListPanel.Children.Clear();
            UndoListPanel.Children.Add(new TextBlock
            {
                Text = Localization.T("Undo.Intro"),
                Margin = new Thickness(UiMetrics.TextInset, 0, UiMetrics.TextInset, 0),
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"]
            });
            if (records.Count == 0)
            {
                UndoListPanel.Children.Add(MakeEmptyState("\uE7A7",
                    Localization.T("Undo.EmptyTitle"), Localization.T("Undo.EmptyDescription")));
                return;
            }

            var settings = SettingChanges.Capture(_settings);
            var culture = CultureInfo.GetCultureInfo(Localization.CultureName);
            foreach (var day in records.GroupBy(record => record.TimestampUtc.ToLocalTime().Date))
            {
                UndoListPanel.Children.Add(new TextBlock
                {
                    Text = day.Key.ToString("D", culture),
                    Style = (Style)Application.Current.Resources["WinVoraSectionTitleStyle"],
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundBrush"],
                    Margin = new Thickness(UiMetrics.TextInset, UiMetrics.SpaceSm, 0, 0)
                });
                var rows = ListGroup.Create();
                foreach (ChangeRecord record in day)
                    rows.Children.Add(BuildUndoCard(record, GetUndoState(record, settings, startup), culture));
                UndoListPanel.Children.Add(rows);
            }
        }

        private static UndoState GetUndoState(
            ChangeRecord record, IReadOnlyDictionary<string, string> settings, IReadOnlyList<StartupItem> startup)
        {
            if (record.UndoneUtc != null) return UndoState.Undone;
            if (record.Kind == ChangeKind.Setting)
                return !settings.TryGetValue(record.Target, out string? value) ? UndoState.Missing
                    : value == record.NewValue ? UndoState.Available : UndoState.Superseded;

            StartupItem? item = startup.FirstOrDefault(entry => entry.Source == record.Source &&
                entry.Id.Equals(record.Target, StringComparison.OrdinalIgnoreCase));
            if (record.Kind == ChangeKind.StartupRemoved)
                return item == null ? UndoState.Available : UndoState.Superseded;
            return item == null ? UndoState.Missing
                : item.Enabled.ToString() == record.NewValue ? UndoState.Available : UndoState.Superseded;
        }

        private static string GetChangeName(ChangeRecord record) =>
            record.Kind == ChangeKind.Setting ? SettingChanges.Label(record.Target) : record.Name;

        private ToolkitControls.SettingsCard BuildUndoCard(ChangeRecord record, UndoState state, CultureInfo culture)
        {
            string name = GetChangeName(record);
            string change = record.Kind switch
            {
                ChangeKind.Setting => $"{SettingChanges.Describe(record.Target, record.OldValue)} → {SettingChanges.Describe(record.Target, record.NewValue)}",
                ChangeKind.StartupRemoved => Localization.T("Undo.StartupRemoved"),
                _ => $"{DescribeStartupState(record.OldValue)} → {DescribeStartupState(record.NewValue)}"
            };
            string kind = Localization.T(record.Kind == ChangeKind.Setting ? "Undo.KindSetting" : "Undo.KindStartup");

            FrameworkElement action;
            if (state == UndoState.Available)
            {
                var undo = new Button { Content = Localization.T("Undo.Action") };
                AutomationProperties.SetName(undo, Localization.F("Undo.ActionFor", name));
                undo.Click += async (_, __) =>
                {
                    undo.IsEnabled = false;
                    await UndoChangeAsync(record);
                };
                action = undo;
            }
            else
                action = new TextBlock
                {
                    Text = Localization.T(state switch
                    {
                        UndoState.Undone => "Undo.Done",
                        UndoState.Superseded => "Undo.Superseded",
                        _ => "Undo.Missing"
                    }),
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"]
                };

            var card = new ToolkitControls.SettingsCard
            {
                Header = name,
                Description = $"{kind}  ·  {change}  ·  {record.TimestampUtc.ToLocalTime().ToString("t", culture)}",
                HeaderIcon = new FontIcon { Glyph = record.Kind == ChangeKind.Setting ? "\uE713" : "\uE768" },
                Content = action,
                MinHeight = 60,
                Padding = new Thickness(UiMetrics.CompactCardPadding, 10, UiMetrics.CompactCardPadding, 10)
            };
            if (record.Kind == ChangeKind.StartupRemoved) ToolTipService.SetToolTip(card, record.OldValue);
            return card;
        }

        private static string DescribeStartupState(string value) =>
            Localization.T(value == bool.TrueString ? "Autostart.Active" : "Autostart.Disabled");

        private async Task UndoChangeAsync(ChangeRecord record)
        {
            string name = GetChangeName(record);
            StartupToggleResult result;
            try
            {
                result = record.Kind switch
                {
                    ChangeKind.Setting => UndoSetting(record),
                    ChangeKind.StartupRemoved => await Task.Run(() => AutostartService.Restore(
                        record.Target, new StoredStartupCommand(record.OldValue, record.ExpandCommand), record.WasEnabled))
                        ? StartupToggleResult.Success : StartupToggleResult.Failed,
                    _ => await UndoStartupToggleAsync(record)
                };
            }
            catch (Exception ex)
            {
                Logger.LogError($"Rückgängig: {record.Kind} {record.Target}", ex);
                result = StartupToggleResult.Failed;
            }

            if (result == StartupToggleResult.Success)
            {
                _changeLog.MarkUndone(record, DateTime.UtcNow);
                name = GetChangeName(record);
                if (record.Kind != ChangeKind.Setting) ScheduleDashboardRefresh();
                ShowInfo(Localization.F("Undo.Success", name), InfoBarSeverity.Success);
            }
            else if (result == StartupToggleResult.Cancelled)
                ShowInfo(Localization.T("Autostart.AdminCancelled"), InfoBarSeverity.Informational);
            else
                ShowInfo(Localization.F("Undo.Failed", name), InfoBarSeverity.Error);
            if (_currentPageKey == "Undo") await RenderUndoPageAsync();
        }

        private static async Task<StartupToggleResult> UndoStartupToggleAsync(ChangeRecord record)
        {
            StartupItem? item = await Task.Run(() => StartupSourceService.Find(record.Source, record.Target));
            if (item == null) return StartupToggleResult.NotFound;
            bool wanted = record.OldValue == bool.TrueString;
            return item.Enabled == wanted ? StartupToggleResult.Success : await ChangeStartupItemAsync(item, wanted);
        }

        private StartupToggleResult UndoSetting(ChangeRecord record)
        {
            if (!SettingChanges.IsKnown(record.Target)) return StartupToggleResult.NotFound;
            // Ein offenes Einstellungsfenster würde noch den alten Wert zeigen.
            _settingsWindow?.Close();
            SettingChanges.Apply(_settings, record.Target, record.OldValue);
            // Das Zurücknehmen selbst ist keine neue Änderung.
            _trackedSettings = SettingChanges.Capture(_settings);
            _settings.Save();
            ApplyRestoredSetting(record.Target);
            return StartupToggleResult.Success;
        }

        private void ApplyRestoredSetting(string name)
        {
            switch (name)
            {
                case nameof(AppSettings.ColorScheme):
                    ApplyConfiguredColorScheme(persist: false);
                    break;
                case nameof(AppSettings.UseMica):
                case nameof(AppSettings.GlassIntensity):
                    ApplyGlass();
                    break;
                case nameof(AppSettings.Language):
                    Localization.CurrentLanguage = _settings.Language;
                    ApplyLanguage();
                    RefreshLoadedPagesForLanguageChange();
                    break;
                case nameof(AppSettings.UpdateChannel):
                    // Das zuvor gefundene Update kann aus dem anderen Kanal stammen.
                    _pendingUpdateInfo = null;
                    UpdateAvailableBadge.Visibility = Visibility.Collapsed;
                    UpdateNavigationAccessibility();
                    UpdateUpdateChannelUi();
                    break;
                case nameof(AppSettings.AutoStartWithWindows):
                case nameof(AppSettings.AutoStartMinimized):
                    ApplyAutoStart(_settings.AutoStartWithWindows);
                    ApplyTraySettings();
                    break;
                case nameof(AppSettings.GreetWithName):
                    UpdateDaylight();
                    break;
                case nameof(AppSettings.MeasureDayUsage):
                    RefreshDayMeasuring();
                    break;
                case nameof(AppSettings.WarnAboutProblems):
                    ApplyAlerts();
                    break;
                case nameof(AppSettings.WatchInternet):
                    ApplyOutageWatch();
                    break;
                case nameof(AppSettings.ShowTrayIcon):
                case nameof(AppSettings.KeepRunningInTray):
                    ApplyTraySettings();
                    break;
                case nameof(AppSettings.AutomationEnabled):
                case nameof(AppSettings.AutomationDay):
                case nameof(AppSettings.AutomationMinuteOfDay):
                    // Ein geänderter Termin zählt erst ab jetzt.
                    _settings.AutomationAnchorUtc = DateTime.UtcNow;
                    _settings.Save();
                    ApplyAutomationSettings();
                    break;
                case nameof(AppSettings.HiddenDashboardCards):
                case nameof(AppSettings.DashboardCardOrder):
                    ApplyDashboardCustomizationLayout();
                    break;
            }
        }
    }
}
