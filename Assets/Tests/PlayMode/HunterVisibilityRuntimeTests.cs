using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// Owner's TikTok stream of Play 1.0.3 (#304, second video 3:06–3:42): on the Aschestraße the bear attacked thin air and
    /// "JAEGER IN GEFAHR" counted down, but no hunter was to be seen; later the village said he had died. The hunter the bear
    /// fights must stand on the road as a drawn figure: active, skinned, rendered, his feet on the ground he stands on and
    /// inside the view of the chase camera of a hero who walks up to the fight from the south.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest, Timeout(600000), Category("PrivateArt")]
        public IEnumerator HuntedHunterStandsVisiblyOnTheAschestrasse()
        {
            if (Resources.Load<GameObject>("ARE/Visuals/RoadHunter") == null) Assert.Ignore("Requires the private hunter (Resources/ARE/Visuals/RoadHunter)");
            _runtime.enabled = false;
            var p = CharacterProgression.CreateEntryProfile();
            typeof(CharacterProgression).GetMethod("EnterVillage", Flags).Invoke(p, null);
            typeof(CharacterProgression).GetMethod("DiscoverHungerClue", Flags).Invoke(p, null);
            typeof(CharacterProgression).GetMethod("TravelHunger", Flags).Invoke(p, new object[] { 3, false });
            p.Social.EnableForge(); p.Equipment.Enable(p);
            var world = new ArenaSimulation(73, p, 1, LootCatalog.Version1);
            DungeonFixtureSet(p.Road, "Started", true);
            p.Road.Bear.Xmm = HunterEncounter.HunterX + 2500; p.Road.Bear.Zmm = HunterEncounter.HunterZ;
            typeof(ArenaRuntime).GetMethod("InstallNewRun", Flags).Invoke(_runtime, new object[] { world, "Jaeger in Gefahr" });
            // The hero comes up the road from the south, 7 m before the hunter, as the player did on the stream.
            typeof(ArenaSimulation).GetProperty("PlayerXmm").SetValue(Game, HunterEncounter.HunterX);
            typeof(ArenaSimulation).GetProperty("PlayerZmm").SetValue(Game, HunterEncounter.HunterZ - 7000);
            Assert.AreEqual(3, p.EntryAct);
            Assert.Greater(p.Road.HunterHealth, 0);
            _runtime.enabled = true;
            try { for (int i = 0; i < 40; i++) yield return null; }
            finally { _runtime.enabled = false; }

            var hunter = Find("ARE_Road_Hunter");
            Assert.IsNotNull(hunter, "The road encounter builds its hunter");
            var drawn = hunter.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.enabled && r.gameObject.activeInHierarchy && !r.forceRenderingOff).ToArray();
            var report = new List<string> { "active=" + hunter.activeInHierarchy, "host=" + hunter.transform.position.ToString("F2") };
            foreach (var r in hunter.GetComponentsInChildren<Renderer>(true))
                report.Add(r.name + "[" + r.GetType().Name + " en=" + r.enabled + " act=" + r.gameObject.activeInHierarchy + " off=" + r.forceRenderingOff +
                    " layer=" + r.gameObject.layer + " min=" + r.bounds.min.ToString("F2") + " max=" + r.bounds.max.ToString("F2") + "]");
            var camera = (Camera)typeof(ArenaRuntime).GetField("_camera", Flags).GetValue(_runtime);
            float ground = (float)typeof(ArenaRuntime).GetMethod("GroundHeight", Flags).Invoke(_runtime,
                new object[] { HunterEncounter.HunterX * .001f, HunterEncounter.HunterZ * .001f });
            report.Add("ground=" + ground.ToString("F2") + " cam=" + camera.transform.position.ToString("F2") + " mask=" + camera.cullingMask);
            string facts = string.Join(" | ", report);

            Assert.IsTrue(hunter.activeInHierarchy, facts);
            Assert.IsTrue(drawn.Any(r => r is SkinnedMeshRenderer), "The hunter is his drawn figure, not nothing: " + facts);
            var body = drawn[0].bounds;
            foreach (var r in drawn) body.Encapsulate(r.bounds);
            Assert.Greater(body.size.y, 1.2f, "He stands upright at full height: " + facts);
            Assert.AreEqual(ground, body.min.y, .35f, "His feet are on the road, not under it or in the air: " + facts);
            Assert.IsTrue(drawn.Any(r => (camera.cullingMask & (1 << r.gameObject.layer)) != 0), "The chase camera draws his layer: " + facts);
            Assert.IsTrue(GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(camera), body),
                "The chase camera of the approaching hero sees him: " + facts);
        }
    }
}
