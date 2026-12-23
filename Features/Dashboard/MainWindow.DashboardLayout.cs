using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.ViewManagement;
using ToolkitControls = CommunityToolkit.WinUI.Controls;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        // Ruhiger Hover-Zustand ohne zusätzlichen Außenrahmen oder Schatten.
        // Ein Akzentrahmen über einem bereits abgerundeten, halbtransparenten
        // Rand erzeugte bei Windows-Skalierung sichtbare Pixelmuster an den
        // Ecken. Deshalb ändert Hover nur noch dezent die Flächenfarbe.
        private void AttachCardHoverEffect(Border card)
        {
            var originalBackground = card.Background;
            var hoverBackground = (SolidColorBrush)RootGrid.Resources["AppCardHoverBrush"];
            card.BackgroundTransition = new BrushTransition { Duration = TimeSpan.FromMilliseconds(UiMetrics.MotionDurationMs) };

            card.PointerEntered += (_, __) => card.Background = hoverBackground;
            card.PointerExited += (_, __) => card.Background = originalBackground;
        }

        private void SetupOverviewCardHoverEffects()
        {
            // Nur anklickbare Karten reagieren auf die Maus und sind auch mit
            // der Tastatur erreichbar.
            foreach (var card in new[] { StatCardUpdates, StatCardSecurity, DashCardDisk, DashChangesCard })
                AttachCardHoverEffect(card);

            foreach (var card in new[] { StatCardUpdates, StatCardSecurity, DashCardDisk, DashCardPrograms, DashCardCleanup })
            {
                if (card.Child is StackPanel content)
                {
                    // Karten einer Reihe sind gleich hoch. Am unteren Rand sitzt der
                    // Hinweis überall gleich, egal wie viel Inhalt darüber steht.
                    card.Child = null;
                    var layout = new Grid();
                    layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                    layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    layout.Children.Add(content);
                    var openLabel = new TextBlock
                    {
                        Text = Localization.T("Dash.OpenCard"),
                        FontSize = 12,
                        Foreground = (SolidColorBrush)RootGrid.Resources["AppAccentBrushLight"],
                        Margin = new Thickness(0, 3 + content.Spacing, 0, 0)
                    };
                    _cardOpenLabels.Add(openLabel);
                    Grid.SetRow(openLabel, 1);
                    layout.Children.Add(openLabel);
                    card.Child = layout;
                }
            }

            foreach (var (card, nameKey, open) in new (Border, string, Action)[]
            {
                (StatCardUpdates, "App.OpenProgramUpdates", () => Updates_Click(this, new RoutedEventArgs())),
                (StatCardSecurity, "App.StatusOfWindowsDefenderAnd", ShowSecurityDetails),
                (DashCardDisk, "App.OpenFileCleanup", () => Cleaner_Click(this, new RoutedEventArgs())),
                (DashChangesCard, "Changes.SinceLastCheck", () => Changes_Click(this, new RoutedEventArgs()))
            })
            {
                // Ein Border bleibt für Vorleseprogramme stumm. Der unsichtbare Knopf nimmt den
                // Fokus an und ist auslösbar, Mausklicks gehen wie bisher an die Karte.
                var button = new Button
                {
                    Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                    BorderThickness = new Thickness(0),
                    CornerRadius = new CornerRadius(UiMetrics.ControlRadius),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    Margin = new Thickness(-8),
                    IsHitTestVisible = false
                };
                button.Click += (_, __) => open();
                var content = (Grid)card.Child;
                Grid.SetRowSpan(button, Math.Max(1, content.RowDefinitions.Count));
                Grid.SetColumnSpan(button, Math.Max(1, content.ColumnDefinitions.Count));
                content.Children.Add(button);
                _cardButtons.Add((button, nameKey));
            }
        }

        private void BuildDashboardHierarchy()
        {
            // Wichtigste Informationen zuerst: Gesamtstatus, Updates,
            // Sicherheit und Speicher. CPU/RAM/GPU bilden darunter einen
            // klar getrennten Systemleistungsbereich.
            LiveDashboardGrid.Children.Remove(DashCardStatus);
            LiveDashboardGrid.Children.Remove(DashCardDisk);
            DashboardStatusGrid.Children.Remove(StatCardUpdates);
            DashboardStatusGrid.Children.Remove(StatCardSecurity);
            while (DashboardStatusGrid.ColumnDefinitions.Count > 3)
                DashboardStatusGrid.ColumnDefinitions.RemoveAt(DashboardStatusGrid.ColumnDefinitions.Count - 1);
            OverviewPanel.Children.Remove(LiveDashboardCard);
            OverviewPanel.Children.Remove(DashboardStatusGrid);

            _dashboardPrimaryGrid = new Grid { ColumnSpacing = 16, RowSpacing = 16 };
            // Zeilen und Spalten vergibt ApplyDashboardCustomizationLayout.
            _dashboardPrimaryGrid.Children.Add(DashCardStatus);
            _dashboardPrimaryGrid.Children.Add(StatCardUpdates);
            _dashboardPrimaryGrid.Children.Add(StatCardSecurity);
            _dashboardPrimaryGrid.Children.Add(DashCardDisk);

            var systemSection = new StackPanel { Spacing = 12 };
            var performanceHeading = new StackPanel { Spacing = 2 };
            _dashboardPerformanceTitleText = new TextBlock
            {
                Text = Localization.T("Dash.SystemPerformance"),
                FontSize = 17,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundBrush"]
            };
            performanceHeading.Children.Add(_dashboardPerformanceTitleText);
            _dashboardPerformanceDescriptionText = new TextBlock
            {
                Text = Localization.T("Dash.SystemPerformanceDescription"),
                FontSize = 12,
                Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"]
            };
            performanceHeading.Children.Add(_dashboardPerformanceDescriptionText);
            systemSection.Children.Add(performanceHeading);
            systemSection.Children.Add(DashboardStatusGrid);
            OverviewPanel.Spacing = 18;
            OverviewPanel.Children.Insert(0, _dashboardPrimaryGrid);
            OverviewPanel.Children.Insert(1, systemSection);
            ApplyDashboardCustomizationLayout();
        }

        private void ApplyDashboardCustomizationLayout()
        {
            if (_dashboardPrimaryGrid == null) return;
            bool Hidden(string key) => _settings.HiddenDashboardCards.Contains(key, StringComparer.OrdinalIgnoreCase);
            var primary = new[]
            {
                (Key: "Updates", Card: (FrameworkElement)StatCardUpdates),
                (Key: "Security", Card: (FrameworkElement)StatCardSecurity),
                (Key: "Storage", Card: (FrameworkElement)DashCardDisk)
            };
            var performance = new[]
            {
                (Key: "Cpu", Card: (FrameworkElement)StatCardCpu),
                (Key: "Ram", Card: (FrameworkElement)StatCardRam),
                (Key: "Gpu", Card: (FrameworkElement)StatCardGpu)
            };
            primary = primary.OrderBy(item => _settings.DashboardCardOrder.FindIndex(key => key.Equals(item.Key, StringComparison.OrdinalIgnoreCase))).ToArray();
            performance = performance.OrderBy(item => _settings.DashboardCardOrder.FindIndex(key => key.Equals(item.Key, StringComparison.OrdinalIgnoreCase))).ToArray();
            double contentWidth = RootGrid.ActualWidth - SidebarColumn.Width.Value;
            int maxColumns = contentWidth < 620 ? 1 : contentWidth < 880 ? 2 : 3;

            void Layout(Grid grid, (string Key, FrameworkElement Card)[] cards, int firstRow)
            {
                var visible = cards.Where(item => !Hidden(item.Key)).ToList();
                foreach (var item in cards)
                    item.Card.Visibility = Hidden(item.Key) ? Visibility.Collapsed : Visibility.Visible;
                int columns = Math.Max(1, Math.Min(maxColumns, visible.Count));
                // Leere Spalten ganz entfernen: Auch bei Breite 0 bliebe sonst ihr
                // Abstand stehen und die Karten endeten vor dem rechten Rand.
                while (grid.ColumnDefinitions.Count > columns) grid.ColumnDefinitions.RemoveAt(columns);
                while (grid.ColumnDefinitions.Count < columns) grid.ColumnDefinitions.Add(new ColumnDefinition());
                foreach (var column in grid.ColumnDefinitions) column.Width = new GridLength(1, GridUnitType.Star);
                int rows = firstRow + (visible.Count + columns - 1) / columns;
                while (grid.RowDefinitions.Count > rows) grid.RowDefinitions.RemoveAt(rows);
                while (grid.RowDefinitions.Count < rows) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                for (int index = 0; index < visible.Count; index++)
                {
                    Grid.SetRow(visible[index].Card, firstRow + index / columns);
                    Grid.SetColumn(visible[index].Card, index % columns);
                    // Bei drei Karten in einem zweispaltigen Layout wirkte die
                    // letzte Karte wie ein versehentlich halbierter Rest. Eine
                    // einzelne Karte in der letzten Zeile nutzt deshalb die
                    // gesamte verfügbare Breite.
                    bool onlyCardInLastRow = index == visible.Count - 1 &&
                                             visible.Count % columns == 1;
                    Grid.SetColumnSpan(visible[index].Card,
                        onlyCardInLastRow ? columns : 1);
                }
            }

            int primaryColumns = Math.Max(1, Math.Min(maxColumns, primary.Count(item => !Hidden(item.Key))));
            Grid.SetRow(DashCardStatus, 0);
            Grid.SetColumn(DashCardStatus, 0);
            Grid.SetColumnSpan(DashCardStatus, primaryColumns);
            Layout(_dashboardPrimaryGrid, primary, 1);
            Layout(DashboardStatusGrid, performance, 0);
        }

        private void RunUpDashboardValues()
        {
            foreach (var value in new[] { HealthCpuText, HealthRamText, HealthGpuText }) Motion.CountUp(value);
            Motion.FillUp(DashDiskBar);
        }

        private async void Overview_Click(object sender, RoutedEventArgs e)
        {
            if (!TrySetPage("Übersicht")) return;
            await LoadSystemSnapshotIfNeededAsync(
                Localization.T("Dashboard.LoadingSystemStatus"),
                Localization.T("Dash.LoadError"));

            // BUGFIX: Vorher wurde bei jedem Aufruf der Übersicht "winget upgrade"
            // komplett neu gestartet (spürbar langsam), nur um die Update-Anzahl
            // in der Health-Karte zu zeigen. Jetzt wird ein bereits vorhandenes
            // Ergebnis wiederverwendet; nur beim allerersten Aufruf oder nach einem
            // expliziten Refresh auf der Winget-Seite wird tatsächlich neu geladen.
            if (_cachedPackages != null)
            {
                int visibleUpdates = GetVisibleUpdateCount() ?? 0;
                HealthUpdatesText.Text = visibleUpdates == 0 ? Localization.T("Common.None") : visibleUpdates.ToString();
                UpdateDashboardStatusSummary();
                return;
            }

            HealthUpdatesText.Text = Localization.T("Common.Checking");

            try
            {
                await LoadWinget();
            }
            catch (Exception ex)
            {
                PageSubtitle.Text = $"{Localization.T("Dash.LoadError")}: {ex.Message}";
                Logger.LogError("Overview_Click/LoadWinget", ex);
                return;
            }

            if (_currentPageKey == "Übersicht") PageSubtitle.Text = GetPageHint(_currentPageKey);
        }
    }
}
