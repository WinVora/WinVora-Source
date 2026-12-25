using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Threading.Tasks;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private TrayIconService? _tray;
        private bool _hiddenInTray;
        private bool _trayForNotice;
        private bool _exitRequested;
        private bool _startupCompleted;
        private bool _trayHintShown;
        private TrayCommand _pendingTrayCommand;

        private bool TrayWanted =>
            _settings.ShowTrayIcon || _settings.KeepRunningInTray || (_settings.AutoStartWithWindows && _settings.AutoStartMinimized) || _trayForNotice;

        // Blendet das Symbol passend zu den Einstellungen ein oder aus.
        private bool ApplyTraySettings()
        {
            if (!TrayWanted)
            {
                _tray?.Dispose();
                _tray = null;
                return false;
            }

            if (_tray == null)
            {
                _tray = new TrayIconService(() => new[]
                {
                    (TrayCommand.Open, Localization.T("Tray.Open")),
                    (TrayCommand.CheckUpdates, Localization.T("Tray.CheckUpdates")),
                    (TrayCommand.PcCheck, Localization.T("Tray.PcCheck")),
                    (TrayCommand.None, ""),
                    (TrayCommand.Exit, Localization.T("Tray.Exit"))
                });
                _tray.CommandInvoked += command => DispatcherQueue.TryEnqueue(() => RunTrayCommand(command));
                // Beim Abmelden, Herunterfahren und bei Installern darf das
                // Schließen nicht mehr in den Infobereich umgeleitet werden.
                _tray.SessionEnding += ending => _exitRequested = ending;
                _tray.CloseRequestedByInstaller += () => DispatcherQueue.TryEnqueue(ExitNow);
            }
            return _tray.Show("WinVora");
        }

        // Start mit Windows: Das Fenster bleibt zu und lädt erst beim Öffnen.
        internal bool TryStartInTray()
        {
            if (!ApplyTraySettings()) return false;
            _hiddenInTray = true;
            Logger.Log("WinVora wurde minimiert im Infobereich gestartet.");
            return true;
        }

        private bool TryHideToTray()
        {
            // Ohne sichtbares Symbol käme man nicht mehr an WinVora heran.
            if (!_settings.KeepRunningInTray || !ApplyTraySettings()) return false;

            CloseSecondaryWindows();
            SaveWindowPlacement();
            _hiddenInTray = true;
            _liveUsageTimer?.Stop();
            StopProcessAnalysis();
            AppWindow.Hide();

            if (!_trayHintShown)
            {
                _trayHintShown = true;
                _tray!.ShowNotification(Localization.T("Tray.HintTitle"), Localization.T("Tray.HintText"));
            }
            return true;
        }

        internal void ShowFromTray()
        {
            bool wasHidden = _hiddenInTray;
            _hiddenInTray = false;
            AppWindow.Show();
            if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
                presenter.Restore();
            Activate();
            WindowActivationService.BringToFront(this);

            // Beim allerersten Öffnen übernimmt der normale Startablauf.
            if (!wasHidden || !_startupCompleted) return;
            if (ShowsLiveUsage) StartLiveUsageTimer();
            if (_currentPageKey == "Processes")
                _ = ObserveBackgroundTaskAsync(StartProcessAnalysisAsync(), "Prozessanalyse fortsetzen");
        }

        private void RunTrayCommand(TrayCommand command)
        {
            if (command == TrayCommand.Panel)
            {
                ToggleTrayPanel();
                return;
            }
            if (command == TrayCommand.Exit)
            {
                _ = ObserveBackgroundTaskAsync(RequestExitAsync(), "WinVora beenden");
                return;
            }

            ShowFromTray();
            // Während des ersten Ladens würde die Startseite den Wechsel überschreiben.
            if (!_startupCompleted) _pendingTrayCommand = command;
            else ExecutePageCommand(command);
        }

        private void ExecutePageCommand(TrayCommand command)
        {
            if (command == TrayCommand.CheckUpdates)
            {
                OpenPage("Updates");
            }
            else if (command == TrayCommand.PcCheck)
            {
                OpenPage("Performance");
            }
        }

        private void CompleteStartup()
        {
            _startupCompleted = true;
            var command = _pendingTrayCommand;
            _pendingTrayCommand = TrayCommand.None;
            ExecutePageCommand(command);
        }

        private bool HasRunningWork =>
            _isUpdatingWinget || _isLoadingStorage || _storageAnalysisCancellation != null ||
            _isUninstalling || (_isDeletingStorage && !_automationRunning);

        private async Task RequestExitAsync()
        {
            if (HasRunningWork)
            {
                ShowFromTray();
                if (!await ConfirmCloseWithRunningWorkAsync()) return;
            }
            ExitNow();
        }

        // Ein offenes Nebenfenster hält den Prozess sonst unsichtbar am Leben,
        // und der nächste Start würde an diese Instanz weitergereicht.
        private void CloseSecondaryWindows()
        {
            _settingsWindow?.Close();
            _changelogWindow?.Close();
            _betaHubWindow?.Close();
            CloseTrayPanel();
        }

        private void ExitNow()
        {
            _exitRequested = true;
            CloseSecondaryWindows();
            _tray?.Dispose();
            _tray = null;
            Close();
        }

        // Für den eigenen Updater: sofort beenden, das Symbol vorher entfernen.
        private void ExitForInstaller()
        {
            _exitRequested = true;
            CloseSecondaryWindows();
            _tray?.Dispose();
            _tray = null;
            Application.Current.Exit();
        }

        private void ShowBackgroundNotification(string title, string text, InfoBarSeverity severity)
        {
            if (NotificationService.Show(title, text)) return;
            // Ohne die Windows-Meldung braucht der Hinweis ein Symbol im Infobereich, notfalls nur kurz.
            if (_tray == null) _ = ShowTrayForNoticeAsync();
            if (_tray?.ShowNotification(title, text) == true) return;
            ShowInfo($"{title}: {text}", severity);
        }

        private async Task ShowTrayForNoticeAsync()
        {
            _trayForNotice = true;
            ApplyTraySettings();
            await Task.Delay(TimeSpan.FromSeconds(30));
            _trayForNotice = false;
            if (!_startupCancellation.IsCancellationRequested) ApplyTraySettings();
        }
    }
}
