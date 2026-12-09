using System.Collections;
using System.Linq;
using System.Reflection;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        const BindingFlags AnyMember = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        static void SetMember(object owner, string name, object value)
        {
            var property = owner.GetType().GetProperty(name, AnyMember);
            if (property != null) { property.SetValue(owner, value); return; }
            owner.GetType().GetField(name, AnyMember).SetValue(owner, value);
        }

        static object CallMember(object owner, string name, params object[] arguments)
        {
            return owner.GetType().GetMethod(name, AnyMember).Invoke(owner, arguments);
        }

        void PlaceHero(long x, long z)
        {
            foreach (var name in new[] { "PlayerXmm", "PrevPlayerXmm" }) SetMember(Game, name, x);
            foreach (var name in new[] { "PlayerZmm", "PrevPlayerZmm" }) SetMember(Game, name, z);
        }

        /// <summary>
        /// The bonus floor of the crypt below the mill (#188, owner decision 2026-12-05): a run that drew the 12 % opens a
        /// fourth floor after the Rattler. Natively: the descent is shown, floor IV is drawn from its own seed map with the
        /// Ember Warden and his pedestal, the inscription ends with the confirmed line, floor IV saves and loads, and the way
        /// back leads up to floor III without a new Rattler. The run is set up like the Core's BonusFloorTests.Third(true):
        /// floors I–III cleared and the Rattler beaten, which their own tests walk through.
        /// </summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator BonusFloorFourShowsTheEmberWardenHisPedestalAndTheWayBack()
        {
            InstallDungeonFixture(); MoveStory(0, 18000);
            yield return StoryAction(HungerAction.OpenDungeonSeal);
            MoveStory(0, 24000); TravelStory(); yield return null;
            Assert.IsTrue(Game.InDungeon);

            var p = Game.Progression;
            for (int guard = 0; !p.Dungeon.BonusFloor && guard < 64; guard++) CallMember(p.Dungeon, "NextRun");
            Assert.IsTrue(p.Dungeon.BonusFloor, "Within 64 runs the 12 % draw a bonus floor");
            SetMember(p.Dungeon, "Depth", 3); SetMember(p.Dungeon, "UnlockedDepth", 3);
            foreach (int depth in new[] { 1, 2, 3 })
                foreach (var monster in p.Dungeon.Floor(depth).Monsters) { monster.Health = 0; monster.LootGranted = true; }
            CallMember(p.Dungeon.Floor(3), "RefreshGate");
            SetMember(p.Investigation, "TraceFound", true); SetMember(p.Rattler, "Active", true); CallMember(p.Rattler, "RestartDungeonRun");
            p.Rattler.Creature.Health = 0; p.Rattler.Creature.LootGranted = true; SetMember(p.Rattler, "BrandExamined", true);
            CallMember(p, "TravelHunger", 7, false);
            typeof(ArenaRuntime).GetMethod("InstallNewRun", Flags).Invoke(_runtime, new object[] { new ArenaSimulation(123, p, 1, LootCatalog.Version1), "Bonus floor fixture" });
            yield return null;
            Assert.AreEqual(3, Game.Progression.Dungeon.Depth);
            Assert.IsTrue(Game.DungeonForwardOpen, "After the Rattler a bonus run opens a further descent");
            DungeonProject();
            Assert.IsNotNull(Find("ARE_World_Passage"), "The descent to floor IV is shown");

            PlaceHero(0, 24000); TravelStory(); yield return null;
            Assert.IsTrue(Game.InBonusFloor, "The descent leads to floor IV");
            Assert.AreEqual(4, Game.Progression.Dungeon.Depth);
            var map = Game.Progression.Dungeon.Current.Layout;
            Assert.IsTrue(map.HasPedestal);
            int floors = 0;
            for (int z = -6; z <= 6; z++)
                for (int x = -6; x <= 6; x++)
                {
                    var tile = Find("Dungeon_Floor_" + x + "_" + z);
                    Assert.AreEqual(map.IsFloor(x, z), tile != null, "Floor IV is drawn from its own seed map");
                    if (tile != null) floors++;
                }
            Assert.Greater(floors, 40);
            var warden = Game.Monsters.Single(m => m.Kind == 3);
            Assert.IsFalse(warden.IsDead, "The Ember Warden waits on floor IV");
            Assert.IsFalse(Game.Monsters.Contains(Game.Progression.Rattler.Creature), "The beaten Rattler stays on floor III");
            StringAssert.Contains("Glutwaechter", Game.DungeonObjective);
            Assert.IsNotNull(Find("Dungeon_Ember_Pedestal"), "His pedestal stands in the north hall");
            Assert.IsNotNull(Find("Dungeon_Ember_Pedestal_Socket"), "with its eight-edged socket");

            // The pedestal stands in the north hall behind the gate: the hero first touches the floor's key, which opens it.
            // The save rightly refuses a hero standing in the hall while its gate is shut (#223).
            var hall = Game.Progression.Dungeon.Current;
            Assert.IsTrue(hall.Layout.BehindClosedGate(CryptDungeonLayout.PedestalXmm, CryptDungeonLayout.PedestalZmm - 1500), "The pedestal waits behind the shut gate");
            PlaceHero(hall.Layout.KeyXmm, hall.Layout.KeyZmm); TickOnce();
            Assert.IsTrue(hall.KeyTaken, "Floor IV has its own key");
            Assert.IsFalse(hall.Layout.BehindClosedGate(CryptDungeonLayout.PedestalXmm, CryptDungeonLayout.PedestalZmm - 1500), "The key opens the north hall");
            // The warden fight itself is the Core's (pulse, health 2.800). The hero steps to the pedestal and reads it at once;
            // setting the warden's health by hand would leave a state the save rightly refuses.
            PlaceHero(CryptDungeonLayout.PedestalXmm, CryptDungeonLayout.PedestalZmm - 1500);
            var offered = (HungerAction[])typeof(ArenaRuntime).GetMethod("HungerActions", Flags).Invoke(_runtime, null);
            CollectionAssert.Contains(offered, HungerAction.InspectEmberPedestal, "Close to the pedestal its inscription can be read");
            yield return StoryAction(HungerAction.InspectEmberPedestal);
            StringAssert.Contains("Denn einst waren es vier.", (string)typeof(ArenaRuntime).GetField("_message", Flags).GetValue(_runtime));
            Assert.IsTrue(Game.Progression.Dungeon.Current.PedestalSeen, "Reading is remembered for the run");
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), out var below), "Floor IV saves");
            Assert.AreEqual(4, below.Dungeon.Depth);
            Assert.IsTrue(below.Dungeon.Current.PedestalSeen);

            PlaceHero(0, -24000); TravelStory(); yield return null;
            Assert.AreEqual(3, Game.Progression.Dungeon.Depth, "The way back leads up to floor III");
            Assert.AreEqual(7, Game.Progression.EntryAct);
            Assert.IsTrue(Game.Progression.Rattler.Creature.IsDead, "and no new Rattler waits there");
            Assert.IsTrue(Game.Monsters.All(m => m.IsDead), "Floor III stays cleared");
        }
    }
}
