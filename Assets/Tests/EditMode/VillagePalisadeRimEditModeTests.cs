using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace AreArpg.EditMode.Tests
{
    public sealed class VillagePalisadeRimEditModeTests
    {
        // Regression for CodeRabbit #52: a newly created ridge must not survive a failed save.
        // Uses a real Unity AssetDatabase mesh, never the licensed village prefab.
        [Test]
        public void FailedPalisadeSaveRollsBackOnlyNewlyOwnedRidgeAsset()
        {
            string path = "Assets/__ArePalisadeRollback_" + Guid.NewGuid().ToString("N") + ".asset";
            Assert.IsNull(AssetDatabase.LoadMainAssetAtPath(path));
            try
            {
                var editorBuilder = Type.GetType("AreArpg.EditorTools.AreVillagePalisadeBuilder, Assembly-CSharp-Editor");
                Assert.IsNotNull(editorBuilder, "Project editor assembly must load the village builder");
                var method = editorBuilder.GetMethod("RollbackNewRidgeAsset",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                Assert.IsNotNull(method, "Builder must own retry-safe ridge rollback");
                AssetDatabase.CreateAsset(new Mesh(), path);
                method.Invoke(null, new object[] { path, true, false });
                Assert.IsNull(AssetDatabase.LoadMainAssetAtPath(path),
                    "A failed prefab save must not strand an unowned ridge");

                AssetDatabase.CreateAsset(new Mesh(), path);
                method.Invoke(null, new object[] { path, false, false });
                Assert.IsNotNull(AssetDatabase.LoadMainAssetAtPath(path),
                    "Never delete an asset not created by this invocation");
                method.Invoke(null, new object[] { path, true, true });
                Assert.IsNotNull(AssetDatabase.LoadMainAssetAtPath(path),
                    "A successful prefab save must retain its referenced asset");
            }
            finally { AssetDatabase.DeleteAsset(path); }
        }

        [Test]
        public void OwnedWoodenVillageWallForestAndRollingHorizonUseRealPassiveArt()
        {
            // Skipped only where the file is not there at all; a file that does not import fails in the test itself.
                if (!System.IO.File.Exists("Assets/Resources/ARE/Visuals/EntryVillageWorld.prefab") &&
                string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("ARE_REQUIRE_PRIVATE_ART")))
                Assert.Ignore("Requires the private village art EntryVillageWorld");
            const string prefabPath = "Assets/Resources/ARE/Visuals/EntryVillageWorld.prefab";
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.IsNotNull(source, "Never replace the original private authored village");
            var copy = UnityEngine.Object.Instantiate(source);
            try
            {
                var hero = copy.transform.Find("VillageHeroPass1");
                var approach = copy.transform.Find("VillageApproachPass1");
                Assert.IsNotNull(hero);
                Assert.AreEqual(8, hero.childCount);
                Assert.IsNotNull(approach);
                Assert.AreEqual(1, approach.childCount);
                var wall = copy.transform.Find("VillagePalisadeRimPass1");
                Assert.IsNotNull(wall, "Missing ring of wooden perimeter walls");
                Assert.AreEqual(5, wall.childCount, "West/east/south and two north gate shoulders");
                string[] segments = { "WestWall", "EastWall", "SouthWall", "NorthWestWall", "NorthEastWall" };
                foreach (string id in segments)
                {
                    var side = wall.Find(id);
                    Assert.IsNotNull(side, "Missing original wood fence section " + id);
                    Assert.Greater(side.childCount, 0);
                    foreach (var mr in side.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        Assert.IsNotNull(mr.sharedMaterial);
                        Assert.IsNotNull(mr.sharedMaterial.mainTexture, "Use real Viking wood-fence albedo");
                        Assert.AreEqual(ShadowCastingMode.Off, mr.shadowCastingMode, "Distant wall casts no mobile shadow map");
                    }
                }
                Assert.IsEmpty(wall.GetComponentsInChildren<Collider>(true));
                Assert.IsEmpty(wall.GetComponentsInChildren<MonoBehaviour>(true));
                Assert.IsEmpty(wall.GetComponentsInChildren<Light>(true));

                var trees = copy.transform.Find("VillageForestBehindPalisadePass1");
                Assert.IsNotNull(trees, "No forest behind the palisade");
                Assert.AreEqual(22, trees.childCount, "Curated fixed layout, no unbounded scattering");
                Assert.IsEmpty(trees.GetComponentsInChildren<Collider>(true));
                Assert.IsEmpty(trees.GetComponentsInChildren<MonoBehaviour>(true));
                Assert.IsEmpty(trees.GetComponentsInChildren<Light>(true));
                Assert.IsEmpty(trees.GetComponentsInChildren<LODGroup>(true));
                int woodRenderers=0, treeRenderers=0, tris=0;
                foreach (var r in wall.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var f=r.GetComponent<MeshFilter>();
                    Assert.IsNotNull(f?.sharedMesh);
                    woodRenderers++;
                    tris += f.sharedMesh.triangles.Length/3;
                }
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (Transform t in trees)
                {
                    Assert.IsTrue(seen.Add(t.name));
                    var renders=t.GetComponentsInChildren<MeshRenderer>(true);
                    Assert.Greater(renders.Length, 0, "Each tree must be real imported mesh art");
                    foreach(var mr in renders)
                    {
                        var f=mr.GetComponent<MeshFilter>();
                        Assert.IsNotNull(f?.sharedMesh);
                        Assert.IsNotNull(mr.sharedMaterial);
                        Assert.AreEqual(ShadowCastingMode.Off, mr.shadowCastingMode);
                        treeRenderers++;
                        tris += f.sharedMesh.triangles.Length/3;
                    }
                }
                Assert.That(woodRenderers, Is.InRange(35, 90), "Bound wooden perimeter draw calls");
                Assert.That(treeRenderers, Is.InRange(22, 110), "Bound imported tree draw calls");
                Assert.LessOrEqual(tris, 650000, "Do not blow the Android geometry budget");

                var ridge=copy.transform.Find("VillageRollingHorizonPass1");
                Assert.IsNotNull(ridge, "Straight ground horizon not yet concealed");
                var ridgeFilters=ridge.GetComponentsInChildren<MeshFilter>(true);
                Assert.AreEqual(1, ridgeFilters.Length, "Single batched, non-colliding earth ridge");
                Assert.Greater(ridgeFilters[0].sharedMesh.vertexCount, 100);
                Assert.IsEmpty(ridge.GetComponentsInChildren<Collider>(true));
                Assert.IsEmpty(ridge.GetComponentsInChildren<MonoBehaviour>(true));
                var ridgeRenderer=ridge.GetComponentInChildren<MeshRenderer>(true);
                Assert.IsNotNull(ridgeRenderer);
                var originalMaterial = ridgeRenderer.sharedMaterial;
                var originalMesh = ridgeFilters[0].sharedMesh;
                var authoredMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/ARE/Borderland/AshSnow.mat");
                var authoredShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/BorderlandGround.shader");
                var authoredMask = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/AshenCrypt/BorderlandArt/AshSnowMask.png");
                var authoredMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Resources/ARE/Visuals/Village/VillageRollingRidge.asset");
                Assert.IsNotNull(authoredMaterial, "Original authored ash-horizon material must exist");
                Assert.IsNotNull(authoredShader, "Original ash-horizon shader must exist");
                Assert.IsNotNull(authoredMask, "Original ash-horizon channel mask must exist");
                var eastSlope = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/PrivateArt/RegionaleBaukunst/Osthang-Aschengrenze.asset");
                Assert.IsTrue(authoredMesh != null || eastSlope != null, "An authored horizon must exist: the rolling ridge or the east slope of the rebuilt Aschengrenze");
                Assert.AreSame(authoredMaterial, originalMaterial, "Keep the canonical authored horizon material");
                Assert.AreSame(authoredShader, originalMaterial.shader);
                Assert.IsTrue(authoredShader.isSupported);
                Assert.AreSame(authoredMask, originalMaterial.GetTexture("_Mask"),
                    "The ash horizon must use its exact original channel mask, not an albedo alias");
                Assert.IsFalse(originalMaterial.IsKeywordEnabled("ARE_VILLAGE_EARTH"));
                Assert.IsFalse(originalMaterial.IsKeywordEnabled("ARE_CLEFT_STONE"));
                // The rebuilt Aschengrenze replaced the rolling ridge of visual pass 1 with its east slope; both are authored horizons.
                Assert.IsTrue((authoredMesh != null && originalMesh == authoredMesh) || (eastSlope != null && originalMesh == eastSlope),
                    "Keep an authored horizon: the original rolling ridge or the east slope asset of the rebuilt Aschengrenze, not " + originalMesh.name);

                var editorBuilder = Type.GetType("AreArpg.EditorTools.AreVillagePalisadeBuilder, Assembly-CSharp-Editor");
                Assert.IsNotNull(editorBuilder);
                var validate = editorBuilder.GetMethod("ValidateExisting",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                Assert.IsNotNull(validate);
                object[] perimeter = { wall, trees, ridge };
                Assert.DoesNotThrow(() => validate.Invoke(null, perimeter),
                    "The actual authored perimeter must satisfy the production reuse contract");

                // This transient counterprobe never edits a material asset or the source prefab.
                var missingMask = new Material(originalMaterial);
                try
                {
                    ridgeRenderer.sharedMaterial = missingMask;
                    Assert.DoesNotThrow(() => validate.Invoke(null, perimeter),
                        "An intact copy must pass before changing only its mask binding");
                    missingMask.SetTexture("_Mask", null);
                    Assert.IsNull(missingMask.GetTexture("_Mask"));
                    var failure = Assert.Throws<System.Reflection.TargetInvocationException>(
                        () => validate.Invoke(null, perimeter));
                    Assert.IsInstanceOf<InvalidOperationException>(failure.InnerException);
                    Assert.AreEqual("Reviewed horizon ash mask missing or changed.", failure.InnerException.Message);
                }
                finally
                {
                    ridgeRenderer.sharedMaterial = originalMaterial;
                    UnityEngine.Object.DestroyImmediate(missingMask);
                }
                Assert.AreSame(authoredMaterial, ridgeRenderer.sharedMaterial);
                Assert.AreSame(authoredMask, originalMaterial.GetTexture("_Mask"),
                    "The actual material must retain its original channel mask after the counterprobe");
                Assert.AreSame(originalMesh, ridgeFilters[0].sharedMesh, "The counterprobe leaves the horizon geometry as it found it");
                Assert.DoesNotThrow(() => validate.Invoke(null, perimeter),
                    "The restored actual perimeter must still satisfy the production reuse contract");
            }
            finally { UnityEngine.Object.DestroyImmediate(copy); }
        }
    }
}
