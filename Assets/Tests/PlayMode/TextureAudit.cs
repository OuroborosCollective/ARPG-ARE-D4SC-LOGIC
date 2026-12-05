using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// Required texture size of a visible surface (owner rule of 2026-12-05, as power-of-two standards):
    /// far surfaces 256², side paths and small things 512², main paths, walls and close central objects 1024².
    /// </summary>
    public enum SurfaceTier { Far = 256, Side = 512, Main = 1024 }

    /// <summary>What one colour texture holds: its imported size and how much of that size carries detail.</summary>
    public struct TextureContent
    {
        public int Width, Height;
        /// <summary>Finest scale (geometric mean of width and height) whose top octave still carries detail.</summary>
        public int EffectiveSize;
        /// <summary>Standard deviation of the luminance, sRGB 0..1.</summary>
        public float Contrast;
        public float MeanLuminance;
        public bool Read;
        public int Size => Mathf.RoundToInt(Mathf.Sqrt((float)Width * Height));
    }

    /// <summary>Geometry of one rendered mesh in world units.</summary>
    public struct MeshShape
    {
        /// <summary>Name of the Unity built-in primitive, or null for authored meshes.</summary>
        public string Primitive;
        public int Triangles;
        /// <summary>Surface area in m² after the renderer's transform.</summary>
        public float WorldArea;
        /// <summary>Share of the area that lies in large flat faces (walls, slabs, boxes), 0..1.</summary>
        public float PlanarShare;
        /// <summary>Share of the area that faces upwards (ground, terrain), 0..1.</summary>
        public float UpShare;
        /// <summary>Number of face directions that each hold at least <see cref="TextureAudit.PlanarClusterShare"/> of the area.</summary>
        public int Directions;
        /// <summary>Mean bend (degrees) between neighbouring faces of curved parts; large steps look faceted.</summary>
        public float FacetDegrees;
        /// <summary>Share of the area that belongs to curved parts (faces meeting at 1°–44°, organic shapes 1°–60°), 0..1.</summary>
        public float CurvedShare;
        /// <summary>UV density per submesh (material slot), same unit as <see cref="UvPerMetre"/>; -1 where the slot has no UVs.</summary>
        public float[] SubmeshUvPerMetre;
        /// <summary>World positions and triangle lists, kept for the ground footprint of the renderer.</summary>
        public Vector3[] World;
        public List<List<int>> Faces;
        /// <summary>Area-weighted median of texels per metre for a texture of 1×1 texel: multiply by the texture size.</summary>
        public float UvPerMetre;
        public bool Readable;
        public Vector3 WorldSize;
    }

    /// <summary>
    /// Measurements and limits of the texture audit. Every limit is a named constant so that the report can
    /// state why a surface failed and a later art pass can change a limit in one place.
    /// </summary>
    public static class TextureAudit
    {
        /// <summary>Surfaces farther than this from any walkable point are "far" (256²): beyond the 6.5 m play framing.</summary>
        public const float NearReachMetres = 8f;
        /// <summary>Surfaces this close to the main route (spawn to passage, people, enemies, loot) are main-route surfaces.</summary>
        public const float MainRouteMetres = 4f;
        /// <summary>Objects whose largest extent is at most this (crates, sacks, lanterns) are small things (512²).</summary>
        public const float SmallPropMetres = 1.5f;
        /// <summary>
        /// An octave holding less than this share of the next coarser octave's RMS carries no real detail. Natural detail
        /// keeps roughly equal energy per octave (ratio 0.7 to 1); an empty octave of a bilinear 2x upscale keeps about 0.47
        /// of the octave below it, a 4x upscale 0.39 and then 0.47. Comparing neighbouring octaves (not the whole texture)
        /// keeps atlas textures, whose islands on a dark ground dominate the overall contrast, at their true detail.
        /// </summary>
        public const float DetailOctaveRatio = 0.6f;
        /// <summary>
        /// Relative contrast (luminance deviation over mean) below this reads as a flat, structureless surface.
        /// Relative, so that dark dark-fantasy materials with real structure are not mistaken for flat ones.
        /// </summary>
        public const float MinimumContrast = 0.08f;
        /// <summary>Visible luminance deviation (after the colour tint) below this: the structure is too dark to be seen.</summary>
        public const float MinimumVisibleDeviation = 0.008f;
        /// <summary>
        /// Relative brightness change per unit of normal-map slope-channel deviation (0..1): the slope is twice the channel
        /// deviation, and under the 50° moonlight a slope s changes the lit brightness of ground by about 0.8·s.
        /// Relief and colour contrast add up (root of squares) to the structure a surface shows.
        /// </summary>
        public const float ReliefLight = 1.6f;
        /// <summary>
        /// On flat-faced shapes, bends from this angle up are intended edges (45° chamfers, octagonal columns), not steps of a
        /// rounding; nine to twelve sides (40° to 30°) count as a coarse rounding.
        /// </summary>
        public const float FacetMaxBend = 44f;
        /// <summary>Flat-face clusters smaller than this share of the area do not count as large flat faces.</summary>
        public const float PlanarClusterShare = 0.08f;

        /// <summary>
        /// Texels per metre a surface needs to stay sharp: Tab A9 (800 px high) at 48° shows about 138 px/m at the
        /// 6.5 m walking framing (main 128), half of it for side ways, and about 35 px/m at 25 m (far 32).
        /// The 3 m idle close-up would need about 300 px/m; the audit judges the walking framing.
        /// </summary>
        public static float DensityTarget(SurfaceTier tier) => tier == SurfaceTier.Main ? 128f : tier == SurfaceTier.Side ? 64f : 32f;

        /// <summary>
        /// Largest mean bend between neighbouring faces of a curved shape before it looks faceted: a 24-sided column steps
        /// 15° per face (main), a 16-sided one 22.5° (side), a 12-sided one 30° (far).
        /// </summary>
        public static float FacetLimit(SurfaceTier tier) => tier == SurfaceTier.Main ? 15f : tier == SurfaceTier.Side ? 22.5f : 30f;

        /// <summary>Triangles per m² a terrain mesh needs (about one vertex per metre on main ground).</summary>
        public static float TerrainDensity(SurfaceTier tier) => tier == SurfaceTier.Main ? 2f : tier == SurfaceTier.Side ? 0.5f : 0f;

        /// <summary>
        /// The owner's tier rule: actors and large surfaces at the main route are main; small things and side ways 512; far 256.
        /// Distance comes before size: an object out of reach may keep 256² even when it is small ("entfernte, nicht nah
        /// erreichbare Flächen").
        /// </summary>
        public static SurfaceTier Classify(float reachMetres, float routeMetres, float largestExtent, bool actor)
        {
            if (actor) return SurfaceTier.Main;
            if (reachMetres > NearReachMetres) return SurfaceTier.Far;
            if (largestExtent <= SmallPropMetres) return SurfaceTier.Side;
            return routeMetres <= MainRouteMetres ? SurfaceTier.Main : SurfaceTier.Side;
        }

        /// <summary>
        /// Measure contrast and effective resolution of a luminance image (sRGB 0..1, row-major).
        /// Each octave is the difference between a level and its own half-size version upsampled again; the effective size
        /// is the finest level whose octave still holds <see cref="DetailOctaveShare"/> of the image's RMS.
        /// </summary>
        public static TextureContent Analyse(float[] luminance, int width, int height)
        {
            var result = new TextureContent { Width = width, Height = height, Read = true };
            int n = width * height;
            double sum = 0, square = 0;
            for (int i = 0; i < n; i++) { sum += luminance[i]; square += luminance[i] * (double)luminance[i]; }
            double mean = sum / n;
            double deviation = Math.Sqrt(Math.Max(0, square / n - mean * mean));
            result.MeanLuminance = (float)mean;
            result.Contrast = (float)deviation;
            if (deviation < 1e-4) { result.EffectiveSize = 1; return result; }
            var octaves = new List<double>();
            var sizes = new List<int>();
            float[] level = luminance;
            int w = width, h = height;
            while (w >= 8 && h >= 8)
            {
                // Odd sizes lose their last row or column, so that every level can be halved and compared.
                if ((w & 1) != 0 || (h & 1) != 0) { level = Crop(level, w, h, w & ~1, h & ~1); w &= ~1; h &= ~1; }
                float[] half = Halve(level, w, h);
                octaves.Add(OctaveRms(level, w, h, half) / deviation);
                sizes.Add(Mathf.RoundToInt(Mathf.Sqrt((float)w * h)));
                level = half; w /= 2; h /= 2;
            }
            // Below 8 px no octave can be measured; such a texture is never credited with detail.
            if (octaves.Count == 0) { result.EffectiveSize = 1; return result; }
            // Walk down from the finest octave while it is clearly weaker than the next coarser one (or empty).
            int k = 0;
            while (k + 1 < octaves.Count && (octaves[k] < DetailOctaveRatio * octaves[k + 1] || octaves[k] < .01)) k++;
            result.EffectiveSize = sizes[k];
            return result;
        }

        private static float[] Crop(float[] image, int width, int height, int w, int h)
        {
            var cropped = new float[w * h];
            for (int y = 0; y < h; y++) Array.Copy(image, y * width, cropped, y * w, w);
            return cropped;
        }

        /// <summary>Box-reduce an image to half its size.</summary>
        public static float[] Halve(float[] image, int width, int height)
        {
            int w = width / 2, h = height / 2;
            var half = new float[w * h];
            for (int y = 0; y < h; y++)
            {
                int row = 2 * y * width, next = row + width;
                for (int x = 0; x < w; x++)
                    half[y * w + x] = .25f * (image[row + 2 * x] + image[row + 2 * x + 1] + image[next + 2 * x] + image[next + 2 * x + 1]);
            }
            return half;
        }

        /// <summary>
        /// Bilinear double-size upsampling with clamped edges. Clamping, not wrapping: the seam of a texture that does not
        /// tile (atlases, unique props) is one edge at every scale and must not read as detail.
        /// </summary>
        public static float[] Double(float[] image, int width, int height)
        {
            int w = width * 2, h = height * 2;
            var wide = new float[w * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = x >> 1;
                    int other = (x & 1) == 0 ? Math.Max(i - 1, 0) : Math.Min(i + 1, width - 1);
                    wide[y * w + x] = .75f * image[y * width + i] + .25f * image[y * width + other];
                }
            var full = new float[w * h];
            for (int y = 0; y < h; y++)
            {
                int j = y >> 1;
                int other = (y & 1) == 0 ? Math.Max(j - 1, 0) : Math.Min(j + 1, height - 1);
                for (int x = 0; x < w; x++)
                    full[y * w + x] = .75f * wide[j * w + x] + .25f * wide[other * w + x];
            }
            return full;
        }

        private static double OctaveRms(float[] level, int width, int height, float[] half)
        {
            float[] back = Double(half, width / 2, height / 2);
            double square = 0;
            for (int i = 0; i < level.Length; i++) { double d = level[i] - back[i]; square += d * d; }
            return Math.Sqrt(square / level.Length);
        }

        private static readonly Dictionary<(Texture, bool, bool), TextureContent> Cache = new Dictionary<(Texture, bool, bool), TextureContent>();

        /// <summary>Forget measured textures: a re-import or a failed read in an earlier audit must not carry over.</summary>
        public static void ResetCache() => Cache.Clear();

        /// <summary>
        /// Read a texture back through the GPU (works for compressed, non-readable imports) and analyse it: luminance for
        /// colour textures, the slope channel (G, linear) for normal maps.
        /// </summary>
        public static TextureContent Measure(Texture texture, bool cutout = false, bool normalMap = false)
        {
            if (texture == null) return default;
            var key = (texture, cutout, normalMap);
            if (Cache.TryGetValue(key, out var known)) return known;
            var result = new TextureContent { Width = texture.width, Height = texture.height };
            if (texture is Texture2D && texture.width >= 1 && texture.height >= 1)
            {
                // Analysed at power-of-two sizes (the GPU resamples odd sizes such as 513), at most 1024 on a side.
                int w = Mathf.Min(1024, Mathf.ClosestPowerOfTwo(texture.width)), h = Mathf.Min(1024, Mathf.ClosestPowerOfTwo(texture.height));
                if (w > texture.width) w /= 2;
                if (h > texture.height) h /= 2;
                w = Mathf.Max(1, w); h = Mathf.Max(1, h);
                float[] luminance = ReadLuminance(texture, w, h, cutout, normalMap);
                if (luminance != null)
                {
                    var measured = Analyse(luminance, w, h);
                    // The effective size already counts detail across the whole texture. Only when the reduced copy is
                    // detailed to its last texel may the original carry finer detail, so only then does it count in full.
                    int copy = Mathf.RoundToInt(Mathf.Sqrt((float)w * h));
                    result.EffectiveSize = measured.EffectiveSize >= copy ? result.Size : measured.EffectiveSize;
                    result.Contrast = measured.Contrast;
                    result.MeanLuminance = measured.MeanLuminance;
                    result.Read = true;
                }
            }
            Cache[key] = result;
            return result;
        }

        private static float[] ReadLuminance(Texture texture, int w, int h, bool cutout, bool normalMap)
        {
            RenderTexture target = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32,
                normalMap ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            var copy = new Texture2D(w, h, TextureFormat.RGBA32, false, normalMap);
            FilterMode filter = texture.filterMode;
            try
            {
                // A 1:1 copy must not blend neighbouring texels: some GPUs sample the blit half a texel off, which
                // would blur away the very detail this audit measures. Reduced copies keep bilinear averaging.
                if (w == texture.width && h == texture.height) texture.filterMode = FilterMode.Point;
                Graphics.Blit(texture, target);
                texture.filterMode = filter;
                RenderTexture.active = target;
                copy.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                copy.Apply(false);
                Color32[] pixels = copy.GetPixels32();
                var luminance = new float[pixels.Length];
                double opaque = 0; int count = 0;
                if (normalMap)
                {
                    // Every normal-map encoding Unity uses (RGB, DXT5nm, BC5) keeps the Y slope in green.
                    for (int i = 0; i < pixels.Length; i++) luminance[i] = pixels[i].g / 255f;
                    return luminance;
                }
                for (int i = 0; i < pixels.Length; i++)
                {
                    luminance[i] = (.2126f * pixels[i].r + .7152f * pixels[i].g + .0722f * pixels[i].b) / 255f;
                    if (pixels[i].a >= 128) { opaque += luminance[i]; count++; }
                }
                if (cutout && count > 0 && count < pixels.Length)
                {
                    // Cut-out texels are never seen: the silhouette is what shows. One constant for all of them keeps the
                    // cut edges as structure and stops invisible padding colours from adding false detail.
                    for (int i = 0; i < pixels.Length; i++) if (pixels[i].a < 128) luminance[i] = 0f;
                }
                return luminance;
            }
            catch (Exception)
            {
                return null;
            }
            finally
            {
                texture.filterMode = filter;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(copy);
            }
        }

        // Vertex counts of Unity's built-in primitive meshes; with the name they identify placeholder geometry.
        private static readonly Dictionary<string, int> PrimitiveVertices = new Dictionary<string, int>
        { ["Cube"] = 24, ["Sphere"] = 515, ["Capsule"] = 550, ["Cylinder"] = 88, ["Plane"] = 121, ["Quad"] = 4 };

        /// <summary>The Unity built-in primitive this mesh is, or null.</summary>
        public static string PrimitiveName(Mesh mesh)
        {
            if (mesh == null) return null;
            string name = mesh.name.Replace(" Instance", "");
            return PrimitiveVertices.TryGetValue(name, out int vertices) && mesh.vertexCount == vertices ? name : null;
        }

        /// <summary>Measure area, flatness and UV density of a mesh as the renderer's transform places it.</summary>
        public static MeshShape Shape(Mesh mesh, Transform transform, Bounds worldBounds)
        {
            var shape = new MeshShape { Primitive = PrimitiveName(mesh), WorldSize = worldBounds.size };
            if (mesh == null) return shape;
            for (int s = 0; s < mesh.subMeshCount; s++)
                if (mesh.GetTopology(s) == MeshTopology.Triangles) shape.Triangles += (int)(mesh.GetIndexCount(s) / 3);
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<List<int>>();
            if (!ReadMesh(mesh, vertices, uvs, triangles))
            {
                Vector3 size = worldBounds.size;
                shape.WorldArea = 2f * (size.x * size.y + size.y * size.z + size.z * size.x);
                return shape;
            }
            return Measure(shape, vertices, uvs, triangles, transform.localToWorldMatrix);
        }

        /// <summary>Area, flatness, facet steps and UV density of triangle lists placed by <paramref name="matrix"/>.</summary>
        public static MeshShape Measure(MeshShape shape, List<Vector3> vertices, List<Vector2> uvs, List<List<int>> triangles, Matrix4x4 matrix)
        {
            shape.Readable = true;
            shape.Faces = triangles;
            var world = new Vector3[vertices.Count];
            shape.World = world;
            var corner = new int[vertices.Count];
            var corners = new Dictionary<(int, int, int), int>();
            for (int i = 0; i < world.Length; i++)
            {
                world[i] = matrix.MultiplyPoint3x4(vertices[i]);
                // Vertices split at UV seams or hard edges share a corner: one per millimetre.
                var key = (Mathf.RoundToInt(world[i].x * 1000f), Mathf.RoundToInt(world[i].y * 1000f), Mathf.RoundToInt(world[i].z * 1000f));
                if (!corners.TryGetValue(key, out corner[i])) { corner[i] = corners.Count; corners[key] = corner[i]; }
            }
            bool hasUv = uvs.Count == vertices.Count;
            var directions = new Dictionary<(int, int, int), float>();
            var density = new List<(float perMetre, float area)>();
            var edges = new Dictionary<(int, int), (Vector3 normal, float area, int faces)>();
            // Bends are summed twice: up to 35° (flat-faced shapes, where 45° chamfers and octagons are intended) and up to 60°
            // (organic shapes, where an eight-sided trunk is a coarse rounding).
            double facetSum = 0, facetWeight = 0, organicSum = 0, organicWeight = 0;
            float up = 0;
            shape.SubmeshUvPerMetre = new float[triangles.Count];
            for (int sub = 0; sub < triangles.Count; sub++)
            {
                List<int> indices = triangles[sub];
                var subDensity = new List<(float perMetre, float area)>();
                for (int t = 0; t + 2 < indices.Count; t += 3)
                {
                    int ia = indices[t], ib = indices[t + 1], ic = indices[t + 2];
                    // GPU index data is not validated by Unity's mesh API: skip anything pointing outside the vertices.
                    if ((uint)ia >= (uint)world.Length || (uint)ib >= (uint)world.Length || (uint)ic >= (uint)world.Length) continue;
                    Vector3 a = world[ia], b = world[ib], c = world[ic];
                    Vector3 cross = Vector3.Cross(b - a, c - a);
                    float doubled = cross.magnitude;
                    if (doubled < 1e-9f) continue;
                    float area = doubled * .5f;
                    shape.WorldArea += area;
                    Vector3 normal = cross / doubled;
                    if (normal.y >= .7f) up += area;
                    // Faces are grouped by direction only: a stone wall of many offset blocks is still flat-faced.
                    var direction = (Mathf.RoundToInt(normal.x * 6f), Mathf.RoundToInt(normal.y * 6f), Mathf.RoundToInt(normal.z * 6f));
                    directions.TryGetValue(direction, out float sum);
                    directions[direction] = sum + area;
                    foreach (var (p, q) in new[] { (ia, ib), (ib, ic), (ic, ia) })
                    {
                        int cp = corner[p], cq = corner[q];
                        if (cp == cq) continue;
                        var edge = cp < cq ? (cp, cq) : (cq, cp);
                        if (!edges.TryGetValue(edge, out var seen)) { edges[edge] = (normal, area, 1); continue; }
                        if (seen.faces == 1)
                        {
                            // Between two faces of a curved surface the bend is a facet step; corners from 60° up are always intended.
                            // Weighted by the smaller face, so thin chamfers on flat walls count little and broad facets much.
                            float bend = Vector3.Angle(seen.normal, normal);
                            float weight = Mathf.Min(seen.area, area);
                            if (bend > 1f && bend < FacetMaxBend) { facetSum += bend * weight; facetWeight += weight; }
                            if (bend > 1f && bend < 60f) { organicSum += bend * weight; organicWeight += weight; }
                        }
                        edges[edge] = (seen.normal, seen.area, seen.faces + 1);
                    }
                    if (hasUv)
                    {
                        Vector2 ua = uvs[ia], ub = uvs[ib], uc = uvs[ic];
                        float uvArea = Mathf.Abs((ub.x - ua.x) * (uc.y - ua.y) - (uc.x - ua.x) * (ub.y - ua.y)) * .5f;
                        var sample = (Mathf.Sqrt(uvArea / area), area);
                        density.Add(sample); subDensity.Add(sample);
                    }
                }
                shape.SubmeshUvPerMetre[sub] = subDensity.Count > 0 ? WeightedMedian(subDensity) : -1f;
            }
            if (shape.WorldArea <= 0) return shape;
            float planar = 0;
            foreach (float cluster in directions.Values)
                if (cluster >= PlanarClusterShare * shape.WorldArea) { planar += cluster; shape.Directions++; }
            shape.PlanarShare = planar / shape.WorldArea;
            shape.UpShare = up / shape.WorldArea;
            if (shape.PlanarShare < .5f) { facetSum = organicSum; facetWeight = organicWeight; }
            shape.FacetDegrees = facetWeight > 0 ? (float)(facetSum / facetWeight) : 0f;
            shape.CurvedShare = Mathf.Min(1f, (float)(facetWeight / shape.WorldArea));
            shape.UvPerMetre = WeightedMedian(density);
            return shape;
        }

        /// <summary>
        /// Positions, UV0 and triangle lists of a mesh. Imported meshes are usually not CPU-readable, and Play Mode
        /// refuses their CPU copy, so those are read back from their GPU vertex and index buffers.
        /// </summary>
        public static bool ReadMesh(Mesh mesh, List<Vector3> vertices, List<Vector2> uvs, List<List<int>> triangles)
        {
            vertices.Clear(); uvs.Clear(); triangles.Clear();
            try
            {
                if (mesh.isReadable)
                {
                    mesh.GetVertices(vertices);
                    mesh.GetUVs(0, uvs);
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        var list = new List<int>();
                        if (mesh.GetTopology(s) == MeshTopology.Triangles) mesh.GetTriangles(list, s);
                        triangles.Add(list);
                    }
                    return vertices.Count > 0;
                }
                int count = mesh.vertexCount;
                if (count == 0 || !mesh.HasVertexAttribute(VertexAttribute.Position)) return false;
                float[] positions = ReadAttribute(mesh, VertexAttribute.Position, 3, count);
                if (positions == null) return false;
                for (int v = 0; v < count; v++) vertices.Add(new Vector3(positions[3 * v], positions[3 * v + 1], positions[3 * v + 2]));
                float[] uv = mesh.HasVertexAttribute(VertexAttribute.TexCoord0) ? ReadAttribute(mesh, VertexAttribute.TexCoord0, 2, count) : null;
                if (uv != null) for (int v = 0; v < count; v++) uvs.Add(new Vector2(uv[2 * v], uv[2 * v + 1]));
                using (GraphicsBuffer buffer = mesh.GetIndexBuffer())
                {
                    var raw = new byte[buffer.count * buffer.stride];
                    buffer.GetData(raw);
                    bool wide = mesh.indexFormat == IndexFormat.UInt32;
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        SubMeshDescriptor sub = mesh.GetSubMesh(s);
                        var list = new List<int>(sub.indexCount);
                        triangles.Add(list);
                        if (sub.topology != MeshTopology.Triangles) continue;
                        for (int i = 0; i < sub.indexCount; i++)
                        {
                            int at = sub.indexStart + i;
                            int index = wide ? BitConverter.ToInt32(raw, at * 4) : BitConverter.ToUInt16(raw, at * 2);
                            list.Add(index + sub.baseVertex);
                        }
                    }
                }
                return true;
            }
            catch (Exception)
            {
                vertices.Clear(); uvs.Clear(); triangles.Clear();
                return false;
            }
        }

        private static float[] ReadAttribute(Mesh mesh, VertexAttribute attribute, int wanted, int count)
        {
            int stream = mesh.GetVertexAttributeStream(attribute), offset = mesh.GetVertexAttributeOffset(attribute);
            int dimension = Mathf.Min(wanted, mesh.GetVertexAttributeDimension(attribute)), stride = mesh.GetVertexBufferStride(stream);
            VertexAttributeFormat format = mesh.GetVertexAttributeFormat(attribute);
            int size = format == VertexAttributeFormat.Float32 || format == VertexAttributeFormat.UInt32 || format == VertexAttributeFormat.SInt32 ? 4
                : format == VertexAttributeFormat.Float16 || format == VertexAttributeFormat.UNorm16 || format == VertexAttributeFormat.SNorm16 ? 2
                : format == VertexAttributeFormat.UNorm8 || format == VertexAttributeFormat.SNorm8 ? 1 : 0;
            if (size == 0) return null;
            using (GraphicsBuffer buffer = mesh.GetVertexBuffer(stream))
            {
                var raw = new byte[buffer.count * buffer.stride];
                buffer.GetData(raw);
                var values = new float[count * wanted];
                for (int v = 0; v < count; v++)
                    for (int d = 0; d < dimension; d++)
                    {
                        int at = v * stride + offset + d * size;
                        if (at + size > raw.Length) return null;
                        float value;
                        switch (format)
                        {
                            case VertexAttributeFormat.Float32: value = BitConverter.ToSingle(raw, at); break;
                            case VertexAttributeFormat.Float16: value = Mathf.HalfToFloat(BitConverter.ToUInt16(raw, at)); break;
                            case VertexAttributeFormat.UNorm16: value = BitConverter.ToUInt16(raw, at) / 65535f; break;
                            case VertexAttributeFormat.SNorm16: value = Mathf.Max(-1f, BitConverter.ToInt16(raw, at) / 32767f); break;
                            case VertexAttributeFormat.UNorm8: value = raw[at] / 255f; break;
                            case VertexAttributeFormat.SNorm8: value = Mathf.Max(-1f, (sbyte)raw[at] / 127f); break;
                            default: return null;
                        }
                        values[v * wanted + d] = value;
                    }
                return values;
            }
        }

        private static float WeightedMedian(List<(float value, float weight)> samples)
        {
            if (samples.Count == 0) return 0;
            samples.Sort((x, y) => x.value.CompareTo(y.value));
            float total = 0;
            foreach (var s in samples) total += s.weight;
            float running = 0;
            foreach (var s in samples)
            {
                running += s.weight;
                if (running >= total * .5f) return s.value;
            }
            return samples[samples.Count - 1].value;
        }

        /// <summary>
        /// Geometry verdict: built-in primitives are placeholders unless they are flat (plane, quad, thin slab);
        /// flat-faced authored meshes fail only as bare blocks; curved meshes and terrain need a triangle density.
        /// Returns null when the geometry is acceptable for the tier.
        /// </summary>
        public static string GeometryFault(MeshShape shape, SurfaceTier tier)
        {
            Vector3 size = shape.WorldSize;
            float[] sorted = { size.x, size.y, size.z };
            Array.Sort(sorted);
            bool slab = sorted[0] <= .15f * sorted[1];
            switch (shape.Primitive)
            {
                case "Plane": case "Quad": return null;
                case "Cube": return slab ? null : "Low Poly: Platzhalter-Würfel (Grundkörper ohne Form)";
                case "Sphere": case "Capsule": case "Cylinder": return "Low Poly: Platzhalter-Grundkörper " + shape.Primitive;
            }
            if (!shape.Readable) return "Low Poly: Form nicht prüfbar (Mesh weder lesbar noch auf der GPU auslesbar)";
            if (shape.WorldArea <= 0) return null;
            if (shape.UpShare >= .8f)
            {
                // Ground: flat floors and paving are judged by their texture, rolling terrain by its vertex spacing.
                if (shape.PlanarShare >= .85f) return null;
                float perSquareMetre = shape.Triangles / shape.WorldArea, needed = TerrainDensity(tier);
                return perSquareMetre < needed
                    ? "Low Poly: Gelände " + Format(perSquareMetre) + " Dreiecke/m² < " + Format(needed) : null;
            }
            float limit = FacetLimit(tier);
            if (shape.CurvedShare >= .25f && shape.FacetDegrees > limit)
                return "Low Poly: Rundungen in " + Format(shape.FacetDegrees) + "°-Stufen > " + Format(limit) + "° (wirkt kantig)";
            // Neither flat-faced nor rounded: a handful of triangles in many directions is a crude lump.
            if (tier != SurfaceTier.Far && shape.PlanarShare < .5f && shape.CurvedShare < .25f && shape.Triangles < 60)
                return "Low Poly: grobe Form aus " + shape.Triangles + " Dreiecken";
            // Flat-faced architecture is judged by its texture; only a bare closed block fails as form.
            return shape.Triangles <= 12 && shape.Directions >= 4 && !slab ? "Low Poly: Blockform ohne Details (" + shape.Triangles + " Dreiecke)" : null;
        }

        /// <summary>
        /// Texture verdicts for one surface; an empty list means the texture meets its tier. <paramref name="texelsPerMetre"/>
        /// is negative when the mapping could not be measured.
        /// </summary>
        public static List<string> TextureFaults(TextureContent content, float tint, float texelsPerMetre, SurfaceTier tier,
            TextureContent normal = default)
        {
            var faults = new List<string>();
            int required = (int)tier;
            if (content.Size < required)
                faults.Add("Textur zu klein: " + content.Width + "x" + content.Height + " < " + required + "x" + required);
            if (!content.Read)
            {
                faults.Add("Textur nicht auslesbar");
                return faults;
            }
            float relief = normal.Read ? normal.Contrast * ReliefLight : 0f;
            // The colour layer is judged on its own detail; the normal map's relief counts only for structure below.
            if (content.EffectiveSize < required / 2)
                faults.Add("verwaschen: echtes Detail nur bis " + content.EffectiveSize + " px (hochskaliert oder weich)");
            float relative = RelativeContrast(content);
            float structure = Mathf.Sqrt(relative * relative + relief * relief);
            float visible = tint * Mathf.Sqrt(content.Contrast * content.Contrast + content.MeanLuminance * relief * content.MeanLuminance * relief);
            if (structure < MinimumContrast)
                faults.Add("strukturlos: Struktur " + Format(structure) + " < " + Format(MinimumContrast) + " (Farbe " + Format(relative) + ", Relief " + Format(relief) + ")");
            else if (visible < MinimumVisibleDeviation)
                faults.Add("strukturlos: zu dunkel eingefärbt, sichtbare Abweichung " + Format(visible) + " < " + Format(MinimumVisibleDeviation));
            float target = DensityTarget(tier);
            // Negative means the density could not be measured (no UVs); zero is a measured fault (collapsed mapping).
            if (texelsPerMetre >= 0f && texelsPerMetre < target)
                faults.Add("gestreckt: " + Mathf.FloorToInt(texelsPerMetre) + " px/m < " + Mathf.RoundToInt(target) + " px/m");
            return faults;
        }

        /// <summary>Luminance deviation over mean luminance: what stays visible under any lighting.</summary>
        public static float RelativeContrast(TextureContent content) => content.Contrast / Mathf.Max(content.MeanLuminance, .02f);

        public static string Format(float value) => value.ToString(value < 10f ? "0.###" : "0", CultureInfo.InvariantCulture);
    }
}
