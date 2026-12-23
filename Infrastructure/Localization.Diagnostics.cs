using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetDiagnosticsTexts() =>
            new Dictionary<string, (string De, string En)>
            {
                ["Diagnostics.ChannelBeta"] = ("Kanal: Beta", "Channel: Beta"),
                ["Diagnostics.ChannelStable"] = ("Kanal: Stabil", "Channel: Stable"),
                ["Diagnostics.StepsToReproduce"] = ("Schritte zum Nachstellen", "Steps to reproduce"),
                ["Diagnostics.1Opened2Clicked"] = ("1. Geöffnet...\n2. Geklickt...", "1. Opened...\n2. Clicked..."),
                ["Diagnostics.ExpectedBehavior"] = ("Erwartetes Verhalten", "Expected behavior"),
                ["Diagnostics.StepsToReproduceBetaProblem"] = ("Schritte zum Nachstellen des Beta-Problems", "Steps to reproduce the beta problem"),
                ["Diagnostics.ExpectedBetaBehavior"] = ("Erwartetes Verhalten der Beta", "Expected beta behavior"),
                ["Diagnostics.PrepareBetaFeedback"] = ("Beta-Feedback vorbereiten", "Prepare beta feedback"),
                ["Diagnostics.ReviewAnonymizedInformationBelowGitHub"] = (
                    "Prüfe die anonymisierten Angaben. GitHub öffnet nur einen Entwurf; du entscheidest selbst, ob du ihn absendest.",
                    "Review the anonymized information below. GitHub opens a draft; you decide whether to submit it."),
                ["Diagnostics.SaveZIPAndOpenGitHub"] = ("ZIP speichern und GitHub öffnen", "Save ZIP and open GitHub"),
                ["Diagnostics.NoDiagnosticZIPWasSaved"] = (
                    "Es wurde kein Diagnose-ZIP gespeichert. GitHub wurde nicht geöffnet.",
                    "No diagnostic ZIP was saved. GitHub was not opened."),
                ["Diagnostics.ProblemDescribeWhatHappenedSteps"] = (
                    "## Problem\n\nBeschreibe, was passiert ist.\n\n## Schritte zum Nachstellen\n\n{0}\n\n## Erwartetes Verhalten\n\n{1}\n\n## Diagnose\n\nEin anonymisiertes WinVora-Diagnose-ZIP wurde erstellt. Hänge es bei Bedarf an dieses Issue an.",
                    "## Problem\n\nDescribe what happened.\n\n## Steps to reproduce\n\n{0}\n\n## Expected behavior\n\n{1}\n\n## Diagnostics\n\nAn anonymized WinVora diagnostic ZIP was created. Attach it to this issue if needed."),
                ["Diagnostics.GitHubCouldNotBeOpened"] = ("GitHub konnte nicht geöffnet werden.", "GitHub could not be opened."),
                ["Diagnostics.WinVoraBetaCenter"] = ("WinVora Beta-Zentrale", "WinVora Beta Center"),
                ["Diagnostics.BetaCenter"] = ("Beta-Zentrale", "Beta Center"),
                ["Diagnostics.FeedbackAndBetaSettings"] = ("Feedback und Beta-Einstellungen", "Feedback and beta settings"),
                ["Diagnostics.ReportProblem"] = ("Problem melden", "Report a problem"),
                ["Diagnostics.ReportBetaProblem"] = ("Ein Beta-Problem melden", "Report a beta problem"),
                ["Diagnostics.PrepareAnonymizedGitHubIssue"] = ("Bereitet einen anonymisierten GitHub-Entwurf vor", "Prepare an anonymized GitHub issue"),
                ["Diagnostics.ViewKnownIssuesOnGitHub"] = ("Bekannte Probleme auf GitHub ansehen", "View known issues on GitHub"),
                ["Diagnostics.OpenKnownIssuesOnGitHub"] = ("Bekannte Probleme auf GitHub öffnen", "Open known issues on GitHub"),
                ["Diagnostics.SaveAnonymizedDiagnosticZIP"] = ("Anonymisierte Diagnose als ZIP speichern", "Save anonymized diagnostic ZIP"),
                ["Diagnostics.WatchedFolders"] = ("Beobachtete Ordner", "Watched folders"),
                ["Diagnostics.Remove"] = ("Entfernen", "Remove"),
                ["Diagnostics.StopWatching"] = ("Beobachtung für {0} beenden", "Stop watching {0}"),
                ["Diagnostics.AddFolder"] = ("Ordner hinzufügen", "Add folder"),
                ["Diagnostics.AddFolderToStorageMonitoring"] = ("Ordner zur Speicherbeobachtung hinzufügen", "Add a folder to storage monitoring"),
                ["Diagnostics.RecommendationRestartWinVoraAndWindows"] = (
                    "Empfehlung: Starte zunächst WinVora und Windows neu. Bleibt das Problem bestehen, füge einen Supportbericht bei.",
                    "Recommendation: restart WinVora and Windows first. If the problem remains, include a support report."),
                ["Diagnostics.WinVoraStatus"] = ("WinVora-Status", "WinVora status"),
                ["Diagnostics.TimedOut"] = ("Zeitüberschreitung", "Timed out"),
                ["Diagnostics.NoResponse"] = ("Keine Antwort", "No response"),
                ["Diagnostics.NotChecked"] = ("Nicht geprüft", "Not checked"),
                ["Diagnostics.Notifications"] = ("Benachrichtigungen", "Notifications"),
                ["Diagnostics.NotSupported"] = ("Nicht unterstützt", "Not supported"),
            };
    }
}
