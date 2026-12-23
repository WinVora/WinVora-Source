using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Windows.UI;

namespace WinVora.Tests;

[TestClass]
public class SurfaceTests
{
    private static readonly EdgeLook PlainEdge = new(new(0.24, 255, 255, 255), new(0.24, 255, 255, 255), new(0.24, 255, 255, 255));

    // Entlang jeder Richtung aus der Rundung muss gleich viel Licht liegen wie auf der
    // geraden Seite. Genau das war bei der 1 Pixel breiten Linie nicht der Fall.
    [TestMethod]
    [DataRow(18, 1.0)]
    [DataRow(24, 1.0)]
    [DataRow(18, 1.25)]
    [DataRow(18, 1.5)]
    [DataRow(24, 2.0)]
    public void EdgeIsEquallyBrightAroundTheCorner(double radius, double scale)
    {
        var (pixels, size) = EdgeTexture.Render(radius, scale, PlainEdge);
        double r = radius * scale;
        double At(double x, double y)
        {
            int x0 = (int)Math.Floor(x - 0.5), y0 = (int)Math.Floor(y - 0.5);
            double fx = x - 0.5 - x0, fy = y - 0.5 - y0;
            // Außerhalb des Bildes liegt nichts.
            double Alpha(int px, int py) => px < 0 || py < 0 ? 0 : pixels[(py * size + px) * 4 + 3];
            return (Alpha(x0, y0) * (1 - fx) + Alpha(x0 + 1, y0) * fx) * (1 - fy) +
                   (Alpha(x0, y0 + 1) * (1 - fx) + Alpha(x0 + 1, y0 + 1) * fx) * fy;
        }
        double Light(double degrees)
        {
            double angle = degrees * Math.PI / 180, sum = 0;
            for (double distance = -1; distance < 5 * scale; distance += 0.05)
                sum += At(r - (r - distance) * Math.Cos(angle), r - (r - distance) * Math.Sin(angle));
            return sum;
        }
        double[] around = Enumerable.Range(0, 19).Select(step => Light(step * 5)).ToArray();
        Assert.IsTrue(around.Max() / around.Min() < 1.06, $"Schwankung {around.Max() / around.Min():0.000}");
    }

    [TestMethod]
    public void EdgeTextureIsMirroredLeftToRight()
    {
        var (pixels, size) = EdgeTexture.Render(18, 1.25, new(new(0.24, 255, 255, 255), new(0.1, 255, 255, 255), new(0.06, 255, 255, 255)));
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size / 2; x++)
                Assert.AreEqual(pixels[(y * size + x) * 4 + 3], pixels[(y * size + size - 1 - x) * 4 + 3], 1d);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void BackgroundHasNoVisibleSteps(bool dark)
    {
        const int width = 960, height = 600;
        double strength = AmbientRules.Strength(GlassLevel.Strong);
        byte[] pixels = AmbientRules.Render(width, height, dark, strength);
        for (int y = 0; y < height; y += 7)
            for (int x = 1; x < width; x++)
                for (int channel = 0; channel < 4; channel++)
                {
                    int offset = (y * width + x) * 4 + channel;
                    Assert.IsTrue(Math.Abs(pixels[offset] - pixels[offset - 4]) <= 4, $"Stufe bei {x},{y}");
                    if (channel < 3) Assert.IsTrue(pixels[offset] <= pixels[(y * width + x) * 4 + 3]);
                }
    }

