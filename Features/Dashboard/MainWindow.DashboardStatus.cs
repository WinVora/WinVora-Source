using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ToolkitControls = CommunityToolkit.WinUI.Controls;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private DashboardNextStep _dashboardNextStep;

        private void RefreshDashboardWidgets()
        {
            UpdateDashboardDisk();
            UpdateDashboardStatusSummary();
        }

        private void ScheduleDashboardRefresh()
        {
            _dashboardRefreshDebounce?.Cancel();
            _dashboardRefreshDebounce?.Dispose();
            var cancellation = _dashboardRefreshDebounce = new CancellationTokenSource();
            _ = RefreshDashboardAfterDelayAsync(cancellation);
        }

        private async Task RefreshDashboardAfterDelayAsync(CancellationTokenSource owner)
        {
            try
            {
                await Task.Delay(300, owner.Token);
                RefreshDashboardWidgets();
            }
            catch (OperationCanceledException)
            {
                // Eine neuere Änderung übernimmt die Aktualisierung.
            }
            catch (Exception ex)
            {
                Logger.LogError("Dashboard-Aktualisierung", ex);
            }
            finally
            {
                if (ReferenceEquals(_dashboardRefreshDebounce, owner))
                {
                    _dashboardRefreshDebounce = null;
                    owner.Dispose();
                }
            }
        }

        // Wird nach dem initialen Laden UND jedes Mal aufgerufen, wenn sich
        // die Winget-Paketliste ändert (Refresh auf der Apps-Seite).
        private void UpdateDashboardStatusSummary()
        {
            // Ohne erfolgreiche Prüfung darf hier nicht "Keine Updates" stehen.
            int? knownUpdateCount = GetVisibleUpdateCount();
            bool updatesUnknown = knownUpdateCount == null;
            int updateCount = knownUpdateCount ?? 0;
            string unknownUpdatesText = _isLoadingWinget
                ? Localization.T("Dashboard.CheckingUpdates")
                : Localization.T("Dashboard.UpdatesNotChecked");
            bool securityOk = _securityHealthState == SecurityHealthState.Active;
            bool securityUnknown = _securityHealthState == SecurityHealthState.Unknown;

            var green = new SolidColorBrush(GetHealthyStatusColor());
            var yellow = (SolidColorBrush)RootGrid.Resources["AppWarningBrush"];
            var gray = (SolidColorBrush)RootGrid.Resources["AppNeutralStatusBrush"];
            var drive = _cachedSnapshot?.Drives?.FirstOrDefault();
            bool lowSpace = drive != null && DashboardStatusEvaluator.IsLowSpace(drive.FreeBytes, drive.TotalBytes);
            DashboardStatus status = DashboardStatusEvaluator.Evaluate(
                knownUpdateCount, _isLoadingWinget, _securityHealthState, lowSpace);
            DashOverallBadgeText.Text = Localization.F(status.TitleKey, updateCount);
            DashStatusIcon.Glyph = status.Level switch
            {
                DashboardStatusLevel.Good => "\uE73E",
                DashboardStatusLevel.Warning => status.NextStep == DashboardNextStep.ShowUpdates ? "\uE896" : "\uE7BA",
                _ => "\uE946"
            };
            DashStatusIcon.Foreground = status.Level switch
            {
                DashboardStatusLevel.Good => green,
                DashboardStatusLevel.Warning => yellow,
                _ => gray
            };

            // Die Überschrift nennt schon den wichtigsten Punkt, hier stehen die übrigen.
            var details = new List<string>();
            if (status.NextStep != DashboardNextStep.ShowUpdates && status.NextStep != DashboardNextStep.CheckUpdates &&
                status.TitleKey != "Dash.CheckingUpdatesStatus")
                details.Add(updatesUnknown
                    ? unknownUpdatesText
                    : updateCount == 0
                        ? Localization.T("Dash.DetailNoUpdates")
                        : Localization.F(updateCount == 1 ? "Dash.TitleOneUpdate" : "Dash.TitleUpdates", updateCount));
            if (status.NextStep != DashboardNextStep.ShowSecurity)
                details.Add(Localization.T(securityOk ? "Dash.DetailSecurityActive" : "Dash.TitleSecurityUnknown"));
            if (drive != null) details.Add(Localization.F("Dash.DetailFree", drive.FreeSpace));
            DashOverallStatusText.Text = string.Join("  ·  ", details);

            _dashboardNextStep = status.NextStep;
            DashStatusActionButton.Visibility = status.NextStep == DashboardNextStep.None ? Visibility.Collapsed : Visibility.Visible;
            DashStatusActionButton.Content = status.NextStep switch
            {
                DashboardNextStep.ShowUpdates => Localization.T("Dash.ActionUpdates"),
                DashboardNextStep.CheckUpdates => Localization.T("Dash.ActionCheck"),
                DashboardNextStep.ShowSecurity => Localization.T("Dash.ActionSecurity"),
                DashboardNextStep.FreeSpace => Localization.T("Dash.ActionSpace"),
                _ => null
            };
        }

        private void DashStatusAction_Click(object sender, RoutedEventArgs e)
        {
            switch (_dashboardNextStep)
            {
                // Die Updates-Seite prüft beim Öffnen selbst, wenn noch kein Ergebnis vorliegt.
                case DashboardNextStep.ShowUpdates:
                case DashboardNextStep.CheckUpdates:
                    OpenPage("Updates");
                    break;
                case DashboardNextStep.ShowSecurity:
                    ShowSecurityDetails();
                    break;
                case DashboardNextStep.FreeSpace:
                    OpenPage("Storage");
                    break;
            }
        }

        private void UpdateDashboardDisk()
        {
            var drive = _cachedSnapshot?.Drives?.FirstOrDefault();
            DashDiskText.Text = drive != null
                ? Localization.F("Dash.DiskFreeOf", drive.FreeSpace, drive.TotalSize)
                : Localization.T("Dash.NotAvailable");
            bool hasSize = drive is { TotalBytes: > 0 };
            DashDiskBar.Visibility = DashDiskUsedText.Visibility = hasSize ? Visibility.Visible : Visibility.Collapsed;
            if (!hasSize) return;
            double used = DashboardStatusEvaluator.UsedPercent(drive!.FreeBytes, drive.TotalBytes);
            DashDiskBar.Value = used;
            DashDiskBar.Foreground = (SolidColorBrush)RootGrid.Resources[
                DashboardStatusEvaluator.IsLowSpace(drive.FreeBytes, drive.TotalBytes) ? "AppWarningBrush" : "AppAccentBrush"];
            DashDiskUsedText.Text = Localization.F("Dash.DiskUsed", used);
        }
    }
}
