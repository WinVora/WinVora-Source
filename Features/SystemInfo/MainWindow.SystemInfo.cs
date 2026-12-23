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
        private int _extendedSystemInfoGeneration;
        // ================= SYSTEM =================

        private void SetupSystemInfoCopyButtons()
        {
            string FromSnapshot(Func<SystemInfoSnapshot, string> format) =>
                _cachedSnapshot == null ? "" : format(_cachedSnapshot);

            SystemInfoCopyButton.Attach(SysCardDevice,
                () => FromSnapshot(SystemInfoFormatter.Device));
            SystemInfoCopyButton.Attach(SysCardOs,
                () => FromSnapshot(SystemInfoFormatter.OperatingSystem));
            SystemInfoCopyButton.Attach(SysCardCpu,
                () => FromSnapshot(snapshot => SystemInfoFormatter.Cpu(snapshot, Localization.CurrentLanguage == "en")));
            SystemInfoCopyButton.Attach(SysCardRam,
                () => FromSnapshot(snapshot => SystemInfoFormatter.Ram(snapshot, Localization.CurrentLanguage == "en")));
            SystemInfoCopyButton.Attach(SysCardBoard,
                () => FromSnapshot(SystemInfoFormatter.Board));
            SystemInfoCopyButton.Attach(SysCardSecurity,
                () => FromSnapshot(SystemInfoFormatter.Security));
            SystemInfoCopyButton.Attach(SysCardGpu,
                () => FromSnapshot(SystemInfoFormatter.Gpus));
            SystemInfoCopyButton.Attach(SysCardDrives,
                () => FromSnapshot(SystemInfoFormatter.Drives));
            SystemInfoCopyButton.Attach(SysCardNetwork,
                () => FromSnapshot(SystemInfoFormatter.Network));
            SystemInfoCopyButton.Attach(SysCardBattery,
                () => FromSnapshot(SystemInfoFormatter.Battery));

            // Die Kategorie steht bereits im Expander. Ein zweiter Header in
            // SettingsCard reserviert sonst fast die halbe Kartenbreite.
            foreach (var card in new[]
            {
                SysCardDevice, SysCardOs, SysCardCpu, SysCardRam, SysCardBoard,
                SysCardSecurity, SysCardGpu, SysCardDrives, SysCardNetwork, SysCardBattery
            })
            {
                card.ClearValue(ToolkitControls.SettingsCard.HeaderProperty);
                card.ClearValue(ToolkitControls.SettingsCard.DescriptionProperty);
                // Ohne "Vertical" bliebe links Platz für die fehlende Überschrift frei.
                card.ContentAlignment = ToolkitControls.ContentAlignment.Vertical;
                card.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            }

            foreach (var value in new[]
            {
                SysComputerName, SysUserName, SysManufacturerModel, SysSerialNumber, SysArchitecture,
                SysEdition, SysVersionBuild, SysInstallDate, SysLastUpdate, SysActivation, SysUptime,
                SysDotNet, SysDirectX, SysCpuName, SysCpuDetails, SysRamDetails, SysMainboard, SysBios,
                SysSecureBoot, SysTpm, SysVirtualization, SysDefender, SysFirewall, SysBitLocker, SysBattery
            })
            {
                value.MaxWidth = 620;
                value.Margin = new Thickness(0, 0, 18, 0);
            }

        }

        private async void System_Click(object sender, RoutedEventArgs e)
        {
            if (!TrySetPage("System")) return;
            await LoadSystemSnapshotIfNeededAsync(
                Localization.T("Common.Loading"),
                Localization.T("System.LoadError"));
        }

        private void ApplySnapshot(SystemInfoSnapshot s)
        {
            SysComputerName.Text = s.ComputerName;
            SysUserName.Text = s.UserName;
            SysManufacturerModel.Text = $"{s.Manufacturer} {s.Model}".Trim();
            SysSerialNumber.Text = s.SerialNumber;
            SysArchitecture.Text = s.Architecture;

            SysEdition.Text = s.WindowsEdition;
            SysVersionBuild.Text = $"{s.WindowsVersion} (Build {s.BuildNumber})";
            SysInstallDate.Text = s.InstallDate;
            SysLastUpdate.Text = string.IsNullOrEmpty(s.LastUpdate) ? "N/A" : s.LastUpdate;
            SysActivation.Text = s.ActivationStatus;
            SysUptime.Text = s.Uptime;
            SysDotNet.Text = s.DotNetVersion;
            SysDirectX.Text = s.DirectXVersion;

            SysCpuName.Text = s.CpuName;
            SysCpuDetails.Text = Localization.CurrentLanguage == "en"
                ? $"{s.CpuCores} Cores / {s.CpuThreads} Threads / {s.CpuClock}"
                : $"{s.CpuCores} Kerne / {s.CpuThreads} Threads / {s.CpuClock}";

            SysRamDetails.Text = Localization.CurrentLanguage == "en"
                ? $"{s.RamTotal} installed, {s.RamUsed} used, {s.RamFree} free"
                : $"{s.RamTotal} installiert, {s.RamUsed} belegt, {s.RamFree} frei";

            SysMainboard.Text = s.Mainboard;
            SysBios.Text = s.BiosVersion;

            SysSecureBoot.Text = s.SecureBoot;
            SysTpm.Text = s.TpmVersion;
            SysVirtualization.Text = s.Virtualization;
            SysDefender.Text = s.DefenderStatus;
            SysFirewall.Text = s.FirewallStatus;
            SysBitLocker.Text = s.BitLockerStatus;

            bool en = Localization.CurrentLanguage == "en";

            SysGpuPanel.Children.Clear();
            if (s.Gpus.Length == 0)
            {
                SysGpuPanel.Children.Add(MakeSystemInfoRow(en ? "No GPU detected" : "Keine GPU erkannt", ""));
            }
            foreach (var gpu in s.Gpus)
            {
                SysGpuPanel.Children.Add(MakeSystemInfoRow(en ? "Graphics Card" : "Grafikkarte", gpu));
            }

            SysDrivesPanel.Children.Clear();
            foreach (var drive in s.Drives)
            {
                SysDrivesPanel.Children.Add(MakeSystemInfoRow(drive.Name, drive.TotalSize,
                    en ? $"{drive.FreeSpace} free" : $"{drive.FreeSpace} frei"));
            }

            SysNetworkPanel.Children.Clear();
            if (s.NetworkAdapters.Length == 0)
            {
                SysNetworkPanel.Children.Add(MakeSystemInfoRow(en ? "No active network adapter found" : "Kein aktiver Netzwerkadapter gefunden", ""));
            }
            foreach (var net in s.NetworkAdapters)
            {
                SysNetworkPanel.Children.Add(MakeSystemInfoRow(
                    net.Name,
                    $"IPv4: {net.IPv4}  •  MAC: {net.MacAddress}",
                    en ? $"Gateway: {net.Gateway}\nDNS: {net.Dns}" : $"Gateway: {net.Gateway}\nDNS: {net.Dns}"));
            }

            SysBattery.Text = s.BatteryStatus;
            _ = RefreshExtendedSystemInfoDetailsAsync();
            if (_currentPageKey == "System")
                PageSubtitle.Text = Localization.CurrentLanguage == "en"
                    ? $"Last checked: {DateTime.Now:G}"
                    : $"Zuletzt geprüft: {DateTime.Now:G}";
            // Nur ein ausdrücklich deaktivierter Schutz löst eine Warnung aus.
            // WMI liefert Defender/Firewall auf manchen PCs als "Unbekannt"
            // oder "Nicht verfügbar"; das ist kein Beleg für ein
            // Sicherheitsproblem und darf den Dashboardstatus nicht dauerhaft
            // gelb färben.
            if (!string.IsNullOrWhiteSpace(s.DefenderStatus) &&
                !string.IsNullOrWhiteSpace(s.FirewallStatus))
            {
                ApplyDashboardSecurityStatus(s.DefenderStatus, s.FirewallStatus);
            }
        }

        private async Task RefreshExtendedSystemInfoDetailsAsync()
        {
            int generation = ++_extendedSystemInfoGeneration;
            bool initialEnglish = Localization.CurrentLanguage == "en";
            string loading = initialEnglish ? "Loading live sensor data..." : "Live-Sensordaten werden geladen...";
            string cpuBase = SysCpuDetails.Text;
            string boardBase = SysMainboard.Text;
            string batteryBase = SysBattery.Text;
            SysCpuDetails.Text = $"{cpuBase}\n{loading}";
            SysMainboard.Text = $"{boardBase}\n{loading}";
            SysBattery.Text = $"{batteryBase}  •  {loading}";
            var gpuLoading = MakeSystemInfoRow(initialEnglish ? "Live sensors" : "Live-Sensoren", loading);
            var driveLoading = MakeSystemInfoRow(initialEnglish ? "Drive sensors" : "Laufwerkssensoren", loading);
            var networkLoading = MakeSystemInfoRow(initialEnglish ? "Network diagnostics" : "Netzwerkdiagnose", loading);
            SysGpuPanel.Children.Add(gpuLoading);
            SysDrivesPanel.Children.Add(driveLoading);
            SysNetworkPanel.Children.Add(networkLoading);
            try
            {
                var details = await Task.Run(() =>
                {
                    var telemetry = HardwareTelemetryService.GetSnapshot(refreshSensors: true);
                    return (Hardware: telemetry.Sensors,
                        Drives: DriveHealthService.Read(),
                        BatteryHealth: ExtendedPcCheckService.ReadBatteryHealthPercent(),
                        NetworkErrors: ExtendedPcCheckService.ReadNetworkErrorCount());
                });
                if (_currentPageKey != "System" || generation != _extendedSystemInfoGeneration) return;
                bool en = Localization.CurrentLanguage == "en";

                SysCpuDetails.Text = cpuBase;
                SysMainboard.Text = boardBase;
                SysBattery.Text = batteryBase;
                SysGpuPanel.Children.Remove(gpuLoading);
                SysDrivesPanel.Children.Remove(driveLoading);
                SysNetworkPanel.Children.Remove(networkLoading);

                var cpuParts = new List<string>();
                if (details.Hardware.CpuClockMhz is double clock) cpuParts.Add($"{(en ? "Live clock" : "Live-Takt")}: {clock:0} MHz");
                if (details.Hardware.CpuTemperature is double cpuTemp) cpuParts.Add($"{(en ? "Temperature" : "Temperatur")}: {cpuTemp:0} °C");
                if (details.Hardware.CpuPowerWatts is double cpuPower && cpuPower > 0.5) cpuParts.Add($"{(en ? "Power" : "Leistung")}: {cpuPower:0.0} W");
                if (cpuParts.Count > 0)
                    SysCpuDetails.Text += $"\n{string.Join("  •  ", cpuParts)}";
                ShowSensorHint(details.Hardware);

                var activeFans = details.Hardware.Fans.Where(f => f.Rpm > 0).ToList();
                if (activeFans.Count > 0)
                    SysMainboard.Text += $"\n{(en ? "Fans" : "Lüfter")}: {string.Join("  •  ", activeFans.Select(f => $"{f.Name}: {f.Rpm:0} RPM"))}";
                else SysMainboard.Text += $"\n{(en ? "Fan sensors: Not available" : "Lüftersensoren: Nicht verfügbar")}";

                if (details.Hardware.GpuLoadPercent is double gpuLoad ||
                    details.Hardware.GpuTemperature is double || details.Hardware.GpuPowerWatts is double)
                {
                    var gpuParts = new List<string>();
                    if (details.Hardware.GpuLoadPercent is double load) gpuParts.Add($"{(en ? "Usage" : "Auslastung")}: {load:0} %");
                    if (details.Hardware.GpuTemperature is double temp) gpuParts.Add($"{(en ? "Temperature" : "Temperatur")}: {temp:0} °C");
                    if (details.Hardware.GpuPowerWatts is double power && power > 0.5) gpuParts.Add($"{(en ? "Power" : "Leistung")}: {power:0.0} W");
                    SysGpuPanel.Children.Add(MakeSystemInfoRow(en ? "Live sensors" : "Live-Sensoren", string.Join("  •  ", gpuParts)));
                }
                else SysGpuPanel.Children.Add(MakeSystemInfoRow(en ? "Live sensors" : "Live-Sensoren", en ? "Not available" : "Nicht verfügbar"));

                foreach (DriveHealth drive in details.Drives)
                    SysDrivesPanel.Children.Add(CreateDriveHealthCard(drive));
                if (details.Drives.Count == 0)
                    SysDrivesPanel.Children.Add(MakeSystemInfoRow(Localization.T("Drive.None"), Localization.T("Drive.NotAvailable")));
                else
                {
                    _driveHealth = details.Drives;
                    ShowDriveWarning();
                }

                if (details.NetworkErrors is long errors)
                    SysNetworkPanel.Children.Add(MakeSystemInfoRow(en ? "Packet errors since startup" : "Paketfehler seit dem Start", errors.ToString("N0")));
                else SysNetworkPanel.Children.Add(MakeSystemInfoRow(en ? "Packet errors" : "Paketfehler", en ? "Not available" : "Nicht verfügbar"));

                if (details.BatteryHealth is double health)
                    SysBattery.Text += $"  •  {(en ? "Health" : "Gesundheit")}: {health:0} %";
                else if (!batteryBase.Contains(en ? "No battery" : "Kein Akku", StringComparison.OrdinalIgnoreCase))
                    SysBattery.Text += $"  •  {(en ? "Health: Not available" : "Gesundheit: Nicht verfügbar")}";
            }
            catch (Exception ex)
            {
                Logger.LogErrorOnce("Erweiterte Systeminfos darstellen", ex);
                if (_currentPageKey == "System" && generation == _extendedSystemInfoGeneration)
                {
                    bool en = Localization.CurrentLanguage == "en";
                    SysCpuDetails.Text = cpuBase;
                    SysMainboard.Text = $"{boardBase}\n{(en ? "Fan sensors: Not available" : "Lüftersensoren: Nicht verfügbar")}";
                    SysBattery.Text = batteryBase;
                    SysGpuPanel.Children.Remove(gpuLoading);
                    SysDrivesPanel.Children.Remove(driveLoading);
                    SysNetworkPanel.Children.Remove(networkLoading);
                    SysGpuPanel.Children.Add(MakeSystemInfoRow(en ? "Live sensors" : "Live-Sensoren", en ? "Not available" : "Nicht verfügbar"));
                    SysDrivesPanel.Children.Add(MakeSystemInfoRow(Localization.T("Drive.None"), Localization.T("Drive.NotAvailable")));
                    SysNetworkPanel.Children.Add(MakeSystemInfoRow(en ? "Network diagnostics" : "Netzwerkdiagnose", en ? "Not available" : "Nicht verfügbar"));
                }
            }
        }

        private void ApplyDashboardSecurityStatus(string antivirusStatus, string firewallStatus)
        {
            bool en = Localization.CurrentLanguage == "en";
            _lastAntivirusStatus = antivirusStatus;
            _lastFirewallStatus = firewallStatus;
            _securityHealthState = SecurityStatusEvaluator.Evaluate(antivirusStatus, firewallStatus);
            HealthSecurityText.Text = _securityHealthState switch
            {
                SecurityHealthState.Active => en ? "Active" : "Aktiv",
                SecurityHealthState.Problem => en ? "Check" : "Prüfen",
                _ => en ? "Not verifiable" : "Nicht prüfbar"
            };
            HealthSecurityText.Foreground = new SolidColorBrush(_securityHealthState switch
            {
                SecurityHealthState.Active => GetHealthyStatusColor(),
                SecurityHealthState.Problem => GetStatusColor("AppWarningBrush"),
                _ => GetStatusColor("AppNeutralStatusBrush")
            });
            UpdateDashboardStatusSummary();
        }

        // Das helle Grün wirkt auf dunklem Untergrund ruhig, auf Weiß jedoch
        // deutlich zu leuchtend. Im Hellmodus verwenden wir deshalb dieselbe
        // Bedeutung mit einem dunkleren, kontrastreichen Grünton.
        private Windows.UI.Color GetHealthyStatusColor() => GetStatusColor("AppSuccessBrush");

        private Windows.UI.Color GetStatusColor(string resourceKey) =>
            RootGrid.Resources[resourceKey] is SolidColorBrush brush
                ? brush.Color
                : Microsoft.UI.Colors.Gray;

        private void SecurityCard_Tapped(object sender, TappedRoutedEventArgs e) => ShowSecurityDetails();

        private async void ShowSecurityDetails()
        {
            bool en = Localization.CurrentLanguage == "en";
            string explanation = _securityHealthState switch
            {
                SecurityHealthState.Active => en ? "No security problem was detected." : "Es wurde kein Sicherheitsproblem erkannt.",
                SecurityHealthState.Problem => en ? "At least one protection component reports a problem." : "Mindestens eine Schutzkomponente meldet ein Problem.",
                _ => en ? "At least one value could not be checked reliably without additional permissions." : "Mindestens ein Wert konnte ohne zusätzliche Rechte nicht zuverlässig geprüft werden."
            };
            await new ContentDialog
            {
                XamlRoot = RootGrid.XamlRoot,
                Title = en ? "Security details" : "Sicherheitsdetails",
                Content = new TextBlock
                {
                    Text = $"{explanation}\n\n{(en ? "Antivirus" : "Virenschutz")}: {_lastAntivirusStatus}\n{(en ? "Firewall" : "Firewall")}: {_lastFirewallStatus}",
                    TextWrapping = TextWrapping.Wrap
                },
                CloseButtonText = en ? "Close" : "Schließen"
            }.ShowThemedAsync();
        }

        // Gemeinsame Karte für Verlauf und weitere dynamische Inhalte.
        private Border MakeInfoCard(
            string header,
            string description,
            string? content = null)
        {
            var item = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                MinHeight = 105,
                CornerRadius = new CornerRadius(UiMetrics.CardRadius),
                Padding = new Thickness(22),
                Background = (SolidColorBrush)RootGrid.Resources["AppCardSurfaceBrush"],
                BackgroundTransition = new BrushTransition { Duration = TimeSpan.FromMilliseconds(UiMetrics.MotionDurationMs) }
            };
            item.PointerEntered += (_, __) => item.Background = (SolidColorBrush)RootGrid.Resources["AppCardHoverBrush"];
            item.PointerExited += (_, __) => item.Background = (SolidColorBrush)RootGrid.Resources["AppCardSurfaceBrush"];

            var panel = new StackPanel { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
            panel.Children.Add(new TextBlock
            {
                Text = header,
                FontSize = 17,
                Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundBrush"],
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap
            });

            if (!string.IsNullOrWhiteSpace(description))
                panel.Children.Add(new TextBlock
                {
                    Text = description,
                    FontSize = 15,
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundC0"],
                    TextWrapping = TextWrapping.Wrap
                });

            if (!string.IsNullOrWhiteSpace(content))
                panel.Children.Add(new TextBlock
                {
                    Text = content,
                    FontSize = 15,
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundD8"],
                    TextWrapping = TextWrapping.Wrap
                });

            item.Child = panel;
            return item;
        }

        // Schlichte Informationszeilen innerhalb der großen Systeminfo-Karte.
        // So entstehen bei GPU, Laufwerken und Netzwerk keine Karten-in-Karten.
        private Border MakeSystemInfoRow(
            string header,
            string description,
            string? content = null)
        {
            var item = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                MinHeight = 64,
                Padding = new Thickness(0, 12, 0, 12),
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderBrush = (SolidColorBrush)RootGrid.Resources["AppOverlay22"],
                BorderThickness = new Thickness(0, 0, 0, 1)
            };

            var panel = new Grid
            {
                ColumnSpacing = 32,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            panel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var headerText = new TextBlock
            {
                Text = header,
                FontSize = 16,
                Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundBrush"],
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(headerText, 0);
            panel.Children.Add(headerText);

            var values = new StackPanel
            {
                Spacing = 5,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(values, 1);

            if (!string.IsNullOrWhiteSpace(description))
            {
                values.Children.Add(new TextBlock
                {
                    Text = description,
                    FontSize = 15,
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundC0"],
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Right
                });
            }

            if (!string.IsNullOrWhiteSpace(content))
            {
                values.Children.Add(new TextBlock
                {
                    Text = content,
                    FontSize = 15,
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundD8"],
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Right
                });
            }

            panel.Children.Add(values);

            item.Child = panel;
            return item;
        }

        private Border MakeEmptyState(
            string glyph,
            string title,
            string description,
            string? actionText = null,
            Func<Task>? action = null)
            => EmptyStateUiBuilder.Create(glyph, title, description, RootGrid.Resources, actionText, action);
    }
}
