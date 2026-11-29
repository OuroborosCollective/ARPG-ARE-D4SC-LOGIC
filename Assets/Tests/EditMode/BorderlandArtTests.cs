using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEditor;

namespace AreArpg.EditMode.Tests
{
    public sealed class BorderlandArtTests
    {
        [TestCase("muehle")]
        [TestCase("aschestrasse")]
        public void RoadsideConditionRecipesProjectApprovedPassiveArtFromOneSite(string area)
        {
            Assert.IsTrue(AreArpg.UnityClient.BorderlandArt.TryRoadsideSocket(area, out var socket));
            var primary = new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
            foreach (AreArpg.UnityClient.SiteAppearance state in System.Enum.GetValues(typeof(AreArpg.UnityClient.SiteAppearance)))
            {
                var pieces = new System.Collections.Generic.List<string>();
                void Read(string key, float x, float z, float yaw, float scale)
                {
                    Assert.IsNotNull(AreArpg.UnityClient.BorderlandArt.LoadVisual(key), key);
                    if (pieces.Count == 0) Assert.AreEqual(socket, new Vector2(x, z));
                    pieces.Add(key);
                }
                AreArpg.UnityClient.BorderlandArt.ConditionPieces(state, socket, false, Read);
                Assert.AreEqual(2, pieces.Count);
                Assert.IsTrue(primary.Add(pieces[0]));
                string first = pieces[0];
                pieces.Clear();
                AreArpg.UnityClient.BorderlandArt.ConditionPieces(state, socket, true, Read);
                CollectionAssert.AreEqual(new[]{ first }, pieces);
            }
        }

        [TestCase("aschestrasse")]
        [TestCase("muehle")]
        public void RegionalRecipeRejectsOccupiedSlotsAndReplaysAcrossReload(string area)
        {
            var layout = BuildLayer.Load(area);
            var map = RoadsideVisualRecipe.LoadMap(area);
            int seed = RoadsideVisualRecipe.AuthoredSeed(area);
            var simulation = new ArenaSimulation(17, CharacterProgression.CreateEntryProfile());
            string save = simulation.Progression.SaveString(), source = BuildLayoutRules.ToJson(layout);
            ulong world = simulation.ComputeWorldHash();
            var hashes = new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
            foreach (SiteAppearance state in System.Enum.GetValues(typeof(SiteAppearance)))
            {
                var first = RoadsideVisualRecipe.Bake(layout, map, state, false, seed);
                Assert.Greater(first.pieces.Length, 0, state + "/" + area);
                StringAssert.IsMatch("^[a-f0-9]{64}$", first.inputDigest);
                Assert.IsTrue(hashes.Add(first.overlayDigest));
                var reordered = layout.Clone();
                reordered.pieces.Reverse();
                var reloadedMap = RoadsideVisualRecipe.LoadMap(area);
                var repeat = RoadsideVisualRecipe.Bake(reordered, reloadedMap, state, false, seed);
                Assert.AreEqual(JsonUtility.ToJson(first), JsonUtility.ToJson(repeat));
                Assert.AreNotEqual(first.inputDigest, RoadsideVisualRecipe.Bake(layout,map,state,false,seed+1).inputDigest);
                var blocked = layout.Clone();
                blocked.pieces.Add(new BuildPiece { id = "b9900", key = "RoadStone",
                    x = 0, z = 0, w = 60, d = 60, scale = 1 });
                blocked.revision++;
                var rejected = RoadsideVisualRecipe.Bake(blocked,map,state,false,seed);
                Assert.IsEmpty(rejected.pieces);
                Assert.IsTrue(rejected.rejected.Any(reason => reason.EndsWith(":occupied")), state.ToString());
                Assert.AreNotEqual(first.inputDigest, rejected.inputDigest);
            }
            Assert.AreEqual(source, BuildLayoutRules.ToJson(layout));
            Assert.AreEqual(world, simulation.ComputeWorldHash());
            Assert.AreEqual(save, simulation.Progression.SaveString());
            Assert.IsTrue(CharacterProgression.TryLoad(save, out var restored));
            Assert.AreEqual(save, restored.SaveString());
        }

        /// <summary>A detail part of a regional asset: one draw call with a working material. Returns its triangles.</summary>
        private static int AssertRegionalDetail(Renderer detail, string key)
        {
            Assert.IsNotNull(detail, key + " detail renderer");
            var filter = detail.GetComponent<MeshFilter>();
            Assert.IsNotNull(filter, key + " detail mesh filter");
            var mesh = filter.sharedMesh;
            Assert.IsNotNull(mesh, key + " detail mesh");
            Assert.AreEqual(1, mesh.subMeshCount, key + " detail is one draw call");
            Assert.AreEqual(1, detail.sharedMaterials.Length, key + " detail material count");
            Assert.IsNotNull(detail.sharedMaterial, key + " detail material");
            Assert.IsFalse(ShaderUtil.ShaderHasError(detail.sharedMaterial.shader), key + " detail shader");
            return (int)mesh.GetIndexCount(0) / 3;
        }

