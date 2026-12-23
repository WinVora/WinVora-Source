using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private async Task SearchLeftoversAsync(InstalledProgram program, bool reportNothingFound)
        {
            IReadOnlyList<Leftover> leftovers;
            try
            {
                leftovers = await Task.Run(() => LeftoverScanner.Find(program, LeftoverScanner.CreateEnvironment()));
            }
            catch (Exception ex)
            {
                Logger.LogError("Reste einer Deinstallation suchen", ex);
                ShowInfo(Localization.T("Leftover.SearchFailed"), InfoBarSeverity.Error);
                return;
            }
            if (leftovers.Count > 0) await ShowLeftoversAsync(program, leftovers);
            else if (reportNothingFound) ShowInfo(Localization.F("Leftover.None", program.DisplayName), InfoBarSeverity.Success);
        }

        private async Task ShowLeftoversAsync(InstalledProgram program, IReadOnlyList<Leftover> leftovers)
        {
            var (dialog, selected) = CreateLeftoverDialog(program, leftovers);
            ContentDialogResult choice = await dialog.ShowThemedAsync();
            if (choice == ContentDialogResult.Secondary) await SearchLeftoversAsync(program, reportNothingFound: true);
            else if (choice == ContentDialogResult.Primary && selected.Count > 0)
                await RemoveLeftoversAsync(program, leftovers.Where(selected.Contains).ToList());
        }

        // Nichts ist vorausgewählt. Entfernt wird erst nach einer zweiten Bestätigung.
        private (ContentDialog Dialog, HashSet<Leftover> Selected) CreateLeftoverDialog(
            InstalledProgram program, IReadOnlyList<Leftover> leftovers)
        {
            var selected = new HashSet<Leftover>();
            var dialog = new ContentDialog
            {
                XamlRoot = RootGrid.XamlRoot,
                Title = Localization.F("Leftover.Title", program.DisplayName),
                PrimaryButtonText = Localization.T("Leftover.RemoveSelected"),
                IsPrimaryButtonEnabled = false,
                SecondaryButtonText = Localization.T("Leftover.SearchAgain"),
                CloseButtonText = Localization.T("Common.Close"),
                DefaultButton = ContentDialogButton.Close
            };
            var panel = new StackPanel { Spacing = UiMetrics.SpaceSm };
            panel.Children.Add(CreateMutedText(Localization.T("Leftover.Intro")));
            if (leftovers.Any(item => item.Block == LeftoverBlock.MayStillBeInstalled))
                panel.Children.Add(CreateMutedText(Localization.T("Leftover.StillRegistered")));

            foreach (Leftover item in leftovers)
            {
                var text = new StackPanel { Spacing = 2 };
                text.Children.Add(new TextBlock
                {
                    Text = Localization.T($"Leftover.Kind{item.Kind}"),
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
                });
                text.Children.Add(new TextBlock { Text = item.Location, TextWrapping = TextWrapping.Wrap });
                text.Children.Add(CreateMutedText(Localization.F("Leftover.ReasonLine", Localization.T(item.ReasonKey),
                    Localization.T($"Leftover.Confidence{item.Confidence}"))));
                if (item.Block is LeftoverBlock.NameDiffers or LeftoverBlock.NeedsAdministrator)
                    text.Children.Add(CreateMutedText(Localization.T($"Leftover.Block{item.Block}")));

                var row = new Grid { ColumnSpacing = UiMetrics.SpaceSm };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                if (item.CanRemove)
                {
                    var check = new CheckBox { MinWidth = 0, VerticalAlignment = VerticalAlignment.Top };
                    AutomationProperties.SetName(check, $"{Localization.T($"Leftover.Kind{item.Kind}")}: {item.Location}");
                    check.Checked += (_, __) => { selected.Add(item); dialog.IsPrimaryButtonEnabled = true; };
                    check.Unchecked += (_, __) => { selected.Remove(item); dialog.IsPrimaryButtonEnabled = selected.Count > 0; };
                    row.Children.Add(check);
                }
                Grid.SetColumn(text, 1);
                row.Children.Add(text);
                if (item.IsFileSystem)
                {
                    Button open = CreateDiskIconButton("\uE838", Localization.T("Disk.OpenExplorer"), () =>
                    {
                        var outcome = item.Kind == LeftoverKind.Shortcut
                            ? ExplorerService.SelectFile(item.Location) : ExplorerService.OpenFolder(item.Location);
                        if (outcome == ExplorerOpenResult.Missing) ShowInfo(Localization.T("Disk.Gone"), InfoBarSeverity.Warning);
                    });
                    Grid.SetColumn(open, 2);
                    row.Children.Add(open);
                }
                Button copy = CreateDiskIconButton("\uE8C8", Localization.T(item.IsFileSystem ? "Disk.CopyPath" : "Leftover.CopyName"), () =>
                {
                    var data = new Windows.ApplicationModel.DataTransfer.DataPackage();
                    data.SetText(item.Location);
                    Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(data);
                });
                Grid.SetColumn(copy, 3);
                row.Children.Add(copy);
                panel.Children.Add(new Border
                {
                    Padding = new Thickness(UiMetrics.SpaceMd),
                    CornerRadius = new CornerRadius(UiMetrics.ControlRadius),
                    Background = (SolidColorBrush)RootGrid.Resources["AppOverlay18"],
                    Child = row
                });
            }
            dialog.Content = new ScrollViewer { Content = panel, MaxHeight = 430 };
            return (dialog, selected);
        }

        private async Task RemoveLeftoversAsync(InstalledProgram program, List<Leftover> selected)
        {
            bool hasRegistry = selected.Any(item => !item.IsFileSystem);
            string details = Localization.F("Leftover.ConfirmText", selected.Count, program.DisplayName) + "\n\n" +
                string.Join("\n", selected.Take(12).Select(item => $"• {item.Location}")) +
                (selected.Count > 12 ? "\n..." : "") +
                (selected.Any(item => item.IsFileSystem) ? "\n\n" + Localization.T("Leftover.ConfirmFiles") : "") +
                (hasRegistry ? "\n\n" + Localization.F("Leftover.ConfirmRegistry", LeftoverRegistry.BackupFolder) : "");
            if (!await ConfirmAsync(Localization.T("Leftover.ConfirmTitle"), details, Localization.T("Leftover.Remove"),
                    respectDeleteConfirmationSetting: false)) return;
            // Sperrt Beenden und Neustart, solange etwas verschoben wird.
            if (!_uninstallOperations.TryBeginUninstall())
            {
                ShowInfo(Localization.T("Leftover.Busy"), InfoBarSeverity.Warning);
                return;
            }
            IReadOnlyList<(Leftover Item, LeftoverRemoval Result)> results;
            try
            {
                UpdateUninstallSelectionAction();
                results = await Task.Run(() => LeftoverRemover.Remove(program, selected,
                    LeftoverScanner.CreateEnvironment(), LeftoverRegistry.CreateActions()));
            }
            finally
            {
                _uninstallOperations.CompleteUninstall();
                UpdateUninstallSelectionAction();
            }

            int removed = results.Count(entry => entry.Result == LeftoverRemoval.Removed);
            foreach (var (item, result) in results) Logger.Log($"Rest entfernen: {item.Kind}, Ergebnis {result}");
            string summary = Localization.F("Leftover.Removed", removed, results.Count);
            var problems = results.Where(entry => entry.Result != LeftoverRemoval.Removed)
                .Select(entry => entry.Result).Distinct().Select(result => Localization.T($"Leftover.Result{result}"));
            ShowInfo(string.Join(" ", problems.Prepend(summary)),
                removed == results.Count ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
            if (removed > 0)
                LogActivity("\uE74D", $"{removed} Reste von {program.DisplayName} entfernt", $"Removed {removed} leftovers from {program.DisplayName}",
                    category: WeeklyReportBuilder.CleanupCategory);
            if (results.Any(entry => entry.Item.Kind == LeftoverKind.UninstallEntry && entry.Result == LeftoverRemoval.Removed) &&
                _currentPageKey == "Uninstall")
                await LoadInstalledPrograms();
        }
    }
}
