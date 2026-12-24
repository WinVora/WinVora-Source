using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private void AddStorageGroup(string titleKey, IEnumerable<StorageCategory> categories)
        {
            var rows = categories.OrderByDescending(category => category.SizeBytes).ToList();
            if (rows.Count == 0) return;
            var section = new StackPanel { Spacing = UiMetrics.SpaceSm };
            section.Children.Add(CreateGroupHeading(Localization.T(titleKey)));
            StackPanel list = ListGroup.Create();
            foreach (StorageCategory category in rows) list.Children.Add(MakeStorageRow(category));
            section.Children.Add(list);
            StoragePanel.Children.Add(section);
        }

        // Überschrift über einer Listengruppe, auf allen Seiten gleich.
        private TextBlock CreateGroupHeading(string text)
        {
            var heading = new TextBlock
            {
                Text = text,
                FontSize = 15,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Margin = new Thickness(4, UiMetrics.SpaceSm, 0, 0)
            };
            AutomationProperties.SetHeadingLevel(heading, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level2);
            return heading;
        }

        // Die ganze Zeile ist das Kästchen, damit man nicht genau zielen muss.
        private Border MakeStorageRow(StorageCategory category)
        {
            var texts = new StackPanel { Spacing = 1, Margin = new Thickness(UiMetrics.SpaceSm, 0, 0, 0) };
            texts.Children.Add(new TextBlock { Text = category.Name, FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            texts.Children.Add(CreateMutedText(category.Description +
                (category.RequiresAdmin ? Localization.T("Storage.AdministratorRightsRequired") : "")));
            var size = new TextBlock
            {
                Text = category.SizeDisplay,
                FontSize = 14,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            var content = new Grid { ColumnSpacing = UiMetrics.SpaceLg };
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.Children.Add(texts);
            Grid.SetColumn(size, 1);
            content.Children.Add(size);

            var toggle = new CheckBox
            {
                Content = content,
                IsChecked = _viewState.IsStorageSelected(category.Key),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(0)
            };
            AutomationProperties.SetName(toggle, $"{category.Name}, {category.SizeDisplay}");
            void Select(bool selected)
            {
                _viewState.SetStorageSelected(category.Key, selected);
                UpdateStorageSelectionSummary();
            }
            toggle.Checked += (_, __) => Select(true);
            toggle.Unchecked += (_, __) => Select(false);
            _storageRows.Add((category, toggle));
            return new Border
            {
                Padding = new Thickness(18, 9, 18, 9),
                Background = (SolidColorBrush)RootGrid.Resources["AppCardSurfaceBrush"],
                Child = toggle
            };
        }

        // Prüft, ob eine Kategorie betroffene Browser-Prozesse hat, die gerade
        // laufen - dann schlagen einzelne Dateien beim Löschen fehl, weil sie
        // in Benutzung sind. Liefert einen Warnhinweis oder "" falls nichts zu melden ist.
        private static string GetRunningProcessWarning(IEnumerable<StorageCategory> categories)
        {
            if (!categories.Any(c => c.Key == "browser_cache")) return "";

            var runningBrowsers = new[] { ("chrome", "Chrome"), ("msedge", "Edge"), ("firefox", "Firefox"), ("brave", "Brave") }
                .Where(browser => Process.GetProcessesByName(browser.Item1).Length > 0)
                .Select(browser => browser.Item2).ToList();

            if (runningBrowsers.Count == 0) return "";

            string names = string.Join(Localization.T("Storage.And"), runningBrowsers);
            return Localization.F("Storage.NoteIsCurrentlyRunningSome", names);
        }

        private bool RequiresProtectedCleanupConfirmation(IEnumerable<StorageCategory> categories)
        {
            var keys = categories.Select(category => category.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            // Windows.old und $WINDOWS.~BT enthalten die Dateien für eine mögliche
            // Rückkehr zur vorherigen Windows-Version. Ihre Bestätigung darf nie
            // durch die globale Einstellung "Bestätigungen anzeigen" entfallen.
            return keys.Contains("old_install_files") ||
                   keys.Contains("upgrade_logs") ||
                   (_settings.ConfirmRecycleBinCleanup && keys.Contains("recycle_bin")) ||
                   (_settings.ConfirmBrowserCleanup && (keys.Contains("browser_cache") || keys.Contains("inet_cache")));
        }

        private string GetProtectedCleanupWarning(IEnumerable<StorageCategory> categories)
        {
            var keys = categories.Select(category => category.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var warnings = new List<string>();
            if (keys.Contains("old_install_files") || keys.Contains("upgrade_logs"))
                warnings.Add(Localization.T("Storage.WindowsRollbackFilesWillBe"));
            if (_settings.ConfirmRecycleBinCleanup && keys.Contains("recycle_bin"))
                warnings.Add(Localization.T("Storage.RecycleBinFilesWillBe"));
            if (_settings.ConfirmBrowserCleanup && (keys.Contains("browser_cache") || keys.Contains("inet_cache")))
                warnings.Add(Localization.T("Storage.BrowserDataMayAffectSign"));
            return warnings.Count == 0
                ? ""
                : Localization.T("Storage.ProtectedCleanup") + string.Join("; ", warnings) + ".";
        }
    }
}
