using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinVora.Tests;

[TestClass]
public sealed class ChangelogTests
{
    [TestMethod]
    public void NewestEntryIsTheCurrentVersionAndOlderOnesKeepTheirNumber()
    {
        var entries = ChangelogEntries.For("99.0.0");
        Assert.AreEqual("Version 99.0.0", entries[0].Title);
        Assert.AreEqual(1, entries.Count(entry => entry.Title.Contains("99.0.0")));
        CollectionAssert.AllItemsAreUnique(entries.Select(entry => entry.Title).ToArray());
        Assert.IsTrue(entries.All(entry => !string.IsNullOrWhiteSpace(entry.De)));
        Assert.IsFalse(string.IsNullOrWhiteSpace(entries[0].En));
    }
}
