using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Private art for the memorial grave in the Totenhain (#266). Menu ARE ARPG/Art/Build Gedenkgrab, or -executeMethod
/// GedenkgrabArt.Build. The stone is the original broken gravestone of Aschenwacht (Grabmale family). No installed
/// purchased pack holds a single white flower, so the flower is one stem of the original hellebore (Bewuchs family) with
/// its own bloom set in white: one stem, one leaf rosette, one bloom. Writes only the gitignored
/// Assets/Resources/ARE/Visuals files; the result keeps only meshes and renderers (no collider, light, particle or script).
/// The stone stands with its bottom centre on the origin and its face towards -Z.
/// </summary>
public static class GedenkgrabArt
{
    const string Visuals = "Assets/Resources/ARE/Visuals/";
    public const string Key = "TotenhainGedenkgrab";
    const string Stone = "Assets/PrivateArt/Aschenwacht_II_Game/Models/Grabmal_Bruch.fbx";
    // The detailed glTF original gives the shape (its game-ready FBX has only a few triangles per stem). This builder runs
    // in the main editor, which imports glTF. A release build has no glTF importer, so the RESULT must not depend on the
    // .glb: the flower's mesh is saved as an asset of its own and its materials come from the game-ready set.
    const string Hellebore = "Assets/PrivateArt/Aschenwacht_II/Modelle/Umgebung/Bewuchs/Nieswurz_02.glb";
    const string GameMaterials = "Assets/PrivateArt/Aschenwacht_II_Game/Materials/";
    // The flower beside the stone, in metres from the stone: TotenhainMemorial.Flower minus TotenhainMemorial.Stone.
    // West of the stone, where no root of the ash runs.
    static readonly Vector3 FlowerAt = new Vector3(-.75f, 0f, -.05f);
    // It nods away from the stone, towards whoever walks up from the south.
    static readonly Vector3 FlowerLean = new Vector3(-.3f, 0f, -1f);
    // Larger than the hellebore's own stems so the single bloom reads from the chase camera in the lasting night.
    const float FlowerScale = 1.4f;
    static readonly Color PetalWhite = new Color(.95f, .94f, .91f), PetalGlow = new Color(.2f, .2f, .22f);

    [MenuItem("ARE ARPG/Art/Build Gedenkgrab")]
    public static void Build()
    {
        var root = new GameObject(Key);
        try
        {
            int triangles = PutStone(root.transform) + PutFlower(root.transform);
            if (PrefabUtility.SaveAsPrefabAsset(root, Visuals + Key + ".prefab") == null) throw new Exception("Could not save " + Key);
            AssetDatabase.SaveAssets();
            Debug.Log("ARE_GEDENKGRAB_ART: memorial built, " + triangles + " triangles");
        }
        finally { Object.DestroyImmediate(root); }
    }

    static int PutStone(Transform root)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Stone);
        if (!model) throw new Exception("Missing model " + Stone);
        var holder = new GameObject("Grabmal_Bruch").transform;
        var mesh = Object.Instantiate(model, holder, false);
        foreach (var component in mesh.GetComponentsInChildren<Component>(true))
            if (component && !(component is Transform || component is MeshFilter || component is MeshRenderer))
                Object.DestroyImmediate(component);
        var renderers = mesh.GetComponentsInChildren<MeshRenderer>();
        if (renderers.Length == 0) throw new Exception("No renderers on " + Stone);
        var b = renderers[0].bounds;
        foreach (var renderer in renderers) b.Encapsulate(renderer.bounds);
        holder.position = -new Vector3(b.center.x, b.min.y, b.center.z);
        holder.SetParent(root, true);
        return mesh.GetComponentsInChildren<MeshFilter>().Sum(f => Triangles(f.sharedMesh));
    }

    static int Triangles(Mesh mesh) { int n = 0; for (int i = 0; i < mesh.subMeshCount; i++) n += (int)(mesh.GetIndexCount(i) / 3); return n; }

    sealed class Island { public List<int> Triangles = new List<int>(); public Bounds Bounds; public Vector3 Top, Bottom; }

    /// <summary>The connected pieces of one submesh; vertices at the same place count as one.</summary>
    static List<Island> Islands(Mesh mesh, int submesh, Vector3[] vertices)
    {
        int[] tri = mesh.GetTriangles(submesh);
        var parent = new Dictionary<int, int>();
        Func<int, int> find = null;
        find = x => { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; };
        var byPlace = new Dictionary<Vector3Int, int>();
        foreach (int i in tri)
        {
            if (parent.ContainsKey(i)) continue;
            parent[i] = i;
            var place = Vector3Int.RoundToInt(vertices[i] * 5000f);
            if (byPlace.TryGetValue(place, out int same)) parent[find(i)] = find(same); else byPlace[place] = i;
        }
        for (int i = 0; i < tri.Length; i += 3) { parent[find(tri[i])] = find(tri[i + 1]); parent[find(tri[i + 1])] = find(tri[i + 2]); }
        var islands = new Dictionary<int, Island>();
        for (int i = 0; i < tri.Length; i += 3)
        {
            int id = find(tri[i]);
            if (!islands.TryGetValue(id, out var island))
                islands[id] = island = new Island { Bounds = new Bounds(vertices[tri[i]], Vector3.zero), Top = vertices[tri[i]], Bottom = vertices[tri[i]] };
            for (int k = 0; k < 3; k++)
            {
                Vector3 v = vertices[tri[i + k]];
                island.Triangles.Add(tri[i + k]);
                island.Bounds.Encapsulate(v);
                if (v.y > island.Top.y) island.Top = v;
                if (v.y < island.Bottom.y) island.Bottom = v;
            }
        }
        return islands.Values.ToList();
    }

    /// <summary>One stem of the hellebore with its rosette, its bloom and the bloom's heart, as a mesh of its own.</summary>
    static int PutFlower(Transform root)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Hellebore);
        if (!model) throw new Exception("Missing model " + Hellebore);
        var filter = model.GetComponentInChildren<MeshFilter>();
        // A copy is readable in the Editor whatever the model's import setting says.
        var source = Object.Instantiate(filter.sharedMesh);
        var materials = filter.GetComponent<MeshRenderer>().sharedMaterials;
        int leaf = Array.FindIndex(materials, m => m && m.name.StartsWith("Leaf")), petal = Array.FindIndex(materials, m => m && m.name.StartsWith("Garnet")),
            heart = Array.FindIndex(materials, m => m && m.name.StartsWith("Bronze"));
        try
        {
            return BuildFlower(root, filter, source, materials, leaf, petal, heart);
        }
        finally { Object.DestroyImmediate(source); }
    }

    static int BuildFlower(Transform root, MeshFilter filter, Mesh source, Material[] materials, int leaf, int petal, int heart)
    {
        if (leaf < 0 || petal < 0 || heart < 0 || source.subMeshCount != materials.Length)
            throw new Exception("Unexpected hellebore model " + Hellebore);
        // The model's own node transform (unit scale, axis turn) is baked into the copied vertices below.
        var toRoot = filter.transform.localToWorldMatrix;
        var vertices = source.vertices;
        for (int i = 0; i < vertices.Length; i++) vertices[i] = toRoot.MultiplyPoint3x4(vertices[i]);
        var blooms = Islands(source, petal, vertices);
        var leaves = Islands(source, leaf, vertices);
        var hearts = Islands(source, heart, vertices);
        // The tallest bloom, the stem that ends in it (the slender leaf island reaching highest towards it), the rosette
        // that sits on that stem and the heart inside the bloom.
        var bloom = blooms.OrderByDescending(i => i.Bounds.center.y).First();
        var stem = leaves.Where(i => i.Triangles.Count / 3 <= 48).OrderBy(i => (i.Top - bloom.Bounds.center).sqrMagnitude).First();
        var rosette = leaves.Where(i => i != stem).OrderBy(i => (i.Bounds.center - stem.Bounds.center).sqrMagnitude).First();
        var core = hearts.OrderBy(i => (i.Bounds.center - bloom.Bounds.center).sqrMagnitude).First();
        if ((stem.Top - bloom.Bounds.center).magnitude > .12f || (core.Bounds.center - bloom.Bounds.center).magnitude > .08f)
            throw new Exception("Could not match one stem to one bloom");

        Vector3 foot = stem.Bottom;
        var groups = new[] { stem.Triangles.Concat(rosette.Triangles).ToList(), bloom.Triangles, core.Triangles };
        var map = new Dictionary<int, int>();
        var kept = new List<int>();
        var indices = new List<int>[groups.Length];
        for (int g = 0; g < groups.Length; g++)
        {
            indices[g] = new List<int>();
            foreach (int old in groups[g])
            {
                if (!map.TryGetValue(old, out int now)) { map[old] = now = kept.Count; kept.Add(old); }
                indices[g].Add(now);
            }
        }
        var normals = source.normals; var uv = source.uv; var tangents = source.tangents;
        for (int i = 0; i < normals.Length; i++) normals[i] = toRoot.MultiplyVector(normals[i]).normalized;
        for (int i = 0; i < tangents.Length; i++) { Vector3 t = toRoot.MultiplyVector(tangents[i]).normalized; tangents[i] = new Vector4(t.x, t.y, t.z, tangents[i].w); }
        var mesh = new Mesh { name = Key + "_Blume" };
        mesh.SetVertices(kept.Select(i => vertices[i] - foot).ToList());
        if (normals.Length == vertices.Length) mesh.SetNormals(kept.Select(i => normals[i]).ToList());
        if (uv.Length == vertices.Length) mesh.SetUVs(0, kept.Select(i => uv[i]).ToList());
        if (tangents.Length == vertices.Length) mesh.SetTangents(kept.Select(i => tangents[i]).ToList());
        mesh.subMeshCount = groups.Length;
        for (int g = 0; g < groups.Length; g++) mesh.SetTriangles(indices[g], g);
        mesh.RecalculateBounds();
        AssetDatabase.DeleteAsset(Visuals + Key + "_Blume.asset");
        AssetDatabase.CreateAsset(mesh, Visuals + Key + "_Blume.asset");

        var white = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Bluetenweiss" };
        white.SetColor("_BaseColor", PetalWhite);
        white.SetFloat("_Smoothness", .22f);
        white.SetFloat("_Cull", 0f); // petals are seen from both sides
        white.doubleSidedGI = true;
        white.EnableKeyword("_EMISSION");
        white.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        white.SetColor("_EmissionColor", PetalGlow);
        AssetDatabase.DeleteAsset(Visuals + Key + "_Bluetenweiss.mat");
        AssetDatabase.CreateAsset(white, Visuals + Key + "_Bluetenweiss.mat");

        var flower = new GameObject("Weisse_Blume");
        flower.AddComponent<MeshFilter>().sharedMesh = mesh;
        var leafMaterial = AssetDatabase.LoadAssetAtPath<Material>(GameMaterials + "Leaf.mat");
        var heartMaterial = AssetDatabase.LoadAssetAtPath<Material>(GameMaterials + "Bronze.mat");
        if (!leafMaterial || !heartMaterial) throw new Exception("Missing game-ready materials under " + GameMaterials);
        flower.AddComponent<MeshRenderer>().sharedMaterials = new[] { leafMaterial, white, heartMaterial };
        Vector3 lean = bloom.Bounds.center - foot; lean.y = 0f;
        flower.transform.rotation = lean.sqrMagnitude < 1e-6f ? Quaternion.identity :
            Quaternion.FromToRotation(lean.normalized, FlowerLean.normalized);
        flower.transform.localScale = Vector3.one * FlowerScale;
        flower.transform.position = FlowerAt;
        flower.transform.SetParent(root, true);
        return Triangles(mesh);
    }
}
