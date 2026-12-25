namespace WinVora
{
    internal static class SidebarRules
    {
        public const double Narrow = 92, Wide = 220;

        // Full HD bei 150 % Skalierung ist 1280 breit und soll die Namen zeigen.
        public static bool IsWide(double windowWidth, bool? before) => windowWidth >= (before == true ? 1210 : 1240);
    }
}
