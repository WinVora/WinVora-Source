using System;
using System.Threading.Tasks;
using Windows.UI;

namespace WinVora
{
    // Das Licht folgt der Uhr des PCs: morgens kühl, mittags fast weiß, abends
    // warm und nachts wie Mondlicht. Dazwischen geht es gleitend über.
    internal static class CoronaRules
    {
        private static readonly (double Hour, Color Dark, Color Light)[] Hours =
        [
            (0, Rgb(0x5C, 0x8E, 0xE6), Rgb(0x8F, 0xB4, 0xEE)),
            (5, Rgb(0x5C, 0x8E, 0xE6), Rgb(0x8F, 0xB4, 0xEE)),
            (8, Rgb(0x8C, 0xCF, 0xEE), Rgb(0x8C, 0xCB, 0xEC)),
            (12.5, Rgb(0xF3, 0xE9, 0xD6), Rgb(0xF4, 0xCF, 0x92)),
            (15.5, Rgb(0xF6, 0xDD, 0xB8), Rgb(0xF4, 0xC4, 0x86)),
            (19, Rgb(0xF5, 0x8F, 0x5E), Rgb(0xF5, 0xA2, 0x7C)),
            (20.5, Rgb(0xE8, 0x93, 0x72), Rgb(0xEE, 0xA6, 0x8C)),
            // Über ein kühles Silber in die Nacht, der direkte Weg ginge durch Violett.
            (22, Rgb(0xBC, 0xBF, 0xC4), Rgb(0xC6, 0xC9, 0xCE)),
            (23.5, Rgb(0x5C, 0x8E, 0xE6), Rgb(0x8F, 0xB4, 0xEE)),
            (24, Rgb(0x5C, 0x8E, 0xE6), Rgb(0x8F, 0xB4, 0xEE))
        ];

        public static Color LightAt(TimeSpan time, bool dark)
        {
            double hour = Math.Clamp(time.TotalHours, 0, 23.999);
            int next = Array.FindIndex(Hours, item => item.Hour > hour);
            var (from, to) = (Hours[next - 1], Hours[next]);
            return Mix(dark ? from.Dark : from.Light, dark ? to.Dark : to.Light, (hour - from.Hour) / (to.Hour - from.Hour));
        }

        public static Color Mix(Color from, Color to, double part)
        {
            byte Channel(byte a, byte b) => (byte)Math.Round(a + (b - a) * part);
            return Rgb(Channel(from.R, to.R), Channel(from.G, to.G), Channel(from.B, to.B));
        }

        // Reicht so weit über den Ring hinaus wie das Bild breit ist, gemessen in Ringradien.
        public const double Reach = 2.05;

        // So viel weiter strahlt der Kranz bei voller Auslastung.
        public const double Growth = 0.08;

        // Lichtkranz um eine Scheibe mit Radius 1 als BGRA mit vorberechneter Deckkraft:
        // ein heller Saum, ein weiter Schein und Strahlen von ungleicher Länge.
        public static byte[] Render(int size, Color light, bool dark, int seed)
        {
            var random = new Random(seed);
            var waves = new (int Count, double Phase, double Weight)[11];
            int[] counts = [2, 3, 5, 7, 9, 13, 19, 27, 38, 53, 71];
            for (int index = 0; index < waves.Length; index++)
                waves[index] = (counts[index], random.NextDouble() * Math.Tau, 1 / Math.Pow(counts[index], 0.42));
            const int steps = 2048;
            var rays = new double[steps + 1];
            for (int step = 0; step <= steps; step++)
            {
                double sum = 0;
                foreach (var wave in waves) sum += Math.Sin(step * Math.Tau / steps * wave.Count + wave.Phase) * wave.Weight;
                rays[step] = 1 / (1 + Math.Exp(-sum * 1.5));
            }

            double strength = dark ? 0.62 : 0.72;
            Color core = dark ? Mix(light, Rgb(255, 255, 255), 0.72) : Mix(light, Rgb(255, 255, 255), 0.12);
            var pixels = new byte[size * size * 4];
            Parallel.For(0, size, y =>
            {
                uint noise = (uint)(y + 1 + seed * 7919) * 2654435761u;
                double Next()
                {
                    noise ^= noise << 13;
                    noise ^= noise >> 17;
                    noise ^= noise << 5;
                    return (noise & 0xFFFF) / 65536d - 0.5;
                }
                double dy = ((y + 0.5) / size * 2 - 1) * Reach;
                for (int x = 0; x < size; x++)
                {
                    double dx = ((x + 0.5) / size * 2 - 1) * Reach, radius = Math.Sqrt(dx * dx + dy * dy);
                    if (radius < 0.8 || radius >= Reach) continue;
                    double turn = (Math.Atan2(dy, dx) / Math.Tau + 1) % 1 * steps, part = turn - Math.Floor(turn);
                    double ray = rays[(int)turn] * (1 - part) + rays[Math.Min(steps, (int)turn + 1)] * part;
                    double outside = Math.Max(0, radius - 1);
                    double glow = 0.50 * Math.Exp(-outside / 0.07)
                        + 0.42 * Math.Exp(-outside / (0.10 + 0.52 * ray * ray))
                        + 0.16 * Math.Exp(-outside / 0.75);
                    if (radius < 1) glow *= (radius - 0.8) / 0.2;
                    double edge = Math.Clamp((Reach - radius) / 0.95, 0, 1);
                    double a = Math.Min(1, glow * strength) * edge * edge * (3 - 2 * edge);
                    double toCore = Math.Exp(-outside / 0.22);
                    int offset = (y * size + x) * 4;
                    double alpha = Math.Clamp(a * 255 + Next(), 0, 255);
                    byte top = (byte)Math.Round(alpha);
                    byte Tone(byte outer, byte inner) => (byte)Math.Clamp(Math.Round((outer + (inner - outer) * toCore) / 255 * alpha), 0, top);
                    pixels[offset] = Tone(light.B, core.B);
                    pixels[offset + 1] = Tone(light.G, core.G);
                    pixels[offset + 2] = Tone(light.R, core.R);
                    pixels[offset + 3] = top;
                }
            });
            return pixels;
        }

        private static Color Rgb(byte r, byte g, byte b) => Color.FromArgb(255, r, g, b);
    }
}
