using System.Collections;
using System.Linq;
using AreArpg.TestFixtures;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// AC-004: the historical family includes all saved monster rows, including eight actual old-Core deaths.
    /// Uses the existing isolated generated AshenEntry scene and its backed-up PlayerPrefs keys.
    /// Authored-scene bootstrap, live input and performance are outside this regression's scope.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest, Timeout(180000)]
        public IEnumerator OriginalPrWoodlandWithEightDeadSurvivesActualSceneReload()
        {
            var original = WoodlandEightDeadOriginal.Value;
            Assert.AreEqual(original.SaveSha256, WoodlandCollisionFixtureContract.Sha256(original.Save),
                "The additional fixture keeps the exact bytes exported by the unchanged historical PR writer.");
            Assert.AreEqual(original.Token, CollisionToken(original.Save));
            Assert.AreEqual(8, WoodlandEightDeadOriginal.DeadMonsterIds.Length);
            AssertEightDeadSerializedRoster(original.Token);

            _runtime.enabled = false;
            var beforeFirstLoad = _runtime;
            // Setup/Restore owns exactly these four keys; remove backups before the production loader runs.
            foreach (string key in _keys) PlayerPrefs.DeleteKey(key);
            PlayerPrefs.SetString(_keys[0], original.Save);
            PlayerPrefs.Save();

            // No current Core TryLoad precedes this actual scene replacement and ArenaRuntime.Awake.
            yield return ReloadEntryCheckpoint();
            Assert.IsTrue(beforeFirstLoad == null, "The original scene's adapter was actually destroyed.");
            AssertEightDeadOriginalRestored(original);

            // Awake may perform the existing one-time Combat-v2 envelope migration. The old woodland
            // token stays exact; the full bytes that must survive the second load are the real adapter's save.
            string checkpoint = CollisionSaveCheckpoint();
            Assert.AreEqual(original.Token, CollisionToken(checkpoint));
            var beforeSecondLoad = _runtime;
            yield return ReloadEntryCheckpoint();
            Assert.IsTrue(beforeSecondLoad == null, "The checkpoint scene's adapter was actually destroyed.");
            Assert.AreEqual(checkpoint, Game.Progression.SaveString(),
                "The cold second load preserves the full checkpoint written by the actual pause/save adapter.");
            Assert.AreEqual(checkpoint, PlayerPrefs.GetString(_keys[0]),
                "The second Awake keeps the actual persisted checkpoint bytes.");
            AssertEightDeadOriginalRestored(original);
        }

        private void AssertEightDeadOriginalRestored(WoodlandCollisionOriginal original)
        {
            Assert.IsTrue(Game.InForest,
                "Actual Awake must restore the historical 24-row woodland with eight dead and sixteen living monsters.");
            Assert.IsFalse((bool)typeof(ArenaRuntime).GetField("_storageFault", Flags).GetValue(_runtime),
                "The complete historical roster must pass the production save boundary.");
            AssertCollisionFamily(original.LayoutRevision, original.MonsterCount, "3");
            Assert.AreEqual(24, Game.Progression.Woodland.Monsters.Length,
                "Dead rows remain members of the saved twenty-four-monster family.");
            Assert.AreEqual(8, Game.Monsters.Count(m => m.IsDead));
            Assert.AreEqual(16, Game.Monsters.Count(m => !m.IsDead));
            Assert.AreEqual(8, Game.Progression.Woodland.Monsters.Count(m => m.IsDead));
            Assert.AreEqual(16, Game.Progression.Woodland.Monsters.Count(m => !m.IsDead));
            CollectionAssert.AreEqual(WoodlandEightDeadOriginal.DeadMonsterIds,
                Game.Monsters.Where(m => m.IsDead).Select(m => m.Id),
                "The same eight historical deaths survive; loading does not replace them with a different roster.");
            Assert.IsTrue(Game.Monsters.Where(m => m.IsDead).All(m => m.Kind == 0 && m.LootGranted));

            string token = CollisionToken(Game.Progression.SaveString());
            Assert.AreEqual(original.Token, token,
                "Header, run, seed, tick, RNG, all monster rows and pending loot keep their historical bytes.");
            AssertEightDeadSerializedRoster(token);
            Assert.AreEqual(original.LayoutSignature,
                WoodlandCollisionFixtureContract.Signature(Game.Progression.Woodland.Layout),
                "Floor, sight, heights, chests and all generated spawn identities retain the original L1/24 layout.");
            Assert.IsNotNull(Find("Wanderer"));
            Assert.AreEqual(_scene, _runtime.gameObject.scene);
            Assert.AreEqual(1,
                _scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ArenaRuntime>(true)).Count(),
                "Scene replacement leaves exactly one live adapter in the fixture scene.");
        }

        private static void AssertEightDeadSerializedRoster(string token)
        {
            string[] fields = token.Split(';');
            Assert.AreEqual(16, fields.Length);
            Assert.AreEqual("3", fields[0]);
            string[] rows = fields[13].Split('/');
            Assert.AreEqual(24, rows.Length, "Family selection counts every serialized row, including deaths.");
            Assert.AreEqual(8, rows.Count(row => row.Split(',')[2] == "0"));
            Assert.AreEqual(16, rows.Count(row => row.Split(',')[2] != "0"));
        }
    }
}
