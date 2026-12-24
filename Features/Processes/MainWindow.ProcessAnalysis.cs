using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System.Diagnostics;

namespace WinVora;

public sealed partial class MainWindow
{
    private readonly ProcessAnalysisService _processAnalysisService = new();
    private CancellationTokenSource? _processAnalysisCancellation;
    private Task? _processLiveLoopTask;
    private IReadOnlyList<ProcessUsageItem> _processItems = Array.Empty<ProcessUsageItem>();
    private bool _processLivePaused;
    private bool _processRefreshRunning;
    private readonly HashSet<string> _expandedProcessGroups = new(StringComparer.OrdinalIgnoreCase);

    private async Task StartProcessAnalysisAsync()
    {
        StopProcessAnalysis();
        _processAnalysisService.ResetBaseline();
        _processAnalysisCancellation = CancellationTokenSource.CreateLinkedTokenSource(_startupCancellation.Token);
        CancellationToken token = _processAnalysisCancellation.Token;
        _processLivePaused = false;
        ApplyProcessLanguage();
        await RefreshProcessesAsync(warmup: true, token);
        if (!token.IsCancellationRequested && _currentPageKey == "Processes")
            _processLiveLoopTask = RunProcessLiveLoopAsync(token);
    }

    private async Task RunProcessLiveLoopAsync(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(2), token);
                if (!_processLivePaused && _currentPageKey == "Processes" && !IsProcessListUsedByKeyboard())
                    await RefreshProcessesAsync(warmup: false, token, live: true);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Navigation und Fensterschließen beenden die Live-Messung erwartungsgemäß.
        }
        catch (Exception ex)
        {
            Logger.LogError("Live-Prozessanalyse", ex);
            if (_currentPageKey == "Processes")
                ShowInfo(Localization.T("Processes.LoadFailed"), InfoBarSeverity.Error);
        }
    }

    // Jede Messung baut die Karten neu. Wer gerade mit der Tastatur in der Liste ist,
    // verlöre dabei seinen Platz. Die Live-Anzeige wartet deshalb so lange. Das gilt auch
    // bei offenen Prozessdetails, denn danach geht der Fokus zurück auf den Knopf der Karte.
    private bool IsProcessListUsedByKeyboard()
    {
        if (_processDetailsOpen) return true;
        if (ProcessesListPanel.XamlRoot == null ||
            Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(ProcessesListPanel.XamlRoot)
                is not Control { FocusState: FocusState.Keyboard } focused) return false;
        for (DependencyObject? element = focused; element != null; element = VisualTreeHelper.GetParent(element))
            if (ReferenceEquals(element, ProcessesListPanel)) return true;
        return false;
    }

    private async Task RefreshProcessesAsync(bool warmup, CancellationToken token, bool live = false)
    {
        if (_processRefreshRunning) return;
        _processRefreshRunning = true;
        // Ein gesperrter Knopf verlöre den Tastaturfokus, deshalb nicht bei jeder Live-Messung.
        if (!live) ProcessesRefreshButton.IsEnabled = false;
        try
        {
            if (_processItems.Count == 0)
            {
                ProcessesSummaryText.Text = Localization.T("Processes.Loading");
                ProcessesListPanel.Children.Clear();
                ProcessesListPanel.Children.Add(LoadingStateUiBuilder.Create(
                    RootGrid.Resources, 4, FullMotion));
            }

            IReadOnlyList<ProcessUsageItem> result = warmup
                ? await _processAnalysisService.CaptureWithWarmupAsync(token)
                : await _processAnalysisService.CaptureAsync(token);
            if (token.IsCancellationRequested || _currentPageKey != "Processes") return;
            if (live && IsProcessListUsedByKeyboard()) return;
            _processItems = result;
            RenderProcessItems();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            Logger.LogError("Prozessanalyse aktualisieren", ex);
            if (_currentPageKey == "Processes")
            {
                ProcessesSummaryText.Text = Localization.T("Processes.LoadFailed");
                ProcessesListPanel.Children.Clear();
                ProcessesListPanel.Children.Add(MakeEmptyState(
                    "\uEA39",
                    Localization.T("Processes.LoadFailed"),
                    Localization.T("Processes.EmptyDetail"),
                    Localization.T("Processes.Refresh"),
                    () => RefreshProcessesAsync(false, token)));
            }
        }
        finally
        {
            _processRefreshRunning = false;
            ProcessesRefreshButton.IsEnabled = true;
        }
    }

    private void RenderProcessItems()
    {
        string query = ProcessesSearchBox.Text.Trim();
        IEnumerable<ProcessUsageItem> filtered = _processItems;
        if (!string.IsNullOrWhiteSpace(query))
            filtered = filtered.Where(item => item.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                                              item.ProcessId.ToString().Contains(query, StringComparison.Ordinal));

        string sort = (ProcessesSortBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Activity";
        List<ProcessGroup> groups = ProcessGroup.Create(filtered, sort);
        List<ProcessGroup> visible = groups.Take(string.IsNullOrWhiteSpace(query) ? 50 : 100).ToList();
        int notable = _processItems.Count(item => item.AttentionLevel != ProcessAttentionLevel.Normal);
        ProcessesSummaryText.Text = Localization.F("Processes.Summary",
            groups.Count, _processItems.Count, notable, DateTime.Now.ToString("T"));
        ProcessesListPanel.Children.Clear();
        if (visible.Count == 0)
        {
            ProcessesListPanel.Children.Add(MakeEmptyState(
                "\uE721",
                Localization.T("Processes.EmptyTitle"),
                Localization.T("Processes.EmptyDetail")));
            return;
        }

        ProcessesListPanel.Children.Add(CreateProcessColumns());
        foreach (ProcessGroup group in visible)
        {
            ProcessesListPanel.Children.Add(CreateProcessRow(group.Total, group.Items.Count));
            if (group.Items.Count > 1 && _expandedProcessGroups.Contains(group.Total.Name))
                foreach (ProcessUsageItem item in group.Items)
                    ProcessesListPanel.Children.Add(CreateProcessRow(item, 0));
        }
        ListGroup.Refresh(ProcessesListPanel);
    }

    private static readonly string[] ProcessColumns = ["Processes.Cpu", "Processes.Ram", "Processes.Disk", "Processes.Network"];

    // Kopfzeile und Zeilen teilen sich dieselben Spalten, damit die Werte untereinander stehen.
    private Grid CreateProcessGrid(FrameworkElement name, IReadOnlyList<string> values, FrameworkElement? action, bool heading)
    {
        var grid = new Grid { ColumnSpacing = UiMetrics.SpaceMd };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        double scale = Math.Min(1.5, _uiSettings.TextScaleFactor);
        foreach (double width in new[] { 62d, 82, 96, 92 }) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width * scale) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96 * scale) });
        grid.Children.Add(name);
        for (int index = 0; index < values.Count; index++)
        {
            var text = new TextBlock
            {
                Text = values[index],
                FontSize = heading ? 12 : 13,
                TextAlignment = TextAlignment.Right,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (heading) text.Foreground = (SolidColorBrush)RootGrid.Resources["AppFaintForegroundBrush"];
            Grid.SetColumn(text, index + 1);
            grid.Children.Add(text);
        }
        if (action != null)
        {
            Grid.SetColumn(action, 5);
            grid.Children.Add(action);
        }
        // Im schmalen Fenster bleiben Name, CPU und RAM lesbar.
        grid.SizeChanged += (_, args) =>
        {
            bool compact = args.NewSize.Width < 640 * scale;
            for (int column = 3; column <= 4; column++)
                grid.ColumnDefinitions[column].Width = new GridLength(compact ? 0 : (column == 3 ? 96 : 92) * scale);
        };
        return grid;
    }

    private Grid CreateProcessColumns()
    {
        Grid columns = CreateProcessGrid(new TextBlock
        {
            Text = Localization.T("Processes.Name"),
            FontSize = 12,
            Foreground = (SolidColorBrush)RootGrid.Resources["AppFaintForegroundBrush"]
        }, ProcessColumns.Select(Localization.T).ToList(), null, heading: true);
        columns.Margin = new Thickness(18, 4, 18, 6);
        return columns;
    }

    // groupSize 0 ist ein einzelner Prozess innerhalb einer aufgeklappten Gruppe.
    private Border CreateProcessRow(ProcessUsageItem item, int groupSize)
    {
        var name = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        if (groupSize == 0) name.Margin = new Thickness(UiMetrics.SpaceXl, 0, 0, 0);
        name.Children.Add(new TextBlock
        {
            Text = groupSize == 0 ? Localization.F("Processes.Pid", item.ProcessId) : item.Name,
            FontSize = groupSize == 0 ? 13 : 14,
            FontWeight = groupSize == 0 ? FontWeights.Normal : FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap
        });
        if (item.AttentionLevel != ProcessAttentionLevel.Normal)
            name.Children.Add(new TextBlock
            {
                Text = GetAttentionReason(item),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Foreground = (SolidColorBrush)RootGrid.Resources[
                    item.AttentionLevel == ProcessAttentionLevel.High ? "AppErrorBrush" : "AppWarningBrush"]
            });

        var button = new Button
        {
            Padding = new Thickness(10, 4, 10, 4),
            MinHeight = 32,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (groupSize > 1)
        {
            bool expanded = _expandedProcessGroups.Contains(item.Name);
            var label = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            label.Children.Add(new TextBlock { Text = groupSize.ToString() });
            label.Children.Add(new FontIcon { Glyph = expanded ? "\uE70E" : "\uE70D", FontSize = 11 });
            button.Content = label;
            string text = Localization.F(expanded ? "Processes.HideGroup" : "Processes.ShowGroup", groupSize, item.Name);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, text);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(button, $"ProcessGroup:{item.Name}");
            ToolTipService.SetToolTip(button, text);
            button.Click += (_, __) =>
            {
                FocusState focus = button.FocusState;
                if (!_expandedProcessGroups.Remove(item.Name)) _expandedProcessGroups.Add(item.Name);
                RenderProcessItems();
                FocusProcessGroup(item.Name, focus);
            };
        }
        else
        {
            button.Content = Localization.T("Processes.Details");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, $"{Localization.T("Processes.Details")}: {item.Name}");
            button.Click += async (_, __) => await ShowProcessDetailsAsync(item);
        }

        return new Border
        {
            Padding = new Thickness(18, 6, 18, 6),
            Background = (SolidColorBrush)RootGrid.Resources["AppCardSurfaceBrush"],
            Tag = groupSize > 1 ? button : null,
            Child = CreateProcessGrid(name,
            [
                $"{item.CpuPercent:0.0}%",
                StorageService.FormatBytes(item.WorkingSetBytes),
                $"{StorageService.FormatBytes((long)item.DiskBytesPerSecond)}/s",
                item.NetworkConnectionCount == 0 ? "–" : item.NetworkConnectionCount.ToString()
            ], button, heading: false)
        };
    }

    // Das Aufklappen baut die Liste neu. Der Fokus bleibt auf demselben Knopf.
    private void FocusProcessGroup(string name, FocusState state)
    {
        if (state == FocusState.Unfocused) return;
        foreach (Border row in ProcessesListPanel.Children.OfType<Border>())
            if (row.Tag is Button button &&
                Microsoft.UI.Xaml.Automation.AutomationProperties.GetAutomationId(button) == $"ProcessGroup:{name}")
                button.Focus(state);
    }

    private static string GetAttentionReason(ProcessUsageItem item)
    {
        var reasons = new List<string>();
        if (item.CpuPercent >= 15) reasons.Add(Localization.T("Processes.ReasonCpu"));
        if (item.WorkingSetBytes >= 1024L * 1024 * 1024) reasons.Add(Localization.T("Processes.ReasonRam"));
        if (item.DiskBytesPerSecond >= 10d * 1024 * 1024) reasons.Add(Localization.T("Processes.ReasonDisk"));
        if (item.NetworkConnectionCount >= 30) reasons.Add(Localization.T("Processes.ReasonNetwork"));
        return reasons.Count == 0 ? Localization.T("Processes.ReasonFallback") : string.Join(" · ", reasons);
    }

    private bool _processDetailsOpen;

    private async Task ShowProcessDetailsAsync(ProcessUsageItem item)
    {
        // Bei einem Doppelklick würden sonst zwei Dialoge gleichzeitig geöffnet.
        // WinUI erlaubt nur einen und beendet die App dabei mit einem Fehler.
        if (_processDetailsOpen) return;
        _processDetailsOpen = true;
        try { await ShowProcessDetailsCoreAsync(item); }
        finally { _processDetailsOpen = false; }
    }

    private async Task ShowProcessDetailsCoreAsync(ProcessUsageItem item)
    {
        CancellationToken token = _processAnalysisCancellation?.Token ?? _startupCancellation.Token;
        ProcessDetails? details;
        try
        {
            details = await ProcessAnalysisService.GetDetailsAsync(item.ProcessId, item.StartTimeUtcTicks, token);
        }
        catch (OperationCanceledException) { return; }
        if (details == null)
        {
            ShowInfo(Localization.T("Processes.DetailsUnavailable"), InfoBarSeverity.Warning);
            return;
        }

        // Bei großer Schrift brauchen die drei Knöpfe mehr Platz.
        double width = Math.Min(460 * _uiSettings.TextScaleFactor, Math.Max(280, RootGrid.ActualWidth - 120));
        var content = new StackPanel { Spacing = 10, MinWidth = width };
        AddDetailRow(content, "Processes.Name", details.Name);
        AddDetailRow(content, "Processes.Pid", details.ProcessId.ToString());
        AddDetailRow(content, "Processes.Publisher", details.Publisher);
        AddDetailRow(content, "Processes.Description", details.Description);
        AddDetailRow(content, "Processes.Version", details.ProductVersion);
        AddDetailRow(content, "Processes.Path", details.FilePath, selectable: true);

        var researchButton = new Button
        {
            Content = Localization.T("Processes.ResearchOnline"),
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 6, 0, 0)
        };
        researchButton.Click += async (_, __) => await ResearchProcessOnlineAsync(details);
        content.Children.Add(researchButton);

        var dialog = new ContentDialog
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = Localization.T("Processes.DetailsTitle"),
            Content = content,
            PrimaryButtonText = details.CanTerminate ? Localization.T("Processes.Terminate") : string.Empty,
            SecondaryButtonText = string.IsNullOrWhiteSpace(details.FilePath)
                ? string.Empty
                : Localization.T("Processes.OpenLocation"),
            CloseButtonText = Localization.T("Processes.Close"),
            DefaultButton = ContentDialogButton.Close
        };
        dialog.Resources["ContentDialogMaxWidth"] = Math.Max(548, width + 60);
        ContentDialogResult result = await dialog.ShowThemedAsync();
        if (result == ContentDialogResult.Secondary && details.FilePath is { Length: > 0 } path)
        {
            if (ExplorerService.SelectFile(path) != ExplorerOpenResult.Opened)
                ShowInfo(Localization.T("Processes.OpenFailed"), InfoBarSeverity.Warning);
            return;
        }
        if (result != ContentDialogResult.Primary) return;

        bool confirmed = await ConfirmAsync(
            Localization.T("Processes.TerminateConfirmTitle"),
            Localization.F("Processes.TerminateConfirmMessage", details.Name),
            Localization.T("Processes.Terminate"),
            respectDeleteConfirmationSetting: false);
        if (!confirmed) return;

        ProcessTerminationResult termination = await ProcessAnalysisService.TerminateAsync(details, token);
        string key = termination switch
        {
            ProcessTerminationResult.Terminated => "Processes.Terminated",
            ProcessTerminationResult.AlreadyExited => "Processes.AlreadyExited",
            ProcessTerminationResult.IdentityChanged => "Processes.IdentityChanged",
            ProcessTerminationResult.Protected => "Processes.Protected",
            ProcessTerminationResult.AccessDenied => "Processes.AccessDenied",
            _ => "Processes.TerminateFailed"
        };
        ShowInfo(termination == ProcessTerminationResult.Terminated
                ? Localization.F(key, details.Name)
                : Localization.T(key),
            termination is ProcessTerminationResult.Terminated or ProcessTerminationResult.AlreadyExited
                ? InfoBarSeverity.Success
                : InfoBarSeverity.Warning);
        await RefreshProcessesAsync(false, token);
    }

    private void AddDetailRow(StackPanel parent, string labelKey, string? value, bool selectable = false)
    {
        string label = labelKey == "Processes.Pid" ? "PID" : Localization.T(labelKey);
        var panel = new StackPanel { Spacing = 3 };
        panel.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 12,
            Foreground = (SolidColorBrush)RootGrid.Resources["AppFaintForegroundBrush"]
        });
        var valueBox = new TextBox
        {
            MinHeight = 0,
            Text = string.IsNullOrWhiteSpace(value) ? Localization.T("Processes.Unavailable") : value,
            IsReadOnly = true,
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Padding = new Thickness(0),
            IsTabStop = selectable,
            TextWrapping = TextWrapping.Wrap
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(valueBox, label);
        panel.Children.Add(valueBox);
        parent.Children.Add(panel);
    }

    private async Task ResearchProcessOnlineAsync(ProcessDetails details)
    {
        string query = string.Join(" ", new[] { details.Name, details.Publisher, "Windows process" }
            .Where(value => !string.IsNullOrWhiteSpace(value)));
        try
        {
            bool opened = await Windows.System.Launcher.LaunchUriAsync(
                new Uri("https://www.google.com/search?q=" + Uri.EscapeDataString(query)));
            if (!opened) ShowInfo(Localization.T("Processes.ResearchFailed"), InfoBarSeverity.Warning);
        }
        catch (Exception ex)
        {
            Logger.LogError("Prozess online recherchieren", ex);
            ShowInfo(Localization.T("Processes.ResearchFailed"), InfoBarSeverity.Warning);
        }
    }

    private async void ProcessesLiveButton_Click(object sender, RoutedEventArgs e)
    {
        _processLivePaused = !_processLivePaused;
        ApplyProcessLanguage();
        if (!_processLivePaused && _processAnalysisCancellation is { } source)
            await RefreshProcessesAsync(false, source.Token);
    }

    private async void ProcessesRefreshButton_Click(object sender, RoutedEventArgs e)
    {
        if (_processAnalysisCancellation is { } source)
            await RefreshProcessesAsync(false, source.Token);
    }

    private void ProcessesSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_currentPageKey == "Processes" && _processItems.Count > 0) RenderProcessItems();
    }

    private void ProcessesSortBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_currentPageKey == "Processes" && _processItems.Count > 0) RenderProcessItems();
    }

    private void ApplyProcessLanguage()
    {
        ProcessesNetworkNoteText.Text = Localization.T("Processes.NetworkNote");
        ProcessesSearchBox.PlaceholderText = Localization.T("Processes.Search");
        ProcessesLiveButton.Content = Localization.T(_processLivePaused
            ? "Processes.LiveResume"
            : "Processes.LivePause");
        ToolTipService.SetToolTip(ProcessesRefreshButton, Localization.T("Processes.Refresh"));

        string[] sortKeys = ["Activity", "Cpu", "Ram", "Disk", "Network", "Name"];
        for (int index = 0; index < sortKeys.Length && index < ProcessesSortBox.Items.Count; index++)
            if (ProcessesSortBox.Items[index] is ComboBoxItem item)
                item.Content = Localization.T($"Processes.Sort.{sortKeys[index]}");
    }

    private void StopProcessAnalysis()
    {
        _processAnalysisCancellation?.Cancel();
        _processAnalysisCancellation?.Dispose();
        _processAnalysisCancellation = null;
        _processLiveLoopTask = null;
    }
}
