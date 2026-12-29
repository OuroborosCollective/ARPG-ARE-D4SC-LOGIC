using System.Collections.Generic;
using AshenCrypt.WorldForge.Core;
using AreArpg.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace AreArpg.UnityClient
{
    /// <summary>Read-only outer terrain and distant pines. The authored village and road floors own their foreground.</summary>
    public sealed class BorderlandLandscape : MonoBehaviour
    {
        private Mesh _pine;
        private Material _foliage;
        private FjordLayout _fjord;
        private bool _villageRoad, _roadPaving, _millPaving, _approach;
        // The first complete row just outside the village's 27 m floor.
        private const float PreviewEdge = -16f;

        public static ForgedWorldMap Build(Transform chapter, string region, ForgedWorldMap map = null, FjordLayout fjord = null, bool roadApproach = false) =>
            Create(chapter, region, map, fjord, roadApproach, false)?.Source;

        // Act II uses the published Aschengrenze map even on a cold start in the court.
        internal static BorderlandLandscape VillageBank(Transform parent) =>
            Create(parent, RegionNetwork.Aschengrenze, null, null, false, true);

        internal ForgedWorldMap Source { get; private set; }
        private Transform _outer;
        internal void ShowOuter(bool visible)
        {
            if (_outer != null && _outer.gameObject.activeSelf != visible) _outer.gameObject.SetActive(visible);
        }

        private static BorderlandLandscape Create(Transform chapter, string region, ForgedWorldMap map,
            FjordLayout fjord, bool roadApproach, bool splitBank)
        {
            if (map == null)
            {
                var bytes = Resources.Load<TextAsset>("ARE/RegionalMaps/" + region);
                if (bytes == null) return null;
                map = ForgedWorldMap.FromBytes(bytes.bytes);
            }
            var ground = WorldSurfacePresentation.AshSnow;
            if (ground == null) return null;
            var root = new GameObject("WorldForge_" + region);
            root.transform.SetParent(chapter, false);
            var landscape = root.AddComponent<BorderlandLandscape>();
            // Act 10: the Rotwellen fjord lies west of the station; its basin is cut out of the relief.
            landscape._fjord = region == RegionNetwork.Aschenzoll ? fjord : null;
            if (OpenWorldPilotActivation.Active)
            {
                landscape._villageRoad = region == RegionNetwork.Aschengrenze;
                landscape._roadPaving = region == RegionNetwork.Aschenstrasse;
                landscape._millPaving = region == RegionNetwork.AlteMuehle;
            }
            landscape._approach = landscape._roadPaving && roadApproach;
            landscape.Source = map;
            if (splitBank)
            {
                landscape._outer = new GameObject("Village outer slopes").transform;
                landscape._outer.SetParent(root.transform, false);
            }
            bool forest = region == RegionNetwork.Waldweg;
            var centre = new Vector2(forest ? 46 : 28, forest ? 58 : 28);
            landscape.BuildTerrain(map, centre, ground);
            landscape.BuildGroves(map, centre);
            return landscape;
        }

        /// <summary>Metres outside the fjord basin (negative inside): the bake's extent west of the station plus every parcel.</summary>
        private float FjordDistance(float x, float z)
        {
            if (_fjord == null) return float.PositiveInfinity;
            float distance = Mathf.Max(Mathf.Max(-70f - x, x + 14f), Mathf.Max(-22f - z, z - 138f));
            foreach (var zone in _fjord.Zones)
                distance = Mathf.Min(distance, Mathf.Max(Mathf.Max(zone.West * .001f - x, x - zone.East * .001f),
                    Mathf.Max(zone.South * .001f - z, z - zone.North * .001f)));
            return distance;
        }

        private float Surface(ForgedWorldMap map, Vector2 centre, float x, float z)
        {
            if (BorderlandMaps.IsRegional(map.ContentHash)) return BorderlandMaps.HeightMm(map, Mathf.RoundToInt(x * 1000), Mathf.RoundToInt(z * 1000)) * .001f;
            float rim = Mathf.Max(Mathf.Abs(x) - centre.x, Mathf.Abs(z) - centre.y);
            // The old village backdrop rose across the road starting at 28 m.
            // Carry the actual street through its northern lip, with the same
            // 24 m falloff on both banks. Keep pines on the resulting surface.
            if (_villageRoad && z > 0f)
            {
                const float end = 2f * OpenWorldPilotProjection.StreetSpacingMm * .001f + 34f;
                const float half = ArenaSimulation.AshRoadPavingHalfWidthMm * .001f + 5.5f;
                rim = Mathf.Min(rim, Mathf.Max(Mathf.Abs(x) - half, z - end));
            }
            else if (_villageRoad && z < 0f)
            {
                // In village space the court is rotated by 90 degrees. Keep
                // the 22 m courtyard lip and the next terrain cell below the
                // paved walk, then blend back into the original hills.
                const float end = OpenWorldPilotPilgrimWalk.CourtOriginZmm * .001f - 16f;
                const float half = 12f;
                rim = Mathf.Min(rim, Mathf.Max(Mathf.Abs(x) - half, end - z));
            }
            rim = Mathf.Min(rim, FjordDistance(x, z) - 8f);
            return -.37f + Mathf.SmoothStep(0, 1, Mathf.Clamp01(rim / 24f)) *
                (.35f + map.HeightMm(Mathf.RoundToInt(x * 1000), Mathf.RoundToInt(z * 1000)) * .001f);
        }

        private void BuildTerrain(ForgedWorldMap map, Vector2 centre, Material ground)
        {
            const int steps = 64, stride = steps + 1;
            var vertices = new Vector3[stride * stride];
            var indices = new List<int>(steps * steps * 6);
            float x0 = map.OriginXmm * .001f, z0 = map.OriginZmm * .001f;
            float stepX = map.WidthMm * .001f / steps, stepZ = map.DepthMm * .001f / steps;
            for (int z = 0; z <= steps; z++)
                for (int x = 0; x <= steps; x++)
                {
                    int i = z * stride + x;
                    float wx = x0 + x * stepX, wz = z0 + z * stepZ;
                    float height = Surface(map, centre, wx, wz);
                    // The first row of the regional mesh sits at 24 m, inside
                    // the authored floor. Seat just this hidden lip on the ash
                    // underlay so that it cannot bury the slate 2 cm below zero.
                    // The next row (28 m) and the entire open map keep Core height.
                    if ((_roadPaving || (_millPaving && wz < 0f)) &&
                        Mathf.Abs(wx) <= stepX + .001f && Mathf.Abs(Mathf.Abs(wz) - (centre.y - stepZ)) < .001f &&
                        BorderlandMaps.IsRegional(map.ContentHash))
                        height = Mathf.Min(height, -.10f);
                    vertices[i] = new Vector3(wx, height, wz);
                    // Share the source grid and winding. Keep the village's own
                    // surface behind the gate, including at the south palisade.
                    if (_approach && wz < PreviewEdge) continue;
                    if (x == steps || z == steps || (Mathf.Abs(wx + stepX / 2) < centre.x - 3 &&
                        Mathf.Abs(wz + stepZ / 2) < centre.y - 3) || FjordDistance(wx + stepX / 2, wz + stepZ / 2) < 0) continue;
                    indices.Add(i); indices.Add(i + stride); indices.Add(i + 1);
                    indices.Add(i + 1); indices.Add(i + stride); indices.Add(i + stride + 1);
                }
            var mesh = new Mesh { name = "WorldForge Außenrelief", vertices = vertices };
            mesh.SetTriangles(indices, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            if (_outer != null)
            {
                // Keep the southern apron of the actual grid. Partition whole cells
                // after computing the shared normals so the two pieces have no seam,
                // duplicate triangles or different shading. The distant hills and
                // pines must not cover the western nave when viewed from the court.
                var bank = new List<int>();
                var outer = new List<int>(indices.Count);
                for (int i = 0; i < indices.Count; i += 6)
                {
                    Vector3 corner = vertices[indices[i]];
                    float x = corner.x + stepX * .5f, z = corner.z + stepZ * .5f;
                    var part = Mathf.Abs(x) <= 12f && z < 0f &&
                        z >= OpenWorldPilotPilgrimWalk.CourtOriginZmm * .001f - 16f ? bank : outer;
                    for (int j = 0; j < 6; j++) part.Add(indices[i + j]);
                }
                var slopes = Object.Instantiate(mesh);
                slopes.SetTriangles(outer, 0);
                mesh.SetTriangles(bank, 0);
                SetTerrain(_outer.gameObject, slopes, ground);
            }
            SetTerrain(gameObject, mesh, ground);
        }

        private static void SetTerrain(GameObject owner, Mesh mesh, Material ground)
        {
            owner.AddComponent<WoodlandMeshOwner>().Mesh = mesh;
            owner.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = owner.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ground;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private bool PrepareTrees(out Matrix4x4 basis, out List<Matrix4x4>[] batches)
        {
            basis = Matrix4x4.identity;
            batches = new List<Matrix4x4>[4];
            var visual = BorderlandArt.LoadVisual("AshPine");
            if (visual == null) return false;
            LOD[] lods = visual.GetComponent<LODGroup>().GetLODs();
            var tree = lods[lods.Length - 1].renderers[0];
            _pine = tree.GetComponent<MeshFilter>().sharedMesh;
            _foliage = tree.sharedMaterial;
            for (int i = 0; i < 4; i++) batches[i] = new List<Matrix4x4>();
            // Model importer axes and scale are identical to the baked prefab.
            basis = visual.transform.parent.worldToLocalMatrix * tree.localToWorldMatrix;
            return true;
        }

        private void BuildGroves(ForgedWorldMap map, Vector2 centre)
        {
            if (!PrepareTrees(out var basis, out var batches)) return;
            int index = 0;
            foreach (var anchor in map.Obstacles)
            {
                float x = anchor.Xmm * .001f, z = anchor.Zmm * .001f;
                if (Mathf.Abs(x) < centre.x + 4 && Mathf.Abs(z) < centre.y + 4) continue;
                if (FjordDistance(x, z) < 5f) continue;
                // The authored ordinal controls scale and orientation, even on omitted trees.
                if (_approach && z < PreviewEdge) { index++; continue; }
                float height = Surface(map, centre, x, z);
                float size = .89f + (index % 11) * .049f;
                batches[(x >= 0 ? 1 : 0) + (z >= 0 ? 2 : 0)].Add(
                    Matrix4x4.TRS(new Vector3(x, height, z), Quaternion.Euler(0, index * 137.5f, 0), Vector3.one * size) * basis);
                index++;
            }
            PublishTrees(batches);
        }

        public static void BuildJourneyStands(Transform parent, JourneyRouteLayout route)
        {
            var root = new GameObject("Journey_AshPine_Stands");
            root.transform.SetParent(parent, false);
            var landscape = root.AddComponent<BorderlandLandscape>();
            if (!landscape.PrepareTrees(out var basis, out var batches)) return;

            // Existing clear cells and their shoulders stay entirely open, including on old maps.
            // A small coordinate jitter breaks up the grid without changing the route RNG stream.
            for (int z = 2; z < route.Size - 2; z += 3)
                for (int x = 2; x < route.Size - 2; x += 3)
                {
                    int sample = 1367*x + 4967*z + 337*x*z;
                    if (sample % 5 < 2 || route.IsFloor(x,z) || route.IsFloor(x-1,z) ||
                        route.IsFloor(x+1,z) || route.IsFloor(x,z-1) || route.IsFloor(x,z+1)) continue;
                    float cell = route.CellMm * .001f;
                    float wx = route.Centre(x)*.001f + ((sample % 37)/36f-.5f)*cell*.68f;
                    float wz = route.Centre(z)*.001f + (((sample/31) % 41)/40f-.5f)*cell*.68f;
                    float wy = route.HeightMm(Mathf.RoundToInt(wx*1000), Mathf.RoundToInt(wz*1000))*.001f;
                    float scale = .85f + (sample % 53)*.012f;
                    var stand = Matrix4x4.TRS(new Vector3(wx,wy,wz), Quaternion.Euler(0,sample%360,0), Vector3.one*scale);
                    batches[(wx >= 0 ? 1 : 0) + (wz >= 0 ? 2 : 0)].Add(stand*basis);
                }
            landscape.PublishTrees(batches);
        }

        private void PublishTrees(List<Matrix4x4>[] batches)
        {
            // Permanent MeshRenderers participate in every camera pass, including explicit URP renders.
            // Only the source pine remains readable on Android. The combined vertex buffers go to the GPU.
            for (int sector = 0; sector < batches.Length; sector++)
            {
                var stands = batches[sector];
                if (stands.Count == 0) continue;
                var instances = new CombineInstance[stands.Count];
                for (int i = 0; i < instances.Length; i++)
                    instances[i] = new CombineInstance { mesh = _pine, transform = transform.worldToLocalMatrix * stands[i] };
                var surface = new Mesh { name = "AshPine_Stand_" + sector };
                if ((long)_pine.vertexCount * instances.Length > 65535) surface.indexFormat = IndexFormat.UInt32;
                surface.CombineMeshes(instances, true, true);
                surface.RecalculateBounds();
                surface.UploadMeshData(!Application.isEditor);
                var stand = new GameObject(surface.name);
                stand.transform.SetParent(_outer != null ? _outer : transform, false);
                stand.AddComponent<WoodlandMeshOwner>().Mesh = surface;
                stand.AddComponent<MeshFilter>().sharedMesh = surface;
                var renderer = stand.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _foliage;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }
    }
}
