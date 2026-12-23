using System;

namespace WinVora
{
    internal enum GlassLevel { Off, Subtle, Strong }

    // Reine Regeln des Glasmaterials ohne Oberfläche, damit sich Stufen und
    // Lesbarkeit testen lassen. Die Farben selbst bleiben die von WinVora.
    internal static class GlassRules
    {
        public const int SubtleIntensity = 18;
        public const int StrongIntensity = 40;

        public static GlassLevel FromIntensity(int intensity) => intensity switch
        {
            <= 0 => GlassLevel.Off,
            < 30 => GlassLevel.Subtle,
            _ => GlassLevel.Strong
        };

        public static int ToIntensity(GlassLevel level) => level switch
        {
            GlassLevel.Off => 0,
            GlassLevel.Strong => StrongIntensity,
            _ => SubtleIntensity
        };

        // Lesbarkeit, Akku und Windows-Vorgaben gehen vor der gewählten Stufe.
        public static GlassLevel Effective(GlassLevel chosen, bool transparencyEnabled, bool highContrast, bool energySaver) =>
            transparencyEnabled && !highContrast && !energySaver ? chosen : GlassLevel.Off;

        public static (double Tint, double Luminosity) Acrylic(GlassLevel level, bool dark) => (level, dark) switch
        {
            (GlassLevel.Off, _) => (1, 1),
            (GlassLevel.Strong, true) => (0.30, 0.74),
            (GlassLevel.Strong, false) => (0.20, 0.62),
            (_, true) => (0.45, 0.66),
            _ => (0.42, 0.66)
        };

        // Wie viel vom unscharfen Inhalt dahinter höchstens noch durchscheint.
        public static double Transmission(GlassLevel level, bool dark)
        {
            var (tint, luminosity) = Acrylic(level, dark);
            return (1 - tint) * (1 - luminosity);
        }

        public static byte RootAlpha(GlassLevel level, bool hasBackdrop) => !hasBackdrop ? (byte)0xFF : level switch
        {
            GlassLevel.Off => (byte)0xF0,
            GlassLevel.Subtle => (byte)0xC4,
            _ => (byte)0xA0
        };

        // Kontrast von Text (Deckkraft 0-1 in Schwarz oder Weiß) auf Glas, hinter
        // dem ein einfarbiger Inhalt liegt. Alle Werte sind Graustufen von 0 bis 1.
        public static double TextContrast(double tint, double behind, double transmission, bool lightText, double textOpacity)
        {
            double surface = tint * (1 - transmission) + behind * transmission;
            double text = lightText ? textOpacity + surface * (1 - textOpacity) : surface * (1 - textOpacity);
            double a = Luminance(text), b = Luminance(surface);
            return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
        }

        private static double Luminance(double value) =>
            value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }
}
