using Windows.UI;

namespace WinVora
{
    // Farbige Texte und Karten je Farbschema. Die Karten lassen den Hintergrund
    // durch, deshalb prüfen Tests die Lesbarkeit auf jeder Stelle des Fensters.
    internal static class ThemeTones
    {
        // Deckkraft einer Statusplakette in der Farbe ihres Textes.
        public const byte BadgeAlpha = 0x18;

        public static Color Card(bool dark) => dark ? Argb(0x15, 0xF4, 0xF0, 0xFF) : Argb(0xE6, 0xFF, 0xFF, 0xFF);
        public static Color CardHover(bool dark) => dark ? Argb(0x20, 0xF4, 0xF0, 0xFF) : Argb(0xFF, 0xF9, 0xF8, 0xFC);

        // Seitenleiste mit Glas und die leicht getönten Hinweisflächen wie der Gesamtstatus.
        public static Color Panel(bool dark, bool strong) => Argb((byte)(dark ? strong ? 0x1C : 0x16 : strong ? 0x70 : 0x8C), 0xFF, 0xFF, 0xFF);
        public static Color AccentSurface(bool dark) => dark ? Argb(0x1A, 0xA0, 0x96, 0xF0) : Argb(0x10, 0x6C, 0x5C, 0xE7);

        public static Color AccentText(bool dark) => dark ? Argb(0xFF, 0xB4, 0xAB, 0xFF) : Argb(0xFF, 0x4A, 0x3B, 0xBE);
        // Rand des Rings: im Dunkeln fast weiß, im Hellen ein dunkler Ton des Tageslichts.
        public static Color RingLine(Color light, bool dark, double part) => dark
            ? CoronaRules.Mix(light, Argb(0xFF, 0xFF, 0xFF, 0xFF), part)
            : CoronaRules.Mix(light, Argb(0xFF, 0x2A, 0x28, 0x30), part);
        public static Color Alarm(bool dark) => dark ? Argb(0xFF, 0xFF, 0x7A, 0x4A) : Argb(0xFF, 0xF2, 0x8A, 0x5E);

        // Drei Lichtfarben wie hinter einem Prisma, auf jeder Seite dieselben.
        public static Color Curve(TelemetryMetric metric, bool dark) => metric switch
        {
            TelemetryMetric.Ram => dark ? Argb(0xFF, 0x9A, 0xC6, 0xF5) : Argb(0xFF, 0x2F, 0x6F, 0xB3),
            TelemetryMetric.Gpu => dark ? Argb(0xFF, 0x9F, 0xE3, 0xC9) : Argb(0xFF, 0x1D, 0x7F, 0x62),
            TelemetryMetric.Cpu => dark ? Argb(0xFF, 0xF7, 0xC0, 0x9C) : Argb(0xFF, 0xB3, 0x5A, 0x2B),
            _ => dark ? Argb(0xFF, 0xF2, 0xA9, 0xB4) : Argb(0xFF, 0xA8, 0x45, 0x5A)
        };

        public static Color Success(bool dark) => dark ? Argb(0xFF, 0x4C, 0xD9, 0x73) : Argb(0xFF, 0x12, 0x69, 0x32);
        public static Color Warning(bool dark) => dark ? Argb(0xFF, 0xFF, 0xC1, 0x4D) : Argb(0xFF, 0x7A, 0x48, 0x00);
        public static Color Error(bool dark) => dark ? Argb(0xFF, 0xFF, 0x9C, 0x9C) : Argb(0xFF, 0xA8, 0x20, 0x1A);
        public static Color Neutral(bool dark) => dark ? Argb(0xFF, 0xBC, 0xBC, 0xC2) : Argb(0xFF, 0x54, 0x54, 0x5C);

        private static Color Argb(byte a, byte r, byte g, byte b) => Color.FromArgb(a, r, g, b);
    }
}
