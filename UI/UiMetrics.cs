namespace WinVora
{
    internal static class UiMetrics
    {
        public const double SpaceXs = 4;
        public const double SpaceSm = 8;
        public const double SpaceMd = 12;
        public const double SpaceLg = 16;
        public const double SpaceXl = 24;

        // Eine Skala für alle Rundungen, dieselben Werte stehen in App.xaml. Liegt
        // eine Fläche in einer anderen, gilt innen = außen minus Abstand.
        public const double PanelRadius = 24;
        public const double CardRadius = 24;
        public const double RowRadius = 18;
        public const double PillRadius = 18;
        public const double ControlRadius = 12;
        public const double BadgeRadius = 9;
        public const double ListInnerRadius = 5;
        public const double ListGap = 2;
        public const double TileGap = 8;

        // Text ohne eigene Kachel beginnt auf einer Linie mit dem Seitentitel.
        public const double TextInset = 22;

        public const double CardPadding = 20;
        public const double CompactCardPadding = 16;
        public const double DashboardCardHeight = 142;

        public const int MotionDurationMs = 180;
        public const int PageFadeMs = 220;
        public const int PageLeaveMs = 90;
        public const int CountUpMs = 700;
        public const int RingSweepMs = 1100;
        public const int CardEnterMs = 620;
        public const int CardStaggerMs = 70;
        public const int SpringPeriodMs = 45;
    }
}
