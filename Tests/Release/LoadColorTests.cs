using Microsoft.VisualStudio.TestTools.UnitTesting;
using Windows.UI;

namespace WinVora.Tests;

[TestClass]
public sealed class LoadColorTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void LoadIsGreenThenYellowThenRedWithoutJumps(bool dark)
    {
        Color low = ThemeTones.Load(20, dark), middle = ThemeTones.Load(72, dark), high = ThemeTones.Load(90, dark);
        Assert.IsTrue(low.G > low.R && low.G > low.B);
        Assert.IsTrue(middle.R > middle.B + 80 && middle.G > middle.B + 80);
        Assert.IsTrue(high.R > high.G + 80 && high.R > high.B + 80);
        Assert.AreEqual(high, ThemeTones.Load(100, dark));
        Color last = ThemeTones.Load(0, dark);
        for (int percent = 1; percent <= 100; percent++)
        {
            Color now = ThemeTones.Load(percent, dark);
            Assert.IsTrue(Math.Abs(now.R - last.R) + Math.Abs(now.G - last.G) + Math.Abs(now.B - last.B) < 30, $"Sprung bei {percent} %");
            last = now;
        }
    }

    [TestMethod]
    public void SidebarShowsNamesOnlyInLargeWindowsAndDoesNotFlicker()
    {
        Assert.IsTrue(SidebarRules.IsWide(1280, null));
        Assert.IsFalse(SidebarRules.IsWide(1100, true));
        Assert.IsTrue(SidebarRules.IsWide(1225, true));
        Assert.IsFalse(SidebarRules.IsWide(1225, false));
    }
}
