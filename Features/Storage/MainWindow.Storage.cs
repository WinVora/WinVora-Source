using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using ToolkitControls = CommunityToolkit.WinUI.Controls;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        // ================= STORAGE =================

        private async void Cleaner_Click(object sender, RoutedEventArgs e)
        {
            if (!TrySetPage("Storage")) return;
            await LoadStorage();
            ScheduleDashboardRefresh();
        }

        private async void StorageRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadStorage();
            ScheduleDashboardRefresh();
        }

        private void StorageSelectAll_Click(object sender, RoutedEventArgs e)
        {
            if (_storageRows.Count == 0) return;

            bool allSelected = _storageRows.All(r => r.Toggle.IsChecked == true);
            bool newState = !allSelected;

            foreach (var row in _storageRows)
                row.Toggle.IsChecked = newState;

            UpdateStorageSelectionSummary();
        }

        private void UpdateStorageSelectionSummary()
        {
            var selected = _storageRows.Where(row => row.Toggle.IsChecked == true).Select(row => row.Category).ToList();
            long bytes = selected.Sum(category => category.SizeBytes);
            bool en = Localization.CurrentLanguage == "en";
            StorageSelectAllButton.Content = selected.Count == _storageRows.Count && selected.Count > 0
                ? Localization.T("Common.DeselectAll")
                : Localization.T("Common.SelectAll");
            StorageDeleteSelectedButton.Content = StorageUiBuilder.DeleteSelectionText(selected.Count, bytes, en);
            StorageDeleteSelectedButton.IsEnabled = selected.Count > 0 && !_isLoadingStorage && !_isDeletingStorage;
        }

        // Wandelt den gespeicherten Zeitpunkt der letzten Bereinigung in eine
        // freundliche, relative Anzeige um (z.B. "vor 3 Tagen", "gerade eben").
        private static string FormatLastCleanup(DateTime? lastCleanupUtc)
        {
            bool en = Localization.CurrentLanguage == "en";

            if (lastCleanupUtc == null) return en ? "never" : "noch nie";

            var diff = DateTime.UtcNow - lastCleanupUtc.Value;

            if (diff.TotalMinutes < 1) return en ? "just now" : "gerade eben";
            if (diff.TotalMinutes < 60) return en ? $"{(int)diff.TotalMinutes} minute(s) ago" : $"vor {(int)diff.TotalMinutes} Minute(n)";
            if (diff.TotalHours < 24) return en ? $"{(int)diff.TotalHours} hour(s) ago" : $"vor {(int)diff.TotalHours} Stunde(n)";
            if (diff.TotalDays < 30) return en ? $"{(int)diff.TotalDays} day(s) ago" : $"vor {(int)diff.TotalDays} Tag(en)";

            return lastCleanupUtc.Value.ToLocalTime().ToString("dd.MM.yyyy");
        }

        private async Task LoadStorage()
        {
            if (_isLoadingStorage || _isDeletingStorage) return;
            if (!_storageOperations.TryBeginScan()) return;
            SetGlobalStatus(Localization.CurrentLanguage == "en" ? "Analyzing storage..." : "Speicher wird analysiert...");
            StoragePanel.Children.Clear();
            StoragePanel.Children.Add(LoadingStateUiBuilder.Create(RootGrid.Resources, 4, FullMotion));
            _storageRows.Clear();
            _viewState.RetainStorage(StorageService.GetCategoryDefinitions().Select(category => category.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase));

            StorageRefreshButton.IsEnabled = false;
            StorageDeleteSelectedButton.IsEnabled = false;

            UpdatesLoadingRing.Visibility = Visibility.Visible;
            UpdatesLoadingRing.IsActive = true;

            List<StorageCategory> categories;

            try
            {
                categories = await StorageService.GetCategoriesWithSizesAsync(_storageOperations.Token);
            }
            catch (OperationCanceledException)
            {
                StoragePanel.Children.Clear();
                return;
            }
            catch (Exception ex)
            {
                Logger.LogError("LoadStorage", ex);
                StoragePanel.Children.Clear();
                StoragePanel.Children.Add(MakeEmptyState("\uEA39", Localization.T("Storage.LoadFailed"),
                    ex.Message, Localization.T("Common.Refresh"), LoadStorage));
                return;
            }
            finally
            {
                _storageOperations.CompleteScan();
                UpdatesLoadingRing.IsActive = false;
                UpdatesLoadingRing.Visibility = Visibility.Collapsed;
                StorageRefreshButton.IsEnabled = true;
                StorageDeleteSelectedButton.IsEnabled = true;
                SetGlobalStatus(null);
            }

            var byKey = categories.ToDictionary(c => c.Key);

            // Gruppiert die Kategorien thematisch, damit nicht 20 einzelne
            // Karten untereinander stehen, sondern ausklappbare Abschnitte
            // (gleiches Prinzip wie bei den Systeminfo-Kategorien).
            var groups = new (string Glyph, string Title, string[] Keys)[]
            {
                ("\uE823", Localization.T("Storage.TempFiles"), new[] { "user_temp", "windows_temp", "prefetch", "inet_cache" }),
                ("\uE74D", Localization.T("Storage.RecycleDownloads"), new[] { "recycle_bin", "update_cache", "delivery_optimization", "upgrade_logs", "old_install_files" }),
                ("\uE950", Localization.T("Storage.SystemCaches"), new[] { "dx_shader_cache", "thumbnail_cache", "store_cache", "dns_cache" }),
                ("\uE7BA", Localization.T("Storage.ErrorLogs"), new[] { "wer", "minidump", "crash_dumps", "logs", "setup_logs", "defender_temp" }),
                ("\uE774", Localization.T("Storage.Browser"), new[] { "browser_cache" }),
            };

            // Nur zählen, was unten auch angezeigt und bereinigt werden kann. Der
            // Downloads-Ordner hat keinen eigenen Eintrag und zählt deshalb nicht mit.
            long totalBytes = groups.SelectMany(group => group.Keys)
                .Where(byKey.ContainsKey)
                .Sum(key => byKey[key].SizeBytes);
            StoragePanel.Children.Clear();
            PageSubtitle.Text = Localization.CurrentLanguage == "en"
                ? $"Last cleaned: {FormatLastCleanup(_settings.LastCleanupUtc)}"
                : $"Zuletzt bereinigt: {FormatLastCleanup(_settings.LastCleanupUtc)}";
            StorageSelectAllButton.Content = Localization.T("Common.SelectAll");

            StoragePanel.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(UiMetrics.CardRadius),
                Padding = new Thickness(22),
                Background = (SolidColorBrush)RootGrid.Resources["AppAccentOverlay10"],
                Child = new StackPanel
                {
                    Spacing = 5,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = Localization.CurrentLanguage == "en" ? "Potential storage gain" : "Möglicher Speichergewinn",
                            Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"]
                        },
                        new TextBlock
                        {
                            Text = StorageService.FormatBytes(totalBytes),
                            FontSize = 28,
                            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                            Foreground = (SolidColorBrush)RootGrid.Resources["AppAccentBrushLight"]
                        }
                    }
                }
            });

            StoragePanel.Children.Add(GetDiskUsageSection());
            StoragePanel.Children.Add(GetDuplicatesSection());

            foreach (var group in groups)
            {
                var groupCategories = group.Keys.Where(byKey.ContainsKey).Select(k => byKey[k]).ToList();
                if (groupCategories.Count == 0) continue;

                long groupBytes = groupCategories.Sum(c => c.SizeBytes);

                var expander = new Expander
                {
                    Header = CommonUiBuilder.CreateSectionHeader(group.Glyph, group.Title, RootGrid.Resources,
                        StorageService.FormatBytes(groupBytes))
                }.Named($"{group.Title}, {StorageService.FormatBytes(groupBytes)}");

                var groupPanel = ListGroup.Create();

                foreach (var category in groupCategories)
                {
                    groupPanel.Children.Add(MakeStorageCard(category));
                }

                expander.Content = groupPanel;
                StoragePanel.Children.Add(expander);
            }
            UpdateStorageSelectionSummary();
        }
    }
}
