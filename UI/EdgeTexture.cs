using System;

namespace WinVora
{
    internal readonly record struct EdgeTone(double Alpha, byte R, byte G, byte B);
    internal readonly record struct EdgeLook(EdgeTone Top, EdgeTone Side, EdgeTone Bottom);

    // Berechnet die Lichtkante einer abgerundeten Fläche als Bild für neun Felder.
    // Eine 1 Pixel breite Linie zerfällt in der Rundung in helle und dunkle Pixel.
    // Diese Kante läuft stattdessen über den Abstand zum Rand weich nach innen aus
    // und folgt der Richtung der Rundung, dadurch bleibt sie überall gleich hell.
    internal static class EdgeTexture
    {
        private const double Center = 0.9;
        private const double Softness = 0.85;
        private const int Samples = 4;

        public static int Inset(double radius, double scale) =>
            (int)Math.Ceiling(Math.Max(radius, 4) * scale) + 1;

        // Liefert Pixel in BGRA mit nicht vorberechneter Deckkraft.
        public static (byte[] Pixels, int Size) Render(double radius, double scale, EdgeLook look)
        {
            int size = Inset(radius, scale) * 2 + 2;
            double r = radius * scale, half = size / 2d;
            var pixels = new byte[size * size * 4];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    double alpha = 0, red = 0, green = 0, blue = 0;
                    for (int sy = 0; sy < Samples; sy++)
                        for (int sx = 0; sx < Samples; sx++)
                        {
                            double px = x + (sx + 0.5) / Samples - half, py = y + (sy + 0.5) / Samples - half;
                            double qx = Math.Abs(px) - (half - r), qy = Math.Abs(py) - (half - r);
                            double ox = Math.Max(qx, 0), oy = Math.Max(qy, 0);
                            double corner = Math.Sqrt(ox * ox + oy * oy);
                            double inside = (r - corner - Math.Min(Math.Max(qx, qy), 0)) / scale;
                            if (inside < 0) continue;
                            // 1 zeigt nach oben, 0 zur Seite, -1 nach unten.
                            double up = corner > 0 ? -Math.Sign(py) * oy / corner : qy > qx ? -Math.Sign(py) : 0;
                            EdgeTone tone = Tone(look, up);
                            double distance = (inside - Center) / Softness;
                            double weight = tone.Alpha * Math.Exp(-distance * distance / 2);
                            alpha += weight;
                            red += weight * tone.R;
                            green += weight * tone.G;
                            blue += weight * tone.B;
                        }
                    if (alpha <= 0) continue;
                    int offset = (y * size + x) * 4;
                    pixels[offset] = (byte)Math.Round(blue / alpha);
                    pixels[offset + 1] = (byte)Math.Round(green / alpha);
                    pixels[offset + 2] = (byte)Math.Round(red / alpha);
                    pixels[offset + 3] = (byte)Math.Round(Math.Min(1, alpha / (Samples * Samples)) * 255);
                }
            return (pixels, size);
        }

        private static EdgeTone Tone(EdgeLook look, double up)
        {
            EdgeTone target = up >= 0 ? look.Top : look.Bottom;
            double t = Math.Abs(up);
            t = t * t * (3 - 2 * t);
            byte Mix(byte from, byte to) => (byte)Math.Round(from + (to - from) * t);
            return new EdgeTone(look.Side.Alpha + (target.Alpha - look.Side.Alpha) * t,
                Mix(look.Side.R, target.R), Mix(look.Side.G, target.G), Mix(look.Side.B, target.B));
        }
    }
}
