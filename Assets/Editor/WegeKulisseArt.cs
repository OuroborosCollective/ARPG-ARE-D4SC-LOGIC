using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Private art for the Kammweg and Pilgerpfad scenery (owner decision 2026-12-07, PathDressing). Bakes passive Resources prefabs
/// from bought packages that are already imported in the main editor: upright rough stones (Daniel Mistage "Stylized Fantasy
/// Armory", SFNP_Runestone without their glowing rune submesh), mossy rocks (same package), small votive stations and cold candle
/// stubs and broken setts ("Stylized Dark Fantasy Asset"). Everything is stripped to transforms, mesh filters and renderers; stone
/// and wax get shared URP materials under the gitignored Assets/PrivateArt/WegeKulisse (weathered grey stone, warm dark wax, no
/// emission). Outputs go to the gitignored Assets/Resources/ARE/Visuals/Weg*.prefab; the runtime falls back to older keys or
/// primitives without them. Safe to run again.
/// </summary>
public static class WegeKulisseArt
{
    const string Visuals = "Assets/Resources/ARE/Visuals/";
    const string Folder = "Assets/PrivateArt/WegeKulisse/";
    const string Runestones = "Assets/Daniel Mistage/Stylized Fantasy Armory/Prefabs/Extra Content/Fantasy Nature Pack - Forest/SFNP_Runestone_00";
    const string MossRocks = "Assets/Daniel Mistage/Stylized Fantasy Armory/Prefabs/Nature/Rocks/Rock + Moss/RockMoss.00";
    const string DarkFantasy = "Assets/Stylized Dark Fantasy Asset/Prefabs/";

    [MenuItem("ARE ARPG/Art/Wege-Kulisse (Kammweg und Pilgerpfad)")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder("Assets/PrivateArt/WegeKulisse")) AssetDatabase.CreateFolder("Assets/PrivateArt", "WegeKulisse");
        var stone = SharedMaterial("WegStein", new Color(.56f, .54f, .5f), Runestones + "1.prefab", "BASIC");
        var wax = SharedMaterial("WegKerzenwachs", new Color(.45f, .34f, .23f), DarkFantasy + "Decorative/Candle_x3.prefab", "Candle");
        var built = new List<string>();

        // Upright, roughly hewn pilgrim and way stones: three silhouettes, glow submesh replaced by stone.
        foreach (var (key, variant) in new[] { ("WegPilgerstein1", 1), ("WegPilgerstein2", 3), ("WegPilgerstein3", 6) })
            if (Save(key, root => Add(root, Runestones + variant + ".prefab", stone, Vector3.zero, 1.5f, 0f) != null)) built.Add(key);

        // Mossy rocks at the paving edge and on the ridge.
        foreach (var (key, variant) in new[] { ("WegMoosstein1", 1), ("WegMoosstein2", 3) })
            if (Save(key, root => Add(root, MossRocks + variant + ".prefab", null, Vector3.zero, .6f, 0f) != null)) built.Add(key);

        // Cold candle stubs: warm dark wax, no flames.
        if (Save("WegKerzenrest", root => Add(root, DarkFantasy + "Decorative/Candle_x3.prefab", wax, Vector3.zero, .3f, 0f) != null)) built.Add("WegKerzenrest");

        // Broken setts: a loose cluster of the package's low stones, a little tilted.
        if (Save("WegBruchpflaster", root =>
            {
                int placed = 0;
                var spots = new[] { (1, -.35f, -.1f, 20f), (2, .05f, .2f, 75f), (3, .4f, -.15f, 140f), (1, -.05f, -.35f, 210f), (2, .3f, .35f, 300f) };
                foreach (var (stoneId, x, z, yaw) in spots)
                    if (Add(root, DarkFantasy + "Stones/Stone_low_0" + stoneId + ".prefab", stone, new Vector3(x, 0f, z), .16f, yaw, 6f) != null) placed++;
                return placed > 0;
            })) built.Add("WegBruchpflaster");

