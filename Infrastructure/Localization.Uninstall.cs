using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetUninstallTexts() =>
            new Dictionary<string, (string De, string En)>
            {
                ["Uninstall.UninstallerCouldNotBeStarted"] = ("Der Deinstaller konnte nicht gestartet werden.", "The uninstaller could not be started."),
                ["Uninstall.UninstallStartedFollowWizardIn"] = (
                    "Deinstallation gestartet - folge ggf. dem Assistenten in einem neuen Fenster.",
                    "Uninstall started - follow the wizard in a new window if one opens."),
                ["Uninstall.Error"] = ("Fehler: {0}", "Error: {0}"),
                ["Uninstall.PublisherUninstallerWasClosed"] = ("Der Hersteller-Deinstaller wurde geschlossen.", "The publisher uninstaller was closed."),
                ["Uninstall.UninstallerWasStartedAndHanded"] = (
                    "Der Deinstaller wurde gestartet und hat die Steuerung an einen weiteren Prozess übergeben.",
                    "The uninstaller was started and handed over to another process."),
                ["Uninstall.MonitoringHasEndedPublisherUninstaller"] = (
                    "Die Überwachung wurde beendet; der Hersteller-Deinstaller kann weiterlaufen.",
                    "Monitoring has ended; the publisher uninstaller may still be running."),
                ["Uninstall.NoUninstallerIsRegisteredFor"] = (
                    "Für dieses Programm ist kein Deinstaller hinterlegt.",
                    "No uninstaller is registered for this program."),
                ["Uninstall.ForSecurityReasonsThisPer"] = (
                    "Dieser benutzerspezifische Deinstaller wird aus Sicherheitsgründen nicht mit Administratorrechten gestartet. Öffne ihn vorerst über Windows > Installierte Apps.",
                    "For security reasons, this per-user uninstaller is not started with administrator rights. Open it from Windows > Installed apps for now."),
                ["Uninstall.RegisteredUninstallCommandHasUnsafe"] = (
                    "Der hinterlegte Deinstallationsbefehl hat ein unsicheres oder nicht unterstütztes Format.",
                    "The registered uninstall command has an unsafe or unsupported format."),
                ["Uninstall.ForSecurityReasonsScriptBased"] = (
                    "Skriptbasierte Deinstallationsbefehle werden aus Sicherheitsgründen nicht automatisch gestartet.",
                    "For security reasons, script-based uninstall commands are not started automatically."),
                ["Uninstall.RemovedLeftoversFrom"] = ("{0} Reste von {1} entfernt", "Removed {0} leftovers from {1}"),
                ["Uninstall.ProgramListExported"] = ("Programmliste wurde exportiert.", "Program list exported."),
                ["Uninstall.CSVProgramListExported"] = ("CSV-Programmliste wurde exportiert.", "CSV program list exported."),
                ["Uninstall.ExportProgramList"] = ("Programmliste exportieren?", "Export program list?"),
                ["Uninstall.Programs"] = ("Programme", "Programs"),
                ["Uninstall.FieldsNameVersionPublisherSize"] = (
                    "Felder: Name, Version, Herausgeber, Größe, Installationsdatum",
                    "Fields: Name, version, publisher, size, install date"),
                ["Uninstall.InstalledOn"] = ("installiert am {0}", "installed on {0}"),
                ["Uninstall.UninstallNamed"] = ("{0} deinstallieren", "Uninstall {0}"),
                ["Uninstall.InstallPathMissing"] = ("Installationspfad fehlt", "Install path missing"),
                ["Uninstall.UninstallSelected"] = ("{0} ausgewählte deinstallieren", "Uninstall {0} selected"),
                ["Uninstall.UninstallOneProgram"] = ("{0} Programm deinstallieren?", "Uninstall {0} program?"),
                ["Uninstall.UninstallPrograms"] = ("{0} Programme deinstallieren?", "Uninstall {0} programs?"),
                ["Uninstall.WinVoraStartsEveryPublisherUninstaller"] = (
                    "WinVora startet jeden Hersteller-Deinstaller einzeln. Programmdaten und Einstellungen können entfernt werden. Prüfe jeden Assistenten vor dem Fortfahren.",
                    "WinVora starts every publisher uninstaller separately. Program data and settings may be removed. Review each uninstall wizard before continuing."),
                ["Uninstall.Start"] = ("Starten", "Start"),
                ["Uninstall.Next"] = ("Als Nächstes: {0}", "Next: {0}"),
                ["Uninstall.StartThisProgramUninstallerSkip"] = (
                    "Starte den Deinstaller dieses Programms, überspringe es oder beende die restliche Warteschlange.",
                    "Start this program's uninstaller, skip it, or stop the remaining queue."),
                ["Uninstall.UninstallButton"] = ("Deinstallieren", "Uninstall"),
                ["Uninstall.Skip"] = ("Überspringen", "Skip"),
                ["Uninstall.StopQueue"] = ("Warteschlange beenden", "Stop queue"),
                ["Uninstall.Starting"] = ("Starte {0} ({1}/{2})", "Starting {0} ({1}/{2})"),
                ["Uninstall.WaitingForPublisherUninstaller"] = ("Warte auf den Hersteller-Deinstaller.", "Waiting for the publisher uninstaller."),
                ["Uninstall.UninstallerCouldNotBeStartedSee"] = (
                    "Der Deinstaller konnte nicht gestartet werden. Details stehen im Diagnoseprotokoll.",
                    "The uninstaller could not be started. See the diagnostic log for details."),
                ["Uninstall.UninstallerForStarted"] = ("Deinstaller für {0} gestartet", "Uninstaller for {0} started"),
                ["Uninstall.UninstallingFailed"] = ("Deinstallation von {0} fehlgeschlagen", "Uninstalling {0} failed"),
                ["Uninstall.ContinueWithNextProgram"] = ("Mit dem nächsten Programm fortfahren?", "Continue with the next program?"),
                ["Uninstall.FinishCurrentUninstallWizardFirst"] = (
                    "Schließe zuerst den aktuellen Deinstallationsassistenten ab. WinVora wartet auf deine Bestätigung, damit nicht mehrere Deinstaller gleichzeitig laufen.",
                    "Finish the current uninstall wizard first. WinVora waits for your confirmation so multiple uninstallers do not run simultaneously."),
                ["Uninstall.StartNext"] = ("Nächstes starten", "Start next"),
                ["Uninstall.FinishUninstall"] = ("Deinstallation abschließen", "Finish the uninstall"),
                ["Uninstall.CompleteAndClosePublisherUninstall"] = (
                    "Schließe den Hersteller-Assistenten vollständig ab. Danach prüft WinVora das Ergebnis.",
                    "Complete and close the publisher uninstall wizard, then let WinVora verify the result."),
                ["Uninstall.Verify"] = ("Prüfen", "Verify"),
                ["Uninstall.SkipVerification"] = ("Prüfung überspringen", "Skip verification"),
                ["Uninstall.StartedRemovedSkippedFailed"] = (
                    "{0} gestartet · {1} entfernt · {2} übersprungen · {3} fehlgeschlagen",
                    "{0} started · {1} removed · {2} skipped · {3} failed"),
                ["Uninstall.ProgramListIsBeingRefreshed"] = ("Die Programmliste wird aktualisiert.", "The program list is being refreshed."),
                ["Uninstall.UninstallProgram"] = ("Programm deinstallieren?", "Uninstall program?"),
                ["Uninstall.WillBeUninstalledPersonalSettings"] = (
                    "\"{0}\" wird deinstalliert. Persönliche Einstellungen, Spielstände oder Programmdaten können dabei verloren gehen. Sichere wichtige Daten und fahre nur fort, wenn du das Programm wirklich entfernen möchtest.",
                    "\"{0}\" will be uninstalled. Personal settings, saved games or program data may be lost. Back up important data and continue only if you really want to remove the program."),
                ["Uninstall.Preparing"] = ("{0} wird vorbereitet...", "Preparing {0}..."),
                ["Uninstall.WaitingForProgramUninstaller"] = ("Der Deinstaller des Programms wird aufgerufen.", "Waiting for the program's uninstaller."),
                ["Uninstall.UninstallerStarted"] = ("Deinstaller gestartet", "Uninstaller started"),
                ["Uninstall.UninstallCouldNotBeStarted"] = ("Deinstallation konnte nicht gestartet werden", "Uninstall could not be started"),
                ["Uninstall.CompleteAndClosePublisherUninstallWizard"] = (
                    "Schließe den Hersteller-Deinstaller vollständig. Danach kann WinVora prüfen, ob das Programm entfernt wurde.",
                    "Complete and close the publisher uninstall wizard. WinVora can then verify that the program was removed."),
                ["Uninstall.VerifyNow"] = ("Jetzt prüfen", "Verify now"),
                ["Uninstall.Later"] = ("Später", "Later"),
                ["Uninstall.VerifyingUninstall"] = ("Deinstallation wird geprüft...", "Verifying uninstall..."),
                ["Uninstall.RefreshingInstalledProgramRegistry"] = (
                    "Die Liste installierter Programme wird neu eingelesen.",
                    "Refreshing the installed program registry."),
                ["Uninstall.RefreshingProgramRegistryRemaining"] = ("Programmliste wird geprüft · noch {0} s", "Refreshing the program registry · {0}s remaining"),
                ["Uninstall.WasRemoved"] = ("{0} wurde entfernt.", "{0} was removed."),
                ["Uninstall.CouldNotStartUninstalling"] = ("Deinstallation von {0} konnte nicht gestartet werden", "Could not start uninstalling {0}"),
                ["Uninstall.ProgramIsStillRegisteredFinish"] = (
                    "Das Programm ist noch registriert. Schließe den Deinstaller und prüfe erneut.",
                    "The program is still registered. Finish the uninstaller and check again."),
                ["Uninstall.Remaining"] = ("Noch {0} s", "{0}s remaining"),
                ["Uninstall.WinVoraInstalledPrograms"] = ("WinVora - Installierte Programme", "WinVora - Installed programs"),
                ["Uninstall.Created"] = ("Erstellt", "Created"),
                ["Uninstall.Count"] = ("Anzahl", "Count"),
                ["Uninstall.NameVersionPublisherSizeInstall"] = ("Name,Version,Herausgeber,Größe,Installationsdatum", "Name,Version,Publisher,Size,Install date"),
                ["Uninstall.Empty"] = ("Keine installierten Programme gefunden.", "No installed programs found."),
                ["Uninstall.OneProgramFound"] = ("{0} Programm gefunden", "{0} program found"),
                ["Uninstall.ProgramsFound"] = ("{0} Programme gefunden", "{0} programs found"),
                ["Uninstall.ProgramsShown"] = ("{0} von {1} Programmen angezeigt", "Showing {0} of {1} programs"),
            };
    }
}
