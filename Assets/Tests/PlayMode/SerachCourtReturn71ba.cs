using System.Collections;
using System.Linq;
using AreArpg.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest, Timeout(600000)]
        public IEnumerator SerachCanBeRevisitedFromTheVillageAndAfterSceneReload()
        {
            Time.timeScale = 5f;
            try
            {
                var created = SceneManager.LoadSceneAsync("AshenEntry", LoadSceneMode.Additive);
                Assert.IsNotNull(created);
                yield return created;
                var realScene = SceneManager.GetSceneByPath("Assets/Scenes/AshenEntry.unity");
                Assert.IsTrue(realScene.IsValid() && realScene.isLoaded);
                Assert.IsTrue(SceneManager.SetActiveScene(realScene));
                yield return SceneManager.UnloadSceneAsync(_scene);
                _scene = realScene;
                _runtime = new GameObject("Serach_Court_Return_Runtime").AddComponent<AreArpg.UnityClient.ArenaRuntime>();
                _runtime.enabled = false;

                Assert.AreEqual(3, ArrangeCryptKill().Kills);
                CollectCryptLoot();
                MoveStory(0, 24000);
                CallWorldInteraction("AdvanceCrypt");
                Assert.IsTrue(Game.InCourt);
                Assert.IsTrue(WalkCourt(CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 500, 720));
                TapWorldLabel("Serach", 0);
                SelectSerachAnswer("Schweigen");
                TickOnce();
                SelectSerachAnswer("Verlassen");
                Assert.IsTrue(Game.Progression.SerachFirstMeeting);
                CrossCourt();
                Assert.IsTrue(Game.IsVillage);
                if (Game.ArrivalScenePending) Assert.IsTrue(Game.CompleteArrivalScene());
                var kills = Game.Progression.LifetimeKills;
                var items = Game.Progression.Items.Select(item => item.InstanceId).ToArray();

                // Leave the arrival radius before walking back to the southern exit.
                MoveStory(0, -18000);
                MoveStory(0, -24000);
                CallWorldInteraction("AdvanceCrypt");
                Assert.IsTrue(Game.InCourt, "The village passage must permit a return to Serach's court.");
                Assert.IsTrue(Game.Progression.SerachFirstMeeting);
                Assert.AreEqual(kills, Game.Progression.LifetimeKills);
                CollectionAssert.AreEqual(items, Game.Progression.Items.Select(item => item.InstanceId).ToArray());

                Assert.IsTrue(SceneManager.SetActiveScene(_previous));
                yield return SceneManager.UnloadSceneAsync(_scene);
                yield return SceneManager.LoadSceneAsync("AshenEntry", LoadSceneMode.Additive);
                _scene = SceneManager.GetSceneByPath("Assets/Scenes/AshenEntry.unity");
                Assert.IsTrue(SceneManager.SetActiveScene(_scene));
                _runtime = new GameObject("Serach_Court_Return_Reload").AddComponent<AreArpg.UnityClient.ArenaRuntime>();
                _runtime.enabled = false;
                Assert.IsTrue(Game.InCourt, "The court checkpoint must survive a real scene reload.");
                Assert.IsTrue(Game.Progression.SerachFirstMeeting);
                Assert.AreEqual(1, _scene.GetRootGameObjects().Count(root =>
                    root.GetComponent<AreArpg.UnityClient.ArenaRuntime>() != null));
                Assert.AreEqual(kills, Game.Progression.LifetimeKills);
                CollectionAssert.AreEqual(items, Game.Progression.Items.Select(item => item.InstanceId).ToArray());

                typeof(ArenaSimulation).GetMethod("ReceiveBlowFrom", Flags).Invoke(Game,
                    new object[] { 9999, Game.PlayerXmm, Game.PlayerZmm - 1000 });
                Assert.IsTrue(Game.GameOver);
                CallWorldInteraction("Restart");
                Assert.IsTrue(Game.InCourt && !Game.GameOver && Game.Progression.SerachFirstMeeting);
                Assert.IsTrue(WalkCourt(CourtLayout.ExitXmm, CourtLayout.ExitZmm, 1500));
                CallWorldInteraction("AdvanceCrypt");
                Assert.IsTrue(Game.IsVillage);
                Assert.IsFalse(Game.AtVillageCourtGate, "Returning to the village must not immediately send the player back.");
                Assert.AreEqual(kills, Game.Progression.LifetimeKills);
                CollectionAssert.AreEqual(items, Game.Progression.Items.Select(item => item.InstanceId).ToArray());
            }
            finally
            {
                Time.timeScale = 1f;
            }
        }
    }
}
