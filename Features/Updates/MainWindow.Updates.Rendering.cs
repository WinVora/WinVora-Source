using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ToolkitControls = CommunityToolkit.WinUI.Controls;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        // Baut die Update-Karten auf und stößt das Nachladen der Details an.
        // Ausgelagert, damit sowohl ein frischer winget-Aufruf als auch ein
        // gecachtes Ergebnis (siehe Bug #6-Fix) darüber angezeigt werden können.
        private void RenderWingetPackages(List<WingetPackage> packages)
        {
            ContentArea.Children.Clear();
            _wingetRows.Clear();
            _wingetIconCards.Clear();
            _loadedWingetIcons.Clear();
            _wingetStatusBadges.Clear();
            _wingetCardProgressBars.Clear();

            bool en = Localization.CurrentLanguage == "en";
            DateTime now = DateTime.UtcNow;
            _settings.DeferredUpdates.RemoveAll(entry => entry.HiddenUntilUtc.HasValue && entry.HiddenUntilUtc <= now);
            var allPackages = packages.ToList();
            var hiddenIds = _settings.DeferredUpdates.Select(entry => entry.PackageId)
                .Concat(_settings.IgnoredUpdateIds)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            int hiddenCount = packages.Count(package => hiddenIds.Contains(package.Id));
            packages = packages.Where(package => !hiddenIds.Contains(package.Id)).ToList();
            IneffectiveUpdates.Prune(_settings.IneffectiveUpdates, allPackages);
            var ineffective = packages
                .Select(package => (Package: package, Entry: IneffectiveUpdates.Find(_settings.IneffectiveUpdates, package)))
                .Where(item => item.Entry != null).ToList();
            packages = packages.Except(ineffective.Select(item => item.Package)).ToList();
            _settings.Save();

            if (hiddenCount > 0)
            {
                ContentArea.Children.Add(new TextBlock
                {
                    Text = en ? "Postponed and ignored updates" : "Zurückgestellte und ignorierte Updates",
                    FontSize = 17,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Margin = new Thickness(2, 0, 0, 8)
                });
                foreach (var deferred in _settings.DeferredUpdates.ToList())
                {
                    var package = allPackages.FirstOrDefault(item => item.Id.Equals(deferred.PackageId, StringComparison.OrdinalIgnoreCase));
                    string until = deferred.HiddenUntilUtc.HasValue
                        ? deferred.HiddenUntilUtc.Value.ToLocalTime().ToString("g")
                        : (en ? "Permanently ignored" : "Dauerhaft ignoriert");
                    var restore = new Button { Content = en ? "Restore" : "Wieder anzeigen" };
                    restore.Click += (_, __) =>
                    {
                        _settings.DeferredUpdates.Remove(deferred);
                        _settings.IgnoredUpdateIds.RemoveAll(id =>
                            id.Equals(deferred.PackageId, StringComparison.OrdinalIgnoreCase));
                        _settings.Save();
                        if (_cachedPackages != null) RenderWingetPackages(_cachedPackages);
                    };
                    var hiddenActions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                    hiddenActions.Children.Add(CommonUiBuilder.CreateStatusBadge(
                        deferred.HiddenUntilUtc.HasValue ? (en ? "Postponed" : "Zurückgestellt") : (en ? "Ignored" : "Ignoriert"),
                        warning: true, resources: RootGrid.Resources));
                    hiddenActions.Children.Add(restore);
                    ContentArea.Children.Add(new ToolkitControls.SettingsCard
                    {
                        Header = package?.Name ?? deferred.PackageId,
                        Description = until,
                        HeaderIcon = new FontIcon { Glyph = "\uE823" },
                        Content = hiddenActions
                    });
                }
                foreach (var ignoredId in _settings.IgnoredUpdateIds.ToList())
                {
                    if (_settings.DeferredUpdates.Any(entry =>
                        entry.PackageId.Equals(ignoredId, StringComparison.OrdinalIgnoreCase)))
                        continue;
                    var package = allPackages.FirstOrDefault(item =>
                        item.Id.Equals(ignoredId, StringComparison.OrdinalIgnoreCase));
                    var restore = new Button { Content = en ? "Restore" : "Wieder anzeigen" };
                    restore.Click += (_, __) =>
                    {
                        _settings.IgnoredUpdateIds.RemoveAll(id =>
                            id.Equals(ignoredId, StringComparison.OrdinalIgnoreCase));
                        _settings.Save();
                        if (_cachedPackages != null) RenderWingetPackages(_cachedPackages);
                    };
                    var ignoredActions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                    ignoredActions.Children.Add(CommonUiBuilder.CreateStatusBadge(
                        en ? "Ignored" : "Ignoriert", warning: true, resources: RootGrid.Resources));
                    ignoredActions.Children.Add(restore);
                    ContentArea.Children.Add(new ToolkitControls.SettingsCard
                    {
                        Header = package?.Name ?? ignoredId,
                        Description = en ? "Permanently ignored" : "Dauerhaft ignoriert",
                        HeaderIcon = new FontIcon { Glyph = "\uE823" },
                        Content = ignoredActions
                    });
                }
            }

            if (packages.Count == 0)
            {
                PageSubtitle.Text = ineffective.Count > 0
                    ? Localization.T("Update.NoOther")
                    : en ? "No updates available" : "Keine Updates verfügbar";
                HealthUpdatesText.Text = Localization.T("Common.None");
                UpdateDashboardStatusSummary();
                _wingetSelectAllState = false;
                UpdateWingetSelectAllAppearance();

                ContentArea.Children.Add(MakeEmptyState(
                    "\uE895",
                    ineffective.Count > 0 ? Localization.T("Update.NoOther") : en ? "Everything is up to date" : "Alles ist aktuell",
                    ineffective.Count > 0 ? Localization.T("Update.NoOtherHint") : en ? "No program updates were found." : "Es wurden keine Programm-Updates gefunden.",
                    en ? "Check again" : "Erneut prüfen",
                    async () => await LoadWinget(forceRefresh: true)));
                AddIneffectiveUpdates(ineffective);
                AddIncomparableVersionNotes();
                return;
            }

            PageSubtitle.Text = (packages.Count == 1
                ? (en ? "1 app has an update" : "1 App hat ein Update")
                : (en ? $"{packages.Count} apps have updates" : $"{packages.Count} Apps haben Updates")) +
                (hiddenCount > 0 ? (en ? $" · {hiddenCount} hidden" : $" · {hiddenCount} ausgeblendet") : "");

            HealthUpdatesText.Text = packages.Count.ToString();
            UpdateDashboardStatusSummary();

            // Pakete starten standardmäßig alle ausgewählt (IsOn = true weiter
            // unten) - der Button muss also mit "Alle abwählen" starten.
            _wingetSelectAllState = true;
            UpdateWingetSelectAllAppearance();
            _viewState.RetainUpdates(packages.Select(package => package.Id).ToHashSet(StringComparer.OrdinalIgnoreCase));

            foreach (var pkg in packages)
            {
                var toggle = new CheckBox
                {
                    IsChecked = _viewState.IsUpdateSelected(pkg.Id)
                };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(toggle,
                    en ? $"Select update for {pkg.Name}" : $"Update für {pkg.Name} auswählen");

                var deferButton = new Button
                {
                    Content = "⋯",
                    Width = 40,
                    Height = 34,
                    Padding = new Thickness(0),
                    Background = (SolidColorBrush)RootGrid.Resources["AppOverlay18"]
                };
                ToolTipService.SetToolTip(deferButton,
                    en ? "Postpone or ignore update" : "Update zurückstellen oder ignorieren");
                var deferMenu = new MenuFlyout();
                foreach (var option in new (string Label, int? Days)[]
                {
                    (en ? "Hide for 1 day" : "1 Tag zurückstellen", 1),
                    (en ? "Hide for 7 days" : "7 Tage zurückstellen", 7),
                    (en ? "Hide for 30 days" : "30 Tage zurückstellen", 30),
                    (en ? "Ignore permanently" : "Dauerhaft ignorieren", null)
                })
                {
                    var menuItem = new MenuFlyoutItem { Text = option.Label };
                    menuItem.Click += (_, __) => DeferUpdate(pkg, option.Days);
                    deferMenu.Items.Add(menuItem);
                }
                deferButton.Flyout = deferMenu;
                var detailsButton = new Button
                {
                    Content = en ? "Details" : "Details",
                    Height = 34,
                    Padding = new Thickness(10, 4, 10, 4),
                    Background = (SolidColorBrush)RootGrid.Resources["AppOverlay18"]
                };
                ToolTipService.SetToolTip(detailsButton, en ? "Show technical package details" : "Technische Paketdetails anzeigen");
                var detailsText = new TextBlock
                {
                    Text = UpdateUiBuilder.TechnicalDetails(pkg, en),
                    TextWrapping = TextWrapping.Wrap,
                    MaxWidth = 420
                };
                detailsButton.Flyout = new Flyout
                {
                    Content = detailsText
                };
                var statusText = new TextBlock
                {
                    Text = en ? "Ready" : "Bereit",
                    FontSize = 12,
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"],
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 4, 0)
                };
                _wingetStatusBadges[pkg.Id] = statusText;

                var cardProgress = new ProgressBar
                {
                    Minimum = 0,
                    Maximum = 100,
                    Height = 4,
                    Visibility = Visibility.Collapsed,
                    HorizontalAlignment = HorizontalAlignment.Stretch
                };
                _wingetCardProgressBars[pkg.Id] = cardProgress;

                var cardActions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                cardActions.Children.Add(statusText);
                cardActions.Children.Add(detailsButton);
                cardActions.Children.Add(deferButton);

                var cardContent = new StackPanel
                {
                    Spacing = 8
                };
                cardContent.Children.Add(cardActions);
                cardContent.Children.Add(cardProgress);

                bool requiresElevation = WingetElevationPolicy.RequiresElevationBeforeInstall(pkg.Id) ||
                                         _settings.ElevatedUpdateIds.Contains(pkg.Id, StringComparer.OrdinalIgnoreCase);
                bool requiresShutdown = WingetElevationPolicy.RequiresApplicationShutdown(pkg.Id) ||
                                        _settings.ShutdownUpdateIds.Contains(pkg.Id, StringComparer.OrdinalIgnoreCase);
                string requirementHint = requiresElevation && requiresShutdown
                    ? (en ? "Closes app  ·  Administrator approval" : "Schließt App  ·  Administratorbestätigung")
                    : requiresElevation
                        ? (en ? "Administrator approval" : "Administratorbestätigung")
                        : requiresShutdown
                            ? (en ? "Closes app" : "Schließt App")
                            : string.Empty;
                var summaryText = new TextBlock { Text = UpdateUiBuilder.Summary(pkg, null, null, requirementHint) };

                var card = new ToolkitControls.SettingsCard
                {
                    Header = CommonUiBuilder.CreateSelectableHeader(toggle, pkg.Name, summaryText, RootGrid.Resources),
                    HeaderIcon = new FontIcon { Glyph = "\uE7B8" }, // Platzhalter-App-Icon
                    Content = cardContent,
                    Background = (SolidColorBrush)RootGrid.Resources["AppCardSurfaceBrush"],
                    BorderThickness = new Thickness(0),
                    BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                    Tag = detailsText
                };
                card.MinHeight = 68;
                card.Padding = new Thickness(16, 11, 16, 11);
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(card,
                    en ? $"Available update for {pkg.Name}" : $"Verfügbares Update für {pkg.Name}");

                void UpdateSelectionVisual()
                {
                    _viewState.SetUpdateSelected(pkg.Id, toggle.IsChecked == true);
                    if (_isBulkUpdatingWingetSelection) return;
                    UpdateWingetSelectionButton();
                }
                toggle.Checked += (_, __) => UpdateSelectionVisual();
                toggle.Unchecked += (_, __) => UpdateSelectionVisual();

                ContentArea.Children.Add(card);
                _wingetRows.Add((pkg, toggle, card, summaryText, requirementHint));
            }

            _wingetNoResultsText = MakeEmptyState("\uE721",
                Localization.T("Search.NoUpdates"), Localization.T("Search.TryOther"));
            _wingetNoResultsText.Visibility = Visibility.Collapsed;
            ContentArea.Children.Add(_wingetNoResultsText);
            AddIneffectiveUpdates(ineffective);
            AddIncomparableVersionNotes();
            ListGroup.Refresh(ContentArea);
            UpdateWingetSelectionButton();

            // Herausgeber und Größe laufen im Hintergrund nach (winget show pro Paket),
            // damit die Liste sofort erscheint und nicht auf alle Detailabfragen wartet.
            _ = LoadWingetDetailsInBackground(_wingetRows.ToList());

            // Echte App-Icons nachladen: winget-Pakete sind ja bereits installierte
            // Programme (es werden nur Updates aufgelistet) - wir suchen sie anhand
            // des Namens in der Registry und extrahieren ihr echtes Icon.
            _ = LoadWingetIconsInBackground(_wingetRows.ToList());
        }

        // Updates, nach denen die Version gleich blieb, stehen getrennt und werden
        // weder vorausgewählt noch mitgezählt.
        private void AddIneffectiveUpdates(IReadOnlyList<(WingetPackage Package, IneffectiveUpdateEntry? Entry)> updates)
        {
            if (updates.Count == 0) return;
            ContentArea.Children.Add(new TextBlock
            {
                Text = Localization.T("Update.IneffectiveTitle"),
                FontSize = 17,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Margin = new Thickness(2, 20, 0, 8)
            });
            DateTime windowsStartedUtc = DateTime.UtcNow - TimeSpan.FromMilliseconds(Environment.TickCount64);
            foreach (var (package, entry) in updates)
            {
                bool waiting = IneffectiveUpdates.IsWaitingForRestart(entry!, windowsStartedUtc);
                var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                actions.Children.Add(CommonUiBuilder.CreateStatusBadge(
                    Localization.T(waiting ? "Update.WaitingBadge" : "Update.IneffectiveBadge"), warning: true, RootGrid.Resources));
                var offerAgain = new Button { Content = Localization.T("Update.OfferAgain") };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(offerAgain, Localization.F("Update.OfferAgainFor", package.Name));
                offerAgain.Click += (_, __) =>
                {
                    if (_isUpdatingWinget || _isLoadingWinget) return;
                    IneffectiveUpdates.Forget(_settings.IneffectiveUpdates, package.Id);
                    _settings.Save();
                    if (_cachedPackages != null) RenderWingetPackagesPreservingState(_cachedPackages);
                };
                actions.Children.Add(offerAgain);
                ContentArea.Children.Add(new ToolkitControls.SettingsCard
                {
                    Header = package.Name,
                    Description = Localization.F(waiting ? "Update.WaitingDescription" : "Update.IneffectiveDescription",
                        package.Version, package.Available, entry!.RecordedUtc.ToLocalTime().ToString("g")),
                    HeaderIcon = new FontIcon { Glyph = waiting ? "\uE777" : "\uE7BA" },
                    Content = actions
                });
            }
        }

        // Diese Programme stehen nicht in der Liste, sollen aber nicht wortlos fehlen.
        private void AddIncomparableVersionNotes()
        {
            foreach (WingetPackage package in _incomparablePackages)
                ContentArea.Children.Add(new TextBlock
                {
                    Text = Localization.F("Update.IncomparableVersions", package.Name, package.Version, package.Available),
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"],
                    Margin = new Thickness(4, 12, 4, 0)
                });
        }

        private void DeferUpdate(WingetPackage package, int? days)
        {
            var previousDeferred = _settings.DeferredUpdates
                .Where(entry => entry.PackageId.Equals(package.Id, StringComparison.OrdinalIgnoreCase))
                .Select(entry => new DeferredUpdateEntry { PackageId = entry.PackageId, HiddenUntilUtc = entry.HiddenUntilUtc })
                .ToList();
            bool previouslyIgnored = _settings.IgnoredUpdateIds.Contains(package.Id, StringComparer.OrdinalIgnoreCase);
            _settings.DeferredUpdates.RemoveAll(entry =>
                entry.PackageId.Equals(package.Id, StringComparison.OrdinalIgnoreCase));
            _settings.IgnoredUpdateIds.RemoveAll(id =>
                id.Equals(package.Id, StringComparison.OrdinalIgnoreCase));
            if (days.HasValue)
            {
                _settings.DeferredUpdates.Add(new DeferredUpdateEntry
                {
                    PackageId = package.Id,
                    HiddenUntilUtc = DateTime.UtcNow.AddDays(days.Value)
                });
            }
            else
            {
                _settings.IgnoredUpdateIds.Add(package.Id);
            }
            _settings.Save();
            if (_cachedPackages != null) RenderWingetPackages(_cachedPackages);
            bool en = Localization.CurrentLanguage == "en";
            ShowUndoInfo(days.HasValue
                ? (en ? $"{package.Name} was postponed for {days.Value} day(s)." : $"{package.Name} wurde für {days.Value} Tag(e) zurückgestellt.")
                : (en ? $"{package.Name} will be ignored permanently." : $"{package.Name} wird dauerhaft ignoriert."), () =>
                {
                    _settings.DeferredUpdates.RemoveAll(entry => entry.PackageId.Equals(package.Id, StringComparison.OrdinalIgnoreCase));
                    _settings.IgnoredUpdateIds.RemoveAll(id => id.Equals(package.Id, StringComparison.OrdinalIgnoreCase));
                    _settings.DeferredUpdates.AddRange(previousDeferred);
                    if (previouslyIgnored) _settings.IgnoredUpdateIds.Add(package.Id);
                    _settings.Save();
                    if (_cachedPackages != null) RenderWingetPackages(_cachedPackages);
                });
        }
    }
}
