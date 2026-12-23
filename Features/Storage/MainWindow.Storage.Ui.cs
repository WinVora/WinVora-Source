using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using ToolkitControls = CommunityToolkit.WinUI.Controls;

namespace WinVora
{
    public sealed partial class MainWindow
    {

        private ToolkitControls.SettingsCard MakeStorageCard(StorageCategory category)
        {
            var toggle = new CheckBox
            {
                IsChecked = _viewState.IsStorageSelected(category.Key),
                VerticalAlignment = VerticalAlignment.Center
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(toggle,
                Localization.F("Common.Select", category.Name));

            var actionsPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                VerticalAlignment = VerticalAlignment.Center
            };
            bool advanced = category.RequiresAdmin || category.Key is "prefetch" or "old_install_files" or "minidump" or "crash_dumps";
            var cautionBadge = CommonUiBuilder.CreateStatusBadge(
                advanced
                    ? Localization.T("Storage.UseCaution")
                    : Localization.T("Storage.SafeCleanup"),
                advanced,
                RootGrid.Resources);
            if (!advanced && cautionBadge.Child is TextBlock safeText)
            {
                var neutral = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"];
                safeText.Foreground = neutral;
                cautionBadge.Background = (SolidColorBrush)RootGrid.Resources["AppOverlay18"];
            }
            ToolTipService.SetToolTip(cautionBadge, advanced
                ? Localization.T("Storage.OptionalCleanupOfWindowsDiagnostic")
                : Localization.T("Storage.NormallyRemovesOnlyTemporaryOr"));
            var sizePanel = new StackPanel { Spacing = 1, MinWidth = 105 };
            sizePanel.Children.Add(new TextBlock
            {
                Text = Localization.T("Storage.ExpectedGain"),
                FontSize = 11,
                Foreground = (SolidColorBrush)RootGrid.Resources["AppFaintForegroundBrush"]
            });
            sizePanel.Children.Add(new TextBlock
            {
                Text = category.SizeDisplay,
                FontSize = 14,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
            });
            var detailsButton = new Button
            {
                Content = "Details",
                MinHeight = 34,
                Padding = new Thickness(10, 4, 10, 4)
            };
            detailsButton.Flyout = new Flyout
            {
                Content = new TextBlock
                {
                    Text = category.Description,
                    MaxWidth = 360,
                    TextWrapping = TextWrapping.Wrap
                }
            };
            actionsPanel.Children.Add(sizePanel);
            actionsPanel.Children.Add(cautionBadge);
            actionsPanel.Children.Add(toggle);
            actionsPanel.Children.Add(detailsButton);

            var descriptionSuffix = category.RequiresAdmin
                ? Localization.T("Storage.AdministratorRightsRequired")
                : advanced
                    ? Localization.T("Storage.ReviewBeforeDeleting")
                    : "";

            var card = new ToolkitControls.SettingsCard
            {
                Header = category.Name,
                Description = $"{category.Description}{descriptionSuffix}",
                HeaderIcon = new FontIcon { Glyph = GetStorageIconGlyph(category.Key) },
                Content = actionsPanel,
                Background = (SolidColorBrush)RootGrid.Resources["AppCardSurfaceBrush"],
                BorderThickness = new Thickness(0),
                BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Transparent)
            };

            // Akzentfarbener Rand, solange die Kategorie zum Löschen ausgewählt ist.
            toggle.Checked += (_, __) =>
            {
                _viewState.SetStorageSelected(category.Key, true);
                UpdateStorageSelectionSummary();
            };
            toggle.Unchecked += (_, __) =>
            {
                _viewState.SetStorageSelected(category.Key, false);
                UpdateStorageSelectionSummary();
            };

            _storageRows.Add((category, toggle));
            return card;
        }

        // Ordnet jeder Storage-Kategorie ein passendes Fluent-Icon-Glyph zu.
        private static string GetStorageIconGlyph(string categoryKey) => categoryKey switch
        {
            "user_temp" or "windows_temp" => "\uE74D",       // Papierkorb-artiges Symbol für Temp
            "downloads" => "\uE896",
            "prefetch" => "\uE945",                          // Blitz / Performance
            "recycle_bin" => "\uE74D",                        // Papierkorb
            "dx_shader_cache" => "\uE7F4",                    // Grafikkarte
            "update_cache" or "delivery_optimization" => "\uE895", // Download/Update
            "wer" or "minidump" or "crash_dumps" => "\uE783", // Warnung
            "thumbnail_cache" => "\uEB9F",                    // Bilder
            "browser_cache" or "inet_cache" => "\uE774",      // Globus/Web
            "logs" or "setup_logs" or "upgrade_logs" => "\uE7C3", // Dokument
            "defender_temp" => "\uEA18",                      // Schild
            "store_cache" => "\uE719",                        // Store-Symbol
            "dns_cache" => "\uE968",                          // Netzwerk
            "old_install_files" => "\uE7B8",                  // Paket/App
            _ => "\uE8B7"                                     // Standard: Ordner
        };

        // Prüft, ob eine Kategorie betroffene Browser-Prozesse hat, die gerade
        // laufen - dann schlagen einzelne Dateien beim Löschen fehl, weil sie
        // in Benutzung sind. Liefert einen Warnhinweis oder "" falls nichts zu melden ist.
        private static string GetRunningProcessWarning(IEnumerable<StorageCategory> categories)
        {
            if (!categories.Any(c => c.Key == "browser_cache")) return "";

            var runningBrowsers = new List<string>();
            if (Process.GetProcessesByName("chrome").Length > 0) runningBrowsers.Add("Chrome");
            if (Process.GetProcessesByName("msedge").Length > 0) runningBrowsers.Add("Edge");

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
                   (_settings.ConfirmDownloadsCleanup && keys.Contains("downloads")) ||
                   (_settings.ConfirmRecycleBinCleanup && keys.Contains("recycle_bin")) ||
                   (_settings.ConfirmBrowserCleanup && (keys.Contains("browser_cache") || keys.Contains("inet_cache")));
        }

        private string GetProtectedCleanupWarning(IEnumerable<StorageCategory> categories)
        {
            var keys = categories.Select(category => category.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var warnings = new List<string>();
            if (keys.Contains("old_install_files") || keys.Contains("upgrade_logs"))
                warnings.Add(Localization.T("Storage.WindowsRollbackFilesWillBe"));
            if (_settings.ConfirmDownloadsCleanup && keys.Contains("downloads"))
                warnings.Add(Localization.T("Storage.DownloadsMayContainPersonalFiles"));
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
