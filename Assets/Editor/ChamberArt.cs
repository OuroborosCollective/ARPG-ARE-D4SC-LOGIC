using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Private art for the two chambers of newly laid runs (owner decision 2026-12-07): the refuge in the side chamber of the
/// journey cave and the burial vault of the mill crypt. Menu ARE ARPG/Art/Chambers/Build Chamber Visuals, or -executeMethod
/// ChamberArt.Build. Purchased packs come first (owner, 2026-12-07); a private Aschenwacht original only where no purchased
/// model fits (the chest tomb: no sarcophagus of a purchased pack is installed). The vault's niches and candles come from
/// the Hivemind dungeon kit through HivemindCryptArt when it is installed, otherwise and for the ossuary pillar from the
/// dark fantasy pack through DarkFantasyCryptArt. Writes only the gitignored
/// Assets/Resources/ARE/Visuals prefabs; every result keeps only meshes and renderers (no collider, light, particle or script).
/// Each visual stands with its bottom centre on its origin and its long side along local X, facing +Z.
/// </summary>
public static class ChamberArt
{
    const string Visuals = "Assets/Resources/ARE/Visuals/";
    const string Aschenwacht = "Assets/PrivateArt/Aschenwacht_II_Game/Models/";
    const string InguzPrefabs = "Assets/PrivateArt/DesignAssets/MedievalAndWarProps/Inguz Media Studio/The Beauty Medieval War Banners and PROPS/Prefab/";
    const string LowPolyPrefabs = "Assets/PrivateArt/DesignAssets/SimpleMedievalProps/LowPolyMedievalPropsLite/Prefabs/";
    const string RpgPrefabs = "Assets/PrivateArt/DesignAssets/RPGMedievalProps01/Medieval Props Pack 01/Universal Render Pipeline(URP)/Prefabs/";
    const string Armory = "Assets/Daniel Mistage/Stylized Fantasy Armory/Prefabs/Decorative Props/";

    sealed class Part { public string Path; public Vector3 At, Size; public float Yaw, Tilt; }
    static Part P(string path, float x, float y, float z, float w, float h, float d, float yaw = 0f, float tilt = 0f)
    {
        return new Part { Path = path, At = new Vector3(x, y, z), Size = new Vector3(w, h, d), Yaw = yaw, Tilt = tilt };
    }

    /// <summary>Key and parts of every chamber visual. Sizes are across, high and deep in metres before the turn.</summary>
    static readonly KeyValuePair<string, Part[]>[] Pieces =
    {
        // Burial vault: a low chest tomb (Aschenwacht original, measured within the Grabmale family). Its long side runs
        // along the model's depth (as in the Totenhain), so it is turned a quarter to lie along the wall.
        new KeyValuePair<string, Part[]>("VaultTomb", new[] { P(Aschenwacht + "Grabmal_Grabplatte.fbx", 0, 0, 0, 1.05f, .85f, 2.2f, 90f) }),
        // Refuge: rough rock walls, a loose rock, a dead fire pit, an old sleeping place and broken vessels (purchased packs).
        // The packs' own prefabs carry their textured materials; their bare FBX files import untextured (photo review 2026-12-07).
        // The wall is low and shallow: its jagged crest stays below head height and off the walked floor.
        new KeyValuePair<string, Part[]>("CaveRockWall", new[] { P(InguzPrefabs + "Rock_Wall.prefab", 0, 0, 0, 4.4f, 2.3f, .8f) }),
        new KeyValuePair<string, Part[]>("CaveRock", new[] { P(InguzPrefabs + "Rock_A.prefab", 0, 0, 0, .9f, .55f, .8f) }),
        new KeyValuePair<string, Part[]>("CaveFirePit", new[]
        {
            P(InguzPrefabs + "Firewood_A.prefab", 0, 0, 0, .95f, .32f, .95f, 20f),
            P(InguzPrefabs + "Rock_B.prefab", .72f, 0, 0, .34f, .24f, .32f), P(InguzPrefabs + "Rock_B.prefab", -.72f, 0, 0, .32f, .22f, .34f, 70f),
            P(InguzPrefabs + "Rock_B.prefab", 0, 0, .72f, .36f, .22f, .32f, 140f), P(InguzPrefabs + "Rock_B.prefab", 0, 0, -.72f, .32f, .24f, .32f, 210f),
            P(InguzPrefabs + "Rock_B.prefab", .51f, 0, .51f, .3f, .22f, .3f, 280f), P(InguzPrefabs + "Rock_B.prefab", -.51f, 0, -.51f, .32f, .22f, .32f, 330f),
            P(InguzPrefabs + "Rock_B.prefab", .51f, 0, -.51f, .3f, .2f, .3f, 30f), P(InguzPrefabs + "Rock_B.prefab", -.51f, 0, .51f, .3f, .2f, .3f, 160f),
        }),
        new KeyValuePair<string, Part[]>("CaveBedding", new[]
        {
            P(LowPolyPrefabs + "Carpet_01.prefab", 0, 0, 0, 2.0f, .07f, 1.0f), P(LowPolyPrefabs + "Bag_01.prefab", -.8f, .05f, 0, .6f, .42f, .66f, 90f),
        }),
        // The side chamber's chest: a plain wooden chest with iron fittings (Daniel Mistage, Stylized Fantasy Armory).
        new KeyValuePair<string, Part[]>("CaveChest", new[] { P(Armory + "Chest/ChestS.001.prefab", 0, 0, 0, 1.2f, .8f, .8f) }),
        new KeyValuePair<string, Part[]>("CaveVessel", new[]
        {
            P(Armory + "Vases/Vase.001.prefab", 0, 0, 0, .46f, .62f, .46f), P(Armory + "Vases/Vase.002.prefab", .62f, 0, .12f, .6f, .38f, .38f, 30f, 90f),
            P(RpgPrefabs + "Clay Pot.prefab", -.55f, 0, -.05f, .4f, .38f, .4f),
        }),
    };

