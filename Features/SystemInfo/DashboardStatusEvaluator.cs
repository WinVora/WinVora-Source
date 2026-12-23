namespace WinVora
{
    internal enum DashboardStatusLevel { Good, Neutral, Warning }

    internal enum DashboardNextStep { None, ShowUpdates, CheckUpdates, ShowSecurity, FreeSpace }

    internal readonly record struct DashboardStatus(DashboardStatusLevel Level, string TitleKey, DashboardNextStep NextStep);

    // Entscheidet, was auf dem Dashboard zuerst zählt. Genannt wird immer nur
    // der dringendste Punkt, dazu der eine passende nächste Schritt.
    internal static class DashboardStatusEvaluator
    {
        public static DashboardStatus Evaluate(int? updateCount, bool checkingUpdates, SecurityHealthState security, bool lowSpace)
        {
            if (security == SecurityHealthState.Problem)
                return new(DashboardStatusLevel.Warning, "Dash.TitleSecurity", DashboardNextStep.ShowSecurity);
            if (lowSpace)
                return new(DashboardStatusLevel.Warning, "Dash.TitleLowSpace", DashboardNextStep.FreeSpace);
            if (updateCount > 0)
                return new(DashboardStatusLevel.Warning, updateCount == 1 ? "Dash.TitleOneUpdate" : "Dash.TitleUpdates", DashboardNextStep.ShowUpdates);
            // Ohne erfolgreiche Prüfung darf hier nie "Alles in Ordnung" stehen.
            if (updateCount == null)
                return checkingUpdates
                    ? new(DashboardStatusLevel.Neutral, "Dash.CheckingUpdatesStatus", DashboardNextStep.None)
                    : new(DashboardStatusLevel.Neutral, "Dash.TitleUnchecked", DashboardNextStep.CheckUpdates);
            return security == SecurityHealthState.Unknown
                ? new(DashboardStatusLevel.Neutral, "Dash.TitleSecurityUnknown", DashboardNextStep.ShowSecurity)
                : new(DashboardStatusLevel.Good, "Dash.AllGood", DashboardNextStep.None);
        }

        // Dieselbe Grenze wie im PC-Check.
        public static bool IsLowSpace(long freeBytes, long totalBytes) =>
            totalBytes > 0 && (freeBytes * 100d / totalBytes < 12 || freeBytes < 15L * 1024 * 1024 * 1024);

        public static double UsedPercent(long freeBytes, long totalBytes) =>
            totalBytes <= 0 ? 0 : System.Math.Clamp(100 - freeBytes * 100d / totalBytes, 0, 100);
    }
}
