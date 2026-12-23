using System;
using System.ComponentModel;
using System.IO;
using System.Net.Http;

namespace WinVora
{
    internal static class UpdateErrorMessageService
    {
        public static string ForCheck(Exception error, bool english) => error switch
        {
            HttpRequestException => Localization.In(english, "Updates.GitHubCouldNotBeReached"),
            TaskCanceledException => Localization.In(english, "Updates.UpdateCheckTimedOutPlease"),
            InvalidDataException => Localization.In(english, "Updates.NewVersionHasNoInstaller"),
            _ => Localization.In(english, "Updates.UpdateCheckFailedPleaseTry")
        };

        public static string ForInstall(Exception error, bool english) => error switch
        {
            Win32Exception { NativeErrorCode: ElevatedActionService.UserCancelledExitCode } => Localization.In(english, "Updates.YouDeclinedWindowsPromptNothing"),
            TimeoutException or TaskCanceledException => Localization.In(english, "Updates.DownloadStalledAndWasStopped"),
            InvalidDataException => Localization.In(english, "Updates.DownloadIsDamagedOrIncomplete"),
            UnauthorizedAccessException => Localization.In(english, "Updates.WindowsDeniedAccessCloseOther"),
            HttpRequestException => Localization.In(english, "Updates.DownloadFailedBecauseServerOr"),
            _ => Localization.In(english, "Updates.UpdateCouldNotBeInstalled")
        };
    }
}
