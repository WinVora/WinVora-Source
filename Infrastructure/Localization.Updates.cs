using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetUpdateStrings() =>
            new Dictionary<string, (string De, string En)>
            {
                ["Update.ForceCloseTitle"] = ("Programm reagiert nicht", "App is not responding"),
                ["Update.ForceCloseMessage"] = (
                    "{0} konnte nicht normal geschlossen werden. Möchtest du das Programm jetzt zwangsweise beenden? Nicht gespeicherte Eingaben können verloren gehen.",
                    "{0} could not be closed normally. Do you want to force close it now? Unsaved work may be lost."),
                ["Update.ForceCloseAction"] = ("Zwangsweise beenden", "Force close"),
                ["Update.CloseCancelled"] = ("Das Programm wurde nicht beendet. Das Update wurde abgebrochen.", "The app was not closed. The update was cancelled."),
                ["Update.CloseFailed"] = ("{0} konnte nicht geschlossen werden. Schließe das Programm manuell und versuche es erneut.", "{0} could not be closed. Close the app manually and try again."),
                ["Update.IncomparableVersions"] = (
                    "{0}: Installiert ist {1}. WinGet nennt {2}, das ist die Nummer von Googles Installationsprogramm und kein neueres Update. Die App aktualisiert sich selbst über den Google Updater.",
                    "{0}: Version {1} is installed. WinGet lists {2}, which is the number of Google's installer and not a newer update. The app updates itself through Google Updater."),
                ["Update.IneffectiveTitle"] = ("Updates ohne Wirkung", "Updates without effect"),
                ["Update.IneffectiveBadge"] = ("Version unverändert", "Version unchanged"),
                ["Update.IneffectiveDescription"] = (
                    "Das Update auf {1} lief am {2} durch, installiert ist aber weiterhin {0}. WinVora bietet es erst wieder an, wenn sich eine der Versionsnummern ändert.",
                    "The update to {1} ran on {2}, but {0} is still installed. WinVora will offer it again only when one of the version numbers changes."),
                ["Update.WaitingBadge"] = ("Neustart ausstehend", "Restart pending"),
                ["Update.WaitingDescription"] = (
                    "Das Update auf {1} wurde am {2} installiert und wird erst nach einem Windows-Neustart wirksam. Bis dahin meldet Windows noch {0}.",
                    "The update to {1} was installed on {2} and takes effect after a Windows restart. Until then, Windows still reports {0}."),
                ["Update.OfferAgain"] = ("Trotzdem wieder anbieten", "Offer again anyway"),
                ["Update.OfferAgainFor"] = ("Update für {0} wieder anbieten", "Offer the update for {0} again"),
                ["Update.NoOther"] = ("Keine weiteren Updates", "No other updates"),
                ["Update.NoOtherHint"] = ("Unten stehen Updates, die bereits liefen und die Version nicht geändert haben.", "Below are updates that already ran and did not change the version."),
                ["SelfUpdate.Installed"] = (
                    "WinVora wurde auf Version {0} aktualisiert.",
                    "WinVora was updated to version {0}."),
                ["SelfUpdate.Failed"] = (
                    "Das WinVora-Update auf {0} wurde nicht abgeschlossen. Du nutzt weiterhin Version {1}. Versuche es in den Einstellungen noch einmal.",
                    "The WinVora update to {0} was not completed. You are still using version {1}. Try again in Settings."),
                ["Settings.IntervalSecond"] = ("{0} Sekunde", "{0} second"),
                ["Settings.IntervalSeconds"] = ("{0} Sekunden", "{0} seconds"),

                ["Updates.Install1Update"] = ("1 Update installieren", "Install 1 update"),
                ["Updates.InstallOneUpdate"] = ("{0} Update installieren", "Install {0} update"),
                ["Updates.InstallUpdates"] = ("{0} Updates installieren", "Install {0} updates"),
                ["Updates.1AppHasUpdate"] = ("1 App hat ein Update", "1 app has an update"),
                ["Updates.AppsHaveUpdates"] = ("{0} Apps haben Updates", "{0} apps have updates"),
                ["Updates.ShowingOfUpdates"] = ("{0} von {1} Updates angezeigt", "Showing {0} of {1} updates"),
                ["Updates.CheckingProgramUpdates"] = ("Programm-Updates werden geprüft...", "Checking program updates..."),
                ["Updates.CheckingAvailableUpdates"] = ("Verfügbare Updates werden geprüft...", "Checking available updates..."),
                ["Updates.WinGetDidNotRespondWithin"] = (
                    "WinGet hat innerhalb von 75 Sekunden nicht geantwortet. Der Prozess wurde beendet; prüfe die eingerichteten Paketquellen und versuche es erneut.",
                    "WinGet did not respond within 75 seconds. The process was stopped; check the configured package sources and try again."),
                ["Updates.WingetWasNotFound"] = ("winget wurde nicht gefunden", "winget was not found"),
                ["Updates.WingetIsNotInstalledOr"] = (
                    "winget ist nicht installiert oder nicht im PATH verfügbar. Installiere den \"App Installer\" (Windows-Paketmanager) über den Microsoft Store und starte WinVora danach neu.",
                    "winget is not installed or not available in PATH. Install the \"App Installer\" (Windows Package Manager) from the Microsoft Store and restart WinVora afterwards."),
                ["Updates.TechnicalDetails"] = ("Technische Details", "Technical details"),
                ["Updates.NoAdditionalDetails"] = ("Keine weiteren Details.", "No additional details."),
                ["Updates.CopyDetails"] = ("Details kopieren", "Copy details"),
                ["Updates.UpdatesCouldNotBeChecked"] = ("Updates konnten nicht geprüft werden", "Updates could not be checked"),
                ["Updates.CheckYourInternetConnectionAnd"] = (
                    "Prüfe deine Internetverbindung und versuche es erneut.",
                    "Check your internet connection and try again."),
                ["Updates.TryAgain"] = ("Erneut versuchen", "Try again"),
                ["Updates.InstallationAsAdministratorWasNot"] = (
                    "Die Installation als Administrator wurde nicht gestartet.",
                    "Installation as administrator was not started."),
                ["Updates.AdministratorPermissionRequired"] = ("Administratorrechte erforderlich", "Administrator permission required"),
                ["Updates.AppMustBeClosed"] = ("App muss geschlossen werden", "App must be closed"),
                ["Updates.WinVoraWillCloseForThis"] = (
                    "WinVora schließt {0} für dieses Update. Zusätzlich sind Administratorrechte erforderlich. Nicht gespeicherte Eingaben in {0} können verloren gehen. Anschließend bittet Windows um eine Bestätigung.",
                    "WinVora will close {0} for this update. Administrator permission is also required. Unsaved input in {0} may be lost. Windows will ask for confirmation after you continue."),
                ["Updates.WinVoraWillCloseForThisUpdate"] = (
                    "WinVora schließt {0} für dieses Update. Nicht gespeicherte Eingaben können verloren gehen.",
                    "WinVora will close {0} for this update. Unsaved input may be lost."),
                ["Updates.CanOnlyBeUpdatedWith"] = (
                    "{0} kann nur mit Administratorrechten aktualisiert werden. Nach dem Fortfahren bittet Windows um eine Bestätigung.",
                    "{0} can only be updated with administrator permission. Windows will ask for confirmation after you continue."),
                ["Updates.InstallAsAdministrator"] = ("Als Administrator installieren", "Install as administrator"),
                ["Updates.CloseAndInstall"] = ("Schließen und installieren", "Close and install"),
                ["Updates.AdministratorApproval"] = ("Administratorbestätigung", "Administrator approval"),
                ["Updates.NeedsAdministratorApproval"] = ("{0} benötigt eine Administratorbestätigung...", "{0} needs administrator approval..."),
                ["Updates.UpdateProcessWasCancelled"] = ("Der Updatevorgang wurde abgebrochen.", "The update process was cancelled."),
                ["Updates.UpdateProcessEndedUnexpectedlyWinVora"] = (
                    "Der Updatevorgang wurde unerwartet beendet. WinVora hat die Update-Steuerung zurückgesetzt.",
                    "The update process ended unexpectedly. WinVora has reset the update controls."),
                ["Updates.NoPackagesSelected"] = ("Keine Pakete ausgewählt.", "No packages selected."),
                ["Updates.LowBattery"] = ("Niedriger Akkustand", "Low battery"),
                ["Updates.BatteryIsAtConnectPC"] = (
                    "Der Akkustand liegt bei {0} %. Schließe den PC vor der Updateinstallation an das Stromnetz an.",
                    "The battery is at {0}%. Connect the PC to power before installing updates."),
                ["Updates.ContinueAnyway"] = ("Trotzdem fortfahren", "Continue anyway"),
                ["Updates.InstallSelectedUpdates"] = ("Ausgewählte Updates installieren?", "Install selected updates?"),
                ["Updates.EAAppIsSelectedIts"] = (
                    "Die EA App ist ausgewählt. Ihr Installer hat diesen PC bereits ohne Warnung neu gestartet. WinVora öffnet Installer jetzt sichtbar, trotzdem kann ein Hersteller-Installer einen Neustart anfordern oder auslösen. Speichere vor dem Fortfahren deine Arbeit.",
                    "The EA app is selected. Its installer previously restarted this PC without warning. WinVora will now open installers visibly, but a publisher installer may still request or initiate a restart. Save your work before continuing."),
                ["Updates.PublisherInstallersWillBeShown"] = (
                    "Die Installer der Hersteller werden sichtbar geöffnet. Einige Installer können einen Neustart verlangen. Speichere vor dem Fortfahren deine Arbeit.",
                    "Publisher installers will be shown visibly. Some installers may request a restart. Save your work before continuing."),
                ["Updates.Install"] = ("Installieren", "Install"),
                ["Updates.Downloading"] = ("Wird heruntergeladen", "Downloading"),
                ["Updates.InstallerIsRunning"] = ("Installer läuft", "Installer is running"),
                ["Updates.WaitingForCompletion"] = ("Warte auf Abschluss", "Waiting for completion"),
                ["Updates.Remaining"] = ("Restzeit", "Remaining"),
                ["Updates.Installing"] = ("Wird installiert", "Installing"),
                ["Updates.InstallingNamed"] = ("{0} wird installiert...", "Installing {0}..."),
                ["Updates.Updating"] = ("{0} wird aktualisiert...", "Updating {0}..."),
                ["Updates.InstallingCount"] = ("Installiere {0} ({1}/{2})...", "Installing {0} ({1}/{2})..."),
                ["Updates.InstalledWindowsReportsThatRestart"] = (
                    "Installiert; Windows meldet einen erforderlichen Neustart.",
                    "Installed; Windows reports that a restart is required."),
                ["Updates.Installed"] = ("✓ Installiert", "✓ Installed"),
                ["Updates.VersionUnchanged"] = ("Version unverändert", "Version unchanged"),
                ["Updates.VerifyingInstalledVersions"] = ("Installierte Versionen werden überprüft...", "Verifying installed versions..."),
                ["Updates.Verifying"] = ("Wird geprüft", "Verifying"),
                ["Updates.UpdateProcessCancelled"] = ("Updatevorgang abgebrochen.", "Update process cancelled."),
                ["Updates.FinishedWithError"] = ("Mit {0} Fehler(n) beendet.", "Finished with {0} error(s)."),
                ["Updates.FinishedNotEveryUpdateTook"] = ("Beendet. Nicht jedes Update hat gewirkt.", "Finished. Not every update took effect."),
                ["Updates.AllSelectedProgramsWereInstalled"] = ("Alle ausgewählten Programme wurden installiert.", "All selected programs were installed."),
                ["Updates.AllSelectedUpdatesWereInstalled"] = ("Alle ausgewählten Updates wurden installiert.", "All selected updates were installed."),
                ["Updates.ProgramInstalled"] = ("{0} Programm(e) installiert", "{0} program(s) installed"),
                ["Updates.ProgramUpdated"] = ("{0} Programm(e) aktualisiert", "{0} program(s) updated"),
                ["Updates.UpdatesFinishedWindowsNotificationWas"] = (
                    "Updates abgeschlossen. Die Windows-Benachrichtigung war nicht verfügbar; deshalb erscheint diese Meldung in WinVora.",
                    "Updates finished. The Windows notification was unavailable, so this message is shown in WinVora."),
                ["Updates.CancellingCurrentInstaller"] = ("Aktueller Installer wird abgebrochen...", "Cancelling current installer..."),
                ["Updates.PostponedAndIgnoredUpdates"] = ("Zurückgestellte und ignorierte Updates", "Postponed and ignored updates"),
                ["Updates.PermanentlyIgnored"] = ("Dauerhaft ignoriert", "Permanently ignored"),
                ["Updates.Restore"] = ("Wieder anzeigen", "Restore"),
                ["Updates.Postponed"] = ("Zurückgestellt", "Postponed"),
                ["Updates.Ignored"] = ("Ignoriert", "Ignored"),
                ["Updates.NoUpdatesAvailable"] = ("Keine Updates verfügbar", "No updates available"),
                ["Updates.EverythingIsUpToDate"] = ("Alles ist aktuell", "Everything is up to date"),
                ["Updates.NoProgramUpdatesWereFound"] = ("Es wurden keine Programm-Updates gefunden.", "No program updates were found."),
                ["Updates.Hidden"] = (" · {0} ausgeblendet", " · {0} hidden"),
                ["Updates.SelectUpdateFor"] = ("Update für {0} auswählen", "Select update for {0}"),
                ["Updates.PostponeOrIgnoreUpdate"] = ("Update zurückstellen oder ignorieren", "Postpone or ignore update"),
                ["Updates.HideFor1Day"] = ("1 Tag zurückstellen", "Hide for 1 day"),
                ["Updates.HideFor7Days"] = ("7 Tage zurückstellen", "Hide for 7 days"),
                ["Updates.HideFor30Days"] = ("30 Tage zurückstellen", "Hide for 30 days"),
                ["Updates.IgnorePermanently"] = ("Dauerhaft ignorieren", "Ignore permanently"),
                ["Updates.ShowTechnicalPackageDetails"] = ("Technische Paketdetails anzeigen", "Show technical package details"),
                ["Updates.Ready"] = ("Bereit", "Ready"),
                ["Updates.ClosesAppAdministratorApproval"] = ("Schließt App  ·  Administratorbestätigung", "Closes app  ·  Administrator approval"),
                ["Updates.ClosesApp"] = ("Schließt App", "Closes app"),
                ["Updates.AvailableUpdateFor"] = ("Verfügbares Update für {0}", "Available update for {0}"),
                ["Updates.WasPostponedForDay"] = ("{0} wurde für {1} Tag(e) zurückgestellt.", "{0} was postponed for {1} day(s)."),
                ["Updates.WillBeIgnoredPermanently"] = ("{0} wird dauerhaft ignoriert.", "{0} will be ignored permanently."),
                ["Updates.InstallerFinishedWithoutErrorBut"] = (
                    "Der Installer lief ohne Fehler durch, die installierte Version ist aber gleich geblieben. WinVora bietet dieses Update erst wieder an, wenn sich eine der Versionsnummern ändert.",
                    "The installer finished without an error, but the installed version stayed the same. WinVora will offer this update again only when one of the version numbers changes."),
                ["Updates.Successful"] = ("{0} erfolgreich", "{0} successful"),
                ["Updates.Failed"] = ("{0} fehlgeschlagen", "{0} failed"),
                ["Updates.Restart"] = ("{0} Neustart", "{0} restart"),
                ["Updates.Unchanged"] = ("{0} unverändert", "{0} unchanged"),
                ["Updates.Cancelled"] = ("{0} abgebrochen", "{0} cancelled"),
                ["Updates.UnchangedMeansInstallerFinishedBut"] = (
                    "Unverändert bedeutet: Der Installer wurde beendet, das Programm hat aber weiterhin die vorherige Version. WinVora versucht ein solches Update nicht immer wieder. Du findest es am Ende der Updates-Seite.",
                    "Unchanged means the installer finished, but the program still has its previous version. WinVora does not keep retrying such an update. You can find it at the end of the Updates page."),
                ["Updates.RestartRequired"] = ("Neustart erforderlich: ", "Restart required: "),
                ["Updates.Recommended"] = ("Empfehlung: ", "Recommended: "),
                ["Updates.RetryThisUpdate"] = ("Dieses Update erneut versuchen", "Retry this update"),
                ["Updates.OpenRepairRollbackOptions"] = ("Reparatur-/Rollback-Optionen öffnen", "Open repair / rollback options"),
                ["Updates.OpensWindowsInstalledAppsSelect"] = (
                    "Öffnet die installierten Apps in Windows. Wähle dort das betroffene Programm für Reparatur, Deinstallation oder Rollback.",
                    "Opens Windows Installed apps. Select the affected app for repair, uninstall or rollback options."),
                ["Updates.CheckVersionAgain"] = ("Version erneut prüfen", "Check version again"),
                ["Updates.Checking"] = ("Wird geprüft...", "Checking..."),
                ["Updates.StillUnchanged"] = ("Weiterhin unverändert", "Still unchanged"),
                ["Updates.VersionConfirmed"] = ("✓ Version bestätigt", "✓ Version confirmed"),
                ["Updates.CheckFailed"] = ("Prüfung fehlgeschlagen", "Check failed"),
                ["Updates.UpdateWereNotStarted"] = ("■  {0} Update(s) wurden nicht gestartet.", "■  {0} update(s) were not started."),
                ["Updates.CopyErrorCodes"] = ("Fehlercodes kopieren", "Copy error codes"),
                ["Updates.UpdateSummary"] = ("Update-Abschlussbericht", "Update summary"),
                ["Updates.RetryFailed"] = ("Fehlgeschlagene erneut versuchen", "Retry failed"),
                ["Updates.CloseAffectedAppAndRetry"] = (
                    "Schließe das betroffene Programm und versuche das Update erneut.",
                    "Close the affected app and retry the update."),
                ["Updates.RetryAndApproveWindowsAdministrator"] = (
                    "Versuche es erneut und bestätige die Windows-Administratorabfrage.",
                    "Retry and approve the Windows administrator prompt."),
                ["Updates.CheckInternetConnectionAndRetry"] = ("Prüfe die Internetverbindung und versuche es erneut.", "Check the internet connection and retry."),
                ["Updates.OpenTechnicalDetailsThenRetry"] = (
                    "Öffne die technischen Details und versuche dieses Update anschließend einzeln erneut.",
                    "Open technical details, then retry this update individually."),
                ["Updates.Retrying"] = ("{0} wird erneut versucht...", "Retrying {0}..."),
                ["Updates.GitHubCouldNotBeReached"] = (
                    "GitHub ist nicht erreichbar. Prüfe deine Internetverbindung.",
                    "GitHub could not be reached. Check your internet connection."),
                ["Updates.UpdateCheckTimedOutPlease"] = (
                    "Die Update-Prüfung hat zu lange gedauert. Bitte versuche es erneut.",
                    "The update check timed out. Please try again."),
                ["Updates.NewVersionHasNoInstaller"] = (
                    "Für die neue Version ist noch kein Installer verfügbar.",
                    "The new version has no installer available yet."),
                ["Updates.UpdateCheckFailedPleaseTry"] = (
                    "Die Update-Prüfung ist fehlgeschlagen. Bitte versuche es später erneut.",
                    "The update check failed. Please try again later."),
                ["Updates.YouDeclinedWindowsPromptNothing"] = (
                    "Du hast die Windows-Abfrage abgelehnt. Es wurde nichts geändert.",
                    "You declined the Windows prompt. Nothing was changed."),
                ["Updates.DownloadStalledAndWasStopped"] = (
                    "Der Download kam nicht mehr voran und wurde beendet. Bitte versuche es erneut.",
                    "The download stalled and was stopped. Please try again."),
                ["Updates.DownloadIsDamagedOrIncomplete"] = (
                    "Der Download ist beschädigt oder unvollständig und wurde entfernt.",
                    "The download is damaged or incomplete and was removed."),
                ["Updates.WindowsDeniedAccessCloseOther"] = (
                    "Windows hat den Zugriff verweigert. Schließe andere WinVora-Installer und versuche es erneut.",
                    "Windows denied access. Close other WinVora installers and try again."),
                ["Updates.DownloadFailedBecauseServerOr"] = (
                    "Der Download ist fehlgeschlagen, weil Server oder Internetverbindung nicht erreichbar sind.",
                    "The download failed because the server or internet connection is unavailable."),
                ["Updates.UpdateCouldNotBeInstalled"] = (
                    "Das Update konnte nicht installiert werden. Bitte versuche es später erneut.",
                    "The update could not be installed. Please try again later."),
                ["Updates.InstalledSuccessfully"] = ("Erfolgreich installiert.", "Installed successfully."),
                ["Updates.InstalledSuccessfullyWindowsRestartIs"] = (
                    "Erfolgreich installiert. Ein Windows-Neustart ist erforderlich.",
                    "Installed successfully. A Windows restart is required."),
                ["Updates.InstallerWasCancelled"] = ("Der Installer wurde abgebrochen.", "The installer was cancelled."),
                ["Updates.ProgramIsAlreadyInstalled"] = ("Das Programm ist bereits installiert.", "The program is already installed."),
                ["Updates.NoConnectionToDownloadServer"] = (
                    "Keine Verbindung zum Downloadserver. Prüfe deine Internetverbindung.",
                    "No connection to the download server. Check your internet connection."),
                ["Updates.AdministratorPermissionIsRequired"] = ("Für dieses Update werden Administratorrechte benötigt.", "Administrator permission is required."),
                ["Updates.DownloadedInstallerFailedItsSecurity"] = (
                    "Der heruntergeladene Installer hat die Sicherheitsprüfung nicht bestanden.",
                    "The downloaded installer failed its security check."),
                ["Updates.AppMustBeClosedBefore"] = ("Die App muss vor dem Update geschlossen werden.", "The app must be closed before it can be updated."),
                ["Updates.NoCompatibleInstallerIsAvailable"] = (
                    "Für diesen PC ist kein passender Installer verfügbar.",
                    "No compatible installer is available for this PC."),
                ["Updates.WindowsCouldNotStartInstaller"] = (
                    "Windows konnte den Installer nicht starten. Schließe das betroffene Programm, versuche es erneut und bestätige eine mögliche Administratorabfrage.",
                    "Windows could not start the installer. Close the affected app, try again and approve an administrator prompt if one appears."),
                ["Updates.InstallationFailedCode0x"] = ("Die Installation ist fehlgeschlagen (Code 0x{0:X8}).", "The installation failed (code 0x{0:X8})."),
                ["Updates.InstallerDidNotFinishWithin"] = (
                    "Der Installer wurde nicht innerhalb von {0:0} Minuten fertig und wurde beendet.",
                    "The installer did not finish within {0:0} minutes and was stopped."),
                ["Updates.InstallerWasCancelledSentence"] = ("Installer wurde abgebrochen.", "Installer was cancelled."),
                ["Updates.WaitingForAdministratorApproval"] = ("Warte auf Administratorbestätigung", "Waiting for administrator approval"),
                ["Updates.InstallerIsRunningAsAdministrator"] = ("Installer läuft als Administrator", "Installer is running as administrator"),
                ["Updates.AdministratorApprovalWasCancelled"] = ("Die Administratorbestätigung wurde abgebrochen.", "Administrator approval was cancelled."),
                ["Updates.AdministratorInstallerDidNotFinish"] = (
                    "Der Administrator-Installer wurde nicht innerhalb von {0:0} Minuten fertig und wurde beendet.",
                    "The administrator installer did not finish within {0:0} minutes and was stopped."),
            };
    }
}