        // Small votive station: a weathered stele, an offering stone in front with candle stubs, more stubs and a mossy rock beside.
        if (Save("WegAndachtsnische", root =>
            {
                if (Add(root, Runestones + "4.prefab", stone, Vector3.zero, 1.45f, 0f) == null) return false;
                var ledge = Add(root, DarkFantasy + "Stones/Stone_low_02.prefab", stone, new Vector3(0f, 0f, .5f), .38f, 8f);
                float top = ledge != null ? Bounds(ledge).max.y : 0f;
                Add(root, DarkFantasy + "Decorative/Candle_x3.prefab", wax, new Vector3(.05f, top, .5f), .26f, 30f);
                Add(root, DarkFantasy + "Decorative/Candle_x3.prefab", wax, new Vector3(-.45f, 0f, .35f), .22f, 200f);
                Add(root, MossRocks + "3.prefab", null, new Vector3(.55f, 0f, .15f), .45f, 60f);
                return true;
            })) built.Add("WegAndachtsnische");

        AssetDatabase.SaveAssets();
        Debug.Log("WEGE_KULISSE " + built.Count + " prefabs: " + string.Join(", ", built));
    }

    static Material SharedMaterial(string name, Color color, string texturePrefab, string materialHint)
    {
        string path = Folder + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        // Keep the package's own texture (palette or wax) under a muted, unlit-free tint.
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(texturePrefab);
        var textured = source == null ? null : source.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials)
            .FirstOrDefault(m => m != null && m.name.IndexOf(materialHint, StringComparison.OrdinalIgnoreCase) >= 0 && m.mainTexture != null)
            ?? source?.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).FirstOrDefault(m => m != null && m.mainTexture != null);
        if (textured != null) material.mainTexture = textured.mainTexture;
        material.color = color;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .12f);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
        material.DisableKeyword("_EMISSION");
        if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", Color.black);
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        material.enableInstancing = true;
        EditorUtility.SetDirty(material);
        return material;
    }

    static bool Save(string key, Func<Transform, bool> compose)
    {
        var root = new GameObject(key);
        try
        {
            if (!compose(root.transform) || root.GetComponentsInChildren<Renderer>(true).Length == 0)
            {
                Debug.LogWarning("WEGE_KULISSE skipped " + key + ": source package missing");
                return false;
            }
            if (!PrefabUtility.SaveAsPrefabAsset(root, Visuals + key + ".prefab")) throw new Exception(key);
            return true;
        }
        finally { Object.DestroyImmediate(root); }
    }

    /// <summary>Instantiate a package prefab under the root: stripped, re-materialed, scaled to height, foot at the offset.</summary>
    static Transform Add(Transform root, string prefabPath, Material material, Vector3 foot, float height, float yaw, float tilt = 0f)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (source == null) return null;
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
        PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        instance.transform.SetParent(root, false);
        Strip(instance, material);
        if (instance.GetComponentsInChildren<Renderer>(true).Length == 0) { Object.DestroyImmediate(instance); return null; }
        var t = instance.transform;
        t.localPosition = Vector3.zero; t.localRotation = Quaternion.Euler(tilt, yaw, tilt * .5f); t.localScale = Vector3.one;
        var b = Bounds(t);
        t.localScale = Vector3.one * (height / Mathf.Max(.01f, b.size.y));
        b = Bounds(t);
        t.position += root.TransformPoint(foot) - new Vector3(b.center.x, b.min.y, b.center.z);
        return t;
    }

    /// <summary>Only transforms, mesh filters, renderers and LOD groups survive; flame and glow parts go.</summary>
    static void Strip(GameObject instance, Material material)
    {
        foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null) continue;
            bool flame = renderer is ParticleSystemRenderer || renderer.sharedMaterials.Any(m => m != null &&
                (m.name.IndexOf("fire", StringComparison.OrdinalIgnoreCase) >= 0 || m.name.IndexOf("flame", StringComparison.OrdinalIgnoreCase) >= 0));
            if (flame && renderer.gameObject != instance) { Object.DestroyImmediate(renderer.gameObject); continue; }
            if (material != null && renderer is MeshRenderer)
                renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
        }
        foreach (var component in instance.GetComponentsInChildren<Component>(true).Reverse())
        {
            if (component == null || component is Transform || component is MeshFilter || component is MeshRenderer || component is LODGroup) continue;
            Object.DestroyImmediate(component);
        }
    }

    static Bounds Bounds(Transform t)
    {
        var renderers = t.GetComponentsInChildren<Renderer>(true);
        var b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        return b;
    }
}
