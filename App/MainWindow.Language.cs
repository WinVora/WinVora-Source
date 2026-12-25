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
        // Setzt alle übersetzbaren Texte (Sidebar, Dashboard, Schnellzugriff)
        // gemäß der aktuell gewählten Sprache. Wird beim Start UND jedes Mal
        // aufgerufen, wenn die Sprache in den Einstellungen geändert wird.
        private void ApplyLanguage()
        {
            // Sidebar-Navigation
            foreach (NavEntry entry in _navEntries) entry.Label.Text = Localization.T(entry.LabelKey);
            ApplyProcessLanguage();
            LblNavSettings.Text = Localization.T("Nav.Settings");
            LblNavContact.Text = Localization.T("Nav.Contact");
            LblNavSearch.Text = Localization.T("Search.Title");
            UpdateDashboardDay();
            if (_currentPageKey == "Day") RenderDayReview();
            LblNavSearchShortcut.Text = Localization.T("Search.Shortcut");
            UpdateNavigationAccessibility();
            ApplyToolbarDescriptions();
            string pageHint = GetPageHint(_currentPageKey);
            if (pageHint.Length > 0) PageSubtitle.Text = pageHint;
            StartupStatusText.Text = Localization.T("Common.Loading");
            PerformanceIntroText.Text = Localization.T("Performance.Intro");
            PerformanceRefreshButton.Content = Localization.T("Performance.Analyze");

            // Statuskarten
            LblStatCpu.Text = Localization.T("Stat.Cpu");
            LblStatCpuSub.Text = Localization.T("Stat.CpuLabel");
            LblStatRam.Text = Localization.T("Stat.Ram");
            LblStatGpu.Text = Localization.T("Stat.Gpu");
            LblStatGpuSub.Text = Localization.T("Stat.GpuLabel");
            LblStatSecurity.Text = Localization.T("Stat.Security");
            LblStatSecuritySub.Text = Localization.T("Stat.SecurityLabel");
            LblStatUpdates.Text = Localization.T("Stat.Updates");
            LblStatUpdatesSub.Text = Localization.T("Stat.UpdatesLabel");

            // Live-Dashboard
            LblDashDisk.Text = Localization.T("Dash.Disk");
            DashCareButton.Content = Localization.T("Care.Title");
            if (HealthRamDetailText.Text is "Auslastung" or "Usage")
                HealthRamDetailText.Text = Localization.T("Stat.CpuLabel");
            DashOverallBadgeText.Text = Localization.T("Dash.AllGood");
            DashChangesTitleText.Text = Localization.T("Changes.SinceLastCheck");
            if (_pcChangeSummary == null)
                DashChangesText.Text = Localization.T("Dash.PreparingComparison");

            // Verlaufsdiagramme + Aktivitätsverlauf
            HistoryCard.Text = Localization.T("Dash.UsageHistory");
            ApplyHistoryChartLanguage();
            if (_driveHealth.Count > 0) ShowDriveWarning();

            // Systeminfo: Action-Bar + Abschnitts-Überschriften
            RefreshSystemInfoButton.Content = new FontIcon { Glyph = "\uE72C" };
            ToolTipService.SetToolTip(RefreshSystemInfoButton, Localization.T("System.Refresh"));
            ExpandAllSystemButton.Content = Localization.T("System.ExpandAll");
            CollapseAllSystemButton.Content = Localization.T("System.CollapseAll");
            ApplySystemHeaders();
            RenderNetworkCheck();
            RenderSlowPc();
            UpdateBootCard();
            SecurityDetailsLoadingText.Text = Localization.T("System.SecurityLoading");
            SysBatteryLabel.Text = Localization.T("System.BatteryStatus");

            SysCardDevice.Header = Localization.T("System.Card.Device");
            SysCardOs.Header = Localization.T("System.Card.Os");
            SysCardCpu.Header = Localization.T("System.Card.Cpu");
            SysCardRam.Header = Localization.T("System.Card.Ram");
            SysCardBoard.Header = Localization.T("System.Card.Board");
            SysCardSecurity.Header = Localization.T("System.Card.Security");
            SysCardGpu.Header = Localization.T("System.Card.Gpu");
            SysCardDrives.Header = Localization.T("System.Card.Drives");
            SysCardNetwork.Header = Localization.T("System.Card.Network");
            SysCardBattery.Header = Localization.T("System.Card.Battery");

            // Die Expander tragen bereits die sichtbare Überschrift. Ohne
            // redundanten SettingsCard-Header nutzt der Inhalt die volle Breite.
            foreach (var systemCard in new[]
            {
                SysCardDevice, SysCardOs, SysCardCpu, SysCardRam, SysCardBoard,
                SysCardSecurity, SysCardGpu, SysCardDrives, SysCardNetwork, SysCardBattery
            })
            {
                systemCard.ClearValue(ToolkitControls.SettingsCard.HeaderProperty);
                systemCard.ClearValue(ToolkitControls.SettingsCard.DescriptionProperty);
                systemCard.ContentAlignment = ToolkitControls.ContentAlignment.Vertical;
                systemCard.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            }

            // Alle 26 Feldbezeichnungen auf der Systeminfo-Seite in einem
            // Rutsch übersetzen. Direkter Feldzugriff statt FindName() - so
            // schlägt es beim Kompilieren fehl, falls ein Name nicht mehr
            // stimmt, statt zur Laufzeit still zu nichts zu tun.
            var sysLabels = new[]
            {
                SysLbl01, SysLbl02, SysLbl03, SysLbl04, SysLbl05, SysLbl06, SysLbl07,
                SysLbl08, SysLbl09, SysLbl10, SysLbl11, SysLbl12, SysLbl13, SysLbl14,
                SysLbl15, SysLbl16, SysLbl17, SysLbl18, SysLbl19, SysLbl20, SysLbl21,
                SysLbl22, SysLbl23, SysLbl24, SysLbl25, SysLbl26
            };
            for (int i = 0; i < sysLabels.Length && i < Localization.SystemFieldLabels.Length; i++)
            {
                var (de, enText) = Localization.SystemFieldLabels[i];
                sysLabels[i].Text = Localization.CurrentLanguage == "en" ? enText : de;
            }

            // Winget: Action-Bar
            WingetSearchBox.PlaceholderText = Localization.T("Winget.SearchPlaceholder");
            ToolTipService.SetToolTip(RefreshButton, Localization.T("Common.Refresh"));
            StartUpdateButton.Content = Localization.T("Winget.StartUpdate");
            CancelUpdateButton.Content = Localization.T("Common.Cancel");
            UpdateUpdateChannelUi();
            ToolTipService.SetToolTip(UpdateChannelButton,
                Localization.T("App.ChangeUpdateChannelInSettings"));

            // Storage: Action-Bar
            StorageRefreshButton.Content = new FontIcon { Glyph = "\uE72C" };
            ToolTipService.SetToolTip(StorageRefreshButton, Localization.T("Common.Refresh"));
            StorageDeleteSelectedButton.Content = Localization.T("Storage.DeleteSelected");

            // Deinstaller: Action-Bar
            UninstallSearchBox.PlaceholderText = Localization.T("Uninstall.SearchPlaceholder");
            UninstallRefreshButton.Content = new FontIcon { Glyph = "\uE72C" };
            UninstallExportButton.Content = Localization.T("Uninstall.ExportList");
            UninstallSelectedButton.Content = Localization.T("Uninstall.Selected");
            UninstallExportTxtItem.Text = Localization.T("Uninstall.ExportTxt");
            UninstallExportCsvCommaItem.Text = Localization.T("Uninstall.ExportCsvComma");
            UninstallExportCsvSemicolonItem.Text = Localization.T("Uninstall.ExportCsvSemicolon");
            PcTransferExportItem.Text = Localization.T("Transfer.ExportButton");
            PcTransferImportItem.Text = Localization.T("Transfer.ImportButton");
            ToolTipService.SetToolTip(UninstallRefreshButton, Localization.T("Common.Refresh"));
            ToolTipService.SetToolTip(WingetSelectAllButton,
                Localization.T("App.SelectOrDeselectAllVisible"));
            UpdateWingetSelectAllAppearance();
            // Sonst stünde bis zum Ende der ersten Suche der deutsche Text aus der XAML-Datei da.
            UpdateStorageSelectionSummary();
            ToolTipService.SetToolTip(StorageSelectAllButton,
                Localization.T("App.SelectAllCleanupCategories"));
            ToolTipService.SetToolTip(StorageDeleteSelectedButton,
                Localization.T("App.DeleteSelectedFiles"));

            ApplyHistoryLanguage();
            HistoryExportTextItem.Text = Localization.T("History.ExportText");
            HistoryExportSystemItem.Text = Localization.T("History.ExportSystem");
            PcReportItem.Text = Localization.T("Report.MenuItem");
            PcReportButton.Content = Localization.T("Report.Title");
            StorageGrowthHeadingText.Text = Localization.T("Changes.StorageGrowth");
            StorageGrowthDescriptionText.Text = Localization.T("Changes.StorageGrowthDescription");
            ToolTipService.SetToolTip(StatCardCpu, Localization.T("App.CurrentCPUUsageInPercent"));
            ToolTipService.SetToolTip(StatCardRam, Localization.T("App.CurrentRAMUsageUsedTotal"));
            ToolTipService.SetToolTip(StatCardGpu, Localization.T("App.CurrentGPUUsageIfSupported"));
            ToolTipService.SetToolTip(StatCardSecurity, Localization.T("App.StatusOfWindowsDefenderAnd"));
            ToolTipService.SetToolTip(StatCardUpdates, Localization.T("App.OpenProgramUpdates"));
            ToolTipService.SetToolTip(DashCardDisk, Localization.T("App.OpenFileCleanup"));
            foreach (var (button, key) in _cardButtons) AutomationProperties.SetName(button, Localization.T(key));

            // Große Seiten-Überschrift neu setzen, falls schon eine Seite aktiv ist
            PageTitle.Text = GetPageHeadline(_currentPageKey);
            ShowPageTabs(_currentPageKey);

            // BUGFIX: Diese Werte werden mit dynamischem Text befüllt (nicht nur
            // die Labels daneben) - ohne diesen Refresh blieben sie beim
            // Sprachwechsel in der ursprünglichen Sprache stehen, obwohl die
            // Beschriftungen daneben schon übersetzt waren.
            UpdateDashboardDisk();

            UpdateDashboardStatusSummary();
        }

