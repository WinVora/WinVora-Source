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
        private readonly List<(InstalledProgram Program, CheckBox Selection, Button Button)> _uninstallRows = new();
        private readonly Dictionary<ToolkitControls.SettingsCard, InstalledProgram> _uninstallIconCards = new();
        private readonly HashSet<ToolkitControls.SettingsCard> _loadedUninstallIcons = new();
        private HashSet<string> _uninstallSelectionRestore = new(StringComparer.OrdinalIgnoreCase);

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
                ShowInfo(en ? "Program list exported." : "Programmliste wurde exportiert.", InfoBarSeverity.Success);
        }

        private async void UninstallExportCsv_Click(object sender, RoutedEventArgs e)
        {
            var programs = await GetProgramsForExportAsync();
            bool en = Localization.CurrentLanguage == "en";
            char separator = sender is MenuFlyoutItem item && item.Tag?.ToString() == ";" ? ';' : ',';
            if (!await ConfirmProgramExportAsync(programs.Count, separator == ';' ? "CSV (Excel/Semikolon)" : "CSV (Komma)")) return;
            if (await ReportExportService.SaveCsvAsync(this, $"WinVora-Programmliste-{DateTime.Now:yyyyMMdd}", ProgramListExporter.ToCsv(programs, en, separator)))
                ShowInfo(en ? "CSV program list exported." : "CSV-Programmliste wurde exportiert.", InfoBarSeverity.Success);
        }

        private async Task<bool> ConfirmProgramExportAsync(int count, string format)
        {
            bool en = Localization.CurrentLanguage == "en";
            var dialog = new ContentDialog
            {
                XamlRoot = RootGrid.XamlRoot,
                Title = en ? "Export program list?" : "Programmliste exportieren?",
                Content = new TextBlock
                {
                    Text = $"{(en ? "Programs" : "Programme")}: {count}\nFormat: {format}\n" +
                           (en ? "Fields: Name, version, publisher, size, install date" : "Felder: Name, Version, Herausgeber, Größe, Installationsdatum"),
                    TextWrapping = TextWrapping.Wrap
                },
                PrimaryButtonText = en ? "Export" : "Exportieren",
                CloseButtonText = en ? "Cancel" : "Abbrechen",
                DefaultButton = ContentDialogButton.Primary
            };
            return await dialog.ShowThemedAsync() == ContentDialogResult.Primary;
        }

        private async Task LoadInstalledPrograms()
        {
            if (_isLoadingPrograms) return;
            _uninstallSelectionRestore = _uninstallRows
                .Where(row => row.Selection.IsChecked == true)
                .Select(row => row.Program.DisplayName)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!_uninstallOperations.TryBeginLoad()) return;
            UninstallPanel.Children.Clear();
            _uninstallRows.Clear();
            _uninstallIconCards.Clear();
            _loadedUninstallIcons.Clear();
            UpdateUninstallSelectionAction();
            UninstallPanel.Children.Add(LoadingStateUiBuilder.Create(RootGrid.Resources, 4, FullMotion));
            UninstallSearchBox.Text = "";

            UninstallRefreshButton.IsEnabled = false;
            UpdatesLoadingRing.Visibility = Visibility.Visible;
            UpdatesLoadingRing.IsActive = true;

            try
            {
                _installedPrograms = await Task.Run(() => InstalledProgramsService.GetInstalledPrograms(resolveIcons: false));
                _viewState.RetainPrograms(_installedPrograms.Select(InstalledProgramsService.BuildProgramIdentity)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase));
            }
            catch (Exception ex)
            {
                Logger.LogError("LoadInstalledPrograms", ex);
                UninstallPanel.Children.Clear();
                UninstallPanel.Children.Add(new TextBlock
                {
                    Text = Localization.F("Uninstall.LoadError", ex.Message),
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppErrorBrush"]
                });
                return;
            }
            finally
            {
                _uninstallOperations.CompleteLoad();
                UpdatesLoadingRing.IsActive = false;
                UpdatesLoadingRing.Visibility = Visibility.Collapsed;
                UninstallRefreshButton.IsEnabled = true;
            }

            PageSubtitle.Text = Localization.CurrentLanguage == "en"
                ? $"{_installedPrograms.Count} programs found"
                : $"{_installedPrograms.Count} Programme gefunden";
            UninstallPanel.Children.Clear();

            if (_installedPrograms.Count == 0)
            {
                UninstallPanel.Children.Add(new TextBlock
                {
                    Text = Localization.CurrentLanguage == "en" ? "No installed programs found." : "Keine installierten Programme gefunden.",
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"]
                });
                return;
            }

            int cardIndex = 0;
            foreach (var program in _installedPrograms)
            {
                var card = MakeUninstallCard(program);
                UninstallPanel.Children.Add(card);
                _uninstallIconCards[card] = program;

                // Nur die ersten sichtbaren Karten sofort bebildern. Weitere
                // Icons werden beim Scrollen oder bei einer Suche nachgeladen.
                if (cardIndex++ < 16)
                    LoadUninstallIconOnDemand(card, program);
            }

            _uninstallNoResultsText = MakeEmptyState("\uE721",
                Localization.T("Search.NoPrograms"), Localization.T("Search.TryOther"));
            _uninstallNoResultsText.Visibility = Visibility.Collapsed;
            UninstallPanel.Children.Add(_uninstallNoResultsText);
            ListGroup.Refresh(UninstallPanel);
            // Eine wiederhergestellte Auswahl muss auch die Sammelaktion freischalten.
            UpdateUninstallSelectionAction();
        }

        private void MainContentScrollViewer_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
        {
            HeaderScrollFade.Opacity = Math.Clamp(MainContentScrollViewer.VerticalOffset / 24, 0, 1);
            if (_currentPageKey == "Uninstall") LoadVisibleUninstallIcons();
            else if (_currentPageKey == "Updates") LoadVisibleWingetIcons();
        }

        private ToolkitControls.SettingsCard MakeUninstallCard(InstalledProgram program)
        {
            bool en = Localization.CurrentLanguage == "en";

            var detailParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(program.Version)) detailParts.Add($"Version {program.Version}");
            if (!string.IsNullOrWhiteSpace(program.InstallDate))
                detailParts.Add(en ? $"installed on {program.InstallDate}" : $"installiert am {program.InstallDate}");
            if (!string.IsNullOrWhiteSpace(program.SizeDisplay)) detailParts.Add(program.SizeDisplay);

            var selection = new CheckBox
            {
                IsChecked = _viewState.IsProgramSelected(InstalledProgramsService.BuildProgramIdentity(program))
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(selection,
                en ? $"Select {program.DisplayName}" : $"{program.DisplayName} auswählen");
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
                en ? $"Uninstall {program.DisplayName}" : $"{program.DisplayName} deinstallieren");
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
            if (LeftoverScanner.GetInstallFolder(program) is { } installFolder && !Directory.Exists(installFolder))
            {
                actions.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(UiMetrics.BadgeRadius), Padding = new Thickness(9, 5, 9, 5),
                    Background = (SolidColorBrush)RootGrid.Resources["AppOverlay28"],
                    Child = new TextBlock
                    {
                        Text = en ? "Install path missing" : "Installationspfad fehlt", FontSize = 11,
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
                BorderThickness = new Thickness(0),
                Tag = program.DisplayName // für die Suche/Filterung
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(card, program.DisplayName);
            card.MinHeight = 64;
            card.Padding = new Thickness(16, 10, 16, 10);
            ToolTipService.SetToolTip(card, program.DisplayName);
            _uninstallRows.Add((program, selection, uninstallButton));

            return card;
        }

        private void UpdateUninstallSelectionAction()
        {
            int count = _uninstallRows.Count(row => row.Selection.IsChecked == true);
            bool en = Localization.CurrentLanguage == "en";
            UninstallSelectedButton.Content = count > 0
                ? (en ? $"Uninstall {count} selected" : $"{count} ausgewählte deinstallieren")
                : (en ? "Uninstall selected" : "Ausgewählte deinstallieren");
            UninstallSelectedButton.IsEnabled = count > 0 && !_isUninstalling;
            UninstallSelectedButton.Style = GlassMaterial.Style(count > 0
                ? "WinVoraToolbarAccentButtonStyle" : "WinVoraToolbarButtonStyle");
        }

        private async void UninstallSearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            _uninstallSearchDebounce?.Cancel();
            var debounce = _uninstallSearchDebounce = new CancellationTokenSource();
            try { await Task.Delay(160, debounce.Token); }
            catch (OperationCanceledException) { return; }
            if (debounce != _uninstallSearchDebounce) return;

            var query = UninstallSearchBox.Text?.Trim() ?? "";
            UninstallClearSearchButton.Visibility = string.IsNullOrEmpty(query) ? Visibility.Collapsed : Visibility.Visible;
            int visibleCount = 0;

            foreach (var child in UninstallPanel.Children)
            {
                if (child is ToolkitControls.SettingsCard card && card.Tag is string name)
                {
                    card.Visibility = string.IsNullOrEmpty(query) ||
                                      name.Contains(query, StringComparison.OrdinalIgnoreCase)
                        ? Visibility.Visible
                        : Visibility.Collapsed;
                    if (card.Visibility == Visibility.Visible) visibleCount++;
                    if (card.Visibility == Visibility.Visible && !string.IsNullOrEmpty(query) &&
                        _uninstallIconCards.TryGetValue(card, out var program))
                        LoadUninstallIconOnDemand(card, program);
                }
            }
            ListGroup.Refresh(UninstallPanel);

            if (_uninstallNoResultsText != null)
                _uninstallNoResultsText.Visibility = visibleCount == 0 && !string.IsNullOrEmpty(query)
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            bool en = Localization.CurrentLanguage == "en";
            PageSubtitle.Text = string.IsNullOrEmpty(query)
                ? (en ? $"{_installedPrograms.Count} programs found" : $"{_installedPrograms.Count} Programme gefunden")
                : (en
                    ? $"Showing {visibleCount} of {_installedPrograms.Count} programs"
                    : $"{visibleCount} von {_installedPrograms.Count} Programmen angezeigt");
        }

        private void UninstallClearSearch_Click(object sender, RoutedEventArgs e)
        {
            UninstallSearchBox.Text = "";
            UninstallSearchBox.Focus(FocusState.Programmatic);
        }
    }
}
