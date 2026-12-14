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

        [UnityTest, Timeout(900000)]
        public IEnumerator AschenwachtPathIsFreeOfBackdropGeometry()
        {
            _runtime.enabled = false;
            Assert.AreEqual(3, ArrangeCryptKill().Kills);
            CollectCryptLoot();
            MoveStory(0, 24000);
            typeof(ArenaRuntime).GetMethod("AdvanceCrypt", Flags).Invoke(_runtime, null);
            Assert.IsTrue(Game.InCourt, "the crypt exit opens onto Aschenwacht");
            Assert.IsFalse(WorldHorizonSite.CanShowGenericRidges(Game), "the forecourt never exposes a generic ring while its horizon plate is loading");

            _runtime.enabled = true;
            yield return WaitForWorldHorizon();
            Assert.AreEqual("forecourt", WorldHorizonSite.For(Game));
            Assert.IsNull(Find("ARE_BuildLayer_krypta"), "the crypt's build plan does not leak into the Aschenwacht court");
            AssertAschenwachtCorridorClear("Krypta-Ausgang / Vorhof");

            long[] route = CourtRoute(CourtLayout.ExitXmm, CourtLayout.ExitZmm);
            Assert.IsNotEmpty(route, "the Core must supply the real Aschenwacht walking route");
            int routePoints = route.Length / 2;
            for (int point = 8; point < routePoints; point += 8)
            {
                long x = route[point * 2], z = route[point * 2 + 1];
                long gateX = CourtLayout.ExitXmm - x, gateZ = CourtLayout.ExitZmm - z;
                if (gateX * gateX + gateZ * gateZ <= ArenaSimulation.PassageRadiusMm * ArenaSimulation.PassageRadiusMm)
                    continue;
                // The living Aschbeter guards the procession path and shuffles after the wanderer; a way point he now stands
                // on is skipped (the walk goes round him), the corridor is still checked at the next one.
                var guard = Game.Aschbeter;
                if (guard != null && !guard.Down && (guard.Xmm - x) * (guard.Xmm - x) + (guard.Zmm - z) * (guard.Zmm - z) < 3000L * 3000L) continue;
                Assert.IsTrue(WalkCourt(x, z, 650, 600), "walk to Core route point " + point);
                typeof(ArenaRuntime).GetMethod("UpdatePresentation", Flags).Invoke(_runtime, new object[] { 1f });
                yield return WaitForWorldHorizon();
                AssertAschenwachtCorridorClear("Hof-Wegpunkt " + point);
            }

            Assert.IsTrue(WalkCourt(CourtLayout.ExitXmm, CourtLayout.ExitZmm, 1500, 2400), "walk to the north arch without teleporting");
            // Pause Core ticks without disabling the runtime: WorldHorizon needs it active in LateUpdate.
            var accumulator = typeof(ArenaRuntime).GetField("_accumulator", Flags);
            var previousAccumulator = accumulator.GetValue(_runtime);
            _runtime.OpenMenu(ArenaRuntime.MenuSettings);
            try
            {
                // Keep subsequent presentation updates at the final walked position (alpha = 1).
                accumulator.SetValue(_runtime, ArenaSimulation.TickMs / 1000f);
                typeof(ArenaRuntime).GetMethod("UpdatePresentation", Flags).Invoke(_runtime, new object[] { 1f });
                yield return WaitForWorldHorizon();
                Assert.IsTrue(Game.AtWorldPassage, "the north-arch passage is reached on foot");
                Assert.AreEqual("bellcourt", WorldHorizonSite.For(Game));
                Assert.IsFalse(WorldHorizonSite.CanShowGenericRidges(Game), "the north arch never exposes a generic ring");
                AssertAschenwachtCorridorClear("Nordbogen");
            }
            finally
            {
                accumulator.SetValue(_runtime, previousAccumulator);
                _runtime.CloseMenu();
            }

            typeof(ArenaRuntime).GetMethod("AdvanceCrypt", Flags).Invoke(_runtime, null);
            Assert.IsTrue(Game.IsVillage, "the north arch must lead into the village");
            yield return WaitForWorldHorizon();
            Assert.AreEqual("village", WorldHorizonSite.For(Game));
            Assert.IsTrue(WorldHorizonSite.CanShowGenericRidges(Game), "the ordinary village fallback remains available");
            AssertAschenwachtCorridorClear("Dorfeingang");
        }

        private IEnumerator WaitForWorldHorizon()
        {
            yield return null;
            var horizon = _runtime.GetComponentInChildren<WorldHorizon>(true);
            if (horizon == null) yield break; // The shader-unavailable fallback is also checked by renderer bounds.
            var request = typeof(WorldHorizon).GetField("_request", Flags);
            Assert.IsNotNull(request, "the real streaming request is inspected, not inferred from a static sky");
            float deadline = Time.realtimeSinceStartup + 10f;
            while (request.GetValue(horizon) != null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNull(request.GetValue(horizon), "the horizon plate or fallback must settle before checking its bounds");
        }

        private void AssertAschenwachtCorridorClear(string station)
        {
            var hero = Find("Wanderer");
            Assert.IsNotNull(hero, "the real player presentation is present at " + station);
            // The issue's path band is x/z ±2 m and y 0.2–3 m above the walking surface. The Wanderer's origin
            // stands 1.05 m above that surface (the runtime places him at 1.05 + ground), so measure from the surface.
            Vector3 surface = hero.transform.position - Vector3.up * 1.05f;
            Bounds corridor = new Bounds(surface + Vector3.up * 1.6f, new Vector3(4f, 2.8f, 4f));
            var blockers = new System.Collections.Generic.List<string>();
            foreach (var renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (renderer.gameObject.scene != _scene || !renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.forceRenderingOff)
                    continue;
                if (IsAschenwachtPathExempt(renderer, hero.transform)) continue;
                if (RendererSurfaceIntersectsCorridor(renderer, corridor, station))
                    blockers.Add(RendererHierarchyPath(renderer.transform) + " bounds=" + renderer.bounds);
            }
            Assert.IsEmpty(blockers, station + ": active renderer geometry intersects the 4 m-wide, 0.2–3 m-high path corridor. " +
                "Blocking renderer hierarchy (including parent): " + string.Join("; ", blockers));
        }

        private bool RendererSurfaceIntersectsCorridor(Renderer renderer, Bounds corridor, string station)
        {
            if (!renderer.bounds.Intersects(corridor)) return false;
            var horizon = renderer.GetComponent<WorldHorizon>();
            if (horizon != null)
            {
                // World-horizon meshes are intentionally a single annulus with an enormous AABB. Test its
                // actual WFH1 triangles; counting renderer.bounds here would flag a distant sky ridge.
                var filter = horizon.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) return false;
                string site = WorldHorizonSite.For(Game);
                var asset = Resources.Load<TextAsset>("Weltferne/" + site);
                Assert.IsNotNull(asset, station + ": visible horizon mesh has no source WFH1 asset for " + site);
                return HorizonAssetIntersectsCorridor(asset, horizon.transform, corridor, station);
            }
            var meshFilter = renderer.GetComponent<MeshFilter>();
            if (meshFilter != null && meshFilter.sharedMesh != null && meshFilter.sharedMesh.isReadable)
                return MeshIntersectsCorridor(meshFilter.sharedMesh, renderer.transform, corridor);
            // For unreadable imported renderers, retain the conservative broad-phase bound.
            return true;
        }

        private static bool HorizonAssetIntersectsCorridor(TextAsset asset, Transform transform, Bounds corridor, string station)
        {
            byte[] data = asset.bytes;
            Assert.IsTrue(System.BitConverter.IsLittleEndian && data.Length >= 8 && data[0] == (byte)'W' &&
                data[1] == (byte)'F' && data[2] == (byte)'H' && data[3] == (byte)'1', station + ": invalid WFH1 source header");
            int triangles = System.BitConverter.ToInt32(data, 4);
            Assert.Greater(triangles, 0, station + ": horizon source has no triangles");
            Assert.AreEqual(8L + (long)triangles * 48L, data.LongLength, station + ": horizon WFH1 triangle count is invalid");
            for (int triangle = 0; triangle < triangles; triangle++)
            {
                int start = 8 + triangle * 48;
                Vector3 a = transform.TransformPoint(ReadHorizonPoint(data, start));
                Vector3 b = transform.TransformPoint(ReadHorizonPoint(data, start + 16));
                Vector3 c = transform.TransformPoint(ReadHorizonPoint(data, start + 32));
                if (TriangleIntersectsBounds(a, b, c, corridor)) return true;
            }
            return false;
        }

        private static Vector3 ReadHorizonPoint(byte[] data, int offset)
        {
            return new Vector3(System.BitConverter.ToSingle(data, offset), System.BitConverter.ToSingle(data, offset + 4),
                System.BitConverter.ToSingle(data, offset + 8));
        }

        private static bool MeshIntersectsCorridor(Mesh mesh, Transform transform, Bounds corridor)
        {
            Vector3[] vertices = mesh.vertices;
            int[] indices = mesh.triangles;
            for (int index = 0; index + 2 < indices.Length; index += 3)
            {
                Vector3 a = transform.TransformPoint(vertices[indices[index]]);
                Vector3 b = transform.TransformPoint(vertices[indices[index + 1]]);
                Vector3 c = transform.TransformPoint(vertices[indices[index + 2]]);
                if (TriangleIntersectsBounds(a, b, c, corridor)) return true;
            }
            return false;
        }

        // Separating-axis test for an actual triangle against the corridor AABB, not a whole-ring AABB.
        private static bool TriangleIntersectsBounds(Vector3 a, Vector3 b, Vector3 c, Bounds bounds)
        {
            Vector3 center = bounds.center;
            a -= center; b -= center; c -= center;
            Vector3 extents = bounds.extents;
            if (TriangleSeparated(Vector3.right, a, b, c, extents) ||
                TriangleSeparated(Vector3.up, a, b, c, extents) ||
                TriangleSeparated(Vector3.forward, a, b, c, extents)) return false;
            Vector3 edge0 = b - a, edge1 = c - b, edge2 = a - c;
            if (TriangleSeparated(Vector3.Cross(edge0, Vector3.right), a, b, c, extents) ||
                TriangleSeparated(Vector3.Cross(edge0, Vector3.up), a, b, c, extents) ||
                TriangleSeparated(Vector3.Cross(edge0, Vector3.forward), a, b, c, extents) ||
                TriangleSeparated(Vector3.Cross(edge1, Vector3.right), a, b, c, extents) ||
                TriangleSeparated(Vector3.Cross(edge1, Vector3.up), a, b, c, extents) ||
                TriangleSeparated(Vector3.Cross(edge1, Vector3.forward), a, b, c, extents) ||
                TriangleSeparated(Vector3.Cross(edge2, Vector3.right), a, b, c, extents) ||
                TriangleSeparated(Vector3.Cross(edge2, Vector3.up), a, b, c, extents) ||
                TriangleSeparated(Vector3.Cross(edge2, Vector3.forward), a, b, c, extents)) return false;
            return !TriangleSeparated(Vector3.Cross(edge0, edge1), a, b, c, extents);
        }

        private static bool TriangleSeparated(Vector3 axis, Vector3 a, Vector3 b, Vector3 c, Vector3 extents)
        {
            if (axis.sqrMagnitude < 1e-12f) return false;
            float pa = Vector3.Dot(a, axis), pb = Vector3.Dot(b, axis), pc = Vector3.Dot(c, axis);
            float radius = extents.x * Mathf.Abs(axis.x) + extents.y * Mathf.Abs(axis.y) + extents.z * Mathf.Abs(axis.z);
            return Mathf.Min(pa, Mathf.Min(pb, pc)) > radius || Mathf.Max(pa, Mathf.Max(pb, pc)) < -radius;
        }

        private static bool IsAschenwachtPathExempt(Renderer renderer, Transform hero)
        {
            if (renderer.transform == hero || renderer.transform.IsChildOf(hero)) return true;
            // Particles (falling ash) are no geometry; without a MeshFilter they would hit the conservative fallback.
            if (renderer is ParticleSystemRenderer) return true;
            string[] tokens = RendererHierarchyPath(renderer.transform).ToLowerInvariant()
                .Split(new[] { '/', '_', '-', ' ', '.' }, System.StringSplitOptions.RemoveEmptyEntries);
            foreach (string token in tokens)
                // The private court art names its walking surface in German (Art_EntryCourtWorld/Boden/Hofboden_84x92).
                if (token == "ground" || token == "floor" || token == "boden" || token == "terrain" || token == "marker" || token == "waypoint" ||
                    token == "pathmarker" || token == "routepoint" || token == "npc" || token == "enemy" || token == "monster" ||
                    token == "companion" || token == "villager" || token == "resident" || token == "aschbeter" ||
                    token.StartsWith("serach", System.StringComparison.Ordinal)) return true;
            return false;
        }

        private static string RendererHierarchyPath(Transform transform)
        {
            string path = transform.name;
            while (transform.parent != null)
            {
                transform = transform.parent;
                path = transform.name + "/" + path;
            }
            return path;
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
