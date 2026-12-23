using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ToolkitControls = CommunityToolkit.WinUI.Controls;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        // ================= DEINSTALLIEREN =================

        private List<InstalledProgram> _installedPrograms = new();
        private readonly Dictionary<ToolkitControls.SettingsCard, InstalledProgram> _uninstallIconCards = new();
        private readonly HashSet<ToolkitControls.SettingsCard> _loadedUninstallIcons = new();

        private async void Uninstaller_Click(object sender, RoutedEventArgs e)
        {
            if (!TrySetPage("Uninstall")) return;
            await LoadInstalledPrograms();
        }

        private async void UninstallRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadInstalledPrograms();
        }

        private async Task<List<InstalledProgram>> GetProgramsForExportAsync() => _installedPrograms.Count > 0
            ? _installedPrograms
            : await Task.Run(() => InstalledProgramsService.GetInstalledPrograms(resolveIcons: false));

        private async void UninstallExportTxt_Click(object sender, RoutedEventArgs e)
        {
            var programs = await GetProgramsForExportAsync();
            bool en = Localization.CurrentLanguage == "en";
            if (!await ConfirmProgramExportAsync(programs.Count, "TXT")) return;
            if (await ReportExportService.SaveTextAsync(this, $"WinVora-Programmliste-{DateTime.Now:yyyyMMdd}", ProgramListExporter.ToText(programs, en)))
                ShowInfo(Localization.T("Uninstall.ProgramListExported"), InfoBarSeverity.Success);
        }

        private async void UninstallExportCsv_Click(object sender, RoutedEventArgs e)
        {
            var programs = await GetProgramsForExportAsync();
            bool en = Localization.CurrentLanguage == "en";
            char separator = sender is MenuFlyoutItem item && item.Tag?.ToString() == ";" ? ';' : ',';
            if (!await ConfirmProgramExportAsync(programs.Count, separator == ';' ? "CSV (Excel/Semikolon)" : "CSV (Komma)")) return;
            if (await ReportExportService.SaveCsvAsync(this, $"WinVora-Programmliste-{DateTime.Now:yyyyMMdd}", ProgramListExporter.ToCsv(programs, en, separator)))
                ShowInfo(Localization.T("Uninstall.CSVProgramListExported"), InfoBarSeverity.Success);
        }

        private async Task<bool> ConfirmProgramExportAsync(int count, string format)
        {
            var dialog = new ContentDialog
            {
                XamlRoot = RootGrid.XamlRoot,
                Title = Localization.T("Uninstall.ExportProgramList"),
                Content = new TextBlock
                {
                    Text = $"{Localization.T("Uninstall.Programs")}: {count}\nFormat: {format}\n" +
                           Localization.T("Uninstall.FieldsNameVersionPublisherSize"),
                    TextWrapping = TextWrapping.Wrap
                },
                PrimaryButtonText = Localization.T("Common.Export"),
                CloseButtonText = Localization.T("Common.Cancel"),
                DefaultButton = ContentDialogButton.Primary
            };
            return await dialog.ShowThemedAsync() == ContentDialogResult.Primary;
        }

        private void MainContentScrollViewer_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
        {
            HeaderScrollFade.Opacity = Math.Clamp(MainContentScrollViewer.VerticalOffset / 24, 0, 1);
            if (_currentPageKey == "Uninstall") LoadVisibleUninstallIcons();
            else if (_currentPageKey == "Updates") LoadVisibleWingetIcons();
        }

        private UninstallRow MakeUninstallRow(ProgramListRow row)
        {
            InstalledProgram program = row.Program;

            var detailParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(program.Version)) detailParts.Add($"Version {program.Version}");
            if (!string.IsNullOrWhiteSpace(program.InstallDate))
                detailParts.Add(Localization.F("Uninstall.InstalledOn", program.InstallDate));
            if (!string.IsNullOrWhiteSpace(program.SizeDisplay)) detailParts.Add(program.SizeDisplay);

            var selection = new CheckBox
            {
                IsChecked = _viewState.IsProgramSelected(InstalledProgramsService.BuildProgramIdentity(program))
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(selection,
                Localization.F("Common.Select", program.DisplayName));
            var uninstallButton = new Button
            {
                Content = Localization.T("Nav.Uninstall"),
                IsEnabled = false,
                UseLayoutRounding = true,
                BorderThickness = new Thickness(0)
            };
            var normalBackground = uninstallButton.Background;
            var dangerBackground = (SolidColorBrush)RootGrid.Resources["AppDangerSurfaceBrush"];
            uninstallButton.Resources["ButtonBackgroundPointerOver"] = dangerBackground;
            uninstallButton.Resources["ButtonBackgroundPressed"] = dangerBackground;
            uninstallButton.Resources["ButtonBorderBrushPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            uninstallButton.Resources["ButtonBorderBrushPressed"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(uninstallButton,
                Localization.F("Uninstall.UninstallNamed", program.DisplayName));
            uninstallButton.Click += async (_, __) => await UninstallProgramAsync(program, uninstallButton);

            void ShowAsSelected()
            {
                uninstallButton.IsEnabled = true;
                uninstallButton.Foreground = (SolidColorBrush)RootGrid.Resources["AppErrorBrush"];
                uninstallButton.Background = dangerBackground;
            }
            if (selection.IsChecked == true) ShowAsSelected();

            selection.Checked += (_, __) =>
            {
                _viewState.SetProgramSelected(InstalledProgramsService.BuildProgramIdentity(program), true);
                ShowAsSelected();
                UpdateUninstallSelectionAction();
            };
            selection.Unchecked += (_, __) =>
            {
                _viewState.SetProgramSelected(InstalledProgramsService.BuildProgramIdentity(program), false);
                uninstallButton.IsEnabled = false;
                uninstallButton.ClearValue(Button.ForegroundProperty);
                uninstallButton.Background = normalBackground;
                UpdateUninstallSelectionAction();
            };

            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (row.InstallFolderMissing)
            {
                actions.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(UiMetrics.BadgeRadius), Padding = new Thickness(9, 5, 9, 5),
                    Background = (SolidColorBrush)RootGrid.Resources["AppOverlay28"],
                    Child = new TextBlock
                    {
                        Text = Localization.T("Uninstall.InstallPathMissing"), FontSize = 11,
                        Foreground = (SolidColorBrush)RootGrid.Resources["AppWarningBrush"]
                    }
                });
                var search = new Button { Content = Localization.T("Leftover.Search") };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(search, Localization.F("Leftover.SearchFor", program.DisplayName));
                search.Click += async (_, __) =>
                {
                    search.IsEnabled = false;
                    try { await SearchLeftoversAsync(program, reportNothingFound: true); }
                    finally { search.IsEnabled = true; }
                };
                actions.Children.Add(search);
            }
            actions.Children.Add(uninstallButton);

            if (!string.IsNullOrWhiteSpace(program.Publisher)) detailParts.Insert(0, program.Publisher.Trim());
            var summary = new TextBlock { Text = string.Join("  ·  ", detailParts) };

            var card = new ToolkitControls.SettingsCard
            {
                Header = CommonUiBuilder.CreateSelectableHeader(selection, program.DisplayName, summary, RootGrid.Resources),
                HeaderIcon = new FontIcon { Glyph = "\uE7B8", FontSize = 28, Width = 34, Height = 34 },
                Content = actions,
                Background = (SolidColorBrush)RootGrid.Resources["AppCardSurfaceBrush"],
                BorderThickness = new Thickness(0)
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(card, program.DisplayName);
            card.MinHeight = 64;
            card.Padding = new Thickness(16, 10, 16, 10);
            ToolTipService.SetToolTip(card, program.DisplayName);
            return new UninstallRow(row.Key, program, selection, uninstallButton, card);
        }

        private void UpdateUninstallSelectionAction()
        {
            int count = _uninstallRows.Count(row => row.Selection.IsChecked == true);
            UninstallSelectedButton.Content = count > 0
                ? Localization.F("Uninstall.UninstallSelected", count)
                : Localization.T("Uninstall.Selected");
            UninstallSelectedButton.IsEnabled = count > 0 && !_isUninstalling;
            // Rot auf hellrotem Grund wie in den Karten. Weiße Schrift wäre dort kaum lesbar.
            if (count > 0) UninstallSelectedButton.Foreground = (SolidColorBrush)RootGrid.Resources["AppErrorBrush"];
            else UninstallSelectedButton.ClearValue(Button.ForegroundProperty);
        }

        private async void UninstallSearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            _uninstallSearchDebounce?.Cancel();
            var debounce = _uninstallSearchDebounce = new CancellationTokenSource();
            try { await Task.Delay(160, debounce.Token); }
            catch (OperationCanceledException) { return; }
            if (debounce != _uninstallSearchDebounce) return;

            ApplyUninstallFilter();
        }

        private void UninstallClearSearch_Click(object sender, RoutedEventArgs e)
        {
            UninstallSearchBox.Text = "";
            UninstallSearchBox.Focus(FocusState.Programmatic);
        }
    }
}
