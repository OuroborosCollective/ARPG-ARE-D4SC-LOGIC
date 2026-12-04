using System;
using System.IO;
using AreArpg.Core;
using UnityEditor;
using UnityEngine;

namespace AreArpg.EditorTools
{
    /// <summary>Composes private, passive first-two-act art against Core-owned footprints.</summary>
    public static class EntryWorldArtBuilder
    {
        private const string Output = "Assets/Resources/ARE/Visuals/";
        private static System.Collections.Generic.Dictionary<string, Material> _materials;
        private const float PavingThickness = .23f;
        private const float PavingFootY = AreVillageArtBuilder.GroundSurfaceY + AreVillageArtBuilder.PavingRise - PavingThickness;
        private static readonly string[] PavingLabels = { "Old village road", "Supply court paving" };
        private static readonly string[] GroundedActors = { "EntryHero", "EntryNpc0", "EntryNpc1", "EntryNpc2" };

        /// <summary>Build a private authoring preview; this never replaces the Core-backed entry worlds.</summary>
        public static string BuildDungeonPreview(string json) { return DungeonPreviewBuilder.Build(json); }

        /// <summary>Select a blueprint and reveal the private output without changing the open scene.</summary>
        [MenuItem("ARE ARPG/Art/Preview Dungeon Blueprint...")]
        public static void BuildDungeonPreviewFromMenu()
        {
            string path = EditorUtility.OpenFilePanel("Dungeon blueprint", "docs/examples", "json");
            if (string.IsNullOrEmpty(path)) return;
            string output = BuildDungeonPreview(File.ReadAllText(path));
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(output);
            EditorGUIUtility.PingObject(Selection.activeObject);
        }

        /// <summary>CLI entrypoint requiring one explicit -blueprint file; errors propagate as build failures.</summary>
        public static void BuildDungeonPreviewFile()
        {
            string[] args = Environment.GetCommandLineArgs();
            string path = null;
            for (int i = 0; i < args.Length; i++)
                if (args[i] == "-blueprint")
                {
                    if (path != null || i + 1 >= args.Length) throw new ArgumentException("One -blueprint file required");
                    path = args[++i];
                }
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) throw new FileNotFoundException("Blueprint file missing", path);
            Debug.Log("ARE_DUNGEON_PREVIEW " + BuildDungeonPreview(File.ReadAllText(path)));
        }

        /// <summary>Fail on missing reviewed inputs instead of publishing a partial blockout.</summary>
        [MenuItem("ARE ARPG/Art/Build Entry Worlds")]
        public static void Build()
        {
            EntryCombatArtBuilder.Prepare();
            AreVillageArtBuilder.Build();
            _materials = EntryMaterialBaker.Build();
            Save("EntryCryptWorld", Crypt);
            Save("EntryVillageWorld", Village);
            Save("EntryRation", root => Fit(root, "AshCrate", "Supply parcel", Vector3.zero, new Vector3(.28f, .23f, .28f)));
            Save("EntryHero", root => Actor(root, EntryCombatArtBuilder.HeroKey, "Hero", 1.9f));
            for (int i = 0; i < 3; i++)
            {
                int id = i;
                // Figures of the unified character system are built by BozoFigureBaker; this builder keeps them.
                if (!IsBozoVisual("EntryNpc" + id))
                    Save("EntryNpc" + id, root => Actor(root, id == 2 ? "Hero" : "Npc" + id, "Npc" + id, id == 2 ? 2.05f : 1.9f));
                // The monster packs give each kind its own figure with real clips; without a pack the earlier one stays.
                if (!CryptEnemyArtBuilder.TryBuild(id))
                    Save("EntryEnemy" + id, root => Actor(root, "Enemy" + id, "Enemy" + id, id == 2 ? 2.6f : 1.6f));
            }
            // The Ember Warden (kind 3) has an entry figure only from the owner's model; without it the game keeps Enemy3.
            CryptEnemyArtBuilder.TryBuild(3);
            // Aschenwacht between crypt and village is built from the owner's two private sets where they are installed.
            AschenwachtCourtBuilder.TryBuild();
            // Its side yard, the Brennerhof, from the private pack where it is installed.
            BrennerhofBuilder.TryBuild();
            NachtvesperBuilder.TryBuild();
            HunterCantorBuilder.TryBuild();
            EntryCombatArtBuilder.RemoveUnusedHeroMaterials();
            AssetDatabase.SaveAssets();
            AuditInputs();
            // A rebuild puts the source materials back on the village; its dark pictures go on again where they are installed.
            if (VillageRetexture.Installed) VillageRetexture.ApplyDefault();
            Debug.Log("ARE_ENTRY_ART_BUILT: crypt, village, supply parcels; private render-only prefabs.");
        }