#if DEBUG
        private void RunUiLanguageSmokeTest()
        {
            string originalLanguage = Localization.CurrentLanguage;
            try
            {
                Localization.CurrentLanguage = "en";
                ApplyLanguage();
                Debug.Assert(LblNavSystem.Text == "System Info");
                Debug.Assert(LblNavHistory.Text == "History");
                Debug.Assert(GetPageHint("Autostart").StartsWith("Programs", StringComparison.Ordinal));
                Debug.Assert(HistorySearchBox.PlaceholderText == "Search history...");

                Localization.CurrentLanguage = "de";
                ApplyLanguage();
                Debug.Assert(LblNavSystem.Text == "Systeminfo");
                Debug.Assert(LblNavHistory.Text == "Verlauf");
                Debug.Assert(GetPageHint("Autostart").StartsWith("Programme", StringComparison.Ordinal));
                Debug.Assert(HistorySearchBox.PlaceholderText == "Verlauf durchsuchen...");
            }
            finally
            {
                Localization.CurrentLanguage = originalLanguage;
                ApplyLanguage();
            }
        }
#endif

        // Baut alle Seiten, die schon Daten geladen haben, mit der neuen
        // Sprache neu auf - vorher blieben z.B. Systeminfo-Werte, Winget-Liste,
        // Storage-Kategorien und Deinstaller-Karten in der alten Sprache
        // stehen, bis man die Seite manuell neu geladen hat.
        private void RefreshLoadedPagesForLanguageChange()
        {
            if (_cachedSnapshot != null || _isLoadingSnapshot)
                RequestSystemInfoLanguageRefresh();

            if (_cachedPackages != null)
            {
                RenderWingetPackages(_cachedPackages);
            }

            ResetDuplicatesSectionForLanguage();
            ResetDiskUsageSectionForLanguage();
            _storageScannedUtc = default;
            if (_currentPageKey == "Storage") _ = LoadStorage();
            else if (_currentPageKey == "DiskUsage") ShowDiskUsage();
            else if (_currentPageKey == "Duplicates") ShowDuplicates();
            else if (_currentPageKey == "History") RenderHistoryPage();

            // Ist die Seite gerade nicht offen, baut das nächste Öffnen sie neu auf.
            if (_currentPageKey == "Uninstall")
            {
                _ = LoadInstalledPrograms();
            }

            if (_currentPageKey == "Performance")
            {
                _ = AnalyzePerformanceAsync();
            }
            else if (_currentPageKey == "Processes")
            {
                RenderProcessItems();
            }
            else if (_currentPageKey == "Autostart")
            {
                _ = ObserveBackgroundTaskAsync(RenderAutostartPageAsync(), "Autostart in neuer Sprache anzeigen");
            }
            else if (_currentPageKey is "Internet" or "Privacy")
            {
                _ = ObserveBackgroundTaskAsync(_pages[_currentPageKey].Load(), "Seite in neuer Sprache anzeigen");
            }
            else if (_currentPageKey == "Undo")
            {
                _ = ObserveBackgroundTaskAsync(RenderUndoPageAsync(), "Rückgängig in neuer Sprache anzeigen");
            }
            else if (_currentPageKey == "Changes")
            {
                RenderPcChanges();
            }
        }
    }
}
