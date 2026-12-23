using System.Collections;
using System.Reflection;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        /// <summary>
        /// Serach speaks the open page of his conversation with his recorded sentences (owner choice 2026-12-09: Charon),
        /// falls silent when the talk ends and changes his words with the page. The recordings are private; without them
        /// he stays silent and the recording part is reported as ignored.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator SerachSpeaksHisRecordedPageAndFallsSilentWhenTheTalkEnds()
        {
            _runtime.enabled = false;
            Assert.AreEqual(3, ArrangeCryptKill().Kills);
            CollectCryptLoot();
            MoveStory(0, 24000);
            CallWorldInteraction("AdvanceCrypt");
            Assert.IsTrue(Game.InCourt);
            yield return null;
            var atmosphere = (AshenAtmosphere)typeof(ArenaRuntime).GetField("_atmosphere", Flags).GetValue(_runtime);
            Assert.IsNotNull(atmosphere);
            Assert.IsTrue(WalkCourt(CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 500, 720));
            CallWorldInteraction("UpdatePresentation", 1f);
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();

            TapWorldLabel("Serach", 0);
            Assert.AreEqual(CourtLore.SerachGreeting, SerachDialogueLine());
            CallWorldInteraction("UpdateSerachVoice");
            AudioClip[] greeting = SerachVoice.Clips(CourtLore.SerachGreeting);
            if (greeting.Length == 0)
            {
                Assert.IsFalse(atmosphere.CharacterSpeaking, "Without recordings Serach stays silent");
                Assert.Ignore("Requires Serach's private recordings (Resources/ARE/Voice/Serach, never in the repository)");
            }
            Assert.IsTrue(atmosphere.CharacterSpeaking, "The open greeting is spoken");
            Assert.AreEqual(greeting[0].name, atmosphere.CharacterClip, "It starts with the page's first sentence");
            int started = atmosphere.CharacterLinesStarted;
            CallWorldInteraction("UpdateSerachVoice");
            Assert.AreEqual(started, atmosphere.CharacterLinesStarted, "The same page is not started again every frame");

            SelectSerachAnswer("Verlassen");
            Assert.IsNull(WorldRuntimeField("_worldConversation"));
            CallWorldInteraction("UpdateSerachVoice");
            Assert.IsFalse(atmosphere.CharacterSpeaking, "Leaving the talk silences him at once");

            TapWorldLabel("Serach", 0);
            SelectSerachAnswer("Welche Flamme?");
            TickOnce();
            Assert.AreEqual("Die, die du mitgebracht hast.", SerachDialogueLine());
            CallWorldInteraction("UpdateSerachVoice");
            AudioClip[] flame = SerachVoice.Clips(SerachDialogueLine());
            if (flame.Length > 0)
            {
                Assert.AreEqual(flame[0].name, atmosphere.CharacterClip, "A new page replaces the voice with its own sentence");
                Assert.AreNotEqual(greeting[0].name, flame[0].name);
            }
            else Assert.IsFalse(atmosphere.CharacterSpeaking, "A new page without a full recording silences the old one");
            SelectSerachAnswer("Ich trage kein Feuer.");
            TickOnce();
            CallWorldInteraction("UpdateSerachVoice");
            Assert.AreEqual("Noch nicht.", SerachDialogueLine());
            AudioClip[] notYet = SerachVoice.Clips(SerachDialogueLine());
            if (notYet.Length > 0) Assert.AreEqual(notYet[0].name, atmosphere.CharacterClip);
            else Assert.IsFalse(atmosphere.CharacterSpeaking, "A page without a full recording stays silent");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator EnglishSerachDisplayPreservesGermanVoiceAndCheckpoint()
        {
            _runtime.enabled = false;
            Assert.AreEqual(3, ArrangeCryptKill().Kills);
            CollectCryptLoot();
            MoveStory(0, 24000);
            CallWorldInteraction("AdvanceCrypt");
            Assert.IsTrue(Game.InCourt);
            yield return null;
            Assert.IsTrue(WalkCourt(CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 500, 720));
            CallWorldInteraction("UpdatePresentation", 1f);
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            TapWorldLabel("Serach", 0);
            var target = WorldRuntimeField("_worldConversation");
            Assert.IsNotNull(target);
            string before = Game.Progression.SaveString();
            try
            {
                UiText.SetEnglish(false, false);
                Assert.AreEqual(CourtLore.SerachGreeting, CallWorldInteraction("WorldDialogueDisplayLine", target));
                UiText.SetEnglish(true, false);
                Assert.AreEqual("Halt. Not because of the fence. Not because of the graves. Because of the flame.",
                    CallWorldInteraction("WorldDialogueDisplayLine", target));
                Assert.AreEqual(CourtLore.SerachGreeting, CallWorldInteraction("SerachSpokenPage", target));
                CollectionAssert.AreEqual(SerachVoice.Clips(CourtLore.SerachGreeting),
                    SerachVoice.Clips((string)CallWorldInteraction("SerachSpokenPage", target)));
                Assert.AreEqual(before, Game.Progression.SaveString(), "Language switching is presentation only");
            }
            finally
            {
                UiText.SetEnglish(false, false);
            }
        }

        /// <summary>
        /// The figure voice with two short synthetic sentences (no private recordings needed): a page given while the app is
        /// suspended starts on resume instead of keeping the music lowered for good (review of PR #293), then the second
        /// sentence follows after its breath and he falls silent.
        /// </summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator FigureSpeechWaitsOutASuspensionAndSpeaksItsSentencesInOrder()
        {
            _runtime.enabled = false;
            yield return null;
            var atmosphere = _runtime.GetComponentInChildren<AshenAtmosphere>();
            Assert.IsNotNull(atmosphere);
            var first = AudioClip.Create("speech_first", 2400, 1, 24000, false);
            var second = AudioClip.Create("speech_second", 2400, 1, 24000, false);
            try
            {
                atmosphere.Suspend(true);
                atmosphere.SpeakCharacter(new[] { first, second });
                Assert.AreEqual("", atmosphere.CharacterClip, "Nothing starts while the app is suspended");
                int started = atmosphere.CharacterLinesStarted;
                atmosphere.Suspend(false);
                yield return null; // exactly one atmosphere update: a sentence never starts and ends in the same frame
                Assert.AreEqual("speech_first", atmosphere.CharacterClip, "On resume the page starts with its first sentence");
                Assert.AreEqual(started + 1, atmosphere.CharacterLinesStarted);
                started = atmosphere.CharacterLinesStarted;
                float until = Time.realtimeSinceStartup + 5f;
                while (atmosphere.CharacterClip != "speech_second" && Time.realtimeSinceStartup < until) yield return null;
                Assert.AreEqual("speech_second", atmosphere.CharacterClip, "The second sentence follows after a breath");
                Assert.AreEqual(started + 1, atmosphere.CharacterLinesStarted);
                until = Time.realtimeSinceStartup + 5f;
                while (atmosphere.CharacterSpeaking && Time.realtimeSinceStartup < until) yield return null;
                Assert.IsFalse(atmosphere.CharacterSpeaking, "After the last sentence he falls silent");
            }
            finally
            {
                atmosphere.StopCharacter();
                Object.Destroy(first); Object.Destroy(second);
            }
        }

        /// <summary>
        /// Trade pages (review of PR #293): Serach speaks only his own words, never the hero's oil question, the prices or
        /// the Wärme label, so a recorded answer is not silenced by the labels beside it. His other pages are unchanged.
        /// </summary>
        [UnityTest]
        public IEnumerator SerachSpeaksOnlyHisOwnWordsOnTradePages()
        {
            _runtime.enabled = false;
            yield return null;
            var targetType = typeof(ArenaRuntime).GetNestedType("WorldTarget", BindingFlags.NonPublic);
            var pageType = typeof(ArenaRuntime).GetNestedType("SerachTradePage", BindingFlags.NonPublic);
            var spoken = typeof(ArenaRuntime).GetMethod("SerachSpokenPage", Flags);
            var shown = typeof(ArenaRuntime).GetMethod("WorldDialogueLine", Flags);
            Assert.IsNotNull(targetType); Assert.IsNotNull(pageType); Assert.IsNotNull(spoken); Assert.IsNotNull(shown);
            object target = System.Activator.CreateInstance(targetType, true);
            var kindType = typeof(ArenaRuntime).GetNestedType("WorldTargetKind", BindingFlags.NonPublic);
            targetType.GetField("Kind").SetValue(target, System.Enum.Parse(kindType, "Serach"));
            System.Func<string, string> speak = page =>
            {
                targetType.GetField("TradePage").SetValue(target, System.Enum.Parse(pageType, page));
                return (string)spoken.Invoke(_runtime, new[] { target });
            };
            Assert.AreEqual(string.Join("\n", SerachTrade.Opening), speak("Wares"));
            Assert.AreEqual(string.Join("\n", SerachTrade.DeclineReply), speak("Decline"));
            Assert.AreEqual(string.Join("\n", SerachTrade.OilAnswer), speak("Oil"), "The hero's question and the price are not his words");
            Assert.AreEqual(string.Join("\n", SerachTrade.PendantWords), speak("Pendant"));
            Assert.IsNull(speak("Core"), "The lantern core page holds only its price");
            StringAssert.Contains("Wärme", (string)shown.Invoke(_runtime, new[] { target }), "The page itself still shows the Wärme");
            targetType.GetField("TradePage").SetValue(target, System.Enum.Parse(pageType, "None"));
            Assert.AreEqual((string)shown.Invoke(_runtime, new[] { target }), (string)spoken.Invoke(_runtime, new[] { target }), "Other pages are spoken as shown");
        }
    }
}
