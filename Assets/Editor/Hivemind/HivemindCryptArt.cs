using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AreArpg.UnityClient;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace AreArpg.EditorTools
{
    /// <summary>
    /// Builds the procedural crypt's modules from the purchased "Modular Dungeon - Dungeon Building Kit" by Hivemind
    /// (owner decision 2026-12-09). The kit is private (imported under Assets/PrivateArt, never committed); this file
    /// only names its parts. The kit is laid out on an 8 m grid while the crypt's Core cells are 4 m, so architecture is
    /// built at half size and props keep their real size.
    /// Same contract as <see cref="DarkFantasyCryptArt"/>: one combined mesh per visual at one chosen detail level,
    /// materials converted to URP/Lit, no colliders, lights or particle systems; candle flames become marker nodes that
    /// the game dresses with its own flame. The kit's own Shader Graph keeps its crevice shading in an ORM map that
    /// URP/Lit does not read; that shading is baked into a private copy of the colour map. Stone stays matt without
    /// reflections (cheaper on phones, and no sky sheen underground).
    /// Visuals built here replace those of the dark fantasy set; the hanging lantern, the skull pillar of the burial
    /// vault and the stone with a book (DungeonProp2) stay from that set, because the kit has none of them.
    /// </summary>
    public static class HivemindCryptArt
    {
        public const string KitRoot = "Assets/PrivateArt/HIVEMIND/ModularDungeon";
        /// <summary>Private folder for converted materials, baked colour maps and combined meshes. Never committed.</summary>
        public const string WorkFolder = "Assets/PrivateArt/HIVEMIND/CryptBuild";
        const string KitPrefabs = KitRoot + "/Art/Prefabs/";
        /// <summary>Scale of the kit's architecture: its 8 m modules close one 4 m tile of the crypt.</summary>
        public const float Architecture = .5f;
        const float Tile = CryptDungeonDressing.TileMetres;
        /// <summary>
        /// Detail level of the halved architecture. At half size a module covers as much of the screen as the kit's
        /// full-size module does from twice the distance, which is where the kit switches to its next level.
        /// </summary>
        const int ArchitectureLod = 1;
        /// <summary>The kit's corridor wall is 0.32 m thick; scaled and centred on the tile border its face lies here.</summary>
        const float WallFront = .32f * Architecture * .5f;
        /// <summary>Top of the kit's skirting moulding (1.43 m) after scaling: decorated walls stand candles on it.</summary>
        const float SkirtingTop = 1.43f * Architecture;
        /// <summary>Thickness of the kit's window wall (0.57 m) and cell wall (1.44 m) after scaling.</summary>
        const float WindowWallDepth = .57f * Architecture, CellWallDepth = 1.44f * Architecture;
        /// <summary>Top of the kit's small plinth (1.14 m) and low altar block (0.93 m) after scaling.</summary>
        const float ShrineTop = 1.14f * Architecture, AltarTop = .93f * Architecture;
        /// <summary>Colour maps are baked at this size; Android takes them at 1024 like the kit's own maps.</summary>
        const int BakeSize = 1024;
        /// <summary>The kit drives its candle wax with emission 24; the game's flames carry the light, the wax only glows.</summary>
        const float EmissionCap = 4f;
        internal const int FaceCentre = 0, FaceBack = 1, FaceFront = 2;

        sealed class Part
        {
            public string Prefab; public Vector3 At; public Vector3 Euler; public Vector3 Scale = Vector3.one;
            /// <summary>Target size along the part's own axes before turning; zero keeps <see cref="Scale"/> on that axis.</summary>
            public Vector3 Fit;
            /// <summary>Detail level of the kit's LOD group that becomes the game mesh.</summary>
            public int Lod;
            /// <summary><see cref="FaceCentre"/>, or the back or the front of the turned part on the plane z = At.z.</summary>
            public int Face;
            /// <summary>True: the top of the part lies at At.y (floors), otherwise its bottom does.</summary>
            public bool Top;
        }

        sealed class Piece
        {
            public readonly string Key; public readonly Part[] Parts;
            /// <summary>Extra marker nodes (name and position) besides those taken from the kit's candle flames.</summary>
            public KeyValuePair<string, Vector3>[] Markers = new KeyValuePair<string, Vector3>[0];
            /// <summary>Size of the glowing veil inside a passage frame; zero for none.</summary>
            public Vector2 Veil;
            public Piece(string key, params Part[] parts) { Key = key; Parts = parts; }
        }

        static readonly Dictionary<Material, Material> Converted = new Dictionary<Material, Material>();
        static readonly List<Mesh> Scratch = new List<Mesh>();
        static string ReportPath(bool partial)
        {
            return Path.Combine(Directory.GetCurrentDirectory(), partial ? "Library/HivemindCrypt/report-partial.txt" : "Library/HivemindCrypt/report.txt");
        }

        public static bool Installed { get { return AssetDatabase.IsValidFolder(KitRoot + "/Art/Prefabs"); } }

        /// <summary>True when this game visual was built from the kit in this workspace; older builders then leave it alone.</summary>
        public static bool Owns(string key)
        {
            return Installed && Keys().Contains(key) && File.Exists(MeshPath(key)) &&
                   Publishes(key, AssetDatabase.LoadAssetAtPath<GameObject>(DarkFantasyCryptArt.Visuals + key + ".prefab"));
        }

        /// <summary>
        /// Whether a game visual shows the kit's own combined mesh for this key. A prefab save that failed after the mesh
        /// was written leaves the old visual in place, and that visual stays the older builders' to restore.
        /// </summary>
        internal static bool Publishes(string key, GameObject prefab)
        {
            MeshFilter filter = prefab != null ? prefab.GetComponentInChildren<MeshFilter>(true) : null;
            return filter != null && filter.sharedMesh != null && AssetDatabase.GetAssetPath(filter.sharedMesh) == MeshPath(key);
        }

        public static string[] Keys() { return Pieces().Select(p => p.Key).ToArray(); }

        static string MeshPath(string key) { return WorkFolder + "/Meshes/" + key + ".asset"; }

        static Vector3 Uniform(float scale) { return Vector3.one * scale; }

        static Vector3 Yaw(float degrees) { return new Vector3(0f, degrees, 0f); }

        static Part P(string prefab, float x, float y, float z, float scale = 1f, float yaw = 0f, int lod = 0)
        {
            return new Part { Prefab = prefab, At = new Vector3(x, y, z), Euler = Yaw(yaw), Scale = Uniform(scale), Lod = lod };
        }

        /// <summary>The plain wall: the kit's corridor wall at half size, centred on the tile border, dressed on both faces.</summary>
        static Part Wall() { return P("SM_CorridorWall_01", 0f, 0f, 0f, Architecture, 90f, ArchitectureLod); }

        /// <summary>The kit's skirting moulding along the foot of a wall; its carved face looks along -z in the kit.</summary>
        static Part Skirting()
        {
            return new Part { Prefab = "SM_BorderSide_01", At = new Vector3(0f, 0f, WallFront), Euler = Yaw(180f), Scale = Uniform(Architecture),
                Fit = new Vector3(Tile, 0f, 0f), Face = FaceBack, Lod = ArchitectureLod + 1 };
        }

        /// <summary>A small group of the kit's candles standing on a surface at the given height.</summary>
        static Part[] Candles(float x, float y, float z)
        {
            return new[]
            {
                P("SM_CandleFat_01", x, y, z, 1f, 0f, 1), P("SM_CandleFat_02", x + .22f, y, z + .12f, 1f, 35f, 1),
                P("SM_CandleSlim_01", x - .2f, y, z + .1f, 1f, 0f, 1), P("SM_CandleSlim_02", x + .08f, y, z - .18f, 1f, 0f, 1),
            };
        }

        /// <summary>
        /// All visuals of the kit. Walls face +Z (towards the room), stand on y = 0 and are centred on their tile border
        /// like those of the older set, so the crypt places either set the same way.
        /// </summary>
        static Piece[] Pieces()
        {
            const float a = Architecture;
            const string bones = "SM_Chapel_BonesAndSkillPile_Var1_SM_Chapel_BonesAndSkillPile_Var1";
            return new[]
            {
                new Piece("DungeonFloor", new Part { Prefab = "SM_FloorCorridor", Scale = Uniform(a), Top = true, Lod = ArchitectureLod }),
                new Piece("DungeonWall", Wall(), Skirting()),
                // Window niche: the kit's window wall flush with the plain walls, closed behind so no void shows through it.
                new Piece("DungeonWallB",
                    new Part { Prefab = "SM_CorridorWall_02", At = new Vector3(0f, 0f, WallFront), Euler = Yaw(90f), Scale = Uniform(a), Face = FaceFront, Lod = ArchitectureLod },
                    new Part { Prefab = "SM_CorridorWall_01", At = new Vector3(0f, 0f, WallFront - WindowWallDepth), Euler = Yaw(90f), Scale = Uniform(a), Face = FaceFront, Lod = ArchitectureLod },
                    Skirting()),
                // Blind arch: the kit's free-standing arch set into the wall; it interrupts the skirting.
                new Piece("DungeonWallC", Wall(),
                    new Part { Prefab = "SM_ArchMed_01", At = new Vector3(0f, 0f, WallFront - .2f), Scale = Uniform(a * 1.1f), Face = FaceBack, Lod = ArchitectureLod }),
                // The rare landmark: a medallion over the skirting, a skull and candles standing on it.
                new Piece("DungeonWallD", new[]
                {
                    Wall(), Skirting(),
                    new Part { Prefab = "SM_OrnamentPanel_02", At = new Vector3(0f, 1.35f, WallFront), Scale = Uniform(.6f), Face = FaceBack },
                    P("SM_SKull_01", 0f, SkirtingTop, WallFront + .22f, 1f, 180f, 2),
                    P("SM_CandleFat_01", -1.05f, SkirtingTop, WallFront + .22f, 1f, 0f, 1), P("SM_CandleFat_02", 1.05f, SkirtingTop, WallFront + .22f, 1f, 40f, 1),
                    P("SM_CandleSlim_01", -1.4f, SkirtingTop, WallFront + .2f, 1f, 0f, 1),
                }),
                // Two of the kit's flat pilasters crossed into a cruciform pier: square in plan, so it fits every kind of
                // corner without being turned, and a little taller than the walls it joins.
                new Piece("DungeonCorner", P("SM_PillarFlat_02", 0f, 0f, 0f, .35f, 0f, ArchitectureLod), P("SM_PillarFlat_02", 0f, 0f, 0f, .35f, 90f, ArchitectureLod)),
                // Two cell grilles side by side, fitted to the passage the Core blocks (3.9 m by 2.8 m).
                new Piece("DungeonGate",
                    new Part { Prefab = "SM_CorridorCellBars_01", At = new Vector3(-.975f, 0f, 0f), Euler = Yaw(90f), Scale = Uniform(.62f), Fit = new Vector3(0f, 2.8f, 1.95f) },
                    new Part { Prefab = "SM_CorridorCellBars_01", At = new Vector3(.975f, 0f, 0f), Euler = Yaw(90f), Scale = Uniform(.62f), Fit = new Vector3(0f, 2.8f, 1.95f) }),
                // The kit's doorway arch; the glowing veil of the older set fills it when that set is built.
                new Piece("DungeonPortal", new Part { Prefab = "SM_ArchDoorWay_01", Euler = Yaw(90f), Scale = Uniform(.9f) }) { Veil = new Vector2(1.75f, 3.1f) },
                new Piece("DungeonShrine", new[] { P("SM_Plinth_01", 0f, 0f, 0f, a, 0f, 1), P("SM_SKull_02", .2f, ShrineTop, -.12f, 1f, 200f, 2) }
                    .Concat(Candles(-.08f, ShrineTop, .05f)).ToArray()),
                // Props stand at the foot of a wall. Bones and rubble are scanned meshes: their lowest detail levels. The
                // texture audit still finds the bone heap's rounds faceted at every affordable level (29 degrees at level 5,
                // 28 at level 4, 25 at level 3 with four times the triangles; small things may have 23), so it keeps the cheapest.
                new Piece("DungeonProp0", P(bones, 0f, 0f, 0f, 1f, 0f, 5)),
                new Piece("DungeonProp1", P("SM_SKull_01", 0f, 0f, 0f, 1.3f, 20f, 2), P("SM_BrokenTile_01", .35f, 0f, .1f, .8f, 35f)),
                // No DungeonProp2: that key is also the dropped book of the travellers' rest places (PathDressing.DroppedBook)
                // and stays the older set's stone with a book.
                new Piece("DungeonProp3", Candles(0f, 0f, 0f)),
                new Piece("DungeonProp4", P("SM_RubblePile", 0f, 0f, 0f, 3f, 0f, 4), P("SM_Rubble_05", .5f, 0f, .2f, .7f, 40f, 3)),
                new Piece("DungeonProp5", P("SM_SKull_02", 0f, 0f, 0f, 1.2f, -25f, 2), P("SM_CandleFat_02", .32f, 0f, .12f, 1f, 0f, 1)),
                new Piece("DungeonProp6", P("SM_Plinth_03", 0f, 0f, 0f, a), P("SM_CandleFat_01", -.25f, AltarTop, .1f, 1f, 0f, 1), P("SM_SKull_01", .2f, AltarTop, -.1f, 1f, 160f, 3)),
                new Piece("DungeonProp7", P("SM_PillarSmallFlat_Rubble_02", 0f, 0f, 0f, a, 0f, 3)),
                // A brazier carries a fire of lantern size; the kit's own fire is a particle system the game does not use.
                new Piece("DungeonProp8", P("SM_Brazier_02", 0f, 0f, 0f, 1f, 0f, 3))
                    { Markers = new[] { new KeyValuePair<string, Vector3>(CryptDungeonDressing.LanternMarker, new Vector3(0f, 1.15f, 0f)) } },
                // Grave niche of the burial vault: the kit's cell wall flush with the plain walls, its opening closed behind
                // and holding a heap of bones, one candle at its mouth.
                new Piece("VaultNiche",
                    new Part { Prefab = "SM_CorridorCellWall_01", At = new Vector3(0f, 0f, WallFront), Euler = Yaw(90f), Scale = Uniform(a), Face = FaceFront, Lod = ArchitectureLod },
                    new Part { Prefab = "SM_CorridorWall_01", At = new Vector3(0f, 0f, WallFront - CellWallDepth), Euler = Yaw(90f), Scale = Uniform(a), Face = FaceFront, Lod = ArchitectureLod },
                    P(bones, 0f, 0f, WallFront - CellWallDepth * .5f, .75f, 0f, 5), P("SM_CandleSlim_02", .55f, 0f, WallFront + .15f, 1f, 0f, 1)),
                new Piece("VaultCandles", Candles(0f, 0f, 0f).Concat(new[] { P("SM_SKull_02", -.18f, 0f, -.22f, 1f, 150f, 3) }).ToArray()),
            };
        }

        [MenuItem("ARE ARPG/Art/Hivemind/Build Crypt Visuals")]
        public static void Build() { Build(null); }

        /// <summary>Build the whole set, or only the named visuals while one of them is being tuned.</summary>
        public static void Build(string[] only)
        {
            if (!Installed) throw new InvalidOperationException("Paket fehlt: " + KitRoot);
            if (only != null)
                foreach (string key in only)
                    if (!Keys().Contains(key)) throw new InvalidOperationException("Unbekanntes Visual: " + key);
            EnsureFolder(WorkFolder + "/Materials"); EnsureFolder(WorkFolder + "/Meshes"); EnsureFolder(WorkFolder + "/Textures");
            Converted.Clear();
            var report = new StringBuilder();
            // The crypt counts props from 0 to the first missing key; the kit has no DungeonProp2 (the older set's stone
            // with a book), so without it the kit's props 3 to 8 would never be placed.
            if (AssetDatabase.LoadAssetAtPath<GameObject>(DarkFantasyCryptArt.Visuals + "DungeonProp2.prefab") == null)
            {
                report.AppendLine("WARNING\tDungeonProp2 missing: build the dark fantasy crypt set, or the kit's props 3-8 stay unplaced");
                Debug.LogWarning("ARE_HIVEMIND_CRYPT: DungeonProp2 (dark fantasy set) is missing; the crypt places props only up to the first gap");
            }
            // Parts are taken apart in a scene of their own: the open scenes of the editor are never touched.
            Scene stage = EditorSceneManager.NewPreviewScene();
            try
            {
                foreach (Piece piece in Pieces())
                    if (only == null || only.Contains(piece.Key)) report.AppendLine(BuildPiece(piece, stage));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(stage);
                foreach (Mesh mesh in Scratch) if (mesh != null) Object.DestroyImmediate(mesh);
                Scratch.Clear();
            }
            AssetDatabase.SaveAssets();
            string reportPath = ReportPath(only != null);
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            File.WriteAllText(reportPath, report.ToString());
            Debug.Log("ARE_HIVEMIND_CRYPT: " + (only == null ? Pieces().Length : only.Length) + " visuals built; report " + reportPath);
        }

        static string BuildPiece(Piece piece, Scene stage)
        {
            var root = new GameObject(piece.Key);
            SceneManager.MoveGameObjectToScene(root, stage);
            try
            {
                var byMaterial = new Dictionary<Material, List<CombineInstance>>();
                var order = new List<Material>();
                var markers = new List<KeyValuePair<string, Vector3>>();
                foreach (Part part in piece.Parts) AddPart(part, stage, byMaterial, order, markers);
                string note = "";
                if (piece.Veil != Vector2.zero)
                {
                    // The veil is the dark fantasy pack's teleport cloud. Prepared here, it no longer depends on that set's
                    // portal being built first (which the set skips once this kit owns the portal).
                    Material veil = null;
                    if (DarkFantasyCryptArt.Installed)
                    {
                        EnsureFolder(DarkFantasyCryptArt.WorkFolder + "/Materials");
                        veil = DarkFantasyCryptArt.PortalVeil();
                    }
                    if (veil != null)
                        Add(byMaterial, order, veil, new CombineInstance { mesh = Quad(piece.Veil), transform = Matrix4x4.Translate(new Vector3(0f, piece.Veil.y * .5f, 0f)) });
                    else
                    {
                        note = "\tveil missing: the dark fantasy pack is not installed";
                        Debug.LogWarning("ARE_HIVEMIND_CRYPT: " + piece.Key + " built without its veil: the dark fantasy pack (teleport cloud) is not installed");
                    }
                }
                markers.AddRange(piece.Markers);
                if (order.Count == 0) throw new InvalidOperationException("Leeres Visual: " + piece.Key);

                var perMaterial = new List<CombineInstance>();
                foreach (Material material in order)
                {
                    var merged = new Mesh { indexFormat = IndexFormat.UInt32 };
                    merged.CombineMeshes(byMaterial[material].ToArray(), true, true, false);
                    Scratch.Add(merged);
                    perMaterial.Add(new CombineInstance { mesh = merged, transform = Matrix4x4.identity });
                }
                int vertices = perMaterial.Sum(c => c.mesh.vertexCount);
                var mesh = new Mesh { name = piece.Key, indexFormat = vertices < 65000 ? IndexFormat.UInt16 : IndexFormat.UInt32 };
                mesh.CombineMeshes(perMaterial.ToArray(), false, false, false);
                mesh.RecalculateBounds();
                Mesh saved = SaveMesh(mesh, piece.Key);

                root.AddComponent<MeshFilter>().sharedMesh = saved;
                root.AddComponent<MeshRenderer>().sharedMaterials = order.ToArray();
                foreach (var marker in markers)
                {
                    var node = new GameObject(marker.Key);
                    node.transform.SetParent(root.transform, false);
                    node.transform.localPosition = marker.Value;
                }
                if (PrefabUtility.SaveAsPrefabAsset(root, DarkFantasyCryptArt.Visuals + piece.Key + ".prefab") == null)
                    throw new IOException("Konnte nicht speichern: " + piece.Key);
                long triangles = 0;
                for (int sub = 0; sub < saved.subMeshCount; sub++) triangles += saved.GetIndexCount(sub) / 3;
                Bounds b = saved.bounds;
                return piece.Key + "\ttris=" + triangles + "\tmaterials=" + order.Count + "\tmarkers=" + markers.Count +
                       "\tmin=" + b.min.ToString("0.00") + "\tmax=" + b.max.ToString("0.00") + note;
            }
            finally { Object.DestroyImmediate(root); }
        }

        /// <summary>
        /// Copy the meshes of one detail level of a kit prefab. The part is first moved so that the bottom centre of
        /// that level sits on the origin (the kit's pivots sit at module corners), then scaled, turned and placed.
        /// The kit's candle flames leave marker positions only.
        /// </summary>
        static void AddPart(Part part, Scene stage, Dictionary<Material, List<CombineInstance>> byMaterial, List<Material> order,
            List<KeyValuePair<string, Vector3>> markers)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitPrefabs + part.Prefab + ".prefab");
            if (prefab == null) throw new InvalidOperationException("Teil fehlt im Paket: " + part.Prefab);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, stage);
            try
            {
                instance.transform.localPosition = Vector3.zero; instance.transform.localRotation = Quaternion.identity; instance.transform.localScale = Vector3.one;
                MeshFilter[] filters = Chosen(instance, part.Lod);
                if (filters.Length == 0) throw new InvalidOperationException("Teil ohne Mesh: " + part.Prefab);
                Bounds local = Transformed(filters[0].sharedMesh.bounds, filters[0].transform.localToWorldMatrix);
                foreach (MeshFilter filter in filters) local.Encapsulate(Transformed(filter.sharedMesh.bounds, filter.transform.localToWorldMatrix));
                Matrix4x4 place = Placement(local, part.At, part.Euler, ScaleOf(part, local.size), part.Face, part.Top);
                foreach (MeshFilter filter in filters)
                {
                    Material[] materials = filter.GetComponent<MeshRenderer>().sharedMaterials;
                    if (materials.Length == 0) throw new InvalidOperationException("Teil ohne Material: " + part.Prefab);
                    for (int sub = 0; sub < filter.sharedMesh.subMeshCount; sub++)
                        Add(byMaterial, order, Convert(materials[Mathf.Min(sub, materials.Length - 1)]),
                            new CombineInstance { mesh = filter.sharedMesh, subMeshIndex = sub, transform = place * filter.transform.localToWorldMatrix });
                }
                foreach (ParticleSystem flame in instance.GetComponentsInChildren<ParticleSystem>(true))
                    markers.Add(new KeyValuePair<string, Vector3>(CryptDungeonDressing.FlameMarker, place.MultiplyPoint3x4(flame.transform.position)));
            }
            finally { Object.DestroyImmediate(instance); }
        }

        /// <summary>The renderers of one detail level of every LOD group, plus renderers outside any group.</summary>
        static MeshFilter[] Chosen(GameObject instance, int lod)
        {
            var grouped = new HashSet<Renderer>();
            var chosen = new List<Renderer>();
            foreach (LODGroup group in instance.GetComponentsInChildren<LODGroup>(true))
            {
                LOD[] lods = group.GetLODs();
                foreach (LOD level in lods) foreach (Renderer renderer in level.renderers) if (renderer != null) grouped.Add(renderer);
                if (lods.Length > 0) chosen.AddRange(lods[Mathf.Clamp(lod, 0, lods.Length - 1)].renderers.Where(r => r != null));
            }
            foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
                if (!grouped.Contains(renderer)) chosen.Add(renderer);
            return chosen.OfType<MeshRenderer>().Where(r => r.gameObject.activeInHierarchy)
                .Select(r => r.GetComponent<MeshFilter>()).Where(f => f != null && f.sharedMesh != null).Distinct().ToArray();
        }

        static Vector3 ScaleOf(Part part, Vector3 size)
        {
            return new Vector3(part.Fit.x > 0f ? part.Fit.x / size.x : part.Scale.x, part.Fit.y > 0f ? part.Fit.y / size.y : part.Scale.y,
                part.Fit.z > 0f ? part.Fit.z / size.z : part.Scale.z);
        }

        /// <summary>
        /// Where a part goes: its bottom centre moves to the origin, then it is scaled and turned. It then lies centred
        /// on At, or with its back (<see cref="FaceBack"/>) or front (<see cref="FaceFront"/>) on the plane z = At.z; with
        /// <paramref name="top"/> its top lies at At.y instead of its bottom.
        /// </summary>
        internal static Matrix4x4 Placement(Bounds local, Vector3 at, Vector3 euler, Vector3 scale, int face, bool top)
        {
            Matrix4x4 shape = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(euler), scale) * Matrix4x4.Translate(-new Vector3(local.center.x, local.min.y, local.center.z));
            Bounds placed = Transformed(local, shape);
            var offset = new Vector3(at.x, top ? at.y - placed.max.y : at.y,
                face == FaceBack ? at.z - placed.min.z : face == FaceFront ? at.z - placed.max.z : at.z);
            return Matrix4x4.Translate(offset) * shape;
        }

        static Bounds Transformed(Bounds local, Matrix4x4 m)
        {
            var b = new Bounds(m.MultiplyPoint3x4(local.min), Vector3.zero);
            for (int i = 0; i < 8; i++)
                b.Encapsulate(m.MultiplyPoint3x4(new Vector3(i % 2 == 0 ? local.min.x : local.max.x, (i / 2) % 2 == 0 ? local.min.y : local.max.y,
                    i / 4 == 0 ? local.min.z : local.max.z)));
            return b;
        }

        /// <summary>
        /// Darken an sRGB colour by the kit's ambient occlusion the way its graph does: occlusion times the kit's
        /// strength, capped at 1, multiplied onto light in linear space. Alpha is never changed.
        /// </summary>
        internal static Color Occlude(Color colour, float occlusion, float strength)
        {
            float shade = Mathf.Clamp01(Mathf.Clamp01(occlusion) * Mathf.Max(0f, strength));
            Color linear = colour.linear;
            Color shaded = new Color(linear.r * shade, linear.g * shade, linear.b * shade, 1f).gamma;
            shaded.a = colour.a;
            return shaded;
        }

        static void Add(Dictionary<Material, List<CombineInstance>> byMaterial, List<Material> order, Material material, CombineInstance instance)
        {
            List<CombineInstance> list;
            if (!byMaterial.TryGetValue(material, out list)) { list = new List<CombineInstance>(); byMaterial.Add(material, list); order.Add(material); }
            list.Add(instance);
        }

        static Mesh SaveMesh(Mesh mesh, string key)
        {
            string path = MeshPath(key);
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved == null) { AssetDatabase.CreateAsset(mesh, path); saved = mesh; }
            else { EditorUtility.CopySerialized(mesh, saved); Object.DestroyImmediate(mesh); } // keep the asset identity
            // The game never reads the vertices: do not ship a second copy for scripts.
            var serialized = new SerializedObject(saved);
            serialized.FindProperty("m_IsReadable").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(saved);
            return saved;
        }

        /// <summary>
        /// A URP/Lit copy of a kit material: colour map with the crevice shading baked in, tint, tiling, normal map and
        /// the candle glow. The kit's files are never changed.
        /// </summary>
        static Material Convert(Material source)
        {
            if (source == null) throw new InvalidOperationException("Teil ohne Material.");
            Material material;
            if (Converted.TryGetValue(source, out material)) return material;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP/Lit fehlt.");
            string path = WorkFolder + "/Materials/" + Safe(source.name) + ".mat";
            material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
            else material.shader = shader;

            Texture2D colour = TextureOf(source, "_BaseMap");
            material.SetTexture("_BaseMap", Bake(colour, TextureOf(source, "_ORMMap"), FloatOf(source, "_AOIntensity", 1f), Safe(source.name)));
            material.SetTextureScale("_BaseMap", Vector2.one * FloatOf(source, "_Tiling", 1f));
            material.SetColor("_BaseColor", Tint(source.HasProperty("_BaseMapTint") ? source.GetColor("_BaseMapTint") : Color.white));
            Texture2D normal = TextureOf(source, "_NormalMap");
            material.SetTexture("_BumpMap", normal);
            material.SetFloat("_BumpScale", normal != null ? FloatOf(source, "_NormalStrength", 1f) : 1f);
            Keyword(material, "_NORMALMAP", normal != null);
            Texture2D glowMap = FloatOf(source, "_UseEmissiveMap", 0f) > .5f ? TextureOf(source, "_EmissiveMap") : null;
            Color glow = glowMap != null && source.HasProperty("_EmissiveTint") ? source.GetColor("_EmissiveTint") : Color.black;
            float peak = Mathf.Max(glow.r, Mathf.Max(glow.g, glow.b));
            if (peak > EmissionCap) glow *= EmissionCap / peak;
            glow.a = 1f;
            material.SetTexture("_EmissionMap", glowMap);
            material.SetColor("_EmissionColor", glowMap != null ? glow : Color.black);
            Keyword(material, "_EMISSION", glowMap != null);
            // A new URP material without realtime emission loses its glow keyword on save.
            material.globalIlluminationFlags = glowMap != null ? MaterialGlobalIlluminationFlags.RealtimeEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            material.SetFloat("_Smoothness", .1f); material.SetFloat("_Metallic", 0f);
            material.SetFloat("_SpecularHighlights", 0f); Keyword(material, "_SPECULARHIGHLIGHTS_OFF", true);
            material.SetFloat("_EnvironmentReflections", 0f); Keyword(material, "_ENVIRONMENTREFLECTIONS_OFF", true);
            EditorUtility.SetDirty(material);
            Converted.Add(source, material);
            return material;
        }

        /// <summary>
        /// The kit's tint, opaque and never brighter than the map: the kit lifts its pale floor and trim stone by up
        /// to 50 % for its showcase light; under the crypt's warm room lights that washes the floor out.
        /// </summary>
        internal static Color Tint(Color kit)
        {
            return new Color(Mathf.Clamp01(kit.r), Mathf.Clamp01(kit.g), Mathf.Clamp01(kit.b), 1f);
        }

        static Texture2D TextureOf(Material material, string property)
        {
            return material.HasProperty(property) ? material.GetTexture(property) as Texture2D : null;
        }

        static float FloatOf(Material material, string property, float fallback)
        {
            return material.HasProperty(property) ? material.GetFloat(property) : fallback;
        }

        /// <summary>
        /// A private copy of a colour map with the occlusion channel (red) of the kit's ORM map multiplied in. The kit's
        /// files are read from disk, so their import settings stay as they are. Maps the engine cannot decode (HDR,
        /// TGA) keep the kit's colour map.
        /// </summary>
        static Texture2D Bake(Texture2D colour, Texture2D occlusion, float strength, string name)
        {
            if (colour == null || occlusion == null) return colour;
            string colourFile = AssetDatabase.GetAssetPath(colour), occlusionFile = AssetDatabase.GetAssetPath(occlusion);
            if (!Decodable(colourFile) || !Decodable(occlusionFile)) return colour;
            string path = WorkFolder + "/Textures/" + name + "_Occluded.png";
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var shade = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            try
            {
                if (!source.LoadImage(File.ReadAllBytes(colourFile)) || !shade.LoadImage(File.ReadAllBytes(occlusionFile))) return colour;
                int width = Mathf.Min(source.width, BakeSize);
                int height = Mathf.Max(1, Mathf.RoundToInt(width * (float)source.height / source.width));
                var pixels = new Color[width * height];
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        float u = (x + .5f) / width, v = (y + .5f) / height;
                        pixels[y * width + x] = Occlude(source.GetPixelBilinear(u, v), shade.GetPixelBilinear(u, v).r, strength);
                    }
                var output = new Texture2D(width, height, TextureFormat.RGBA32, false);
                try
                {
                    output.SetPixels(pixels); output.Apply();
                    File.WriteAllBytes(path, output.EncodeToPNG());
                }
                finally { Object.DestroyImmediate(output); }
            }
            finally { Object.DestroyImmediate(source); Object.DestroyImmediate(shade); }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = true; importer.mipmapEnabled = true;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.maxTextureSize = BakeSize;
            TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true; android.maxTextureSize = BakeSize;
            importer.SetPlatformTextureSettings(android);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static bool Decodable(string path)
        {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            return extension == ".png" || extension == ".jpg" || extension == ".jpeg";
        }

        /// <summary>The veil plane of a passage frame, standing upright and centred on the origin.</summary>
        static Mesh Quad(Vector2 size)
        {
            float x = size.x * .5f, y = size.y * .5f;
            var mesh = new Mesh { name = "HivemindVeil" };
            mesh.vertices = new[] { new Vector3(-x, -y, 0f), new Vector3(x, -y, 0f), new Vector3(-x, y, 0f), new Vector3(x, y, 0f) };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            Scratch.Add(mesh);
            return mesh;
        }

        static void Keyword(Material material, string keyword, bool on)
        {
            if (on) material.EnableKeyword(keyword); else material.DisableKeyword(keyword);
        }

        static string Safe(string name)
        {
            var text = new StringBuilder();
            foreach (char c in name) text.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');
            return text.ToString();
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
