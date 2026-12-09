using System;
using System.Collections.Generic;
using System.Reflection;
using AreArpg.UnityClient;
using NUnit.Framework;

namespace AreArpg.EditMode.Tests
{
    /// <summary>
    /// Serach's recorded voice (owner choice 2026-12-09: Charon). A page is spoken only when every sentence on it has a
    /// recording, in the page's own order; a half-recorded page stays silent until its missing sentences arrive.
    /// </summary>
    public sealed class SerachVoiceTests
    {
        static readonly List<KeyValuePair<string, string>> Index = new List<KeyValuePair<string, string>>
        {
            new KeyValuePair<string, string>("Halt.", "VO_DE_SERACH_MEET01_001_v01"),
            new KeyValuePair<string, string>("Nicht wegen des Zauns.", "VO_DE_SERACH_MEET01_002_v01"),
            new KeyValuePair<string, string>("Nicht wegen der Gräber.", "VO_DE_SERACH_MEET01_003_v01"),
            new KeyValuePair<string, string>("Eine Flamme zeigt den Weg.", "VO_DE_SERACH_LORE01_001_v01"),
            new KeyValuePair<string, string>("Eine Flamme zeigt den Weg. Sie brennt.", "VO_DE_SERACH_TEST_LONG_v01"),
            new KeyValuePair<string, string>("Sie entscheidet nicht, wohin du gehst.", "VO_DE_SERACH_LORE01_002_v01"),
        };

        static Func<string, IList<KeyValuePair<string, string>>, string[]> Plan()
        {
            MethodInfo plan = typeof(ArenaRuntime).Assembly.GetType("AreArpg.UnityClient.SerachVoice")?.GetMethod("Plan", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(plan, "SerachVoice.Plan(string, IList<KeyValuePair<string,string>>)");
            return (page, index) => (string[])plan.Invoke(null, new object[] { page, index });
        }

        [Test]
        public void AFullyRecordedPageIsSpokenSentenceBySentenceInItsOrder()
        {
            CollectionAssert.AreEqual(new[] { "VO_DE_SERACH_MEET01_001_v01", "VO_DE_SERACH_MEET01_002_v01", "VO_DE_SERACH_MEET01_003_v01" },
                Plan()("Halt. Nicht wegen des Zauns. Nicht wegen der Gräber.", Index));
        }

        [Test]
        public void LineBreaksAndParagraphsOfThePageDoNotMatter()
        {
            // Lore pages join paragraphs with a space, trade and memorial pages with line breaks.
            CollectionAssert.AreEqual(new[] { "VO_DE_SERACH_LORE01_001_v01", "VO_DE_SERACH_LORE01_002_v01" },
                Plan()("  Eine Flamme zeigt den Weg.\n\nSie entscheidet nicht,  wohin du gehst.\n", Index));
        }

        [Test]
        public void AHalfRecordedPageStaysSilent()
        {
            CollectionAssert.IsEmpty(Plan()("Halt. Nicht wegen des Zauns. Ein Satz ohne Aufnahme.", Index), "No sentence is skipped mid-page");
            CollectionAssert.IsEmpty(Plan()("Halt", Index), "A sentence must match whole, punctuation included");
            CollectionAssert.IsEmpty(Plan()("Halt.Nicht wegen des Zauns.", Index), "Sentences are separate words, not glued");
            CollectionAssert.IsEmpty(Plan()("", Index));
            CollectionAssert.IsEmpty(Plan()(null, Index));
            CollectionAssert.IsEmpty(Plan()("Halt.", new List<KeyValuePair<string, string>>()), "Without recordings everything stays silent");
        }

        [Test]
        public void TheLongestRecordingThatFitsTheTextWins()
        {
            CollectionAssert.AreEqual(new[] { "VO_DE_SERACH_TEST_LONG_v01" }, Plan()("Eine Flamme zeigt den Weg. Sie brennt.", Index));
        }

        [Test]
        public void TheIndexFileIsReadLineByLine()
        {
            MethodInfo parse = typeof(ArenaRuntime).Assembly.GetType("AreArpg.UnityClient.SerachVoice")?.GetMethod("ParseIndex", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(parse, "SerachVoice.ParseIndex(string)");
            var index = (List<KeyValuePair<string, string>>)parse.Invoke(null, new object[] { "VO_A_v01\tHalt.\r\n\nVO_B_v01\tNicht wegen des Zauns.\nbroken line\n" });
            Assert.AreEqual(2, index.Count, "Empty or malformed lines are ignored");
            Assert.AreEqual("Halt.", index[0].Key); Assert.AreEqual("VO_A_v01", index[0].Value);
            Assert.AreEqual("Nicht wegen des Zauns.", index[1].Key);
        }
    }
}
