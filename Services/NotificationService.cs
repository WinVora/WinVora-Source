using System;

namespace WinVora
{
    internal static class NotificationService
    {
        private static bool _notificationsUnavailable;
        private static bool _registered;

        public static bool ShowUpdateSummary(
            int successful,
            int failed,
            int cancelled,
            int restartRequired,
            int unverified)
        {
            bool en = Localization.CurrentLanguage == "en";
            string body = en
                ? $"Successful: {successful} · Failed: {failed} · Not confirmed: {unverified} · Cancelled: {cancelled} · Restart required: {restartRequired}"
                : $"Erfolgreich: {successful} · Fehlgeschlagen: {failed} · Nicht bestätigt: {unverified} · Abgebrochen: {cancelled} · Neustart erforderlich: {restartRequired}";

            return Show(en ? "WinVora updates completed" : "WinVora-Updates abgeschlossen", body);
        }

        public static bool Show(string title, string body)
        {
            if (_notificationsUnavailable) return false;
            try
            {
                var manager = Microsoft.Windows.AppNotifications.AppNotificationManager.Default;
                if (!_registered)
                {
                    manager.Register();
                    _registered = true;
                }
                var notification = new Microsoft.Windows.AppNotifications.Builder.AppNotificationBuilder()
                    .AddText(title)
                    .AddText(body)
                    .BuildNotification();
                manager.Show(notification);
                return true;
            }
            catch (Exception ex)
            {
                _notificationsUnavailable = true;
                // Auf einzelnen unpackaged Debug-/Runtime-Installationen fehlt
                // die Windows-App-SDK-Ressourcen-DLL. Die Meldung soll den
                // Verlauf nicht bei jedem Update erneut überfluten.
                Logger.LogErrorOnce("Windows-Benachrichtigung konnte nicht angezeigt werden", ex);
                return false;
            }
        }
    }
}
