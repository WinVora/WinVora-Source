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
        private RingState[] _dashboardChecks = [RingState.Unknown, RingState.Unknown, RingState.Unknown];
        private bool _dashboardAlarm;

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

            var drive = _cachedSnapshot?.Drives?.FirstOrDefault();
            bool lowSpace = drive != null && DashboardStatusEvaluator.IsLowSpace(drive.FreeBytes, drive.TotalBytes);
            DashboardStatus status = DashboardStatusEvaluator.Evaluate(
                knownUpdateCount, _isLoadingWinget, _securityHealthState, lowSpace);
            DashOverallBadgeText.Text = Localization.F(status.TitleKey, updateCount);
            RingState[] checks =
            [
                updatesUnknown ? RingState.Unknown : updateCount == 0 ? RingState.Good : RingState.Attention,
                securityUnknown ? RingState.Unknown : securityOk ? RingState.Good : RingState.Attention,
                drive == null ? RingState.Unknown : lowSpace ? RingState.Attention : RingState.Good
            ];
            _dashboardChecks = checks;
            _dashboardAlarm = checks[1] == RingState.Attention || checks[2] == RingState.Attention;
            DashRing.Update(checks, _dashboardAlarm);
            DashRingText.Text = $"{checks.Count(check => check == RingState.Good)}/{checks.Length}";
            DashRingLabel.Text = Localization.T("Dash.RingLabel");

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
            // Die Liste daneben nennt schon jeden Wert, ein Satz genügt hier.
            DashOverallStatusText.Text = checks.All(check => check == RingState.Good) ? Localization.T("Dash.AllChecked")
                : checks.Count(check => check == RingState.Good) == checks.Length - 1 && checks.Contains(RingState.Attention) ? Localization.T("Dash.RestGood")
                : string.Join("  ·  ", details);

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
            _refreshTrayPanel?.Invoke();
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
                ? Localization.F("Dash.DetailFree", drive.FreeSpace)
                : Localization.T("Dash.NotAvailable");
            bool hasSize = drive is { TotalBytes: > 0 };
            DashDiskUsedText.Visibility = hasSize ? Visibility.Visible : Visibility.Collapsed;
            if (!hasSize) return;
            double used = DashboardStatusEvaluator.UsedPercent(drive!.FreeBytes, drive.TotalBytes);
            DashDiskUsedText.Text = Localization.F("Dash.DiskUsed", used);
        }
    }
}
