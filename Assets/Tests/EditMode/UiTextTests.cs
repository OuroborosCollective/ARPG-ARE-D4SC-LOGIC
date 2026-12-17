using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;

namespace AreArpg.EditMode.Tests
{
    /// <summary>
    /// The English menu table (owner decision 2026-12-17): German text is the key, unknown text stays German, the editor
    /// never stores a language choice, and the table loads from Resources.
    /// </summary>
    public sealed class UiTextTests
    {
        [TearDown]
        public void BackToGerman() => UiText.SetEnglish(false, false);

        [Test]
        public void EnglishTranslatesKnownTextAndLeavesEverythingElseGerman()
        {
            Assert.IsFalse(UiText.English, "The editor starts German");
            Assert.AreEqual("ZURÜCK", UiText.T("ZURÜCK"));
            UiText.SetEnglish(true, false);
            Assert.AreEqual("BACK", UiText.T("ZURÜCK"));
            Assert.AreEqual("OPTIONS", UiText.T("OPTIONEN"));
            Assert.AreEqual("PICK UP (E)", UiText.T("AUF-\nHEBEN (E)"), "A line break in the source is a line break in the key");
            Assert.AreEqual("Eine Zeile ohne Übersetzung", UiText.T("Eine Zeile ohne Übersetzung"));
            Assert.IsNull(UiText.T(null));
            Assert.AreEqual("", UiText.T(""));
            UiText.SetEnglish(false, false);
            Assert.AreEqual("ZURÜCK", UiText.T("ZURÜCK"));
        }

        [Test]
        public void TheEditorNeverStoresTheLanguage()
        {
            string before = PlayerPrefs.GetString(UiText.PrefKey, "<none>");
            UiText.SetEnglish(true);
            Assert.IsTrue(UiText.English);
            Assert.AreEqual(before, PlayerPrefs.GetString(UiText.PrefKey, "<none>"), "A choice in the editor stays out of PlayerPrefs");
        }

        [Test]
        public void TheTableReadsTabsLineBreaksAndKeepsTheFirstOfTwoKeys()
        {
            var table = UiText.Parse("# comment\nA\\nB\tX\\nY\r\nno tab here\n\tno key\nA\\nB\tsecond\nC \tD \n");
            Assert.AreEqual(2, table.Count);
            Assert.AreEqual("X\nY", table["A\nB"]);
            Assert.AreEqual("D ", table["C "], "Spaces around fragments are part of the text");
        }

        [Test]
        public void TheShippedTableLoadsFromResources()
        {
            Assert.Greater(UiText.Table.Count, 300);
            Assert.AreEqual("BAG", UiText.EnglishFor("TASCHE"));
            Assert.AreEqual("Hunter", UiText.EnglishFor("Jäger"));
            Assert.IsNull(UiText.EnglishFor("Serach"), "Names are not in the table, so they stay German");
        }
    }
}
