using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace WinVora
{
    // „PC pflegen“: erst nachsehen, dann zeigen, was möglich ist, und nur das
    // Angehakte erledigen. Alles Einzelne gibt es weiterhin auf seiner Seite.
    public sealed partial class MainWindow
    {
        private sealed record CareFindings(
            long CleanupBytes,
            StorageCategory ShaderCache,
            StorageCategory RecycleBin,
            IReadOnlyList<AutostartEntry> BrokenStartup,
            int? Updates);

        private bool _careRunning;

        private void DashCare_Click(object sender, RoutedEventArgs e) =>
            _ = ObserveBackgroundTaskAsync(ShowCareAsync(), "PC pflegen");

        private async Task ShowCareAsync()
        {
            if (_careRunning) return;
            if (_updateOperations.IsBusy || _storageOperations.IsBusy || _uninstallOperations.IsBusy)
            {
                ShowInfo(Localization.T("Care.Busy"), InfoBarSeverity.Informational);
                return;
            }
            _careRunning = true;
            DashCareButton.IsEnabled = false;
            try
            {
                SetGlobalStatus(Localization.T("Care.Checking"));
                CareFindings findings;
                try { findings = await CollectCareFindingsAsync(_startupCancellation.Token); }
                finally { SetGlobalStatus(null); }

                if (await AskCareAsync(findings) is not { } choice) return;
                await RunCareAsync(findings, choice.Cleanup, choice.RecycleBin, choice.Startup);
                if (choice.Updates) await UpdateAllProgramsAsync();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Logger.LogError("PC pflegen", ex);
                ShowInfo(Localization.T("Care.Failed"), InfoBarSeverity.Error);
            }
            finally
            {
                _careRunning = false;
                DashCareButton.IsEnabled = true;
            }
        }

        private async Task<CareFindings> CollectCareFindingsAsync(CancellationToken token)
        {
            var temp = Task.Run(() => OldTempFileCleaner.Clean(Path.GetTempPath(), DateTime.UtcNow, token, measureOnly: true), token);
            var storage = StorageService.GetCategoriesWithSizesAsync(token, "dx_shader_cache", "recycle_bin");
            var startup = Task.Run(() => AutostartService.GetEntries()
                .Where(entry => !AutostartService.CommandTargetExists(entry.Command)).ToList(), token);
            Task<int?> updates = _cachedPackages == null
                ? CheckUpdatesForAutomationAsync(token)
                : Task.FromResult<int?>(GetVisibleUpdateCount());
            await Task.WhenAll(temp, storage, startup, updates);
            StorageCategory shaders = storage.Result.First(category => category.Key == "dx_shader_cache");
            return new CareFindings(temp.Result.FreedBytes + shaders.SizeBytes, shaders,
                storage.Result.First(category => category.Key == "recycle_bin"), startup.Result, updates.Result);
        }

        private async Task<(bool Cleanup, bool RecycleBin, bool Startup, bool Updates)?> AskCareAsync(CareFindings findings)
        {
            var content = new StackPanel { Spacing = UiMetrics.SpaceMd, MinWidth = 400 };
            var done = new List<string>();
            CheckBox? Offer(bool available, bool preselected, string titleKey, string title, string detail)
            {
                if (!available)
                {
                    done.Add(Localization.T(titleKey));
                    return null;
                }
                var texts = new StackPanel { Spacing = 1 };
                texts.Children.Add(new TextBlock { Text = title, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                texts.Children.Add(CreateMutedText(detail));
                var box = new CheckBox { Content = texts, IsChecked = preselected };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(box, title);
                content.Children.Add(box);
                return box;
            }

            const long worthwhile = 1024 * 1024;
            CheckBox? cleanup = Offer(findings.CleanupBytes >= worthwhile, true, "Care.NoCleanup",
                Localization.F("Care.Cleanup", StorageService.FormatBytes(findings.CleanupBytes)), Localization.T("Care.CleanupDetail"));
            CheckBox? startup = Offer(findings.BrokenStartup.Count > 0, true, "Care.NoStartup",
                Localization.F(findings.BrokenStartup.Count == 1 ? "Care.StartupOne" : "Care.Startup", findings.BrokenStartup.Count),
                Localization.F("Care.StartupDetail", string.Join(", ", findings.BrokenStartup.Select(entry => entry.Name))));
            CheckBox? updates = Offer(findings.Updates > 0, true, findings.Updates == null ? "Care.UpdatesUnknown" : "Care.NoUpdates",
                Localization.F(findings.Updates == 1 ? "Care.UpdatesOne" : "Care.Updates", findings.Updates ?? 0), Localization.T("Care.UpdatesDetail"));
            // Der Papierkorb kann Gebrauchtes enthalten und ist deshalb nie vorausgewählt.
            CheckBox? bin = Offer(findings.RecycleBin.SizeBytes > 0, false, "Care.NoRecycleBin",
                Localization.F("Care.RecycleBin", findings.RecycleBin.SizeDisplay), Localization.T("Care.RecycleBinDetail"));

            CheckBox[] offers = new[] { cleanup, startup, updates, bin }.OfType<CheckBox>().ToArray();
            if (offers.Length == 0) content.Children.Add(new TextBlock { Text = Localization.T("Care.NothingToDo"), TextWrapping = TextWrapping.Wrap });
            if (done.Count > 0) content.Children.Add(CreateMutedText(string.Join("\n", done.Select(text => "✓  " + text))));

            ContentDialog dialog = CommonUiBuilder.CreateConfirmation(RootGrid.XamlRoot, Localization.T("Care.Title"),
                new ScrollViewer { Content = content, MaxHeight = 430 },
                offers.Length == 0 ? null : Localization.T("Care.Start"),
                Localization.T(offers.Length == 0 ? "Common.Close" : "Common.Cancel"));
            // Das Angehakte ist schon die Auswahl, deshalb führt Enter sie aus.
            if (offers.Length > 0) dialog.DefaultButton = ContentDialogButton.Primary;
            void Update() => dialog.IsPrimaryButtonEnabled = offers.Any(box => box.IsChecked == true);
            foreach (CheckBox box in offers) box.Click += (_, __) => Update();
            Update();
            if (await dialog.ShowThemedAsync() != ContentDialogResult.Primary) return null;
            return (cleanup?.IsChecked == true, bin?.IsChecked == true, startup?.IsChecked == true, updates?.IsChecked == true);
        }

        private async Task RunCareAsync(CareFindings findings, bool cleanup, bool recycleBin, bool startup)
        {
            if (!cleanup && !recycleBin && !startup) return;
            CancellationToken token = _startupCancellation.Token;
            var german = new List<string>();
            var english = new List<string>();
            bool failed = false;
            long freed = 0;
            void Report(string key, params object?[] arguments)
            {
                LocalizedText text = Localization.Both(key, arguments);
                german.Add(text.De);
                english.Add(text.En);
            }

            if (cleanup || recycleBin)
            {
                if (!_storageOperations.TryBeginDelete())
                {
                    ShowInfo(Localization.T("Care.Busy"), InfoBarSeverity.Warning);
                    return;
                }
                SetGlobalStatus(Localization.T("Care.Running"));
                try
                {
                    if (cleanup)
                    {
                        var temp = await Task.Run(() => OldTempFileCleaner.Clean(Path.GetTempPath(), DateTime.UtcNow, token), token);
                        await StorageService.DeleteCategoryAsync(findings.ShaderCache, token);
                        // Was ein laufendes Programm noch benutzt, bleibt liegen. Deshalb nachmessen.
                        var left = await StorageService.GetCategoriesWithSizesAsync(token, "dx_shader_cache");
                        freed += temp.FreedBytes + Math.Max(0, findings.ShaderCache.SizeBytes - left[0].SizeBytes);
                    }
                    if (recycleBin)
                    {
                        var (emptied, message) = await StorageService.DeleteCategoryAsync(findings.RecycleBin, token);
                        if (emptied) freed += findings.RecycleBin.SizeBytes;
                        else
                        {
                            failed = true;
                            Logger.Log($"PC pflegen, Papierkorb: {message}");
                        }
                    }
                }
                finally
                {
                    _storageOperations.CompleteDelete();
                    SetGlobalStatus(null);
                }
                _settings.LastCleanupUtc = DateTime.UtcNow;
                _storageScannedUtc = default;
                Report("Care.DoneFreed", StorageService.FormatBytes(freed));
                if (failed) Report("Care.RecycleBinFailed");
            }

            if (startup)
            {
                int removed = findings.BrokenStartup.Count(RemoveStartupEntryWithUndo);
                if (removed > 0) Report(removed == 1 ? "Care.DoneStartupOne" : "Care.DoneStartup", removed);
                if (removed < findings.BrokenStartup.Count)
                {
                    failed = true;
                    Report("Care.StartupFailed");
                }
            }

            // Speichert die Einstellungen gleich mit.
            LogActivity("\uE90F", Localization.Both("Care.Activity", string.Join(", ", german), string.Join(", ", english)),
                failed ? "Failed" : "Successful",
                cleanup || recycleBin ? WeeklyReportBuilder.CleanupCategory : null,
                cleanup || recycleBin ? freed : null);
            ShowInfo(Localization.F("Care.Done", string.Join(", ", Localization.CurrentLanguage == "en" ? english : german)),
                failed ? InfoBarSeverity.Warning : InfoBarSeverity.Success);
            ScheduleDashboardRefresh();
            // Die offene Seite zeigt sonst noch den Stand von vorher.
            if (_currentPageKey is "Storage" or "Autostart" or "History" or "Undo") await _pages[_currentPageKey].Load();
        }

        private async Task UpdateAllProgramsAsync()
        {
            if (!TrySetPage("Updates")) return;
            await LoadWinget();
            foreach (var row in _wingetRows) row.Toggle.IsChecked = true;
            // Fragt vor dem Installieren selbst noch einmal nach.
            await RunUpdatesAsync();
        }
    }
}
