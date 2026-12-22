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
            Assert.IsTrue(FjordRoom("_fjordGorge").gameObject.activeInHierarchy, "Massifs and ferry pier are drawn from the station.");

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

        [UnityTest, Timeout(360000)]
        public IEnumerator FjordHuntressGivesATrailClueWithoutReplacingTheHunterOrChangingProgress()
        {
            if (Resources.Load<GameObject>("ARE/Visuals/FjordHuntress") == null)
                Assert.Ignore("Requires the privately baked licensed Huntress.");
            InstallJourneyStationFixture(); yield return null; DungeonProject();
            Assert.IsFalse((bool)CallWorldInteraction("CanSpeakToFjordHuntress"));
            FjordMove(-10, -4); FjordMove(-18, -4); FjordMove(-42, -4); FjordMove(-42, 14); FjordMove(-42, 23);
            Assert.AreEqual(FjordPlace.CastleRoad, Game.FjordPlace);
            Assert.IsTrue(Game.CanStand(-40000, 23000));
            Assert.IsFalse((bool)CallWorldInteraction("CanSpeakToFjordHuntress"), "The normal route does not force the optional encounter.");
            FjordMove(-41, 23);
            var figure = Find("Rotwellen_Huntress");
            Assert.IsNotNull(figure);
            Assert.IsNull(figure.transform.Find("Art_LightsHunter"), "The new guide must not substitute the existing Hunter.");
            Assert.IsNotNull(figure.transform.Find("Art_FjordHuntress"));
            Assert.IsEmpty(figure.GetComponentsInChildren<Collider>(true));
            Assert.That(figure.transform.position.y, Is.EqualTo(BorderlandMaps.FjordHeightMm(Game.FjordMap, -40000, 23000) * .001f).Within(.001f));
            var rig = figure.GetComponentsInChildren<Animator>().Single();
            Assert.IsTrue(rig.isHuman && rig.avatar != null && rig.avatar.isValid);
            Assert.IsFalse(rig.applyRootMotion);
            Assert.IsNotNull(rig.GetBoneTransform(HumanBodyBones.LeftFoot));
            Assert.IsNotNull(rig.GetBoneTransform(HumanBodyBones.RightHand));
            Assert.IsTrue(PassiveArtVisuals.HasPlayableClip(rig.runtimeAnimatorController));
            var body = figure.GetComponentsInChildren<SkinnedMeshRenderer>().Single(mesh => mesh.name == "Body_1");
            Assert.That(body.sharedMaterials.Length, Is.EqualTo(7));
            Assert.IsTrue(body.sharedMaterials.All(mat => mat && mat.shader.isSupported && mat.GetTexture("_BaseMap")));
            var faces = body.sharedMaterials[0].GetTexture("_BaseMap");
            Assert.That(Mathf.Max(faces.width, faces.height), Is.LessThanOrEqualTo(1024));

            bool previousLanguage = UiText.English;
            try
            {
                string before = Game.Progression.SaveString();
                string checkpoint = PlayerPrefs.GetString(_keys[0]);
                ulong hash = Game.ComputeWorldHash();
                Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
                TapWorldLabel("FjordHuntress", 0);
                object dialogue = WorldRuntimeField("_worldConversation");
                Assert.IsNotNull(dialogue);
                UiText.SetEnglish(false, false);
                Assert.AreEqual("Ich habe Spuren vom Nordtor bis zur Torbrücke verfolgt. Bleib auf dem Klippenweg durch die Kehre. Hinter der Brücke liegt die Vorburg.",
                    CallWorldInteraction("WorldDialogueLine", dialogue));
                UiText.SetEnglish(true, false);
                Assert.AreEqual("I followed tracks from the north gate to the gate bridge. Stay on the cliff path through the bend. The outer bailey is beyond the bridge.",
                    CallWorldInteraction("WorldDialogueLine", dialogue));
                CallWorldInteraction("RefreshWorldAnswers");
                CallWorldInteraction("SelectWorldAnswer", 0);
                Assert.IsNull(WorldRuntimeField("_worldConversation"));
                Assert.AreEqual(before, Game.Progression.SaveString());
                Assert.AreEqual(checkpoint, PlayerPrefs.GetString(_keys[0]));
                Assert.AreEqual(hash, Game.ComputeWorldHash());
                FjordMove(-42, 35); FjordMove(-42, 55); FjordMove(-42, 83);
                Assert.AreEqual(FjordPlace.Bailey, Game.FjordPlace, "The original castle approach is still walkable.");
                Assert.IsFalse((bool)CallWorldInteraction("CanSpeakToFjordHuntress"));
            }
            finally { UiText.SetEnglish(previousLanguage, false); }
        }

        /// <summary>Only with the owner's private Klippenburg prefab (built from the purchased kits by FjordBaukunst).</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator KlippenburgPrivateKunstIstGebunden()
        {
            InstallJourneyStationFixture(); yield return null; DungeonProject();
            var art = Find("Art_FjordCastleRoute");
            if (art == null) Assert.Ignore("Private Klippenburg art (Resources/ARE/Visuals/FjordCastleRoute) is not in this checkout.");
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
