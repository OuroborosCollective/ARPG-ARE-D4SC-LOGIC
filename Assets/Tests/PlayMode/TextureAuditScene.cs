using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Rendering;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>One material slot of one visible renderer, with its tier and every reason it fails that tier.</summary>
    [Serializable]
    public sealed class SurfaceFinding
    {
        public string Label, Group, Root, Material, Shader, Texture, TexturePath, TextureSource, Mesh, Skipped;
        /// <summary>Ordinal of the renderer within the audit: slots of one object share it.</summary>
        public int Object;
        public SurfaceTier Tier;
        public float Reach, Route, Largest, Contrast, TexelsPerMetre, Area, Planar, Up, Facet, Curved, NormalRelief;
        public int TextureWidth, TextureHeight, Effective, Triangles;
        public bool Actor, NormalMap;
        public List<string> Faults = new List<string>();
        public bool Failed => Skipped == null && Faults.Count > 0;
    }

    [Serializable]
    public sealed class AuditReport
    {
        public string Area, Title, Unity, Utc, BuildTarget, Note;
        public bool PrivateArt;
        public int Surfaces, Failed, Skipped, MainFailed, SideFailed, FarFailed, Inactive;
        public List<SurfaceFinding> Findings = new List<SurfaceFinding>();
    }

    /// <summary>
    /// Walkable cells of the current area (1 m grid from the Core's own <c>CanStand</c>), the main route from the
    /// player's arrival to the passage, people, enemies and loot, and for every cell the distance to both.
    /// </summary>
    public sealed class WalkGrid
    {
        public int MinX, MinZ, Width, Depth;
        public bool[] Walk;
        public float[] Reach, Route;
        public int RouteCells, WalkCells;

        private int Index(int x, int z) => (z - MinZ) * Width + (x - MinX);
        private static long Centre(int metre) => metre * 1000L + 500L;

        public static WalkGrid Build(Func<long, long, bool> canStand, Rect area, long spawnX, long spawnZ,
            IEnumerable<(long x, long z)> places)
        {
            var grid = new WalkGrid
            {
                MinX = Mathf.FloorToInt(area.xMin), MinZ = Mathf.FloorToInt(area.yMin),
            };
            grid.Width = Mathf.Max(1, Mathf.CeilToInt(area.xMax) - grid.MinX);
            grid.Depth = Mathf.Max(1, Mathf.CeilToInt(area.yMax) - grid.MinZ);
            int n = grid.Width * grid.Depth;
            grid.Walk = new bool[n];
            for (int z = 0; z < grid.Depth; z++)
                for (int x = 0; x < grid.Width; x++)
                    if (canStand(Centre(grid.MinX + x), Centre(grid.MinZ + z))) { grid.Walk[z * grid.Width + x] = true; grid.WalkCells++; }
            grid.Reach = grid.Distances(grid.Walk);
            var route = new bool[n];
            int start = grid.Nearest((int)Math.Floor(spawnX / 1000.0), (int)Math.Floor(spawnZ / 1000.0), null);
            if (start >= 0)
            {
                var parent = new int[n];
                for (int i = 0; i < n; i++) parent[i] = -2;
                var queue = new Queue<int>();
                parent[start] = -1; queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    int c = queue.Dequeue(), cx = c % grid.Width, cz = c / grid.Width;
                    foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        int x = cx + dx, z = cz + dz;
                        if (x < 0 || z < 0 || x >= grid.Width || z >= grid.Depth) continue;
                        int next = z * grid.Width + x;
                        if (!grid.Walk[next] || parent[next] != -2) continue;
                        parent[next] = c; queue.Enqueue(next);
                    }
                }
                route[start] = true;
                foreach (var (px, pz) in places)
                {
                    int goal = grid.Nearest((int)Math.Floor(px / 1000.0), (int)Math.Floor(pz / 1000.0), parent);
                    for (int c = goal; c >= 0; c = parent[c]) route[c] = true;
                }
            }
            foreach (bool r in route) if (r) grid.RouteCells++;
            grid.Route = grid.Distances(route);
            return grid;
        }

        /// <summary>Nearest walkable cell within 3 m (and reached from the arrival when <paramref name="reached"/> is given).</summary>
        private int Nearest(int mx, int mz, int[] reached)
        {
            int best = -1; float bestDistance = float.MaxValue;
            for (int dz = -3; dz <= 3; dz++)
                for (int dx = -3; dx <= 3; dx++)
                {
                    int x = mx + dx - MinX, z = mz + dz - MinZ;
                    if (x < 0 || z < 0 || x >= Width || z >= Depth) continue;
                    int i = z * Width + x;
                    if (!Walk[i] || (reached != null && reached[i] == -2)) continue;
                    float d = dx * dx + dz * dz;
                    if (d < bestDistance) { bestDistance = d; best = i; }
                }
            return best;
        }

        /// <summary>Two-pass chamfer distance (1, √2) in metres to the nearest marked cell.</summary>
        private float[] Distances(bool[] seeds)
        {
            const float diagonal = 1.41421356f;
            var d = new float[seeds.Length];
            for (int i = 0; i < d.Length; i++) d[i] = seeds[i] ? 0f : float.MaxValue / 4f;
            for (int z = 0; z < Depth; z++)
                for (int x = 0; x < Width; x++)
                {
                    int i = z * Width + x;
                    if (x > 0) d[i] = Mathf.Min(d[i], d[i - 1] + 1f);
                    if (z > 0)
                    {
                        d[i] = Mathf.Min(d[i], d[i - Width] + 1f);
                        if (x > 0) d[i] = Mathf.Min(d[i], d[i - Width - 1] + diagonal);
                        if (x < Width - 1) d[i] = Mathf.Min(d[i], d[i - Width + 1] + diagonal);
                    }
                }
            for (int z = Depth - 1; z >= 0; z--)
                for (int x = Width - 1; x >= 0; x--)
                {
                    int i = z * Width + x;
                    if (x < Width - 1) d[i] = Mathf.Min(d[i], d[i + 1] + 1f);
                    if (z < Depth - 1)
                    {
                        d[i] = Mathf.Min(d[i], d[i + Width] + 1f);
                        if (x < Width - 1) d[i] = Mathf.Min(d[i], d[i + Width + 1] + diagonal);
                        if (x > 0) d[i] = Mathf.Min(d[i], d[i + Width - 1] + diagonal);
                    }
                }
            return d;
        }

        /// <summary>Smallest distance inside the renderer's ground footprint; outside the grid counts as far.</summary>
        public float Smallest(float[] field, Bounds bounds)
        {
            int x0 = Mathf.Max(MinX, Mathf.FloorToInt(bounds.min.x)), x1 = Mathf.Min(MinX + Width - 1, Mathf.FloorToInt(bounds.max.x));
            int z0 = Mathf.Max(MinZ, Mathf.FloorToInt(bounds.min.z)), z1 = Mathf.Min(MinZ + Depth - 1, Mathf.FloorToInt(bounds.max.z));
            if (x0 > x1 || z0 > z1) return float.MaxValue;
            float best = float.MaxValue;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                    best = Mathf.Min(best, field[Index(x, z)]);
            return best;
        }
    }

    /// <summary>Collects every visible renderer of the running game, judges it against its tier and writes the report.</summary>
    public static class TextureAuditScene
    {
        // Shaders that never sample their colour through a material slot: textures they read as globals.
        private static readonly Dictionary<string, string[]> GlobalTextures = new Dictionary<string, string[]>
        { ["ARE/World/Schneeasche"] = new[] { "_AREAshPainting" } };

        private static readonly HashSet<string> Auxiliary = new HashSet<string>
        {
            "_EmissionMap", "_MetallicGlossMap", "_OcclusionMap", "_ParallaxMap", "_SpecGlossMap", "_DetailMask",
            "_DetailAlbedoMap", "_ClearCoatMap", "_MaskMap", "_SmoothnessMap", "_HeightMap", "_GlowMap", "_SpecularMap"
        };

        private static readonly string[] EffectShaders = { "Sky", "Flame", "Atmosphere", "Particle", "UI/", "Sprite", "Text", "Hidden/" };
        /// <summary>
        /// Grass tufts are passive scatter assets and need no texture work (owner, 5.12.2026): the flora scatter's
        /// "AshFloraGrass", the build catalogue's "AshGrass" and the court's "Witwengras"/"Rispengras" tufts.
        /// Ground strips such as the "Grass verge" are larger and stay audited.
        /// </summary>
        public static bool IsScatterGrass(Renderer renderer)
        {
            Vector3 size = renderer.bounds.size;
            if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > ScatterGrassMetres) return false;
            for (Transform t = renderer.transform; t != null; t = t.parent)
                if (t.name.IndexOf("Gras", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>Largest extent of one grass tuft; a larger grass object is ground, not scatter.</summary>
        public const float ScatterGrassMetres = 2.5f;

        private static readonly string[] SignalNames = { "Passage", "Warning", "Marker", "Indicator", "Highlight", "Telegraph", "Selection", "Door_Seal", "Shadow_Blob", "Aim" };

        private struct Candidate { public Texture Texture; public string Property; public Vector2 Tiling; }

        public static AuditReport Audit(string area, string title, Func<long, long, bool> canStand, long playerX, long playerZ,
            IEnumerable<(long x, long z)> places)
        {
            var report = new AuditReport
            {
                Area = area, Title = title, Unity = Application.unityVersion,
                Utc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC",
                PrivateArt = Resources.Load<GameObject>("ARE/Visuals/AshCrate") != null,
#if UNITY_EDITOR
                BuildTarget = UnityEditor.EditorUserBuildSettings.activeBuildTarget.ToString(),
#endif
                Note = "Geprüft werden die beim Eintreffen aktiven Renderer; entfernungsabhängig ausgeblendete Teile fehlen."
            };
            var all = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var lowerLods = new HashSet<Renderer>();
            foreach (var group in UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
            {
                LOD[] lods = group.GetLODs();
                var first = new HashSet<Renderer>(lods.Length > 0 ? lods[0].renderers.Where(r => r != null) : Enumerable.Empty<Renderer>());
                for (int i = 1; i < lods.Length; i++)
                    foreach (var r in lods[i].renderers) if (r != null && !first.Contains(r)) lowerLods.Add(r);
            }
            var visible = new List<Renderer>();
            foreach (var r in all)
            {
                if (!r.gameObject.activeInHierarchy || !r.enabled) { report.Inactive++; continue; }
                if (r.forceRenderingOff || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly || lowerLods.Contains(r)) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || r is BillboardRenderer || r is SpriteRenderer) continue;
                if (r.gameObject.layer == 5 || r.GetComponent<TextMesh>() != null || r.GetComponent("TextMeshPro") != null) continue;
                if (r is MeshRenderer && MeshOf(r) == null) continue;
                visible.Add(r);
            }
            Rect box = new Rect(playerX / 1000f, playerZ / 1000f, 0f, 0f);
            foreach (var r in visible)
            {
                Bounds b = r.bounds;
                box = Rect.MinMaxRect(Mathf.Min(box.xMin, b.min.x), Mathf.Min(box.yMin, b.min.z), Mathf.Max(box.xMax, b.max.x), Mathf.Max(box.yMax, b.max.z));
            }
            float px = playerX / 1000f, pz = playerZ / 1000f;
            box = Rect.MinMaxRect(Mathf.Max(box.xMin, px - 300f), Mathf.Max(box.yMin, pz - 300f), Mathf.Min(box.xMax, px + 300f), Mathf.Min(box.yMax, pz + 300f));
            var grid = WalkGrid.Build(canStand, box, playerX, playerZ, places);
            report.Note += " Nicht geprüft, weil gerade ausgeblendet: " + report.Inactive + " Renderer. Begehbare Zellen: " + grid.WalkCells +
                ", Hauptweg-Zellen: " + grid.RouteCells + ".";
            for (int i = 0; i < visible.Count; i++)
                foreach (var finding in Judge(visible[i], grid)) { finding.Object = i; report.Findings.Add(finding); }
            report.Surfaces = report.Findings.Count(f => f.Skipped == null);
            report.Skipped = report.Findings.Count(f => f.Skipped != null);
            report.Failed = report.Findings.Count(f => f.Failed);
            report.MainFailed = report.Findings.Count(f => f.Failed && f.Tier == SurfaceTier.Main);
            report.SideFailed = report.Findings.Count(f => f.Failed && f.Tier == SurfaceTier.Side);
            report.FarFailed = report.Findings.Count(f => f.Failed && f.Tier == SurfaceTier.Far);
            return report;
        }

        /// <summary>Judge every material slot of one renderer against the tier its place in the area gives it.</summary>
        public static List<SurfaceFinding> Judge(Renderer renderer, WalkGrid grid)
        {
            var findings = new List<SurfaceFinding>();
            var block = new MaterialPropertyBlock();
            Mesh mesh = MeshOf(renderer);
            Bounds bounds = renderer.bounds;
            MeshShape shape = TextureAudit.Shape(mesh, renderer.transform, bounds);
            bool actor = renderer is SkinnedMeshRenderer || renderer.GetComponentInParent<Animator>() != null;
            float reach = grid.Smallest(grid.Reach, bounds), route = grid.Smallest(grid.Route, bounds);
            float largest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            SurfaceTier tier = TextureAudit.Classify(reach, route, largest, actor);
            string label = renderer.gameObject.name;
            string signal = SignalNames.FirstOrDefault(s => label.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0);
            bool scatterGrass = IsScatterGrass(renderer);
            Material[] materials = renderer.sharedMaterials;
            // Alpha-tested cards (leaves, ferns, banners) take their shape from the texture's silhouette, not from triangles.
            bool cards = materials.Length > 0 && materials.All(m => m != null && IsCutout(m));
            string geometry = cards ? null : TextureAudit.GeometryFault(shape, tier);
            for (int slot = 0; slot < Mathf.Max(1, materials.Length); slot++)
            {
                Material material = slot < materials.Length ? materials[slot] : null;
                var finding = new SurfaceFinding
                {
                    Label = label, Group = GroupOf(label), Root = GroupOf(renderer.transform.root.name),
                    Material = material != null ? material.name : "(kein Material)",
                    Shader = material != null ? material.shader.name : "", Mesh = mesh != null ? mesh.name : "",
                    Tier = tier, Reach = Round(reach), Route = Round(route), Largest = Round(largest),
                    Triangles = shape.Triangles, Actor = actor, Area = Round(shape.WorldArea),
                    Planar = Mathf.Round(shape.PlanarShare * 100f) / 100f, Up = Mathf.Round(shape.UpShare * 100f) / 100f,
                    Facet = Round(shape.FacetDegrees), Curved = Mathf.Round(shape.CurvedShare * 100f) / 100f
                };
                findings.Add(finding);
                if (signal != null) { finding.Skipped = "Spielsignal (" + signal + ")"; continue; }
                if (scatterGrass) { finding.Skipped = "passives Streu-Asset (Grasbüschel, Owner 5.12.2026)"; continue; }
                if (reach == float.MaxValue) { finding.Skipped = "außerhalb des Prüfbereichs (über 300 m)"; continue; }
                if (material == null) { finding.Faults.Add("kein Material"); continue; }
                if (material.renderQueue >= 3000 || EffectShaders.Any(s => material.shader.name.IndexOf(s, StringComparison.Ordinal) >= 0))
                { finding.Skipped = "Effekt/transparent (" + material.shader.name + ")"; continue; }
                if (geometry != null) finding.Faults.Add(geometry);
                block.Clear();
                if (renderer.HasPropertyBlock())
                {
                    renderer.GetPropertyBlock(block, slot);
                    if (block.isEmpty) renderer.GetPropertyBlock(block);
                }
                JudgeTexture(material, block, shape, slot, tier, finding);
            }
            return findings;
        }

        // GetComponent returns a fake null in the Editor, so no ?. on its result.
        private static Mesh MeshOf(Renderer renderer)
        {
            if (renderer is SkinnedMeshRenderer skinned) return skinned.sharedMesh;
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            return filter != null ? filter.sharedMesh : null;
        }

        private static void JudgeTexture(Material material, MaterialPropertyBlock block, MeshShape shape, int slot, SurfaceTier tier, SurfaceFinding finding)
        {
            float uvPerMetre = shape.SubmeshUvPerMetre != null && slot < shape.SubmeshUvPerMetre.Length && shape.SubmeshUvPerMetre[slot] > 0f
                ? shape.SubmeshUvPerMetre[slot] : shape.UvPerMetre;
            var candidates = new List<Candidate>();
            Texture normalMap = null;
            Shader shader = material.shader;
            for (int i = 0; i < shader.GetPropertyCount(); i++)
            {
                if (shader.GetPropertyType(i) != ShaderPropertyType.Texture || shader.GetPropertyTextureDimension(i) != TextureDimension.Tex2D) continue;
                string name = shader.GetPropertyName(i);
                Texture texture = !block.isEmpty && block.HasTexture(name) ? block.GetTexture(name) : material.GetTexture(name);
                if (texture == null) continue;
                if ((shader.GetPropertyFlags(i) & ShaderPropertyFlags.Normal) != 0 || name.IndexOf("Normal", StringComparison.OrdinalIgnoreCase) >= 0
                    || name.IndexOf("Bump", StringComparison.OrdinalIgnoreCase) >= 0 || IsNormalImport(texture))
                {
                    finding.NormalMap = true;
                    if (name != "_DetailNormalMap" && (normalMap == null || texture.width * texture.height > normalMap.width * normalMap.height)) normalMap = texture;
                    continue;
                }
                if (Auxiliary.Contains(name)) continue;
                Vector2 tiling = material.GetTextureScale(name);
                if (!block.isEmpty && block.HasVector(name + "_ST")) { Vector4 st = block.GetVector(name + "_ST"); tiling = new Vector2(st.x, st.y); }
                if (candidates.All(c => c.Texture != texture)) candidates.Add(new Candidate { Texture = texture, Property = name, Tiling = tiling });
            }
            if (GlobalTextures.TryGetValue(shader.name, out string[] globals))
                foreach (string global in globals)
                {
                    Texture texture = Shader.GetGlobalTexture(global);
                    if (texture != null && candidates.All(c => c.Texture != texture)) candidates.Add(new Candidate { Texture = texture, Property = global, Tiling = Vector2.one });
                }
            if (candidates.Count == 0)
            {
                finding.Faults.Add("keine Textur: nur Flachfarbe (" + shader.name + ")");
                return;
            }
            float metres = 0f;
            if (material.HasProperty("_Metres")) metres = !block.isEmpty && block.HasFloat("_Metres") ? block.GetFloat("_Metres") : material.GetFloat("_Metres");
            bool cutout = IsCutout(material);
            float tint = TintLuminance(material);
            TextureContent relief = normalMap != null ? TextureAudit.Measure(normalMap, false, true) : default;
            if (relief.Read) finding.NormalRelief = Mathf.Round(relief.Contrast * 1000f) / 1000f;
            // A tiled detail albedo map gives close-up structure on top of a wide base map.
            float detailDensity = 0f;
            Texture detail = material.HasProperty("_DetailAlbedoMap") ? material.GetTexture("_DetailAlbedoMap") : null;
            if (detail != null && uvPerMetre > 0f)
            {
                Vector2 tile = material.GetTextureScale("_DetailAlbedoMap");
                detailDensity = uvPerMetre * Mathf.Sqrt((float)detail.width * detail.height) * Mathf.Sqrt(Mathf.Abs(tile.x * tile.y));
            }
            List<string> best = null; Candidate chosen = default; TextureContent chosenContent = default; float chosenDensity = 0;
            foreach (var candidate in candidates)
            {
                TextureContent content = TextureAudit.Measure(candidate.Texture, cutout);
                float texels = Mathf.Sqrt((float)candidate.Texture.width * candidate.Texture.height);
                float density = metres > 0f ? texels / metres
                    : uvPerMetre > 0f ? uvPerMetre * texels * Mathf.Sqrt(Mathf.Abs(candidate.Tiling.x * candidate.Tiling.y)) : 0f;
                if (density > 0f) density = Mathf.Max(density, detailDensity);
                List<string> faults = TextureAudit.TextureFaults(content, tint, density, tier, relief);
                if (best == null || faults.Count < best.Count || (faults.Count == best.Count && content.Size > chosenContent.Size))
                { best = faults; chosen = candidate; chosenContent = content; chosenDensity = density; }
            }
            finding.Faults.AddRange(best);
            finding.Texture = chosen.Texture.name + " (" + chosen.Property + ")";
            finding.TextureWidth = chosenContent.Width; finding.TextureHeight = chosenContent.Height;
            finding.Effective = chosenContent.EffectiveSize; finding.Contrast = Mathf.Round(TextureAudit.RelativeContrast(chosenContent) * 1000f) / 1000f;
            finding.TexelsPerMetre = Round(chosenDensity);
#if UNITY_EDITOR
            finding.TexturePath = UnityEditor.AssetDatabase.GetAssetPath(chosen.Texture);
            if (UnityEditor.AssetImporter.GetAtPath(finding.TexturePath) is UnityEditor.TextureImporter importer)
            {
                importer.GetSourceTextureWidthAndHeight(out int sw, out int sh);
                var android = importer.GetPlatformTextureSettings("Android");
                finding.TextureSource = "Quelle " + sw + "x" + sh + (android.overridden ? ", Android max " + android.maxTextureSize : ", max " + importer.maxTextureSize);
            }
#endif
        }

        private static bool IsCutout(Material material) =>
            material.renderQueue >= 2450 && material.renderQueue < 3000 || (material.HasProperty("_AlphaClip") && material.GetFloat("_AlphaClip") > .5f);

        private static bool IsNormalImport(Texture texture)
        {
#if UNITY_EDITOR
            return UnityEditor.AssetImporter.GetAtPath(UnityEditor.AssetDatabase.GetAssetPath(texture)) is UnityEditor.TextureImporter importer
                && importer.textureType == UnityEditor.TextureImporterType.NormalMap;
#else
            return false;
#endif
        }

        /// <summary>Colour tint multiplied onto the texture: a dark tint hides the texture's structure.</summary>
        private static float TintLuminance(Material material)
        {
            string property = material.HasProperty("_BaseColor") ? "_BaseColor" : material.HasProperty("_Color") ? "_Color" : null;
            if (property == null) return 1f;
            Color c = material.GetColor(property);
            return Mathf.Clamp01(.2126f * Mathf.Clamp01(c.r) + .7152f * Mathf.Clamp01(c.g) + .0722f * Mathf.Clamp01(c.b));
        }

        private static readonly Regex Numbering = new Regex(@"(\s*\(Clone\)|[\s_\-]*\(?-?\d+\)?)$", RegexOptions.Compiled);

        /// <summary>Label without clone marks and trailing numbering, so that repeated pieces form one row.</summary>
        public static string GroupOf(string label)
        {
            string group = label ?? "";
            for (int i = 0; i < 6; i++)
            {
                string shorter = Numbering.Replace(group, "");
                if (shorter == group || shorter.Length == 0) break;
                group = shorter;
            }
            return group;
        }

        private static float Round(float value) => value >= float.MaxValue / 8f ? -1f : Mathf.Round(value * 10f) / 10f;

        private static string TierName(SurfaceTier tier) => tier == SurfaceTier.Main ? "Hauptweg/nah (1024)" : tier == SurfaceTier.Side ? "Nebenweg/klein (512)" : "Ferne (256)";

        /// <summary>Where the reports go: ASHEN_TEXTURE_AUDIT_OUTPUT, else Logs/TextureAudit beside Assets (ignored by Git).</summary>
        public static string OutputFolder()
        {
            string folder = Environment.GetEnvironmentVariable("ASHEN_TEXTURE_AUDIT_OUTPUT");
            if (string.IsNullOrEmpty(folder)) folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs", "TextureAudit");
            Directory.CreateDirectory(folder);
            return folder;
        }

        /// <summary>Write the area report (Markdown and JSON) and refresh the index over all areas; returns the Markdown path.</summary>
        public static string Write(AuditReport report)
        {
            string folder = OutputFolder();
            File.WriteAllText(Path.Combine(folder, report.Area + ".json"), JsonUtility.ToJson(report, true));
            string path = Path.Combine(folder, report.Area + ".md");
            File.WriteAllText(path, Markdown(report));
            WriteIndex(folder);
            return path;
        }

        public static string Markdown(AuditReport report)
        {
            var md = new StringBuilder();
            md.AppendLine("# Textur-Audit: " + report.Title + " (" + report.Area + ")").AppendLine();
            md.AppendLine("Stand " + report.Utc + " · Unity " + report.Unity + (report.BuildTarget != null ? " · Ziel " + report.BuildTarget : "") +
                " · private Kunst " + (report.PrivateArt ? "geladen" : "fehlt (öffentlicher Ersatz)"));
            md.AppendLine().AppendLine("Regel (Owner, 5.12.2026): Hauptwege, Wände, nahe zentrale Objekte und Figuren ≥ 1024², Nebenwege und kleine Dinge ≥ 512², ferne Flächen ≥ 256². " +
                "Zusätzlich: echtes Detail mindestens halbe Stufengröße, relativer Kontrast ≥ " + TextureAudit.Format(TextureAudit.MinimumContrast) + " (oder Normal-Map-Relief ≥ " + TextureAudit.Format(TextureAudit.MinimumNormalRelief) + ")" +
                ", Texeldichte ≥ 128/64/32 px/m (6,5-m-Spielkamera auf dem Tab A9), keine Platzhalter-Grundkörper, Blockformen oder kantig gestuften Rundungen " +
                "(≤ 15°/22,5°/30° je Facette; Fasen und Achtecke ab 35° gelten als gewollte Kanten). Grasbüschel sind als passive Streu-Assets ausgenommen (Owner, 5.12.2026).");
            md.AppendLine().AppendLine(report.Note).AppendLine();
            md.AppendLine("**Ergebnis: " + report.Failed + " von " + report.Surfaces + " sichtbaren Flächen bestehen nicht** " +
                "(Hauptweg/nah " + report.MainFailed + " · Nebenweg/klein " + report.SideFailed + " · Ferne " + report.FarFailed + "); " +
                report.Skipped + " nicht bewertet (Effekte, Signale, Grasbüschel).").AppendLine();
            foreach (SurfaceTier tier in new[] { SurfaceTier.Main, SurfaceTier.Side, SurfaceTier.Far })
            {
                var rows = Rows(report.Findings.Where(f => f.Failed && f.Tier == tier));
                if (rows.Count == 0) continue;
                md.AppendLine("## Nacharbeit – " + TierName(tier)).AppendLine();
                md.AppendLine("| Objekt (in) | Anzahl | Gründe | Texturen | Mesh | Abstand Weg / Route |");
                md.AppendLine("|---|---:|---|---|---|---|");
                foreach (var row in rows)
                {
                    var f = row.First();
                    var textures = row.Where(x => x.Faults.Count > 0).GroupBy(x => x.Material).Select(m =>
                    {
                        var t = m.First();
                        return t.Texture == null ? t.Material + ": keine Textur" : t.Material + ": " + t.Texture + " " + t.TextureWidth + "x" + t.TextureHeight + ", Detail " + t.Effective +
                            ", Kontrast " + TextureAudit.Format(t.Contrast) + (t.NormalMap ? ", Normal Map Relief " + TextureAudit.Format(t.NormalRelief) : ", ohne Normal Map") +
                            (t.TexelsPerMetre > 0 ? ", " + t.TexelsPerMetre + " px/m" : "") +
                            (string.IsNullOrEmpty(t.TextureSource) ? "" : ", " + t.TextureSource) + (string.IsNullOrEmpty(t.TexturePath) ? "" : " `" + t.TexturePath + "`");
                    });
                    md.AppendLine("| " + Cell(f.Group + (f.Root != f.Group ? " (" + f.Root + ")" : "")) + " | " + Objects(row) + " | " +
                        Cell(string.Join("; ", row.SelectMany(x => x.Faults).Distinct())) + " | " + Cell(string.Join("<br>", textures)) + " | " +
                        Cell(f.Mesh + " (" + f.Triangles + " Dreiecke" + (f.Facet > 0 ? ", Facetten " + TextureAudit.Format(f.Facet) + "°" : "") + ")") + " | " +
                        Metres(row.Min(x => x.Reach)) + " / " + Metres(row.Min(x => x.Route)) + " |");
                }
                md.AppendLine();
            }
            var passed = Rows(report.Findings.Where(f => f.Skipped == null && !f.Failed));
            if (passed.Count > 0)
            {
                md.AppendLine("## Bestanden").AppendLine();
                foreach (var row in passed)
                {
                    var f = row.First();
                    md.AppendLine("- " + f.Group + " ×" + Objects(row) + " – " + TierName(f.Tier) + ", " + (f.Texture ?? "") + " " + f.TextureWidth + "x" + f.TextureHeight);
                }
                md.AppendLine();
            }
            var skipped = Rows(report.Findings.Where(f => f.Skipped != null));
            if (skipped.Count > 0)
            {
                md.AppendLine("## Nicht bewertet").AppendLine();
                foreach (var row in skipped) md.AppendLine("- " + row.First().Group + " ×" + Objects(row) + " – " + row.First().Skipped);
            }
            return md.ToString();
        }

        /// <summary>One row per object kind (label and mesh); its material slots are listed inside the row.</summary>
        private static List<IGrouping<string, SurfaceFinding>> Rows(IEnumerable<SurfaceFinding> findings) =>
            findings.GroupBy(f => f.Group + "|" + f.Mesh).OrderByDescending(Objects).ThenBy(g => g.Key, StringComparer.Ordinal).ToList();

        private static int Objects(IEnumerable<SurfaceFinding> row) => row.Select(f => f.Object).Distinct().Count();

        private static string Cell(string text) => (text ?? "").Replace("|", "/").Replace("\n", " ");
        private static string Metres(float value) => value < 0 ? "–" : TextureAudit.Format(value) + " m";

        /// <summary>One line per audited area, rebuilt from the JSON reports in the folder.</summary>
        private static void WriteIndex(string folder)
        {
            var md = new StringBuilder("# Textur-Audit – Übersicht\n\n| Gebiet | nicht bestanden | Flächen | Hauptweg/nah | Nebenweg/klein | Ferne | private Kunst | Stand |\n|---|---:|---:|---:|---:|---:|---|---|\n");
            foreach (string file in Directory.GetFiles(folder, "*.json").OrderBy(f => f, StringComparer.Ordinal))
            {
                AuditReport r;
                try { r = JsonUtility.FromJson<AuditReport>(File.ReadAllText(file)); }
                catch (Exception) { continue; }
                if (r == null || string.IsNullOrEmpty(r.Area)) continue;
                md.Append("| [" + r.Title + "](" + r.Area + ".md) | " + r.Failed + " | " + r.Surfaces + " | " + r.MainFailed + " | " + r.SideFailed + " | " + r.FarFailed +
                    " | " + (r.PrivateArt ? "ja" : "nein") + " | " + r.Utc + " |\n");
            }
            File.WriteAllText(Path.Combine(folder, "README.md"), md.ToString());
        }

        /// <summary>Short failure message for the test runner: totals and the largest rework groups.</summary>
        public static string Summary(AuditReport report, string path)
        {
            var text = new StringBuilder();
            text.Append(report.Title + ": " + report.Failed + " von " + report.Surfaces + " Flächen bestehen nicht (Hauptweg/nah " + report.MainFailed +
                ", Nebenweg/klein " + report.SideFailed + ", Ferne " + report.FarFailed + "). Bericht: " + path);
            var groups = report.Findings.Where(f => f.Failed).GroupBy(f => f.Group)
                .OrderBy(g => g.Max(f => (int)f.Tier) == 1024 ? 0 : 1).ThenByDescending(Objects).Take(15);
            foreach (var row in groups)
                text.Append("\n- " + row.Key + " ×" + Objects(row) + " [" + row.Max(f => (int)f.Tier) + "]: " + string.Join("; ", row.SelectMany(f => f.Faults).Distinct().Take(2)));
            return text.ToString();
        }
    }
}
