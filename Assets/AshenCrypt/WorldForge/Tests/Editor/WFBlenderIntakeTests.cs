using System;
using System.IO;
using System.Linq;
using AshenCrypt.WorldForge.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AshenCrypt.WorldForge.Tests
{
    public class WFBlenderIntakeTests
    {
        [Test]
        public void OnlyCanonicalJobIdsCanSelectPrivatePaths()
        {
            string valid = new string('a', 64);
            Assert.IsTrue(WFBlenderIntake.IsJobId(valid));
            foreach (string value in new[] { null, "", valid.ToUpperInvariant(), valid + "\n", "../" + valid })
                Assert.IsFalse(WFBlenderIntake.IsJobId(value));
            Assert.Throws<ArgumentException>(() => WFBlenderIntake.ImportFbx("../sample"));
            Assert.Throws<ArgumentException>(() => WFBlenderIntake.Retry("../sample"));
        }

        [Test]
        public void SubmitRejectsSidecarGltfAndRelativePathsBeforeStartingTheCli()
        {
            Assert.Throws<ArgumentException>(() => WFBlenderIntake.Submit("/tmp/example.gltf"));
            Assert.Throws<ArgumentException>(() => WFBlenderIntake.Submit("relative.blend"));
        }

        [Test]
        public void ExistingCliJobIsResubmittedWithAnOpaqueSourcePath()
        {
            string source = Environment.GetEnvironmentVariable("WF_BLENDER_TEST_SOURCE");
            string id = Environment.GetEnvironmentVariable("WF_BLENDER_TEST_ID");
            if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(id))
                Assert.Ignore("Set the real job ID and its source to check the native CLI argument boundary.");
            string copy = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") +
                " Entwurf 'ä' & $Blender " + Path.GetExtension(source));
            try
            {
                File.Copy(source, copy);
                Assert.AreEqual(id, WFBlenderIntake.Submit(copy));
            }
            finally { if (File.Exists(copy)) File.Delete(copy); }
        }

        [Test]
        public void ResultNeedsEveryRecordedSidecarAtItsDeclaredSizeAndContainedPath()
        {
            string id = new string('a', 64);
            string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(folder, "textures"));
            try
            {
                var names = new[] {"model.fbx", "model.glb", "model.gltf", "model.bin", "textures/surface.png"};
                var entries = new System.Collections.Generic.List<string>();
                foreach (string name in names)
                {
                    File.WriteAllBytes(Path.Combine(folder, name), new byte[] {1, 2});
                    entries.Add("{\"path\":\"" + name + "\",\"size\":2,\"sha256\":\"" + id + "\"}");
                }
                string json = "{\"schema\":\"worldforge.blender-export.v1\",\"jobId\":\"" + id +
                    "\",\"files\":[" + string.Join(",", entries) + "]}";
                string receipt = Path.Combine(folder, "receipt.json");
                File.WriteAllText(receipt, json);
                Assert.IsTrue(WFBlenderIntake.IsCompleteResult(folder, id));
                string buffer = Path.Combine(folder, "model.bin");
                File.Delete(buffer);
                Assert.IsFalse(WFBlenderIntake.IsCompleteResult(folder, id), "Missing buffer");
                File.WriteAllBytes(buffer, new byte[] {1, 2});
                File.WriteAllBytes(Path.Combine(folder, "textures/surface.png"), new byte[] {1});
                Assert.IsFalse(WFBlenderIntake.IsCompleteResult(folder, id), "Truncated texture");
                File.WriteAllText(receipt, json.Replace("textures/surface.png", "textures/../model.bin"));
                Assert.IsFalse(WFBlenderIntake.IsCompleteResult(folder, id), "Noncanonical relative path");
            }
            finally { Directory.Delete(folder, true); }
        }

        [Test]
        public void DedicatedFailedWorkerJobCanBeRetriedInTheSameQueue()
        {
            string id = Environment.GetEnvironmentVariable("WF_BLENDER_TEST_FAILED_ID");
            if (string.IsNullOrEmpty(id)) Assert.Ignore("Set WF_BLENDER_TEST_FAILED_ID to a disposable failed export.");
            Assert.AreEqual(WFBlenderJobState.Failed, WFBlenderIntake.State(id));
            string error = Path.Combine(WFBlenderIntake.Root, "failed", id, "error.txt");
            var previousFailure = File.GetLastWriteTimeUtc(error);
            Assert.AreEqual(id, WFBlenderIntake.Retry(id));
            var next = WFBlenderIntake.State(id);
            Assert.IsTrue(next == WFBlenderJobState.Queued ||
                next == WFBlenderJobState.Failed && File.GetLastWriteTimeUtc(error) > previousFailure,
                "A successful retry must requeue the same ID or already record a fresh failure.");
        }

        [Test]
        public void GltfBlueMetalAndGreenRoughnessBecomeUnityRedMetalAndAlphaSmoothness()
        {
            var source = new Texture2D(1, 1, TextureFormat.RGBA32, false, true);
            var decoded = new Texture2D(1, 1, TextureFormat.RGBA32, false, true);
            try
            {
                source.SetPixels32(new[] { new Color32(13, 50, 64, 99) });
                source.Apply();
                byte[] png = WFBlenderMaterialBindings.MetallicSmoothnessPng(ImageConversion.EncodeToPNG(source), .5f, .5f);
                Assert.IsTrue(ImageConversion.LoadImage(decoded, png));
                Assert.AreEqual(new Color32(32, 0, 0, 230), decoded.GetPixels32()[0]);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(source);
                UnityEngine.Object.DestroyImmediate(decoded);
            }
        }

        [Serializable] class ComparisonManifest { public string queueRoot; public ModelPair[] models; }
        [Serializable] class ModelPair { public string role, original, variant; }

        [TestCase("waystone", 3, 1)]
        [TestCase("mara-belt", 1, 2)]
        [TestCase("orsel-staff", 1, 1)]
        public void RealAshVariantPreservesMeshesAndChangesBoundMaterials(string role, int meshCount, int materialCount)
        {
            string manifestPath = Environment.GetEnvironmentVariable("WF_ASH_TEST_MANIFEST");
            if (string.IsNullOrEmpty(manifestPath)) Assert.Ignore("Provide the original and derived worker receipts for the three real models.");
            var manifest = JsonUtility.FromJson<ComparisonManifest>(File.ReadAllText(manifestPath));
            Assert.That(Path.IsPathRooted(manifest.queueRoot));
            var pair = manifest.models.Single(entry => entry.role == role);
            Assert.AreNotEqual(pair.original, pair.variant);
            Assert.IsTrue(WFBlenderIntake.IsJobId(pair.original) && WFBlenderIntake.IsJobId(pair.variant));
            string originalFolder = WFBlenderIntake.AssetRoot + "/" + pair.original;
            string variantFolder = WFBlenderIntake.AssetRoot + "/" + pair.variant;
            bool hadOriginal = Directory.Exists(originalFolder), hadVariant = Directory.Exists(variantFolder);
            bool hadRoot = Directory.Exists(WFBlenderIntake.AssetRoot);
            try
            {
                var original = WFBlenderIntake.ImportFbxFromQueue(manifest.queueRoot, pair.original);
                var variant = WFBlenderIntake.ImportFbxFromQueue(manifest.queueRoot, pair.variant);
                var originalMeshes = ImportedMeshes(original);
                var variantMeshes = ImportedMeshes(variant);
                Assert.AreEqual(meshCount, originalMeshes.Length);
                Assert.AreEqual(meshCount, variantMeshes.Length);
                for (int i = 0; i < variantMeshes.Length; i++)
                {
                    Assert.AreEqual(originalMeshes[i].name, variantMeshes[i].name);
                    Assert.AreEqual(originalMeshes[i].vertexCount, variantMeshes[i].vertexCount);
                    Assert.AreEqual(originalMeshes[i].bounds, variantMeshes[i].bounds);
                    Assert.AreEqual(originalMeshes[i].subMeshCount, variantMeshes[i].subMeshCount);
                    for (int j = 0; j < variantMeshes[i].subMeshCount; j++)
                        Assert.AreEqual(originalMeshes[i].GetIndexCount(j), variantMeshes[i].GetIndexCount(j));
                }
                var before = BoundMaterials(original);
                var after = BoundMaterials(variant);
                Assert.AreEqual(materialCount, before.Length);
                Assert.AreEqual(materialCount, after.Length);
                for (int i = 0; i < before.Length; i++)
                {
                    Assert.AreEqual(before[i].name, after[i].name);
                    bool tintChanged = before[i].color != after[i].color;
                    var a = before[i].mainTexture;
                    var b = after[i].mainTexture;
                    Assert.AreEqual(a != null, b != null, before[i].name + " base texture binding");
                    TestContext.WriteLine("ASHEN_PBR_BINDING " + role + " material=" + before[i].name +
                        " before=" + TextureDescription(a) + " after=" + TextureDescription(b));
                    if (role == "waystone" || role == "orsel-staff")
                    {
                        Assert.IsNotNull(a, role + " requires its source albedo on the imported renderer.");
                        Assert.AreEqual("Universal Render Pipeline/Lit", after[i].shader.name);
                        Assert.IsTrue(((TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(b))).sRGBTexture);
                    }
                    if (role == "orsel-staff")
                    {
                        foreach (var property in new[] { "_BumpMap", "_MetallicGlossMap" })
                        {
                            var left = before[i].GetTexture(property);
                            var right = after[i].GetTexture(property);
                            Assert.IsNotNull(left, property + " original bound map");
                            Assert.IsNotNull(right, property + " variant bound map");
                            string leftPath = AssetDatabase.GetAssetPath(left), rightPath = AssetDatabase.GetAssetPath(right);
                            StringAssert.StartsWith(originalFolder + "/", leftPath);
                            StringAssert.StartsWith(variantFolder + "/", rightPath);
                            using (var sha = System.Security.Cryptography.SHA256.Create())
                            using (var leftStream = File.OpenRead(leftPath))
                            using (var rightStream = File.OpenRead(rightPath))
                                CollectionAssert.AreEqual(sha.ComputeHash(leftStream), sha.ComputeHash(rightStream),
                                    property + " map must be preserved across styles.");
                            var mapImporter = (TextureImporter)AssetImporter.GetAtPath(rightPath);
                            Assert.IsFalse(mapImporter.sRGBTexture);
                            Assert.AreEqual(property == "_BumpMap" ? TextureImporterType.NormalMap : TextureImporterType.Default,
                                mapImporter.textureType);
                        }
                    }
                    if (a && b)
                    {
                        Assert.AreEqual(a.width, b.width);
                        Assert.AreEqual(a.height, b.height);
                        var originalPixels = ReadBoundAlbedo(a);
                        var variantPixels = ReadBoundAlbedo(b);
                        int changed = 0, alphaChanged = 0;
                        long brightnessDelta = 0;
                        for (int j = 0; j < originalPixels.Length; j++)
                        {
                            var left = originalPixels[j];
                            var right = variantPixels[j];
                            if (left.r != right.r || left.g != right.g || left.b != right.b) changed++;
                            brightnessDelta += right.r + right.g + right.b - left.r - left.g - left.b;
                            if (left.a != right.a) alphaChanged++;
                        }
                        TestContext.WriteLine("ASHEN_PBR_TEXELS " + role + " changed=" + changed +
                            "/" + originalPixels.Length + " changedAlpha=" + alphaChanged + " brightnessDelta=" + brightnessDelta);
                        Assert.AreEqual(0, alphaChanged, before[i].name + " bound alpha pixels must be preserved.");
                        Assert.Greater(changed, 0, before[i].name + " bound albedo pixels must change.");
                        Assert.Less(brightnessDelta, 0L, before[i].name + " must become darker.");
                    }
                    else Assert.IsTrue(tintChanged, before[i].name + " needs a measurable imported albedo tint difference.");
                }
                string[] BonePaths(GameObject model) => model.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .SelectMany(r => r.bones).Select(bone => bone.name).OrderBy(name => name, StringComparer.Ordinal).ToArray();
                CollectionAssert.AreEqual(BonePaths(original), BonePaths(variant));
                TestContext.WriteLine("ASHEN_PBR_UNITY " + role + " original=" + pair.original + " variant=" +
                    pair.variant + " meshes=" + meshCount + " changedMaterials=" + materialCount);
            }
            finally
            {
                if (!hadOriginal) AssetDatabase.DeleteAsset(originalFolder);
                if (!hadVariant) AssetDatabase.DeleteAsset(variantFolder);
                if (!hadRoot && Directory.Exists(WFBlenderIntake.AssetRoot) &&
                    Directory.GetFileSystemEntries(WFBlenderIntake.AssetRoot).Length == 0)
                    AssetDatabase.DeleteAsset(WFBlenderIntake.AssetRoot);
            }
        }

        static string TextureDescription(Texture texture) => texture
            ? texture.name + "@" + AssetDatabase.GetAssetPath(texture) + "[" + texture.width + "x" + texture.height + "]"
            : "<unbound>";

        static Color32[] ReadBoundAlbedo(Texture texture)
        {
            Assert.AreNotEqual(UnityEngine.Rendering.GraphicsDeviceType.Null, SystemInfo.graphicsDeviceType,
                "This native texture readback requires a graphics device.");
            int width = Math.Min(128, texture.width), height = Math.Min(128, texture.height);
            var previous = RenderTexture.active;
            bool previousWrite = GL.sRGBWrite;
            var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Texture2D sampled = null;
            try
            {
                GL.sRGBWrite = false;
                Graphics.Blit(texture, target);
                RenderTexture.active = target;
                sampled = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
                sampled.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                sampled.Apply(false);
                return sampled.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                GL.sRGBWrite = previousWrite;
                RenderTexture.ReleaseTemporary(target);
                if (sampled) UnityEngine.Object.DestroyImmediate(sampled);
            }
        }

        static Mesh[] ImportedMeshes(GameObject model) =>
            AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(model)).OfType<Mesh>()
                .OrderBy(mesh => mesh.name, StringComparer.Ordinal).ToArray();

        static Material[] BoundMaterials(GameObject model) =>
            model.GetComponentsInChildren<Renderer>(true).SelectMany(renderer => renderer.sharedMaterials)
                .Distinct().OrderBy(material => material.name, StringComparer.Ordinal).ToArray();

        [Test]
        public void RealWorkerFbxEntersManualReviewAndRetainsItsGuid()
        {
            string id = Environment.GetEnvironmentVariable("WF_BLENDER_TEST_ID");
            if (string.IsNullOrEmpty(id)) Assert.Ignore("Set WF_BLENDER_TEST_ID to a completed local Blender export.");
            Assert.IsTrue(WFBlenderIntake.IsJobId(id));
            string folder = "Assets/PrivateArt/WorldForgeBlender/" + id;
            string path = folder + "/model.fbx";
            bool alreadyImported = Directory.Exists(folder);
            bool hadRoot = Directory.Exists("Assets/PrivateArt/WorldForgeBlender");
            try
            {
                Assert.AreEqual(WFBlenderJobState.Ready, WFBlenderIntake.State(id));
                GameObject model = WFBlenderIntake.ImportFbx(id);
                Assert.AreEqual(path, AssetDatabase.GetAssetPath(model));
                Assert.IsTrue(AssetImporter.GetAtPath(path) is ModelImporter);
                Assert.Greater(model.GetComponentsInChildren<Renderer>(true).Length, 0);
                string guid = AssetDatabase.AssetPathToGUID(path);
                Assert.AreEqual(32, guid.Length);
                Assert.AreEqual(WFAssetIntakeKind.ReviewRequired, WFAssetIntakeEvaluator.Assess(model, path).kind);
                WFBlenderIntake.ImportFbx(id);
                Assert.AreEqual(guid, AssetDatabase.AssetPathToGUID(path));
                Assert.IsEmpty(Directory.GetFiles(folder, "*.blend"));
                if (!alreadyImported)
                {
                    // Only exercise the conflict on this test's own import.
                    long size = new FileInfo(path).Length;
                    using (var stream = new FileStream(path, FileMode.Append)) stream.WriteByte(0);
                    Assert.Throws<InvalidDataException>(() => WFBlenderIntake.ImportFbx(id));
                    Assert.AreEqual(size + 1, new FileInfo(path).Length);
                    Assert.AreEqual(guid, AssetDatabase.AssetPathToGUID(path));
                }
                Debug.Log("[WorldForge Blender] Imported real job " + id + " GUID " + guid);
            }
            finally
            {
                if (!alreadyImported) AssetDatabase.DeleteAsset(folder);
                if (!hadRoot && Directory.Exists("Assets/PrivateArt/WorldForgeBlender") &&
                    Directory.GetFileSystemEntries("Assets/PrivateArt/WorldForgeBlender").Length == 0)
                    AssetDatabase.DeleteAsset("Assets/PrivateArt/WorldForgeBlender");
            }
        }
    }
}
