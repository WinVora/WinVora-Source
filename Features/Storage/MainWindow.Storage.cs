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

        private DateTime _storageScannedUtc;

        // Beim Zurückkehren steht die letzte Messung sofort da. Neu gemessen wird erst, wenn sie alt ist.
        private async Task ShowStorageAsync()
        {
            if (DateTime.UtcNow - _storageScannedUtc < TimeSpan.FromMinutes(5))
            {
                UpdateStorageSubtitle();
                return;
            }
            await LoadStorage();
            ScheduleDashboardRefresh();
        }

        private void UpdateStorageSubtitle()
        {
            if (_currentPageKey == "Storage")
                PageSubtitle.Text = Localization.F("Storage.LastCleaned", FormatLastCleanup(_settings.LastCleanupUtc));
        }

        private async void StorageRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadStorage();
            ScheduleDashboardRefresh();
        }

        private void StorageSelectAll_Click(object sender, RoutedEventArgs e)
        {
            var safe = _storageRows.Where(row => IsSafeSelection(row.Category)).ToList();
            if (safe.Count == 0) return;
            bool select = !safe.All(row => row.Toggle.IsChecked == true);
            foreach (var row in select ? safe : _storageRows) row.Toggle.IsChecked = select;
            UpdateStorageSelectionSummary();
        }

        // Nur, was ohne Nachdenken weg kann. Den Rest wählt man bewusst einzeln aus.
        private static bool IsSafeSelection(StorageCategory category) => !category.NeedsCare && !category.IsReset;

        private void UpdateStorageSelectionSummary()
        {
            var selected = _storageRows.Where(row => row.Toggle.IsChecked == true).Select(row => row.Category).ToList();
            long bytes = selected.Sum(category => category.SizeBytes);
            bool en = Localization.CurrentLanguage == "en";
            var safe = _storageRows.Where(row => IsSafeSelection(row.Category)).ToList();
            StorageSelectAllButton.IsEnabled = safe.Count > 0;
            StorageSelectAllButton.Content = Localization.T(safe.Count > 0 && safe.All(row => row.Toggle.IsChecked == true)
                ? "Common.DeselectAll"
                : "Storage.SelectSafe");
            StorageDeleteSelectedButton.Content = StorageUiBuilder.DeleteSelectionText(selected.Count, bytes, en);
            StorageDeleteSelectedButton.IsEnabled = selected.Count > 0 && !_isLoadingStorage && !_isDeletingStorage;
        }

        // Wandelt den gespeicherten Zeitpunkt der letzten Bereinigung in eine
        // freundliche, relative Anzeige um (z.B. "vor 3 Tagen", "gerade eben").
        private static string FormatLastCleanup(DateTime? lastCleanupUtc)
        {

            if (lastCleanupUtc == null) return Localization.T("Storage.Never");

            var diff = DateTime.UtcNow - lastCleanupUtc.Value;

            if (diff.TotalMinutes < 1) return Localization.T("Storage.JustNow");
            static string Ago(string unit, double value) =>
                Localization.F($"Storage.{unit}{((int)value == 1 ? "" : "s")}Ago", (int)value);
            if (diff.TotalMinutes < 60) return Ago("Minute", diff.TotalMinutes);
            if (diff.TotalHours < 24) return Ago("Hour", diff.TotalHours);
            if (diff.TotalDays < 30) return Ago("Day", diff.TotalDays);

            return lastCleanupUtc.Value.ToLocalTime().ToString("d", System.Globalization.CultureInfo.GetCultureInfo(Localization.CultureName));
        }

        // Liefert die gemessenen Größen oder null, wenn nicht gemessen wurde.
        private async Task<IReadOnlyDictionary<string, long>?> LoadStorage()
        {
            if (_isLoadingStorage || _isDeletingStorage) return null;
            if (!_storageOperations.TryBeginScan()) return null;
            SetGlobalStatus(Localization.T("Storage.AnalyzingStorage"));
            StoragePanel.Children.Clear();
            StoragePanel.Children.Add(LoadingStateUiBuilder.Create(RootGrid.Resources, 4, FullMotion));
            _storageRows.Clear();
            _storageScannedUtc = default;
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
                return null;
            }
            catch (Exception ex)
            {
                Logger.LogError("LoadStorage", ex);
                StoragePanel.Children.Clear();
                StoragePanel.Children.Add(MakeEmptyState("\uEA39", Localization.T("Storage.LoadFailed"),
                    ex.Message, Localization.T("Common.Refresh"), LoadStorage));
                return null;
            }
            finally
            {
                _storageOperations.CompleteScan();
                UpdatesLoadingRing.IsActive = false;
                UpdatesLoadingRing.Visibility = Visibility.Collapsed;
                StorageRefreshButton.IsEnabled = true;
                SetGlobalStatus(null);
            }

            _storageScannedUtc = DateTime.UtcNow;
            UpdateStorageSubtitle();
            StoragePanel.Children.Clear();

            long safeBytes = categories.Where(IsSafeSelection).Sum(category => category.SizeBytes);
            var summary = new StackPanel { Spacing = 2 };
            summary.Children.Add(CreateMutedText(Localization.T("Storage.PotentialStorageGain")));
            summary.Children.Add(new TextBlock
            {
                Text = StorageService.FormatBytes(safeBytes),
                FontSize = 28,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
            });
            StoragePanel.Children.Add(CommonUiBuilder.CreateCard(summary, RootGrid.Resources));

            bool IsEmpty(StorageCategory category) => !category.IsReset && category.SizeBytes == 0;
            AddStorageGroup("Storage.GroupSafe", categories.Where(category => IsSafeSelection(category) && !IsEmpty(category)));
            AddStorageGroup("Storage.GroupCare", categories.Where(category => category.NeedsCare && !IsEmpty(category)));
            AddStorageGroup("Storage.GroupReset", categories.Where(category => category.IsReset));
            var empty = categories.Where(IsEmpty).Select(category => category.Name).ToList();
            if (empty.Count > 0)
                StoragePanel.Children.Add(CreateMutedText(Localization.F("Storage.AlreadyEmpty", string.Join(", ", empty))));
            UpdateStorageSelectionSummary();
            return categories.ToDictionary(category => category.Key, category => category.SizeBytes);
        }
    }
}
