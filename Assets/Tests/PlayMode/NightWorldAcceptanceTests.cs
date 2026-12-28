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
            // Report the entire walked lane, including the arch, in one failed run.
            var lane = new System.Collections.Generic.List<string>();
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
                CollectCourtObstructions("Hof-Wegpunkt " + point, lane);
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
                CollectCourtObstructions("Nordbogen", lane);
                Assert.IsEmpty(lane, "Obstructions on the walked procession route including the arch: " + string.Join("; ", lane));
            }
            finally
            {
                accumulator.SetValue(_runtime, previousAccumulator);
                _runtime.CloseMenu();
            }

#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
            var previousDevice = PlayerDevice.Scripted;
            var previousScreen = ArenaRuntime.HudScreenOverride;
            var walker = new JourneyPlayer(() => _runtime, 600);
            try
            {
                PlayerDevice.Scripted = walker.Phone;
                ArenaRuntime.HudScreenOverride = new Vector2(1280, 800);
                UseFrameClock(PlayerRunFrame);
                // The old action no longer transports the party through the pilot connector.
                yield return walker.Travel("Nordbogen", CourtLayout.ExitXmm, CourtLayout.ExitZmm, 2);
                Assert.Zero(walker.Deaths);
                Assert.IsFalse(Game.Progression.PilgrimWalk.HasValue);
            }
            finally
            {
                walker.Phone.LiftAll();
                PlayerDevice.Scripted = previousDevice;
                ArenaRuntime.HudScreenOverride = previousScreen;
            }
#else
            typeof(ArenaRuntime).GetMethod("AdvanceCrypt", Flags).Invoke(_runtime, null);
