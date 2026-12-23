using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Windows.Storage.Pickers;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private bool _transferRunning;

        private async void PcTransferExport_Click(object sender, RoutedEventArgs e) => await RunTransferAsync(ExportPcTransferAsync);
        private async void PcTransferImport_Click(object sender, RoutedEventArgs e) => await RunTransferAsync(ImportPcTransferAsync);

        // Datei- und Auswahldialoge gehören zum Hauptfenster.
        private StackPanel CreateTransferSettings()
        {
            var panel = new StackPanel { Spacing = UiMetrics.SpaceSm };
            panel.Children.Add(TransferText(Localization.T("Transfer.Title")));
            panel.Children.Add(TransferText(Localization.T("Transfer.Description"), hint: true));
            var buttons = new List<Button>();
            foreach (var (key, action) in new (string, Func<Task>)[]
                     {
                         ("Transfer.ExportButton", ExportPcTransferAsync), ("Transfer.ImportButton", ImportPcTransferAsync)
                     })
            {
                var button = new Button { Content = Localization.T(key) };
                button.Click += async (_, __) =>
                {
                    WindowActivationService.BringToFront(this);
                    await RunTransferAsync(action);
                };
                buttons.Add(button);
            }
            panel.Children.Add(SettingsUiBuilder.CreateButtonRow(buttons.ToArray()));
            return panel;
        }

        private async Task RunTransferAsync(Func<Task> action)
        {
            if (_transferRunning) return;
            _transferRunning = true;
            try
            {
                await action();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Logger.LogError("PC-Umzug", ex);
                ShowInfo(Localization.T(ex is InvalidDataException ? "Transfer.InvalidFile" : "Transfer.Failed"), InfoBarSeverity.Error);
            }
            finally
            {
                _transferRunning = false;
                if (!_isUpdatingWinget) SetGlobalStatus(null);
            }
        }

        private async Task ExportPcTransferAsync()
        {
            SetGlobalStatus(Localization.T("Transfer.Collecting"));
            PcTransferData data = await Task.Run(() => PcTransferService.CollectAsync(_startupCancellation.Token));
            SetGlobalStatus(null);

            var includeSettings = new CheckBox { Content = Localization.T("Transfer.IncludeSettings"), IsChecked = true };
            var content = new StackPanel { Spacing = UiMetrics.SpaceMd };
            content.Children.Add(TransferText(Localization.F("Transfer.ExportSummary", data.Programs.Count, data.ManualPrograms.Count)));
            if (data.ManualPrograms.Count > 0) content.Children.Add(CreateManualProgramList(data.ManualPrograms));
            content.Children.Add(includeSettings);
            content.Children.Add(TransferText(Localization.T("Transfer.SettingsHint"), hint: true));
            var dialog = CommonUiBuilder.CreateConfirmation(RootGrid.XamlRoot, Localization.T("Transfer.ExportTitle"),
                new ScrollViewer { Content = content, MaxHeight = 420 }, Localization.T("Transfer.Save"), Localization.T("Common.Cancel"));
            dialog.DefaultButton = ContentDialogButton.Primary;
            if (await dialog.ShowThemedAsync() != ContentDialogResult.Primary) return;

            if (includeSettings.IsChecked == true)
                data = data with { Settings = PcTransferFile.ExportSettings(_settings) };
            if (!await ReportExportService.SaveAsync(this, $"WinVora-Umzug-{DateTime.Now:yyyyMMdd}", "JSON", ".json", PcTransferFile.Write(data)))
                return;
            LogActivity("\uE8DE", Localization.Both("Transfer.TransferFileCreated"));
            ShowInfo(Localization.T("Transfer.Saved"), InfoBarSeverity.Success);
        }

        private async Task ImportPcTransferAsync()
        {
            var picker = new FileOpenPicker(AppWindow.Id);
            picker.FileTypeFilter.Add(".json");
            var file = await picker.PickSingleFileAsync();
            if (file == null) return;

            PcTransferData data = await Task.Run(() => PcTransferFile.Load(file.Path));
            SetGlobalStatus(Localization.T("Transfer.Comparing"));
            HashSet<string> installed = await Task.Run(() => PcTransferService.GetInstalledIdsAsync(data.Programs, _startupCancellation.Token));
            SetGlobalStatus(null);

            var (selected, applySettings) = await ShowTransferSelectionAsync(data, installed);
            if (selected.Count == 0 && !applySettings) return;

            var parts = new List<string>();
            if (selected.Count > 0)
                parts.Add(Localization.F("Transfer.ConfirmPrograms", selected.Count) + "\n" +
                          string.Join("\n", selected.Take(12).Select(program => $"• {program.Name} ({program.Id})")) +
                          (selected.Count > 12 ? "\n" + Localization.F("Transfer.More", selected.Count - 12) : ""));
            if (applySettings) parts.Add(Localization.T("Transfer.ConfirmSettings"));
            if (!await ConfirmAsync(Localization.T("Transfer.ConfirmTitle"), string.Join("\n\n", parts),
                    Localization.T("Transfer.Start"), respectDeleteConfirmationSetting: false)) return;

            if (applySettings) ApplyTransferredSettings(data.Settings!);
            if (selected.Count == 0) return;
            if (_isLoadingWinget || _isUpdatingWinget)
            {
                ShowInfo(Localization.T("Transfer.Busy"), InfoBarSeverity.Warning);
                return;
            }
            if (!TrySetPage("Updates")) return;
            await RunUpdatesAsync(selected);
        }

        private void ApplyTransferredSettings(System.Text.Json.Nodes.JsonObject values)
        {
            SettingsBackupService.CreateAutomatic(_settings, "before-transfer");
            PcTransferFile.ApplySettings(_settings, values);
            _settings.Save();
            _settingsWindow?.Close();
            ApplyConfiguredColorScheme();
            ApplyLanguage();
            StartLiveUsageTimer();
            ShowInfo(Localization.T("Transfer.SettingsApplied"), InfoBarSeverity.Success);
        }

        private async Task<(List<TransferProgram> Programs, bool Settings)> ShowTransferSelectionAsync(
            PcTransferData data, HashSet<string> installed)
        {
            var content = new StackPanel { Spacing = UiMetrics.SpaceMd };
            string created = data.CreatedUtc == DateTime.MinValue ? "–" : data.CreatedUtc.ToLocalTime().ToString("g");
            content.Children.Add(TransferText(Localization.F("Transfer.ImportSummary", created, data.Programs.Count, installed.Count)));
            if (data.RejectedPrograms > 0)
                content.Children.Add(TransferText(Localization.F("Transfer.Rejected", data.RejectedPrograms), brush: "AppWarningBrush"));

            var boxes = new List<(CheckBox Box, TransferProgram Program)>();
            var list = new StackPanel { Spacing = 2 };
            foreach (TransferProgram program in data.Programs.OrderBy(program => installed.Contains(program.Id)))
            {
                bool present = installed.Contains(program.Id);
                var text = new StackPanel();
                text.Children.Add(new TextBlock { Text = program.Name, TextWrapping = TextWrapping.Wrap });
                text.Children.Add(TransferText(present
                    ? $"{program.Id} · {Localization.T("Transfer.AlreadyInstalled")}"
                    : $"{program.Id} · {program.Source}", hint: true));
                var box = new CheckBox { Content = text, IsEnabled = !present };
                AutomationProperties.SetName(box, present
                    ? $"{program.Name}, {Localization.T("Transfer.AlreadyInstalled")}" : program.Name);
                if (!present) boxes.Add((box, program));
                list.Children.Add(box);
            }

            var settings = new CheckBox
            {
                Content = Localization.T("Transfer.ApplySettings"),
                Visibility = data.Settings == null ? Visibility.Collapsed : Visibility.Visible
            };
            content.Children.Add(settings);
            if (boxes.Count > 0)
            {
                var selectAll = new Button { Content = Localization.F("Transfer.SelectMissing", boxes.Count) };
                var selectNone = new Button { Content = Localization.T("Transfer.SelectNone") };
                selectAll.Click += (_, __) => boxes.ForEach(item => item.Box.IsChecked = true);
                selectNone.Click += (_, __) => boxes.ForEach(item => item.Box.IsChecked = false);
                var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = UiMetrics.SpaceSm };
                actions.Children.Add(selectAll);
                actions.Children.Add(selectNone);
                content.Children.Add(actions);
            }
            content.Children.Add(list);
            if (data.ManualPrograms.Count > 0) content.Children.Add(CreateManualProgramList(data.ManualPrograms));

            var dialog = CommonUiBuilder.CreateConfirmation(RootGrid.XamlRoot, Localization.T("Transfer.ImportTitle"),
                new ScrollViewer { Content = content, MaxHeight = 460, Padding = new Thickness(0, 0, UiMetrics.SpaceMd, 0) },
                Localization.T("Transfer.Continue"), Localization.T("Common.Cancel"));
            void UpdateButton() => dialog.IsPrimaryButtonEnabled =
                settings.IsChecked == true || boxes.Any(item => item.Box.IsChecked == true);
            foreach (CheckBox box in boxes.Select(item => item.Box).Append(settings))
            {
                box.Checked += (_, __) => UpdateButton();
                box.Unchecked += (_, __) => UpdateButton();
            }
            UpdateButton();
            return await dialog.ShowThemedAsync() == ContentDialogResult.Primary
                ? (boxes.Where(item => item.Box.IsChecked == true).Select(item => item.Program).ToList(), settings.IsChecked == true)
                : (new List<TransferProgram>(), false);
        }

        private Expander CreateManualProgramList(IReadOnlyList<ManualProgram> programs)
        {
            var list = new StackPanel { Spacing = 4 };
            list.Children.Add(TransferText(Localization.T("Transfer.ManualHint"), hint: true));
            foreach (ManualProgram program in programs)
                list.Children.Add(TransferText($"{program.Name}  {program.Version}".TrimEnd()));
            return new Expander
            {
                Header = Localization.F("Transfer.ManualTitle", programs.Count),
                Content = list,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            };
        }

        private TextBlock TransferText(string text, bool hint = false, string? brush = null) => new()
        {
            Text = text,
            FontSize = hint ? 12 : 14,
            TextWrapping = TextWrapping.Wrap,
            Foreground = (SolidColorBrush)RootGrid.Resources[brush ?? (hint ? "AppMutedForegroundBrush" : "AppForegroundBrush")]
        };
    }
}
