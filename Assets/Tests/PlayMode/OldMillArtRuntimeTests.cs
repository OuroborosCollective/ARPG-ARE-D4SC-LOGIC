#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed class OldMillArtRuntimeTests : EntryArtRuntimeFixture
    {
#if ASHEN_OPEN_WORLD_PALLISADE
        [UnityTest, Timeout(360000)]
        public IEnumerator MillWheelMistWaterAndBoundsShareTheRenderedWorld()
        {
            var profile = CharacterProgression.CreateEntryProfile();
            Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("EnterVillage", Hidden).Invoke(profile, null));
            typeof(CharacterProgression).GetMethod("DiscoverHungerClue", Hidden).Invoke(profile, null);
            typeof(CharacterProgression).GetMethod("TravelHunger", Hidden).Invoke(profile, new object[] { 3, false });
            Boot(profile);
            Walk(0, -2000);
            Assert.IsTrue(Game.ActOnHunger(HungerAction.InspectTrail).Accepted);
            Walk(0, 24000);
            TravelTo(4);
            _runtime.enabled = true;
            yield return null;
            yield return null;

            var wheel = Find("OldMill_Wheel");
            var mist = Find("Low crypt mist").GetComponent<ParticleSystem>();
            var water = Find("Mill water").GetComponent<AudioSource>();
            var art = wheel.Find("Art_OldMillWaterwheel");
            Assert.IsNotNull(art, "The fixed private waterwheel mesh must be present in this profile.");
            var renderer = art.GetComponentsInChildren<MeshRenderer>().First(r => r.enabled);
            Assert.Greater(wheel.position.z, 80f, "Exercise the projected mill in the running exterior.");
            float sprayGap = Vector3.Distance(wheel.position + Vector3.down * 1.72f, mist.transform.position);
            float waterGap = Vector3.Distance(wheel.position, water.transform.position);
            float boundsGap = Vector3.Distance(wheel.position, renderer.bounds.center);
            TestContext.WriteLine($"MILL_FRAME wheel={wheel.position:F3} mist={mist.transform.position:F3} " +
                $"water={water.transform.position:F3} bounds={renderer.bounds.center:F3} sprayGap={sprayGap:F3} " +
                $"waterGap={waterGap:F3} boundsGap={boundsGap:F3} range={water.maxDistance:F1}");
            Assert.That(sprayGap, Is.LessThan(.15f), "Spray emerges at the foot of the turning wheel.");
            Assert.That(waterGap, Is.LessThan(2f), "Spatial water audio belongs to the wheel.");
            Assert.That(boundsGap, Is.LessThan(3f), "Visibility bounds enclose the rendered wheel.");
        }
