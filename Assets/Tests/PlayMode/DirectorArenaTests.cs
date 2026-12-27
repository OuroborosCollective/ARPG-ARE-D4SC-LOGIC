#if UNITY_EDITOR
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
    public sealed class DirectorArenaTests
    {
        private const string Entry = "Assets/Scenes/AshenEntry.unity";
        private const string Slot = "ARE_Director_Arena_v1";
        private static readonly string[] Suffixes = { "", "_backup", "_regional_v1", "_regional_v1_backup" };
        private Scene _previous;
        private float _timeScale;

        private static string[] Journey()
        {
            return new[] { "ARE_ARPG_entry_v1", "ARE_ARPG_character_ac1" }
                .SelectMany(key => Suffixes.Select(suffix => key + suffix))
                .Select(key => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null).ToArray();
        }

        [UnitySetUp]
        public IEnumerator Open()
        {
            _previous = SceneManager.GetActiveScene();
            _timeScale = Time.timeScale;
            Time.timeScale = 0f;
            yield return SceneManager.LoadSceneAsync(Entry, LoadSceneMode.Additive);
            Assert.IsTrue(SceneManager.SetActiveScene(SceneManager.GetSceneAt(SceneManager.sceneCount - 1)));
        }

        [UnityTearDown]
        public IEnumerator Close()
        {
            Time.timeScale = _timeScale;
            if (_previous.isLoaded) SceneManager.SetActiveScene(_previous);
            for (int i = SceneManager.sceneCount - 1; i >= 0; --i)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene != _previous && scene.path == Entry) yield return SceneManager.UnloadSceneAsync(scene);
            }
            foreach (string suffix in Suffixes) PlayerPrefs.DeleteKey(Slot + suffix);
            PlayerPrefs.Save();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator DirectorArenaReplaysTheCryptWithoutTouchingTheJourney()
        {
            var journey = Journey();
            foreach (string suffix in Suffixes) PlayerPrefs.SetString(Slot + suffix, "expired arena checkpoint");
            var arena = ArenaRuntime.InstallDirectorArena();
            Assert.AreEqual("ARE_ARPG_Runtime", arena.name);
            Assert.IsNull(PlayerDevice.Scripted);
            Assert.IsTrue(arena.Simulation.CombatV2);
            Assert.AreEqual(100, ArenaSimulation.TickMs);
            Assert.IsFalse(arena.Simulation.IsVillage);
            Assert.Greater(arena.Simulation.Monsters.Count, 0);
            ulong initial = arena.Simulation.ComputeWorldHash();
            for (int round = 0; round < 2; ++round)
            {
                var game = arena.Simulation;
                Assert.AreEqual(0UL, game.CurrentTick);
                Assert.AreEqual(initial, game.ComputeWorldHash());
                Assert.IsFalse(Suffixes.Any(suffix => PlayerPrefs.HasKey(Slot + suffix)));
                Assert.Throws<System.InvalidOperationException>(() => ArenaRuntime.InstallDirectorArena());

                game.SetMoveInput(10000, 0);
                game.Step();
                Assert.AreEqual(1UL, game.CurrentTick);
                Assert.AreNotEqual(initial, game.ComputeWorldHash());
                arena.SendMessage("DirectorArenaStatus", "");
                int initialHp = game.Monsters.Sum(foe => foe.Health);
                bool accepted = false;
                for (int step = 0; step < 40 && game.Monsters.Sum(foe => foe.Health) == initialHp; ++step)
                {
                    long dx = game.Monsters[0].Xmm - game.PlayerXmm;
                    long dz = game.Monsters[0].Zmm - game.PlayerZmm;
                    bool close = dx * dx + dz * dz <= 1400L * 1400L;
                    game.SetMoveInput(close ? 0 : dx, close ? 0 : dz);
                    if (close && !accepted && game.ActivateSkill(0).Activated)
                    {
                        accepted = true;
                        Debug.Log($"ARE_DIRECTOR_ARENA_HIT_REQUEST tick={game.CurrentTick} slot=0");
                    }
                    game.Step();
                }
                Assert.IsTrue(accepted);
                Assert.Less(game.Monsters.Sum(foe => foe.Health), initialHp);
                arena.SendMessage("OnApplicationPause", true);
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Slot), out _));
                Assert.IsTrue(journey.SequenceEqual(Journey()), "Journey changed after checkpoint");

                var previous = arena.gameObject.scene;
                var oldRoots = previous.GetRootGameObjects();
                Assert.IsTrue(oldRoots.Contains(arena.gameObject));
                arena.SendMessage("DirectorArenaStatus", "");
                arena.SendMessage("DirectorArenaRestart", "");
                arena.SendMessage("DirectorArenaRestart", "");
                Assert.AreSame(game, arena.Simulation);
                Assert.IsFalse(arena.enabled);
                // UnloadSceneAsync can clear isLoaded before actually destroying the old game.
                // Wait for a different runtime in the new scene before checking all old roots.
                ArenaRuntime replacement = null;
                for (int i = 0; i < 600 && replacement == null; ++i)
                {
                    yield return null;
                    var root = GameObject.Find("ARE_ARPG_Runtime");
                    if (root != null && root.scene != previous && root.scene.path == Entry)
                        replacement = root.GetComponent<ArenaRuntime>();
                }
                Assert.IsNotNull(replacement, "The new entry scene must own a runtime");
                Assert.IsFalse(previous.isLoaded);
                Assert.IsTrue(arena == null, "The old runtime must be destroyed");
                Assert.IsTrue(oldRoots.All(root => root == null), "Remaining world objects: " +
                    string.Join(", ", oldRoots.Where(root => root != null).Select(root => root.name)));
                arena = replacement;
                Assert.AreEqual(SceneManager.GetActiveScene(), arena.gameObject.scene);
                Assert.AreNotSame(game, arena.Simulation);
                Assert.AreEqual(initial, arena.Simulation.ComputeWorldHash());
                Assert.AreEqual(1, Object.FindObjectsByType<ArenaRuntime>().Length);
                Assert.IsFalse(SceneManager.GetSceneByName("DirectorArenaTransition").isLoaded);
                Assert.IsTrue(journey.SequenceEqual(Journey()), "Journey changed after replay");
            }
        }
    }
}
#endif
