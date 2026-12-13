using System.Collections;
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
        private string SerachQuestStatus()
        {
            var property = typeof(CharacterProgression).GetProperty("SerachQuestStatus");
            Assert.IsNotNull(property, "The canonical progression must expose Serach's quest status.");
            return property.GetValue(Game.Progression)?.ToString();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator SerachQuestCanBeDeclinedAndAcceptedAfterSceneReloadAndDeath()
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
                _runtime = new GameObject("Serach_Quest_Offer_Runtime").AddComponent<ArenaRuntime>();
                _runtime.enabled = false;

                Assert.AreEqual(3, ArrangeCryptKill().Kills);
                CollectCryptLoot();
                MoveStory(0, 24000);
                CallWorldInteraction("AdvanceCrypt");
                Assert.IsTrue(WalkCourt(CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 500, 720));
                TapWorldLabel("Serach", 0);
                SelectSerachAnswer("Schweigen"); TickOnce();
                SelectSerachAnswer("Verlassen");
                Assert.IsTrue(Game.Progression.SerachFirstMeeting);
                Assert.IsFalse(Game.TryAnswerSerachQuest(SerachQuestLine.Request, SerachQuestAnswer.Accept, out _),
                    "A caller must not accept from an unopened quest page.");

                TapWorldLabel("Serach", 0);
                SelectSerachAnswer("Deine Laterne?"); TickOnce();
                StringAssert.Contains("Meine Flamme wird kleiner", SerachDialogueLine());
                SelectSerachAnswer("Was fehlt ihr?"); TickOnce();
                StringAssert.Contains("Drei Namen", SerachDialogueLine());
                SelectSerachAnswer("Ich habe andere Sorgen."); TickOnce();
                Assert.AreEqual("declined", SerachQuestStatus());
                SelectSerachAnswer("Verlassen");

                Assert.IsTrue(SceneManager.SetActiveScene(_previous));
                yield return SceneManager.UnloadSceneAsync(_scene);
                yield return SceneManager.LoadSceneAsync("AshenEntry", LoadSceneMode.Additive);
                _scene = SceneManager.GetSceneByPath("Assets/Scenes/AshenEntry.unity");
                Assert.IsTrue(SceneManager.SetActiveScene(_scene));
                _runtime = new GameObject("Serach_Quest_Offer_Reload").AddComponent<ArenaRuntime>();
                _runtime.enabled = false;
                Assert.AreEqual("declined", SerachQuestStatus());
                Assert.AreEqual(1, _scene.GetRootGameObjects().Count(root => root.GetComponent<ArenaRuntime>() != null));

                Assert.IsTrue(WalkCourt(CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 500, 720));
                TapWorldLabel("Serach", 0);
                SelectSerachAnswer("Ich hole dir die Funken."); TickOnce();
                StringAssert.Contains("sprich jeden Namen laut aus", SerachDialogueLine());
                Assert.AreEqual("active", SerachQuestStatus());
                SelectSerachAnswer("Verlassen");

                typeof(ArenaSimulation).GetMethod("ReceiveBlowFrom", Flags).Invoke(Game,
                    new object[] { 9999, Game.PlayerXmm, Game.PlayerZmm - 1000 });
                Assert.IsTrue(Game.GameOver);
                CallWorldInteraction("Restart");
                Assert.IsTrue(Game.InCourt && !Game.GameOver);
                Assert.AreEqual("active", SerachQuestStatus());
            }
            finally { Time.timeScale = 1f; }
        }
    }
}
