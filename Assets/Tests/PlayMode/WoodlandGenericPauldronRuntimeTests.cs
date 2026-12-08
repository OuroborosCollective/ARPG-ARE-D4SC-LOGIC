using System.Collections;
using System.Linq;
using AreArpg.TestFixtures;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest, Timeout(180000)]
        public IEnumerator LegacySixteenWoodlandRejectsForgedGenericPauldronAtActualReload()
        { yield return VerifyGenericPauldronAtActualReload("legacy-forest"); }

        [UnityTest, Timeout(180000)]
        public IEnumerator RidgeSixteenWoodlandRejectsForgedGenericPauldronAtActualReload()
        { yield return VerifyGenericPauldronAtActualReload("main-forest"); }

        private IEnumerator VerifyGenericPauldronAtActualReload(string originalId)
        {
            foreach (int revision in new[] { 1, 2 })
            foreach (bool foreign in new[] { false, true })
            {
                // ID 216 is an actual appended knight for this golden seed. Core covers all eight absent IDs;
                // native coverage keeps four paired reloads per family within the unchanged 180-second budget.
                var fixture = WoodlandGenericPauldronFixture.Create(originalId, revision, foreign, 216);
                Assert.IsTrue(fixture.ExpandedSourceIsKnight, fixture.Id + ": nonvacuous appended-knight control");
                WriteGenericPauldronSlot(fixture.InventorySave);
                var previous = _runtime;
                yield return ReloadEntryCheckpoint();
                Assert.IsTrue(previous == null, fixture.Id + ": the old adapter was really destroyed");
                Assert.IsFalse(GenericPauldronStorageFault(), fixture.Id + ": ordinary inventory loads through actual Awake");
                Assert.IsTrue(Game.InForest);
                Assert.AreEqual(fixture.LayoutRevision, Game.Progression.Woodland.LayoutRevision);
                Assert.AreEqual(16, Game.Monsters.Count);
                Assert.IsFalse(Game.Progression.Woodland.Expanded);
                Assert.AreEqual(1, Game.Progression.Items.Count(i => i.StableHash == fixture.ReceiptHash));
                Assert.IsFalse(Game.Progression.Equipment.FieldPauldronOwned);
                Assert.AreEqual(fixture.OriginalWoodlandToken, WoodlandCollisionFixtureContract.WoodlandToken(Game.Progression.SaveString()));

                WriteGenericPauldronSlot(fixture.ForgedOwnedSave);
                previous = _runtime;
                LogAssert.Expect(LogType.Error, "ARPG character save could not be validated; refusing to overwrite character progress.");
                // No direct negative Core TryLoad precedes this: the real scene replacement must reach Awake.
                yield return ReloadEntryCheckpoint();
                Assert.IsTrue(previous == null, fixture.Id + ": the positive-control adapter was destroyed");
                Assert.IsTrue(GenericPauldronStorageFault(), fixture.Id + ": a generic receipt cannot claim a nonexistent sixteen-family award");
                Assert.IsFalse(Game.Progression.Equipment.FieldPauldronOwned,
                    fixture.Id + ": the locked fallback simulation must not own the forged shoulder");
                AssertGenericPauldronSlotPreserved(fixture);
                var pause = typeof(ArenaRuntime).GetMethod("OnApplicationPause", Flags);
                pause.Invoke(_runtime, new object[] { true });
                pause.Invoke(_runtime, new object[] { false });
                Assert.IsTrue(GenericPauldronStorageFault());
                AssertGenericPauldronSlotPreserved(fixture);
            }
        }

        private void WriteGenericPauldronSlot(string save)
        {
            _runtime.enabled = false;
            // These are exactly the four keys backed up and restored by the existing fixture. In particular,
            // no valid backup may hide acceptance of the forged primary behind legitimate recovery behavior.
            foreach (string key in _keys) PlayerPrefs.DeleteKey(key);
            PlayerPrefs.SetString(_keys[0], save);
            PlayerPrefs.Save();
        }

        private bool GenericPauldronStorageFault() => (bool)typeof(ArenaRuntime).GetField("_storageFault", Flags).GetValue(_runtime);

        private void AssertGenericPauldronSlotPreserved(WoodlandGenericPauldronCase fixture)
        {
            Assert.IsTrue(PlayerPrefs.HasKey(_keys[0]));
            Assert.AreEqual(fixture.ForgedOwnedSave, PlayerPrefs.GetString(_keys[0]), fixture.Id + ": invalid primary bytes are preserved");
            for (int i = 1; i < _keys.Length; i++)
                Assert.IsFalse(PlayerPrefs.HasKey(_keys[i]), fixture.Id + ": no backup or regional slot is created");
        }
    }
}
