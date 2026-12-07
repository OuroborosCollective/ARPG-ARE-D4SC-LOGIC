using System;
using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.TestFixtures;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// Uses the existing isolated AshenEntry scene, four backed-up save keys, actual ArenaRuntime.Awake loader,
    /// checkpoint writer and scene unload/reload. This does not claim bootstrap coverage of an authored .unity
    /// asset. Core fixtures are recorded from three unchanged historical writers, never manufactured here.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest, Timeout(180000)]
        public IEnumerator OriginalLegacyWoodlandOneSurvivesActualSceneReload()
        { yield return VerifyCollisionOriginalReload("legacy-forest"); }

        [UnityTest, Timeout(180000)]
        public IEnumerator OriginalMainWoodlandThreeSurvivesActualSceneReload()
        { yield return VerifyCollisionOriginalReload("main-forest"); }

        [UnityTest, Timeout(180000)]
        public IEnumerator OriginalPrWoodlandThreeSurvivesActualSceneReload()
        { yield return VerifyCollisionOriginalReload("pr-forest"); }

        [UnityTest, Timeout(180000)]
        public IEnumerator OriginalLegacyWoodlandTwoKeepsItsPendingFieldPauldron()
        { yield return VerifyCollisionPendingPauldron("legacy-pending"); }

        [UnityTest, Timeout(180000)]
        public IEnumerator OriginalMainWoodlandFourKeepsItsPendingFieldPauldron()
        { yield return VerifyCollisionPendingPauldron("main-pending"); }

        [UnityTest, Timeout(180000)]
        public IEnumerator OriginalPrWoodlandFourKeepsItsPendingFieldPauldron()
        { yield return VerifyCollisionPendingPauldron("pr-pending"); }

        [UnityTest, Timeout(180000)]
        public IEnumerator HistoricalLegacyWoodlandDeathAndRestartPreserveBothAxes()
        { yield return VerifyCollisionDeathAndRestart("legacy-forest"); }

        [UnityTest, Timeout(180000)]
        public IEnumerator HistoricalMainWoodlandDeathAndRestartPreserveBothAxes()
        { yield return VerifyCollisionDeathAndRestart("main-forest"); }

        [UnityTest, Timeout(180000)]
        public IEnumerator HistoricalPrWoodlandDeathAndRestartPreserveBothAxes()
        { yield return VerifyCollisionDeathAndRestart("pr-forest"); }

        [UnityTest, Timeout(180000)]
        public IEnumerator HistoricalAppendedKnightPauldronSurvivesActualSeedAndLayoutChange()
        {
            yield return LoadCollisionOriginal("pr-forest");
            var knight = Game.Monsters.First(m => m.Id >= 216 && m.Kind == 1);
            int sourceId = knight.Id;
            ulong originalSeed = Game.Progression.Woodland.Seed;
            var originalRun = Game.Progression.Woodland.Run;
            // Arrange only a low-health target from the restored original 24-member roster.
            knight.Health = 1; knight.Xmm = Game.PlayerXmm + 700; knight.Zmm = Game.PlayerZmm;
            Assert.IsTrue(Game.ActivateSkill(0).Activated);
            for (int tick = 0; tick < 24 && !knight.IsDead; tick++) Game.Step();
            Assert.IsTrue(knight.IsDead);
            var pending = Game.GroundLoot.Single(l => l.HasFieldPauldron);
            Assert.AreEqual(sourceId, pending.Id);
            ulong receipt = pending.Item.StableHash;
            var ordinal = pending.Item.KillOrdinal;
            AssertCollisionFamily(1, 24, "4");
            string checkpoint = CollisionSaveCheckpoint();
            yield return ReloadEntryCheckpoint();
            Assert.AreEqual(checkpoint, Game.Progression.SaveString());
            Assert.AreEqual(receipt, Game.GroundLoot.Single(l => l.HasFieldPauldron).Item.StableHash);
            Assert.IsTrue(Game.TryCollectLoot(), "Pick up the extra knight's actual award.");
            Assert.IsTrue(Game.TrySetFieldPauldronEquipped(true));
            Assert.AreEqual(ordinal, Game.Progression.Equipment.FieldPauldronOrdinal);
            Assert.AreEqual(1, Game.GroundSupplies.Count, "The same real kill also produced its supply bag.");
            Assert.IsTrue(Game.TryCollectLoot(), "Collect the real supply bag before the passage can open.");
            Assert.IsFalse(Game.LootOnGround);
            checkpoint = CollisionSaveCheckpoint();
            yield return ReloadEntryCheckpoint();
            Assert.AreEqual(checkpoint, Game.Progression.SaveString());
            Assert.IsTrue(Game.Progression.Equipment.FieldPauldronEquipped);
            WoodlandWalk(0, -48000);
            TravelStory();
            Assert.AreEqual(4, Game.Progression.EntryAct);
            Assert.IsTrue(Game.Progression.Woodland.NeedsNewRun);
            yield return ReloadEntryCheckpoint();
            MoveStory(ArenaSimulation.MillForestXmm, ArenaSimulation.MillForestZmm);
            TravelStory();
            AssertCollisionFamily(2, 24, "5");
            Assert.AreEqual(originalRun + 1, Game.Progression.Woodland.Run);
            Assert.AreEqual(new DeterministicRng(originalSeed).Next64(), Game.Progression.Woodland.Seed);
            checkpoint = CollisionSaveCheckpoint();
            yield return ReloadEntryCheckpoint();
            Assert.AreEqual(checkpoint, Game.Progression.SaveString());
            AssertCollisionFamily(2, 24, "5");
            Assert.AreEqual(ordinal, Game.Progression.Equipment.FieldPauldronOrdinal);
            Assert.IsTrue(Game.Progression.Equipment.FieldPauldronEquipped);
            Assert.AreEqual(1, Game.Progression.Items.Count(i => i.StableHash == receipt),
                "The actual earlier 24-member source stays valid after both seed and layout changed.");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator NewCombinedWoodlandRunUsesFiveAcrossReloadAndActualReentry()
        {
            // Existing production fixture: accept the transport lead and take the real mill/forest passage.
            InstallWoodlandFixture();
            // The Core fixture precedes Awake's Forge/combat/equipment/jewelry initialization.
            // Cross that real one-time boundary before testing subsequent byte-exact checkpoints.
            string initialWoodland = CollisionToken(CollisionSaveCheckpoint());
            yield return ReloadEntryCheckpoint();
            Assert.AreEqual(initialWoodland, CollisionToken(Game.Progression.SaveString()),
                "Initial native adapter setup preserves the entire newly generated woodland token.");
            AssertCollisionFamily(2, 24, "5");
            ulong seed = Game.Progression.Woodland.Seed;
            var run = Game.Progression.Woodland.Run;
            string checkpoint = CollisionSaveCheckpoint();
            yield return ReloadEntryCheckpoint();
            Assert.AreEqual(checkpoint, Game.Progression.SaveString(), "Cold load keeps the adapter-written checkpoint.");
            AssertCollisionFamily(2, 24, "5");

            WoodlandWalk(0, -48000);
            TravelStory();
            Assert.AreEqual(4, Game.Progression.EntryAct);
            Assert.IsTrue(Game.Progression.Woodland.NeedsNewRun);
            Assert.AreEqual(seed, Game.Progression.Woodland.Seed, "Leaving marks a new run; it does not generate it.");
            yield return ReloadEntryCheckpoint();
            Assert.IsTrue(Game.Progression.Woodland.NeedsNewRun);
            MoveStory(ArenaSimulation.MillForestXmm, ArenaSimulation.MillForestZmm);
            TravelStory();
            AssertCollisionFamily(2, 24, "5");
            Assert.AreEqual(run + 1, Game.Progression.Woodland.Run);
            Assert.AreEqual(new DeterministicRng(seed).Next64(), Game.Progression.Woodland.Seed);
            Assert.IsFalse(Game.Progression.Woodland.NeedsNewRun);
            Assert.IsTrue(Game.Monsters.All(m => !m.IsDead));
            Assert.IsEmpty(Game.GroundLoot);
            checkpoint = CollisionSaveCheckpoint();
            yield return ReloadEntryCheckpoint();
            Assert.AreEqual(checkpoint, Game.Progression.SaveString());
            Assert.AreEqual(run + 1, Game.Progression.Woodland.Run, "Loading cannot advance the run a second time.");
            AssertCollisionFamily(2, 24, "5");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator NewCombinedWoodlandPendingPauldronUsesSixAndReloads()
        {
            InstallWoodlandFixture();
            // The Core fixture precedes Awake's Forge/combat/equipment/jewelry initialization.
            // Cross that real one-time boundary before testing subsequent byte-exact checkpoints.
            string initialWoodland = CollisionToken(CollisionSaveCheckpoint());
            yield return ReloadEntryCheckpoint();
            Assert.AreEqual(initialWoodland, CollisionToken(Game.Progression.SaveString()),
                "Initial native adapter setup preserves the entire newly generated woodland token.");
            AssertCollisionFamily(2, 24, "5");
            Game.Progression.Equipment.Enable(Game.Progression);
            var knight = Game.Monsters.First(m => m.Kind == 1);
            // Explicit low-health combat fixture. The shipped attack, kill, receipt and award code do the act.
            knight.Health = 1; knight.Xmm = Game.PlayerXmm + 700; knight.Zmm = Game.PlayerZmm;
            Assert.IsTrue(Game.ActivateSkill(0).Activated);
            for (int tick = 0; tick < 24 && !knight.IsDead; tick++) Game.Step();
            Assert.IsTrue(knight.IsDead, "The actual strike kills the arranged knight.");
            var pending = Game.GroundLoot.Single(l => l.HasFieldPauldron);
            Assert.AreEqual(knight.Id, pending.Id);
            ulong receipt = pending.Item.StableHash;
            AssertCollisionFamily(2, 24, "6");
            string checkpoint = CollisionSaveCheckpoint();
            yield return ReloadEntryCheckpoint();
            Assert.AreEqual(checkpoint, Game.Progression.SaveString());
            AssertCollisionFamily(2, 24, "6");
            Assert.AreEqual(receipt, Game.GroundLoot.Single(l => l.HasFieldPauldron).Item.StableHash);
            Assert.IsFalse(Game.Progression.Equipment.FieldPauldronOwned);
            Assert.IsTrue(Game.TryCollectLoot(), "The surviving pending item is collected through gameplay.");
            Assert.IsTrue(Game.Progression.Equipment.FieldPauldronOwned);
            AssertCollisionFamily(2, 24, "5");
            checkpoint = CollisionSaveCheckpoint();
            yield return ReloadEntryCheckpoint();
            Assert.AreEqual(checkpoint, Game.Progression.SaveString());
            Assert.IsTrue(Game.Progression.Equipment.FieldPauldronOwned);
            Assert.AreEqual(1, Game.Progression.Items.Count(i => i.StableHash == receipt));
            Assert.IsFalse(Game.GroundLoot.Any(l => l.HasFieldPauldron), "Reload cannot award the same shoulder twice.");
        }

        private static WoodlandCollisionOriginal CollisionOriginal(string id) =>
            WoodlandCollisionOriginals.All.Single(f => f.Id == id);

        private static string CollisionToken(string save) => WoodlandCollisionFixtureContract.WoodlandToken(save);

        private IEnumerator LoadCollisionOriginal(string id)
        {
            var original = CollisionOriginal(id);
            Assert.AreEqual(original.SaveSha256, WoodlandCollisionFixtureContract.Sha256(original.Save), id + " frozen bytes");
            Assert.AreEqual(original.Token, CollisionToken(original.Save), id + " original nested token");
            _runtime.enabled = false;
            // Only the four keys already backed up by this fixture are touched. No fallback save can hide failure.
            foreach (string key in _keys) PlayerPrefs.DeleteKey(key);
            PlayerPrefs.SetString(_keys[0], original.Save);
            PlayerPrefs.Save();
            yield return ReloadEntryCheckpoint();
            Assert.IsTrue(Game.InForest, id + ": the production loader must restore the historical woodland, not lock or reset the character.");
            AssertCollisionFamily(original.LayoutRevision, original.MonsterCount, original.Token.Split(';')[0]);
            Assert.AreEqual(original.Token, CollisionToken(Game.Progression.SaveString()), id + " original woodland bytes");
            Assert.AreEqual(original.LayoutSignature, WoodlandCollisionFixtureContract.Signature(Game.Progression.Woodland.Layout),
                id + " historical floor, sight, heights, chests and spawn identities");
            Assert.IsNotNull(Find("Wanderer"));
            Assert.AreEqual(_scene, _runtime.gameObject.scene);
            Assert.AreEqual(1, _scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ArenaRuntime>(true)).Count(),
                "The fixture owns exactly one live adapter after scene replacement.");
        }

        private void AssertCollisionFamily(int revision, int count, string head)
        {
            Assert.IsTrue(Game.InForest);
            Assert.AreEqual(revision, Game.Progression.Woodland.LayoutRevision);
            Assert.AreEqual(revision, Game.Progression.Woodland.Layout.Revision);
            Assert.AreEqual(revision == 2, Game.Progression.Woodland.Layout.HasRidgeTrail);
            Assert.AreEqual(count, Game.Monsters.Count);
            Assert.AreEqual(count, Game.Progression.Woodland.Layout.MonsterCount);
            CollectionAssert.AreEqual(Enumerable.Range(200, count), Game.Monsters.Select(m => m.Id));
            Assert.AreEqual(head, CollisionToken(Game.Progression.SaveString()).Split(';')[0]);
        }

        private string CollisionSaveCheckpoint()
        {
            // Same shipped lifecycle/save adapter already exercised by ColdCombatSaveKeepsWoundsAndDeadEnemiesWithIdleHands.
            var pause = typeof(ArenaRuntime).GetMethod("OnApplicationPause", Flags);
            pause.Invoke(_runtime, new object[] { true });
            pause.Invoke(_runtime, new object[] { false });
            string saved = PlayerPrefs.GetString(_keys[0]);
            Assert.IsTrue(CharacterProgression.TryLoad(saved, NativeJourneyMaps, out var verified), "Actual persisted save validates.");
            Assert.AreEqual(Game.Progression.SaveString(), saved, "The real adapter wrote this state, including its woodland token.");
            Assert.AreEqual(saved, verified.SaveString());
            return saved;
        }

        private IEnumerator VerifyCollisionOriginalReload(string id)
        {
            yield return LoadCollisionOriginal(id);
            ulong seed = Game.Progression.Woodland.Seed;
            var run = Game.Progression.Woodland.Run;
            var previousRuntime = _runtime;
            string checkpoint = CollisionSaveCheckpoint();
            yield return ReloadEntryCheckpoint();
            Assert.IsTrue(previousRuntime == null, "The old scene's adapter really was destroyed.");
            Assert.AreEqual(checkpoint, Game.Progression.SaveString());
            var original = CollisionOriginal(id);
            AssertCollisionFamily(original.LayoutRevision, original.MonsterCount, original.Token.Split(';')[0]);
            Assert.AreEqual(seed, Game.Progression.Woodland.Seed);
            Assert.AreEqual(run, Game.Progression.Woodland.Run);
            Assert.AreEqual(original.Token, CollisionToken(Game.Progression.SaveString()));
        }

        private IEnumerator VerifyCollisionPendingPauldron(string id)
        {
            yield return LoadCollisionOriginal(id);
            var original = CollisionOriginal(id);
            var pending = Game.GroundLoot.Single(l => l.HasFieldPauldron);
            ulong receipt = pending.Item.StableHash;
            var ordinal = pending.Item.KillOrdinal;
            Assert.IsTrue(Game.Monsters.Single(m => m.Id == pending.Id).IsDead);
            Assert.IsFalse(Game.Progression.Equipment.FieldPauldronOwned);
            string checkpoint = CollisionSaveCheckpoint();
            yield return ReloadEntryCheckpoint();
            Assert.AreEqual(checkpoint, Game.Progression.SaveString());
            Assert.AreEqual(receipt, Game.GroundLoot.Single(l => l.HasFieldPauldron).Item.StableHash);
            pending = Game.GroundLoot.Single(l => l.HasFieldPauldron);
            WoodlandWalk(pending.Xmm, pending.Zmm);
            if (Game.GroundLoot.Any(l => l.HasFieldPauldron)) Assert.IsTrue(Game.TryCollectLoot());
            Assert.IsTrue(Game.Progression.Equipment.FieldPauldronOwned);
            Assert.AreEqual(ordinal, Game.Progression.Equipment.FieldPauldronOrdinal);
            Assert.IsTrue(Game.TrySetFieldPauldronEquipped(true));
            checkpoint = CollisionSaveCheckpoint();
            yield return ReloadEntryCheckpoint();
            Assert.AreEqual(checkpoint, Game.Progression.SaveString());
            AssertCollisionFamily(original.LayoutRevision, original.MonsterCount, original.Token.StartsWith("2;", StringComparison.Ordinal) ? "1" : "3");
            Assert.IsTrue(Game.Progression.Equipment.FieldPauldronEquipped);
            Assert.AreEqual(ordinal, Game.Progression.Equipment.FieldPauldronOrdinal);
            Assert.AreEqual(1, Game.Progression.Items.Count(i => i.StableHash == receipt));
            Assert.IsFalse(Game.GroundLoot.Any(l => l.HasFieldPauldron));
        }

        private IEnumerator VerifyCollisionDeathAndRestart(string id)
        {
            yield return LoadCollisionOriginal(id);
            var original = CollisionOriginal(id);
            ulong seed = Game.Progression.Woodland.Seed;
            var run = Game.Progression.Woodland.Run;
            // Arrange only a living enemy's starting position. Real attack/impact ticks cause the player's death.
            var attacker = Game.Monsters.First(m => !m.IsDead);
            attacker.Xmm = Game.PlayerXmm + 700; attacker.Zmm = Game.PlayerZmm;
            Game.SetMoveInput(0, 0);
            for (int tick = 0; tick < 1600 && !Game.GameOver; tick++)
            {
                Game.Step();
                if (tick % 40 == 39) yield return null;
            }
            Assert.IsTrue(Game.GameOver, "A real surviving woodland enemy must kill the idle character within the bounded tick budget.");
            string deathSave = CollisionSaveCheckpoint();
            string[] death = CollisionToken(deathSave).Split(';');
            yield return ReloadEntryCheckpoint();
            Assert.IsTrue(Game.GameOver, "Cold loading a death checkpoint keeps death until the actual restart action.");
            Assert.AreEqual(deathSave, Game.Progression.SaveString());
            typeof(ArenaRuntime).GetMethod("Restart", Flags).Invoke(_runtime, null);
            Assert.IsFalse(Game.GameOver);
            AssertCollisionFamily(original.LayoutRevision, original.MonsterCount, death[0]);
            Assert.AreEqual(seed, Game.Progression.Woodland.Seed);
            Assert.AreEqual(run, Game.Progression.Woodland.Run);
            Assert.AreEqual(0, Game.PlayerXmm);
            Assert.AreEqual(-45000, Game.PlayerZmm);
            string[] restarted = CollisionToken(Game.Progression.SaveString()).Split(';');
            Assert.AreEqual(death[13], restarted[13], "Respawn keeps every monster's position, health, cooldown and loot flag.");
            Assert.AreEqual(death[14], restarted[14], "Respawn keeps pending loot.");
            Assert.AreEqual(death[15], restarted[15], "Respawn keeps opened chests.");
            CollectionAssert.AreEqual(death[12].Split(',').Skip(9), restarted[12].Split(',').Skip(9), "Respawn keeps the run RNG.");
            string checkpoint = CollisionSaveCheckpoint();
            yield return ReloadEntryCheckpoint();
            Assert.IsFalse(Game.GameOver);
            Assert.AreEqual(checkpoint, Game.Progression.SaveString());
            AssertCollisionFamily(original.LayoutRevision, original.MonsterCount, death[0]);
        }
    }
}
