using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace WinVora
{
    public sealed partial class MainWindow
    {

        private static Task<int> RunElevatedStorageDeleteAsync(List<StorageCategory> categories) =>
            ElevatedActionService.RunStorageDeleteElevatedAsync(categories.Select(category => category.Key));

        private async void StorageDeleteSelected_Click(object sender, RoutedEventArgs e)
        {
            if (_isDeletingStorage || _isLoadingStorage) return;

            try
            {
                await StorageDeleteSelectedCoreAsync();
            }
            catch (OperationCanceledException)
            {
                ShowInfo(Localization.T("Storage.CleanupWasCancelled"),
                    InfoBarSeverity.Warning);
            }
            catch (Exception ex)
            {
                Logger.LogError("Speicherbereinigung", ex);
                ShowInfo(Localization.T("Storage.CleanupEndedUnexpectedlyWinVoraHas"),
                    InfoBarSeverity.Error);
            }
            finally
            {
                _storageOperations.CompleteDelete();
                try
                {
                    StorageRefreshButton.IsEnabled = true;
                    StorageProgressBar.IsIndeterminate = false;
                    UpdateStorageSelectionSummary();
                }
                catch (Exception ex)
                {
                    Logger.LogErrorOnce("Storage-Oberfläche zurücksetzen", ex);
                }
            }
        }

        private async Task StorageDeleteSelectedCoreAsync()
        {
            if (_isDeletingStorage || _isLoadingStorage) return;
            var selected = _storageRows.Where(r => _viewState.IsStorageSelected(r.Category.Key)).Select(r => r.Category).ToList();

            if (selected.Count == 0)
            {
                StorageProgressPanel.Visibility = Visibility.Visible;
                StorageProgressText.Text = Localization.T("Storage.NoCategoriesSelected");
                StorageProgressBar.Value = 0;
                return;
            }
            bool confirmed = await ConfirmAsync(
                Localization.T("Storage.DeleteSelectedCategories"),
                Localization.F("Storage.CategoryCategoriesWillBeCleaned", selected.Count, string.Join(", ", selected.Select(c => c.Name))) +
                GetProtectedCleanupWarning(selected) +
                GetRunningProcessWarning(selected),
                respectDeleteConfirmationSetting: !RequiresProtectedCleanupConfirmation(selected));

            if (!confirmed) return;
            if (!_storageOperations.TryBeginDelete()) return;

            StorageRefreshButton.IsEnabled = false;
            StorageDeleteSelectedButton.IsEnabled = false;

            StorageProgressPanel.Visibility = Visibility.Visible;

            var normalCategories = selected.Where(c => !c.RequiresAdmin).ToList();
            var adminCategories = selected.Where(c => c.RequiresAdmin).ToList();

            StorageProgressBar.Maximum = normalCategories.Count + (adminCategories.Count > 0 ? 1 : 0);
            StorageProgressBar.Value = 0;

            var failed = new List<string>();
            int step = 0;

            foreach (var category in normalCategories)
            {
                step++;
                StorageProgressText.Text = Localization.F("Storage.Deleting", category.Name, step, StorageProgressBar.Maximum);

                var (success, message) = await StorageService.DeleteCategoryAsync(
                    category,
                    _storageOperations.Token);
                if (!success) failed.Add(category.Name);
                Logger.Log($"Storage-Sammel-Löschung '{category.Name}': {(success ? "OK" : "Fehler")} - {message}");
                StorageProgressBar.Value = step;
            }

            if (adminCategories.Count > 0)
            {
                step++;
                StorageProgressText.Text = Localization.F("Storage.DeletingAdministratorCategoryCategoriesApproval", adminCategories.Count);

                var exitCode = await RunElevatedStorageDeleteAsync(adminCategories);
                bool adminSuccess = exitCode == 0;

                foreach (var category in adminCategories)
                {
                    if (!adminSuccess) failed.Add(category.Name);
                    Logger.Log($"Storage-Sammel-Löschung (elevated) '{category.Name}': {(adminSuccess ? "OK" : $"Fehler (ExitCode {exitCode})")}");
                }

                StorageProgressBar.Value = step;
            }

            StorageProgressPanel.Visibility = Visibility.Collapsed;
            _storageOperations.CompleteDelete();
            if (failed.Count == selected.Count)
            {
                LogActivity("\uEA39", Localization.Both("Storage.CleanupFailed"), "Failed");
                ShowInfo(Localization.T("Storage.CleanupFailed"), InfoBarSeverity.Error);
                await LoadStorage();
                return;
            }

            _settings.LastCleanupUtc = DateTime.UtcNow;
            _settings.Save();
            // Die neue Messung für die Seite sagt zugleich, wie viel wirklich frei wurde.
            var before = selected.ToDictionary(category => category.Key, category => category.SizeBytes);
            var after = await LoadStorage();
            long freed = before.Sum(entry => Math.Max(0, entry.Value - (after?.GetValueOrDefault(entry.Key) ?? 0)));
            string freedText = StorageService.FormatBytes(freed);
            LogActivity("\uE74D",
                Localization.Both(selected.Count == 1 ? "Storage.CleanedOneArea" : "Storage.CleanedArea", selected.Count, freedText),
                failed.Count > 0 ? "Failed" : "Successful",
                WeeklyReportBuilder.CleanupCategory, freed);
            ScheduleDashboardRefresh();
            if (failed.Count > 0)
                ShowInfo(Localization.F("Storage.CleanupPartly", freedText, string.Join(", ", failed)), InfoBarSeverity.Warning);
            else ShowInfo(Localization.F("Storage.CleanupDone", freedText), InfoBarSeverity.Success);
        }
    }
}
