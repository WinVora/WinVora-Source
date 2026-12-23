using System;
using System.Threading.Tasks;

namespace WinVora
{
    // Der Fensterhintergrund als reine Rechnung: wenige große, weiche Flächen,
    // fast neutral mit einem Hauch Violett, die über das ganze Fenster ineinanderlaufen.
    internal static class AmbientRules
    {
        private readonly record struct Glow(double X, double Y, double Width, double Height, byte R, byte G, byte B, double Weight);

        private static readonly Glow[] Dark =
        {
            new(0.50, 0.50, 0.95, 0.85, 0x22, 0x20, 0x34, 0.05),
            new(0.04, 0.00, 0.50, 0.62, 0x26, 0x23, 0x38, 0.17),
            new(1.00, 0.12, 0.46, 0.55, 0x24, 0x21, 0x38, 0.11),
            new(0.72, 1.05, 0.55, 0.50, 0x24, 0x21, 0x38, 0.10),
            new(0.08, 1.00, 0.42, 0.45, 0x24, 0x21, 0x38, 0.11)
        };

        private static readonly Glow[] Light =
        {
            new(0.50, 0.50, 0.95, 0.85, 0xDE, 0xDC, 0xE8, 0.20),
            new(0.04, 0.00, 0.50, 0.62, 0xD4, 0xD0, 0xE6, 0.26),
            new(1.00, 0.12, 0.46, 0.55, 0xDC, 0xD9, 0xEA, 0.22),
            new(0.72, 1.05, 0.55, 0.50, 0xD8, 0xD5, 0xE8, 0.20),
            new(0.08, 1.00, 0.42, 0.45, 0xDC, 0xD9, 0xEA, 0.22)
        };

        public static double Strength(GlassLevel level) => level switch
        {
            GlassLevel.Off => 0.7,
            GlassLevel.Strong => 1.05,
            _ => 1
        };

        // Farbe und Deckkraft (0-255, vorberechnet) an einer Stelle von 0 bis 1.
        public static (double A, double R, double G, double B) At(double x, double y, bool dark, double strength)
        {
            double a = 0, r = 0, g = 0, b = 0;
            foreach (Glow glow in dark ? Dark : Light)
                Add(ref a, ref r, ref g, ref b, glow, glow.Weight * strength * Falloff(x, glow.X, glow.Width) * Falloff(y, glow.Y, glow.Height));
            return (a * 255, r, g, b);
        }

        // BGRA mit vorberechneter Deckkraft. Das feine Rauschen von höchstens einer
        // Helligkeitsstufe löst die Streifen auf, die 8 Bit in weichen Verläufen zeigen.
        public static byte[] Render(int width, int height, bool dark, double strength)
        {
            Glow[] glows = dark ? Dark : Light;
            var columns = new double[glows.Length][];
            for (int index = 0; index < glows.Length; index++)
            {
                columns[index] = new double[width];
                for (int x = 0; x < width; x++)
                    columns[index][x] = Falloff((x + 0.5) / width, glows[index].X, glows[index].Width);
            }
            var pixels = new byte[width * height * 4];
            Parallel.For(0, height, y =>
            {
                uint noise = (uint)(y + 1) * 2654435761u;
                double Next()
                {
                    noise ^= noise << 13;
                    noise ^= noise >> 17;
                    noise ^= noise << 5;
                    return (noise & 0xFFFF) / 65536d + (noise >> 16) / 65536d - 1;
                }
                Span<double> rows = stackalloc double[glows.Length];
                for (int index = 0; index < glows.Length; index++)
                    rows[index] = glows[index].Weight * strength * Falloff((y + 0.5) / height, glows[index].Y, glows[index].Height);
                int offset = y * width * 4;
                for (int x = 0; x < width; x++, offset += 4)
                {
                    double a = 0, r = 0, g = 0, b = 0;
                    for (int index = 0; index < glows.Length; index++)
                        Add(ref a, ref r, ref g, ref b, glows[index], rows[index] * columns[index][x]);
                    byte alpha = (byte)Math.Clamp(Math.Round(a * 255 + Next()), 0, 255);
                    double grain = Next();
                    pixels[offset] = (byte)Math.Clamp(Math.Round(b + grain), 0, alpha);
                    pixels[offset + 1] = (byte)Math.Clamp(Math.Round(g + grain), 0, alpha);
                    pixels[offset + 2] = (byte)Math.Clamp(Math.Round(r + grain), 0, alpha);
                    pixels[offset + 3] = alpha;
                }
            });
            return pixels;
        }

        private static void Add(ref double a, ref double r, ref double g, ref double b, Glow glow, double weight)
        {
            double keep = 1 - weight;
            a = weight + a * keep;
            r = glow.R * weight + r * keep;
            g = glow.G * weight + g * keep;
            b = glow.B * weight + b * keep;
        }

        private static double Falloff(double value, double center, double width)
        {
            double distance = (value - center) / width;
            return Math.Exp(-distance * distance);
        }
    }
}
