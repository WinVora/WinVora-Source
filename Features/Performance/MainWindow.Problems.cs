using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Linq;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        internal static string DescribeDeviceName(DeviceProblem device)
        {
            string name = device.Name ?? Localization.T("Problems.UnnamedDevice");
            return device.Vendor is { } vendor && !name.Contains(vendor, StringComparison.OrdinalIgnoreCase)
                ? Localization.F("Problems.DeviceVendor", name, vendor)
                : name;
        }

        // Ersetzt die Ergebnisliste vorübergehend durch die Erklärung.
        private void ShowProblemDetails(PerformanceFinding finding)
        {
            PerformanceFindingsPanel.Children.Clear();
            var back = new Button
            {
                Content = Localization.T("Problems.Back"),
                Margin = new Thickness(0, 4, 0, UiMetrics.SpaceMd)
            };
            back.Click += (_, __) =>
            {
                if (_lastPerformanceResult is { } result) RenderPerformanceResult(result);
            };
            // Im eigenen Bereich, sonst zählt die Liste den Knopf als erste Zeile mit.
            var navigation = new StackPanel { Orientation = Orientation.Horizontal };
            navigation.Children.Add(back);
            PerformanceFindingsPanel.Children.Add(navigation);
            foreach (HardwareErrorGroup group in finding.HardwareErrors ?? Array.Empty<HardwareErrorGroup>())
                PerformanceFindingsPanel.Children.Add(CreateHardwareErrorCard(group));
            foreach (var devices in (finding.Devices ?? Array.Empty<DeviceProblem>())
                         .GroupBy(device => (Reason: DeviceProblemCatalog.GetReason(device.Code), Chipset: DeviceProblemCatalog.LooksLikeChipset(device))))
                PerformanceFindingsPanel.Children.Add(CreateDeviceProblemCard(devices.Key.Reason, devices.Key.Chipset, devices.ToList()));
            ListGroup.Refresh(PerformanceFindingsPanel);
            MainContentScrollViewer.ChangeView(null, 0, null, disableAnimation: true);
            back.Focus(FocusState.Programmatic);
        }

        private Border CreateHardwareErrorCard(HardwareErrorGroup group)
        {
            string component = group.Component.ToString();
            string kind = group.Outcome == HardwareErrorOutcome.Fatal ? "Fatal" : "Corrected";
            var panel = new StackPanel { Spacing = UiMetrics.SpaceMd };
            panel.Children.Add(CreateProblemHeader(
                Localization.F($"Problems.Outcome{kind}", Localization.T($"Problems.Component{component}")), group.Urgency));
            panel.Children.Add(CreateMutedText(Localization.F("Problems.Occurrences",
                group.Events.Count, group.LastUtc.ToLocalTime().ToString("g"), group.EarlierCount)));
            AddProblemSection(panel, "Problems.Meaning", Localization.T($"Problems.{component}{kind}"));
            if (group.DeviceName is { } port)
                AddProblemSection(panel, "Problems.Affected", group.AttachedDevices is { Count: > 0 } attached
                    ? Localization.F("Problems.ConnectedVia", port, string.Join(", ", attached))
                    : Localization.F("Problems.Connection", port));
            AddProblemSteps(panel, Localization.T($"Problems.{component}Steps"));
            AddProblemSection(panel, "Problems.Limits", Localization.T($"Problems.{component}Limits"));

            var technical = new List<string>
            {
                Localization.F("Problems.TechEvent", string.Join(", ", group.Events.Select(item => item.Id).Distinct()))
            };
            if (group.Events[0].ErrorSource is int source)
                technical.Add(Localization.F("Problems.TechSource", DescribeErrorSource(source)));
            var types = group.Component == HardwareErrorComponent.Pcie
                ? HardwareErrorEvaluator.DescribePcieStatusKeys(group.CorrectableStatus).Select(Localization.T)
                : group.Events.Select(item => item.ErrorType).OfType<string>().Distinct();
            if (string.Join(", ", types) is { Length: > 0 } typeText)
                technical.Add(Localization.F("Problems.TechKind", typeText));
            if (group.Location is { } location) technical.Add(Localization.F("Problems.TechLocation", location));
            if (group.DeviceId is { } id) technical.Add(Localization.F("Problems.TechDevice", id));
            technical.Add(Localization.F("Problems.TechTimes",
                string.Join(", ", group.Events.Take(10).Select(item => item.TimeUtc.ToLocalTime().ToString("g")))
                + (group.Events.Count > 10 ? " ..." : "")));
            panel.Children.Add(new Expander
            {
                Header = Localization.T("Problems.Technical"),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Content = CreateSelectableText(string.Join("\n", technical))
            }.Named(Localization.T("Problems.Technical")));
            panel.Children.Add(CreateToolButton("Performance.OpenEventViewer", "EventViewerSystem"));
            return CommonUiBuilder.CreateCard(panel, RootGrid.Resources);
        }

        private Border CreateDeviceProblemCard(string reason, bool chipset, IReadOnlyList<DeviceProblem> devices)
        {
            var panel = new StackPanel { Spacing = UiMetrics.SpaceMd };
            panel.Children.Add(CreateProblemHeader(
                string.Join(", ", devices.Select(DescribeDeviceName).Distinct()), DeviceProblemCatalog.Rate(devices[0].Code)));
            panel.Children.Add(CreateSelectableText(string.Join("\n", devices.Select(device =>
                Localization.F("Problems.DeviceCode", device.Code, device.ShortId)))));
            AddProblemSection(panel, "Problems.Meaning", Localization.T($"Device.{reason}") +
                (chipset ? " " + Localization.T("Problems.ChipsetHint") : ""));
            AddProblemSection(panel, "Problems.Steps", Localization.T($"Device.{reason}Step"));
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = UiMetrics.SpaceSm };
            actions.Children.Add(CreateToolButton("Performance.OpenDeviceManager", "DeviceManager"));
            if (reason is "NoDriver" or "Driver")
            {
                var update = new Button { Content = Localization.T("Performance.OpenWindowsUpdate") };
                update.Click += (_, __) => OpenPerformanceTool("ms-settings:windowsupdate");
                actions.Children.Add(update);
            }
            panel.Children.Add(actions);
            return CommonUiBuilder.CreateCard(panel, RootGrid.Resources);
        }

        private Button CreateToolButton(string textKey, string tool)
        {
            var button = new Button { Content = Localization.T(textKey) };
            button.Click += (_, __) =>
            {
                if (PerformanceActionCatalog.TryGetExternalTool(tool, out PerformanceToolCommand command))
                    OpenPerformanceTool(command.FileName, command.Arguments);
            };
            return button;
        }

        private Grid CreateProblemHeader(string title, ProblemUrgency urgency)
        {
            var header = new Grid { ColumnSpacing = UiMetrics.SpaceMd };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.Children.Add(new TextBlock
            {
                Text = title,
                Style = (Style)Application.Current.Resources["WinVoraCardTitleStyle"],
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center
            });
            Border badge = CommonUiBuilder.CreateStatusBadge(
                Localization.T($"Problems.Urgency{urgency}"), urgency != ProblemUrgency.Low, RootGrid.Resources);
            badge.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetColumn(badge, 1);
            header.Children.Add(badge);
            return header;
        }

        private static void AddProblemSection(StackPanel panel, string titleKey, string text)
        {
            var section = new StackPanel { Spacing = 2 };
            section.Children.Add(new TextBlock { Text = Localization.T(titleKey), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            section.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(section);
        }

        private static void AddProblemSteps(StackPanel panel, string steps) =>
            AddProblemSection(panel, "Problems.Steps",
                string.Join("\n", steps.Split('\n').Select((step, index) => $"{index + 1}. {step}")));

        private TextBlock CreateMutedText(string text) => new()
        {
            Text = text,
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap,
            Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"]
        };

        private TextBlock CreateSelectableText(string text)
        {
            TextBlock block = CreateMutedText(text);
            block.IsTextSelectionEnabled = true;
            return block;
        }

        // Werte aus WHEA_ERROR_SOURCE_TYPE, soweit sie auf PCs üblich sind.
        private static string DescribeErrorSource(int source) => source switch
        {
            0 => "Machine Check Exception",
            1 => "Corrected Machine Check",
            3 => "Non-Maskable Interrupt",
            4 => "Advanced Error Reporting (PCI Express)",
            5 or 12 => "Generic Hardware Error Source",
            7 => "Boot Error Record",
            _ => Localization.F("Problems.SourceOther", source)
        };
    }
}
