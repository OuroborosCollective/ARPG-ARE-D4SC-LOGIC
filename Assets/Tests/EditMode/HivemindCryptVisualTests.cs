using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AreArpg.EditMode.Tests
{
    /// <summary>
    /// The crypt modules built from the purchased Hivemind "Modular Dungeon" kit (owner decision 2026-12-09). The kit
    /// and the built visuals are private; checks that need them are reported as ignored, never as passed. The rules
    /// for keys, placement and the colour bake run everywhere.
    /// </summary>
    public sealed class HivemindCryptVisualTests
    {
        const string Work = "Assets/PrivateArt/HIVEMIND/CryptBuild/";
        const string NotBuilt = "Requires the purchased Hivemind dungeon kit with built crypt visuals (private, never in the repository)";
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

        static Type Find(string name)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType("AreArpg.EditorTools." + name);
                if (type != null) return type;
            }
            Assert.Fail(name + " is missing");
            return null;
        }

        static Type Kit() { return Find("HivemindCryptArt"); }

        static string[] Keys() { return (string[])Kit().GetMethod("Keys", Any).Invoke(null, null); }

        static bool Owns(Type tool, string key) { return (bool)tool.GetMethod("Owns", Any).Invoke(null, new object[] { key }); }

        static List<string> Built()
        {
            Type kit = Kit();
            var built = Keys().Where(k => Owns(kit, k)).ToList();
            if (built.Count == 0) Assert.Ignore(NotBuilt);
            return built;
        }

        static Mesh MeshOf(string key)
        {
            var prefab = Resources.Load<GameObject>("ARE/Visuals/" + key);
            Assert.IsNotNull(prefab, key + " has no game visual");
            MeshFilter[] filters = prefab.GetComponentsInChildren<MeshFilter>(true);
            Assert.AreEqual(1, filters.Length, key + ": one combined mesh");
            Assert.IsNotNull(filters[0].sharedMesh, key);
            return filters[0].sharedMesh;
        }

        static Bounds Transformed(Bounds local, Matrix4x4 m)
        {
            var b = new Bounds(m.MultiplyPoint3x4(local.min), Vector3.zero);
            for (int i = 0; i < 8; i++)
                b.Encapsulate(m.MultiplyPoint3x4(new Vector3(i % 2 == 0 ? local.min.x : local.max.x, (i / 2) % 2 == 0 ? local.min.y : local.max.y, i / 4 == 0 ? local.min.z : local.max.z)));
            return b;
        }

        [Test]
        public void TheKitBuildsTheCryptModulesAndLeavesLanternAndOssuaryToTheOlderSet()
        {
            var keys = new List<string>(Keys());
            foreach (string key in new[] { "DungeonFloor", "DungeonWall", "DungeonWallB", "DungeonWallC", "DungeonWallD", "DungeonCorner", "DungeonGate",
                         "DungeonPortal", "DungeonShrine", "DungeonProp0", "DungeonProp3", "DungeonProp7", "DungeonProp8", "VaultNiche", "VaultCandles" })
                CollectionAssert.Contains(keys, key);
            // The kit has no hanging lantern and no skull pillar: those stay from the dark fantasy set.
            CollectionAssert.DoesNotContain(keys, "DungeonLantern");
            CollectionAssert.DoesNotContain(keys, "VaultOssuary");
            // DungeonProp2 is also the dropped book of the travellers' rest places (PathDressing.DroppedBook, no
            // fallback): it stays the older set's stone with a book, the kit has no book.
            CollectionAssert.DoesNotContain(keys, "DungeonProp2");
            Assert.AreEqual("DungeonProp2", PathDressing.DroppedBook);
            CollectionAssert.AllItemsAreUnique(keys);
            // Props are numbered without gaps (the crypt counts them from 0 until the first missing one); number 2 is
            // the older set's.
            int props = keys.Count(k => k.StartsWith("DungeonProp", StringComparison.Ordinal));
            for (int i = 0; i <= props; i++)
                if (i != 2) CollectionAssert.Contains(keys, "DungeonProp" + i);
            Assert.IsFalse(Owns(Kit(), "EntryEnemy0"), "Only its own visuals belong to the kit");
        }

        [Test]
        public void OcclusionDarkensTheColourMapButNeverItsAlpha()
        {
            MethodInfo occlude = Kit().GetMethod("Occlude", Any);
            Assert.IsNotNull(occlude, "Occlude(Color, float, float)");
            Func<Color, float, float, Color> o = (c, a, s) => (Color)occlude.Invoke(null, new object[] { c, a, s });
            var white = new Color(1f, 1f, 1f, .4f);
            Color open = o(white, 1f, 1.5f);
            Assert.AreEqual(1f, open.r, .001f, "Open surfaces keep their colour"); Assert.AreEqual(1f, open.b, .001f);
            // The kit's graph multiplies its occlusion (red channel times strength) onto light, i.e. in linear space;
            // the colour map is sRGB, so the bake decodes, multiplies and encodes again.
            Color half = o(white, .5f, 1f);
            Assert.AreEqual(.5f, Mathf.GammaToLinearSpace(half.r), .003f, "Half occlusion halves the linear brightness");
            Assert.AreEqual(.5f, Mathf.GammaToLinearSpace(half.b), .003f);
            Assert.AreEqual(.4f, half.a, .001f, "Alpha is untouched");
            Assert.Greater(o(white, .5f, 1.5f).r, half.r, "Like the kit, a strength above 1 lifts the occlusion");
            var stone = new Color(.6f, .5f, .4f, 1f);
            Color lifted = o(stone, .9f, 3f);
            Assert.AreEqual(stone.r, lifted.r, .003f, "Lifted occlusion is capped at 1: never brighter than the map");
            Color clamped = o(new Color(.8f, .6f, .4f, 1f), -1f, 1f);
            Assert.That(clamped.r, Is.InRange(0f, .8f)); Assert.That(clamped.b, Is.InRange(0f, .4f));
        }

        [Test]
        public void EachCryptDepthTintsTheKitsStoneItsOwnWay()
        {
            // "Crypt material by depth" (2026-11-27): the older set swaps moss, limestone and slate maps; the kit keeps
            // its carved maps and the stone takes the colour of the depth instead.
            MethodInfo tint = typeof(CryptDungeonDressing).GetMethod("KitStoneTint", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(tint, "CryptDungeonDressing.KitStoneTint(int)");
            Func<int, Color> t = d => (Color)tint.Invoke(null, new object[] { d });
            Assert.AreEqual(Color.white, t(0), "Caves and the fixed crypt keep the kit's own colour");
            Color moss = t(1), lime = t(2), slate = t(3);
            Assert.IsTrue(moss.g > moss.r && moss.g > moss.b, "Floor I: mossy stone");
            Assert.IsTrue(lime.r > lime.b, "Floor II: warm limestone");
            Assert.IsTrue(slate.b > slate.r, "Floor III: cold slate");
            foreach (Color c in new[] { moss, lime, slate })
            {
                Assert.AreNotEqual(Color.white, c);
                Assert.That(Mathf.Max(c.r, Mathf.Max(c.g, c.b)), Is.LessThanOrEqualTo(1f), "A tint only darkens the map");
                Assert.AreEqual(1f, c.a);
            }
            CollectionAssert.AllItemsAreUnique(new[] { moss, lime, slate });
        }

        [Test]
        public void TintNeverBrightensTheMapAndIsOpaque()
        {
            MethodInfo tint = Kit().GetMethod("Tint", Any);
            Assert.IsNotNull(tint, "Tint(Color)");
            Func<Color, Color> t = c => (Color)tint.Invoke(null, new object[] { c });
            Assert.AreEqual(new Color(1f, 1f, 1f, 1f), t(new Color(1.4f, 1.41f, 1.5f, 0f)), "The kit's showcase lift would wash the crypt floor out");
            Assert.AreEqual(new Color(.97f, .99f, 1f, 1f), t(new Color(.97f, .99f, 1f, 0f)), "Darker tints stay as the kit set them, made opaque");
        }

        [Test]
        public void PlacementSitsAPartOnTheFaceItIsGiven()
        {
            MethodInfo placement = Kit().GetMethod("Placement", Any);
            Assert.IsNotNull(placement, "Placement(Bounds, Vector3, Vector3, Vector3, int, bool)");
            Func<Bounds, Vector3, Vector3, Vector3, int, bool, Matrix4x4> p = (b, at, e, s, face, top) =>
                (Matrix4x4)placement.Invoke(null, new object[] { b, at, e, s, face, top });
            // The kit's corridor wall: 0.32 m thick, 7.5 m high, 8 m long along z, pivot at one corner.
            var wall = new Bounds(new Vector3(-.16f, 3.75f, 4f), new Vector3(.32f, 7.5f, 8f));
            Bounds w = Transformed(wall, p(wall, Vector3.zero, new Vector3(0f, 90f, 0f), Vector3.one * .5f, 0, false));
            Assert.AreEqual(-2f, w.min.x, .001f); Assert.AreEqual(2f, w.max.x, .001f);
            Assert.AreEqual(0f, w.min.y, .001f); Assert.AreEqual(3.75f, w.max.y, .001f);
            Assert.AreEqual(-.08f, w.min.z, .001f); Assert.AreEqual(.08f, w.max.z, .001f);
            // A moulding whose carved face looks along -z, turned to face the room and laid against the wall front.
            var strip = new Bounds(new Vector3(3.81f, .71f, -.2f), new Vector3(7.63f, 1.43f, .77f));
            Bounds back = Transformed(strip, p(strip, new Vector3(0f, 0f, .08f), new Vector3(0f, 180f, 0f), new Vector3(4f / 7.63f, .5f, .5f), 1, false));
            Assert.AreEqual(.08f, back.min.z, .001f, "Face 1 puts the back on the given plane");
            Assert.AreEqual(4f, back.size.x, .001f); Assert.AreEqual(0f, back.center.x, .001f);
            Bounds front = Transformed(strip, p(strip, new Vector3(0f, 0f, .08f), new Vector3(0f, 180f, 0f), Vector3.one * .5f, 2, false));
            Assert.AreEqual(.08f, front.max.z, .001f, "Face 2 puts the front on the given plane");
            var floor = new Bounds(new Vector3(-4f, .03f, 4f), new Vector3(8f, .08f, 8f));
            Bounds f = Transformed(floor, p(floor, Vector3.zero, Vector3.zero, Vector3.one * .5f, 0, true));
            Assert.AreEqual(0f, f.max.y, .001f, "Top puts the walked surface on the given height");
            Assert.AreEqual(0f, f.center.x, .001f); Assert.AreEqual(0f, f.center.z, .001f); Assert.AreEqual(4f, f.size.x, .001f);
        }

        [Test]
        public void TheKitOwnsAVisualOnlyOnceItsPrefabShowsTheKitMesh()
        {
            // A failed prefab save after the mesh was written must not hand the key to the kit: the older builders would
            // then skip it and never restore it.
            MethodInfo publishes = Kit().GetMethod("Publishes", Any);
            Assert.IsNotNull(publishes, "Publishes(string, GameObject)");
            Func<string, GameObject, bool> p = (key, prefab) => (bool)publishes.Invoke(null, new object[] { key, prefab });
            Assert.IsFalse(p("DungeonWall", null), "No prefab, no claim");
            var host = new GameObject("PublishedProbe");
            var stray = new Mesh { name = "DungeonWall" };
            try
            {
                Assert.IsFalse(p("DungeonWall", host), "A prefab without a mesh is not the kit's");
                host.AddComponent<MeshFilter>().sharedMesh = stray;
                Assert.IsFalse(p("DungeonWall", host), "A prefab showing another mesh is not the kit's, whatever its name");
                var kitMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Work + "Meshes/DungeonWall.asset");
                if (kitMesh == null) Assert.Ignore(NotBuilt);
                host.GetComponent<MeshFilter>().sharedMesh = kitMesh;
                Assert.IsTrue(p("DungeonWall", host), "The prefab showing the kit's own mesh is the kit's");
            }
            finally { UnityEngine.Object.DestroyImmediate(host); UnityEngine.Object.DestroyImmediate(stray); }
        }

        [Test]
        public void TheKitsPropsAreAllPlacedBecauseTheBookPropExists()
        {
            List<string> built = Built();
            // The crypt counts props from 0 to the first missing key: without the older set's DungeonProp2 the kit's
            // props 3 to 8 would never be placed.
            if (built.Any(k => k.StartsWith("DungeonProp", StringComparison.Ordinal) && k != "DungeonProp0" && k != "DungeonProp1"))
                Assert.IsTrue(PassiveArtVisuals.Has("DungeonProp2"), "DungeonProp2 (older set) must exist next to the kit's props");
        }

        [Test]
        public void TheDarkFantasySetLeavesTheKitsVisualsAlone()
        {
            Type older = Find("DarkFantasyCryptArt");
            MethodInfo rebuilds = older.GetMethod("Rebuilds", Any);
            Assert.IsNotNull(rebuilds, "DarkFantasyCryptArt.Rebuilds(string): the rule its Build follows");
            Assert.IsTrue((bool)rebuilds.Invoke(null, new object[] { "DungeonLantern" }), "The lantern stays the older set's to build");
            foreach (string key in Built())
            {
                Assert.IsFalse((bool)rebuilds.Invoke(null, new object[] { key }), key + " is built by the Hivemind kit; rebuilding the older set must skip it");
                Assert.IsFalse(Owns(older, key), key + ": the older set must not claim it either");
            }
        }

        [Test]
        public void EveryKitVisualIsOnePassiveMeshWithProjectMaterials()
        {
            foreach (string key in Built())
            {
                GameObject prefab = Resources.Load<GameObject>("ARE/Visuals/" + key);
                Assert.IsNotNull(prefab, key + " belongs to the kit but has no game visual");
                var host = new GameObject("KitVisualHost");
                try
                {
                    Assert.IsTrue(PassiveArtVisuals.TryBindPrefab(host.transform, prefab), key + " must pass the game's passive-art check");
                    Assert.IsEmpty(host.GetComponentsInChildren<Collider>(true), key + ": no collision, the Core owns movement");
                    Assert.IsEmpty(host.GetComponentsInChildren<Light>(true), key + ": lights are budgeted by the game");
                    Assert.IsEmpty(host.GetComponentsInChildren<ParticleSystem>(true), key + ": flames are drawn by the game");
                    Assert.IsEmpty(host.GetComponentsInChildren<LODGroup>(true), key + ": one chosen detail level, no LOD switching");
                    MeshRenderer[] renderers = host.GetComponentsInChildren<MeshRenderer>(true);
                    Assert.AreEqual(1, renderers.Length, key + ": one renderer");
                    Assert.LessOrEqual(renderers[0].sharedMaterials.Length, 6, key + ": material budget");
                    foreach (Material material in renderers[0].sharedMaterials)
                    {
                        Assert.IsNotNull(material, key);
                        string path = AssetDatabase.GetAssetPath(material);
                        Assert.IsTrue(path.StartsWith(Work, StringComparison.Ordinal) || path.StartsWith("Assets/PrivateArt/DarkFantasy/", StringComparison.Ordinal),
                            key + ": converted material, the kit's files stay untouched (" + path + ")");
                        StringAssert.StartsWith("Universal Render Pipeline/", material.shader.name, key + ": project shader, not the kit's graph");
                        Assert.IsTrue(material.shader.isSupported, key);
                    }
                    Mesh mesh = MeshOf(key);
                    StringAssert.StartsWith(Work, AssetDatabase.GetAssetPath(mesh), key);
                    Assert.IsFalse(mesh.isReadable, key + ": the game never reads vertices, so no second copy ships");
                    Assert.AreEqual(renderers[0].sharedMaterials.Length, mesh.subMeshCount, key + ": one sub-mesh per material");
                    long triangles = 0;
                    for (int part = 0; part < mesh.subMeshCount; part++) triangles += mesh.GetIndexCount(part) / 3;
                    Assert.That(triangles, Is.InRange(1, 12000), key + ": triangle budget of one module");
                }
                finally { UnityEngine.Object.DestroyImmediate(host); }
            }
        }

        [Test]
        public void KitModulesFitTheGridAndShareOneWallHeight()
        {
            List<string> built = Built();
            float tile = CryptDungeonDressing.TileMetres;
            if (built.Contains("DungeonFloor"))
            {
                Bounds floor = MeshOf("DungeonFloor").bounds;
                Assert.AreEqual(tile, floor.size.x, .01f); Assert.AreEqual(tile, floor.size.z, .01f);
                Assert.AreEqual(0f, floor.max.y, .01f, "The walked surface lies at height zero");
                Assert.AreEqual(0f, floor.center.x, .01f); Assert.AreEqual(0f, floor.center.z, .01f);
            }
            float height = -1f; bool relief = false;
            foreach (string key in built.Where(k => k.StartsWith("DungeonWall", StringComparison.Ordinal) || k == "VaultNiche"))
            {
                Bounds wall = MeshOf(key).bounds;
                Assert.AreEqual(tile, wall.size.x, .01f, key + ": a wall closes exactly one tile edge");
                Assert.AreEqual(0f, wall.center.x, .01f, key);
                Assert.AreEqual(0f, wall.min.y, .01f, key + " stands on the floor");
                Assert.GreaterOrEqual(wall.min.z, key == "VaultNiche" ? -.85f : -.45f, key + ": only a niche reaches back into the rock");
                Assert.LessOrEqual(wall.max.z, 1.05f, key + ": relief stays near the wall, off the walked tile");
                Assert.That(wall.max.y, Is.InRange(3.6f, 3.95f), key + ": the kit's corridor wall at half size");
                if (height < 0f) height = wall.max.y;
                Assert.AreEqual(height, wall.max.y, .05f, key + ": walls share one height");
                if (wall.max.z > .5f) relief = true;
            }
            if (built.Contains("DungeonWall"))
                Assert.Less(MeshOf("DungeonWall").bounds.max.z, .5f, "The plain wall of the middle lane carries no relief");
            if (built.Contains("DungeonWallC")) Assert.IsTrue(relief, "At least one decorated wall stands out as a landmark");
            if (built.Contains("DungeonCorner") && height > 0f)
            {
                Bounds corner = MeshOf("DungeonCorner").bounds;
                Assert.GreaterOrEqual(corner.max.y, height - .05f, "A corner pillar is as tall as the walls it joins");
                Assert.LessOrEqual(Mathf.Max(corner.size.x, corner.size.z), 1.4f, "A corner pillar leaves the tile walkable-looking");
                Assert.AreEqual(corner.size.x, corner.size.z, .05f, "Corner pillars stand unturned at every kind of corner: square plan");
            }
            if (built.Contains("DungeonGate"))
            {
                Bounds gate = MeshOf("DungeonGate").bounds;
                Assert.AreEqual(3.9f, gate.size.x, .06f, "The gate fills its passage without being stretched");
                Assert.AreEqual(2.8f, gate.size.y, .06f);
            }
            if (built.Contains("DungeonPortal"))
            {
                bool olderSet = (bool)Find("DarkFantasyCryptArt").GetProperty("Installed", Any).GetValue(null);
                var veil = AssetDatabase.LoadAssetAtPath<Material>("Assets/PrivateArt/DarkFantasy/Materials/PortalVeil.mat");
                if (olderSet)
                {
                    Assert.IsNotNull(veil, "With the dark fantasy pack installed the kit prepares the veil itself");
                    CollectionAssert.Contains(Resources.Load<GameObject>("ARE/Visuals/DungeonPortal").GetComponentInChildren<MeshRenderer>().sharedMaterials, veil,
                        "The passage frame carries the glowing veil whenever it can be built");
                }
                Bounds portal = MeshOf("DungeonPortal").bounds;
                Assert.LessOrEqual(portal.size.x, 3.6f, "The passage frame fits the middle lane");
                Assert.LessOrEqual(portal.size.z, 1.3f, "and stands in front of the end wall");
            }
        }

        [Test]
        public void KitCandlesCarryMarkersForTheGamesOwnFlames()
        {
            List<string> built = Built();
            var wanted = new Dictionary<string, int> { { "DungeonShrine", 3 }, { "DungeonProp3", 3 }, { "VaultCandles", 3 }, { "DungeonWallD", 2 } };
            int checkedVisuals = 0;
            foreach (var pair in wanted)
            {
                if (!built.Contains(pair.Key)) continue;
                checkedVisuals++;
                GameObject prefab = Resources.Load<GameObject>("ARE/Visuals/" + pair.Key);
                Bounds body = MeshOf(pair.Key).bounds;
                Transform[] flames = prefab.GetComponentsInChildren<Transform>(true).Where(t => t.name == CryptDungeonDressing.FlameMarker).ToArray();
                Assert.GreaterOrEqual(flames.Length, pair.Value, pair.Key + ": each candle gets a flame");
                foreach (Transform flame in flames)
                {
                    Vector3 at = flame.localPosition;
                    Assert.Greater(at.y, .05f, pair.Key + ": a flame burns above the floor");
                    Assert.LessOrEqual(at.y, body.max.y + .2f, pair.Key + ": a flame sits on a wick, not in the air");
                    Assert.IsTrue(at.x >= body.min.x - .05f && at.x <= body.max.x + .05f && at.z >= body.min.z - .05f && at.z <= body.max.z + .05f,
                        pair.Key + ": a flame belongs to a candle of the visual");
                }
            }
            if (checkedVisuals == 0) Assert.Ignore(NotBuilt);
            if (built.Contains("DungeonShrine"))
            {
                Bounds body = MeshOf("DungeonShrine").bounds;
                foreach (Transform node in Resources.Load<GameObject>("ARE/Visuals/DungeonShrine").GetComponentsInChildren<Transform>(true))
                    if (node.name == CryptDungeonDressing.FlameMarker)
                        Assert.That(node.localPosition.y, Is.InRange(body.max.y - .5f, body.max.y + .2f), "A shrine flame sits on a candle tip, not in the stone");
            }
        }

        [Test]
        public void StoneUsesAnOccludedCopyOfTheKitsColourMap()
        {
            if (!Built().Contains("DungeonWall")) Assert.Ignore(NotBuilt);
            var renderer = Resources.Load<GameObject>("ARE/Visuals/DungeonWall").GetComponentInChildren<MeshRenderer>();
            bool baked = renderer.sharedMaterials.Any(m => m != null && m.GetTexture("_BaseMap") != null &&
                AssetDatabase.GetAssetPath(m.GetTexture("_BaseMap")).StartsWith(Work + "Textures/", StringComparison.Ordinal));
            Assert.IsTrue(baked, "The kit's crevice shading lives in its ORM map, which URP/Lit does not read: it is baked into a private colour copy");
            // The crypt tints exactly these materials by name for its depths.
            Assert.IsTrue(renderer.sharedMaterials.Any(m => m != null && m.name == CryptDungeonDressing.KitWallStone), "The wall stone carries the name the crypt tints");
            if (Built().Contains("DungeonFloor"))
                Assert.IsTrue(Resources.Load<GameObject>("ARE/Visuals/DungeonFloor").GetComponentInChildren<MeshRenderer>().sharedMaterials
                    .Any(m => m != null && m.name == CryptDungeonDressing.KitFloorStone), "The floor stone carries the name the crypt tints");
            foreach (Material material in renderer.sharedMaterials)
            {
                Assert.LessOrEqual(material.GetFloat("_Smoothness"), .3f, material.name + ": crypt stone stays matt");
                Assert.AreEqual(0f, material.GetFloat("_EnvironmentReflections"), material.name + ": no sky reflections underground");
            }
        }
    }
}