#endif

        [UnityTest, Timeout(360000)]
        public IEnumerator RoadClueLeadsToTheTexturedWaterwheelAndBack()
        {
            if (!PassiveArtVisuals.Has("OldMillWaterwheel") || !PassiveArtVisuals.Has("OldMillLantern"))
                Assert.Ignore("Braucht das private Mühlrad und die Wandlaterne (Kaufpakete, nie im Repository).");
            // Start with Ilyan's first clue already heard. Every metre and both crossings follow the game's own rules.
            var profile = CharacterProgression.CreateEntryProfile();
            Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("EnterVillage", Hidden).Invoke(profile, null));
            typeof(CharacterProgression).GetMethod("DiscoverHungerClue", Hidden).Invoke(profile, null);
            typeof(CharacterProgression).GetMethod("TravelHunger", Hidden).Invoke(profile, new object[] { 3, false });
            Boot(profile);
            Assert.AreEqual(3, Game.Progression.EntryAct);
            Walk(0, -2000); Present();
            Assert.IsTrue(Game.ActOnHunger(HungerAction.InspectTrail).Accepted);
            Walk(0, 24000); TravelTo(4);
            yield return null;
            Walk(0, -2000); Walk(-4000, -2000);
            Assert.IsTrue(Game.ActOnHunger(HungerAction.InspectShelter).Accepted);
            Walk(0, -2000); Walk(0, 6900); Walk(5650, 6900); Present();
            Assert.IsFalse(Game.CanStand(7500, 7000));
            Assert.IsTrue(Game.CanStand(Game.PlayerXmm, Game.PlayerZmm));
            var host = Find("OldMill_Wheel");
            const string originalMesh = "52c90d4beb1cea54ba6377a74f9d307d";
            var mesh = host.GetComponentsInChildren<MeshFilter>().FirstOrDefault(f =>
                f.sharedMesh && AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(f.sharedMesh)) == originalMesh);
            var focus = host.position;
            var eye = focus + new Vector3(-5.4f, 1.15f, -2.0f);
            var hash = Game.ComputeWorldHash();
            Photograph(mesh ? "alte-muehle-muehlrad" : "alte-muehle-rad-vorher", eye, focus);
            Assert.AreEqual(hash, Game.ComputeWorldHash());
            Assert.IsNotNull(mesh, "Fantasy Kingdom waterwheel must be visible at the original mill.");
            var art = mesh.GetComponent<MeshRenderer>();
            Assert.IsTrue(art.enabled && art.gameObject.activeInHierarchy && !host.GetComponent<Renderer>().enabled);
            Assert.IsTrue(art.sharedMaterials.All(m => m && m.shader.isSupported && m.mainTexture));
            Assert.AreEqual("Universal Render Pipeline/Lit", art.sharedMaterial.shader.name);
            Assert.That(art.bounds.size.x, Is.EqualTo(1.02f).Within(.025f));
            Assert.That(art.bounds.size.y, Is.EqualTo(3.8f).Within(.025f));
            Assert.That(art.bounds.size.z, Is.EqualTo(3.8f).Within(.025f));
            Assert.That(art.bounds.min.y, Is.EqualTo(0f).Within(.025f));
            Assert.IsNull(mesh.GetComponentInChildren<Collider>());
            Compare("alte-muehle-sichtbares-rad", focus, eye - focus, new Renderer[] { art }, new Renderer[0]);
            var lantern = Find("OldMill_Refuge").Find("OldMill_WallLantern");
            Assert.IsNotNull(lantern, "The west wall needs its hanging lantern to make the spokes legible.");
            var light = lantern.GetComponentInChildren<Light>();
            Assert.IsNotNull(light);
            Assert.AreEqual(LightShadows.None, light.shadows);
            Assert.IsTrue(light.enabled && light.color.r > light.color.b);
            Assert.IsTrue(lantern.GetComponentsInChildren<MeshRenderer>().All(r => r.sharedMaterial && r.sharedMaterial.mainTexture));
            Color32[] lit = Photograph("alte-muehle-laterne", eye, focus);
            Color32[] unlit;
            try
            {
                light.enabled = false;
                unlit = Photograph("alte-muehle-laterne-aus", eye, focus);
            }
            finally { light.enabled = true; }
            int brighter = 0;
            // Delimit the wheel in the photograph. Exclude the lamp itself and the lower frame with the hero.
            for (int y = 130; y < 320; y++)
                for (int x = 225; x < 450; x++)
                {
                    int i = y * 640 + x;
                    int before = unlit[i].r * 3 + unlit[i].g * 6 + unlit[i].b;
                    int after = lit[i].r * 3 + lit[i].g * 6 + lit[i].b;
                    if (after > before + 50) brighter++;
                }
            Assert.Greater(brighter, 500, "The wall lamp must measurably illuminate the wheel in the game camera.");
            Assert.IsTrue(Game.CanStand(5850, 5200));
            TestContext.WriteLine("Durch die Wandlaterne hellere Pixel am Rad = " + brighter);
            Walk(0, 6900); Walk(0, -24000); TravelTo(3);
            yield return null;
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Slot), out var saved));
            Assert.AreEqual(3, saved.HungerStage);
            TestContext.WriteLine("Aschenstraße → Spur → Mühle → Verbandszeug → Mühlrad → Aschenstraße, in 100-ms-Schritten. Spielstand nach Hin- und Rückweg gelesen.");
        }
    }
}
#endif
