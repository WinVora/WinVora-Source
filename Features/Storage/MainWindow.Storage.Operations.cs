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

            var results = new List<string>();
            bool anySuccess = false;
            // Nicht aus den Anzeigetexten ableiten: Der Bereich "Windows Error
            // Reporting" enthält selbst das Wort "Error".
            bool anyFailure = false;
            int step = 0;

            foreach (var category in normalCategories)
            {
                step++;
                StorageProgressText.Text = Localization.F("Storage.Deleting", category.Name, step, StorageProgressBar.Maximum);

                var (success, message) = await StorageService.DeleteCategoryAsync(
                    category,
                    _storageOperations.Token);
                results.Add(success ? $"{category.Name}: OK" : $"{category.Name}: {Localization.T("Storage.Error")}");
                Logger.Log($"Storage-Sammel-Löschung '{category.Name}': {(success ? "OK" : "Fehler")} - {message}");
                if (success) anySuccess = true;
                else anyFailure = true;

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
                    results.Add(adminSuccess ? $"{category.Name}: OK" : $"{category.Name}: {Localization.T("Storage.Error")}");
                    Logger.Log($"Storage-Sammel-Löschung (elevated) '{category.Name}': {(adminSuccess ? "OK" : $"Fehler (ExitCode {exitCode})")}");
                }

                if (adminSuccess) anySuccess = true;
                else anyFailure = true;
                StorageProgressBar.Value = step;
            }

            StorageProgressText.Text = Localization.T("Storage.CleanupComplete") + string.Join(", ", results);

            if (anySuccess)
            {
                _settings.LastCleanupUtc = DateTime.UtcNow;
                _settings.Save();

                long totalFreedBytes = selected.Sum(c => c.SizeBytes);
                try
                {
                    var afterCleanup = await StorageService.GetCategoriesWithSizesAsync(_storageOperations.Token);
                    var afterByKey = afterCleanup.ToDictionary(category => category.Key, StringComparer.OrdinalIgnoreCase);
                    totalFreedBytes = selected.Sum(category =>
                        Math.Max(0, category.SizeBytes - (afterByKey.TryGetValue(category.Key, out var after) ? after.SizeBytes : 0)));
                }
                catch (Exception ex)
                {
                    Logger.LogError("Tatsächlich freigegebenen Speicher nachmessen", ex);
                }
                var freedDisplay = StorageService.FormatBytes(totalFreedBytes);
                LogActivity("\uE74D",
                    Localization.Both("Storage.CleanedArea", selected.Count, freedDisplay),
                    anyFailure ? "Failed" : "Successful",
                    WeeklyReportBuilder.CleanupCategory, totalFreedBytes);
            }
            else
            {
                LogActivity("\uEA39",
                    Localization.Both("Storage.CleanupFailed"),
                    "Failed");
            }

            await Task.Delay(2500);
            StorageProgressPanel.Visibility = Visibility.Collapsed;

            _storageOperations.CompleteDelete();
            await LoadStorage();
        }
    }
}
