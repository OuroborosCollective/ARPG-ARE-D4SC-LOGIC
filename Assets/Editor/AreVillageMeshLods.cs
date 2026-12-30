using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AreArpg.EditorTools
{
    // Bake private mesh copies once. The existing distance bands choose levels in
    // both exterior projections. Authoring sources and physical meshes stay intact.
    public static class AreVillageMeshLods
    {
        private const string Village = "Assets/Resources/ARE/Visuals/EntryVillageWorld.prefab";
        private const string Output = "Assets/PrivateArt/VillageMeshLods878";
        private static readonly string[] Required =
        {
            "SM_HouseBuilding_001_a_LOD0", "SM_HouseBuilding_002_a_LOD0",
            "SM_FCK_Lrg_Wall_Archway_6m", "SM_FCK_XLrg_Buttress_Base", "SM_S_NaveSecondFloorWallWindow"
        };

        private static long Triangles(Mesh mesh, int level)
        {
            long count = 0;
            for (int i = 0; i < mesh.subMeshCount; ++i)
            {
                if (mesh.GetTopology(i) != MeshTopology.Triangles)
                    throw new InvalidOperationException(mesh.name + ": not a triangle mesh");
                count += mesh.GetIndexCount(i, level) / 3;
            }
            return count;
        }

        // Mesh optimisation may permute vertices and reorder triangles. Compare
        // their exact vertex bytes, winding and multiplicity per material slot.
        private static void VerifyNear(Mesh original, Mesh result)
        {
            if (!original.GetVertexAttributes().SequenceEqual(result.GetVertexAttributes()))
                throw new InvalidOperationException("Vertex format changed: " + original.name);
            var vertices = new Dictionary<string, int>(StringComparer.Ordinal);
            int[] Ids(Mesh mesh)
            {
                using var data = Mesh.AcquireReadOnlyMeshData(mesh);
                var view = data[0];
                var streams = Enumerable.Range(0, view.vertexBufferCount)
                    .Select(i => view.GetVertexData<byte>(i).ToArray()).ToArray();
                var strides = Enumerable.Range(0, view.vertexBufferCount).Select(i => view.GetVertexBufferStride(i)).ToArray();
                var bytes = new byte[strides.Sum()];
                int[] ids = new int[mesh.vertexCount];
                for (int i = 0; i < ids.Length; i++)
                {
                    int offset = 0;
                    for (int s = 0; s < streams.Length; s++)
                    {
                        Buffer.BlockCopy(streams[s], i * strides[s], bytes, offset, strides[s]);
                        offset += strides[s];
                    }
                    var key = Convert.ToBase64String(bytes);
                    if (!vertices.TryGetValue(key, out int id)) vertices.Add(key, id = vertices.Count);
                    ids[i] = id;
                }
                return ids;
            }
            var before = Ids(original);
            var after = Ids(result);
            for (int s = 0; s < original.subMeshCount; ++s)
            {
                var faces = new Dictionary<(int, int, int), int>();
                void Count(int[] indices, int[] ids, int sign)
                {
                    for (int i = 0; i < indices.Length; i += 3)
                    {
                        int a = ids[indices[i]], b = ids[indices[i + 1]], c = ids[indices[i + 2]];
                        var face = a <= b && a <= c ? (a, b, c) : b <= c ? (b, c, a) : (c, a, b);
                        faces.TryGetValue(face, out int count);
                        faces[face] = count + sign;
                    }
                }
                Count(original.GetIndices(s), before, 1);
                Count(result.GetIndices(s, 0, true), after, -1);
                if (faces.Values.Any(n => n != 0))
                    throw new InvalidOperationException("Near triangles changed: " + original.name + " submesh " + s);
            }
        }

        // The source prefab deliberately keeps the artist's meshes. A private
        // build must use the prepared village that was exercised in Play Mode.
        // Do not bake, save or replace assets as a side effect of validation.
        internal static void RequirePlayableVillage()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(Village);
            if (!root) throw new InvalidOperationException("The playable village prefab is missing.");
            var filters = root.GetComponentsInChildren<MeshFilter>(true);
            foreach (string name in Required)
            {
                var baked = AssetDatabase.LoadAssetAtPath<Mesh>(Output + "/" + name + ".asset");
                if (!baked || baked.name != name || baked.lodCount != 6)
                    throw new InvalidOperationException("Prepare the private village mesh LODs before building: " + name);
                bool assigned = false;
                foreach (var filter in filters)
                {
                    var mesh = filter.sharedMesh;
                    if (!mesh || mesh.name != name || !filter.GetComponent<MeshRenderer>()) continue;
                    if (mesh != baked)
                        throw new InvalidOperationException("The village still points to an unprepared mesh: " + name);
                    assigned = true;
                }
                if (!assigned) throw new InvalidOperationException("Missing village landmark: " + name);
            }
        }

        [MenuItem("ARE ARPG/Art/Bake Village Exterior Mesh LODs")]
        public static void Bake()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !AssetDatabase.LoadAssetAtPath<GameObject>(Village))
                throw new InvalidOperationException("The private village prefab must be available outside Play Mode.");
            var root = PrefabUtility.LoadPrefabContents(Village);
            try
            {
                var filters = root.GetComponentsInChildren<MeshFilter>(true)
                    .Where(f => f.sharedMesh && f.GetComponent<MeshRenderer>() && Required.Contains(f.sharedMesh.name)).ToArray();
                var meshes = filters.Select(f => f.sharedMesh).Distinct().OrderBy(m => m.name, StringComparer.Ordinal).ToArray();
                if (meshes.Length != Required.Length || Required.Any(n => meshes.Count(m => m.name == n) != 1))
                    throw new InvalidOperationException("Village landmarks changed. Review the referenced meshes before baking.");
                var replacements = new Dictionary<Mesh, Mesh>();
                foreach (var original in meshes)
                {
                    if (original.lodCount > 1) continue;
                    if (!original.isReadable || AssetDatabase.LoadMainAssetAtPath(Output + "/" + original.name + ".asset") != null)
                        throw new InvalidOperationException("Unreadable mesh or conflicting LOD asset: " + original.name);
                    Mesh copy = UnityEngine.Object.Instantiate(original);
                    copy.name = original.name;
                    MeshLodUtility.GenerateMeshLods(copy, 5);
                    if (copy.lodCount < 2 || copy.subMeshCount != original.subMeshCount ||
                        !copy.bounds.Equals(original.bounds) || Triangles(copy, 0) != Triangles(original, 0) ||
                        Triangles(copy, copy.lodCount - 1) >= Triangles(copy, 0))
                        throw new InvalidOperationException("Invalid LOD chain: " + copy.name);
                    VerifyNear(original, copy);
                    replacements.Add(original, copy);
                }
                if (replacements.Count != 0)
                {
                    if (!AssetDatabase.IsValidFolder(Output) &&
                        string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets/PrivateArt", "VillageMeshLods878")))
                        throw new InvalidOperationException("Cannot create village LOD folder.");
                    foreach (var pair in replacements)
                        AssetDatabase.CreateAsset(pair.Value, Output + "/" + pair.Key.name + ".asset");
                    foreach (var filter in filters)
                        if (replacements.TryGetValue(filter.sharedMesh, out var replacement))
                            filter.sharedMesh = replacement;
                    if (!PrefabUtility.SaveAsPrefabAsset(root, Village))
                        throw new InvalidOperationException("Village LOD assignments could not be saved.");
                    AssetDatabase.SaveAssets();
                }
                var saved = AssetDatabase.LoadAssetAtPath<GameObject>(Village).GetComponentsInChildren<MeshFilter>(true);
                foreach (var name in Required)
                {
                    var assigned = saved.Where(f => f.sharedMesh && f.sharedMesh.name == name && f.GetComponent<MeshRenderer>()).ToArray();
                    if (assigned.Length != filters.Count(f => f.sharedMesh.name == name) || assigned.Any(f => f.sharedMesh.lodCount < 2))
                        throw new InvalidOperationException("Incomplete village LOD assignments: " + name);
                    var mesh = assigned[0].sharedMesh;
                    Debug.Log("VILLAGE_LODS " + name + " count=" + assigned.Length + " triangles=" +
                        string.Join("/", Enumerable.Range(0, mesh.lodCount).Select(i => Triangles(mesh, i))));
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
