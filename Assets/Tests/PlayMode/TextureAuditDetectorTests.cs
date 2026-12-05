using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// The texture audit's own detectors on synthetic textures and meshes: they must let a detailed surface pass and
    /// catch flat colours, upscaled (washed-out) textures, quiet textures, stretched textures and low-poly shapes.
    /// </summary>
    [Category("Presentation")]
    public sealed class TextureAuditDetectorTests
    {
        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();

        [TearDown]
        public void Clean()
        {
            foreach (var o in _made) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _made.Clear();
        }

        /// <summary>Natural-looking detail: equal energy in every octave, deterministic.</summary>
        private static float[] PinkNoise(int size, int seed, float contrast = .12f)
        {
            var random = new System.Random(seed);
            var image = new float[size * size];
            for (int s = 4; s <= size; s *= 2)
            {
                var layer = new float[s * s];
                for (int i = 0; i < layer.Length; i++) layer[i] = (float)random.NextDouble() - .5f;
                for (int l = s; l < size; l *= 2) layer = TextureAudit.Double(layer, l, l);
                for (int i = 0; i < image.Length; i++) image[i] += layer[i];
            }
            return Normalise(image, contrast);
        }

        private static float[] Normalise(float[] image, float contrast)
        {
            double mean = image.Average(), deviation = Math.Sqrt(image.Select(v => (v - mean) * (v - mean)).Average());
            for (int i = 0; i < image.Length; i++) image[i] = Mathf.Clamp01(.5f + (float)((image[i] - mean) / deviation) * contrast);
            return image;
        }

        private Texture2D Texture(float[] luminance, int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, false) { name = "AuditTestTexture", wrapMode = TextureWrapMode.Repeat };
            var pixels = new Color32[luminance.Length];
            for (int i = 0; i < pixels.Length; i++) { byte v = (byte)Mathf.RoundToInt(luminance[i] * 255f); pixels[i] = new Color32(v, v, v, 255); }
            texture.SetPixels32(pixels);
            texture.Apply(false, true); // not readable afterwards, like an imported texture
            _made.Add(texture);
            return texture;
        }

        [Test]
        public void DetailedTextureKeepsItsFullResolution()
        {
            TextureContent content = TextureAudit.Analyse(PinkNoise(256, 1), 256, 256);
            Assert.AreEqual(256, content.EffectiveSize);
            Assert.AreEqual(.12f, content.Contrast, .01f);
            Assert.IsEmpty(TextureAudit.TextureFaults(content, 1f, -1f, SurfaceTier.Far));
        }

        [Test]
        public void UpscaledTextureIsWashedOut()
        {
            float[] small = PinkNoise(32, 2);
            int size = 32;
            while (size < 256) { small = TextureAudit.Double(small, size, size); size *= 2; }
            TextureContent content = TextureAudit.Analyse(small, 256, 256);
            Assert.LessOrEqual(content.EffectiveSize, 64, "a 32 px texture blown up to 256 px only carries 32 px of detail");
            Assert.That(TextureAudit.TextureFaults(content, 1f, -1f, SurfaceTier.Far), Has.Some.StartsWith("verwaschen"));
        }

        [Test]
        public void FourTimesUpscaledTextureReadsAsItsTrueSize()
        {
            float[] image = PinkNoise(128, 14);
            for (int size = 128; size < 512; size *= 2) image = TextureAudit.Double(image, size, size);
            Assert.LessOrEqual(TextureAudit.Analyse(image, 512, 512).EffectiveSize, 128, "128 px of detail stored at 512 px");
        }

        [Test]
        public void AtlasIslandsOnADarkGroundKeepTheirDetail()
        {
            // Prop atlases: detailed islands on black padding. The island-to-ground contrast must not hide the detail inside.
            var atlas = new float[256 * 256];
            float[] detail = PinkNoise(256, 19, .1f);
            for (int y = 0; y < 256; y++)
                for (int x = 0; x < 256; x++)
                    if ((x % 128) is > 16 and < 112 && (y % 128) is > 16 and < 112) atlas[y * 256 + x] = detail[y * 256 + x];
            Assert.GreaterOrEqual(TextureAudit.Analyse(atlas, 256, 256).EffectiveSize, 256);
        }

        [Test]
        public void ReducedReadbackDoesNotInflateTheDetail()
        {
            // A 2048 texture is analysed at 1024; detail found below that size must not be doubled again.
            float[] image = PinkNoise(256, 15);
            for (int size = 256; size < 2048; size *= 2) image = TextureAudit.Double(image, size, size);
            TextureContent content = TextureAudit.Measure(Texture(image, 2048));
            Assert.AreEqual(2048, content.Width);
            Assert.LessOrEqual(content.EffectiveSize, 256);
        }

        [Test]
        public void OddSizedSmoothTexturesAreMeasuredNotWaivedThrough()
        {
            // 513 px cannot be halved; it must still be measured, not credited with full detail.
            var ramp = new float[513 * 513];
            for (int y = 0; y < 513; y++) for (int x = 0; x < 513; x++) ramp[y * 513 + x] = .3f + .4f * x / 512f;
            TextureContent content = TextureAudit.Analyse(ramp, 513, 513);
            Assert.Less(content.EffectiveSize, 256);
            Assert.That(TextureAudit.TextureFaults(content, 1f, -1f, SurfaceTier.Side), Has.Some.StartsWith("verwaschen"));
        }

        [Test]
        public void MeasuredZeroDensityIsStretchedNotUnknown()
        {
            TextureContent sharp = TextureAudit.Analyse(PinkNoise(256, 20), 256, 256);
            sharp.Width = sharp.Height = 1024; sharp.EffectiveSize = 1024;
            Assert.That(TextureAudit.TextureFaults(sharp, 1f, 0f, SurfaceTier.Main), Has.Some.StartsWith("gestreckt: 0 px/m"));
            Assert.IsEmpty(TextureAudit.TextureFaults(sharp, 1f, -1f, SurfaceTier.Main), "no UVs: the density stays unknown");
            var grid = WalkGrid.Build((x, z) => true, Rect.MinMaxRect(-10f, -10f, 10f, 10f), 0, 0, new[] { (0L, 4000L) });
            var finding = TextureAuditScene.Judge(Floor(Texture(PinkNoise(1024, 21), 1024), new Vector2(0f, 4f)).GetComponent<Renderer>(), grid).Single();
            Assert.That(finding.Faults, Has.Some.StartsWith("gestreckt: 0 px/m"), "tiling (0, 4) collapses one axis");
        }

        [Test]
        public void PropertyBlockTintCounts()
        {
            var grid = WalkGrid.Build((x, z) => true, Rect.MinMaxRect(-10f, -10f, 10f, 10f), 0, 0, new[] { (0L, 4000L) });
            GameObject floor = Floor(Texture(PinkNoise(1024, 22), 1024), new Vector2(4f, 4f));
            Assert.IsEmpty(TextureAuditScene.Judge(floor.GetComponent<Renderer>(), grid).Single().Faults);
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", new Color(.02f, .02f, .02f));
            floor.GetComponent<Renderer>().SetPropertyBlock(block);
            Assert.That(TextureAuditScene.Judge(floor.GetComponent<Renderer>(), grid).Single().Faults, Has.Some.StartsWith("strukturlos: zu dunkel"));
        }

        [Test]
        public void ExitsOutOfReachAreReported()
        {
            var grid = WalkGrid.Build(Corridor, Rect.MinMaxRect(-20f, -5f, 40f, 35f), 0, 1000, new[] { (0L, 29000L), (30000L, 30000L) });
            Assert.AreEqual(1, grid.ResolvedExits.Count);
            CollectionAssert.AreEqual(new[] { (30000L, 30000L) }, grid.UnresolvedExits, "an exit inside rock is listed, not dropped");
        }

        [Test]
        public void RouteShortcutsTestEveryCrossedCell()
        {
            // From (0,2) to (1,0) the line clips cell (0,1); a half-metre sampler steps over it.
            CollectionAssert.Contains(WalkGrid.Crossed(0, 2, 1, 0), (0, 1));
            CollectionAssert.Contains(WalkGrid.Crossed(0, 0, 2, 2), (1, 0), "through a corner both side cells count");
            CollectionAssert.AreEquivalent(new[] { (0, 0), (1, 0), (2, 0), (3, 0) }, WalkGrid.Crossed(0, 0, 3, 0));
        }

        // The next four cases come from CodeRabbit's review of PR #230, adapted to this audit's API.
        [Test]
        public void CollapsedSubmeshUvsDoNotBorrowDensityFromOtherSlots()
        {
            var grid = WalkGrid.Build((x, z) => true, Rect.MinMaxRect(-10f, -10f, 10f, 10f), 0, 0, new[] { (0L, 4000L) });
            var obj = Authored("AuditTwoSlots", new[] { Vector3.zero, Vector3.forward, Vector3.right, new Vector3(4f, 0f, 4f), Vector3.forward }, new[] { 0, 1, 2 });
            var mesh = obj.GetComponent<MeshFilter>().sharedMesh;
            mesh.subMeshCount = 2;
            mesh.uv = new[] { Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one, Vector2.up };
            mesh.SetTriangles(new[] { 2, 4, 3 }, 1);
            var material = Floor(Texture(PinkNoise(1024, 23), 1024), Vector2.one).GetComponent<Renderer>().sharedMaterial;
            var renderer = obj.GetComponent<Renderer>();
            renderer.sharedMaterials = new[] { material, material };
            var findings = TextureAuditScene.Judge(renderer, grid);
            Assert.That(findings[0].Faults, Has.Some.StartsWith("gestreckt: 0"), "the slot whose UVs collapse to a point");
            Assert.That(findings[1].Faults, Has.None.StartsWith("gestreckt"));
        }

        [Test]
        public void OnlyActiveDetailWithRealStructureOffsetsStretching()
        {
            var grid = WalkGrid.Build((x, z) => true, Rect.MinMaxRect(-10f, -10f, 10f, 10f), 0, 0, new[] { (0L, 4000L) });
            var renderer = Floor(Texture(PinkNoise(1024, 24), 1024), Vector2.one).GetComponent<Renderer>();
            var material = renderer.sharedMaterial;
            material.SetTextureScale("_DetailAlbedoMap", new Vector2(16f, 16f));
            material.SetTexture("_DetailAlbedoMap", Texture(PinkNoise(256, 25, .1f), 256));
            Assert.That(TextureAuditScene.Judge(renderer, grid).Single().Faults, Has.Some.StartsWith("gestreckt"), "inactive without _DETAIL_MULX2");
            material.EnableKeyword("_DETAIL_MULX2");
            Assert.That(TextureAuditScene.Judge(renderer, grid).Single().Faults, Has.None.StartsWith("gestreckt"));
            material.SetTexture("_DetailAlbedoMap", Texture(Enumerable.Repeat(.5f, 64 * 64).ToArray(), 64));
            Assert.That(TextureAuditScene.Judge(renderer, grid).Single().Faults, Has.Some.StartsWith("gestreckt"), "a flat detail map adds nothing");
        }

        [Test]
        public void UnreadableAuthoredGeometryHasAnExplicitVerdict()
        {
            var shape = new MeshShape { WorldSize = Vector3.one };
            Assert.That(TextureAudit.GeometryFault(shape, SurfaceTier.Side), Does.Contain("nicht prüfbar"));
        }

        [Test]
        public void SharpNormalMapDoesNotHideBlurredColour()
        {
            var colour = new TextureContent { Width = 256, Height = 256, EffectiveSize = 32, Read = true, MeanLuminance = .5f };
            var relief = new TextureContent { Width = 256, Height = 256, EffectiveSize = 256, Read = true, Contrast = .1f };
            Assert.That(TextureAudit.TextureFaults(colour, 1f, 32f, SurfaceTier.Far, relief).Single(), Does.StartWith("verwaschen"));
        }

        [Test]
        public void FlatAndQuietTexturesAreStructureless()
        {
            var flat = TextureAudit.Analyse(Enumerable.Repeat(.4f, 64 * 64).ToArray(), 64, 64);
            Assert.AreEqual(0f, flat.Contrast, 1e-5f);
            Assert.That(TextureAudit.TextureFaults(flat, 1f, -1f, SurfaceTier.Far), Has.Some.StartsWith("strukturlos"));
            var quiet = TextureAudit.Analyse(PinkNoise(256, 3, .01f), 256, 256);
            Assert.That(TextureAudit.TextureFaults(quiet, 1f, -1f, SurfaceTier.Far), Has.Some.StartsWith("strukturlos"));
            var dark = TextureAudit.Analyse(PinkNoise(256, 4), 256, 256);
            Assert.That(TextureAudit.TextureFaults(dark, .03f, -1f, SurfaceTier.Far), Has.Some.StartsWith("strukturlos"),
                "a near-black tint hides the texture's structure");
            Assert.IsEmpty(TextureAudit.TextureFaults(dark, .3f, -1f, SurfaceTier.Far), "a dark but visible material keeps its relative structure");
        }

        [Test]
        public void ReliefInTheNormalMapCountsAsStructure()
        {
            TextureContent smooth = TextureAudit.Analyse(PinkNoise(256, 9, .01f), 256, 256);
            Assert.That(TextureAudit.TextureFaults(smooth, 1f, -1f, SurfaceTier.Far), Has.Some.StartsWith("strukturlos"));
            // Normal maps are measured on their green (Y slope) channel, read linear.
            float[] slopes = PinkNoise(256, 10, .1f);
            var relief = TextureAudit.Measure(Texture(slopes, 256), false, true);
            Assert.IsTrue(relief.Read);
            Assert.Greater(relief.Contrast * TextureAudit.ReliefLight, TextureAudit.MinimumContrast);
            Assert.IsEmpty(TextureAudit.TextureFaults(smooth, 1f, -1f, SurfaceTier.Far, relief), "smooth stone with real relief is not flat");
            var flatNormal = TextureAudit.Measure(Texture(Enumerable.Repeat(.5f, 64 * 64).ToArray(), 64), false, true);
            Assert.That(TextureAudit.TextureFaults(smooth, 1f, -1f, SurfaceTier.Far, flatNormal), Has.Some.StartsWith("strukturlos"), "a flat normal map adds nothing");
            // Mild colour and mild relief add up: 0.06 colour contrast with a 0.025 slope deviation (0.04 lit) gives 0.072.
            TextureContent mild = TextureAudit.Analyse(PinkNoise(256, 11, .03f), 256, 256);
            var mildRelief = TextureAudit.Measure(Texture(PinkNoise(256, 12, .025f), 256), false, true);
            Assert.That(TextureAudit.TextureFaults(mild, 1f, -1f, SurfaceTier.Far, mildRelief), Has.Some.StartsWith("strukturlos"));
            var fairRelief = TextureAudit.Measure(Texture(PinkNoise(256, 13, .05f), 256), false, true);
            Assert.IsEmpty(TextureAudit.TextureFaults(mild, 1f, -1f, SurfaceTier.Far, fairRelief), "0.06 colour with 0.08 lit relief reads as structure");
        }

        [Test]
        public void CutOutSilhouettesAreStructure()
        {
            // A leaf card: one flat colour, the shape lies in the alpha channel.
            var texture = new Texture2D(128, 128, TextureFormat.RGBA32, false, false);
            var pixels = new Color32[128 * 128];
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 128; x++)
                    pixels[y * 128 + x] = new Color32(90, 120, 60, (byte)((x / 3 + y / 5) % 4 == 0 ? 255 : 0));
            texture.SetPixels32(pixels); texture.Apply(false, true); _made.Add(texture);
            TextureContent card = TextureAudit.Measure(texture, true);
            Assert.Greater(TextureAudit.RelativeContrast(card), TextureAudit.MinimumContrast, "the cut edges carry the structure");
            Assert.GreaterOrEqual(card.EffectiveSize, 64);
        }

        [Test]
        public void TextureSmallerThanItsTierFails()
        {
            TextureContent content = TextureAudit.Analyse(PinkNoise(512, 5), 512, 512);
            Assert.IsEmpty(TextureAudit.TextureFaults(content, 1f, -1f, SurfaceTier.Side));
            Assert.That(TextureAudit.TextureFaults(content, 1f, -1f, SurfaceTier.Main), Has.Some.StartsWith("Textur zu klein"));
        }

        [Test]
        public void GpuReadbackKeepsSrgbValuesOfNonReadableTextures()
        {
            Texture2D grey = Texture(Enumerable.Repeat(128f / 255f, 16 * 16).ToArray(), 16);
            TextureContent measured = TextureAudit.Measure(grey);
            Assert.IsTrue(measured.Read);
            Assert.AreEqual(128f / 255f, measured.MeanLuminance, .03f, "read back as stored, without a second gamma conversion");
            var checker = new float[64 * 64];
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) checker[y * 64 + x] = ((x / 8 + y / 8) & 1) == 0 ? 0f : 1f;
            TextureContent board = TextureAudit.Measure(Texture(checker, 64));
            Assert.AreEqual(64, board.Width);
            Assert.AreEqual(.5f, board.Contrast, .03f, "a 1:1 copy does not blend neighbouring texels");
            TextureContent noise = TextureAudit.Measure(Texture(PinkNoise(256, 8), 256));
            Assert.AreEqual(256, noise.EffectiveSize, "the GPU copy keeps the finest octave");
        }

        [Test]
        public void TierFollowsTheOwnersRule()
        {
            Assert.AreEqual(SurfaceTier.Far, TextureAudit.Classify(20f, 25f, 6f, false), "out of reach");
            Assert.AreEqual(SurfaceTier.Main, TextureAudit.Classify(.5f, 1f, 6f, false), "a wall at the main route");
            Assert.AreEqual(SurfaceTier.Side, TextureAudit.Classify(.5f, 12f, 6f, false), "a wall at a side way");
            Assert.AreEqual(SurfaceTier.Side, TextureAudit.Classify(.5f, 1f, .8f, false), "a crate is a small thing");
            Assert.AreEqual(SurfaceTier.Main, TextureAudit.Classify(30f, 30f, .3f, true), "people and creatures are always central");
            Assert.AreEqual(SurfaceTier.Far, TextureAudit.Classify(20f, 25f, .8f, false), "distance wins: a crate out of reach may keep 256²");
            Assert.AreEqual(1, TextureAudit.Analyse(new[] { 0f, 1f, 1f, 0f }, 2, 2).EffectiveSize, "nothing measurable, no detail credited");
        }

        private GameObject Primitive(PrimitiveType type, Vector3 scale)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.transform.localScale = scale;
            _made.Add(go);
            return go;
        }

        private static MeshShape ShapeOf(GameObject go)
        {
            var renderer = go.GetComponent<Renderer>();
            return TextureAudit.Shape(go.GetComponent<MeshFilter>().sharedMesh, go.transform, renderer.bounds);
        }

        [Test]
        public void BuiltInPrimitivesArePlaceholdersUnlessFlat()
        {
            Assert.That(TextureAudit.GeometryFault(ShapeOf(Primitive(PrimitiveType.Sphere, Vector3.one)), SurfaceTier.Side), Does.Contain("Sphere"));
            Assert.That(TextureAudit.GeometryFault(ShapeOf(Primitive(PrimitiveType.Cylinder, Vector3.one)), SurfaceTier.Far), Does.Contain("Cylinder"));
            Assert.That(TextureAudit.GeometryFault(ShapeOf(Primitive(PrimitiveType.Cube, new Vector3(2f, 2f, 2f))), SurfaceTier.Main), Does.StartWith("Low Poly"));
            Assert.IsNull(TextureAudit.GeometryFault(ShapeOf(Primitive(PrimitiveType.Cube, new Vector3(4f, .1f, 4f))), SurfaceTier.Main), "a thin slab is a flat floor");
            Assert.IsNull(TextureAudit.GeometryFault(ShapeOf(Primitive(PrimitiveType.Plane, Vector3.one)), SurfaceTier.Main));
        }

        private GameObject Authored(string name, Vector3[] vertices, int[] triangles)
        {
            var mesh = new Mesh { name = name, vertices = vertices, triangles = triangles };
            mesh.RecalculateBounds();
            _made.Add(mesh);
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>();
            _made.Add(go);
            return go;
        }

        private static (Vector3[], int[]) Icosphere(int subdivisions, float radius)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new List<Vector3> { new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) };
            var f = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            for (int s = 0; s < subdivisions; s++)
            {
                var next = new List<int>();
                var middle = new Dictionary<(int, int), int>();
                int Mid(int a, int b)
                {
                    var key = a < b ? (a, b) : (b, a);
                    if (!middle.TryGetValue(key, out int m)) { m = v.Count; v.Add((v[a] + v[b]) * .5f); middle[key] = m; }
                    return m;
                }
                for (int i = 0; i < f.Count; i += 3)
                {
                    int a = f[i], b = f[i + 1], c = f[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                f = next;
            }
            return (v.Select(p => p.normalized * radius).ToArray(), f.ToArray());
        }

        [Test]
        public void CurvedShapesNeedEnoughTriangles()
        {
            var (coarseV, coarseT) = Icosphere(0, .5f);
            Assert.That(TextureAudit.GeometryFault(ShapeOf(Authored("AuditRockCoarse", coarseV, coarseT)), SurfaceTier.Side), Does.StartWith("Low Poly"),
                "a 20-triangle rock is coarse: organic shapes count bends up to 60°");
            var (denseV, denseT) = Icosphere(3, .5f);
            Assert.IsNull(TextureAudit.GeometryFault(ShapeOf(Authored("AuditRockDense", denseV, denseT)), SurfaceTier.Main), "1280 triangles on a 1 m rock");
        }

        private GameObject Column(int sides)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                float a = 2f * Mathf.PI * i / sides, b = 2f * Mathf.PI * (i + 1) / sides;
                int k = vertices.Count;
                vertices.Add(new Vector3(Mathf.Cos(a) * .4f, 0f, Mathf.Sin(a) * .4f)); vertices.Add(new Vector3(Mathf.Cos(b) * .4f, 0f, Mathf.Sin(b) * .4f));
                vertices.Add(new Vector3(Mathf.Cos(b) * .4f, 3f, Mathf.Sin(b) * .4f)); vertices.Add(new Vector3(Mathf.Cos(a) * .4f, 3f, Mathf.Sin(a) * .4f));
                triangles.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
            }
            return Authored("AuditColumn" + sides, vertices.ToArray(), triangles.ToArray());
        }

        [Test]
        public void ColumnsAreJudgedByTheirFacetSteps()
        {
            MeshShape twelve = ShapeOf(Column(12));
            Assert.AreEqual(30f, twelve.FacetDegrees, .5f, "a 12-sided column bends 30° per face, split vertices or not");
            Assert.That(TextureAudit.GeometryFault(twelve, SurfaceTier.Main), Does.StartWith("Low Poly: Rundungen"));
            Assert.IsNull(TextureAudit.GeometryFault(ShapeOf(Column(48)), SurfaceTier.Main), "48 sides step 7.5°");
            Assert.IsNull(TextureAudit.GeometryFault(ShapeOf(Column(16)), SurfaceTier.Side), "16 sides (22.5°) are enough for a side object");
            Assert.IsNull(TextureAudit.GeometryFault(ShapeOf(Column(8)), SurfaceTier.Main), "an octagonal column is a real form, its 45° edges are intended");
            Assert.That(TextureAudit.GeometryFault(ShapeOf(Column(10)), SurfaceTier.Far), Does.StartWith("Low Poly: Rundungen"),
                "ten sides (36°) are a coarse rounding, not an intended edge");
            var (lumpV, lumpT) = Icosphere(0, .5f);
            var lump = ShapeOf(Authored("AuditLump", lumpV, lumpT));
            lump.FacetDegrees = 0f; lump.CurvedShare = 0f; // a lump without measurable rounding still fails on its few triangles
            Assert.That(TextureAudit.GeometryFault(lump, SurfaceTier.Main), Does.StartWith("Low Poly: grobe Form"));
        }

        [Test]
        public void FlatAuthoredWallsPassButBareBlocksFail()
        {
            var wall = Authored("AuditWall", new[] { new Vector3(0, 0, 0), new Vector3(4, 0, 0), new Vector3(4, 3, 0), new Vector3(0, 3, 0) }, new[] { 0, 2, 1, 0, 3, 2 });
            Assert.IsNull(TextureAudit.GeometryFault(ShapeOf(wall), SurfaceTier.Main), "a flat wall is judged by its texture, not its triangles");
            var c = new[] { new Vector3(0,0,0), new Vector3(1,0,0), new Vector3(1,1,0), new Vector3(0,1,0), new Vector3(0,0,1), new Vector3(1,0,1), new Vector3(1,1,1), new Vector3(0,1,1) };
            var box = Authored("AuditBlock", c, new[] { 0,2,1, 0,3,2, 4,5,6, 4,6,7, 0,1,5, 0,5,4, 3,7,6, 3,6,2, 0,4,7, 0,7,3, 1,2,6, 1,6,5 });
            Assert.That(TextureAudit.GeometryFault(ShapeOf(box), SurfaceTier.Side), Does.StartWith("Low Poly: Blockform"));
        }

        [Test]
        public void BrokenGpuIndicesAreSkippedNotFollowed()
        {
            // GPU index buffers are read without Unity's mesh validation; an index past the vertices must not crash the audit.
            var vertices = new List<Vector3> { Vector3.zero, Vector3.right, Vector3.forward };
            var triangles = new List<List<int>> { new List<int> { 0, 2, 1, 0, 999, 1, -5, 1, 2 } };
            MeshShape shape = TextureAudit.Measure(new MeshShape { Triangles = 3 }, vertices, new List<Vector2>(), triangles, Matrix4x4.identity);
            Assert.AreEqual(.5f, shape.WorldArea, 1e-4f, "only the valid triangle counts");
        }

        [Test]
        public void NonReadableMeshesAreReadFromTheGpu()
        {
            var (v, t) = Icosphere(2, .5f);
            GameObject readable = Authored("AuditGpuRock", v, t);
            MeshShape cpu = ShapeOf(readable);
            GameObject locked = Authored("AuditGpuRockLocked", v, t);
            Mesh mesh = locked.GetComponent<MeshFilter>().sharedMesh;
            mesh.UploadMeshData(true);
            Assert.IsFalse(mesh.isReadable);
            MeshShape gpu = ShapeOf(locked);
            Assert.IsTrue(gpu.Readable, "read back from the vertex and index buffers");
            Assert.AreEqual(cpu.WorldArea, gpu.WorldArea, cpu.WorldArea * .001f);
            Assert.AreEqual(cpu.FacetDegrees, gpu.FacetDegrees, .01f);
        }

        [Test]
        public void TexelDensityComesFromUvsAndTiling()
        {
            MeshShape plane = ShapeOf(Primitive(PrimitiveType.Plane, Vector3.one)); // 10 m, UV 0..1
            Assert.AreEqual(.1f, plane.UvPerMetre, .005f);
            TextureContent sharp = TextureAudit.Analyse(PinkNoise(256, 6), 256, 256);
            sharp.Width = sharp.Height = 1024; sharp.EffectiveSize = 1024;
            Assert.That(TextureAudit.TextureFaults(sharp, 1f, plane.UvPerMetre * 1024f, SurfaceTier.Main), Has.Some.StartsWith("gestreckt"));
            Assert.IsEmpty(TextureAudit.TextureFaults(sharp, 1f, plane.UvPerMetre * 1024f * 4f, SurfaceTier.Main), "tiled four times");
        }

        [Test]
        public void RepeatedPiecesShareOneReportRow()
        {
            Assert.AreEqual("OldMill_Bed", TextureAuditScene.GroupOf("OldMill_Bed_0"));
            Assert.AreEqual("Ember_Rift_Basalt", TextureAuditScene.GroupOf("Ember_Rift_Basalt_-7_7"));
            Assert.AreEqual("AshCrate", TextureAuditScene.GroupOf("AshCrate(Clone)"));
            Assert.AreEqual("Fence", TextureAuditScene.GroupOf("Fence (12)"));
            Assert.AreEqual("Wanderer", TextureAuditScene.GroupOf("Wanderer"));
        }

        /// <summary>Corridor from the arrival north to a passage, with a side room off to the east.</summary>
        private static bool Corridor(long x, long z) =>
            (x >= -2000 && x <= 2000 && z >= 0 && z <= 30000) || (x >= 2000 && x <= 10000 && z >= 10000 && z <= 14000);

        [Test]
        public void MainRouteCrossesOpenGroundInAStraightLine()
        {
            // Open field: the grid search would walk an L (east, then north); a player walks straight.
            var grid = WalkGrid.Build((x, z) => true, Rect.MinMaxRect(-5f, -5f, 45f, 65f), 500, 500, new[] { (20500L, 40500L) });
            Assert.LessOrEqual(grid.Smallest(grid.Route, new Bounds(new Vector3(10.5f, 0f, 20.5f), Vector3.one * .2f)), 1f, "the straight line is the route");
            Assert.Greater(grid.Smallest(grid.Route, new Bounds(new Vector3(20.5f, 0f, .5f), Vector3.one * .2f)), TextureAudit.MainRouteMetres, "the L corner is not");
        }

        [Test]
        public void RingAroundTheFieldIsFarDespiteItsBoundingBox()
        {
            // A ring of slopes 30 to 60 m out encloses the 20 m field: its bounding box covers the field, its triangles do not.
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            for (int i = 0; i < 32; i++)
            {
                float a = 2f * Mathf.PI * i / 32;
                vertices.Add(new Vector3(Mathf.Cos(a) * 30f, 0f, Mathf.Sin(a) * 30f)); vertices.Add(new Vector3(Mathf.Cos(a) * 60f, 8f, Mathf.Sin(a) * 60f));
            }
            for (int i = 0; i < 32; i++)
            {
                int a = 2 * i, b = 2 * ((i + 1) % 32);
                triangles.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
            }
            GameObject ring = Authored("AuditOuterSlope", vertices.ToArray(), triangles.ToArray());
            ring.GetComponent<Renderer>().sharedMaterial = Floor(null, Vector2.one).GetComponent<Renderer>().sharedMaterial;
            var grid = WalkGrid.Build((x, z) => System.Math.Abs(x) <= 10000 && System.Math.Abs(z) <= 10000, Rect.MinMaxRect(-70f, -70f, 70f, 70f), 0, 0, new[] { (0L, 9000L) });
            var finding = TextureAuditScene.Judge(ring.GetComponent<Renderer>(), grid).Single();
            Assert.AreEqual(SurfaceTier.Far, finding.Tier, "reach " + finding.Reach);
        }

        [Test]
        public void MainRouteRunsFromTheArrivalToThePlacesThatMatter()
        {
            var grid = WalkGrid.Build(Corridor, Rect.MinMaxRect(-20f, -5f, 40f, 35f), 0, 1000, new[] { (0L, 29000L) });
            Assert.Greater(grid.RouteCells, 25);
            Assert.AreEqual(0f, grid.Smallest(grid.Route, new Bounds(new Vector3(0f, 1f, 15f), Vector3.one)), "the corridor is the main route");
            Assert.Greater(grid.Smallest(grid.Route, new Bounds(new Vector3(9f, 1f, 12f), Vector3.one * .5f)), TextureAudit.MainRouteMetres, "the side room is a side way");
            Assert.AreEqual(0f, grid.Smallest(grid.Reach, new Bounds(new Vector3(9f, 1f, 12f), Vector3.one * .5f)), "but it is reachable");
            Assert.Greater(grid.Smallest(grid.Reach, new Bounds(new Vector3(35f, 1f, 15f), Vector3.one)), TextureAudit.NearReachMetres, "out of reach");
        }

        private GameObject Floor(Texture texture, Vector2 tiling)
        {
            GameObject floor = Primitive(PrimitiveType.Plane, Vector3.one);
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = texture == null ? "AuditFlat" : "AuditDetailed" };
            if (texture != null) { material.SetTexture("_BaseMap", texture); material.SetTextureScale("_BaseMap", tiling); }
            material.SetColor("_BaseColor", Color.white);
            _made.Add(material);
            floor.GetComponent<Renderer>().sharedMaterial = material;
            return floor;
        }

        [Test]
        public void SmallVegetationStaysOutButGroundWallsAndTreesStayIn()
        {
            // Owner 2026-12-05: small mushrooms, shrubs, flowers and growths need no texture work; ground, walls, statues do.
            var grid = WalkGrid.Build((x, z) => true, Rect.MinMaxRect(-10f, -10f, 10f, 10f), 0, 0, new[] { (0L, 4000L) });
            var clump = new GameObject("Ash_Flora_3"); _made.Add(clump);
            GameObject tuft = Primitive(PrimitiveType.Sphere, new Vector3(.4f, .3f, .4f));
            tuft.name = "Art_AshFloraGrass"; tuft.transform.SetParent(clump.transform, false);
            var tuftFinding = TextureAuditScene.Judge(tuft.GetComponent<Renderer>(), grid).Single();
            Assert.That(tuftFinding.Skipped, Does.StartWith("kleine Vegetation"));
            Assert.IsFalse(tuftFinding.Failed);
            foreach (string plant in new[] { "Witwengras", "ashen_mushroom_cluster_glow_01_Model", "Dornbusch", "Kryptenfarn", "ashen_fern_cold_01_Model",
                "Art_AshFloraRoses", "Efeufahne", "Schilfbusch", "Nieswurz", "Relief_Gluthelmlinge", "BloodcapBankDetail" })
            {
                GameObject growth = Primitive(PrimitiveType.Sphere, new Vector3(1.2f, 1.6f, 1.2f));
                growth.name = plant;
                Assert.That(TextureAuditScene.Judge(growth.GetComponent<Renderer>(), grid).Single().Skipped, Does.StartWith("kleine Vegetation"), plant);
            }
            GameObject verge = Floor(null, Vector2.one);
            verge.name = "Grass verge";
            Assert.IsTrue(TextureAuditScene.Judge(verge.GetComponent<Renderer>(), grid).Single().Failed, "a grass ground strip is ground");
            GameObject slab = Primitive(PrimitiveType.Cube, new Vector3(3f, .1f, 3f));
            slab.name = "Bemooste Randplatte";
            Assert.IsNull(TextureAuditScene.Judge(slab.GetComponent<Renderer>(), grid).Single().Skipped, "a mossy floor slab is the ground itself");
            // Below the size limit, so that the names decide, not the 3.5 m bound.
            GameObject tree = Primitive(PrimitiveType.Cylinder, new Vector3(.6f, 1.5f, .6f));
            tree.name = "ashen_tree_twisted_a_Model";
            Assert.IsNull(TextureAuditScene.Judge(tree.GetComponent<Renderer>(), grid).Single().Skipped, "a tree is no small growth");
            foreach (string wall in new[] { "Strauchmauer", "Efeumauer", "Mossy wall", "Statue_Rosen" })
            {
                GameObject masonry = Primitive(PrimitiveType.Cube, new Vector3(3f, 2f, .4f));
                masonry.name = wall;
                Assert.IsNull(TextureAuditScene.Judge(masonry.GetComponent<Renderer>(), grid).Single().Skipped, "walls and statues stay, whatever grows in their name: " + wall);
            }
            GameObject carpet = Primitive(PrimitiveType.Plane, new Vector3(.3f, 1f, .3f));
            carpet.name = "Moosteppich";
            Assert.IsNull(TextureAuditScene.Judge(carpet.GetComponent<Renderer>(), grid).Single().Skipped, "a flat moss carpet covers the ground and stays audited");
            var bush = new GameObject("bush"); _made.Add(bush);
            GameObject lod = Primitive(PrimitiveType.Sphere, new Vector3(1.5f, 2f, 1.5f));
            lod.name = "LOD0"; lod.transform.SetParent(bush.transform, false);
            Assert.That(TextureAuditScene.Judge(lod.GetComponent<Renderer>(), grid).Single().Skipped, Does.StartWith("kleine Vegetation"), "a bush recognised through its parent");
            var fern = new GameObject("WoodlandFern"); _made.Add(fern);
            GameObject fallback = Primitive(PrimitiveType.Sphere, new Vector3(.8f, .8f, .8f));
            fallback.transform.SetParent(fern.transform, false);
            Assert.That(TextureAuditScene.Judge(fallback.GetComponent<Renderer>(), grid).Single().Skipped, Does.StartWith("kleine Vegetation"), "the forest fern's public fallback sphere");
            var flora = new GameObject("Ash_Flora_3"); _made.Add(flora);
            GameObject patch = Primitive(PrimitiveType.Sphere, new Vector3(1f, .5f, 1f));
            patch.name = "Patch"; patch.transform.SetParent(flora.transform, false);
            Assert.IsFalse(TextureAuditScene.IsSmallVegetation(patch.GetComponent<Renderer>(), null, default),
                "an unreadable shape under a flora parent is not skipped silently");
            Assert.IsTrue(TextureAuditScene.IsSmallVegetation(tuft.GetComponent<Renderer>(), null, default), "its own plant name still counts");
            foreach (string notPlant in new[] { "Grabmal_Rosette", "SM_FCK_Pillar_A_Cap", "B_Scherbenhellebarde_Art", "Stock_ThornBerry" })
            {
                GameObject thing = Primitive(PrimitiveType.Cube, new Vector3(1f, 1.5f, 1f));
                thing.name = notPlant;
                Assert.IsNull(TextureAuditScene.Judge(thing.GetComponent<Renderer>(), grid).Single().Skipped, notPlant);
            }
            // Neutral children, so that only the parent name could make them a plant: "fern" inside these names is no fern.
            foreach (string parentName in new[] { "Schiefernest", "Fernkamm" })
            {
                var parent = new GameObject(parentName); _made.Add(parent);
                GameObject part = Primitive(PrimitiveType.Sphere, new Vector3(1f, 1.5f, 1f));
                part.name = "Teil"; part.transform.SetParent(parent.transform, false);
                Assert.IsNull(TextureAuditScene.Judge(part.GetComponent<Renderer>(), grid).Single().Skipped, parentName);
            }
        }

        [Test]
        public void PassageGlowIsASignalButItsArchIsArchitecture()
        {
            var grid = WalkGrid.Build((x, z) => true, Rect.MinMaxRect(-10f, -10f, 10f, 10f), 0, 0, new[] { (0L, 4000L) });
            GameObject glow = Primitive(PrimitiveType.Cylinder, new Vector3(3f, .05f, 3f)); glow.name = "ARE_World_Passage";
            Assert.That(TextureAuditScene.Judge(glow.GetComponent<Renderer>(), grid).Single().Skipped, Does.StartWith("Spielsignal"));
            GameObject arch = Primitive(PrimitiveType.Cube, new Vector3(3f, .6f, .6f)); arch.name = "Passage_Arch";
            Assert.That(TextureAuditScene.Judge(arch.GetComponent<Renderer>(), grid).Single().Faults, Has.Some.StartsWith("Low Poly: Platzhalter-Würfel"));
        }

        [Test]
        public void NormalMapStrengthAndKeywordDecideItsRelief()
        {
            var grid = WalkGrid.Build((x, z) => true, Rect.MinMaxRect(-10f, -10f, 10f, 10f), 0, 0, new[] { (0L, 4000L) });
            Texture2D quiet = Texture(PinkNoise(1024, 16, .01f), 1024);
            Texture2D bumps = Texture(PinkNoise(256, 17, .1f), 256);
            GameObject floor = Floor(quiet, new Vector2(4f, 4f));
            Material material = floor.GetComponent<Renderer>().sharedMaterial;
            material.SetTexture("_BumpMap", bumps);
            Assert.That(TextureAuditScene.Judge(floor.GetComponent<Renderer>(), grid).Single().Faults, Has.Some.StartsWith("strukturlos"),
                "without _NORMALMAP the shader ignores the normal map");
            material.EnableKeyword("_NORMALMAP");
            material.SetFloat("_BumpScale", 1f);
            Assert.IsFalse(TextureAuditScene.Judge(floor.GetComponent<Renderer>(), grid).Single().Faults.Any(f => f.StartsWith("strukturlos")), "full relief");
            material.SetFloat("_BumpScale", .2f);
            Assert.That(TextureAuditScene.Judge(floor.GetComponent<Renderer>(), grid).Single().Faults, Has.Some.StartsWith("strukturlos"), "a fifth of the relief");
        }

        private static void Transparent(GameObject go)
        {
            Material m = go.GetComponent<Renderer>().sharedMaterial;
            m.SetFloat("_Surface", 1f);
            m.renderQueue = 3000;
        }

        [Test]
        public void TransparentSurfacesCountOnlyWithATexture()
        {
            var grid = WalkGrid.Build((x, z) => true, Rect.MinMaxRect(-10f, -10f, 10f, 10f), 0, 0, new[] { (0L, 4000L) });
            GameObject glow = Floor(null, Vector2.one);
            Transparent(glow);
            Assert.That(TextureAuditScene.Judge(glow.GetComponent<Renderer>(), grid).Single().Skipped, Does.StartWith("transparent ohne Textur"), "a flat transparent glow is no surface");
            GameObject late = Floor(null, Vector2.one);
            late.GetComponent<Renderer>().sharedMaterial.renderQueue = 3000; // still an opaque surface, only drawn late
            Assert.That(TextureAuditScene.Judge(late.GetComponent<Renderer>(), grid).Single().Faults, Has.Some.StartsWith("keine Textur"));
            GameObject blend = Floor(Texture(PinkNoise(512, 18), 512), Vector2.one);
            Transparent(blend);
            var finding = TextureAuditScene.Judge(blend.GetComponent<Renderer>(), grid).Single();
            Assert.IsNull(finding.Skipped, "a textured blended ground is judged");
            Assert.That(finding.Faults, Has.Some.StartsWith("Textur zu klein"));
        }

        [Test]
        public void MainRouteFloorNeedsATiledDetailedTexture()
        {
            var grid = WalkGrid.Build((x, z) => true, Rect.MinMaxRect(-10f, -10f, 10f, 10f), 0, 0, new[] { (0L, 4000L) });
            var flat = TextureAuditScene.Judge(Floor(null, Vector2.one).GetComponent<Renderer>(), grid).Single();
            Assert.AreEqual(SurfaceTier.Main, flat.Tier);
            Assert.That(flat.Faults, Has.Some.StartsWith("keine Textur"));
            Texture2D detail = Texture(PinkNoise(1024, 7), 1024);
            var tiled = TextureAuditScene.Judge(Floor(detail, new Vector2(4f, 4f)).GetComponent<Renderer>(), grid).Single();
            Assert.IsEmpty(tiled.Faults, string.Join("; ", tiled.Faults));
            var stretched = TextureAuditScene.Judge(Floor(detail, Vector2.one).GetComponent<Renderer>(), grid).Single();
            Assert.That(stretched.Faults, Has.Some.StartsWith("gestreckt"));
        }
    }
}
