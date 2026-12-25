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
            // Kommt die Fläche aus einem Stil, gilt danach wieder dieser, auch nach einem Farbwechsel.
            bool styled = card.ReadLocalValue(Border.BackgroundProperty) == DependencyProperty.UnsetValue;
            card.PointerExited += (_, __) =>
            {
                if (styled) card.ClearValue(Border.BackgroundProperty);
                else card.Background = originalBackground;
            };
        }

        private void SetupOverviewCardHoverEffects()
        {
            foreach (var (card, nameKey, open) in new (Border, string, Action)[]
            {
                (StatCardUpdates, "App.OpenProgramUpdates", () => OpenPage("Updates")),
                (StatCardSecurity, "App.StatusOfWindowsDefenderAnd", ShowSecurityDetails),
                (DashCardDisk, "App.OpenFileCleanup", () => OpenPage("Storage")),
                (StatCardCpu, "App.CurrentCPUUsageInPercent", () => OpenPage("Usage")),
                (StatCardRam, "App.CurrentRAMUsageUsedTotal", () => OpenPage("Usage")),
                (StatCardGpu, "App.CurrentGPUUsageIfSupported", () => OpenPage("Usage")),
                (DashDayCard, "Day.Open", () => OpenPage("Day")),
                (DashChangesCard, "Changes.SinceLastCheck", () => OpenPage("Changes")),
                (DashBootCard, "Boot.Title", OpenBootDetails)
            })
            {
                AttachCardHoverEffect(card);
                card.Tapped += (_, __) => open();
                // Ein Border bleibt für Vorleseprogramme stumm. Der unsichtbare Knopf nimmt den
                // Fokus an und ist auslösbar, Mausklicks gehen wie bisher an die Karte.
                var button = new Button
                {
                    Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                    BorderThickness = new Thickness(0),
                    CornerRadius = new CornerRadius(UiMetrics.ControlRadius),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    Margin = new Thickness(card.Padding.Left >= 8 ? -8 : 3),
                    IsHitTestVisible = false
                };
                button.Click += (_, __) => open();
                var content = (Grid)card.Child;
                Grid.SetColumnSpan(button, Math.Max(1, content.ColumnDefinitions.Count));
                Grid.SetRowSpan(button, Math.Max(1, content.RowDefinitions.Count));
                content.Children.Add(button);
                _cardButtons.Add((button, nameKey));
            }
        }

        private void ApplyDashboardCustomizationLayout()
        {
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

            void Layout(Grid grid, (string Key, FrameworkElement Card)[] cards, int maxColumns)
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
                int rows = (visible.Count + columns - 1) / columns;
                while (grid.RowDefinitions.Count > rows) grid.RowDefinitions.RemoveAt(rows);
                while (grid.RowDefinitions.Count < rows) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                for (int index = 0; index < visible.Count; index++)
                {
                    Grid.SetRow(visible[index].Card, index / columns);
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

            Layout(DashboardPrimaryGrid, primary, 1);
            Layout(DashboardStatusGrid, performance, maxColumns);
            // Große Schrift braucht mehr Platz, sonst stehen die Sätze der Kacheln in schmalen Säulen.
            double footerWidth = contentWidth / Math.Max(1, _uiSettings.TextScaleFactor);
            Layout(DashFooterGrid, [("Day", DashDayCard), ("Changes", DashChangesCard), ("Boot", DashBootCard)],
                footerWidth < 720 ? 1 : footerWidth < 1000 ? 2 : 3);
            // Nebeneinander ist die erste Kachel die große, und hohe Fenster geben den Kurven mehr Platz.
            if (DashboardStatusGrid.ColumnDefinitions.Count > 2)
                DashboardStatusGrid.ColumnDefinitions[0].Width = new GridLength(1.7, GridUnitType.Star);
            double spareHeight = contentWidth >= 1000 ? Math.Clamp(RootGrid.ActualHeight - 760, 0, 220) : 0;
            foreach (Border card in new[] { StatCardCpu, StatCardRam, StatCardGpu }) card.MinHeight = 200 + spareHeight;

            // Breit steht die Liste neben dem Ergebnis, sonst darunter.
            bool hasList = primary.Any(item => !Hidden(item.Key)), beside = hasList && contentWidth >= 1000;
            bool narrow = contentWidth < 720;
            DashListCard.Visibility = hasList ? Visibility.Visible : Visibility.Collapsed;
            DashHeroListColumn.Width = new GridLength(beside ? 340 : 0);
            Grid.SetRow(DashListCard, beside ? 0 : 1);
            Grid.SetColumn(DashListCard, beside ? 2 : 0);
            Grid.SetColumnSpan(DashListCard, beside ? 1 : 3);
            DashHeroGrid.RowSpacing = hasList && !beside ? 16 : 0;
            // Der Lichtkranz ragt über den Ring hinaus und braucht auch bei voller Auslastung
            // Platz bis zum Fensterrand, sonst wäre er dort sichtbar abgeschnitten.
            DashRingCard.Padding = narrow ? new Thickness(16, 20, 44, 20) : new Thickness(44, 38, beside ? 44 : 72, 38);
            DashHeadline.Margin = new Thickness(narrow ? 18 : 22, 0, 16, 0);
            DashRingBox.Width = DashRingBox.Height = narrow ? 112 : beside ? 184 : 160;
            DashOverallBadgeText.FontSize = narrow ? 28 : beside && contentWidth >= 1100 ? 48 : 44;
        }

        private void RunUpDashboardValues()
        {
            foreach (var value in new[] { HealthCpuText, HealthRamText, HealthGpuText }) Motion.CountUp(value);
            DashRing.Sweep();
            Motion.EnterInTurn(new UIElement[] { DashHeadline, DashRingCard, DashListCard, StatCardCpu, StatCardRam, StatCardGpu, DashDayCard, DashChangesCard, DashBootCard });
        }

        private async Task LoadOverviewAsync()
        {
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
                if (_currentPageKey == "Übersicht") PageSubtitle.Text = $"{Localization.T("Dash.LoadError")}: {ex.Message}";
                Logger.LogError("Übersicht/LoadWinget", ex);
                return;
            }

            if (_currentPageKey == "Übersicht") PageSubtitle.Text = GetPageHint(_currentPageKey);
        }
    }
}
