using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace WinVora.Tests
{
    [TestClass]
    public sealed class SearchTests
    {
        private static SearchEntry Entry(string title, SearchKind kind = SearchKind.Page, string detail = "", string keywords = "") =>
            new(title, kind, title, "", () => Task.CompletedTask, detail, keywords);

        private static string[] Find(string query, params SearchEntry[] entries) =>
            GlobalSearch.Find(entries, query, Array.Empty<string>()).Select(entry => entry.Title).ToArray();

        [TestMethod]
        public void BetterMatchesComeFirst()
        {
            CollectionAssert.AreEqual(
                new[] { "Update", "Updatekanal", "Programm-Update", "Autoupdate", "Winget", "Sonstiges" },
                Find("update",
                    Entry("Sonstiges", detail: "Letztes Update"),
                    Entry("Winget", keywords: "Update"),
                    Entry("Autoupdate"),
                    Entry("Programm-Update"),
                    Entry("Updatekanal"),
                    Entry("Update")));
        }

        [TestMethod]
        public void EqualMatchesFollowKindAndThenTitle()
        {
            CollectionAssert.AreEqual(
                new[] { "Discord Seite", "Discord A", "Discord B" },
                Find("discord",
                    Entry("Discord B", SearchKind.Program),
                    Entry("Discord A", SearchKind.Program),
                    Entry("Discord Seite")));
        }

        [TestMethod]
        public void PageWinsOverSettingThatMerelyStartsWithTheWord()
        {
            CollectionAssert.AreEqual(new[] { "Programm-Updates", "Updatekanal" },
                Find("update", Entry("Updatekanal", SearchKind.Setting), Entry("Programm-Updates")));
        }

        [TestMethod]
        public void EveryWordMustMatchAndUmlautsAreOptional()
        {
            var entries = new[] { Entry("Doppelte Dateien suchen"), Entry("Veränderungen") };
            CollectionAssert.AreEqual(new[] { "Doppelte Dateien suchen" }, Find("  dateien   DOPPELTE ", entries));
            CollectionAssert.AreEqual(new[] { "Veränderungen" }, Find("veranderungen", entries));
            Assert.AreEqual(0, Find("dateien xyz", entries).Length);
        }

        [TestMethod]
        public void EmptyQueryShowsRecentThenPagesAndHidesPrograms()
        {
            var entries = new[] { Entry("Discord", SearchKind.Program), Entry("Farbschema", SearchKind.Setting), Entry("Bericht", SearchKind.Function), Entry("Dashboard"), Entry("Updates") };
            var found = GlobalSearch.Find(entries, " ", new[] { "Bericht", "Farbschema" }).Select(entry => entry.Title).ToArray();
            CollectionAssert.AreEqual(new[] { "Bericht", "Farbschema", "Dashboard", "Updates" }, found);
        }

        [TestMethod]
        public void ManyProgramsDoNotPushOutOtherKinds()
        {
            var entries = Enumerable.Range(0, 200).Select(index => Entry($"Microsoft {index:000}", SearchKind.Program))
                .Append(Entry("Hinweis", SearchKind.Setting, detail: "Microsoft")).ToArray();
            string[] found = Find("microsoft", entries);
            Assert.AreEqual(13, found.Length);
            Assert.AreEqual("Hinweis", found[^1]);
        }

        [TestMethod]
        public void ArrowKeysWrapAround()
        {
            Assert.AreEqual(1, GlobalSearch.Move(0, 1, 3));
            Assert.AreEqual(0, GlobalSearch.Move(2, 1, 3));
            Assert.AreEqual(2, GlobalSearch.Move(0, -1, 3));
            Assert.AreEqual(0, GlobalSearch.Move(-1, 1, 3));
            Assert.AreEqual(-1, GlobalSearch.Move(-1, 1, 0));
        }

        [TestMethod]
        public void PublisherLinksAreNotThePublisherName()
        {
            Assert.IsTrue(WingetTableParser.IsPublisherKey("Publisher"));
            Assert.IsTrue(WingetTableParser.IsPublisherKey("Herausgeber"));
            Assert.IsFalse(WingetTableParser.IsPublisherKey("Publisher Support Url"));
            Assert.IsFalse(WingetTableParser.IsPublisherKey("Herausgeber-Support-URL"));
        }
    }
}
