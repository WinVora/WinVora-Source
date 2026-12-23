using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private async Task LoadPcChangesAsync()
        {
            try
            {
                var result = await StartupPerformanceTracker.MeasureAsync(
                    "PC-Veränderungen",
                    () => PcChangesService.CaptureAndCompareAsync(_installedPrograms, _startupCancellation.Token,
                        _settings.WatchedFolders, _settings.StorageGrowthWarningBytes));
                _pcChangeSummary = result.Summary;
                _pcCurrentState = result.Current;
                _pcStateHistory = result.History;
                RenderPcChanges();
                if (result.Summary.StorageGrowth.Count > 0)
                {
                    ShowInfo(Localization.F("PcChanges.StorageHogDetectedGrewBy", result.Summary.StorageGrowth[0].Name, StorageService.FormatBytes(result.Summary.StorageGrowth[0].GrowthBytes)),
                        InfoBarSeverity.Warning);
                }
            }
            catch (OperationCanceledException)
            {
                // Erwarteter Abbruch beim Schließen; kein Fehler und daher kein Logeintrag.
            }
            catch (Exception ex)
            {
                Logger.LogError("PC-Veränderungen laden", ex);
                DashChangesText.Text = Localization.T("PcChanges.ChangesCouldNotBeChecked");
            }
        }

        private void RenderPcChanges()
        {
            bool en = Localization.CurrentLanguage == "en";
            ChangesSummaryPanel.Children.Clear();
            StorageGrowthPanel.Children.Clear();
            RenderWeeklyReport();
            var summary = _pcChangeSummary;
            if (summary == null || !summary.HasBaseline)
            {
                DashChangesText.Text = Localization.T("PcChanges.BaselineSavedForNextComparison");
                ChangesComparedAtText.Text = Localization.T("PcChanges.NextStartWillShowChanges");
                ChangesStatusBadge.Text = Localization.T("PcChanges.BaselineCreated");
                StorageGrowthBadge.Text = Localization.T("PcChanges.FromNextCheck");
                var baselineState = MakeEmptyState("\uE9D2", Localization.T("PcChanges.BaselineCreated"),
                    Localization.T("PcChanges.NoEarlierStateWasAvailable"));
                Grid.SetColumnSpan(baselineState, 3);
                ChangesSummaryPanel.Children.Add(baselineState);
                StorageGrowthPanel.Children.Add(MakeEmptyState("\uEDA2", Localization.T("PcChanges.NoComparisonYet"),
                    Localization.T("PcChanges.StorageGrowthWillBeVisible")));
                return;
            }

            DateTime previousLocal = summary.PreviousUtc.GetValueOrDefault().ToLocalTime();
            ChangesComparedAtText.Text = Localization.F("PcChanges.ComparedWith", previousLocal);
            var parts = new List<string>();
            if (summary.InstalledPrograms > 0) parts.Add(Localization.F("PcChanges.Installed", summary.InstalledPrograms));
            if (summary.RemovedPrograms > 0) parts.Add(Localization.F("PcChanges.Removed", summary.RemovedPrograms));
            if (summary.UpdatedPrograms > 0) parts.Add(Localization.F("PcChanges.Updated", summary.UpdatedPrograms));
            if (summary.AddedStartupEntries > 0) parts.Add(Localization.F("PcChanges.NewStartupItems", summary.AddedStartupEntries));
            if (summary.FreeSpaceDifferenceBytes < -100 * 1024 * 1024) parts.Add(Localization.F("PcChanges.LessFree", StorageService.FormatBytes(-summary.FreeSpaceDifferenceBytes)));
            DashChangesText.Text = parts.Count == 0 ? Localization.T("PcChanges.NoNotableChanges") : string.Join(" · ", parts);
            int totalChanges = summary.InstalledPrograms + summary.RemovedPrograms + summary.UpdatedPrograms +
                               summary.AddedStartupEntries + summary.RemovedStartupEntries;
            bool alreadySeen = _settings.LastSeenPcChangesUtc >= summary.CurrentUtc;
            ChangesStatusBadge.Text = totalChanges == 0
                ? Localization.T("PcChanges.NoChanges")
                : alreadySeen
                    ? Localization.T("PcChanges.Seen")
                    : Localization.F("PcChanges.Changes", totalChanges);
            if (alreadySeen && summary.HasChanges)
                DashChangesText.Text = Localization.T("PcChanges.ChangesReviewed");

            AddChangeMetric(Localization.T("Common.Installed"), summary.InstalledPrograms, "\uE710", 0, 0, "AppSuccessBrush");
            AddChangeMetric(Localization.T("PcChanges.RemovedLabel"), summary.RemovedPrograms, "\uE74D", 0, 1, "AppErrorBrush");
            AddChangeMetric(Localization.T("PcChanges.UpdatedLabel"), summary.UpdatedPrograms, "\uE895", 0, 2, "AppAccentBrushLight");
            AddChangeMetric(Localization.T("PcChanges.NewStartupItemsLabel"), summary.AddedStartupEntries, "\uE768", 1, 0, "AppWarningBrush");
            AddChangeMetric(Localization.T("PcChanges.RemovedStartupItems"), summary.RemovedStartupEntries, "\uE711", 1, 1, "AppNeutralStatusBrush");
            string storageDifference = summary.FreeSpaceDifferenceBytes switch
            {
                < 0 => $"−{StorageService.FormatBytes(-summary.FreeSpaceDifferenceBytes)}",
                > 0 => $"+{StorageService.FormatBytes(summary.FreeSpaceDifferenceBytes)}",
                _ => "0 B"
            };
            AddChangeMetric(Localization.T("PcChanges.FreeSpace"), storageDifference, "\uEDA2", 1, 2,
                summary.FreeSpaceDifferenceBytes < 0 ? "AppWarningBrush" : "AppSuccessBrush");

            if (summary.StorageGrowth.Count == 0)
            {
                StorageGrowthBadge.Text = Localization.T("PcChanges.NoAlert");
                StorageGrowthPanel.Children.Add(MakeEmptyState("\uEDA2", Localization.T("PcChanges.NoStorageHogDetected"),
                    Localization.T("PcChanges.NoWatchedFolderGrewBy")));
            }
            else
            {
                StorageGrowthBadge.Text = Localization.F("PcChanges.Alerts", summary.StorageGrowth.Count);
                foreach (var growth in summary.StorageGrowth)
                {
                    StorageGrowthPanel.Children.Add(PcChangesUiBuilder.CreateStorageWarning(
                        growth, en,
                        (Brush)RootGrid.Resources["AppCardSurfaceBrush"],
                        (Brush)RootGrid.Resources["AppMutedForegroundBrush"],
                        path =>
                    {
                        var result = ExplorerService.OpenFolder(path);
                        if (result == ExplorerOpenResult.Missing)
                            ShowInfo(Localization.T("PcChanges.FolderNoLongerExists"), InfoBarSeverity.Warning);
                    }));
                }
            }
            if (summary.HasChanges && !alreadySeen)
            {
                var markSeen = new Button
                {
                    Content = Localization.T("PcChanges.MarkChangesAsSeen"),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 8, 0, 0)
                };
                markSeen.Click += (_, __) =>
                {
                    DateTime? previousSeen = _settings.LastSeenPcChangesUtc;
                    _settings.LastSeenPcChangesUtc = summary.CurrentUtc;
                    _settings.Save();
                    RenderPcChanges();
                    ShowUndoInfo(Localization.T("PcChanges.ChangesMarkedAsSeen"), () =>
                    {
                        _settings.LastSeenPcChangesUtc = previousSeen;
                        _settings.Save();
                        RenderPcChanges();
                    });
                };
                StorageGrowthPanel.Children.Add(markSeen);
            }
        }

        private void AddChangeMetric(string title, int count, string glyph, int row, int column, string color) =>
            AddChangeMetric(title, count.ToString(), glyph, row, column, color);

        private void AddChangeMetric(string title, string value, string glyph, int row, int column, string color)
        {
            while (ChangesSummaryPanel.RowDefinitions.Count <= row)
                ChangesSummaryPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var card = PcChangesUiBuilder.CreateMetric(title, value, glyph, (SolidColorBrush)RootGrid.Resources[color],
                (Brush)RootGrid.Resources["AppForegroundBrush"],
                (Brush)RootGrid.Resources["AppMutedForegroundBrush"],
                (Brush)RootGrid.Resources["AppCardSurfaceBrush"],
                (Brush)RootGrid.Resources["AppOverlay22"]);
            Grid.SetRow(card, row); Grid.SetColumn(card, column);
            ChangesSummaryPanel.Children.Add(card);
        }

        private void Changes_Click(object sender, RoutedEventArgs e)
        {
            if (!TrySetPage("Changes")) return;
            RenderPcChanges();
        }

        private void DashChanges_Tapped(object sender, TappedRoutedEventArgs e) => Changes_Click(sender, e);
    }
}
