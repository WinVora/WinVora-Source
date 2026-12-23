using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private InfoBar? _driveWarningBar;
        private IReadOnlyList<DriveHealth> _driveHealth = Array.Empty<DriveHealth>();

        internal static string DescribeDriveIssue(DriveIssue issue, DriveHealth drive) => issue switch
        {
            DriveIssue.FailurePredicted => Localization.T("Drive.IssueFailure"),
            DriveIssue.ReadOnly => Localization.T("Drive.IssueReadOnly"),
            DriveIssue.SpareLow => Localization.T("Drive.IssueSpare"),
            DriveIssue.Worn => Localization.F("Drive.IssueWorn", drive.RemainingLife ?? 0),
            DriveIssue.Hot => drive.Temperature is { } temperature
                ? Localization.F("Drive.IssueHot", temperature)
                : Localization.T("Drive.IssueHotUnknown"),
            DriveIssue.WindowsWarning => Localization.T("Drive.IssueWindows"),
            _ => ""
        };

        // Einmal nach dem Start, danach mit jeder Systeminfo-Aktualisierung.
        private async Task RefreshDriveWarningAsync()
        {
            _driveHealth = await Task.Run(DriveHealthService.Read);
            if (_startupCancellation.IsCancellationRequested) return;
            ShowDriveWarning();
        }

        private void ShowDriveWarning()
        {
            var problems = _driveHealth.Select(drive => (Drive: drive, Result: DriveHealthEvaluator.Evaluate(drive)))
                .Where(item => item.Result.State is DriveHealthState.Warning or DriveHealthState.Critical)
                .OrderByDescending(item => item.Result.State).ToList();
            if (problems.Count == 0)
            {
                if (_driveWarningBar != null) _driveWarningBar.IsOpen = false;
                return;
            }
            if (_driveWarningBar == null)
            {
                _driveWarningBar = new InfoBar { IsClosable = true };
                OverviewPanel.Children.Insert(0, _driveWarningBar);
            }
            _driveWarningBar.Severity = problems[0].Result.State == DriveHealthState.Critical
                ? InfoBarSeverity.Error : InfoBarSeverity.Warning;
            _driveWarningBar.Title = Localization.T("Drive.WarningTitle");
            _driveWarningBar.Message = string.Join("\n", problems.Select(item =>
                $"{item.Drive.Name}: {DescribeDriveIssue(item.Result.Issue, item.Drive)}"));
            var details = new Button { Content = Localization.T("Drive.Details") };
            details.Click += (_, __) =>
            {
                DrivesExpander.IsExpanded = true;
                System_Click(this, new RoutedEventArgs());
            };
            _driveWarningBar.ActionButton = details;
            _driveWarningBar.IsOpen = true;
        }

        private Border CreateDriveHealthCard(DriveHealth drive)
        {
            var muted = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"];
            var (state, issue) = DriveHealthEvaluator.Evaluate(drive);
            string stateText = Localization.T($"Drive.State{state}");

            var badge = CommonUiBuilder.CreateStatusBadge(stateText, state != DriveHealthState.Healthy, RootGrid.Resources);
            if (state is DriveHealthState.Unknown or DriveHealthState.Critical && badge.Child is TextBlock badgeText)
                badgeText.Foreground = (SolidColorBrush)RootGrid.Resources[
                    state == DriveHealthState.Critical ? "AppErrorBrush" : "AppMutedForegroundBrush"];
            if (state == DriveHealthState.Unknown) badge.Background = (SolidColorBrush)RootGrid.Resources["AppOverlay18"];
            badge.VerticalAlignment = VerticalAlignment.Top;

            var header = new Grid { ColumnSpacing = UiMetrics.SpaceMd };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var names = new StackPanel { Spacing = 2 };
            names.Children.Add(new TextBlock
            {
                Text = string.IsNullOrEmpty(drive.Name) ? Localization.F("Drive.Number", drive.Number) : drive.Name,
                FontSize = 15,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap
            });
            names.Children.Add(new TextBlock
            {
                Text = string.Join(" · ", new[] { drive.Kind, StorageService.FormatBytes(drive.SizeBytes) }.Where(text => text.Length > 0)),
                FontSize = 12,
                Foreground = muted
            });
            header.Children.Add(names);
            Grid.SetColumn(badge, 1);
            header.Children.Add(badge);

            string unavailable = Localization.T("Drive.NotAvailable");
            var values = new (string Key, string? Value)[]
            {
                ("Drive.Temperature", drive.Temperature is { } temperature ? $"{temperature:0} °C" : null),
                ("Drive.Life", drive.RemainingLife is { } life ? $"{life:0} %" : null),
                ("Drive.Wear", drive.UsedPercent is { } used ? $"{used:0} %" : null),
                ("Drive.Hours", drive.PowerOnHours is { } hours ? $"{hours:N0} h" : null)
            };
            var grid = new Grid { ColumnSpacing = UiMetrics.SpaceLg, RowSpacing = UiMetrics.SpaceSm };
            for (int index = 0; index < values.Length; index++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var cell = new StackPanel { Spacing = 2 };
                cell.Children.Add(new TextBlock { Text = Localization.T(values[index].Key), FontSize = 12, Foreground = muted, TextWrapping = TextWrapping.Wrap });
                cell.Children.Add(new TextBlock
                {
                    Text = values[index].Value ?? unavailable,
                    FontSize = values[index].Value == null ? 13 : 16,
                    FontWeight = values[index].Value == null ? Microsoft.UI.Text.FontWeights.Normal : Microsoft.UI.Text.FontWeights.SemiBold,
                    Foreground = values[index].Value == null ? muted : (SolidColorBrush)RootGrid.Resources["AppForegroundBrush"],
                    TextWrapping = TextWrapping.Wrap
                });
                Grid.SetColumn(cell, index);
                grid.Children.Add(cell);
            }

            var content = new StackPanel { Spacing = UiMetrics.SpaceMd };
            content.Children.Add(header);
            if (issue != DriveIssue.None)
                content.Children.Add(new TextBlock
                {
                    Text = DescribeDriveIssue(issue, drive),
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = (SolidColorBrush)RootGrid.Resources[state == DriveHealthState.Critical ? "AppErrorBrush" : "AppWarningBrush"]
                });
            content.Children.Add(grid);
            var card = new Border
            {
                CornerRadius = new CornerRadius(UiMetrics.ControlRadius),
                Padding = new Thickness(UiMetrics.CompactCardPadding),
                Background = (SolidColorBrush)RootGrid.Resources["AppOverlay10"],
                Child = content
            };
            AutomationProperties.SetName(card, $"{drive.Name}, {stateText}");
            return card;
        }
    }
}