        static bool IsBozoVisual(string key)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/ARE/Visuals/" + key + ".prefab");
            if (prefab == null) return false;
            var skins = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            return skins.Length > 0 && Array.TrueForAll(skins, skin => skin.sharedMesh != null &&
                AssetDatabase.GetAssetPath(skin.sharedMesh).StartsWith(BozoFigureRecipes.BakeFolder + "/", StringComparison.Ordinal));
        }

        /// <summary>Rebuild only the hero prefabs (combat hero and grounded entry hero) from the configured hero source.</summary>
        [MenuItem("ARE ARPG/Art/Rebuild Hero From Configured Source")]
        public static void RebuildHero()
        {
            EntryCombatArtBuilder.RebuildHero();
            Save("EntryHero", root => Actor(root, EntryCombatArtBuilder.HeroKey, "Hero", 1.9f));
            EntryCombatArtBuilder.RemoveUnusedHeroMaterials();
            AssetDatabase.SaveAssets();
        }

        /// <summary>Preserve character proportions, ground the feet and bind the existing passive animation controller.</summary>
        private static void Actor(Transform parent, string sourceKey, string paletteKey, float height)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Output + sourceKey + ".prefab");
            if (source == null) throw new InvalidOperationException("Missing private actor: " + sourceKey);
            var art = UnityEngine.Object.Instantiate(source, parent, false);
            art.transform.localPosition = Vector3.zero;
            foreach (var animator in art.GetComponentsInChildren<Animator>(true))
            {
                if (animator.runtimeAnimatorController == null && animator.avatar != null && animator.avatar.isHuman)
                    animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<GameObject>(Output + "Hero.prefab").GetComponentInChildren<Animator>(true).runtimeAnimatorController;
                animator.applyRootMotion = false;
            }
            if (!(paletteKey == "Hero" && EntryCombatArtBuilder.HasHero) && _materials.TryGetValue(paletteKey, out var material))
                foreach (Renderer renderer in art.GetComponentsInChildren<Renderer>(true))
                {
                    var slots = renderer.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++) slots[i] = material;
                    renderer.sharedMaterials = slots;
                }
            if (paletteKey == "Hero") EntryCombatArtBuilder.BindHero(art);
            Bounds bounds = RenderBounds(art);
            art.transform.localScale *= height / bounds.size.y;
            bounds = RenderBounds(art);
            art.transform.localPosition -= new Vector3(bounds.center.x, 0f, bounds.center.z);
            StandOnVisibleFeet(art);
        }

        /// <summary>
        /// Apply the village ground contact to the existing private prefabs without rebuilding the world: the ground plane
        /// moves to the shared surface, paving tops rise just above it and actors stand on their visible feet. Materials,
        /// animation controllers, weapons and actor sizes stay untouched.
        /// </summary>
        [MenuItem("ARE ARPG/Art/Ground Village Art")]
        public static void GroundVillageArt()
        {
            foreach (string key in new[] { "EntryVillageWorld", "VillageBackdrop" })
                EditPrefab(key, root =>
                {
                    Transform ground = root.transform.Find("Ground");
                    if (ground == null) throw new InvalidOperationException("Village art has no ground: " + key);
                    ground.localPosition = new Vector3(ground.localPosition.x, AreVillageArtBuilder.GroundSurfaceY, ground.localPosition.z);
                    RaisePaving(root.transform);
                    Debug.Log("ENTRY_GROUNDING " + key + " ground=" + ground.position.y.ToString("0.000"));
                });
            foreach (string key in GroundedActors)
                EditPrefab(key, root =>
                {
                    if (root.transform.childCount != 1) throw new InvalidOperationException("Unexpected actor layout: " + key);
                    GameObject art = root.transform.GetChild(0).gameObject;
                    StandOnVisibleFeet(art);
                    Debug.Log("ENTRY_GROUNDING " + key + " feet=" + VisibleBody(art).min.y.ToString("0.000"));
                });
            AssetDatabase.SaveAssets();
        }

        [MenuItem("ARE ARPG/Art/Seat Village Tavern")]
        public static void SeatVillageTavern()
        {
            EditPrefab("EntryVillageWorld", world => FitTavernFoundation(world.transform));
        }

        // The porch steps touch the soil. The four walls of this particular tavern start
        // 0.532 m higher. Fit the masonry under the walls and leave the steps exposed.
        private static void FitTavernFoundation(Transform village)
        {
            Transform home = village.Find("home-west-south");
            if (home == null) return;
            foreach (var filter in home.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || filter.sharedMesh.name != "Preset_Tavern_01_LOD0") continue;
                const string label = "Tavern masonry foundation";
                if (home.Find(label) != null) return;
                Material stone = AssetDatabase.LoadAssetAtPath<Material>(Output + "WorldSurfaces/StoneMasonry.mat")
                    ?? AssetDatabase.LoadAssetAtPath<Material>(Output + "EntryMaterials/AshStoneWall.mat");
                if (stone == null) throw new InvalidOperationException("Missing tavern foundation masonry material");
                Bounds shell = filter.GetComponent<MeshRenderer>().bounds;
                GameObject baseCourse = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.DestroyImmediate(baseCourse.GetComponent<Collider>());
                baseCourse.name = label;
                baseCourse.GetComponent<MeshRenderer>().sharedMaterial = stone;
                // Ratios are relative to the measured LOD0 including its porch and roof.
                Vector3 size = Vector3.Scale(shell.size, new Vector3(.71f, .092f, .632f));
                baseCourse.transform.localScale = size;
                baseCourse.transform.position = new Vector3(shell.center.x + .011f * shell.size.x,
                    shell.min.y + size.y * .5f, shell.center.z - .091f * shell.size.z);
                baseCourse.transform.SetParent(home, true);
                return;
            }
        }

        /// <summary>
        /// Stand every paving strip so the median height of its upward-facing stone faces sits just above the ground.
        /// Single tall stones must not define the height, otherwise the ground plane covers the laid surface.
        /// </summary>
        private static void RaisePaving(Transform root)
        {
            foreach (Transform child in root)
            {
                if (Array.IndexOf(PavingLabels, child.name) < 0) continue;
                float surface = PavingSurface(child);
                child.position += Vector3.up * (AreVillageArtBuilder.GroundSurfaceY + AreVillageArtBuilder.PavingRise - surface);
            }
        }

        /// <summary>Median world height of upward-facing vertices of the highest-detail paving meshes.</summary>
        private static float PavingSurface(Transform strip)
        {
            var lower = new System.Collections.Generic.HashSet<Renderer>();
            foreach (LODGroup group in strip.GetComponentsInChildren<LODGroup>(true))
            {
                LOD[] lods = group.GetLODs();
                for (int level = 1; level < lods.Length; level++)
                    foreach (Renderer renderer in lods[level].renderers) if (renderer != null) lower.Add(renderer);
            }
            var heights = new System.Collections.Generic.List<float>();
            foreach (MeshFilter filter in strip.GetComponentsInChildren<MeshFilter>(true))
            {
                Renderer renderer = filter.GetComponent<Renderer>();
                Mesh mesh = filter.sharedMesh;
                if (renderer == null || lower.Contains(renderer) || mesh == null) continue;
                Vector3[] vertices = mesh.vertices, normals = mesh.normals;
                if (normals.Length != vertices.Length) continue;
                Matrix4x4 toWorld = filter.transform.localToWorldMatrix;
                for (int i = 0; i < vertices.Length; i++)
                    if (toWorld.MultiplyVector(normals[i]).normalized.y > .7f) heights.Add(toWorld.MultiplyPoint3x4(vertices[i]).y);
            }
            if (heights.Count == 0) throw new InvalidOperationException("Paving has no readable upward surface: " + strip.name);
            heights.Sort();
            return heights[heights.Count / 2];
        }

        /// <summary>Open one existing private prefab, edit it, validate passivity and save it in place.</summary>
        private static void EditPrefab(string key, Action<GameObject> edit)
        {
            string path = Output + key + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) throw new InvalidOperationException("Missing private art: " + key);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                edit(root);
                foreach (Component component in root.GetComponentsInChildren<Component>(true))
                    if (!(component is Transform || component is MeshFilter || component is Renderer || component is LODGroup || component is Animator))
                        throw new InvalidOperationException("Non-passive entry art: " + key);
                if (PrefabUtility.SaveAsPrefabAsset(root, path) == null) throw new IOException("Could not save private entry art: " + key);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>Lower or raise the actor so its lowest visible vertex touches the actor origin.</summary>
        internal static void StandOnVisibleFeet(GameObject art)
        {
            Transform parent = art.transform.parent;
            float feet = VisibleBody(art).min.y - parent.position.y;
            art.transform.localPosition -= parent.InverseTransformVector(Vector3.up * feet);
        }

        /// <summary>
        /// Extents of the active skinned meshes in their current pose. Inactive outfit variants are ignored; their
        /// renderer bounds reach lower than the worn boots and previously left villagers floating.
        /// </summary>
        internal static Bounds VisibleBody(GameObject art)
        {
            var mesh = new Mesh();
            bool any = false;
            var bounds = new Bounds();
            try
            {
                foreach (SkinnedMeshRenderer skin in art.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (!skin.enabled || !skin.gameObject.activeInHierarchy || skin.sharedMesh == null) continue;
                    // Without the scale flag the baked vertices already carry the scale of all parents; only position
                    // and rotation remain. (With the flag they stay unscaled and a scaled actor was measured too small.)
                    skin.BakeMesh(mesh);
                    Matrix4x4 toWorld = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
                    foreach (Vector3 vertex in mesh.vertices)
                    {
                        Vector3 point = toWorld.MultiplyPoint3x4(vertex);
                        if (any) bounds.Encapsulate(point); else { bounds = new Bounds(point, Vector3.zero); any = true; }
                    }
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
            return any ? bounds : RenderBounds(art);
        }

        /// <summary>Write import diagnostics to the private Editor log for visual integration review.</summary>
        private static void AuditInputs()
        {
            foreach (string key in new[] { "Hero", "Npc0", "Npc1", "Npc2", "AshStoneFloor", "AshCrate", "EntryHero" })
            {
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(Output + key + ".prefab");
                if (source == null) continue;
                var instance = UnityEngine.Object.Instantiate(source);
                try
                {
                    Debug.Log("ENTRY_AUDIT " + key + " scale=" + instance.transform.localScale + " bounds=" + RenderBounds(instance));
                    foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
                        foreach (Material material in renderer.sharedMaterials)
                            Debug.Log("ENTRY_MATERIAL " + key + " renderer=" + renderer.name + " material=" +
                                (material == null ? "MISSING" : material.name + " shader=" + material.shader.name + " texture=" +
                                (material.mainTexture == null ? "NONE" : material.mainTexture.name)));
                    foreach (Animator animator in instance.GetComponentsInChildren<Animator>(true))
                        Debug.Log("ENTRY_ANIMATOR " + key + " avatar=" + (animator.avatar != null) + " controller=" +
                            (animator.runtimeAnimatorController == null ? "NONE" : animator.runtimeAnimatorController.name));
                }
                finally { UnityEngine.Object.DestroyImmediate(instance); }
            }
        }

        /// <summary>Vault floor, perimeter masonry and the four established Core pillars.</summary>
        private static void Crypt(Transform root)
        {
            for (int x = -4; x <= 4; x++)
                for (int z = -4; z <= 4; z++)
                    Fit(root, EntryCombatArtBuilder.Key("Floor", "AshStoneFloor"), "Vault paving", new Vector3(x * 6f, -.3f, z * 6f), new Vector3(6f, .28f, 6f));
            for (int segment = -3; segment <= 3; segment++)
            {
                Fit(root, EntryCombatArtBuilder.Key("Wall", "AshStoneWall"), "West vault wall", new Vector3(-28f, 0f, segment * 8f), new Vector3(1.2f, 4.2f, 8f), EntryCombatArtBuilder.WallYaw);
                Fit(root, EntryCombatArtBuilder.Key("Wall", "AshStoneWall"), "East vault wall", new Vector3(28f, 0f, segment * 8f), new Vector3(1.2f, 4.2f, 8f), EntryCombatArtBuilder.WallYaw);
                Fit(root, EntryCombatArtBuilder.Key("Wall", "AshStoneWall"), "South vault wall", new Vector3(segment * 8f, 0f, -28f), new Vector3(8f, 4.2f, 1.2f));
                if (segment != 0) Fit(root, EntryCombatArtBuilder.Key("Wall", "AshStoneWall"), "North vault wall", new Vector3(segment * 8f, 0f, 28f), new Vector3(8f, 4.2f, 1.2f));
            }
            foreach (int x in new[] { -7, 7 })
                foreach (int z in new[] { -7, 7 })
                    Fit(root, EntryCombatArtBuilder.Key("Pillar", "AshMonument"), "Vault monument", new Vector3(x, 0, z), new Vector3(2.4f, 3.8f, 2.4f));
            Fit(root, EntryCombatArtBuilder.Key("Arch", "AshRuin"), "Crypt exit arch", new Vector3(0, 0, 25), new Vector3(5.5f, 4f, 2f));
            foreach (int side in new[] { -1, 1 })
                Fit(root, "AshLantern", "Exit lantern", new Vector3(side * 3.2f, 0, 23), new Vector3(.6f, 1.7f, .6f));
        }

        /// <summary>Approach road and square framed by Kingdom houses; opaque buildings match collision bounds.</summary>
        private static void Village(Transform root)
        {
            AreVillageArtBuilder.Ground(root);
            string[] keys = { "VillageSupplyHall", "VillageWatchtower", "VillageMarketStall", "VillageMarketStall" };
            string[] labels = { "Aschengrenze_Supply_Hall", "Aschengrenze_Watchtower", "Aschengrenze_Market_West", "Aschengrenze_Market_East" };
            float[] heights = { 5f, 7f, 3f, 3f };
            for (int i = 0; i < EntryWorldLayout.BuildingCount; i++)
            {
                var b = EntryWorldLayout.Building(i);
                Fit(root, i < 4 ? keys[i] : "VillageHome" + (i - 4), i < 4 ? labels[i] : b.Id,
                    new Vector3(b.X / 1000f, 0, b.Z / 1000f),
                    new Vector3(b.HalfWidth / 500f, i < 4 ? heights[i] : 6f, b.HalfDepth / 500f));
            }
            FitTavernFoundation(root);
            for (int z = -24; z <= 12; z += 4)
                Fit(root, "AshStoneFloor", "Old village road", new Vector3(0, PavingFootY, z), new Vector3(3.8f, PavingThickness, 4f));
            for (int x = -10; x <= -2; x += 4)
                Fit(root, "AshStoneFloor", "Supply court paving", new Vector3(x, PavingFootY, -11f), new Vector3(4f, PavingThickness, 2f));
            RaisePaving(root);
            string[] homes = { "building.04", "building.05", "building.06", "building.07", "building.08", "building.10" };
            for (int i = 0; i < homes.Length; i++)
            {
                int side = i < 3 ? -1 : 1;
                AreVillageArtBuilder.Piece(root, homes[i],
                    new Vector3(side * 35, 0, -14 + (i % 3) * 15), -side * 90, .6f);
            }
            for (int i = 0; i < 8; i++)
                AreVillageArtBuilder.Piece(root, "tree.01",
                    new Vector3(i % 2 == 0 ? -31 : 31, 0, -25 + (i / 2) * 14), i * 37, .5f);
            // Low, traversable undergrowth dresses the road without inventing solid obstacles.
            Vector2[] shrubs = { new Vector2(-6, -21), new Vector2(-7, -16), new Vector2(5, -19),
                new Vector2(7, -9), new Vector2(9, 7), new Vector2(-18, -14), new Vector2(-18, 4),
                new Vector2(5, -24), new Vector2(-4, -25), new Vector2(7, 3), new Vector2(-5, 3) };
            for (int i = 0; i < shrubs.Length; i++)
                AreVillageArtBuilder.Piece(root, i % 2 == 0 ? "bush.01" : "bush.02",
                    new Vector3(shrubs[i].x, 0, shrubs[i].y), i * 41f, .48f);
            Fit(root, "AshCrate", "Mara supply chest",
                new Vector3(ArenaSimulation.CampXmm / 1000f + 1.5f, 0, ArenaSimulation.CampZmm / 1000f + .5f), new Vector3(1.4f, .5f, 1.2f));
        }

        /// <summary>Normalize rendered bounds into the designated presentation volume without physics.</summary>
        private static void Fit(Transform parent, string key, string label, Vector3 foot, Vector3 size, float yaw = 0f)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(Output + key + ".prefab");
            if (source == null) throw new InvalidOperationException("Missing private entry asset: " + key);
            var holder = new GameObject(label);
            holder.transform.SetParent(parent, false);
            GameObject art = UnityEngine.Object.Instantiate(source, holder.transform, false);
            art.transform.localPosition = Vector3.zero;
            art.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            if (_materials.TryGetValue(key, out var material))
                foreach (Renderer renderer in art.GetComponentsInChildren<Renderer>(true))
                {
                    var slots = renderer.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++) slots[i] = material;
                    renderer.sharedMaterials = slots;
                }
            Bounds bounds = RenderBounds(art);
            if (bounds.size.x <= 0 || bounds.size.y <= 0 || bounds.size.z <= 0)
                throw new InvalidOperationException("Empty entry art: " + key);
            holder.transform.localScale = new Vector3(size.x / bounds.size.x, size.y / bounds.size.y, size.z / bounds.size.z);
            Vector3 basePoint = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            holder.transform.localPosition = foot - Vector3.Scale(basePoint, holder.transform.localScale);
        }

        /// <summary>Collect actual imported mesh extents; no nominal primitive dimensions.</summary>
        private static Bounds RenderBounds(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) throw new InvalidOperationException("Entry asset has no renderer: " + root.name);
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        /// <summary>Validate every component before writing the private prefab.</summary>
        internal static void Save(string key, Action<Transform> compose)
        {
            var root = new GameObject(key);
            try
            {
                compose(root.transform);
                foreach (Component component in root.GetComponentsInChildren<Component>(true))
                    if (!(component is Transform || component is MeshFilter || component is Renderer || component is LODGroup || component is Animator))
                        throw new InvalidOperationException("Non-passive entry art: " + key);
                if (PrefabUtility.SaveAsPrefabAsset(root, Output + key + ".prefab") == null)
                    throw new IOException("Could not save private entry art: " + key);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