    // 0xAA ist die Deckkraft der schwächsten Textfarbe (AppFaintForegroundBrush).
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TextStaysReadableEverywhereOnTheWindowBackground(bool dark)
    {
        var problems = new List<string>();
        Color ink = dark ? Rgb(255, 255, 255) : Rgb(0, 0, 0);
        var colored = new (string Name, Color Color)[]
        {
            ("Akzent", ThemeTones.AccentText(dark)), ("Erfolg", ThemeTones.Success(dark)), ("Warnung", ThemeTones.Warning(dark)),
            ("Fehler", ThemeTones.Error(dark)), ("Neutral", ThemeTones.Neutral(dark))
        };
        // Ungünstiges Mica: im Dunkeln eher hell, im Hellen eher dunkel.
        Color mica = dark ? Rgb(0x2C, 0x2C, 0x2C) : Rgb(0xDA, 0xDA, 0xDA);
        foreach (GlassLevel level in Enum.GetValues<GlassLevel>())
        {
            Color veil = dark ? Rgb(0, 0, 0) : Rgb(255, 255, 255);
            Color root = Over(mica, veil, GlassRules.RootAlpha(level, hasBackdrop: true) / 255d);
            // Links liegt die Seitenleiste, ganz oben die Titelleiste.
            for (double x = 0.2; x <= 1; x += 0.05)
                for (double y = 0.05; y <= 1; y += 0.05)
                {
                    var (a, r, g, b) = AmbientRules.At(x, y, dark, AmbientRules.Strength(level));
                    Color ground = Rgb(root.R * (1 - a / 255) + r, root.G * (1 - a / 255) + g, root.B * (1 - a / 255) + b);
                    Color card = Over(ground, ThemeTones.Card(dark), ThemeTones.Card(dark).A / 255d);
                    Color hover = Over(ground, ThemeTones.CardHover(dark), ThemeTones.CardHover(dark).A / 255d);
                    Color accent = Over(ground, ThemeTones.AccentSurface(dark), ThemeTones.AccentSurface(dark).A / 255d);
                    Check(ThemeTones.AccentText(dark), accent, $"{level} Akzent auf Hinweisfläche");
                    foreach (var (surface, name) in new[] { (ground, "Hintergrund"), (card, "Karte"), (hover, "Karte unter der Maus"), (accent, "Hinweisfläche") })
                        Check(Over(surface, ink, 0xAA / 255d), surface, $"{level} blass auf {name}");
                    foreach (var (name, color) in colored)
                    {
                        Check(color, card, $"{level} {name} auf Karte");
                        Check(color, Over(card, color, ThemeTones.BadgeAlpha / 255d), $"{level} {name} als Plakette");
                    }
                }
        }
        Assert.AreEqual(0, problems.Count, string.Join("\n", problems.GroupBy(text => text[..text.IndexOf(':')]).Select(group => group.Min())));

        void Check(Color text, Color surface, string where)
        {
            double contrast = Contrast(text, surface);
            if (contrast < 4.5) problems.Add($"{where}: {contrast:0.00}");
        }
    }

    // Violett ist nur Akzent: Hintergrund, Karten und Seitenleiste bleiben auf jeder
    // Glasstufe nahezu neutral, und die Karten heben sich ohne Linie ab.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void SurfacesStayNeutralAndCardsStandOut(bool dark)
    {
        Color mica = dark ? Rgb(0x20, 0x20, 0x20) : Rgb(0xEA, 0xEA, 0xEA);
        foreach (GlassLevel level in Enum.GetValues<GlassLevel>())
        {
            Color root = Over(mica, dark ? Rgb(0, 0, 0) : Rgb(255, 255, 255), GlassRules.RootAlpha(level, hasBackdrop: true) / 255d);
            for (double x = 0; x <= 1; x += 0.05)
                for (double y = 0; y <= 1; y += 0.05)
                {
                    var (a, r, g, b) = AmbientRules.At(x, y, dark, AmbientRules.Strength(level));
                    Color ground = Rgb(root.R * (1 - a / 255) + r, root.G * (1 - a / 255) + g, root.B * (1 - a / 255) + b);
                    Color card = Over(ground, ThemeTones.Card(dark), ThemeTones.Card(dark).A / 255d);
                    Color panel = ThemeTones.Panel(dark, level == GlassLevel.Strong);
                    Color sidebar = Over(ground, panel, panel.A / 255d);
                    Assert.IsTrue(ground.B - ground.G <= 8, $"{level} Hintergrund {ground} bei {x:0.00},{y:0.00}");
                    Assert.IsTrue(card.B - card.G <= 6, $"{level} Karte {card} bei {x:0.00},{y:0.00}");
                    Assert.IsTrue(sidebar.B - sidebar.G <= 6, $"{level} Seitenleiste {sidebar} bei {x:0.00},{y:0.00}");
                    Assert.IsTrue(card.G - ground.G >= (dark ? 14 : 6), $"{level} Karte {card} auf {ground} bei {x:0.00},{y:0.00}");
                }
        }
    }

    private static Color Rgb(double r, double g, double b) =>
        Color.FromArgb(255, (byte)Math.Round(r), (byte)Math.Round(g), (byte)Math.Round(b));

    private static Color Over(Color below, Color above, double alpha) => Rgb(
        below.R + (above.R - below.R) * alpha, below.G + (above.G - below.G) * alpha, below.B + (above.B - below.B) * alpha);

    private static double Contrast(Color first, Color second)
    {
        double a = Luminance(first), b = Luminance(second);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Luminance(Color color)
    {
        static double Linear(byte value) => value / 255d <= 0.04045 ? value / 255d / 12.92 : Math.Pow((value / 255d + 0.055) / 1.055, 2.4);
        return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
    }
}
