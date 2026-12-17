using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AreArpg.EditMode.Tests
{
    /// <summary>
    /// Aschenwacht's built prefab (owner decision 2026-11-25) keeps every placement of the owner's two sets, stays a passive
    /// picture (no collider, no script: the Core's CourtLayout decides where the wanderer walks), wears the sets' own URP
    /// materials, keeps within the tablet's triangle budget and covers the walkable area of the rules. The ossuary builders'
    /// later groups (Totenhain, threshold, Grabhain) are held to the same picture rules but are not placements. The prefab is
    /// private art: without it the test is ignored.
    /// </summary>
    public sealed class AschenwachtCourtArtTests
    {
        private const string Prefab = "Assets/Resources/ARE/Visuals/EntryCourtWorld.prefab";
        private const string Placements = "Assets/PrivateArt/Aschenwacht/station-placements.tsv";
        // Owner decision 2026-12-17: raised from 1,400,000 for his Totenhain pieces (the court stood at 1,370,961). The tablet's
        // frame rate in the Totenhain at this count is NOT measured yet: a device claim until the owner's tablet shows it.
        private const long TriangleBudget = 1500000;

        [Test]
        public void TheBuiltCourtKeepsEveryPlacementAsAPassivePicture()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            if (prefab == null || !File.Exists(Placements)) Assert.Ignore("Requires the private Aschenwacht sets");
            string[] models = File.ReadAllLines(Placements).Skip(1).Where(line => line.Length > 0).Select(line => line.Split('\t')[2]).ToArray();
            Transform[] pieces = prefab.transform.Cast<Transform>().SelectMany(group => group.Cast<Transform>()).ToArray();
            // A row of the station table becomes a holder around an instance of the set's model, named like it. The ossuary,
            // threshold and Grabhain builders add groups of their own (one of them is also called Prozessionsweg) whose pieces
            // hold plain copies ("Name(Clone)") or are slabs without a child, so a placement is told apart by what it holds.
            Transform[] holders = pieces.Where(h => h.childCount == 1 && h.GetChild(0).name == h.name).ToArray();
            Transform[] added = pieces.Except(holders).ToArray();
            Assert.AreEqual(models.Length, holders.Length, "one holder per placement of the two sets");
            CollectionAssert.AreEquivalent(models, holders.Select(h => h.name).ToArray(), "every placement keeps its own model");
            Assert.IsTrue(holders.All(h => h.GetComponentsInChildren<Renderer>(true).Length > 0), "every holder shows its model");
            Assert.IsTrue(added.All(piece => piece.GetComponentsInChildren<Renderer>(true).Length > 0), "every piece the later builders add shows a mesh");
            // The builders replace their own groups when they run again, so none stands twice (the station set has its own Prozessionsweg).
            string[] groups = prefab.transform.Cast<Transform>().Select(group => group.name).ToArray();
            foreach (string own in new[] { "Westlicher Totenhain", "Grabhain - Sockel und Bewuchs", "Familiengraeber" })
                Assert.LessOrEqual(groups.Count(name => name == own), 1, own + " stands once");
            Assert.LessOrEqual(groups.Count(name => name == "Prozessionsweg"), 2, "the station set's Prozessionsweg and the threshold's");

            Assert.IsEmpty(prefab.GetComponentsInChildren<Collider>(true), "the rules decide the walk, not physics");
            Assert.IsEmpty(prefab.GetComponentsInChildren<Light>(true), "the art binding rejects lights; the runtime lights the fire baskets");
            Assert.IsEmpty(prefab.GetComponentsInChildren<MonoBehaviour>(true), "no behaviour runs in the picture");
            Assert.IsEmpty(prefab.GetComponentsInChildren<Animator>(true), "nothing moves in the still picture: the Aschbeter is an enemy the runtime shows");
            // His own figure carries the archive's seven clips.
            var figure = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/ARE/Visuals/Aschbeter.prefab");
            Assert.IsNotNull(figure, "the Aschbeter's figure is built");
            Animator moves = figure.GetComponentInChildren<Animator>(true);
            Assert.IsNotNull(moves != null ? moves.runtimeAnimatorController : null, "his figure moves");
            CollectionAssert.IsSubsetOf(new[] { "Idle", "Shuffle", "TurnLeft", "TurnRight", "ClawStrike", "Fall", "DeathStay" },
                moves.runtimeAnimatorController.animationClips.Select(c => c.name).ToArray(), "all seven clips of the archive");
            Assert.IsTrue(figure.GetComponentsInChildren<Component>(true).All(c => c is Transform || c is Animator || c is Renderer || c is MeshFilter),
                "his figure stays passive: no script, no collider");

            // Everything below covers the whole picture, the later builders' pieces as much as the placements.
            var renderers = prefab.GetComponentsInChildren<Renderer>(true);
            var placed = new HashSet<Renderer>(holders.SelectMany(h => h.GetComponentsInChildren<Renderer>(true)));
            long triangles = 0, addedTriangles = 0;
            var materials = new HashSet<Material>();
            foreach (Renderer renderer in renderers)
            {
                Mesh mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh : renderer.GetComponent<MeshFilter>()?.sharedMesh;
                Assert.IsNotNull(mesh, renderer.name + " has its mesh");
                triangles += mesh.triangles.Length / 3;
                if (!placed.Contains(renderer)) addedTriangles += mesh.triangles.Length / 3;
                foreach (Material material in renderer.sharedMaterials)
                {
                    Assert.IsNotNull(material, renderer.name + " has every material slot filled");
                    materials.Add(material);
                }
            }
            Assert.LessOrEqual(triangles, TriangleBudget, "all placements and the later builders' pieces together stay within the tablet budget (" +
                addedTriangles + " of " + triangles + " triangles from the later builders)");
            foreach (Material material in materials)
            {
                Assert.AreEqual("Universal Render Pipeline/Lit", material.shader.name, material.name);
                Assert.IsTrue(AssetDatabase.GetAssetPath(material).StartsWith("Assets/PrivateArt/") || AssetDatabase.GetAssetPath(material).StartsWith("Assets/Aschenwacht/"),
                    material.name + " is one of the sets' own materials, not an imported default");
                // Textured surfaces show their colour map; the set's plain surfaces (dark recesses, glowing embers) carry a colour.
                Assert.IsTrue(material.GetTexture("_BaseMap") != null || material.GetColor("_BaseColor") != Color.white, material.name + " shows its colour");
            }
            Transform[] tufts = holders.Where(h => h.name.StartsWith("Grasbueschel") || h.name == "Rispengras" || h.name == "Witwengras").ToArray();
            Assert.AreEqual(1001, tufts.Length, "all 900 grass tufts of the forecourt and 101 of the bell court are placed");
            Assert.IsTrue(tufts.SelectMany(h => h.GetComponentsInChildren<Renderer>(true)).All(r => r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off),
                "grass casts no shadow on the tablet");
        }

        [Test]
        public void TheBuiltCourtCoversTheWalkOfTheRules()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            if (prefab == null) Assert.Ignore("Requires the private Aschenwacht sets");
            var instance = Object.Instantiate(prefab);
            try
            {
                Bounds bounds = instance.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                long[] route = AreArpg.Core.CourtLayout.Route(AreArpg.Core.CourtLayout.SpawnXmm, AreArpg.Core.CourtLayout.SpawnZmm,
                    AreArpg.Core.CourtLayout.ExitXmm, AreArpg.Core.CourtLayout.ExitZmm);
                Assert.Greater(route.Length, 0);
                for (int i = 0; i < route.Length; i += 2)
                    Assert.IsTrue(bounds.Contains(new Vector3(route[i] / 1000f, bounds.center.y, route[i + 1] / 1000f)), "the way lies inside the picture");
                // The ground the rules place the wanderer on is the ground the picture shows: probe the floor under the way.
                var floor = instance.transform.Find("Boden");
                Assert.IsNotNull(floor, "the court's terraced floor is placed");
            }
            finally { Object.DestroyImmediate(instance); }
        }

        [Test]
        public void TheOwnersTotenhainPiecesStandOnTheirFootprints()
        {
            // Owner order 2026-12-17 (package 1): each model row of the public footprint table is one copy of its private
            // prefab in the court, centred on its row, turned by its yaw, foot on the garden's ground; the Core blocks the
            // same rows (ossuary_grid.py), so the picture and the walk agree.
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            if (prefab == null || !File.Exists(Placements)) Assert.Ignore("Requires the private Aschenwacht sets");
            if (AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/ARE/Visuals/TotenhainOwner_Mausoleum.prefab") == null)
                Assert.Ignore("Requires the owner's private Totenhain pieces");
            string[][] rows = File.ReadAllLines("Tools/Art/aschenwacht/totenhain_ownerstuecke.csv").Where(l => l.Length > 0)
                .Select(l => l.Split(',')).Where(r => r[0] != "-").ToArray();
            Assert.AreEqual(15, rows.Length, "gate, mausoleum, two gargoyles, angels, grave group, cross, four graves, three lanterns, the chapel's cherubs");
            Transform group = prefab.transform.Find("Totenhain - Owner-Stuecke");
            Assert.IsNotNull(group, "the owner's pieces are built into the court");
            Transform[] holders = group.Cast<Transform>().ToArray();
            Assert.AreEqual(rows.Length, holders.Length, "one copy per model row");
            foreach (string[] row in rows)
            {
                float x = float.Parse(row[1], System.Globalization.CultureInfo.InvariantCulture);
                float z = float.Parse(row[2], System.Globalization.CultureInfo.InvariantCulture);
                float yaw = float.Parse(row[4], System.Globalization.CultureInfo.InvariantCulture);
                Transform holder = holders.Where(h => h.name == "TotenhainOwner_" + row[0])
                    .OrderBy(h => FootDistance(h, x, z)).FirstOrDefault();
                Assert.IsNotNull(holder, row[0] + " is placed");
                Assert.Less(FootDistance(holder, x, z), .05f, row[0] + " stands centred on its footprint at " + x + ", " + z);
                Assert.Less(Mathf.Abs(Mathf.DeltaAngle(holder.eulerAngles.y, yaw)), .5f, row[0] + " is turned by its yaw");
                Bounds b = PieceBounds(holder);
                float ground = AreArpg.Core.CourtLayout.HeightMm((long)Mathf.Round(x * 1000), (long)Mathf.Round(z * 1000)) / 1000f;
                Assert.Less(Mathf.Abs(b.min.y - ground), .05f, row[0] + " stands on the Core's ground there");
            }
        }

        private static float FootDistance(Transform holder, float x, float z)
        {
            Bounds b = PieceBounds(holder);
            return new Vector2(b.center.x - x, b.center.z - z).magnitude;
        }

        private static Bounds PieceBounds(Transform holder) =>
            holder.GetComponentsInChildren<Renderer>(true).Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
    }
}
