#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using AreArpg.UnityClient;
using UnityEditor;
using UnityEngine;

namespace AreArpg.EditorTools
{
    /// <summary>Split only the proven authored bell body from the bronze roof ornament. Original FBX and prefab are untouched.</summary>
    [InitializeOnLoad]
    public static class CourtBellArtBuilder
    {
        private const string Source = "Assets/Resources/ARE/Visuals/EntryCourtWorld.prefab";
        private const string Target = "Assets/PrivateArt/Resources/ARE/CourtBell/Art.asset";
        static CourtBellArtBuilder() { EditorApplication.delayCall += () => BuildIfAvailable(); }

        [MenuItem("Ashen Crypt/Build private court bell projection")]
        public static void BuildMenu() { BuildIfAvailable(); }

        public static bool ExistingBakeMatchesSource(CourtBellArt bake, Mesh source)
            => bake != null && bake.Valid && source != null && bake.SourceMesh == source;

        public static bool BuildIfAvailable()
        {
            var old = AssetDatabase.LoadAssetAtPath<CourtBellArt>(Target);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            var holder = prefab != null ? prefab.transform.Find("Glockenhof/Glockenturm") : null;
            var filter = holder != null ? holder.GetComponentInChildren<MeshFilter>() : null;
            var renderer = filter != null ? filter.GetComponent<MeshRenderer>() : null;
            var source = filter != null ? filter.sharedMesh : null;
            if (old != null)
            {
                // Keep the reviewed bake, but do not claim that a changed/missing source is usable.
                bool matches = ExistingBakeMatchesSource(old, source);
                if (!matches) Debug.LogWarning("Court bell: cached private bake does not match the current tower source; explicit rebake required.");
                return matches;
            }
            const int slot = CourtBellArt.BronzeSlot;
            if (source == null || renderer == null || source.subMeshCount <= slot ||
                renderer.sharedMaterials.Length <= slot || renderer.sharedMaterials[slot] == null ||
                !string.Equals(renderer.sharedMaterials[slot].name, "bronze", StringComparison.OrdinalIgnoreCase)) return false;
            var bronze = source.GetIndices(slot);
            if (bronze.Length != (CourtBellArt.BellTriangles + CourtBellArt.OtherBronzeTriangles) * 3) return false;
            var verts = source.vertices; var toHolder = holder.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            var points = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++) points[i] = toHolder.MultiplyPoint3x4(verts[i]);
            var bell = new List<int>(); var keep = new List<int>();
            var sectors = new List<int>[] { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
            // Source geometry readback: 435 actual bell triangles at local height 4.0–5.8 m;
            // the other 153 bronze triangles belong to the rooftop ornament, not the bell.
            for (int i = 0; i < bronze.Length; i += 3)
            {
                int a = bronze[i], b = bronze[i + 1], c = bronze[i + 2];
                bool body = IsBellVertex(points[a]) && IsBellVertex(points[b]) && IsBellVertex(points[c]);
                var target = body ? bell : keep; target.Add(a); target.Add(b); target.Add(c);
                if (!body) continue;
                Vector3 center = (points[a] + points[b] + points[c]) / 3f;
                int sector = (center.x >= 0f ? 1 : 0) + (center.z >= 0f ? 2 : 0);
                sectors[sector].Add(a); sectors[sector].Add(b); sectors[sector].Add(c);
            }
            if (bell.Count != CourtBellArt.BellTriangles * 3 || keep.Count != CourtBellArt.OtherBronzeTriangles * 3)
                { Debug.LogWarning("Court bell: source bronze partition differs; private bake withheld."); return false; }
            var bounds = BoundsOf(points, bell);
            Vector3 pivot = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            var art = ScriptableObject.CreateInstance<CourtBellArt>();
            art.SourceMesh = source;
            art.Pivot = pivot;
            art.TowerWithoutBell = CopyTower(source, slot, keep);
            art.Bell = Slice(source, points, toHolder, bell, pivot, "Court bell intact");
            art.Fragments = new Mesh[sectors.Length];
            for (int i = 0; i < sectors.Length; i++)
            {
                if (sectors[i].Count == 0) throw new InvalidOperationException("Empty verified bronze sector");
                art.Fragments[i] = Slice(source, points, toHolder, sectors[i], BoundsOf(points, sectors[i]).center, "Court bell fragment " + (i + 1));
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Target));
            AssetDatabase.CreateAsset(art, Target);
            AssetDatabase.AddObjectToAsset(art.TowerWithoutBell, art);
            AssetDatabase.AddObjectToAsset(art.Bell, art);
            foreach (Mesh m in art.Fragments) AssetDatabase.AddObjectToAsset(m, art);
            EditorUtility.SetDirty(art); AssetDatabase.SaveAssets();
            Debug.Log("COURT_BELL_BAKE " + bell.Count / 3 + " intact bronze triangles; " + keep.Count / 3 + " roof bronze triangles retained.");
            return art.Valid;
        }

        private static bool IsBellVertex(Vector3 p) => p.y >= 4f && p.y <= 5.8f;

        private static Bounds BoundsOf(Vector3[] points, List<int> indices)
        {
            var b = new Bounds(points[indices[0]], Vector3.zero);
            foreach (int i in indices) b.Encapsulate(points[i]);
            return b;
        }

        private static Mesh CopyTower(Mesh source, int bronzeSlot, List<int> keep)
        {
            var copy = new Mesh { name = "Court tower without bell", indexFormat = source.indexFormat };
            copy.vertices = source.vertices; copy.normals = source.normals; copy.tangents = source.tangents;
            copy.colors32 = source.colors32;
            for (int channel = 0; channel < 8; channel++)
            {
                var uv = new List<Vector4>(); source.GetUVs(channel, uv);
                if (uv.Count > 0) copy.SetUVs(channel, uv);
            }
            copy.subMeshCount = source.subMeshCount;
            for (int i=0; i<source.subMeshCount; i++)
                copy.SetIndices(i == bronzeSlot ? keep.ToArray() : source.GetIndices(i), source.GetTopology(i), i, false);
            copy.bounds = source.bounds; return copy;
        }

        private static Mesh Slice(Mesh source, Vector3[] points, Matrix4x4 toHolder, List<int> indices, Vector3 pivot, string name)
        {
            var mesh = new Mesh { name = name };
            var map = new Dictionary<int, int>();
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            var normals = source.normals; var tex = source.uv;
            foreach (int original in indices)
            {
                if (!map.TryGetValue(original, out int index))
                {
                    map[original] = index = v.Count; v.Add(points[original] - pivot);
                    if (normals.Length == points.Length) n.Add(toHolder.MultiplyVector(normals[original]).normalized);
                    if (tex.Length == points.Length) uv.Add(tex[original]);
                }
                tris.Add(index);
            }
            mesh.SetVertices(v); if (n.Count == v.Count) mesh.SetNormals(n);
            if (uv.Count == v.Count) mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            if (n.Count != v.Count) mesh.RecalculateNormals();
            if (uv.Count == v.Count) mesh.RecalculateTangents();
            mesh.RecalculateBounds(); return mesh;
        }
    }
}
#endif
