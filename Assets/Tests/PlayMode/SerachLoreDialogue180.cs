using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        private List<string> SerachLoreAnswerLabels()
        {
            CallWorldInteraction("RefreshWorldAnswers");
            var labels = new List<string>();
            foreach (object answer in (IList)WorldRuntimeField("_worldAnswers"))
                labels.Add((string)answer.GetType().GetField("Item1").GetValue(answer));
            return labels;
        }

        private string ListenForSerachBark(int ticks)
        {
            typeof(ArenaRuntime).GetField("_serachBark", Flags).SetValue(_runtime, null);
            for (int i = 0; i < ticks; i++)
            {
                Game.Step();
                CallWorldInteraction("PollSerachBark");
                var bark = (string)WorldRuntimeField("_serachBark");
                if (bark != null) return bark;
            }
            return null;
        }

        /// <summary>#180: Serach's lore pages at his ring, his memory across a scene reload, barks only outside a conversation.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator SerachLoreTopicsBarksAndMemorySurviveSceneReload()
        {
            Time.timeScale = 5f;
            try
            {
                yield return SceneManager.LoadSceneAsync("AshenEntry", LoadSceneMode.Additive);
                var scene = SceneManager.GetSceneByPath("Assets/Scenes/AshenEntry.unity");
                Assert.IsTrue(scene.IsValid() && scene.isLoaded);
                Assert.IsTrue(SceneManager.SetActiveScene(scene));
                yield return SceneManager.UnloadSceneAsync(_scene);
                _scene = scene;
                _runtime = new GameObject("Serach_Lore_Runtime").AddComponent<ArenaRuntime>();
                _runtime.enabled = false;
                var published = Resources.Load<AshenFadenwerkText>(AshenFadenwerkText.ResourceName);
                Assert.IsTrue(published != null && published.Valid && published.SerachLoreValid, "Serach's lore must be published");

                Assert.AreEqual(3, ArrangeCryptKill().Kills);
                CollectCryptLoot();
                MoveStory(0, 24000);
                CallWorldInteraction("AdvanceCrypt");
                Assert.IsTrue(WalkCourt(CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 500, 720));
                TapWorldLabel("Serach", 0);
                CollectionAssert.DoesNotContain(SerachLoreAnswerLabels(), "Ich habe Fragen.", "Chapter 8 waits for the first meeting");
                SelectSerachAnswer("Schweigen"); TickOnce();
                SelectSerachAnswer("Verlassen");
                Assert.IsTrue(Game.Progression.SerachFirstMeeting);

                TapWorldLabel("Serach", 0);
                SelectSerachAnswer("Ich habe Fragen."); TickOnce();
                Assert.AreEqual("Eine Flamme zeigt den Weg. Sie entscheidet nicht, wohin du gehst.", SerachDialogueLine());
                var topics = SerachLoreAnswerLabels();
                CollectionAssert.Contains(topics, "Was weißt du über mich?");
                CollectionAssert.DoesNotContain(topics, "War ich schon einmal hier?", "The past waits for the warning and a recognition");
                CollectionAssert.DoesNotContain(topics, "Wer ist die Aschekönigin?", "Nobody named the Ash Queen yet");
                SelectSerachAnswer("Was weißt du über mich?"); TickOnce();
                Assert.AreEqual("Wenig genug, um dich nicht zu fürchten. Mehr als genug, um dich nicht allein zu lassen.", SerachDialogueLine());
                SelectSerachAnswer("Ich erinnere mich an nichts."); TickOnce();
                Assert.AreEqual("Erinnerung ist kein Beweis für Unschuld. Auch die Asche erinnert sich nicht an den Brand. " +
                    "Sie zeigt nur, dass etwas gebrannt hat.", SerachDialogueLine());
                SelectSerachAnswer("Verlassen");
                Assert.IsTrue(Game.Progression.SerachRemembers(SerachLore.WarningContext));

                TapWorldLabel("Serach", 0);
                Assert.IsNull(ListenForSerachBark(950), "No ambient line while a conversation is open");
                SelectSerachAnswer("Verlassen");
                string bark = ListenForSerachBark(950);
                Assert.IsNotNull(bark, "Serach speaks within 90 seconds once the conversation is closed");
                CollectionAssert.Contains(published.serachLoreTexts.Skip(AuthoredSerachLoreBinding.Keys.Length).ToArray(), bark);
                TapWorldLabel("Serach", 0);
                CallWorldInteraction("UpdateSerachBark");
                Assert.IsNull(WorldRuntimeField("_serachBark"), "A conversation ends the overlay");
                SelectSerachAnswer("Verlassen");

                Assert.IsTrue(SceneManager.SetActiveScene(_previous));
                yield return SceneManager.UnloadSceneAsync(_scene);
                yield return SceneManager.LoadSceneAsync("AshenEntry", LoadSceneMode.Additive);
                _scene = SceneManager.GetSceneByPath("Assets/Scenes/AshenEntry.unity");
                Assert.IsTrue(SceneManager.SetActiveScene(_scene));
                _runtime = new GameObject("Serach_Lore_Reload").AddComponent<ArenaRuntime>();
                _runtime.enabled = false;
                Assert.IsTrue(Game.Progression.SerachRemembers(SerachLore.WarningContext), "Serach remembers the warning after a reload");

                Assert.IsTrue(WalkCourt(CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 500, 720));
                TapWorldLabel("Serach", 0);
                SelectSerachAnswer("Ich habe Fragen."); TickOnce();
                SelectSerachAnswer("Ich bin hier, um die Ascheländer zu retten."); TickOnce();
                Assert.AreEqual("Dann beginne damit, einen Toten nicht zu vergessen. Rettung, die keine Namen kennt, ist nur ein " +
                    "anderer Name für Herrschaft.", SerachDialogueLine());
                SelectSerachAnswer("Verlassen");
                Assert.IsTrue(WalkCourt(ArenaSimulation.ChronicleX, ArenaSimulation.ChronicleZ, 500, 720));
                TapWorldLabel("History", (int)SerachLead.Chronicle);
                Assert.IsFalse(Game.Progression.HeroKnowsAshQueenName);
                SelectSerachAnswer("Chronik lesen");
                Assert.IsFalse((bool)typeof(ArenaRuntime).GetProperty("SimulationPaused", Flags).GetValue(_runtime),
                    "The pending read must be able to consume one fixed tick.");
                TickOnce();
                Assert.IsTrue(Game.Progression.HeroKnowsAshQueenName);
                StringAssert.Contains("Aschekönigin", SerachDialogueLine());
                SelectSerachAnswer("Verlassen");
                TapWorldLabel("History", (int)SerachLead.Chronicle);
                SelectSerachAnswer("Erneut lesen");
                SelectSerachAnswer("Verlassen");
                Assert.IsTrue(WalkCourt(CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 500, 720));
                TapWorldLabel("Serach", 0);
                SelectSerachAnswer("Ich habe Fragen."); TickOnce();
                SelectSerachAnswer("Wer ist die Aschekönigin?"); TickOnce();
                StringAssert.Contains("Eine Königin ohne Krone", SerachDialogueLine());
                SelectSerachAnswer("Verlassen");
                var archive = Game.Progression.Social.Forge.Archive;
                Assert.AreEqual(1, archive.Events.Count(e => e.Context == "ashen.vey.chronicle"));
                Assert.AreEqual(1, archive.Events.Count(e => e.Context == SerachLore.WarningContext));
                Assert.AreEqual(1, archive.Events.Count(e => e.Context == SerachLore.HeroContext));
            }
            finally { Time.timeScale = 1f; }
        }
    }
}
