using System.Collections;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>Actual Unity Play Mode smoke: boots the same client component used in the build.</summary>
    [Category("RuntimeFlow")]
    public sealed class ArenaBootSmokeTests
    {
        private UnityEngine.SceneManagement.Scene _previous, _arena;
        private ArenaRuntime _smoke;
        private string _slot;
        private int _rate;

        // Bind before Awake. Neither a live runtime nor a saved character belongs
        // to these tests. Let Unity retire the whole arena before removing QA keys.
        [UnitySetUp]
        public IEnumerator OpenSmokeArena()
        {
            _rate = Application.targetFrameRate;
            _previous = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            Assert.IsNull(Object.FindObjectOfType<ArenaRuntime>(),
                "Boot tests require an empty PlayMode scene. A live session must remain untouched.");
            string key = "QA_ARE_ArenaBoot_" + TestContext.CurrentContext.Test.Name;
            foreach (string suffix in new[] { "", "_backup", "_regional_v1", "_regional_v1_backup" })
                Assert.IsFalse(PlayerPrefs.HasKey(key + suffix), "Smoke slot already occupied");
            _slot = key;
            _arena = UnityEngine.SceneManagement.SceneManager.CreateScene("ARE_ArenaBoot_Smoke");
            Assert.IsTrue(UnityEngine.SceneManagement.SceneManager.SetActiveScene(_arena));
            var host = new GameObject("ARE_ARPG_PlayMode_Smoke");
            host.SetActive(false);
            _smoke = host.AddComponent<ArenaRuntime>();
            var field = typeof(ArenaRuntime).GetField("EditorTestSaveKey",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            field.SetValue(_smoke, _slot);
            host.SetActive(true);
            Assert.IsTrue(_smoke.isActiveAndEnabled);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator CloseSmokeArena()
        {
            try
            {
                if (_previous.IsValid() && _previous.isLoaded)
                    Assert.IsTrue(UnityEngine.SceneManagement.SceneManager.SetActiveScene(_previous));
                if (_arena.IsValid() && _arena.isLoaded)
                {
                    var unload = UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(_arena);
                    Assert.IsNotNull(unload);
                    yield return unload;
                }
                Assert.IsTrue(_smoke == null, "The arena must not survive to application quit");
                if (_slot != null)
                {
                    foreach (string suffix in new[] { "", "_backup", "_regional_v1", "_regional_v1_backup" })
                    {
                        PlayerPrefs.DeleteKey(_slot + suffix);
                        Assert.IsFalse(PlayerPrefs.HasKey(_slot + suffix));
                    }
                    PlayerPrefs.Save();
                }
            }
            finally
            {
                _slot = null;
                _smoke = null;
                Application.targetFrameRate = _rate;
            }
        }


        [UnityTest]
        public IEnumerator ClientBuildsArenaWithHeroCameraAndEnemies()
        {
            var runtime = _smoke;

            yield return null;

            Assert.IsNotNull(runtime, "The arena runtime must exist in Play Mode");
            Assert.IsNotNull(GameObject.Find("Wanderer"), "The actual player visual was not built");
            Assert.IsNotNull(GameObject.Find("Enemy_1"), "The first enemy visual was not built");
            Assert.IsNotNull(GameObject.Find("Enemy_3"), "The boss visual was not built");
            Assert.IsNotNull(Camera.main, "The playable scene needs a main camera");
        }

        [UnityTest]
        public IEnumerator ClientBuildsPassageAndKeepsSimulationAdvancing()
        {
            var runtime = _smoke;
            yield return null;
            Assert.IsNotNull(GameObject.Find("Passage_Arch"), "The passage must be part of the actual world");
            var field = typeof(ArenaRuntime).GetField("_game", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var game = (ArenaSimulation)field.GetValue(runtime);
            ulong before = game.CurrentTick;
            yield return new WaitForSeconds(0.35f);
            Assert.Greater(game.CurrentTick, before, "The client must actually advance its 100-ms core");
            Assert.IsTrue(runtime.isActiveAndEnabled);
        }

        [UnityTest]
        public IEnumerator ClientProjectsAnAutonomousNpc()
        {
            var runtime = _smoke;
            yield return null;
            Assert.IsNotNull(GameObject.Find("ARE_NPC_0"));
            var field = typeof(ArenaRuntime).GetField("_game", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var game = (ArenaSimulation)field.GetValue(runtime);
            var npc = game.Npcs[0];
            // Explicit rested/fed fixture: autonomous need-driven rest is valid and must not fail a movement test.
            var memory=npc.Memory;int hunger=memory.Hunger,fatigue=memory.Fatigue,health=memory.Health;
            var memoryType=typeof(AreArpg.Core.NpcMemory);
            memoryType.GetProperty("Hunger").SetValue(memory,0);
            memoryType.GetProperty("Fatigue").SetValue(memory,0);
            memoryType.GetProperty("Health").SetValue(memory,AreArpg.Core.NpcMemory.MaxHealth);
            long x = npc.Xmm, z = npc.Zmm;
            try
            {
                // Includes the admitted four-tick minimum duration and three-tick decision interval.
                yield return new WaitForSeconds(0.9f);
                Assert.IsTrue(npc.Xmm != x || npc.Zmm != z, "The real client must advance the rested adventurer's activity");
                var visual=GameObject.Find("ARE_NPC_0").transform;
                Assert.Less(Vector2.Distance(new Vector2(visual.position.x,visual.position.z),new Vector2(npc.Xmm/1000f,npc.Zmm/1000f)),.5f);
            }
            finally
            {
                memoryType.GetProperty("Hunger").SetValue(memory,hunger);
                memoryType.GetProperty("Fatigue").SetValue(memory,fatigue);
                memoryType.GetProperty("Health").SetValue(memory,health);
            }
        }

        [UnityTest]
        public IEnumerator ClientQuitWritesOnlyToAnIsolatedArenaSlot()
        {
            var runtime = _smoke;
            yield return null;
            const System.Reflection.BindingFlags Hidden =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            string root = (string)typeof(ArenaRuntime).GetField("EditorTestSaveKey", Hidden).GetValue(runtime);
            Assert.IsTrue(root != null && root.StartsWith("QA_ARE_ArenaBoot_", System.StringComparison.Ordinal),
                "A smoke test must never open the regular or private player's slot");
            // Check both existing and absent player slots. A regression must never
            // print a player's save data in the assertion or the test report.
            var players = new System.Collections.Generic.Dictionary<string, string>();
            foreach (string profile in new[] { "ARE_ARPG_", "ARE_OPENWORLD_PILOT_" })
            foreach (string character in new[] { "character_ac1", "entry_v1" })
            foreach (string suffix in new[] { "", "_backup", "_regional_v1", "_regional_v1_backup" })
            {
                string name = profile + character + suffix;
                players.Add(name, PlayerPrefs.HasKey(name) ? PlayerPrefs.GetString(name) : null);
            }

            var quit = typeof(ArenaRuntime).GetMethod("OnApplicationQuit", Hidden);
            Assert.IsNotNull(quit);
            quit.Invoke(runtime, null);
            string key = (string)typeof(ArenaRuntime).GetProperty("CharacterSaveKey", Hidden).GetValue(runtime);
            Assert.IsTrue(key == root || key == root + "_regional_v1");
            string checkpoint = PlayerPrefs.GetString(key, "");
            Assert.IsFalse(string.IsNullOrEmpty(checkpoint));
            Assert.IsFalse((bool)typeof(ArenaRuntime).GetField("_storageFault", Hidden).GetValue(runtime));
            quit.Invoke(runtime, null);
            Assert.IsTrue(checkpoint == PlayerPrefs.GetString(key + "_backup", ""),
                "The second real write must rotate the verified smoke checkpoint into its own backup");
            Assert.IsFalse((bool)typeof(ArenaRuntime).GetField("_storageFault", Hidden).GetValue(runtime));
            foreach (var original in players)
            {
                Assert.AreEqual(original.Value != null, PlayerPrefs.HasKey(original.Key), original.Key);
                if (original.Value != null)
                    Assert.IsTrue(string.Equals(original.Value, PlayerPrefs.GetString(original.Key),
                        System.StringComparison.Ordinal), "Quit changed " + original.Key);
            }
        }

    }
}

