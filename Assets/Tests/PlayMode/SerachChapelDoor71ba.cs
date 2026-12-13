using System.Collections;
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
        [UnityTest, Timeout(600000)]
        public IEnumerator ChildChapelSealRequiresQuestAndStaysOpenAcrossReloadAndDeath()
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
                _runtime = new GameObject("Serach_Chapel_Door_Runtime").AddComponent<ArenaRuntime>();
                _runtime.enabled = false;
                Assert.AreEqual(3, ArrangeCryptKill().Kills);
                CollectCryptLoot();
                MoveStory(0, 24000);
                CallWorldInteraction("AdvanceCrypt");
                Assert.IsTrue(Game.InCourt);
                Assert.IsFalse(Game.CanStand(0, 64000), "The sealed door must block entry before the quest.");
                Assert.IsFalse(Game.CanStand(-2000, 64000), "The separating wall must remain solid.");
                Assert.IsNotNull(GameObject.Find("Serach_Kinderkapelle_Wand"));
                Assert.IsNotNull(GameObject.Find("Serach_Kinderkapelle_Tuer"));

                // A legacy checkpoint may have left the player in the formerly open rear of the chapel.
                SetWorldPosition(0, 65000);
                bool escaped = WalkCourt(0, 62800, 500, 1000);
                Assert.IsTrue(escaped, "A player already inside must be able to leave the sealed room: " + Game.PlayerXmm + "," + Game.PlayerZmm);

                Assert.IsTrue(WalkCourt(CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 500, 720));
                TapWorldLabel("Serach", 0);
                SelectSerachAnswer("Schweigen"); TickOnce();
                SelectSerachAnswer("Verlassen");
                TapWorldLabel("Serach", 0);
                SelectSerachAnswer("Deine Laterne?"); TickOnce();
                SelectSerachAnswer("Was fehlt ihr?"); TickOnce();
                SelectSerachAnswer("Ich hole dir die Funken."); TickOnce();
                SelectSerachAnswer("Verlassen");
                Assert.AreEqual("active", SerachQuestStatus());

                Assert.IsTrue(WalkCourt(0, 62800, 500, 1000));
                TapWorldLabel("ChildChapel", 0); TickOnce();
                Assert.IsTrue(Game.CanStand(0, 64000), "Accepting the quest permits opening the seal at the door.");
                Assert.IsFalse(Game.CanStand(-2000, 64000), "Opening the door must not remove the wall.");
                Assert.IsTrue(WalkCourt(0, 65000, 400, 1000), "The separated room must be reachable through the opened door.");

                Assert.IsTrue(SceneManager.SetActiveScene(_previous));
                yield return SceneManager.UnloadSceneAsync(_scene);
                yield return SceneManager.LoadSceneAsync("AshenEntry", LoadSceneMode.Additive);
                _scene = SceneManager.GetSceneByPath("Assets/Scenes/AshenEntry.unity");
                Assert.IsTrue(SceneManager.SetActiveScene(_scene));
                _runtime = new GameObject("Serach_Chapel_Door_Reload").AddComponent<ArenaRuntime>();
                _runtime.enabled = false;
                Assert.IsTrue(Game.CanStand(0, 64000), "The opened seal must survive a real scene reload.");
                Assert.AreEqual("active", SerachQuestStatus());
                typeof(ArenaSimulation).GetMethod("ReceiveBlowFrom", Flags).Invoke(Game,
                    new object[] { 9999, Game.PlayerXmm, Game.PlayerZmm - 1000 });
                Assert.IsTrue(Game.GameOver);
                CallWorldInteraction("Restart");
                Assert.IsTrue(Game.InCourt && !Game.GameOver);
                Assert.IsTrue(Game.CanStand(0, 64000), "Respawn must not reseal the room.");
            }
            finally { Time.timeScale = 1f; }
        }
    }
}
