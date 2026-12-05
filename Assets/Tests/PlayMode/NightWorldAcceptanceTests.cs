using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest, Timeout(900000)]
        public IEnumerator NightOpeningCryptSuppressesEveryOutdoorProjection()
        {
            Assert.AreEqual(1, Game.CurrentAreaId);
            yield return NightProjection(null);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator NightVillageShowsTheMoonOverItsOwnHorizon()
        {
            ArrangeCryptKill();
            CollectCryptLoot();
            MoveStory(0, 24000);
            TravelStory();
            Assert.IsTrue(Game.IsVillage);
            _runtime.enabled = true;
            yield return NightProjection("village");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator NightInteriorHidesTheOutdoorSceneryAndRestoresItOutside()
        {
            _runtime.enabled = false;
            ArrangeCryptKill();
            CollectCryptLoot();
            MoveStory(0, 24000);
            TravelStory();
            Assert.IsTrue(Game.IsVillage);
            typeof(ArenaRuntime).GetMethod("RefreshWorldSky", Flags).Invoke(_runtime, null);
            var outdoor = UnityEngine.Object.FindObjectsByType<OutdoorBackdrop>(FindObjectsSortMode.None)
                .SelectMany(backdrop => backdrop.GetComponentsInChildren<Renderer>(true))
                .Concat(UnityEngine.Object.FindObjectsByType<BorderlandLandscape>(FindObjectsSortMode.None)
                    .SelectMany(land => land.GetComponentsInChildren<Renderer>(true)))
                .Where(renderer => renderer.gameObject.scene == _runtime.gameObject.scene).ToArray();
            Assert.IsNotEmpty(outdoor, "The village has a backdrop and a landscape to hide");
            var shown = outdoor.Select(renderer => renderer.forceRenderingOff).ToArray();
            var rebind = typeof(ArenaRuntime).GetMethod("RebindSkyGeometry", Flags);
            rebind.Invoke(_runtime, new object[] { false });
            Assert.IsTrue(outdoor.All(renderer => renderer.forceRenderingOff), "An interior hides every outdoor backdrop and landscape renderer");
            rebind.Invoke(_runtime, new object[] { true });
            CollectionAssert.AreEqual(shown, outdoor.Select(renderer => renderer.forceRenderingOff).ToArray(),
                "Outside again, the scenery is drawn exactly as before");
            yield return null;
        }

        private IEnumerator NightProjection(string site)
        {
            Assert.IsTrue(_runtime.isActiveAndEnabled, "An inactive runtime may clear even a broken indoor horizon.");
            DungeonProject();
            yield return null;
            yield return null;
            var horizon = _runtime.GetComponentInChildren<WorldHorizon>();
            Assert.IsNotNull(horizon, "The real horizon component must remain active to test its streaming state.");
            var filter = horizon.GetComponent<MeshFilter>();
            var camera = Camera.main;
            Assert.IsNotNull(camera);
            if (site == null)
            {
                Assert.IsNull(WorldHorizonSite.For(Game));
                Assert.AreEqual(CameraClearFlags.SolidColor, camera.clearFlags);
                Assert.IsNull(RenderSettings.skybox);
                var light = (Light)typeof(ArenaRuntime).GetField("_sun", Flags).GetValue(_runtime);
                var roomRotation = (Quaternion)typeof(ArenaRuntime).GetField("_worldSkyOriginalSunRotation", Flags).GetValue(_runtime);
                // Owner 2026-12-05: rooms keep their authored light; only the moon key stays outside.
                Assert.IsTrue(light == null || Quaternion.Angle(roomRotation, light.transform.rotation) < .01f,
                    "The moon key is still illuminating an interior.");
                Assert.IsNull(filter.sharedMesh, "A loaded sky or foreign silhouette can remain visible with a solid camera clear.");
                foreach (var backdrop in UnityEngine.Object.FindObjectsByType<OutdoorBackdrop>(FindObjectsSortMode.None).Where(backdrop => backdrop.gameObject.scene == _runtime.gameObject.scene))
                    Assert.IsFalse(backdrop.GetComponentsInChildren<Renderer>(true).Any(r => r.enabled && !r.forceRenderingOff && r.gameObject.activeInHierarchy),
                        "An outdoor backdrop still renders in an enclosed interior.");
                foreach (var outside in UnityEngine.Object.FindObjectsByType<BorderlandLandscape>(FindObjectsSortMode.None).Where(outside => outside.gameObject.scene == _runtime.gameObject.scene))
                    Assert.IsFalse(outside.GetComponentsInChildren<Renderer>(true).Any(r => r.enabled && !r.forceRenderingOff && r.gameObject.activeInHierarchy),
                        "An outdoor landscape is still drawn beyond the walls.");
                yield break;
            }
            Assert.AreEqual(site, WorldHorizonSite.For(Game));
            float deadline = Time.realtimeSinceStartup + 60f;
            while ((filter.sharedMesh == null || filter.sharedMesh.name != "Weltferne/" + site) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.IsNotNull(filter.sharedMesh, site);
            Assert.AreEqual("Weltferne/" + site, filter.sharedMesh.name);
            Assert.IsTrue(filter.GetComponent<MeshRenderer>().enabled);
            Assert.AreEqual(CameraClearFlags.Skybox, camera.clearFlags);
            var sky = RenderSettings.skybox;
            Assert.IsNotNull(sky);
            Assert.AreEqual("AshenCrypt/WorldSky", sky.shader.name);
            Assert.AreEqual(0f, sky.GetFloat("_Daylight"), .001f);
            Assert.IsTrue(sky.HasProperty("_MoonRadius") && sky.HasProperty("_CloudPhase") && sky.HasProperty("_CloudAmount") && sky.HasProperty("_StarAmount"));
            Assert.Greater(sky.GetFloat("_MoonRadius"), .03f);
            Assert.Greater(sky.GetFloat("_StarAmount"), 0f);
            Assert.That(sky.GetFloat("_CloudAmount"), Is.InRange(0f, 1f));
            var moon = ((Vector3)sky.GetVector("_MoonDirection")).normalized;
            Assert.Greater(moon.y, Mathf.Sin(9f * Mathf.Deg2Rad), "The full moon never sets.");
            Assert.IsNotNull(RenderSettings.sun);
            Assert.Greater(Vector3.Dot(-RenderSettings.sun.transform.forward, moon), .99f,
                "The visible moon and the shadows must share a world-space direction.");
        }
    }
}
