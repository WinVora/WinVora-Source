using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ToolkitControls = CommunityToolkit.WinUI.Controls;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        // ================= APPS / WINGET =================

        private async void Updates_Click(object sender, RoutedEventArgs e)
        {
            if (!TrySetPage("Updates")) return;
            // Auf der Winget-Seite selbst soll immer der echte, aktuelle Stand
            // geholt werden - hier macht Caching keinen Sinn.
            await LoadWinget(forceRefresh: true);
        }

        private void WingetSelectAll_Click(object sender, RoutedEventArgs e)
        {
            var visibleRows = _wingetRows.Where(r => r.Card.Visibility == Visibility.Visible).ToList();
            if (visibleRows.Count == 0) return;

            _wingetSelectAllState = !_wingetSelectAllState;
            bool newState = _wingetSelectAllState;

            _isBulkUpdatingWingetSelection = true;
            try
            {
                foreach (var row in visibleRows)
                    row.Toggle.IsChecked = newState;
            }
            finally
            {
                _isBulkUpdatingWingetSelection = false;
            }

            UpdateWingetSelectAllAppearance();
            UpdateWingetSelectionButton();
        }

        private void UpdateWingetSelectAllAppearance()
        {
            bool allSelected = _wingetSelectAllState;
            WingetSelectAllText.Text = Localization.T(allSelected ? "Common.DeselectAll" : "Common.SelectAll");
            WingetSelectAllIcon.Visibility = allSelected ? Visibility.Visible : Visibility.Collapsed;
            WingetSelectAllIndicator.Background = allSelected
                ? (SolidColorBrush)RootGrid.Resources["AppAccentBrush"]
                : (SolidColorBrush)RootGrid.Resources["AppSelectionEmptyBrush"];
        }

        private void UpdateWingetSelectionButton()
        {
            if (_isBulkUpdatingWingetSelection) return;
            int count = _wingetRows.Count(row => row.Toggle.IsChecked == true);
            var visibleSelection = SelectionSummary.From(_wingetRows
                .Where(row => row.Card.Visibility == Visibility.Visible)
                .Select(row => row.Toggle.IsChecked == true));
            int visibleCount = visibleSelection.Total;
            int visibleSelected = visibleSelection.Selected;
            _wingetSelectAllState = visibleSelection.All;
            UpdateWingetSelectAllAppearance();
            WingetSelectAllIndicator.Opacity = 1;
            WingetSelectAllIcon.Text = visibleSelection.Partial ? "−" : "✓";
            WingetSelectAllIcon.Visibility = visibleSelected > 0 ? Visibility.Visible : Visibility.Collapsed;
            StartUpdateButton.Content = count == 1
                ? Localization.T("Updates.Install1Update")
                : Localization.F(count == 1 ? "Updates.InstallOneUpdate" : "Updates.InstallUpdates", count);
            StartUpdateButton.IsEnabled = count > 0 && !_isLoadingWinget && !_isUpdatingWinget;
        }

        private async void WingetSearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            _wingetSearchDebounce?.Cancel();
            var debounce = _wingetSearchDebounce = new CancellationTokenSource();
            try { await Task.Delay(160, debounce.Token); }
            catch (OperationCanceledException) { return; }
            if (debounce != _wingetSearchDebounce) return;

            var query = WingetSearchBox.Text?.Trim() ?? "";
            WingetClearSearchButton.Visibility = string.IsNullOrEmpty(query) ? Visibility.Collapsed : Visibility.Visible;

            foreach (var row in _wingetRows)
            {
                row.Card.Visibility = string.IsNullOrEmpty(query) ||
                    row.Package.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    row.Package.Id.Contains(query, StringComparison.OrdinalIgnoreCase)
                        ? Visibility.Visible
                        : Visibility.Collapsed;
            }

            var visibleCount = _wingetRows.Count(r => r.Card.Visibility == Visibility.Visible);
            if (_wingetNoResultsText != null)
                _wingetNoResultsText.Visibility = visibleCount == 0 && !string.IsNullOrEmpty(query)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                ListGroup.Refresh(ContentArea);
            PageSubtitle.Text = string.IsNullOrEmpty(query)
                ? (_wingetRows.Count == 1
                    ? Localization.T("Updates.1AppHasUpdate")
                    : Localization.F("Updates.AppsHaveUpdates", _wingetRows.Count))
                : Localization.F("Updates.ShowingOfUpdates", visibleCount, _wingetRows.Count);
        }

        private async void Refresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadWinget(forceRefresh: true);
        }

        private async Task LoadWinget(bool forceRefresh = false)
        {
            if (_isLoadingWinget || _isUpdatingWinget) return;
            var loadCancellationToken = _startupCancellation.Token;
            // BUGFIX (Teil 2): Wenn schon ein Ergebnis vorliegt und kein
            // erzwungener Refresh angefordert wurde, einfach das gecachte
            // Ergebnis erneut anzeigen statt "winget upgrade" neu zu starten.
            if (!forceRefresh && _cachedPackages != null)
            {
                RenderWingetPackages(_cachedPackages);
                return;
            }

            if (!_updateOperations.TryBeginDiscovery()) return;
            SetGlobalStatus(Localization.T("Updates.CheckingProgramUpdates"));
            ContentArea.Children.Clear();
            ContentArea.Children.Add(new TextBlock
            {
                Text = Localization.T("Updates.CheckingAvailableUpdates"),
                Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"],
                Margin = new Thickness(4, 16, 0, 8)
            });
            _wingetRows.Clear();
            WingetSearchBox.Text = "";
            _wingetColumns = null; // bei jedem Aufruf zurücksetzen

            RefreshButton.IsEnabled = false;
            StartUpdateButton.IsEnabled = false;

            UpdatesLoadingRing.Visibility = Visibility.Visible;
            UpdatesLoadingRing.IsActive = true;

            List<WingetPackage> packages = new();
            bool hadError = false;
            bool wingetNotFound = false;
            string? errorMessage = null;

            try
            {
                var discovery = await WingetDiscoveryService.GetUpgradesAsync(loadCancellationToken);
                packages = discovery.Packages;
                _incomparablePackages = discovery.IncomparablePackages;
                _wingetColumns = discovery.Columns;
            }
            catch (System.ComponentModel.Win32Exception winEx) when (winEx.NativeErrorCode == 2)
            {
                // NativeErrorCode 2 = ERROR_FILE_NOT_FOUND -> winget.exe wurde nicht gefunden
                hadError = true;
                wingetNotFound = true;
                Logger.Log("winget wurde nicht gefunden (ERROR_FILE_NOT_FOUND).");
            }
            catch (TimeoutException ex)
            {
                hadError = true;
                errorMessage = Localization.T("Updates.WinGetDidNotRespondWithin");
                Logger.LogError("WinGet-Abfrage (Timeout)", ex);
            }
            catch (Exception ex)
            {
                hadError = true;
                errorMessage = ex.Message;
                Logger.LogError("LoadWinget", ex);
            }
            finally
            {
                _updateOperations.CompleteDiscovery();
                UpdatesLoadingRing.IsActive = false;
                UpdatesLoadingRing.Visibility = Visibility.Collapsed;
                RefreshButton.IsEnabled = true;
                StartUpdateButton.IsEnabled = true;
                SetGlobalStatus(null);
            }

            if (hadError)
            {

                if (wingetNotFound)
                {
                    PageSubtitle.Text = Localization.T("Updates.WingetWasNotFound");
                    HealthUpdatesText.Text = "N/A";

                    ContentArea.Children.Add(new TextBlock
                    {
                        Text = Localization.T("Updates.WingetIsNotInstalledOr"),
                        Foreground = (SolidColorBrush)RootGrid.Resources["AppErrorBrush"],
                        TextWrapping = TextWrapping.Wrap
                    });
                }
                else
                {
                    var technicalDetails = new Expander
                    {
                        Header = Localization.T("Updates.TechnicalDetails"),
                        IsExpanded = false,
                        Content = new StackPanel
                        {
                            Spacing = 8,
                            Children =
                            {
                                new TextBlock
                                {
                                    Text = errorMessage ?? Localization.T("Updates.NoAdditionalDetails"),
                                    TextWrapping = TextWrapping.Wrap,
                                    Foreground = (SolidColorBrush)RootGrid.Resources["AppFaintForegroundBrush"]
                                },
                                new Button
                                {
                                    Content = Localization.T("Updates.CopyDetails"),
                                    HorizontalAlignment = HorizontalAlignment.Left
                                }
                            }
                        }
                    };
                    if (technicalDetails.Content is StackPanel technicalPanel && technicalPanel.Children[1] is Button copyDetailsButton)
                    {
                        copyDetailsButton.Click += (_, __) =>
                        {
                            var package = new Windows.ApplicationModel.DataTransfer.DataPackage();
                            package.SetText(errorMessage ?? "");
                            Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(package);
                            ShowInfo(Localization.T("Common.TechnicalDetailsCopied"), InfoBarSeverity.Success);
                        };
                    }
                    ContentArea.Children.Add(MakeEmptyState(
                        "\uE783",
                        Localization.T("Updates.UpdatesCouldNotBeChecked"),
                        Localization.T("Updates.CheckYourInternetConnectionAnd"),
                        Localization.T("Updates.TryAgain"),
                        async () => await LoadWinget(forceRefresh: true)));
                    ContentArea.Children.Add(technicalDetails);
                }

                if (_cachedPackages == null) HealthUpdatesText.Text = "N/A";
                UpdateDashboardStatusSummary();

                // Fehlermeldung wurde bereits oben in ContentArea angezeigt.
                // Kein Caching eines Fehlerzustands, damit beim nächsten
                // Aufruf automatisch erneut versucht wird.
                return;
            }

            _cachedPackages = packages;
            RenderWingetPackages(packages);
        }

        private async Task LoadWingetAtStartupInBackgroundAsync()
        {
            if (_cachedPackages != null || _isLoadingWinget || _isUpdatingWinget) return;
            if (!_updateOperations.TryBeginDiscovery()) return;
            bool retryOnPage = false;
            try
            {
                var discovery = await StartupPerformanceTracker.MeasureAsync(
                    "Programm-Updates (Hintergrund)",
                    () => WingetDiscoveryService.GetUpgradesAsync(_startupCancellation.Token));
                if (_startupCancellation.IsCancellationRequested) return;
                ApplyDiscoveredUpdates(discovery);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Logger.LogError("Programm-Updates im Hintergrund prüfen", ex);
                retryOnPage = _currentPageKey == "Updates";
                HealthUpdatesText.Text = "N/A";
            }
            finally { _updateOperations.CompleteDiscovery(); }

            if (retryOnPage)
                await LoadWinget(forceRefresh: true);
            else if (_cachedPackages == null && !_startupCancellation.IsCancellationRequested)
                UpdateDashboardStatusSummary();
        }

        private void ApplyDiscoveredUpdates(WingetDiscoveryResult discovery)
        {
            _cachedPackages = discovery.Packages;
            _incomparablePackages = discovery.IncomparablePackages;
            _wingetColumns = discovery.Columns;

            int visibleCount = GetVisibleUpdateCount() ?? 0;
            HealthUpdatesText.Text = visibleCount == 0 ? Localization.T("Common.None") : visibleCount.ToString();
            UpdateDashboardStatusSummary();
            if (_currentPageKey == "Updates") RenderWingetPackages(_cachedPackages);
        }

        // Anzahl der angebotenen Updates ohne zurückgestellte, ignorierte und wirkungslose.
        // null bedeutet: Es liegt noch kein erfolgreiches Prüfergebnis vor.
        private int? GetVisibleUpdateCount()
        {
            if (_cachedPackages == null) return null;
            DateTime now = DateTime.UtcNow;
            var hiddenIds = _settings.DeferredUpdates
                .Where(entry => !entry.HiddenUntilUtc.HasValue || entry.HiddenUntilUtc > now)
                .Select(entry => entry.PackageId)
                .Concat(_settings.IgnoredUpdateIds)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            return _cachedPackages.Count(package => !hiddenIds.Contains(package.Id) &&
                IneffectiveUpdates.Find(_settings.IneffectiveUpdates, package) == null);
        }

    }
}
