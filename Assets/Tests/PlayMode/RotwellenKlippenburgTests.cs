using System;
using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>Rotwellen-Fjord und Klippenburg in der echten Runtime: gebackene Karte, Räume, Lichtbudget, Höhe, Speichern.</summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        private void FjordMove(int x, int z)
        {
            for (int tick = 0; tick < 320; tick++)
            {
                long dx = x * 1000L - Game.PlayerXmm, dz = z * 1000L - Game.PlayerZmm;
                if (Math.Abs(dx) < 550 && Math.Abs(dz) < 550) { Game.SetMoveInput(0, 0); DungeonProject(); return; }
                Game.SetMoveInput(Math.Abs(dx) < 500 ? 0 : Math.Sign(dx) * 10000, Math.Abs(dz) < 500 ? 0 : Math.Sign(dz) * 10000);
                Game.Step();
                Assert.IsFalse(Game.GameOver, "Klippenburg route ended with a defeated hero");
            }
            Assert.Fail("Unreachable destination " + x + "/" + z + "; moved to " + Game.PlayerXmm + "/" + Game.PlayerZmm);
        }

        private Transform FjordRoom(string field) => (Transform)typeof(ArenaRuntime).GetField(field, Flags).GetValue(_runtime);

        [UnityTest, Timeout(600000)]
        public IEnumerator FjordhafenBisKlippenburg()
        {
            InstallJourneyStationFixture(); yield return null; DungeonProject();
            Assert.IsNotNull(Game.FjordMap, "The runtime catalog carries the baked Rotwellen map");
            var exterior = FjordRoom("_fjordExterior"); var interior = FjordRoom("_fjordInterior");
            Assert.IsNotNull(exterior); Assert.IsNotNull(interior);
            var scenery = exterior.parent;
            Assert.IsEmpty(scenery.GetComponentsInChildren<Collider>(true).Where(c => c.enabled), "The bake alone decides walkability");
            var hero = (Transform)typeof(ArenaRuntime).GetField("_hero", Flags).GetValue(_runtime);
            float stationY = hero.position.y;
            Assert.IsFalse(exterior.gameObject.activeInHierarchy, "From the station Rotwellen stays hidden behind its massifs.");
            var pier = FjordRoom("_fjordGorge").Find("Fährsteg");
            Assert.IsNotNull(pier, "The ferry pier is separate from the hidden village.");
            Assert.IsTrue(pier.gameObject.activeInHierarchy, "The ferry pier is drawn from the station.");
            var water = Find("Fjordwasser");
            if (Resources.Load<GameObject>("ARE/Visuals/FjordCastleRoute") == null)
                Assert.IsNotNull(water, "The fallback scenery includes Fjord water.");

            FjordMove(-10, -4); FjordMove(-18, -4); Assert.AreEqual(FjordPlace.HarbourRoad, Game.FjordPlace);
            FjordMove(-42, -4); Assert.AreEqual(FjordPlace.Village, Game.FjordPlace);
            Assert.AreEqual("Rotwellen – Hafen des roten Klans", ArenaRuntime.DisplayChapterName(Game));
            Assert.IsTrue(exterior.gameObject.activeInHierarchy); Assert.IsFalse(interior.gameObject.activeInHierarchy);
            FjordMove(-42, 14); FjordMove(-42, 55); Assert.AreEqual(FjordPlace.CastleRoad, Game.FjordPlace);
            var lit = scenery.GetComponentsInChildren<Light>(true).Where(l => l.enabled && l.gameObject.activeInHierarchy).ToArray();
            Assert.That(lit.Length, Is.InRange(1, 2), "The mobile route bounds simultaneous local lights.");
            Assert.IsTrue(lit.All(l => l.shadows == LightShadows.None));
            FjordMove(-42, 83); Assert.AreEqual(FjordPlace.Bailey, Game.FjordPlace);
            Assert.IsTrue(interior.gameObject.activeInHierarchy, "The nave is visible from its exterior approach.");
            FjordMove(-42, 108); Assert.AreEqual(FjordPlace.Hall, Game.FjordPlace);
            Assert.IsFalse(exterior.gameObject.activeInHierarchy); Assert.IsTrue(interior.gameObject.activeInHierarchy);
            if (water != null) Assert.IsTrue(water.activeInHierarchy, "Room culling keeps the Fjord water visible.");
            FjordMove(-42, 114); FjordMove(-64, 114); FjordMove(-20, 114); FjordMove(-42, 114); FjordMove(-42, 133);
            yield return null; DungeonProject();
            Assert.That(hero.position.y - stationY, Is.InRange(2.35f, 2.45f), "The player model climbs the 2.4 m throne dais.");

            long actualX = Game.PlayerXmm, actualZ = Game.PlayerZmm;
            typeof(ArenaRuntime).GetMethod("SaveCharacter", Flags, null, Type.EmptyTypes, null).Invoke(_runtime, null);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), NativeJourneyMaps, out var restored));
            typeof(ArenaRuntime).GetMethod("InstallNewRun", Flags).Invoke(_runtime, new object[] {
                new ArenaSimulation(71, restored, 1, LootCatalog.Version1, NativeJourneyMaps), "Rittersaal" });
            yield return null; DungeonProject();
            Assert.AreEqual(actualX, Game.PlayerXmm); Assert.AreEqual(actualZ, Game.PlayerZmm);
            Assert.AreEqual(FjordPlace.Hall, Game.FjordPlace);
            Assert.IsFalse(FjordRoom("_fjordExterior").gameObject.activeInHierarchy);
            FjordMove(-42, 83); FjordMove(-42, 14); FjordMove(-42, -4); FjordMove(-10, -4); FjordMove(0, -18);
            Assert.IsTrue(Game.AtWoodlandPassage); Assert.AreEqual(FjordPlace.None, Game.FjordPlace);
        }

        /// <summary>Only with the owner's private Klippenburg prefab (built from the purchased kits by FjordBaukunst).</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator KlippenburgPrivateKunstIstGebunden()
        {
            if (Resources.Load<GameObject>("ARE/Visuals/FjordCastleRoute") == null)
                Assert.Ignore("Private Klippenburg art (Resources/ARE/Visuals/FjordCastleRoute) is not in this checkout.");
            InstallJourneyStationFixture(); yield return null; DungeonProject();
            var art = Find("Art_FjordCastleRoute");
            Assert.IsNotNull(art, "The installed Klippenburg prefab must bind.");
            Assert.IsNotNull(art.transform.Find("Fjord und Außenburg")); Assert.IsNotNull(art.transform.Find("Saal und Seitenkammern"));
            var all = art.GetComponentsInChildren<Transform>(true);
            Assert.AreEqual(4, all.Count(n => n.name.StartsWith("ModularVikingVillage -")));
            Assert.Greater(all.Count(n => n.name.StartsWith("Ravenhold -")), 12);
            Assert.GreaterOrEqual(all.Count(n => n.name.StartsWith("CastleForge -")), 6);
            Assert.IsEmpty(art.GetComponentsInChildren<Collider>(true));
            Assert.AreEqual(4, all.Count(n => n.name == "CastleForge - Wehrgangarkade"));
            Assert.IsTrue(all.Any(n => n.name == "CastleForge - Baldachin des Hochsitzes"));
            foreach (var house in Game.FjordMapLayoutBuildings().Where(b => b.Place == FjordPlace.Village))
                Assert.IsTrue(all.Any(n => n.name == "ModularVikingVillage - " + house.Name), "Each harbour house of the map has its model: " + house.Name);
        }
    }

    internal static class FjordTestLayout
    {
        public static System.Collections.Generic.IEnumerable<FjordFootprint> FjordMapLayoutBuildings(this ArenaSimulation game) =>
            game.FjordMap == null ? Enumerable.Empty<FjordFootprint>() : FjordLayout.FromMap(game.FjordMap).Buildings;
    }
}
