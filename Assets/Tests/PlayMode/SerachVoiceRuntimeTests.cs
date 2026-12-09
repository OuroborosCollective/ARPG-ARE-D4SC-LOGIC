using System.Collections;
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
            Assert.IsTrue(WalkCourt(1000, 55500, 500, 720));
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
            Assert.Greater(flame.Length, 0, "The first meeting is fully recorded");
            Assert.AreEqual(flame[0].name, atmosphere.CharacterClip, "A new page replaces the voice with its own sentence");
            Assert.AreNotEqual(greeting[0].name, flame[0].name);
            SelectSerachAnswer("Ich trage kein Feuer.");
            TickOnce();
            CallWorldInteraction("UpdateSerachVoice");
            Assert.AreEqual("Noch nicht.", SerachDialogueLine());
            AudioClip[] notYet = SerachVoice.Clips(SerachDialogueLine());
            if (notYet.Length > 0) Assert.AreEqual(notYet[0].name, atmosphere.CharacterClip);
            else Assert.IsFalse(atmosphere.CharacterSpeaking, "A page without a full recording stays silent");
        }
    }
}
