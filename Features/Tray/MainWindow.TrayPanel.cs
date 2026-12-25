using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Graphics;

namespace WinVora
{
    // Das kleine Fenster am Symbol neben der Uhr: Zustand als Ring und die Live-Werte.
    // Es schließt sich, sobald woanders hingeklickt wird.
    public sealed partial class MainWindow
    {
        private const int TrayPanelWidth = 330, TrayPanelHeight = 452, TrayPanelGap = 12;

        private Window? _trayPanel;
        private DispatcherTimer? _trayPanelTimer;
        private Action? _refreshTrayPanel;
        private long _trayPanelClosedAt;
        private bool _trayPanelReading;
        private Task? _trayPanelLoad;

        private void ToggleTrayPanel()
        {
            // Der Klick auf das Symbol nimmt dem offenen Fenster zuerst den Fokus und schließt es.
            if (_trayPanel != null || Environment.TickCount64 - _trayPanelClosedAt < 350)
            {
                CloseTrayPanel();
                return;
            }
            try { OpenTrayPanel(); }
            catch (Exception ex)
            {
                Logger.LogError("Kleines Fenster am Symbol öffnen", ex);
                CloseTrayPanel();
                ShowFromTray();
            }
        }

        private void OpenTrayPanel()
        {
            var foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundBrush"];
            var muted = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"];
            var panel = _trayPanel = new Window { Title = "WinVora" };

            var ring = new StatusRing();
            var ringNumber = new TextBlock { Style = GlassMaterial.Style("WinVoraNumberStyle"), FontSize = 52, HorizontalAlignment = HorizontalAlignment.Center, Foreground = foreground };
            var ringLabel = new TextBlock { FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, Foreground = muted };
            ring.Children.Add(new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Spacing = 10,
                Children = { ringNumber, ringLabel }
            });
            var headline = new TextBlock
            {
                FontFamily = (FontFamily)Application.Current.Resources["WinVoraDisplayFontFamily"], FontSize = 22, TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Foreground = foreground
            };

            var values = new Grid { ColumnSpacing = UiMetrics.SpaceSm };
            var numbers = new List<TextBlock>();
            foreach (string key in new[] { "Stat.Cpu", "Stat.Ram", "Stat.Gpu" })
            {
                var number = new TextBlock { Text = "–", Style = GlassMaterial.Style("WinVoraNumberStyle"), FontSize = 24, Foreground = foreground };
                numbers.Add(number);
                var tile = new Border
                {
                    Style = GlassMaterial.Style("WinVoraTileStyle"), CornerRadius = new CornerRadius(UiMetrics.RowRadius), Padding = new Thickness(14, 10, 10, 12),
                    Child = new StackPanel
                    {
                        Spacing = 6,
                        Children =
                        {
                            new TextBlock { Text = Localization.T(key), FontSize = 12, Foreground = muted },
                            number
                        }
                    }
                };
                values.ColumnDefinitions.Add(new ColumnDefinition());
                Grid.SetColumn(tile, values.Children.Count);
                values.Children.Add(tile);
            }

            var open = new Button
            {
                Content = Localization.T("Tray.Open"), Style = (Style)Application.Current.Resources["WinVoraButtonStyle"],
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            AutomationProperties.SetAutomationId(open, "TrayPanelOpen");
            open.Click += (_, __) =>
            {
                CloseTrayPanel();
                RunTrayCommand(TrayCommand.Open);
            };

            var content = new Grid { Padding = new Thickness(18), RowSpacing = 14 };
            foreach (var height in new[] { new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto, GridLength.Auto })
                content.RowDefinitions.Add(new RowDefinition { Height = height });
            var ringBox = new Viewbox { Width = 152, Height = 152, Child = ring };
            var parts = new FrameworkElement[] { ringBox, headline, values, open };
            for (int row = 0; row < parts.Length; row++)
            {
                Grid.SetRow(parts[row], row);
                content.Children.Add(parts[row]);
            }

            bool effects = _uiSettings.AdvancedEffectsEnabled && !_accessibilitySettings.HighContrast &&
                Microsoft.UI.Composition.SystemBackdrops.DesktopAcrylicController.IsSupported();
            if (effects) panel.SystemBackdrop = new DesktopAcrylicBackdrop();
            byte tone = _isDarkTheme ? (byte)0x06 : (byte)0xF6;
            var root = new Grid
            {
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(effects ? (byte)0xD8 : (byte)0xFF, tone, tone, tone)),
                RequestedTheme = _isDarkTheme ? ElementTheme.Dark : ElementTheme.Light,
                UseLayoutRounding = true
            };
            root.Children.Add(content);
            root.KeyDown += (_, args) =>
            {
                if (args.Key != Windows.System.VirtualKey.Escape) return;
                args.Handled = true;
                DispatcherQueue.TryEnqueue(CloseTrayPanel);
            };
            panel.Content = root;

            _refreshTrayPanel = () =>
            {
                ring.Update(_dashboardChecks, _dashboardAlarm);
                ringNumber.Text = DashRingText.Text;
                ringLabel.Text = Localization.T("Dash.RingLabel");
                headline.Text = DashOverallBadgeText.Text;
            };
            _refreshTrayPanel();
            ring.SetTime(ClockNow);
            ring.SetAlive(FullMotion);

