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

        // Story and equipment before the customs station use the existing documented fixture.
        // Every point from the station onward is reached by walking the real 100-ms simulation.
        [UnityTest, Category("PrivateArt"), Timeout(900000)]
        public IEnumerator NightFjordWalkPreservesTheEnclosedHallAndWorldBearings()
        {
            float previousScale = Time.timeScale;
            try
            {
                InstallJourneyStationFixture();
                Time.timeScale = 0f;
                Game.Progression.UseCombatV2();
                var atStation = new ArenaSimulation(71, Game.Progression, 1, LootCatalog.Version1, NativeJourneyMaps);
                typeof(ArenaRuntime).GetMethod("InstallNewRun", Flags).Invoke(_runtime, new object[] { atStation, "Weg zur Klippenburg" });
                _runtime.enabled = true;
                Assert.IsTrue(Game.InAschenzoll);
                MoveStory(0, -4000);
                MoveStory(-13000, -4000);
                MoveStory(-22000, -4000);
                yield return NightProjection("fjord_harbour");
                MoveStory(-42000, -4000);
                yield return NightProjection("fjord_village");

                NightEvidenceShot("Rotwellen-von-Sueden", new Vector3(-42f, 3.4f, -16f), new Vector3(-45.5f, 3f, 8f), 72f);
                var horizon = _runtime.GetComponentInChildren<WorldHorizon>();
                var previousBearing = horizon.transform.rotation;
                var camera = Camera.main;
                var rig = camera.GetComponent<ArenaCameraRig>();
                var initialView = camera.transform.forward;
                var moon = RenderSettings.skybox.GetVector("_MoonDirection");
                rig.Orbit(new Vector2(365f, 0f));
                rig.AdvancePresentation(.1f);
                yield return null;
                Assert.Greater(Vector3.Angle(initialView, camera.transform.forward), 15f,
                    "The review camera actually turned.");
                Assert.Less(Quaternion.Angle(previousBearing, horizon.transform.rotation), .01f,
                    "The world horizon must not rotate with the camera.");
                Assert.Less((moon - RenderSettings.skybox.GetVector("_MoonDirection")).sqrMagnitude, 1e-6f,
                    "Turning in place cannot move the moon on the compass.");

                MoveStory(-42000, 38000);
                yield return NightProjection("fjord_road");
                NightEvidenceShot("Klippenburg-Torstrasse", new Vector3(-43.8f, 3f, 38f), new Vector3(-42f, 6.2f, 69.8f), 60f);
                MoveStory(-42000, 80000);
                yield return NightProjection("fjord_bailey");
                NightHallEntranceIsVisiblyOpen();
                NightEvidenceShot("Klippenburg-Burghof", new Vector3(-40.5f, 3.6f, 76.8f), new Vector3(-47f, 6.4f, 97.8f), 69f);
                MoveStory(-42000, 104000);
                yield return NightProjection(null);

                // Re-enter before the asynchronously requested outer court is allowed to settle.
                // Exercise the same LateUpdate hook and actual Resources.LoadAsync request used between frames.
                MoveStory(-42000, 98500);
                DungeonProject();
                var streamingTick = typeof(WorldHorizon).GetMethod("LateUpdate", Flags);
                streamingTick.Invoke(horizon, null);
                var pending = (ResourceRequest)typeof(WorldHorizon).GetField("_request", Flags).GetValue(horizon);
                Assert.IsNotNull(pending, "Crossing the outer threshold issued a real horizon load.");
                MoveStory(-42000, 104000);
                DungeonProject();
                streamingTick.Invoke(horizon, null);
                yield return pending;
                yield return NightProjection(null);
                MoveStory(-42000, 114000);
                NightEvidenceShot("Klippenburg-Rittersaal", new Vector3(-48f, 3.25f, 108.8f), new Vector3(-41.5f, 3.9f, 132.5f), 65f);
                MoveStory(-64000, 114000);
                yield return NightProjection(null);
                MoveStory(-21000, 114000);
                MoveStory(-42000, 114000);
                MoveStory(-42000, 133000);
                yield return NightProjection(null);
                long x = Game.PlayerXmm, z = Game.PlayerZmm;
                typeof(ArenaRuntime).GetMethod("SaveCharacter", Flags, null, System.Type.EmptyTypes, null).Invoke(_runtime, null);
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), out var checkpoint),
                    "The real persistent save slot must be readable at the throne beyond the former 53-metre limit.");
                var resumed = new ArenaSimulation(71, checkpoint, 1, LootCatalog.Version1, NativeJourneyMaps);
                Assert.AreEqual(x, resumed.PlayerXmm);
                Assert.AreEqual(z, resumed.PlayerZmm);
                typeof(ArenaRuntime).GetMethod("InstallNewRun", Flags).Invoke(_runtime, new object[] { resumed, "Rückweg vom Thron" });
                yield return NightProjection(null);

                MoveStory(-42000, 96000);
                yield return NightProjection("fjord_bailey");
                MoveStory(-42000, 52000);
                yield return NightProjection("fjord_road");
                MoveStory(-42000, 12000);
                yield return NightProjection("fjord_village");
                MoveStory(-42000, -4000);
                MoveStory(-22000, -4000);
                MoveStory(0, -4000);
                yield return NightProjection("freight");
                Assert.IsFalse(Game.GameOver);
            }
            finally
            {
                Time.timeScale = previousScale;
            }
        }

        private void NightHallEntranceIsVisiblyOpen()
        {
#if UNITY_EDITOR
            var exterior = (Transform)typeof(ArenaRuntime).GetField("_fjordExterior", Flags).GetValue(_runtime);
            var visibleKit = exterior.parent.GetComponentsInChildren<MeshFilter>();
            var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            var intersect = typeof(UnityEditor.HandleUtility).GetMethod("IntersectRayMesh", flags);
            Assert.IsNotNull(intersect);
            // The late-binding interior starts at z=102. A solid exterior nave used to project a
            // wall at z=102.7 even though collision let the player walk through it.
            foreach (float x in new[] { -42.8f, -42f, -41.2f })
            {
                var ray = new Ray(new Vector3(x, 1.65f, 97.8f), Vector3.forward);
                foreach (var filter in visibleKit)
                {
                    var renderer = filter.GetComponent<MeshRenderer>();
                    if (!renderer || !renderer.enabled || renderer.forceRenderingOff || !filter.sharedMesh ||
                        !renderer.bounds.IntersectRay(ray, out float first) || first > 9.2f) continue;
                    object[] args = { ray, filter.sharedMesh, filter.transform.localToWorldMatrix, new RaycastHit() };
                    if (!(bool)intersect.Invoke(null, args)) continue;
                    var hit = (RaycastHit)args[3];
                    Assert.Greater(hit.point.z, 107f, "Opaque castle mesh closes the walkable inner doorway at z=" + hit.point.z + ": " + filter.name);
                }
            }
#endif
        }

        private static void NightEvidenceShot(string name, Vector3 eye, Vector3 focus, float fieldOfView)
        {
            string target = System.Environment.GetEnvironmentVariable("NIGHT_PROOF");
            if (string.IsNullOrEmpty(target)) return;
            WorldDesignPhoto(name, eye, focus, fieldOfView);
            string source = System.Environment.GetEnvironmentVariable("OSSUARY_PROOF") ?? Application.temporaryCachePath;
            if (System.IO.Path.GetFullPath(source) == System.IO.Path.GetFullPath(target)) return;
            System.IO.Directory.CreateDirectory(target);
            System.IO.File.Copy(System.IO.Path.Combine(source, name + ".png"), System.IO.Path.Combine(target, name + ".png"), true);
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
            if (Game.InAschenzoll && site != "freight")
            {
                var exterior = typeof(ArenaRuntime).GetField("_fjordExterior", Flags)?.GetValue(_runtime) as Transform;
                var interior = typeof(ArenaRuntime).GetField("_fjordInterior", Flags)?.GetValue(_runtime) as Transform;
                Assert.IsNotNull(exterior, "The sourced modular castle and harbour must be instantiated.");
                Assert.IsNotNull(interior);
                var kit = Resources.Load<GameObject>("ARE/Visuals/FjordCastleRoute");
                Assert.IsNotNull(kit);
                Assert.AreSame(exterior.parent, interior.parent);
                Assert.AreEqual("Art_" + kit.name, interior.parent.name,
                    "The private acceptance run must exercise the bound modular kit.");
                Assert.AreEqual(site != null, exterior.gameObject.activeInHierarchy);
                if (site == null) Assert.IsTrue(interior.gameObject.activeInHierarchy);
            }
            if (site == null)
            {
                Assert.IsNull(WorldHorizonSite.For(Game));
                Assert.AreEqual(CameraClearFlags.SolidColor, camera.clearFlags);
                Assert.IsNull(RenderSettings.skybox);
                Assert.IsNull(RenderSettings.sun);
                var light = (Light)typeof(ArenaRuntime).GetField("_sun", Flags).GetValue(_runtime);
                Assert.IsTrue(light == null || !light.isActiveAndEnabled, "The outdoor directional light is still illuminating an interior.");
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
            Assert.Greater(moon.y, 0f);
            Assert.IsNotNull(RenderSettings.sun);
            Assert.Greater(Vector3.Dot(-RenderSettings.sun.transform.forward, moon), .99f,
                "The visible moon and the shadows must share a world-space direction.");
        }
    }
}
