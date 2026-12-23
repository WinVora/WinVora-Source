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
        private async Task LoadSystemSnapshotIfNeededAsync(string loadingText, string errorPrefix)
        {
            bool needsFullSnapshot = _currentPageKey == "System";
            if (_cachedSnapshot != null && (!needsFullSnapshot || _fullSystemSnapshotLoaded))
            {
                ApplySnapshot(_cachedSnapshot);
                StartLiveUsageTimer();
                return;
            }

            if (_isLoadingSnapshot)
                return;

            _isLoadingSnapshot = true;
            PageSubtitle.Text = loadingText;
            UpdatesLoadingRing.IsActive = true;
            UpdatesLoadingRing.Visibility = Visibility.Visible;

            try
            {
                _cachedSnapshot = needsFullSnapshot
                    ? await EnsureFullSystemSnapshotAsync(_startupCancellation.Token)
                    : await SystemInfoProvider.GetDashboardSnapshotAsync(_startupCancellation.Token);
                _fullSystemSnapshotLoaded = needsFullSnapshot;
                ApplySnapshot(_cachedSnapshot);
                // Inzwischen kann eine andere Seite mit eigenem Untertitel offen sein.
                if (_currentPageKey == "Übersicht") PageSubtitle.Text = GetPageHint(_currentPageKey);
                StartLiveUsageTimer();
                // Ein neuer Stand enthält noch keine Sicherheitsdetails. Ist der
                // Bereich bereits aufgeklappt, müssen sie erneut geladen werden.
                _securityDetailsLoaded = false;
                if (needsFullSnapshot && SecurityExpander.IsExpanded) _ = LoadSecurityDetailsAsync();
            }
            catch (Exception ex)
            {
                PageSubtitle.Text = $"{errorPrefix}: {ex.Message}";
                Logger.LogError("LoadSystemSnapshotIfNeededAsync", ex);
            }
            finally
            {
                _isLoadingSnapshot = false;
                UpdatesLoadingRing.IsActive = false;
                UpdatesLoadingRing.Visibility = Visibility.Collapsed;
            }
        }

        private async Task<SystemInfoSnapshot> EnsureFullSystemSnapshotAsync(CancellationToken cancellationToken)
        {
            if (_cachedSnapshot != null && _fullSystemSnapshotLoaded)
                return _cachedSnapshot;

            _cachedSnapshot = await SystemInfoProvider.GetFullSnapshotAsync(cancellationToken);
            _fullSystemSnapshotLoaded = true;
            return _cachedSnapshot;
        }

        private async Task LoadSecurityDetailsAsync()
        {
            if (_securityDetailsLoaded || _securityDetailsLoading || _cachedSnapshot == null) return;
            _securityDetailsLoading = true;
            var snapshot = _cachedSnapshot;
            bool en = Localization.CurrentLanguage == "en";
            SecurityDetailsLoadingText.Text = en ? "Checking security details..." : "Sicherheitsdetails werden geprüft...";
            AutomationProperties.SetName(SecurityDetailsLoadingPanel, SecurityDetailsLoadingText.Text);
            SecurityDetailsGrid.Opacity = 0.25;
            SecurityDetailsLoadingPanel.Visibility = Visibility.Visible;
            try
            {
                await StartupPerformanceTracker.MeasureAsync("Sicherheitsdetails", () =>
                    SystemInfoProvider.RefreshSectionAsync(
                        snapshot, SystemInfoSection.Security, _startupCancellation.Token));
                if (ReferenceEquals(snapshot, _cachedSnapshot))
                {
                    _securityDetailsLoaded = true;
                    if (_currentPageKey == "System") ApplySnapshot(snapshot);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Logger.LogError("Sicherheitsdetails laden", ex); }
            finally
            {
                _securityDetailsLoading = false;
                SecurityDetailsLoadingPanel.Visibility = Visibility.Collapsed;
                SecurityDetailsGrid.Opacity = 1;
            }

            // Während des Ladens wurde der Systemstand ersetzt: Details für den neuen Stand holen.
            if (!ReferenceEquals(snapshot, _cachedSnapshot) && _cachedSnapshot != null &&
                SecurityExpander.IsExpanded && !_startupCancellation.IsCancellationRequested)
                await LoadSecurityDetailsAsync();
        }

        // BUGFIX: Der Systeminfo-Snapshot wurde einmal geladen und danach nie
        // wieder aktualisiert (außer den Live-Werten für CPU/RAM). Neue Laufwerke,
        // Netzwerkänderungen usw. wurden erst nach einem App-Neustart sichtbar.
        private async void RefreshSystemInfo_Click(object sender, RoutedEventArgs e)
        {
            if (_cachedSnapshot == null)
            {
                await LoadSystemSnapshotIfNeededAsync("Wird aktualisiert...", "Fehler beim Aktualisieren der Systeminfos");
                return;
            }

            var openSections = new List<SystemInfoSection>();
            if (DeviceExpander.IsExpanded) openSections.Add(SystemInfoSection.Device);
            if (OsExpander.IsExpanded) openSections.Add(SystemInfoSection.OperatingSystem);
            if (CpuExpander.IsExpanded) openSections.Add(SystemInfoSection.Cpu);
            if (RamExpander.IsExpanded) openSections.Add(SystemInfoSection.Ram);
            if (BoardExpander.IsExpanded) openSections.Add(SystemInfoSection.Board);
            if (SecurityExpander.IsExpanded) openSections.Add(SystemInfoSection.Security);
            if (GpuExpander.IsExpanded) openSections.Add(SystemInfoSection.Gpu);
            if (DrivesExpander.IsExpanded) openSections.Add(SystemInfoSection.Drives);
            if (NetworkExpander.IsExpanded) openSections.Add(SystemInfoSection.Network);
            if (BatteryExpander.IsExpanded) openSections.Add(SystemInfoSection.Battery);

            if (openSections.Count == 0)
            {
                ShowInfo(Localization.CurrentLanguage == "en"
                    ? "Open a system information category first."
                    : "Öffne zuerst eine Systeminfo-Kategorie.");
                return;
            }

            RefreshSystemInfoButton.IsEnabled = false;
            PageSubtitle.Text = Localization.CurrentLanguage == "en" ? "Refreshing open categories..." : "Geöffnete Kategorien werden aktualisiert...";
            try
            {
                await Task.WhenAll(openSections.Select(section => SystemInfoProvider.RefreshSectionAsync(
                    _cachedSnapshot, section, _startupCancellation.Token)));
                ApplySnapshot(_cachedSnapshot);
            }
            catch (Exception ex)
            {
                Logger.LogError("Geöffnete Systeminfo-Kategorien aktualisieren", ex);
                ShowInfo(ex.Message, InfoBarSeverity.Error);
            }
            finally { RefreshSystemInfoButton.IsEnabled = true; }
        }

        private void ExpandAllSystem_Click(object sender, RoutedEventArgs e)
        {
            SetSystemExpanders(true);
        }

        private void CollapseAllSystem_Click(object sender, RoutedEventArgs e)
        {
            SetSystemExpanders(false);
        }

        private void SetSystemExpanders(bool isExpanded)
        {
            DeviceExpander.IsExpanded = isExpanded;
            OsExpander.IsExpanded = isExpanded;
            CpuExpander.IsExpanded = isExpanded;
            RamExpander.IsExpanded = isExpanded;
            BoardExpander.IsExpanded = isExpanded;
            SecurityExpander.IsExpanded = isExpanded;
            GpuExpander.IsExpanded = isExpanded;
            DrivesExpander.IsExpanded = isExpanded;
            NetworkExpander.IsExpanded = isExpanded;
            BatteryExpander.IsExpanded = isExpanded;
        }
    }
}
