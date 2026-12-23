using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinVora.Tests;

[TestClass]
public class GlassTests
{
    [TestMethod]
    public void EveryLevelSurvivesStorageAsIntensity()
    {
        foreach (GlassLevel level in Enum.GetValues<GlassLevel>())
            Assert.AreEqual(level, GlassRules.FromIntensity(GlassRules.ToIntensity(level)));
        Assert.AreEqual(GlassLevel.Subtle, GlassRules.FromIntensity(new AppSettings().GlassIntensity));
        Assert.AreEqual(GlassLevel.Strong, GlassRules.FromIntensity(64));
    }

    [TestMethod]
    [DataRow(true, false, false, true)]
    [DataRow(false, false, false, false)]
    [DataRow(true, true, false, false)]
    [DataRow(true, false, true, false)]
    public void WindowsSettingsTakePrecedenceOverTheChosenLevel(bool transparency, bool highContrast, bool energySaver, bool glass)
    {
        GlassLevel level = GlassRules.Effective(GlassLevel.Strong, transparency, highContrast, energySaver);
        Assert.AreEqual(glass ? GlassLevel.Strong : GlassLevel.Off, level);
        Assert.AreEqual(GlassLevel.Off, GlassRules.Effective(GlassLevel.Off, transparency, highContrast, energySaver));
    }

    // 0xAA ist die Deckkraft der schwächsten Textfarbe (AppFaintForegroundBrush).
    [TestMethod]
    [DataRow(true, 0.11)]
    [DataRow(false, 0.973)]
    public void FaintTextStaysReadableOnGlassOverAnyContent(bool dark, double tint)
    {
        foreach (GlassLevel level in Enum.GetValues<GlassLevel>())
            foreach (double behind in Enumerable.Range(0, 11).Select(step => step / 10d))
            {
                double contrast = GlassRules.TextContrast(tint, behind, GlassRules.Transmission(level, dark), dark, 0xAA / 255d);
                Assert.IsTrue(contrast >= 4.5, $"{level}, dunkel {dark}, Inhalt {behind:0.0}: {contrast:0.00}:1");
            }
    }

    [TestMethod]
    public void OnlyGlassWithBackdropLetsTheDesktopThrough()
    {
        foreach (GlassLevel level in Enum.GetValues<GlassLevel>())
            Assert.AreEqual(0xFF, GlassRules.RootAlpha(level, hasBackdrop: false));
        Assert.IsTrue(GlassRules.RootAlpha(GlassLevel.Strong, true) < GlassRules.RootAlpha(GlassLevel.Subtle, true));
        Assert.IsTrue(GlassRules.RootAlpha(GlassLevel.Subtle, true) < GlassRules.RootAlpha(GlassLevel.Off, true));
        Assert.AreEqual(0d, GlassRules.Transmission(GlassLevel.Off, true));
    }
}