#endif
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

        // The entire four-metre band follows the Core height grid, including the
        // rising steps behind the player and the falling ground ahead. Each box
        // encloses its full bilinear patch. No point samples can hide thin faces.
        private sealed class CourtPathBand331
        {
            readonly Matrix4x4 toLocal;
            readonly long left, near, right, far;
            public readonly Bounds WorldBounds;

            internal CourtPathBand331(Matrix4x4 frame, Vector3 surface)
            {
                toLocal = frame.inverse;
                Vector3 p = toLocal.MultiplyPoint3x4(surface);
                left = Mathf.FloorToInt(p.x * 1000f) - 2000;
                near = Mathf.FloorToInt(p.z * 1000f) - 2000;
                right = Mathf.CeilToInt(p.x * 1000f) + 2000;
                far = Mathf.CeilToInt(p.z * 1000f) + 2000;

                var box = new Bounds(surface + Vector3.up * 1.6f, Vector3.zero);
                for (long x = left; ; x = Next(x, CourtLayout.MinXmm, right))
                {
                    for (long z = near; ; z = Next(z, CourtLayout.MinZmm, far))
                    {
                        var floor = new Vector3(x, CourtLayout.HeightMm(x, z), z) * .001f;
                        box.Encapsulate(frame.MultiplyPoint3x4(floor + Vector3.up * .198f));
                        box.Encapsulate(frame.MultiplyPoint3x4(floor + Vector3.up * 3.002f));
                        if (z == far) break;
                    }
                    if (x == right) break;
                }
                box.Expand(.002f);
                WorldBounds = box;
            }

            // CourtLayout interpolates between the cell centres.
            static long Next(long at, long origin, long limit)
            {
                const long cell = CourtLayout.HeightCellMm;
                long remainder = ((at - origin - cell / 2) % cell + cell) % cell;
                return System.Math.Min(limit, at + cell - remainder);
            }

            internal bool Intersects(Vector3 a, Vector3 b, Vector3 c)
            {
                if (!TriangleIntersectsBounds(a, b, c, WorldBounds)) return false;
                a = toLocal.MultiplyPoint3x4(a);
                b = toLocal.MultiplyPoint3x4(b);
                c = toLocal.MultiplyPoint3x4(c);
                for (long x = left; x < right; )
                {
                    long nextX = Next(x, CourtLayout.MinXmm, right);
                    for (long z = near; z < far; )
                    {
                        long nextZ = Next(z, CourtLayout.MinZmm, far);
                        if (Hits(a, b, c, x, z, nextX, nextZ)) return true;
                        z = nextZ;
                    }
                    x = nextX;
                }
                return false;
            }

            static bool Hits(Vector3 a, Vector3 b, Vector3 c, long x, long z, long x1, long z1)
            {
                if (Mathf.Max(a.x, Mathf.Max(b.x, c.x)) < x * .001f - .0001f ||
                    Mathf.Min(a.x, Mathf.Min(b.x, c.x)) > x1 * .001f + .0001f ||
                    Mathf.Max(a.z, Mathf.Max(b.z, c.z)) < z * .001f - .0001f ||
                    Mathf.Min(a.z, Mathf.Min(b.z, c.z)) > z1 * .001f + .0001f) return false;
                long sw = CourtLayout.HeightMm(x, z), se = CourtLayout.HeightMm(x1, z);
                long nw = CourtLayout.HeightMm(x, z1), ne = CourtLayout.HeightMm(x1, z1);
                long lo = System.Math.Min(System.Math.Min(sw, se), System.Math.Min(nw, ne));
                long hi = System.Math.Max(System.Math.Max(sw, se), System.Math.Max(nw, ne));
                // Outward tolerance for integral height truncation and the world transform.
                var box = new Bounds();
                box.SetMinMax(new Vector3(x * .001f - .0001f, (lo + 198) * .001f, z * .001f - .0001f),
                    new Vector3(x1 * .001f + .0001f, (hi + 3002) * .001f, z1 * .001f + .0001f));
                if (!TriangleIntersectsBounds(a, b, c, box)) return false;
                if (hi - lo <= 2 || (x1 - x <= 8 && z1 - z <= 8)) return true;
                if (x1 - x >= z1 - z)
                {
                    long mid = x + (x1 - x) / 2;
                    return Hits(a, b, c, x, z, mid, z1) || Hits(a, b, c, mid, z, x1, z1);
                }
                long split = z + (z1 - z) / 2;
                return Hits(a, b, c, x, z, x1, split) || Hits(a, b, c, x, split, x1, z1);
            }
        }

        [Test]
        public void Issue331CorridorCatchesLowAndHighObstructionsOnBothSidesOfTheSteps()
        {
            // Gate 24 and its two adjacent walking contacts in court-local millimetres.
            foreach (var frame in new[] { Matrix4x4.identity,
                Matrix4x4.TRS(new Vector3(-94f, 4f, -28f), Quaternion.Euler(0, 90, 0), Vector3.one) })
            {
                Vector3 Point(long x, long z, int clearance) =>
                    frame.MultiplyPoint3x4(new Vector3(x, CourtLayout.HeightMm(x, z) + clearance, z) * .001f);
                var band = new CourtPathBand331(frame, Point(124, -31225, 0));
                bool Hit(long x, long z, int mm) => band.Intersects(Point(x, z, mm),
                    Point(x + 10, z, mm), Point(x, z + 10, mm));
                foreach (long z in new[] { -33085L, -31225L, -29365L })
                {
                    Assert.IsFalse(Hit(124, z, 120), "A correctly seated tread");
                    Assert.IsTrue(Hit(124, z, 200), "Lower boundary");
                    Assert.IsTrue(Hit(124, z, 3000), "Upper boundary");
                    Assert.IsFalse(Hit(124, z, 3050), "Above the band");
                }
                Assert.IsTrue(Hit(2114, -31225, 320), "Near the outer edge");
                Assert.IsFalse(Hit(2150, -31225, 320), "Outside the corridor");
                Assert.IsTrue(band.Intersects(Point(-3000, -31225, 650), Point(3000, -31225, 650),
                    Point(124, -28000, 650)), "Crossing face with all vertices outside");
            }
        }

        private void AssertAschenwachtCorridorClear(string station)
        {
            var found = new System.Collections.Generic.List<string>();
            CollectCourtObstructions(station, found);
            Assert.IsEmpty(found, station + " " + string.Join("; ", found));
        }

        private void CollectCourtObstructions(string station, System.Collections.Generic.List<string> found)
        {
            var hero = Find("Wanderer");
            Assert.IsNotNull(hero, "the real player presentation is present at " + station);
            // The issue's path band is x/z ±2 m and y 0.2–3 m above the walking surface. The Wanderer's origin
            // stands 1.05 m above that surface (the runtime places him at 1.05 + ground), so measure from the surface.
            Vector3 surface = hero.transform.position - Vector3.up * 1.05f;
            Bounds corridor = new Bounds(surface + Vector3.up * 1.6f, new Vector3(4f, 2.8f, 4f));
            CourtPathBand331 band = null;
            if (Game.InCourt)
            {
                var frame = Matrix4x4.identity;
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
                var origin = (Transform)typeof(ArenaRuntime).GetField("_exteriorOrigin", Flags).GetValue(_runtime);
                Assert.IsNotNull(origin, station + " court world origin");
                Assert.IsTrue(hero.transform.IsChildOf(origin), station + " actual player in court frame");
                frame = origin.localToWorldMatrix;
#endif
                band = new CourtPathBand331(frame, surface);
                corridor = band.WorldBounds;
            }
            var blockers = new System.Collections.Generic.List<string>();
            foreach (var renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (renderer.gameObject.scene != _scene || !renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.forceRenderingOff)
                    continue;
                if (IsAschenwachtPathExempt(renderer, hero.transform)) continue;
                if (RendererSurfaceIntersectsCorridor(renderer, corridor, station, band))
                    blockers.Add(RendererHierarchyPath(renderer.transform) + " bounds=" + renderer.bounds);
            }
            if (blockers.Count == 0) return;
            string detail = station + ": active renderer geometry intersects the 4 m-wide, 0.2–3 m-high path corridor. " +
                "Blocking renderer hierarchy (including parent): " + string.Join("; ", blockers);
            TestContext.WriteLine("COURT331 " + detail);
            found.Add(detail);
        }

        private bool RendererSurfaceIntersectsCorridor(Renderer renderer, Bounds corridor, string station, CourtPathBand331 band)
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
                return HorizonAssetIntersectsCorridor(asset, horizon.transform, corridor, station, band);
            }
            var meshFilter = renderer.GetComponent<MeshFilter>();
            if (band != null && renderer is MeshRenderer solid && meshFilter != null && meshFilter.sharedMesh != null)
            {
#if !UNITY_EDITOR
                if (!meshFilter.sharedMesh.isReadable) return true;
#endif
                var mesh = meshFilter.sharedMesh;
                for (int sub = 0; sub < mesh.subMeshCount; ++sub)
                    if (mesh.GetTopology(sub) != MeshTopology.Triangles) return true;
                bool found = false, hit = false;
                ReadRenderedFaces(solid, (a, b, c) =>
                {
                    found = true;
                    if (!hit) hit = band.Intersects(a, b, c);
                });
                return !found || hit;
            }
            if (meshFilter != null && meshFilter.sharedMesh != null && meshFilter.sharedMesh.isReadable)
                return MeshIntersectsCorridor(meshFilter.sharedMesh, renderer.transform, corridor);
            // For unreadable imported renderers, retain the conservative broad-phase bound.
            return true;
        }

        private static bool HorizonAssetIntersectsCorridor(TextAsset asset, Transform transform, Bounds corridor, string station, CourtPathBand331 band)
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
                if (band != null ? band.Intersects(a, b, c) : TriangleIntersectsBounds(a, b, c, corridor)) return true;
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