    public static string[] Keys() { return Pieces.Select(p => p.Key).ToArray(); }

    [MenuItem("ARE ARPG/Art/Chambers/Build Chamber Visuals")]
    public static void Build()
    {
        foreach (var piece in Pieces)
        {
            var root = new GameObject(piece.Key);
            try
            {
                foreach (var part in piece.Value) Put(root.transform, part);
                if (PrefabUtility.SaveAsPrefabAsset(root, Visuals + piece.Key + ".prefab") == null)
                    throw new Exception("Could not save " + piece.Key);
            }
            finally { Object.DestroyImmediate(root); }
        }
        // The vault's niche wall and candles come from the Hivemind kit when the crypt is built from it; the ossuary pillar (and,
        // without the kit, niche and candles) from the dark fantasy set, which keeps whatever the kit has built.
        // Only where the crypt itself is built from the kit: a kit niche among the older set's lower walls would not line up.
        if (AreArpg.EditorTools.HivemindCryptArt.Owns("DungeonWall"))
            AreArpg.EditorTools.HivemindCryptArt.Build(new[] { "VaultNiche", "VaultCandles" });
        if (AreArpg.EditorTools.DarkFantasyCryptArt.Installed)
            AreArpg.EditorTools.DarkFantasyCryptArt.Build(new[] { "VaultNiche", "VaultOssuary", "VaultCandles" });
        AssetDatabase.SaveAssets();
        Debug.Log("ARE_CHAMBER_ART: " + Pieces.Length + " chamber visuals built");
    }

    static Bounds BoundsOf(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<MeshRenderer>();
        if (renderers.Length == 0) throw new Exception("No renderers on " + go.name);
        var bounds = renderers[0].bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        return bounds;
    }

    /// <summary>A plain copy of the model that keeps only its meshes, fitted into the part's box and stood on the ground.</summary>
    static void Put(Transform root, Part part)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(part.Path);
        if (!model) throw new Exception("Missing model " + part.Path);
        var holder = new GameObject(System.IO.Path.GetFileNameWithoutExtension(part.Path)).transform;
        var mesh = Object.Instantiate(model, holder, false);
        foreach (var component in mesh.GetComponentsInChildren<Component>(true))
            if (component && !(component is Transform || component is MeshFilter || component is MeshRenderer))
                Object.DestroyImmediate(component);
        mesh.transform.localRotation = Quaternion.Euler(0f, 0f, part.Tilt);
        var b = BoundsOf(mesh);
        if (Mathf.Min(b.size.x, b.size.y, b.size.z) < .0001f) throw new Exception("Flat source " + part.Path);
        holder.localScale = new Vector3(part.Size.x / b.size.x, part.Size.y / b.size.y, part.Size.z / b.size.z);
        b = BoundsOf(mesh);
        var turn = Quaternion.Euler(0f, part.Yaw, 0f);
        holder.rotation = turn;
        holder.position = part.At - turn * new Vector3(b.center.x, b.min.y, b.center.z);
        holder.SetParent(root, true);
    }
}
