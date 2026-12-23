using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.ViewManagement;
using ToolkitControls = CommunityToolkit.WinUI.Controls;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        // Nur beim allerersten Aktivieren die Startseite laden,
        // nicht bei jedem Fokuswechsel (Alt-Tab etc.).
        // Zeigt beim allerersten Start eine einmalige Sprachauswahl. Wird nur
        // gezeigt, solange _settings.HasChosenLanguage noch false ist.
        private async Task ShowFirstRunLanguagePromptAsync()
        {
            var languageCombo = new ComboBox
            {
                Width = 220,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            PreventClosedComboBoxWheelChange(languageCombo);
            languageCombo.Items.Add(new ComboBoxItem { Content = "Deutsch", Tag = "de" });
            languageCombo.Items.Add(new ComboBoxItem { Content = "English", Tag = "en" });
            languageCombo.SelectedIndex = 0;

            var panel = new StackPanel { Spacing = 16 };
            panel.Children.Add(new TextBlock
            {
                Text = "In welcher Sprache soll WinVora angezeigt werden?\nIn which language should WinVora be displayed?",
                TextWrapping = TextWrapping.Wrap
            });
            panel.Children.Add(languageCombo);

            var dialog = new ContentDialog
            {
                Title = "Sprache wählen / Choose Language",
                Content = panel,
                PrimaryButtonText = "OK",
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = this.Content.XamlRoot
            };

            await dialog.ShowThemedAsync();

            var selectedTag = (languageCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "de";

            _settings.Language = selectedTag;
            _settings.HasChosenLanguage = true;
            _settings.Save();

            Localization.CurrentLanguage = _settings.Language;
            ApplyLanguage();
        }

        private async void MainWindow_Activated(object sender, WindowActivatedEventArgs e)
        {
            if (_initialized) return;
            _initialized = true;

            this.Activated -= MainWindow_Activated;

            await LoadInitialDataAsync();

            // Nach der Startoptimierung ist WinVora häufig schon nach gut einer
            // Sekunde fertig. Der Ladebildschirm bleibt mindestens drei Sekunden
            // sichtbar, damit Logo, Animation und Abschlusszustand nicht nur
            // kurz aufblitzen. Langsame Starts werden dadurch nicht verlängert.
            TimeSpan minimumStartupOverlayTime = TimeSpan.FromSeconds(3);
            TimeSpan remainingOverlayTime = minimumStartupOverlayTime - _startupOverlayLifetime.Elapsed;
            if (remainingOverlayTime > TimeSpan.Zero)
            {
                try
                {
                    await Task.Delay(remainingOverlayTime, _startupCancellation.Token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }

            // Responsive Umbauten während des verdeckten Startladens können
            // die Scroll-Ankerposition verschieben. Vor dem Einblenden immer
            // garantiert am echten Seitenanfang starten.
            RootGrid.UpdateLayout();
            MainContentScrollViewer.ChangeView(null, 0, null, disableAnimation: true);
            HideStartupOverlay();
            CompleteStartup();
            _ = LoadDeferredProgramDataAsync();
            _ = LoadWingetAtStartupInBackgroundAsync();

            // BUGFIX: ContentDialog.ShowThemedAsync() direkt beim allerersten
            // Activated-Event aufzurufen (bevor das Fenster überhaupt einmal
            // fertig gerendert wurde) blockiert auf manchen Systemen komplett -
            // der Bildschirm blieb schwarz mit Warte-Cursor, ohne Fehler im Log.
            // Jetzt läuft die Sprachauswahl erst, NACHDEM das Fenster normal
            // geladen und gezeichnet wurde.
            if (!_settings.HasChosenLanguage)
            {
                await ShowFirstRunLanguagePromptAsync();
                if (!_settings.IntroductionDone) await ShowIntroductionAsync();
            }

            ShowSelfUpdateNotice();
            ShowSettingsLoadNotice();

            // Läuft bewusst NICHT awaited hier - der Start soll dadurch nicht
            // verzögert werden. Läuft im Hintergrund und zeigt bei Erfolg nur
            // still den kleinen Badge am Einstellungen-Button an.
            _ = CheckForUpdateInBackgroundAsync();
        }

        // Stille Update-Prüfung im Hintergrund (kein Dialog, keine Störung) -
        // zeigt bei Erfolg nur den kleinen roten Badge am Einstellungen-Button.
        private async Task CheckForUpdateInBackgroundAsync()
        {
            try
            {
                var update = await UpdateService.CheckForUpdateAsync(
                    CurrentVersion,
                    _settings.UpdateChannel == "Beta",
                    _startupCancellation.Token);
                if (update != null)
                {
                    _pendingUpdateInfo = update;
                    UpdateAvailableBadge.Visibility = Visibility.Visible;
                    UpdateNavigationAccessibility();
                    Logger.Log($"Hintergrund-Update-Check: Version {update.Version} verfügbar.");
                }
            }
            catch (Exception ex)
            {
                // Bewusst nur geloggt, kein Fehlerdialog - das ist eine stille
                // Hintergrundprüfung, die den Nutzer nicht stören soll.
                Logger.LogError("CheckForUpdateInBackgroundAsync", ex);
            }
        }

        // Sagt nach dem Neustart, ob das eigene Update angekommen ist.
        private void ShowSelfUpdateNotice()
        {
            var (outcome, update) = SelfUpdateTracker.Default.Resolve(CurrentVersion);
            if (outcome == SelfUpdateOutcome.Installed)
            {
                Logger.Log($"WinVora-Update abgeschlossen: {update!.FromVersion} -> {CurrentVersion}.");
                ShowInfo(Localization.F("SelfUpdate.Installed", CurrentVersion), InfoBarSeverity.Success);
            }
            else if (outcome == SelfUpdateOutcome.Failed)
            {
                Logger.Log($"WinVora-Update auf {update!.TargetVersion} nicht abgeschlossen, installiert ist {CurrentVersion}. " +
                    $"Installer-Protokoll: {SelfUpdateTracker.InstallerLogPath}");
                ShowInfo(Localization.F("SelfUpdate.Failed", update.TargetVersion, CurrentVersion), InfoBarSeverity.Warning);
            }
        }

        private void ShowSettingsLoadNotice()
        {
            string? message = AppSettings.LoadOutcome switch
            {
                SettingsLoadOutcome.Restored => Localization.T("SettingsFile.Restored"),
                SettingsLoadOutcome.Defaults => Localization.T("SettingsFile.Defaults"),
                SettingsLoadOutcome.Unavailable => Localization.T("SettingsFile.Unavailable"),
                _ => null
            };
            if (message != null) ShowInfo(message, InfoBarSeverity.Warning);
        }

        // BUGFIX: Der Ladebildschirm wurde vorher sofort wieder ausgeblendet,
        // ohne dass irgendetwas geladen wurde - man landete auf einer leeren
        // Übersicht ("--%"), die sich erst danach sichtbar aufgebaut hat.
        // Jetzt bleibt der Ladebildschirm sichtbar, bis Systeminfos und
        // Winget-Status wirklich fertig geladen sind.
        private async Task LoadInitialDataAsync()
        {
            // Nur den leichten CPU-Zähler vorbereiten. Die native Sensorbibliothek
            // wird erst einige Sekunden später beziehungsweise bei Bedarf geladen.
            _ = Task.Run(HardwareTelemetryService.WarmUp);

            StartupStatusText.Text = Localization.CurrentLanguage == "en" ? "Preparing interface..." : "Oberfläche wird vorbereitet...";
            StartupProgressBar.Value = 1;
            StartupProgressText.Text = Localization.CurrentLanguage == "en" ? "Step 1 of 2" : "Schritt 1 von 2";
            StartLiveUsageTimer();

            // Letzte bekannte Werte sofort einsetzen. Die frische Abfrage
            // ersetzt sie anschließend im Hintergrund. Dadurch startet das
            // Dashboard auch offline nicht mehr mit leeren Platzhaltern.
            if (StartupSnapshotCache.TryLoad(out var cachedStartupSnapshot, out var cacheTimeUtc))
            {
                _cachedSnapshot = cachedStartupSnapshot;
                ApplySnapshot(cachedStartupSnapshot);
                Logger.Log($"Startcache angewendet (Stand {cacheTimeUtc.ToLocalTime():G}).");
            }

            // Konfigurierte Startseite anzeigen (Standard: Übersicht).
            switch (_settings.StartupPage)
            {
                case "System":
                    TrySetPage("System");
                    break;

                case "Updates":
                    TrySetPage("Updates");
                    break;

                case "Storage":
                    TrySetPage("Storage");
                    break;

                default:
                    TrySetPage("Übersicht");
                    break;
            }
            StartupStatusText.Text = Localization.CurrentLanguage == "en" ? "Interface ready" : "Oberfläche bereit";
            StartupProgressBar.Value = 2;
            StartupProgressText.Text = Localization.CurrentLanguage == "en" ? "Step 2 of 2" : "Schritt 2 von 2";

            // Ab hier ist der sichtbare Start wirklich abgeschlossen. Frische
            // Systemwerte werden bewusst als getrennte Hintergrundarbeit geladen.
            _initialBackgroundRefresh = LoadDeferredStartupDataAsync();
            _ = ObserveBackgroundTaskAsync(_initialBackgroundRefresh, "Startdaten im Hintergrund laden");
        }

        private async Task LoadDeferredStartupDataAsync()
        {
            var timer = Stopwatch.StartNew();
            var cancellationToken = _startupCancellation.Token;

            async Task LoadSystemAsync()
            {
                try
                {
                    var dashboardSnapshot = await StartupPerformanceTracker.MeasureAsync(
                        "Dashboard-Systeminformationen",
                        () => SystemInfoProvider.GetDashboardSnapshotAsync(cancellationToken));
                    // Falls der Nutzer während dieser kurzen Hintergrundphase
                    // bereits die Systeminfo geöffnet hat, darf der kleine
                    // Dashboard-Snapshot den inzwischen vollständigen Stand
                    // nicht wieder überschreiben.
                    if (!_fullSystemSnapshotLoaded)
                    {
                        _cachedSnapshot = dashboardSnapshot;
                        ApplySnapshot(dashboardSnapshot);
                    }
                }
                catch (Exception ex) { Logger.LogError("Startladen Systeminformationen", ex); }
            }

            var securityTask = SystemInfoProvider.GetFastSecurityStatusAsync(cancellationToken);
            var systemTask = LoadSystemAsync();
            Task storageTask = _currentPageKey == "Storage" ? LoadStorage() : Task.CompletedTask;

            async Task FinishSystemStageAsync()
            {
                (string Antivirus, string Firewall)? fastSecurity = null;
                try
                {
                    fastSecurity = await securityTask;
                    cancellationToken.ThrowIfCancellationRequested();
                }
                catch (OperationCanceledException) { return; }
                catch (Exception ex) { Logger.LogError("Schnelle Sicherheitsprüfung", ex); }

                await systemTask;

                // GetFullSnapshotAsync lädt die langsamen Sicherheitsdetails
                // bewusst noch nicht. Deshalb den schnellen Status erst nach
                // dem übrigen Snapshot anwenden, damit leere Detailwerte ihn
                // nicht wieder mit „Nicht prüfbar“ überschreiben.
                if (fastSecurity is { } security)
                {
                    if (_cachedSnapshot != null)
                    {
                        _cachedSnapshot.DefenderStatus = security.Antivirus;
                        _cachedSnapshot.FirewallStatus = security.Firewall;
                    }
                    ApplyDashboardSecurityStatus(security.Antivirus, security.Firewall);
                    Logger.Log($"Sicherheitsstatus: Virenschutz={security.Antivirus}, Firewall={security.Firewall}");
                }
                if (_cachedSnapshot != null)
                {
                    var snapshotForCache = _cachedSnapshot.Clone();
                    _ = Task.Run(() => StartupSnapshotCache.Save(snapshotForCache));
                }
            }

            await FinishSystemStageAsync();
            if (cancellationToken.IsCancellationRequested) return;

            await storageTask;
            if (cancellationToken.IsCancellationRequested) return;

            await StartupPerformanceTracker.MeasureAsync("Dashboard", PopulateDashboardWidgetsAsync);
            _ = ObserveBackgroundTaskAsync(RefreshDriveWarningAsync(), "Laufwerkszustand prüfen");
            Logger.Log($"Alle Startdaten geladen: {timer.ElapsedMilliseconds} ms.");
        }

        private async Task LoadDeferredProgramDataAsync()
        {
            if (_startupCancellation.IsCancellationRequested) return;
            try
            {
                await Task.Yield();
                // Wer sofort die Deinstallieren-Seite öffnet, hat die Liste schon geladen.
                // Der Vergleich der PC-Veränderungen muss trotzdem laufen.
                if (_installedPrograms.Count == 0)
                    _installedPrograms = await StartupPerformanceTracker.MeasureAsync(
                        "Installierte Programme (Hintergrund)",
                        () => Task.Run(() => InstalledProgramsService.GetInstalledPrograms(resolveIcons: false),
                            _startupCancellation.Token));
                if (_startupCancellation.IsCancellationRequested) return;
                DashInstalledCountText.Text = _installedPrograms.Count.ToString();
                if (_pcChangeSummary == null) await LoadPcChangesAsync();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Logger.LogError("Programmliste im Hintergrund laden", ex);
                DashInstalledCountText.Text = "N/A";
            }
        }

        private static async Task ObserveBackgroundTaskAsync(Task task, string context)
        {
            try { await task.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Logger.LogError(context, ex); }
        }
    }
}
