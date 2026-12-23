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
        private void RestoreWindowPlacement()
        {
            try
            {
                var point = new Windows.Graphics.PointInt32(_settings.WindowX ?? 100, _settings.WindowY ?? 100);
                var display = Microsoft.UI.Windowing.DisplayArea.GetFromPoint(
                    point, Microsoft.UI.Windowing.DisplayAreaFallback.Primary);
                var work = display.WorkArea;
                int desiredWidth = Math.Min(_settings.WindowWidth, work.Width);
                int desiredHeight = Math.Min(_settings.WindowHeight, work.Height);
                int desiredX = Math.Clamp(_settings.WindowX ?? work.X + 60, work.X, work.X + work.Width - desiredWidth);
                int desiredY = Math.Clamp(_settings.WindowY ?? work.Y + 60, work.Y, work.Y + work.Height - desiredHeight);
                _postStartupWindowRect = new Windows.Graphics.RectInt32(desiredX, desiredY, desiredWidth, desiredHeight);

                int width = Math.Min(960, work.Width);
                int height = Math.Min(600, work.Height);
                int x = work.X + (work.Width - width) / 2;
                int y = work.Y + (work.Height - height) / 2;
                AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(x, y, width, height));
            }
            catch (Exception ex)
            {
                Logger.LogError("Fensterposition konnte nicht wiederhergestellt werden", ex);
            }
        }

        private void SaveWindowPlacement()
        {
            // Vor dem Ende des Startbildschirms und im minimierten Zustand hat das
            // Fenster nicht die Größe, die beim nächsten Start gelten soll.
            if (_postStartupWindowRect != null ||
                AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter
                {
                    State: Microsoft.UI.Windowing.OverlappedPresenterState.Minimized
                }) return;
            try
            {
                var position = AppWindow.Position;
                var size = AppWindow.Size;
                _settings.WindowX = position.X;
                _settings.WindowY = position.Y;
                _settings.WindowWidth = size.Width;
                _settings.WindowHeight = size.Height;
                _settings.Save();
            }
            catch (Exception ex)
            {
                Logger.LogError("Fensterposition konnte nicht gespeichert werden", ex);
            }
        }

        private void ApplyResponsiveLayout(Size windowSize)
        {
            // Größere Windows-Schrift braucht so viel Platz wie ein entsprechend kleineres Fenster.
            double textScale = _uiSettings.TextScaleFactor;
            windowSize = new Size(windowSize.Width / textScale, windowSize.Height / textScale);
            _compactHeightState = _compactHeightState switch
            {
                null => windowSize.Height < 760,
                true when windowSize.Height > 790 => false,
                false when windowSize.Height < 730 => true,
                _ => _compactHeightState
            };
            bool compact = _compactHeightState == true;
            foreach (var button in new[]
            {
                NavSearchButton, NavOverviewButton, NavSystemButton, NavUpdatesButton, NavCleanerButton, NavUninstallButton,
                NavChangesButton, NavPerformanceButton, NavProcessesButton, NavAutostartButton, NavHistoryButton, NavUndoButton,
                NavSettingsButton, NavChangelogButton, NavContactButton, NavKofiButton
            })
            {
                // Die Symbolleiste hat zwei Zeilen mehr (Kontakt und Ko-fi untereinander).
                button.MinHeight = !compact ? 38 : windowSize.Width < 1180 ? 31 : 34;
            }

            _narrowLayoutState = _narrowLayoutState switch
            {
                // Die Aktionsleiste benötigt zusammen mit der breiten Sidebar
                // deutlich mehr Platz als der reine Inhaltsbereich vermuten lässt.
                // Deshalb früher in die zweite Kopfzeile umbrechen.
                null => windowSize.Width < 1450,
                true when windowSize.Width > 1490 => false,
                false when windowSize.Width < 1410 => true,
                _ => _narrowLayoutState
            };
            bool narrow = _narrowLayoutState == true;
            bool veryNarrow = windowSize.Width < 820;
            PageTitle.Text = GetPageDisplayTitle(_currentPageKey);
            ApplyHeaderDensity();
            WingetSearchBox.Width = veryNarrow ? 140 : narrow ? 200 : 280;
            UninstallSearchBox.Width = veryNarrow ? 140 : narrow ? 200 : 280;
            UpdateChannelButton.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
            WingetSelectAllText.Visibility = veryNarrow ? Visibility.Collapsed : Visibility.Visible;
            WingetSelectAllButton.MinWidth = veryNarrow ? 42 : 164;
            UninstallExportButton.Visibility = veryNarrow ? Visibility.Collapsed : Visibility.Visible;
            SysCpuUsageBar.Width = veryNarrow ? 100 : narrow ? 170 : 260;
            SysRamUsageBar.Width = veryNarrow ? 100 : narrow ? 170 : 260;
            WingetSelectAllButton.Padding = new Thickness(narrow ? 12 : 16, 7, narrow ? 12 : 16, 7);
            StartUpdateButton.Padding = new Thickness(narrow ? 14 : 16, 7, narrow ? 14 : 16, 7);
            DashboardCustomizeHeaderButton.Content = narrow
                ? Localization.T("App.Customize")
                : Localization.T("Common.CustomizeDashboard");
            ToolTipService.SetToolTip(DashboardCustomizeHeaderButton,
                Localization.T("Common.CustomizeDashboard"));
            DashboardCustomizeHeaderButton.Width = double.NaN;

            // Die Dashboard-Anpassung gehört direkt in die Titelzeile. Eine
            // eigene zweite Zeile mit nur einem Zahnrad wirkte wie ein
            // losgelöstes Bedienelement.
            Grid.SetRow(DashboardCustomizeHeaderButton, 0);
            Grid.SetColumn(DashboardCustomizeHeaderButton, 1);
            Grid.SetColumnSpan(DashboardCustomizeHeaderButton, 1);
            DashboardCustomizeHeaderButton.HorizontalAlignment = HorizontalAlignment.Right;

            foreach (FrameworkElement bar in new FrameworkElement[] { AppsActionBar, SystemActionBar, StorageActionBar, UninstallActionBar })
            {
                Grid.SetRow(bar, narrow ? 1 : 0);
                bar.Margin = new Thickness(0, narrow ? 10 : 0, 0, 0);
                Grid.SetColumn(bar, narrow ? 0 : 1);
                Grid.SetColumnSpan(bar, narrow ? 2 : 1);
                bar.HorizontalAlignment = narrow ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            }

            // Nur anhand der logischen Breite umschalten. Die Fensterhöhe und
            // hohe Windows-Skalierung ließen die Sidebar sonst selbst bei einem
            // sichtbar großen Fenster irrtümlich in den Symbolmodus springen.
            // Schon früher auf die Symbolleiste wechseln: Bei 940 logischen
            // Pixeln war zwar die Navigation noch lesbar, für die fünf
            // Dashboard-Karten blieb jedoch zu wenig Platz. Das führte zu
            // abgeschnittenen Werten und Überschriften.
            bool iconOnly = windowSize.Width < 1180;
            SidebarColumn.Width = new GridLength(iconOnly ? 88 : Math.Round(280 * (1 + (textScale - 1) * 0.7)));
            SidebarCard.Padding = new Thickness(iconOnly ? 10 : 12);
            // Im schmalen Symbolmodus würde die überlagernde WinUI-Scrollbar
            // direkt über den Navigationsicons liegen. Scrollen per Mausrad,
            // Touch und Tastatur bleibt auch ohne sichtbare Leiste möglich.
            SidebarNavigationScrollViewer.VerticalScrollBarVisibility = iconOnly
                ? ScrollBarVisibility.Hidden
                : ScrollBarVisibility.Auto;
            DispatcherQueue.TryEnqueue(UpdateSidebarScrollHints);
            foreach (var label in new[]
            {
                LblNavDashboard, LblNavSystem, LblNavUpdates, LblNavFiles, LblNavUninstall,
                LblNavChanges, LblNavPerformance, LblNavProcesses, LblNavAutostart, LblNavHistory, LblNavUndo, LblNavSettings
            })
                label.Visibility = iconOnly ? Visibility.Collapsed : Visibility.Visible;

            NavChangelogContent.Visibility = iconOnly ? Visibility.Collapsed : Visibility.Visible;
            NavBetaBadge.Visibility = IsBetaBuild ? Visibility.Visible : Visibility.Collapsed;
            LblNavSearch.Visibility = iconOnly ? Visibility.Collapsed : Visibility.Visible;
            LblNavSearchShortcut.Visibility = iconOnly ? Visibility.Collapsed : Visibility.Visible;
            // Bei wenig Platz trennen Linien die Gruppen statt Überschriften.
            bool showGroupTitles = !iconOnly && !compact;
            LblNavGroupPrograms.Visibility = LblNavGroupPc.Visibility = showGroupTitles ? Visibility.Visible : Visibility.Collapsed;
            NavGroupProgramsDivider.Visibility = NavGroupPcDivider.Visibility = showGroupTitles ? Visibility.Collapsed : Visibility.Visible;
            UpdateAvailableBadge.VerticalAlignment = iconOnly ? VerticalAlignment.Top : VerticalAlignment.Center;
            UpdateAvailableBadge.Margin = iconOnly ? new Thickness(0) : new Thickness(0, 0, 10, 0);
            LblNavContact.Visibility = LblNavKofi.Visibility = iconOnly ? Visibility.Collapsed : Visibility.Visible;
            // Im Symbolmodus stehen Kontakt und Ko-fi wie alle Einträge untereinander.
            Grid.SetRow(NavKofiButton, iconOnly ? 1 : 0);
            Grid.SetColumn(NavKofiButton, iconOnly ? 0 : 1);
            foreach (var button in new[] { NavContactButton, NavKofiButton })
                Grid.SetColumnSpan(button, iconOnly ? 2 : 1);
            foreach (var button in new[] { NavContactButton, NavKofiButton })
            {
                button.HorizontalContentAlignment = iconOnly ? HorizontalAlignment.Center : HorizontalAlignment.Left;
                button.Padding = iconOnly ? new Thickness(0, 0, 3, 0) : new Thickness(11, 0, 8, 0);
            }
            ToolTipService.SetToolTip(NavContactButton, iconOnly ? LblNavContact.Text : null);
            ToolTipService.SetToolTip(NavKofiButton, iconOnly ? LblNavKofi.Text : null);

            foreach (var button in new[]
            {
                NavOverviewButton, NavSystemButton, NavUpdatesButton, NavCleanerButton, NavUninstallButton,
                NavChangesButton, NavPerformanceButton, NavProcessesButton, NavAutostartButton, NavHistoryButton, NavUndoButton, NavSettingsButton, NavChangelogButton
            })
            {
                button.HorizontalContentAlignment = iconOnly
                    ? HorizontalAlignment.Center
                    : HorizontalAlignment.Left;
                // Rechts drei Pixel mehr gleichen den festen Rand links aus.
                button.Padding = iconOnly ? new Thickness(0, 0, 3, 0) : new Thickness(11, 0, 8, 0);
            }
            NavSearchButton.HorizontalContentAlignment = iconOnly ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
            NavSearchButton.Padding = iconOnly ? new Thickness(0, 0, 3, 0) : new Thickness(11, 0, 10, 0);
            // Die Abstände der leeren Textspalten schöben das Symbol aus der Mitte.
            NavSearchContent.ColumnSpacing = iconOnly ? 0 : 12;

            // Im schmalen Fenster steht die Verlaufssuche über den Datumsfeldern.
            bool stackHistoryFilters = windowSize.Width < 1100;
            Grid.SetRow(HistoryActionsPanel, stackHistoryFilters ? 1 : 0);
            Grid.SetColumn(HistoryActionsPanel, stackHistoryFilters ? 0 : 1);
            HistoryToolbarGrid.RowSpacing = stackHistoryFilters ? 10 : 0;
            Grid.SetColumnSpan(HistorySearchBox, stackHistoryFilters ? 3 : 1);
            foreach (var picker in new[] { HistoryFromDatePicker, HistoryToDatePicker })
                Grid.SetRow(picker, stackHistoryFilters ? 1 : 0);
            Grid.SetColumn(HistoryFromDatePicker, stackHistoryFilters ? 0 : 1);
            Grid.SetColumn(HistoryToDatePicker, stackHistoryFilters ? 1 : 2);
            HistoryFilterGrid.RowSpacing = stackHistoryFilters ? 10 : 0;
            HistoryFilterGrid.ColumnDefinitions[0].Width = stackHistoryFilters
                ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
            HistoryFilterGrid.ColumnDefinitions[2].Width = stackHistoryFilters
                ? new GridLength(1, GridUnitType.Star) : GridLength.Auto;

            var dashboardCardPadding = new Thickness(narrow ? 14 : 24);
            foreach (var card in new[] { StatCardUpdates, StatCardCpu, StatCardRam, StatCardGpu, StatCardSecurity, DashCardDisk })
                card.Padding = dashboardCardPadding;
            HealthCpuText.FontSize = narrow ? 30 : 36;
            HealthRamText.FontSize = narrow ? 30 : 36;
            HealthGpuText.FontSize = narrow ? 30 : 36;
            HealthUpdatesText.FontSize = narrow ? 22 : 24;
            HealthSecurityText.FontSize = narrow ? 22 : 24;

            ToolTipService.SetToolTip(NavOverviewButton, iconOnly ? LblNavDashboard.Text : null);
            ToolTipService.SetToolTip(NavSystemButton, iconOnly ? LblNavSystem.Text : null);
            ToolTipService.SetToolTip(NavUpdatesButton, iconOnly ? LblNavUpdates.Text : null);
            ToolTipService.SetToolTip(NavCleanerButton, iconOnly ? LblNavFiles.Text : null);
            ToolTipService.SetToolTip(NavUninstallButton, iconOnly ? LblNavUninstall.Text : null);
            ToolTipService.SetToolTip(NavChangesButton, iconOnly ? LblNavChanges.Text : null);
            ToolTipService.SetToolTip(NavPerformanceButton, iconOnly ? LblNavPerformance.Text : null);
            ToolTipService.SetToolTip(NavProcessesButton, iconOnly ? LblNavProcesses.Text : null);
            ToolTipService.SetToolTip(NavAutostartButton, iconOnly ? LblNavAutostart.Text : null);
            ToolTipService.SetToolTip(NavHistoryButton, iconOnly ? LblNavHistory.Text : null);
            ToolTipService.SetToolTip(NavUndoButton, iconOnly ? LblNavUndo.Text : null);
            ToolTipService.SetToolTip(NavSettingsButton, iconOnly ? LblNavSettings.Text : null);
            ToolTipService.SetToolTip(NavSearchButton, iconOnly ? $"{LblNavSearch.Text} ({LblNavSearchShortcut.Text})" : null);
            ToolTipService.SetToolTip(NavChangelogButton, iconOnly ? $"{NavVersionText.Text}\n{LblNavChangelogHint.Text}" : null);
            ApplyDashboardCustomizationLayout();
        }

        // Seiten ohne Werkzeuge in der Kopfzeile kommen mit einer niedrigeren aus.
        private void ApplyHeaderDensity()
        {
            bool veryNarrow = RootGrid.ActualWidth / _uiSettings.TextScaleFactor < 820;
            bool roomy = _currentPageKey is "Übersicht" or "Updates" or "System" or "Storage" or "Uninstall";
            PageHeader.Padding = veryNarrow ? new Thickness(18, 10, 14, 12)
                : roomy ? new Thickness(22, 12, 18, 14) : new Thickness(22, 9, 18, 11);
            PageTitle.FontSize = veryNarrow ? 24 : roomy ? 28 : 24;
            PageHeaderText.Spacing = roomy ? 2 : 0;
        }

        private void NormalizeCardMetrics()
        {
            // Eine gemeinsame visuelle Grundlinie für alle kompakten
            // Dashboard-Karten: gleiche Höhe, Innenabstände und Ecken.
            foreach (var dashboardCard in new[]
            {
                StatCardUpdates, StatCardSecurity, DashCardDisk,
                StatCardCpu, StatCardRam, StatCardGpu
            })
            {
                dashboardCard.MinHeight = UiMetrics.DashboardCardHeight;
                dashboardCard.Padding = new Thickness(UiMetrics.CardPadding);
                dashboardCard.CornerRadius = new CornerRadius(UiMetrics.CardRadius);
                dashboardCard.BorderThickness = new Thickness(0);
                dashboardCard.Background = (SolidColorBrush)RootGrid.Resources["AppCardSurfaceBrush"];
                SoftEdge.SetKind(dashboardCard, EdgeKind.Card);
            }
            SoftEdge.SetKind(DashChangesCard, EdgeKind.Card);

            // Systeminformationen bleiben zweispaltig, erhalten aber überall
            // dieselbe Kartenhöhe und denselben Innenabstand.
            foreach (var systemCard in new[]
            {
                SysCardDevice, SysCardOs, SysCardCpu, SysCardRam, SysCardBoard,
                SysCardSecurity, SysCardGpu, SysCardDrives, SysCardNetwork, SysCardBattery
            })
            {
                systemCard.MinHeight = 140;
                systemCard.Padding = new Thickness(UiMetrics.CardPadding, UiMetrics.SpaceXs, UiMetrics.CardPadding, UiMetrics.CardPadding);
                systemCard.CornerRadius = new CornerRadius(UiMetrics.CardRadius);
                systemCard.BorderThickness = new Thickness(0);
                systemCard.Background = (SolidColorBrush)RootGrid.Resources["AppCardSurfaceBrush"];
                NormalizeSystemInfoValues(systemCard);
            }
        }

        private static void NormalizeSystemInfoValues(DependencyObject root)
        {
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int index = 0; index < count; index++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, index);
                if (child is TextBlock text && Grid.GetColumn(text) == 1)
                {
                    text.MaxWidth = 520;
                    text.MaxLines = 2;
                    text.TextTrimming = TextTrimming.CharacterEllipsis;
                    text.HorizontalAlignment = HorizontalAlignment.Right;
                    ToolTipService.SetToolTip(text, text.Text);
                    text.RegisterPropertyChangedCallback(TextBlock.TextProperty,
                        (_, __) => ToolTipService.SetToolTip(text, text.Text));
                }
                NormalizeSystemInfoValues(child);
            }
        }

        private static void RemoveRoundedDecorativeBorders(DependencyObject root)
        {
            int childCount = VisualTreeHelper.GetChildrenCount(root);
            for (int index = 0; index < childCount; index++)
            {
                var child = VisualTreeHelper.GetChild(root, index);
                if (child is Border border && border.CornerRadius != new CornerRadius(0) && !GlassMaterial.IsSurface(border))
                    border.BorderThickness = new Thickness(0);
                RemoveRoundedDecorativeBorders(child);
            }
        }

        private void SetSectionHeader(Expander expander, string glyph, string title)
        {
            expander.Header = CommonUiBuilder.CreateSectionHeader(glyph, title, RootGrid.Resources);
            expander.Named(title);
        }

        // Sichtbarer Fenstertitel für Popup-Fenster. Da ExtendsContentIntoTitleBar
        // die vom System gezeichnete Titel-Zeile (Icon+Text) komplett entfernt,
        // müssen wir den Titel selbst anzeigen, sonst ist er unsichtbar.
        private TextBlock MakeTitleBarLabel(string title) => new()
        {
            Text = title,
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundBrush"],
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(16, 0, 0, 0)
        };
    }
}