            if (panel.AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsResizable = presenter.IsMaximizable = presenter.IsMinimizable = false;
                presenter.IsAlwaysOnTop = true;
                presenter.SetBorderAndTitleBar(false, false);
            }
            panel.AppWindow.IsShownInSwitchers = false;
            IntPtr handle = WinRT.Interop.WindowNative.GetWindowHandle(panel);
            // Der Rest eines Dialograhmens bliebe sonst als weiße Linie stehen.
            const int style = -16, dialogFrame = 0x00400000, sizeFrame = 0x00040000, cornerPreference = 33, borderColor = 34;
            _ = SetWindowLong(handle, style, GetWindowLong(handle, style) & ~(dialogFrame | sizeFrame));
            int round = 2, line = _isDarkTheme ? 0x00403C3C : 0x00D8D4D4;
            _ = DwmSetWindowAttribute(handle, cornerPreference, ref round, sizeof(int));
            _ = DwmSetWindowAttribute(handle, borderColor, ref line, sizeof(int));
            panel.AppWindow.MoveAndResize(PlaceTrayPanel());

            bool wasActive = false;
            panel.Activated += (_, args) =>
            {
                if (args.WindowActivationState != WindowActivationState.Deactivated) wasActive = true;
                else if (wasActive) DispatcherQueue.TryEnqueue(CloseTrayPanel);
            };
            panel.Activate();
            _ = SetForegroundWindow(handle);
            if (FullMotion)
            {
                ring.Sweep();
                Motion.EnterInTurn(parts);
            }

            _trayPanelTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _trayPanelTimer.Tick += (_, __) => Measure();
            _trayPanelTimer.Start();
            Measure();
            // Nach einem Start in den Infobereich ist noch nichts geprüft.
            if (!_initialized) _trayPanelLoad ??= ObserveBackgroundTaskAsync(LoadTrayPanelDataAsync(), "Zustand für das kleine Fenster laden");

            async void Measure()
            {
                if (_trayPanelReading) return;
                _trayPanelReading = true;
                try
                {
                    var telemetry = await HardwareTelemetryService.GetSnapshotAsync(refreshSensors: true, _startupCancellation.Token);
                    if (!ReferenceEquals(_trayPanel, panel)) return;
                    double?[] loads = [telemetry.CpuPercent, telemetry.RamPercent, telemetry.Sensors.GpuLoadPercent];
                    for (int index = 0; index < loads.Length; index++)
                    {
                        numbers[index].Text = loads[index] is { } load ? $"{load:0}%" : "–";
                        numbers[index].Foreground = loads[index] is { } level ? new SolidColorBrush(ThemeTones.Load(level, _isDarkTheme)) : foreground;
                    }
                    ring.SetLoad(telemetry.CpuPercent);
                }
                catch (OperationCanceledException) { }
                catch (Exception ex) { Logger.LogErrorOnce("Werte für das kleine Fenster lesen", ex); }
                finally { _trayPanelReading = false; }
            }
        }

        private async Task LoadTrayPanelDataAsync()
        {
            await LoadDeferredStartupDataAsync();
            await LoadWingetAtStartupInBackgroundAsync();
        }

        private void CloseTrayPanel()
        {
            if (_trayPanel is not { } panel) return;
            _trayPanel = null;
            _refreshTrayPanel = null;
            _trayPanelTimer?.Stop();
            _trayPanelTimer = null;
            _trayPanelClosedAt = Environment.TickCount64;
            panel.Close();
        }

        // Direkt am Symbol, aber immer ganz im freien Bereich neben der Taskleiste.
        private RectInt32 PlaceTrayPanel()
        {
            RectInt32 icon = _tray?.GetIconArea() ?? default;
            RectInt32 area = icon.Width > 0
                ? DisplayArea.GetFromPoint(new PointInt32(icon.X, icon.Y), DisplayAreaFallback.Nearest).WorkArea
                : DisplayArea.Primary.WorkArea;
            double scale = 1;
            IntPtr monitor = MonitorFromPoint(new PointInt32(area.X + area.Width / 2, area.Y + area.Height / 2), 2);
            if (GetDpiForMonitor(monitor, 0, out uint dpi, out _) == 0) scale = dpi / 96d;
            double text = _uiSettings.TextScaleFactor;
            return TrayPanelPlacement.Find(area, icon, (int)(TrayPanelWidth * scale * Math.Min(text, 1.4)), (int)(TrayPanelHeight * scale * Math.Min(text, 1.4)), (int)(TrayPanelGap * scale));
        }

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern int GetWindowLong(IntPtr window, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        private static extern int SetWindowLong(IntPtr window, int index, int value);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetForegroundWindow(IntPtr window);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(PointInt32 point, uint flags);

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
    }

    internal static class TrayPanelPlacement
    {
        public static RectInt32 Find(RectInt32 area, RectInt32 icon, int width, int height, int gap)
        {
            width = Math.Min(width, area.Width - 2 * gap);
            height = Math.Min(height, area.Height - 2 * gap);
            // Ohne bekanntes Symbol sitzt es unten rechts, wo die Uhr meistens ist.
            int x = icon.Width > 0 ? icon.X + icon.Width / 2 - width / 2 : area.X + area.Width;
            int y = icon.Width > 0 && icon.Y < area.Y + area.Height / 2 ? icon.Y + icon.Height + gap : area.Y + area.Height;
            return new RectInt32(Math.Clamp(x, area.X + gap, area.X + area.Width - width - gap),
                Math.Clamp(y, area.Y + gap, area.Y + area.Height - height - gap), width, height);
        }
    }
}
