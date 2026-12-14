using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// Owner decision 2026-12-14: a rest at the Glockenlaterne is always possible; the loot of the enemies that return
    /// disappears, what does not return (a boss) keeps its loot. The Core then numbers the remaining drops anew, and the
    /// runtime keeps its loot figures by that number: the figure of a vanished drop must not stay behind as the figure of
    /// the drop that took over its number.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest, Timeout(600000)]
        public IEnumerator LanternRestTakesReturningEnemiesLootAwayAndShowsTheBossLootWhereItLies()
        {
            _runtime.enabled = false;
            yield return null;
            Assert.IsTrue(Game.TryGetCheckpointLanternAnchor(out long ax, out long az));
            MoveStory(ax, az);
            typeof(ArenaRuntime).GetField("_pendingLantern", Flags).SetValue(_runtime, true);
            TickOnce(); yield return null;
            Assert.IsTrue(Game.CheckpointLanternLit, "The first use lights the lantern");

            // The boss has fallen and left his drop; an ordinary creature's drop lies beside it. (A drop without an item is
            // the plain weapon shard: 34 for a boss, 8 for an ordinary creature.)
            var boss = Game.Monsters.First(m => m.Kind >= 2);
            boss.Health = 0; boss.LootGranted = true;
            var ordinary = new LootState { Id = 1, Xmm = ax + 2500, Zmm = az + 1500, WeaponBonus = 8 };
            var bossDrop = new LootState { Id = 2, Xmm = ax - 2500, Zmm = az + 1500, WeaponBonus = 34 };
            Game.GroundLoot.Add(ordinary); Game.GroundLoot.Add(bossDrop);
            TickOnce(); yield return null;
            Assert.IsNotNull(Find("Loot_1"), "The ordinary creature's drop is shown");
            Assert.IsNotNull(Find("Loot_2"), "The boss's drop is shown");
            // A figure's own material goes with the figure; a shared asset material is not the figure's to destroy.
            var owned = (System.Collections.Generic.Dictionary<int, Material>)typeof(ArenaRuntime).GetField("_lootMaterials", Flags).GetValue(_runtime);
            var before = owned.Values.ToArray();
            Assert.AreEqual(2, before.Length, "Both loot figures carry a material of their own");
            Assert.IsTrue(before.All(m => m != null) && owned.ContainsKey(1) && owned.ContainsKey(2), "They are kept by the drops' numbers");

            typeof(ArenaRuntime).GetField("_pendingLantern", Flags).SetValue(_runtime, true);
            TickOnce(); yield return null; yield return null;
            Assert.AreEqual(1, Game.GroundLoot.Count, "The rest takes the returning enemies' loot off the ground");
            Assert.AreSame(bossDrop, Game.GroundLoot[0], "The boss's drop stays");
            Assert.IsFalse((bool)typeof(ArenaRuntime).GetField("_storageFault", Flags).GetValue(_runtime), "The checkpoint after the rest reads back");

            var shown = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.StartsWith("Loot_")).ToArray();
            Assert.AreEqual(1, shown.Length, "Exactly the remaining drop is shown: " + string.Join(", ", shown.Select(t => t.name + "@" + t.position.x.ToString("F1") + "/" + t.position.z.ToString("F1"))));
            Assert.AreEqual("Loot_" + bossDrop.Id, shown[0].name, "It carries the drop's current number");
            Assert.AreEqual(bossDrop.Xmm * .001f, shown[0].position.x, .05f, "It stands where the boss's drop lies, not where the vanished drop lay (x)");
            Assert.AreEqual(bossDrop.Zmm * .001f, shown[0].position.z, .05f, "It stands where the boss's drop lies, not where the vanished drop lay (z)");
            Assert.IsTrue(before.All(m => m == null), "The materials made for the old figures are released with them");
            Assert.IsTrue(owned.Keys.All(id => Game.GroundLoot.Any(l => l.Id == id)), "Only figures of drops on the ground keep a material");
        }
    }
}