        /// <summary>
        /// Triangles of a whole regional asset with its detail parts, by level: close to the camera, in the middle
        /// distance, far away. The reworked props of November 2026 measure up to 6670, 3156 and 448.
        /// </summary>
        private static readonly int[] RegionalTriangleBudget = { 7000, 3500, 500 };

        [TestCase("BloodcapBank")]
        [TestCase("AshPine")]
        [TestCase("StoneOutcrop")]
        [TestCase("TimberHouse")]
        [TestCase("MillWheel")]
        [TestCase("MillHouse")]
        [TestCase("GrainBay")]
        [TestCase("CryptArch")]
        [TestCase("CaveMouth")]
        [TestCase("StoneBridge")]
        [TestCase("WatchPost")]
        [TestCase("RibPillar")]
        [TestCase("Brazier")]
        [TestCase("SupplySack")]
        [TestCase("CoinStack")]
        [TestCase("BrokenCart")]
        [TestCase("Palisade")]
        [TestCase("Waystone")]
        [TestCase("RangedQuiver")]
        [TestCase("ShieldPlate")]
        [TestCase("SwarmSpines")]
        [TestCase("EliteCrest")]
        [TestCase("ShaleLedge")]
        [TestCase("DenLitter")]
        [TestCase("EmberSnag")]
        [TestCase("EmberSedge")]
        public void OriginalRegionalPrefabHasThreeTexturedMobileLods(string key)
        {
            var p = Resources.Load<GameObject>("ARE/Borderland/" + key);
            Assert.IsNotNull(p, key + " needs a published projection prefab");
            var lods = p.GetComponentInChildren<LODGroup>().GetLODs();
            Assert.AreEqual(3, lods.Length, key);
            int previous = int.MaxValue;
            Material palette = null;
            for (int level = 0; level < lods.Length; level++)
            {
                var lod = lods[level];
                // The asset itself is one renderer. Near the camera it may carry up to three detail parts of the
                // region (flames, shale relief, a cooled ember channel); the farthest level is the asset alone.
                Assert.That(lod.renderers.Length, Is.InRange(1, level == lods.Length - 1 ? 1 : 4),
                    "one renderer per visible asset, detail parts only near the camera");
                int details = 0;
                for (int extra = 1; extra < lod.renderers.Length; extra++) details += AssertRegionalDetail(lod.renderers[extra], key);
                var r = lod.renderers[0];
                var m = r.GetComponent<MeshFilter>().sharedMesh;
                Assert.IsNotNull(m);
                Assert.AreEqual(1, m.subMeshCount);
                int tris = (int)m.GetIndexCount(0) / 3;
                Assert.That(tris, Is.InRange(4, 3500));
                Assert.That(tris + details, Is.AtMost(RegionalTriangleBudget[level]), key + " triangles with detail parts at level " + level);
                Assert.Less(tris, previous);
                previous = tris;
                Assert.IsTrue(m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0));
                Assert.IsTrue(m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal));
                Assert.That(r.bounds.min.y, Is.InRange(-0.025f, 0.025f), "authored ground pivot");
                Assert.AreEqual(1, r.sharedMaterials.Length);
                if (palette == null) palette = r.sharedMaterial;
                Assert.AreSame(palette, r.sharedMaterial);
                Assert.IsFalse(ShaderUtil.ShaderHasError(palette.shader));
                if (key == "StoneOutcrop" || key == "ShaleLedge" || key == "CryptArch" || key == "Waystone")
                {
                    Assert.AreEqual("UniversalPipeline", palette.GetTag("RenderPipeline", false));
                    Assert.IsTrue(palette.IsKeywordEnabled("ARE_CLEFT_STONE"), "Exposed stone needs vertical grain and ash on upper faces.");
                    Assert.AreEqual(1024, palette.GetTexture("_Mask").width);
                }
                else
                {
                    StringAssert.StartsWith("Universal Render Pipeline/", palette.shader.name);
                    Assert.IsNotNull(palette.GetTexture("_BaseMap"));
                }
            }
            Assert.IsEmpty(p.GetComponentsInChildren<Light>(true));
            var shape = p.GetComponent<BoxCollider>();
            Assert.IsNotNull(shape, "authoring bounds");
            Assert.IsFalse(shape.enabled, "Core owns movement");
        }
    }
}
