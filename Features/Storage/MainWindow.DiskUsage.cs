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
        private const int MaxShownDiskFiles = 20;
        private const double DiskIconButtonWidth = 34;
        private Expander? _diskUsageSection;
        private DiskUsageResult? _diskUsageResult;
        private readonly List<DiskFolder> _diskUsagePath = new();
        private string? _diskUsageFolder;
        private string _diskUsageStatus = "";

        // Bleibt wie die Suche nach doppelten Dateien über Seitenwechsel hinweg bestehen.
        private Expander GetDiskUsageSection()
        {
            if (_diskUsageSection?.Parent is Panel parent) parent.Children.Remove(_diskUsageSection);
            return _diskUsageSection ??= CreateDiskUsageSection();
        }

        private void ResetDiskUsageSectionForLanguage()
        {
            if (_storageAnalysisCancellation != null) return;
            _diskUsageStatus = "";
            _diskUsageSection = null;
        }

        private Expander CreateDiskUsageSection()
        {
            var content = new StackPanel { Spacing = UiMetrics.SpaceMd };
            content.Children.Add(CreateMutedText(Localization.T("Disk.Intro")));

            var target = new ComboBox { MinWidth = 230 };
            PreventClosedComboBoxWheelChange(target);
            AutomationProperties.SetName(target, Localization.T("Disk.Target"));
            void FillTargets()
            {
                target.Items.Clear();
                foreach (var (path, label) in ReadDriveChoices())
                    target.Items.Add(new ComboBoxItem { Content = label, Tag = path });
                if (_diskUsageFolder is { } own)
                {
                    var item = new ComboBoxItem { Content = Path.GetFileName(Path.TrimEndingDirectorySeparator(own)) is { Length: > 0 } name ? name : own, Tag = own };
                    ToolTipService.SetToolTip(item, own);
                    target.Items.Add(item);
                    target.SelectedItem = item;
                }
                else if (target.Items.Count > 0) target.SelectedIndex = 0;
            }
            FillTargets();

            var start = new Button { Content = Localization.T("Disk.Start") };
            var choose = new Button { Content = Localization.T("Duplicates.ChooseFolder") };
            var cancel = new Button { Content = Localization.T("Common.Cancel"), Visibility = Visibility.Collapsed };
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = UiMetrics.SpaceSm };
            actions.Children.Add(target);
            actions.Children.Add(choose);
            actions.Children.Add(start);
            actions.Children.Add(cancel);
            content.Children.Add(actions);

            var progressBar = new ProgressBar { Height = 4, IsIndeterminate = true, Visibility = Visibility.Collapsed };
            TextBlock status = CreateMutedText("");
            AutomationProperties.SetLiveSetting(status, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
            var results = new StackPanel { Spacing = UiMetrics.SpaceMd };
            content.Children.Add(progressBar);
            content.Children.Add(status);
            content.Children.Add(results);
            void SetStatus(string text)
            {
                status.Text = _diskUsageStatus = text;
                status.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            SetStatus(_diskUsageStatus.Length == 0 && _diskUsageResult != null ? DescribeDiskUsage(_diskUsageResult) : _diskUsageStatus);

            choose.Click += async (_, __) =>
            {
                try
                {
                    if (await FolderPickerService.PickAsync(this) is not { } folder) return;
                    _diskUsageFolder = folder;
                    FillTargets();
                }
                catch (Exception ex)
                {
                    Logger.LogError("Ordner für Speicherplatz-Übersicht wählen", ex);
                    ShowInfo(Localization.T("Duplicates.Failed"), InfoBarSeverity.Error);
                }
            };
            cancel.Click += (_, __) => _storageAnalysisCancellation?.Cancel();
            start.Click += async (_, __) =>
            {
                if (_storageAnalysisCancellation != null || target.SelectedItem is not ComboBoxItem { Tag: string path }) return;
                using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_startupCancellation.Token);
                _storageAnalysisCancellation = cancellation;
                _diskUsageResult = null;
                _diskUsagePath.Clear();
                results.Children.Clear();
                start.IsEnabled = choose.IsEnabled = target.IsEnabled = false;
                cancel.Visibility = progressBar.Visibility = Visibility.Visible;
                SetStatus(Localization.F("Disk.Progress", 0, 0, StorageService.FormatBytes(0)));
                var progress = new Progress<DiskUsageProgress>(update =>
                {
                    // Verspätete Meldungen dürfen das Ergebnis nicht überschreiben.
                    if (!ReferenceEquals(_storageAnalysisCancellation, cancellation)) return;
                    SetStatus(Localization.F("Disk.Progress", update.Files, update.Folders, StorageService.FormatBytes(update.Bytes)));
                    results.Children.Clear();
                    var interim = ListGroup.Create();
                    foreach (DiskFolder folder in update.LargestFolders.Where(folder => folder.Size > 0))
                        interim.Children.Add(CreateDiskUsageRow(folder.Name, null, folder.Size, update.Bytes, null, null));
                    results.Children.Add(interim);
                });
                try
                {
                    DiskUsageResult result = await Task.Run(() => DiskUsageScanner.Scan(path, progress, cancellation.Token));
                    _diskUsageResult = result;
                    _diskUsagePath.Add(result.Root);
                    SetStatus(DescribeDiskUsage(result));
                }
                catch (Exception ex)
                {
                    Logger.LogError("Speicherplatz messen", ex);
                    SetStatus(Localization.T("Disk.Failed"));
                }
                finally
                {
                    if (ReferenceEquals(_storageAnalysisCancellation, cancellation)) _storageAnalysisCancellation = null;
                    start.IsEnabled = choose.IsEnabled = target.IsEnabled = true;
                    cancel.Visibility = progressBar.Visibility = Visibility.Collapsed;
                }
                RenderDiskUsage(results);
            };

            RenderDiskUsage(results);
            return new Expander
            {
                Header = CommonUiBuilder.CreateSectionHeader("\uE9F9", Localization.T("Disk.Header"), RootGrid.Resources),
                Content = content,
                Padding = new Thickness(UiMetrics.SpaceLg)
            }.Named(Localization.T("Disk.Header"));
        }

        private static List<(string Path, string Label)> ReadDriveChoices()
        {
            var choices = new List<(string, string)>();
            foreach (DriveInfo drive in DriveInfo.GetDrives())
            {
                try
                {
                    if (drive.DriveType is not (DriveType.Fixed or DriveType.Removable) || !drive.IsReady) continue;
                    choices.Add((drive.Name, Localization.F("Disk.Drive", drive.Name.TrimEnd('\\'),
                        StorageService.FormatBytes(drive.TotalFreeSpace), StorageService.FormatBytes(drive.TotalSize))));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
            return choices;
        }

        private static string DescribeDiskUsage(DiskUsageResult result)
        {
            var parts = new List<string>
            {
                Localization.F(result.Cancelled ? "Disk.Partial" : "Disk.Done",
                    StorageService.FormatBytes(result.Root.Size), result.Root.Files, result.Duration.TotalSeconds)
            };
            if (result.SkippedCloudFiles > 0) parts.Add(Localization.F("Disk.SkippedCloud", result.SkippedCloudFiles));
            if (result.SkippedHardLinks > 0) parts.Add(Localization.F("Disk.SkippedHardLinks", result.SkippedHardLinks));
            if (result.SkippedLinks > 0) parts.Add(Localization.F("Disk.SkippedLinks", result.SkippedLinks));
            return string.Join(" ", parts);
        }

        private void RenderDiskUsage(StackPanel results)
        {
            results.Children.Clear();
            if (_diskUsageResult is not { } result || _diskUsagePath.Count == 0) return;
            DiskFolder current = _diskUsagePath[^1];
            string currentPath = _diskUsagePath.Skip(1).Aggregate(result.RootPath, (path, folder) => Path.Combine(path, folder.Name));

            void Navigate(Action change)
            {
                change();
                RenderDiskUsage(results);
                // Sonst springt der Tastaturfokus nach dem Neuaufbau an den Seitenanfang.
                (Microsoft.UI.Xaml.Input.FocusManager.FindFirstFocusableElement(results) as Control)?.Focus(FocusState.Programmatic);
            }

            var header = new Grid { ColumnSpacing = UiMetrics.SpaceSm };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var back = CreateDiskIconButton("\uE72B", Localization.T("Disk.Back"),
                () => Navigate(() => _diskUsagePath.RemoveAt(_diskUsagePath.Count - 1)));
            back.IsEnabled = _diskUsagePath.Count > 1;
            header.Children.Add(back);
            var title = new TextBlock
            {
                Text = currentPath,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            ToolTipService.SetToolTip(title, currentPath);
            Grid.SetColumn(title, 1);
            header.Children.Add(title);
            var total = new TextBlock { Text = StorageService.FormatBytes(current.Size), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(total, 2);
            header.Children.Add(total);
            results.Children.Add(header);

            var rows = ListGroup.Create();
            var entries = current.Folders
                .Select(folder => (Row: CreateDiskUsageRow(folder.Name,
                    folder.Unreadable ? Localization.T("Disk.Unreadable") : null, folder.Size, current.Size,
                    Path.Combine(currentPath, folder.Name),
                    folder.Folders.Count > 0 || folder.OwnFiles > 0 ? () => Navigate(() => _diskUsagePath.Add(folder)) : null), folder.Size))
                .ToList();
            if (current.OwnFiles > 0)
                entries.Add((CreateDiskUsageRow(Localization.F("Disk.OwnFiles", current.OwnFiles), null, current.OwnSize, current.Size, null, null), current.OwnSize));
            if (current.SmallerFolders > 0)
                entries.Add((CreateDiskUsageRow(Localization.F("Disk.Smaller", current.SmallerFolders), null, current.SmallerSize, current.Size, null, null), current.SmallerSize));
            foreach (var (row, _) in entries.OrderByDescending(entry => entry.Size)) rows.Children.Add(row);
            if (rows.Children.Count == 0) results.Children.Add(CreateMutedText(Localization.T("Disk.Empty")));
            else results.Children.Add(rows);

            string prefix = Path.TrimEndingDirectorySeparator(currentPath) + Path.DirectorySeparatorChar;
            var files = result.LargestFiles.Where(file => file.Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .Take(MaxShownDiskFiles).ToList();
            if (files.Count > 0)
            {
                results.Children.Add(new TextBlock
                {
                    Text = Localization.T("Disk.LargestFiles"),
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Margin = new Thickness(0, UiMetrics.SpaceSm, 0, 0)
                });
                var fileRows = ListGroup.Create();
                foreach (DiskFile file in files)
                    fileRows.Children.Add(CreateDiskUsageRow(Path.GetFileName(file.Path),
                        Path.GetDirectoryName(file.Path), file.Size, current.Size, file.Path, null, isFile: true));
                results.Children.Add(fileRows);
            }

            if (result.UnreadableFolders > 0)
            {
                var unreadable = new StackPanel { Spacing = UiMetrics.SpaceSm };
                unreadable.Children.Add(CreateMutedText(Localization.T("Disk.UnreadableHint")));
                unreadable.Children.Add(CreateSelectableText(string.Join("\n", result.UnreadableExamples)
                    + (result.UnreadableFolders > result.UnreadableExamples.Count ? "\n..." : "")));
                string text = Localization.F("Disk.UnreadableCount", result.UnreadableFolders);
                results.Children.Add(new Expander
                {
                    Header = text,
                    Content = unreadable,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch
                }.Named(text));
            }
        }

        private Border CreateDiskUsageRow(string name, string? detail, long size, long total, string? path, Action? open, bool isFile = false)
        {
            var row = new Grid { ColumnSpacing = UiMetrics.SpaceSm };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            double percent = total > 0 ? Math.Clamp(100d * size / total, 0, 100) : 0;
            var main = new Grid { ColumnSpacing = UiMetrics.SpaceMd, RowSpacing = 5 };
            main.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            main.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            main.Children.Add(new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis });
            var sizeText = new TextBlock { Text = Localization.F("Disk.SizeShare", StorageService.FormatBytes(size), percent) };
            Grid.SetColumn(sizeText, 1);
            main.Children.Add(sizeText);
            if (detail != null)
            {
                TextBlock detailText = CreateMutedText(detail);
                detailText.FontSize = 12;
                detailText.TextWrapping = TextWrapping.NoWrap;
                detailText.TextTrimming = TextTrimming.CharacterEllipsis;
                Grid.SetRow(detailText, 1);
                Grid.SetColumnSpan(detailText, 2);
                main.Children.Add(detailText);
            }
            var bar = new ProgressBar { Value = percent, Maximum = 100, Height = 4, Foreground = (SolidColorBrush)RootGrid.Resources["AppAccentBrush"] };
            AutomationProperties.SetAccessibilityView(bar, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            Grid.SetRow(bar, 2);
            Grid.SetColumnSpan(bar, 2);
            main.Children.Add(bar);

            if (open != null)
            {
                var button = new Button
                {
                    Content = main,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Padding = new Thickness(UiMetrics.SpaceSm, 6, UiMetrics.SpaceSm, 6),
                    Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                    BorderThickness = new Thickness(0)
                };
                AutomationProperties.SetName(button, $"{name}, {sizeText.Text}");
                button.Click += (_, __) => open();
                row.Children.Add(button);
            }
            else
            {
                main.Margin = new Thickness(UiMetrics.SpaceSm, 6, UiMetrics.SpaceSm, 6);
                row.Children.Add(main);
            }
            // Gleich lange Balken, auch in Zeilen ohne Knöpfe. Sonst täuscht der Vergleich.
            row.ColumnDefinitions[1].MinWidth = row.ColumnDefinitions[2].MinWidth = DiskIconButtonWidth;

            if (path != null)
            {
                Button explorer = CreateDiskIconButton("\uE838", Localization.T("Disk.OpenExplorer"), () =>
                {
                    var outcome = isFile ? ExplorerService.SelectFile(path) : ExplorerService.OpenFolder(path);
                    if (outcome == ExplorerOpenResult.Missing) ShowInfo(Localization.T("Disk.Gone"), InfoBarSeverity.Warning);
                });
                Grid.SetColumn(explorer, 1);
                row.Children.Add(explorer);
                Button copy = CreateDiskIconButton("\uE8C8", Localization.T("Disk.CopyPath"), () =>
                {
                    var data = new Windows.ApplicationModel.DataTransfer.DataPackage();
                    data.SetText(path);
                    Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(data);
                    ShowInfo(Localization.T("Disk.PathCopied"), InfoBarSeverity.Success);
                });
                Grid.SetColumn(copy, 2);
                row.Children.Add(copy);
            }
            return CommonUiBuilder.CreateCard(row, RootGrid.Resources, UiMetrics.SpaceXs);
        }

        private static Button CreateDiskIconButton(string glyph, string name, Action click)
        {
            var button = new Button
            {
                Content = new FontIcon { Glyph = glyph, FontSize = 13 },
                Width = DiskIconButtonWidth,
                Height = 30,
                Padding = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center
            };
            AutomationProperties.SetName(button, name);
            ToolTipService.SetToolTip(button, name);
            button.Click += (_, __) => click();
            return button;
        }
    }
}
