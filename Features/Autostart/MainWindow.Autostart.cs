using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ToolkitControls = CommunityToolkit.WinUI.Controls;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private IReadOnlyList<StartupItem> _startupItems = Array.Empty<StartupItem>();
        private readonly Dictionary<string, (string Publisher, bool Signed)> _startupIdentities =
            new(StringComparer.OrdinalIgnoreCase);
        private StackPanel? _autostartGroupsPanel;
        private string _autostartSearch = "";
        private StartupSource? _autostartSourceFilter;
        private bool _showMicrosoftTasks;
        private int _autostartLoadVersion;

        private async void Autostart_Click(object sender, RoutedEventArgs e)
        {
            if (!TrySetPage("Autostart")) return;
            await RenderAutostartPageAsync();
        }

        private async Task RenderAutostartPageAsync()
        {
            int version = ++_autostartLoadVersion;
            AutostartListPanel.Children.Clear();
            AutostartListPanel.Children.Add(LoadingStateUiBuilder.Create(
                RootGrid.Resources, animate: _settings.AnimationMode == "Full"));
            SetGlobalStatus(Localization.T("Autostart.Loading"));
            IReadOnlyList<StartupItem> items;
            try
            {
                items = await Task.Run(StartupSourceService.GetAll);
            }
            finally
            {
                SetGlobalStatus(null);
            }
            if (version != _autostartLoadVersion) return;
            _startupItems = items;
            AutostartListPanel.Children.Clear();
            AutostartListPanel.Children.Add(BuildAutostartToolbar());
            _autostartGroupsPanel = new StackPanel { Spacing = UiMetrics.SpaceXl };
            AutostartListPanel.Children.Add(_autostartGroupsPanel);
            RenderAutostartGroups();
        }

        private Grid BuildAutostartToolbar()
        {
            var toolbar = new Grid { ColumnSpacing = UiMetrics.SpaceMd, RowSpacing = UiMetrics.SpaceSm };
            toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            toolbar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            toolbar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var search = new TextBox
            {
                Text = _autostartSearch,
                PlaceholderText = Localization.T("Autostart.Search"),
                VerticalAlignment = VerticalAlignment.Center
            };
            AutomationProperties.SetName(search, Localization.T("Autostart.Search"));
            search.TextChanged += (_, __) =>
            {
                _autostartSearch = search.Text.Trim();
                RenderAutostartGroups();
            };
            toolbar.Children.Add(search);

            var filter = new ComboBox { MinWidth = 210 };
            AutomationProperties.SetName(filter, Localization.T("Autostart.Filter"));
            filter.Items.Add(new ComboBoxItem { Content = Localization.T("Autostart.AllSources") });
            foreach (StartupSource source in Enum.GetValues<StartupSource>())
                filter.Items.Add(new ComboBoxItem { Content = GetStartupSourceName(source), Tag = source });
            filter.SelectedItem = filter.Items.OfType<ComboBoxItem>()
                .First(item => (item.Tag as StartupSource?) == _autostartSourceFilter);
            filter.SelectionChanged += (_, __) =>
            {
                _autostartSourceFilter = (filter.SelectedItem as ComboBoxItem)?.Tag as StartupSource?;
                RenderAutostartGroups();
            };
            Grid.SetColumn(filter, 1);
            toolbar.Children.Add(filter);

            var microsoft = new CheckBox
            {
                IsChecked = _showMicrosoftTasks,
                Content = Localization.T("Autostart.ShowMicrosoft")
            };
            microsoft.Click += (_, __) =>
            {
                _showMicrosoftTasks = microsoft.IsChecked == true;
                RenderAutostartGroups();
            };
            Grid.SetRow(microsoft, 1);
            Grid.SetColumnSpan(microsoft, 2);
            toolbar.Children.Add(microsoft);
            return toolbar;
        }

        private void RenderAutostartGroups()
        {
            if (_autostartGroupsPanel == null) return;
            var available = _startupItems.Where(item => _showMicrosoftTasks || !item.ReadOnly).ToList();
            var visible = available
                .Where(item => _autostartSourceFilter == null || item.Source == _autostartSourceFilter)
                .Where(item => _autostartSearch.Length == 0 ||
                    item.Name.Contains(_autostartSearch, StringComparison.CurrentCultureIgnoreCase) ||
                    item.Command.Contains(_autostartSearch, StringComparison.CurrentCultureIgnoreCase))
                .ToList();
            if (_currentPageKey == "Autostart")
                PageSubtitle.Text = Localization.F("Autostart.Summary", available.Count, available.Count(item => item.Enabled));

            _autostartGroupsPanel.Children.Clear();
            foreach (var group in visible.GroupBy(item => item.Source).OrderBy(group => group.Key))
            {
                var section = new StackPanel { Spacing = UiMetrics.SpaceSm };
                section.Children.Add(new TextBlock
                {
                    Text = $"{GetStartupSourceName(group.Key)} ({group.Count()})",
                    Style = (Style)Application.Current.Resources["WinVoraSectionTitleStyle"],
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundBrush"]
                });
                section.Children.Add(new TextBlock
                {
                    Text = Localization.T(group.Key switch
                    {
                        StartupSource.UserRun or StartupSource.UserFolder => "Autostart.ScopeUser",
                        StartupSource.ScheduledTask => "Autostart.ScopeTask",
                        _ => "Autostart.ScopeMachine"
                    }),
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"]
                });
                var rows = ListGroup.Create();
                rows.Margin = new Thickness(0, UiMetrics.SpaceXs, 0, 0);
                // Was tatsächlich mitstartet, steht zuerst.
                foreach (StartupItem item in group.OrderByDescending(item => item.Enabled)
                             .ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase))
                    rows.Children.Add(BuildAutostartCard(item));
                section.Children.Add(rows);
                _autostartGroupsPanel.Children.Add(section);
            }
            if (visible.Count == 0)
                _autostartGroupsPanel.Children.Add(MakeEmptyState(
                    "\uE768",
                    Localization.T(available.Count == 0 ? "Autostart.EmptyTitle" : "Autostart.NoMatchTitle"),
                    Localization.T(available.Count == 0 ? "Autostart.EmptyDescription" : "Autostart.NoMatchDescription")));
        }

        private static string GetStartupSourceName(StartupSource source) => source switch
        {
            StartupSource.UserRun => Localization.T("Autostart.SourceUserRun"),
            StartupSource.MachineRun => Localization.T("Autostart.SourceMachineRun"),
            StartupSource.MachineRun32 => Localization.T("Autostart.SourceMachineRun32"),
            StartupSource.UserFolder => Localization.T("Autostart.SourceUserFolder"),
            StartupSource.MachineFolder => Localization.T("Autostart.SourceMachineFolder"),
            _ => Localization.T("Autostart.SourceTask")
        };

        private ToolkitControls.SettingsCard BuildAutostartCard(StartupItem item)
        {
            bool hasPath = AutostartService.TryGetCommandTargetPath(item.Command, out string path);
            // Aufgaben ohne Programmaufruf (COM-Handler) haben keinen Dateipfad.
            bool missing = item.Command.Length > 0 && !AutostartService.CommandTargetExists(item.Command);
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = UiMetrics.SpaceMd };
            if (missing)
                actions.Children.Add(CommonUiBuilder.CreateStatusBadge(
                    Localization.T("Autostart.FileMissing"), warning: true, RootGrid.Resources));
            if (item.ReadOnly)
                actions.Children.Add(new TextBlock
                {
                    Text = Localization.T(item.Enabled ? "Autostart.Active" : "Autostart.Disabled") + " · " +
                           Localization.T("Autostart.ReadOnly"),
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"]
                });
            else
                actions.Children.Add(BuildAutostartToggle(item));
            if (BuildAutostartMenu(item, hasPath && File.Exists(path) ? path : null, missing) is { } menu)
                actions.Children.Add(menu);

            var card = new ToolkitControls.SettingsCard
            {
                Header = item.Name,
                Description = DescribeStartupItem(item, path),
                Content = actions,
                MinHeight = 60,
                Padding = new Thickness(UiMetrics.CompactCardPadding, 10, UiMetrics.CompactCardPadding, 10)
            };
            ToolTipService.SetToolTip(card, item.Command.Length > 0 ? item.Command : item.Id);
            if (hasPath && !_startupIdentities.ContainsKey(path)) _ = LoadAutostartIdentityAsync(card, item, path);
            return card;
        }

        private string DescribeStartupItem(StartupItem item, string path)
        {
            string location = path.Length > 0 ? path : item.Id;
            if (location.Length > 80) location = location[..32] + "…" + location[^45..];
            if (path.Length == 0 || !_startupIdentities.TryGetValue(path, out var identity)) return location;
            bool publisherKnown = identity.Publisher is not ("-" or "");
            string publisher = publisherKnown ? identity.Publisher : Localization.T("Autostart.PublisherUnknown");
            string origin = publisher + "  ·  " +
                Localization.T(identity.Signed ? "Autostart.Signed" : "Autostart.SignatureUnknown");
            // Bei bekannter, signierter Herkunft genügt der Dateiname. Der ganze
            // Pfad steht im Tooltip, bei allen anderen Einträgen weiter in der Zeile.
            return publisherKnown && identity.Signed && File.Exists(path)
                ? origin + "  ·  " + Path.GetFileName(path)
                : origin + "\n" + location;
        }

        private ToggleSwitch BuildAutostartToggle(StartupItem item)
        {
            var toggle = new ToggleSwitch
            {
                IsOn = item.Enabled,
                OnContent = Localization.T("Autostart.Active"),
                OffContent = Localization.T("Autostart.Disabled")
            };
            AutomationProperties.SetName(toggle, item.Name);
            if (item.AlwaysNeedsAdmin) ToolTipService.SetToolTip(toggle, Localization.T("Autostart.AdminHint"));
            bool reverting = false;
            toggle.Toggled += async (_, __) =>
            {
                if (reverting) return;
                bool requested = toggle.IsOn;
                toggle.IsEnabled = false;
                StartupToggleResult result = await ChangeStartupItemAsync(item, requested);
                // Immer den tatsächlichen Zustand zeigen, nicht den gewünschten.
                StartupItem? actual = await Task.Run(() => StartupSourceService.Find(item.Source, item.Id));
                if (actual != null)
                    _startupItems = _startupItems.Select(existing =>
                        existing.Source == actual.Source && existing.Id.Equals(actual.Id, StringComparison.OrdinalIgnoreCase)
                            ? actual
                            : existing).ToList();
                reverting = true;
                toggle.IsOn = actual?.Enabled ?? !requested;
                reverting = false;
                toggle.IsEnabled = actual != null;
                switch (result)
                {
                    case StartupToggleResult.Success:
                        RecordStartupToggle(item, requested);
                        ScheduleDashboardRefresh();
                        ShowInfo(Localization.F(requested ? "Autostart.EnabledMessage" : "Autostart.DisabledMessage", item.Name), InfoBarSeverity.Success);
                        break;
                    case StartupToggleResult.Cancelled:
                        ShowInfo(Localization.T("Autostart.AdminCancelled"), InfoBarSeverity.Informational);
                        break;
                    case StartupToggleResult.NotFound:
                        ShowInfo(Localization.F("Autostart.Gone", item.Name), InfoBarSeverity.Warning);
                        await RenderAutostartPageAsync();
                        break;
                    default:
                        ShowInfo(Localization.F("Autostart.ChangeFailed", item.Name), InfoBarSeverity.Error);
                        break;
                }
            };
            return toggle;
        }

        private static async Task<StartupToggleResult> ChangeStartupItemAsync(StartupItem item, bool enabled)
        {
            try
            {
                if (item.AlwaysNeedsAdmin)
                    return await ElevatedActionService.RunStartupToggleElevatedAsync(item, enabled);
                try
                {
                    return await Task.Run(() => StartupSourceService.SetEnabled(item, enabled));
                }
                catch (UnauthorizedAccessException) when (item.Source == StartupSource.ScheduledTask)
                {
                    // Eigene Aufgaben darf der Benutzer selbst ändern, fremde nicht.
                    return await ElevatedActionService.RunStartupToggleElevatedAsync(item, enabled);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError($"Autostart {item.Name}", ex);
                return StartupToggleResult.Failed;
            }
        }

        private Button? BuildAutostartMenu(StartupItem item, string? existingPath, bool missing)
        {
            var flyout = new MenuFlyout();
            if (existingPath != null)
            {
                var open = new MenuFlyoutItem
                {
                    Text = Localization.T("Autostart.OpenLocation"),
                    Icon = new FontIcon { Glyph = "\uE838" }
                };
                open.Click += (_, __) =>
                {
                    if (ExplorerService.SelectFile(existingPath) == ExplorerOpenResult.Missing)
                        ShowInfo(Localization.T("Autostart.FileGone"), InfoBarSeverity.Warning);
                };
                flyout.Items.Add(open);
            }
            if (missing && item.Source == StartupSource.UserRun)
            {
                var remove = new MenuFlyoutItem
                {
                    Text = Localization.T("Autostart.RemoveMissing"),
                    Icon = new FontIcon { Glyph = "\uE74D" }
                };
                remove.Click += async (_, __) => await RemoveMissingStartupItemAsync(item);
                flyout.Items.Add(remove);
            }
            if (flyout.Items.Count == 0) return null;
            var button = new Button
            {
                Content = new FontIcon { Glyph = "\uE712", FontSize = 16 },
                Padding = new Thickness(10, 6, 10, 6),
                Background = (SolidColorBrush)RootGrid.Resources["AppOverlay18"],
                Flyout = flyout
            };
            AutomationProperties.SetName(button, Localization.F("Autostart.MoreFor", item.Name));
            ToolTipService.SetToolTip(button, Localization.T("Autostart.More"));
            return button;
        }

        private async Task RemoveMissingStartupItemAsync(StartupItem item)
        {
            bool confirmed = await ConfirmAsync(
                Localization.T("Autostart.RemoveTitle"),
                Localization.F("Autostart.RemoveMessage", item.Name),
                Localization.T("Autostart.RemoveMissing"),
                respectDeleteConfirmationSetting: false);
            if (!confirmed) return;
            if (!RemoveStartupEntryWithUndo(new AutostartEntry(item.Name, item.Command, item.Enabled)))
            {
                ShowInfo(Localization.T("Autostart.RemoveFailed"), InfoBarSeverity.Error);
                return;
            }
            ShowInfo(Localization.T("Autostart.Removed"), InfoBarSeverity.Success);
            ScheduleDashboardRefresh();
            await RenderAutostartPageAsync();
        }

        private async Task LoadAutostartIdentityAsync(ToolkitControls.SettingsCard card, StartupItem item, string path)
        {
            var identity = await Task.Run(() => AutostartService.GetFileIdentity(item.Command));
            _startupIdentities[path] = identity;
            card.Description = DescribeStartupItem(item, path);
        }

        private void SaveSecondaryWindowPlacement(Window window, bool settingsWindow)
        {
            // Beendet sich die App für ein Update, kann das Fenster intern schon weg
            // sein. Dann bleibt die zuletzt gespeicherte Position.
            if (window.AppWindow is not { } appWindow) return;
            var position = appWindow.Position;
            var size = appWindow.Size;
            if (settingsWindow)
            {
                _settings.SettingsWindowX = position.X;
                _settings.SettingsWindowY = position.Y;
                _settings.SettingsWindowWidth = size.Width;
                _settings.SettingsWindowHeight = size.Height;
            }
            else
            {
                _settings.ChangelogWindowX = position.X;
                _settings.ChangelogWindowY = position.Y;
                _settings.ChangelogWindowWidth = size.Width;
                _settings.ChangelogWindowHeight = size.Height;
            }
            _settings.Save();
        }

        // Dünne Trennlinie unter der (ausgeblendeten) Titelleiste. Wird in eine
        // eigene, feste Grid.Row (nicht in den scrollbaren Bereich) gesetzt,
        // damit sie garantiert nicht mitscrollt.
    }
}
