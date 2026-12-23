using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private const int MaxShownDuplicateGroups = 100;
        private Expander? _duplicatesSection;
        private CancellationTokenSource? _duplicateScanCancellation;
        private List<DuplicateGroup> _duplicateGroups = new();
        private readonly HashSet<string> _duplicateSelection = new(StringComparer.OrdinalIgnoreCase);
        private string? _duplicateFolder;
        private string _duplicateStatus = "";

        // Der Bereich bleibt über Seitenwechsel hinweg bestehen, damit eine
        // laufende Suche und ihre Treffer nicht verloren gehen.
        private Expander GetDuplicatesSection()
        {
            if (_duplicatesSection?.Parent is Panel parent) parent.Children.Remove(_duplicatesSection);
            return _duplicatesSection ??= CreateDuplicatesSection();
        }

        private void ResetDuplicatesSectionForLanguage()
        {
            if (_duplicateScanCancellation != null) return;
            _duplicateStatus = "";
            _duplicatesSection = null;
        }

        private Expander CreateDuplicatesSection()
        {
            var muted = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"];
            var content = new StackPanel { Spacing = UiMetrics.SpaceMd };
            content.Children.Add(new TextBlock
            {
                Text = Localization.T("Duplicates.Intro"),
                TextWrapping = TextWrapping.Wrap,
                Foreground = muted
            });

            var folderText = new TextBlock
            {
                Text = _duplicateFolder ?? Localization.T("Duplicates.NoFolder"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = muted
            };
            var choose = new Button { Content = Localization.T("Duplicates.ChooseFolder") };
            var folderRow = new Grid { ColumnSpacing = UiMetrics.SpaceMd };
            folderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            folderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            folderRow.Children.Add(choose);
            Grid.SetColumn(folderText, 1);
            folderRow.Children.Add(folderText);
            content.Children.Add(folderRow);

            var minimum = new ComboBox { MinWidth = 170 };
            PreventClosedComboBoxWheelChange(minimum);
            foreach (var (key, bytes) in new[]
                     {
                         ("Duplicates.SizeAll", 1L), ("Duplicates.Size1", 1024L * 1024), ("Duplicates.Size100", 100L * 1024 * 1024)
                     })
                minimum.Items.Add(new ComboBoxItem { Content = Localization.T(key), Tag = bytes });
            minimum.SelectedIndex = 1;
            AutomationProperties.SetName(minimum, Localization.T("Duplicates.MinimumSize"));

            var start = new Button { Content = Localization.T("Duplicates.Start"), IsEnabled = _duplicateFolder != null };
            var cancel = new Button { Content = Localization.T("Common.Cancel"), Visibility = Visibility.Collapsed };
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = UiMetrics.SpaceSm };
            actions.Children.Add(start);
            actions.Children.Add(cancel);
            actions.Children.Add(minimum);
            content.Children.Add(actions);

            var progressBar = new ProgressBar { Height = 4, Visibility = Visibility.Collapsed };
            var status = new TextBlock { FontSize = 12, Foreground = muted, TextWrapping = TextWrapping.Wrap, Text = _duplicateStatus };
            AutomationProperties.SetLiveSetting(status, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
            var results = new StackPanel { Spacing = UiMetrics.SpaceSm };
            content.Children.Add(progressBar);
            content.Children.Add(status);
            content.Children.Add(results);

            // Leere Bereiche ausblenden, sonst bleiben unten nur ihre Abstände stehen.
            void SetStatus(string text)
            {
                status.Text = _duplicateStatus = text;
                status.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            SetStatus(_duplicateStatus);

            choose.Click += async (_, __) =>
            {
                try
                {
                    if (await FolderPickerService.PickAsync(this) is not { } folder) return;
                    if (!DuplicateFileFinder.IsAllowedRoot(folder))
                    {
                        ShowInfo(Localization.T("Duplicates.SystemFolder"), InfoBarSeverity.Warning);
                        return;
                    }
                    _duplicateFolder = folderText.Text = folder;
                    start.IsEnabled = true;
                }
                catch (Exception ex)
                {
                    Logger.LogError("Ordner für doppelte Dateien wählen", ex);
                    ShowInfo(Localization.T("Duplicates.Failed"), InfoBarSeverity.Error);
                }
            };
            cancel.Click += (_, __) => _duplicateScanCancellation?.Cancel();

            start.Click += async (_, __) =>
            {
                if (_duplicateFolder is not { } folder || _duplicateScanCancellation != null) return;
                long size = minimum.SelectedItem is ComboBoxItem { Tag: long value } ? value : 1;
                using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_startupCancellation.Token);
                _duplicateScanCancellation = cancellation;
                _duplicateGroups = new List<DuplicateGroup>();
                _duplicateSelection.Clear();
                results.Children.Clear();
                start.IsEnabled = choose.IsEnabled = minimum.IsEnabled = false;
                cancel.Visibility = progressBar.Visibility = Visibility.Visible;
                progressBar.IsIndeterminate = true;
                SetStatus(Localization.F("Duplicates.Listing", 0));
                var progress = new Progress<DuplicateProgress>(update =>
                {
                    // Verspätete Meldungen dürfen das Ergebnis nicht überschreiben.
                    if (_duplicateScanCancellation == null) return;
                    progressBar.IsIndeterminate = update.Phase == DuplicatePhase.Listing;
                    if (update.TotalFiles > 0) progressBar.Value = 100d * update.Files / update.TotalFiles;
                    SetStatus(update.Phase == DuplicatePhase.Listing
                        ? Localization.F("Duplicates.Listing", update.Files)
                        : Localization.F("Duplicates.Comparing", update.Files, update.TotalFiles));
                });
                try
                {
                    var result = await Task.Run(
                        () => DuplicateFileFinder.Find(folder, size, progress, cancellation.Token), cancellation.Token);
                    _duplicateGroups = result.Groups.ToList();
                    string text = _duplicateGroups.Count == 0
                        ? Localization.F("Duplicates.None", result.CheckedFiles)
                        : Localization.F("Duplicates.Found", _duplicateGroups.Count,
                            StorageService.FormatBytes(_duplicateGroups.Sum(group => group.WastedBytes)), result.CheckedFiles);
                    if (result.SkippedFiles > 0) text += " " + Localization.F("Duplicates.Skipped", result.SkippedFiles);
                    SetStatus(text);
                }
                catch (OperationCanceledException) { SetStatus(Localization.T("Duplicates.Cancelled")); }
                catch (Exception ex)
                {
                    Logger.LogError("Doppelte Dateien suchen", ex);
                    SetStatus(Localization.T("Duplicates.Failed"));
                }
                finally
                {
                    _duplicateScanCancellation = null;
                    start.IsEnabled = choose.IsEnabled = minimum.IsEnabled = true;
                    cancel.Visibility = progressBar.Visibility = Visibility.Collapsed;
                }
                RenderDuplicateGroups(results, SetStatus);
            };

            RenderDuplicateGroups(results, SetStatus);
            return new Expander
            {
                Header = CommonUiBuilder.CreateSectionHeader("\uE8C8", Localization.T("Duplicates.Header"), RootGrid.Resources),
                Content = content,
                Padding = new Thickness(UiMetrics.SpaceLg)
            }.Named(Localization.T("Duplicates.Header"));
        }

        private void RenderDuplicateGroups(StackPanel results, Action<string> setStatus)
        {
            results.Children.Clear();
            if (_duplicateGroups.Count == 0) return;
            var muted = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"];

            var remove = new Button { IsEnabled = false };
            var selectCopies = new Button { Content = Localization.T("Duplicates.SelectCopies") };
            var clear = new Button { Content = Localization.T("Duplicates.ClearSelection") };
            var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = UiMetrics.SpaceSm };
            toolbar.Children.Add(remove);
            toolbar.Children.Add(selectCopies);
            toolbar.Children.Add(clear);
            results.Children.Add(toolbar);

            var refreshers = new List<Action>();
            void UpdateSummary()
            {
                long bytes = _duplicateGroups.Sum(group => group.Size * group.Files.Count(file => _duplicateSelection.Contains(file.Path)));
                remove.Content = Localization.F("Duplicates.Remove", _duplicateSelection.Count, StorageService.FormatBytes(bytes));
                remove.IsEnabled = _duplicateSelection.Count > 0;
            }

            foreach (DuplicateGroup group in _duplicateGroups.Take(MaxShownDuplicateGroups))
            {
                var rows = new StackPanel { Spacing = 2 };
                rows.Children.Add(new TextBlock
                {
                    Text = Localization.F("Duplicates.GroupTitle", group.Files.Count,
                        StorageService.FormatBytes(group.Size), StorageService.FormatBytes(group.WastedBytes)),
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap
                });
                var boxes = new List<(CheckBox Box, DuplicateFile File)>();
                void RefreshGroup()
                {
                    int selected = group.Files.Count(file => _duplicateSelection.Contains(file.Path));
                    foreach (var (box, file) in boxes)
                    {
                        bool isSelected = _duplicateSelection.Contains(file.Path);
                        box.IsChecked = isSelected;
                        // Die letzte verbleibende Datei lässt sich nicht auswählen.
                        box.IsEnabled = isSelected || selected < group.Files.Count - 1;
                    }
                }
                foreach (DuplicateFile file in group.Files)
                {
                    var row = new Grid { ColumnSpacing = UiMetrics.SpaceSm };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    var label = new StackPanel();
                    label.Children.Add(new TextBlock { Text = Path.GetFileName(file.Path), TextTrimming = TextTrimming.CharacterEllipsis });
                    label.Children.Add(new TextBlock
                    {
                        Text = $"{file.LastWriteUtc.ToLocalTime():g} · {Path.GetDirectoryName(file.Path)}",
                        FontSize = 12,
                        Foreground = muted,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });
                    var box = new CheckBox { Content = label, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
                    AutomationProperties.SetName(box, file.Path);
                    ToolTipService.SetToolTip(box, file.Path);
                    box.Click += (_, __) =>
                    {
                        if (box.IsChecked == true) _duplicateSelection.Add(file.Path);
                        else _duplicateSelection.Remove(file.Path);
                        RefreshGroup();
                        UpdateSummary();
                    };
                    var open = new Button { Content = new FontIcon { Glyph = "\uE838", FontSize = 13 }, Width = 34, Height = 30, Padding = new Thickness(0) };
                    AutomationProperties.SetName(open, Localization.T("Autostart.OpenLocation"));
                    ToolTipService.SetToolTip(open, Localization.T("Autostart.OpenLocation"));
                    open.Click += (_, __) =>
                    {
                        if (ExplorerService.SelectFile(file.Path) == ExplorerOpenResult.Missing)
                            ShowInfo(Localization.T("Autostart.FileGone"), InfoBarSeverity.Warning);
                    };
                    Grid.SetColumn(open, 1);
                    row.Children.Add(box);
                    row.Children.Add(open);
                    rows.Children.Add(row);
                    boxes.Add((box, file));
                }
                refreshers.Add(RefreshGroup);
                results.Children.Add(CommonUiBuilder.CreateCard(rows, RootGrid.Resources, UiMetrics.CompactCardPadding));
            }
            if (_duplicateGroups.Count > MaxShownDuplicateGroups)
                results.Children.Add(new TextBlock
                {
                    Text = Localization.F("Duplicates.More", MaxShownDuplicateGroups, _duplicateGroups.Count),
                    Foreground = muted
                });

            void RefreshAll()
            {
                foreach (Action refresh in refreshers) refresh();
                UpdateSummary();
            }
            selectCopies.Click += (_, __) =>
            {
                _duplicateSelection.Clear();
                // Die Dateien sind nach Änderungsdatum sortiert, die älteste bleibt.
                // Nur sichtbare Gruppen, damit nichts Ungesehenes ausgewählt ist.
                foreach (DuplicateFile file in _duplicateGroups.Take(MaxShownDuplicateGroups).SelectMany(group => group.Files.Skip(1)))
                    _duplicateSelection.Add(file.Path);
                RefreshAll();
            };
            clear.Click += (_, __) => { _duplicateSelection.Clear(); RefreshAll(); };
            remove.Click += async (_, __) =>
            {
                toolbar.IsHitTestVisible = false;
                try { await RemoveSelectedDuplicatesAsync(results, setStatus); }
                catch (Exception ex)
                {
                    Logger.LogError("Doppelte Dateien entfernen", ex);
                    ShowInfo(Localization.T("Duplicates.Failed"), InfoBarSeverity.Error);
                }
                finally { toolbar.IsHitTestVisible = true; }
            };
            RefreshAll();
        }

        private async Task RemoveSelectedDuplicatesAsync(StackPanel results, Action<string> setStatus)
        {
            var work = _duplicateGroups
                .Select(group => (Group: group, Paths: group.Files.Select(file => file.Path).Where(_duplicateSelection.Contains).ToList()))
                .Where(item => item.Paths.Count > 0).ToList();
            int count = work.Sum(item => item.Paths.Count);
            if (count == 0) return;
            string size = StorageService.FormatBytes(work.Sum(item => item.Group.Size * item.Paths.Count));
            if (!await ConfirmAsync(Localization.T("Duplicates.ConfirmTitle"),
                    Localization.F("Duplicates.ConfirmText", count, size),
                    Localization.T("Duplicates.ConfirmAction"),
                    respectDeleteConfirmationSetting: false)) return;
            if (!_storageOperations.TryBeginDelete()) return;

            var outcome = new Dictionary<string, DuplicateRemoval>(StringComparer.OrdinalIgnoreCase);
            SetGlobalStatus(Localization.T("Duplicates.Removing"));
            CancellationToken token = _startupCancellation.Token;
            try
            {
                await Task.Run(() =>
                {
                    foreach (var (group, paths) in work)
                        foreach (var entry in DuplicateFileRemover.Remove(
                                     group, paths, RecycleBinService.CanRecycle, RecycleBinService.Recycle, token))
                            outcome[entry.Key] = entry.Value;
                }, token);
            }
            finally
            {
                _storageOperations.CompleteDelete();
                SetGlobalStatus(null);
            }

            var removed = outcome.Where(entry => entry.Value == DuplicateRemoval.Removed).Select(entry => entry.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            long freed = work.Sum(item => item.Group.Size * item.Paths.Count(removed.Contains));
            _duplicateSelection.Clear();
            _duplicateGroups = _duplicateGroups
                .Select(group => group with { Files = group.Files.Where(file => !removed.Contains(file.Path)).ToList() })
                .Where(group => group.Files.Count > 1).ToList();

            string message = Localization.F("Duplicates.Removed", removed.Count, StorageService.FormatBytes(freed));
            foreach (var problem in outcome.Values.Where(value => value != DuplicateRemoval.Removed).GroupBy(value => value))
                message += " " + Localization.F($"Duplicates.Result{problem.Key}", problem.Count());
            bool complete = removed.Count == count;
            Logger.Log($"Doppelte Dateien: {removed.Count} von {count} in den Papierkorb verschoben.");
            if (removed.Count > 0)
                LogActivity("\uE74D",
                    $"{removed.Count} doppelte Dateien in den Papierkorb verschoben ({StorageService.FormatBytes(freed)})",
                    $"Moved {removed.Count} duplicate files to the Recycle Bin ({StorageService.FormatBytes(freed)})",
                    complete ? "Successful" : "Failed",
                    // Der Platz wird erst frei, wenn der Papierkorb geleert ist.
                    WeeklyReportBuilder.CleanupCategory);
            setStatus(message);
            ShowInfo(message, complete ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
            RenderDuplicateGroups(results, setStatus);
        }
    }
}
