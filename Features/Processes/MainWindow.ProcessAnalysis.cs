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

    private async void Processes_Click(object sender, RoutedEventArgs e)
    {
        if (!TrySetPage("Processes")) return;
        await StartProcessAnalysisAsync();
    }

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
        filtered = sort switch
        {
            "Cpu" => filtered.OrderByDescending(item => item.CpuPercent),
            "Ram" => filtered.OrderByDescending(item => item.WorkingSetBytes),
            "Disk" => filtered.OrderByDescending(item => item.DiskBytesPerSecond),
            "Network" => filtered.OrderByDescending(item => item.NetworkConnectionCount),
            "Name" => filtered.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase),
            _ => filtered.OrderByDescending(item => item.ActivityScore)
        };

        int displayLimit = string.IsNullOrWhiteSpace(query) ? 50 : 100;
        List<ProcessUsageItem> visible = filtered.Take(displayLimit).ToList();
        int notable = _processItems.Count(item => item.AttentionLevel != ProcessAttentionLevel.Normal);
        ProcessesSummaryText.Text = Localization.F("Processes.Summary", _processItems.Count, notable, visible.Count);
        ProcessesCheckedAtText.Text = Localization.F("Processes.CheckedAt", DateTime.Now.ToString("T"));
        ProcessesListPanel.Children.Clear();
        if (visible.Count == 0)
        {
            ProcessesListPanel.Children.Add(MakeEmptyState(
                "\uE721",
                Localization.T("Processes.EmptyTitle"),
                Localization.T("Processes.EmptyDetail")));
            return;
        }

        foreach (ProcessUsageItem item in visible)
            ProcessesListPanel.Children.Add(CreateProcessCard(item));
        ListGroup.Refresh(ProcessesListPanel);
    }

    private Border CreateProcessCard(ProcessUsageItem item)
    {
        string brushKey = item.AttentionLevel switch
        {
            ProcessAttentionLevel.High => "AppErrorBrush",
            ProcessAttentionLevel.Elevated => "AppWarningBrush",
            _ => "AppAccentBrushLight"
        };
        var accent = (SolidColorBrush)RootGrid.Resources[brushKey];
        var root = new Grid { ColumnSpacing = 12, RowSpacing = 12 };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var namePanel = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        var titleLine = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9 };
        titleLine.Children.Add(new TextBlock
        {
            Text = item.Name,
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 500
        });
        if (item.AttentionLevel != ProcessAttentionLevel.Normal)
        {
            var badge = new Border
            {
                CornerRadius = new CornerRadius(UiMetrics.BadgeRadius),
                Padding = new Thickness(9, 4, 9, 4),
                Background = (SolidColorBrush)RootGrid.Resources["AppOverlay18"],
                Child = new TextBlock
                {
                    Text = Localization.T(item.AttentionLevel == ProcessAttentionLevel.High
                        ? "Processes.High"
                        : "Processes.Elevated"),
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = accent
                }
            };
            ToolTipService.SetToolTip(badge, GetAttentionReason(item));
            titleLine.Children.Add(badge);
        }
        namePanel.Children.Add(titleLine);
        namePanel.Children.Add(new TextBlock
        {
            Text = Localization.F("Processes.Pid", item.ProcessId),
            FontSize = 12,
            Foreground = (SolidColorBrush)RootGrid.Resources["AppFaintForegroundBrush"]
        });
        if (item.AttentionLevel != ProcessAttentionLevel.Normal)
        {
            namePanel.Children.Add(new TextBlock
            {
                Text = GetAttentionReason(item),
                FontSize = 12,
                Foreground = accent,
                TextWrapping = TextWrapping.Wrap
            });
        }
        root.Children.Add(namePanel);

        var detailsButton = new Button
        {
            Content = Localization.T("Processes.Details"),
            Padding = new Thickness(12, 7, 12, 7),
            VerticalAlignment = VerticalAlignment.Center
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(detailsButton, $"{Localization.T("Processes.Details")}: {item.Name}");
        detailsButton.Click += async (_, __) => await ShowProcessDetailsAsync(item);
        Grid.SetColumn(detailsButton, 1);
        root.Children.Add(detailsButton);

        var metrics = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
        for (int i = 0; i < 4; i++) metrics.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        metrics.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        metrics.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        AddProcessMetric(metrics, 0, "Processes.Cpu", $"{item.CpuPercent:0.0}%");
        AddProcessMetric(metrics, 1, "Processes.Ram", StorageService.FormatBytes(item.WorkingSetBytes));
        AddProcessMetric(metrics, 2, "Processes.Disk", $"{StorageService.FormatBytes((long)item.DiskBytesPerSecond)}/s");
        AddProcessMetric(metrics, 3, "Processes.Network", item.NetworkConnectionCount == 0
            ? Localization.T("Processes.NoConnections")
            : Localization.F("Processes.ConnectionCount", item.NetworkConnectionCount));
        Grid.SetRow(metrics, 1);
        Grid.SetColumnSpan(metrics, 2);
        root.Children.Add(metrics);

        var card = new Border
        {
            CornerRadius = new CornerRadius(UiMetrics.CardRadius),
            Padding = new Thickness(18, 14, 18, 14),
            Background = (SolidColorBrush)RootGrid.Resources["AppCardSurfaceBrush"],
            Child = root
        };
        card.SizeChanged += (_, args) =>
        {
            bool compact = args.NewSize.Width < 720;
            for (int index = 0; index < metrics.Children.Count; index++)
            {
                Grid.SetRow((FrameworkElement)metrics.Children[index], compact ? index / 2 : 0);
                Grid.SetColumn((FrameworkElement)metrics.Children[index], compact ? index % 2 : index);
            }
        };
        return card;
    }

    private void AddProcessMetric(Grid grid, int column, string labelKey, string value)
    {
        var panel = new StackPanel { Spacing = 3 };
        panel.Children.Add(new TextBlock
        {
            Text = Localization.T(labelKey),
            FontSize = 11,
            Foreground = (SolidColorBrush)RootGrid.Resources["AppFaintForegroundBrush"]
        });
        panel.Children.Add(new TextBlock
        {
            Text = value,
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        Grid.SetColumn(panel, column);
        grid.Children.Add(panel);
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
        LblNavProcesses.Text = Localization.T("Nav.Processes");
        ProcessesIntroText.Text = Localization.T("Processes.Intro");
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
