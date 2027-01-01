using System.Collections.Generic;
using AreArpg.Core;
using UnityEngine;
using Exterior = AreArpg.Core.OpenWorldPilotProjection;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        private Transform _gateBuildings, _gateVillage, _gateCourt, _gateTower, _gateChoir;
        private bool _gateOnRoad;
        private CourtBellVisual _gateBell;
        private BorderlandLandscape _villageBank;

        private static void RetireBuildingCopy(Transform copy, Transform fixedBuilding)
        {
            if (copy == null || fixedBuilding == null) return;
            copy.gameObject.SetActive(false);
            Destroy(copy.gameObject);
        }

        // The same physical prefab supplies the houses, earth, palisade and
        // skyline. Keep it out of the chapter cleanup list on every approach.
        private readonly System.Collections.Generic.List<GameObject> _villageLocalOnly =
            new System.Collections.Generic.List<GameObject>();
        private readonly System.Collections.Generic.List<GameObject> _villageSouthShrubs =
            new System.Collections.Generic.List<GameObject>();

        private void LoadGateVillage(GameObject village)
        {
            if (_gateBuildings != null) return;
            StartupDiagnostics.Mark(StartupStage.GateVillageStarted);
            _gateBuildings = new GameObject("Glockenhof und Aschengrenze").transform;
            _gateBuildings.SetParent(transform, true);
            if (village == null) return;
            var anchor = new GameObject(AschengrenzeArt.BackdropLabel).transform;
            anchor.SetParent(_gateBuildings, false);
            if (!PassiveArtVisuals.TryBindPrefab(anchor, village))
            {
                Destroy(anchor.gameObject);
                return;
            }
            _gateVillage = anchor;
            var art = anchor.GetChild(0);
            OpenVillageSouthGate(art.Find("VillagePalisadeRimPass1/SouthWall"));
            OpenVillageEastGate(art.Find("VillagePalisadeRimPass1/EastWall"));
            var floor = art.Find("Ground");
            if (floor != null) WorldSurfacePresentation.DressVillageSoil(floor.GetComponent<MeshRenderer>());
            FitVillageGround(floor);
            BindVillageFloor(art, floor);
            SetVillageBackdrop(art.Find("VillageRollingHorizonPass1"), art.Find("Abtei am Aschengrat"));
            MarketGoodsPresentation.Dress(art);

            // Preserve the previously visible strips on each approach. Only
            // remember originally active objects, never enable authoring debris.
            foreach (Transform part in art)
            {
                if (!part.gameObject.activeSelf) continue;
                switch (part.name)
                {
                    case "Ground":
                    case "VillagePalisadeRimPass1":
                    case "AschengrenzeDorfumbau":
                    case "VillageHeroPass1":
                    case "VillageRollingHorizonPass1":
                    case "Abtei am Aschengrat":
                        continue;
                    case "VillageForestBehindPalisadePass1":
                        foreach (Transform tree in part)
                            if (tree.gameObject.activeSelf && Mathf.Abs(tree.position.x) >= 14f)
                                _villageLocalOnly.Add(tree.gameObject);
                        continue;
                    case "bush" when part.position.z < 0f && Mathf.Abs(part.position.x) <= 16f:
                        _villageSouthShrubs.Add(part.gameObject);
                        continue;
                    default:
                        // These two props marked the edge of the old village. Both
                        // stand beyond the last Core lot. Keep them on the same soil
                        // north of the through road, with their existing visibility.
                        Vector3 at = part.localPosition;
                        if (part.name == "tree" && (at - new Vector3(30.86f, .36f, 2.92f)).sqrMagnitude < .0004f)
                            part.localPosition += Vector3.forward * 6.5f;
                        else if (part.name == "building" && (at - new Vector3(33.87f, 1.5f, -.68f)).sqrMagnitude < .0004f)
                            part.localPosition += new Vector3(5f, 0f, 7f);
                        _villageLocalOnly.Add(part.gameObject);
                        break;
                }
            }
            StartupDiagnostics.Mark(StartupStage.GateVillageReady);
        }

        private Transform _villageFloor, _villageFeather;

        // Collision is created as a sibling, so a disabled ancestor of the
        // source cannot hide it. Apply the same eligibility check to each
        // binding. Coverage at the selected LOD is a separate route check.
        private static bool TryGetRenderableFloorMesh(MeshFilter filter, out Mesh mesh)
        {
            mesh = filter.sharedMesh;
            if (mesh == null || !filter.gameObject.activeInHierarchy ||
                !filter.TryGetComponent(out MeshRenderer face) || !face.enabled || face.forceRenderingOff ||
                face.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) return false;
            int count = mesh.subMeshCount;
            var materials = face.sharedMaterials;
            if (count == 0 || materials.Length < count) return false;
            for (int i = 0; i < count; i++)
                if (materials[i] == null) return false;
            return true;
        }

        // Use the dressed street, not its bounding box. Its highest vertex can
        // be 15 cm above the ground at the foot of a player near the edge.
        // The colliders are siblings of the passive art in the fixed frame.
        private void BindVillageFloor(Transform art, Transform earth)
        {
            if (_villageFloor != null) return;
            _villageFloor = new GameObject("Aschengrenze ground").transform;
            _villageFloor.SetParent(_gateBuildings, false);
            AddSurface(earth);
            AddSurface(art.Find(VillagePath));
            var paving = art.Find("AschengrenzeDorfumbau/Pflaster und Ascheboden");
            if (paving != null)
            {
                AddSurface(paving.Find("Verlaufene Asche zwischen den Häusern"));
                AddSurface(paving.Find("Gepflasterter Markthof"));
            }
            _villageFeather = AddSurface(art.Find("VillageApproachPass1/EarthStoneFeather"));

            Transform AddSurface(Transform piece)
            {
                if (piece == null || !piece.TryGetComponent(out MeshFilter filter) ||
                    !TryGetRenderableFloorMesh(filter, out var mesh)) return null;
                var surface = new GameObject("Ground " + piece.name) { layer = 29 };
                var t = surface.transform;
                t.SetPositionAndRotation(piece.position, piece.rotation);
                t.localScale = piece.lossyScale;
                t.SetParent(_villageFloor, true);
                surface.AddComponent<MeshCollider>().sharedMesh = mesh;
                return t;
            }
        }

        private bool VillageFootHeight(float x, float z, out float y)
        {
            y = 0f;
            if (_villageFloor == null || !_villageFloor.gameObject.activeInHierarchy ||
                !Physics.Raycast(new Vector3(x, .5f, z), Vector3.down, out var hit, .6f,
                    1 << 29, QueryTriggerInteraction.Ignore) || hit.normal.y <= 0f ||
                hit.transform.parent != _villageFloor) return false;
            y = hit.point.y;
            return true;
        }

        private void SetVillageView(bool near, bool south)
        {
            if (_gateVillage == null) return;
            if (_villageFeather != null && _villageFeather.gameObject.activeSelf != near)
                _villageFeather.gameObject.SetActive(near);
            foreach (var part in _villageLocalOnly)
                if (part.activeSelf != near) part.SetActive(near);
            foreach (var part in _villageSouthShrubs)
                if (part.activeSelf != (near || south)) part.SetActive(near || south);
            ProjectVillageLots();
        }

        private void ShowGateBuildings(bool court, bool road)
        {
            _gateOnRoad = road;
            bool visible = court || road;
            if (_villageBank != null && _villageBank.gameObject.activeSelf != court)
                _villageBank.gameObject.SetActive(court);
            if (_gateCourt != null && _gateCourt.gameObject.activeSelf != court)
                _gateCourt.gameObject.SetActive(court);
            if (_gateBuildings != null && _gateBuildings.gameObject.activeSelf != visible)
                _gateBuildings.gameObject.SetActive(visible);
        }

        private void LoadGateBuildings()
        {
            if (_gateBuildings == null) LoadGateVillage(Resources.Load<GameObject>("ARE/Visuals/EntryVillageWorld"));
            if (_gateCourt != null) return;
            var court = Resources.Load<GameObject>("ARE/Visuals/EntryCourtWorld");
            if (court == null) return;
            var frame = new GameObject("Glockenhof").transform;
            _gateCourt = frame;
            frame.SetParent(_gateBuildings, false);
            frame.SetPositionAndRotation(CourtOrigin, Quaternion.Euler(0, 90, 0));
            StartupDiagnostics.Mark(StartupStage.CourtBendStarted);
            LoadCourtBend(frame, court.transform.Find("Glockenhof"));
            StartupDiagnostics.Mark(StartupStage.CourtBendReady);
            _gateTower = BorderPiece(frame, court, "Glockenhof/Glockenturm");
            _gateChoir = BorderPiece(frame, court, "Glockenhof/Chorkapelle");
            if (_gateTower != null)
            {
                _gateBell = CourtBellVisual.BindInCourt(_gateTower.GetChild(0), frame);
                // Bridge startup constructs the same passive tower before either district owns the view.
                // Its saved visual state must not depend on the court-only audio owner.
                if (_gateBell != null) _gateBell.Project(_game.Progression.Bell);
            }
        }

        private Bounds GateBuildingBounds(Bounds world)
        {
            // Camera obstruction and LOD queries still use the local chart.
            if (_gateOnRoad) return new Bounds(world.center - new Vector3(0f, RoadRise, RoadOffset), world.size);
            if (!_game.InCourt) return world;
            var delta = world.center - CourtOrigin;
            return new Bounds(new Vector3(-delta.z, delta.y, delta.x),
                new Vector3(world.size.z, world.size.y, world.size.x));
        }

        private const float RoadOffset = Exterior.StreetSpacingMm * .001f;
        private const float RoadRise = Exterior.RoadGroundMm * .001f;
        private const string VillagePath = "AschengrenzeDorfumbau/Pflaster und Ascheboden/Durchgehende Dorfstraße";

        // Neighbouring scenery is passive art, installed when the area is
        // constructed. No extra simulation, trigger, NPC or pickup is created.
        private Transform Approach(string name, Vector3 position, float angle = 0f)
        {
            var root = new GameObject(name).transform;
            root.SetPositionAndRotation(position, Quaternion.Euler(0, angle, 0));
            _chapterScenery.Add(root);
            return root;
        }

        // Retain the prefab's position, rotation and size in its own area.
        // Go through the ordinary passive-art validation and pipeline adapter.
        private static Transform BorderPiece(Transform parent, Transform piece)
        {
            if (piece == null || !piece.gameObject.activeSelf) return null;
            var holder = new GameObject(piece.name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = piece.position;
            holder.localRotation = piece.rotation;
            if (PassiveArtVisuals.TryBindPrefab(holder, piece.gameObject)) return holder;
            Destroy(holder.gameObject);
            return null;
        }

        private static Transform BorderPiece(Transform parent, GameObject prefab, string path) =>
            prefab == null ? null : BorderPiece(parent, prefab.transform.Find(path));

        // The original eleven panels formed a solid rim at x = 28 m. Fold
        // three outwards once, on the shared runtime copy. The valid bridge
        // anchors range from -2.6 to +2.6 m, plus the player radius on each side.
        private static void OpenVillageEastGate(Transform wall)
        {
            if (wall == null) return;
            var south = wall.Find("EastWallPanel_4");
            var middle = wall.Find("EastWallPanel_5");
            var north = wall.Find("EastWallPanel_6");
            if (south == null || middle == null || north == null) return;

            // The imported pivots are offset from the ends of the timbers.
            // Hinge around the actual ends to keep both flanks joined.
            const float width = 4.5f;
            const float opening = 70f;
            var left = new Vector3(28f, 0f, -1.5f * width);
            var right = new Vector3(28f, 0f, 1.5f * width);
            var turn = Quaternion.Euler(0f, opening, 0f);
            Fold(south, left, left, turn);
            Fold(north, right, right, Quaternion.Inverse(turn));
            var step = Vector3.forward * width;
            Fold(middle, left + step, left + turn * step, Quaternion.Euler(0f, 90f, 0f));

            static void Fold(Transform panel, Vector3 from, Vector3 to, Quaternion rotation)
            {
                panel.localPosition = to + rotation * (panel.localPosition - from);
                panel.localRotation = rotation * panel.localRotation;
            }
        }

        // Apply the same opening to the live village and its passive southern
        // strip. Swing the centre leaf out along the western side. Preserve
        // both flanks, the original scale and all authored prefab data.
        private static void OpenVillageSouthGate(Transform wall)
        {
            if (wall == null) return;
            var panel = wall.Find("SouthWallPanel_5");
            if (panel == null) return;
            panel.localPosition = new Vector3(-3.86f, panel.localPosition.y, -30.18f);
            panel.localRotation = Quaternion.Euler(0, 90, 0) * panel.localRotation;
        }

        private static Vector3 CourtOrigin => new Vector3(Exterior.CourtOriginXmm,
            Exterior.CourtOffsetYmm, Exterior.CourtOriginZmm) * .001f;

        // The abbey and the earth ring used to end the village map. Keep the
        // skyline together, clear of the street, mill and southern pilgrim path.
        // Work only on runtime copies. Lateral palisades keep their native scale.
        private static void SetVillageBackdrop(Transform ring, Transform abbey)
        {
            if (ring != null)
            {
                Vector3 size = ring.localScale;
                // The inner lip of Osthang spans [-32, 76.16] on the village X axis.
                // Keep both ends beyond the walkable court and the Wildwood bridge.
                const float west = (Exterior.CourtOriginXmm + CourtLayout.MinZmm) * .001f - 10f;
                const float east = OpenWorldPilotTransitState.EndXmm * .001f + 10f;
                const float stretch = (east - west) / (32f + 76.16f);
                size.x *= stretch;
                ring.localPosition += Vector3.right * (west + 32f * stretch);
                size.z *= (RoadOffset * 2f + 34f) / 32f;
                ring.localScale = size;
            }
            if (abbey == null) return;
            foreach (Transform piece in abbey)
                if (piece.name == "Schiefergrat" || piece.localPosition.z > 45f)
                    piece.localPosition += Vector3.forward * (2f * RoadOffset);
        }

        // Preserve the village's original UVs while cutting the sheet at the
        // court abutment. The quad is rotated: its local Y axis is village Z.
        private static void FitVillageGround(Transform plane)
        {
            if (plane == null || !plane.TryGetComponent(out MeshRenderer floor)) return;
            Vector3 size = plane.localScale;
            const float edge = OpenWorldPilotPilgrimWalk.CourtEdgeZmm * .001f;
            float length = size.y, start = length * .5f + edge;
            if (start <= 0f || start >= length) return;
            plane.localPosition += plane.localRotation * Vector3.up * (.5f * start);
            size.y -= start;
            plane.localScale = size;
            var bindings = new MaterialPropertyBlock();
            floor.GetPropertyBlock(bindings);
            var st = bindings.GetVector("_VillageEarth_ST");
            st.w += st.y * (start / length);
            st.y *= size.y / length;
            bindings.SetVector("_VillageEarth_ST", st);
            floor.SetPropertyBlock(bindings);
        }

        // Static village scenery only. Capture the native boxes once, before
        // applying the exterior origin, for the live village and its two views.
        // Leave authored shadow-only renderers and existing LOD controllers alone.
        private struct VillageDetail
        {
            public MeshRenderer Renderer;
            public Bounds NativeBounds;
            public UnityEngine.Rendering.ShadowCastingMode Casting;
            public int LastBand, Levels;
            public bool FixedBuilding, DistantHouse, OpenArch;
        }

        private readonly System.Collections.Generic.List<VillageDetail> _villageDetails =
            new System.Collections.Generic.List<VillageDetail>();
        private readonly System.Collections.Generic.List<MeshRenderer> _villageRenderers =
            new System.Collections.Generic.List<MeshRenderer>();
        private Vector3 _villageDetailCentre;
        private bool _villageDetailReady;

        private void ResetVillageDetails()
        {
            foreach (var item in _villageDetails)
            {
                if (!item.FixedBuilding || item.Renderer == null) continue;
                if (item.Levels > 1) item.Renderer.forceMeshLod = -1;
                item.Renderer.shadowCastingMode = item.Casting;
            }
            _villageDetails.Clear();
            _villageDetailReady = false;
        }

        private void RegisterVillageDetails(Transform town, bool fixedBuilding = false)
        {
            if (town == null) return;
            town.GetComponentsInChildren(true, _villageRenderers);
            foreach (var renderer in _villageRenderers)
            {
                if (renderer.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly ||
                    renderer.forceMeshLod >= 0 || !renderer.TryGetComponent(out MeshFilter filter) ||
                    filter.sharedMesh == null) continue;
                int levels = filter.sharedMesh.lodCount;
                string model = levels == 6 ? filter.sharedMesh.name : null;
                if (levels < 2 && renderer.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off) continue;
                _villageDetails.Add(new VillageDetail
                {
                    Renderer = renderer, FixedBuilding = fixedBuilding, Casting = renderer.shadowCastingMode,
                    NativeBounds = fixedBuilding ? GateBuildingBounds(renderer.bounds) : renderer.bounds,
                    Levels = levels, LastBand = -1,
                    DistantHouse = model == "SM_HouseBuilding_001_a_LOD0" ||
                        model == "SM_HouseBuilding_002_a_LOD0",
                    OpenArch = model == "SM_FCK_Lrg_Wall_Archway_6m"
                });
            }
            _villageRenderers.Clear();
        }

        // Distance to the closest wall rather than the centre of a wide
        // building. The near view always uses the original mesh and shadows.
        private void UpdateVillageDetail(Vector3 centre)
        {
            if (_villageDetails.Count == 0) return;
            if (_villageDetailReady && (_villageDetailCentre - centre).sqrMagnitude < .25f) return;
            _villageDetailReady = true;
            _villageDetailCentre = centre;
            for (int i = 0; i < _villageDetails.Count; i++)
            {
                var item = _villageDetails[i];
                float d = item.NativeBounds.SqrDistance(centre);
                int band = d <= 4f * 4f ? 0 : d <= 8f * 8f ? 1 : d <= 14f * 14f ? 2 :
                    d <= 20f * 20f ? 3 : d <= 36f * 36f ? 4 : 5;
                if (band == item.LastBand || item.Renderer == null) continue;
                if (item.Levels > 1)
                {
                    // The six-level village meshes still submit both colour and
                    // shadow passes on approach. Keep the two closest bands intact.
                    int level = band >= 2 && item.Levels == 6 ? band + 1 : band;
                    // Levels 4 and 5 fill the stone arch with triangles. Keep
                    // the opening and recover the cost on the two distant houses.
                    if (item.OpenArch) level = Mathf.Min(level, 3);
                    if (item.DistantHouse && band >= 2) level++;
                    item.Renderer.forceMeshLod = (short)Mathf.Min(level, item.Levels - 1);
                }
                if (item.Casting != UnityEngine.Rendering.ShadowCastingMode.Off)
                    item.Renderer.shadowCastingMode = band < 4 ? item.Casting : UnityEngine.Rendering.ShadowCastingMode.Off;
                item.LastBand = band;
                _villageDetails[i] = item;
            }
        }

        private void PlacePilgrimVillage()
        {
            if (_gateVillage == null) return;
            // Window lights are projections of completed houses. They have
            // a shorter lifetime than the buildings they light.
            var south = Approach("Village southern approach", Quaternion.Euler(0, -90, 0) * -CourtOrigin, -90);
            BuildWarmVillageWindows(south);
        }

        private static class CourtVerge
        {
            // Original court axes, also used by the replica seen from the village.
            // Move only the measured decorations. Core heights, blockers, quest
            // positions and the imported objects themselves remain unchanged.
            internal static Vector3 Position(string name, Vector3 p, out float scale)
            {
                scale = 1f;
                bool At(float x, float z) => Mathf.Abs(p.x - x) < .002f && Mathf.Abs(p.z - z) < .002f;
                switch (name)
                {
                    case "Glutkorb" when At(-4.7f, 10f) || At(-4.7f, 23f):
                    case "Votivkerzen" when At(-5.18f, 10.27f):
                        return p + Vector3.left * .55f;
                    case "Dornbusch_02" when At(-5.316f, 20.821f):
                        return new Vector3(-6.25f, p.y, p.z);
                    case "Aschewehe_03" when At(-3.904f, 8.284f):
                        return new Vector3(-7f, p.y, p.z);
                    case "Grasbueschel_01" when At(-4.645f, 29.156f):
                    case "Kryptenfarn_03" when At(-4.655f, 30.087f):
                    case "Grasbueschel_05" when At(-4.348f, 30.805f):
                        long x = Mathf.RoundToInt(p.x * 1000f), z = Mathf.RoundToInt(p.z * 1000f);
                        float slope = (CourtLayout.HeightMm(x - 1000, z) - CourtLayout.HeightMm(x, z)) * .001f;
                        return p + new Vector3(-1f, slope, 0);
                    // The grid also samples prop tops. Seat the three stones on
                    // the measured lawn mesh, outside the walkable cell centres.
                    case "Schiefergrat" when At(-6.99f, 59.56f):
                        scale = .8f;
                        return new Vector3(-5.25f, 1.154f, 65.5f);
                    case "Schieferfindling" when At(-6.38f, 56.82f):
                        scale = .8f;
                        return new Vector3(-5.25f, 1.196f, 54.4f);
                    case "Schieferfindling" when At(-3.63f, 54.97f):
                        scale = .8f;
                        return new Vector3(-4.15f, 1.176f, 54.4f);
                    case "Witwengras":
                    case "Rispengras":
                        if (p.z > 60f && p.z < 60.25f && p.x > -2.5f && p.x < -2f)
                            return p + new Vector3(-6.15f, -.01f, .95f);
                        if (p.z > 55.4f && p.z < 56.4f && p.x > -4.25f && p.x < -1.4f)
                            return p + new Vector3(-3.1f, p.x < -4f ? -.05f : -.02f, -1.25f);
                        if (p.z > 52.7f && p.z < 54.5f && p.x > -3.55f && p.x < -2f &&
                            (p.x > -3.2f || p.z > 53.9f))
                            return p + new Vector3(-2.25f, -.02f, 0);
                        break;
                }
                return p;
            }
        }

        private static void FitCourtVerge(Transform item)
        {
            if (item == null) return;
            var at = CourtVerge.Position(item.name, item.localPosition, out float scale);
            if (at != item.localPosition) item.localPosition = at;
            if (scale != 1f) item.localScale *= scale;
        }

        private static void FitProcessionVerge(Transform art)
        {
            void Seat(Transform group)
            {
                if (group != null)
                    foreach (Transform piece in group) FitCourtVerge(piece);
            }

            Seat(art.Find("Prozessionslichter"));
            Seat(art.Find("Aschewehen"));
            Seat(art.Find("Einzelpflanzen"));
            // Keep a runtime light aligned with its basket.
            if (art.parent != null) Seat(art.parent.Find("Aschenwacht_Feuerlicht"));
        }

        private void PlacePilgrimCourt()
        {
            var court = Resources.Load<GameObject>("ARE/Visuals/EntryCourtWorld");
            var lawn = court == null ? null : court.transform.Find("Glockenhof");
            if (lawn == null) return;
            var yard = Approach("Bell courtyard verge", CourtOrigin, 90);
            AddCourtAshPlain(yard);
            AddCourtFireLight(yard, BellCourtFire);
            if (_game.Progression.SerachPerson.CanSpeak) CreateSerachVisual(yard);
            BuildCourtChapel(yard, controlsDoor: false);
            // Keep the entire walkable lip with its tower, chapel and paving.
            // Distant procession, graves and off-route foliage stay unloaded.
            foreach (Transform piece in lawn)
            {
                if (OnFixedBend(piece)) continue;
                if ((piece.name == "Glockenturm" && _gateTower != null) ||
                    (piece.name == "Chorkapelle" && _gateChoir != null)) continue;
                if (piece.name == "Dochtpilger") continue; // replaced by the saved court resident
                var p = piece.position;
                if (p.z < 47f || p.z > 68f || p.x < -11f || p.x > 10f) continue;
                if ((piece.name == "Witwengras" || piece.name == "Rispengras") &&
                    (p.z > 61f || p.z < 51f || Mathf.Abs(p.x) > 5f)) continue;
                var item = BorderPiece(yard, piece);
                FitCourtVerge(item);
                if (piece.name == "Glockenturm" && item != null && item.childCount != 0)
                {
                    var bell = CourtBellVisual.BindInCourt(item.GetChild(0), yard);
                    if (bell != null) bell.Project(_game.Progression.Bell);
                }
            }
        }

        private Transform _pilgrimPaving;

        // Both approaches use village/world coordinates for this stretch. Keeping
        // the slabs outside the chapter projection also preserves their renderers
        // when the active court or village state changes at the end of the walk.
        private void SetPilgrimPavingVisible(bool visible)
        {
            if (_pilgrimPaving != null)
            {
                if (_pilgrimPaving.gameObject.activeSelf != visible)
                    _pilgrimPaving.gameObject.SetActive(visible);
                return;
            }
            if (!visible) return;
            _pilgrimPaving = new GameObject("Pilgerweg").transform;
            _pilgrimPaving.SetParent(transform, true);
            var slate = Resources.Load<Material>("ARE/Borderland/RoughSlate");
            const int pieces = 9;
            const long start = OpenWorldPilotPilgrimWalk.VillageEdgeZmm;
            const long end = OpenWorldPilotPilgrimWalk.CourtEdgeZmm;
            for (int i = 0; i < pieces; i++)
            {
                long a = start + (end - start) * i / pieces;
                long b = start + (end - start) * (i + 1) / pieces;
                float z = (a + b) * .0005f;
                float rise = OpenWorldPilotPilgrimWalk.FloorYmm(0, (a + b) / 2) * .001f;
                // The imported slate has a rough top. Fitting it to the full
                // embankment height puts the actual triangles far below its AABB.
                // Keep the 1.6 m foundation, with a thin surface at the Core height.
                const float skin = .03f, foundation = 1.6f - skin * .5f;
                float length = (a - b) * .001f;
                var colour = new Color(.36f, .33f, .32f);
                var stone = Shape(PrimitiveType.Cube, "Pilgerweg_Schiefer", new Vector3(0, rise, z),
                    // Keep the bevel over the adjoining stone and the two landings.
                    // Extend only the visual slate by 10 mm on either end.
                    new Vector3(3.2f, skin, length + .02f), colour);
                stone.SetParent(_pilgrimPaving, true);
                FitHungerArt(stone, "AshStoneFloor");
                var baseStone = Shape(PrimitiveType.Cube, "Pilgerweg_Unterbau",
                    new Vector3(0, rise - (foundation + skin) * .5f, z),
                    new Vector3(3.2f, foundation, length), colour);
                baseStone.SetParent(stone, true);
                // Reuse the foundation box for exterior ground queries. Only
                // the visual surface varies within a slab. The Core owns movement.
                baseStone.gameObject.layer = 29;
                var ground = baseStone.GetComponent<BoxCollider>();
                float halfSkin = skin * .5f / foundation;
                ground.size = new Vector3(1f, 1f + halfSkin, 1f);
                ground.center = Vector3.up * (halfSkin * .5f);
                ground.enabled = true;
                ProjectRoadStone(stone, slate);
            }
        }

        private Transform _courtFloor, _gateBend;

        // Five walking surfaces at the junction. The village and court both
        // draw them, so bind each once in the fixed exterior frame. Collision
        // uses the exact same triangles outside the passive, imported objects.
        private void LoadCourtBend(Transform frame, Transform lawn)
        {
            if (lawn == null) return;
            _gateBend = new GameObject("Glockenhof path").transform;
            _gateBend.SetParent(frame, false);
            foreach (Transform piece in lawn)
            {
                if (piece.name != "Gelaende_Glockenhof" &&
                    !piece.name.StartsWith("Pilgerweg_", System.StringComparison.Ordinal)) continue;
                var part = BorderPiece(_gateBend, piece);
                if (part == null) continue;
                // The terrain bevel projects past the court edge and covers
                // the end of the slate. Seat it 6 cm back into the court
                // before binding collision to the same rendered triangles.
                if (piece.name == "Gelaende_Glockenhof")
                    part.position += Vector3.back * .06f;
                foreach (var filter in part.GetComponentsInChildren<MeshFilter>())
                {
                    if (!TryGetRenderableFloorMesh(filter, out var mesh)) continue;
                    var surface = new GameObject("Ground " + piece.name) { layer = 29 };
                    var t = surface.transform;
                    t.SetPositionAndRotation(filter.transform.position, filter.transform.rotation);
                    t.localScale = filter.transform.lossyScale;
                    t.SetParent(_gateBend, true);
                    surface.AddComponent<MeshCollider>().sharedMesh = mesh;
                }
            }
        }

        private bool OnFixedBend(Transform piece) =>
            _gateBend != null && (piece.name == "Gelaende_Glockenhof" ||
                piece.name.StartsWith("Pilgerweg_", System.StringComparison.Ordinal)) && _gateBend.Find(piece.name) != null;

        private float CourtFootOffset(Vector3 world)
        {
            const float contact = .2f;
            if (!Physics.Raycast(world + Vector3.up * contact, Vector3.down, out var hit, 2f * contact,
                1 << 29, QueryTriggerInteraction.Ignore) || hit.normal.y <= 0f) return 0f;
            var owner = hit.transform.parent;
            return owner != null && (owner == _courtFloor || owner == _gateBend) ? hit.point.y - world.y : 0f;
        }

        // Keep the 2-D walk grid authoritative. Only the displayed feet
        // follow an actual nearby triangle on the seated, fixed court meshes.
        private float HeroFloor(float x, float z)
        {
            if (_game.IsVillage && VillageFootHeight(x, z, out float villageY)) return villageY;
            float baseY = GroundHeight(x, z) + WalkSurfaceHeight(x, z);
            if (!_game.InCourt || _courtFloor == null || !_courtFloor.gameObject.activeInHierarchy) return baseY;
            return baseY + CourtFootOffset(_courtFloor.TransformPoint(new Vector3(x, baseY, z)));
        }

        // Only the rendered procession, stair and courtyard meshes. Use the
        // seated transforms, not the prefab defaults. Keep the physics surface
        // fixed in the exterior instead of moving it twice every frame with
        // the local presentation. Movement still belongs to the Core grid.
        private void BindCourtFloor(Transform art)
        {
            if (_courtFloor != null || art == null || _gateBuildings == null) return;
            _courtFloor = new GameObject("Glockenhof ground").transform;
            _courtFloor.SetParent(_gateBuildings, false);
            _courtFloor.SetPositionAndRotation(CourtOrigin, Quaternion.Euler(0, 90, 0));
            AddSurface("Boden", "Hofboden_");
            AddSurface("Treppenabstieg", "Flachstufe");
            AddSurface("Prozessionsweg", "Gehwegplatte_");
            AddSurface("Anschluss", "Anschluss_Glockenhof");

            void AddSurface(string groupName, string prefix)
            {
                var group = art.Find(groupName);
                if (group == null) return;
                foreach (var filter in group.GetComponentsInChildren<MeshFilter>())
                {
                    if (!filter.name.StartsWith(prefix, System.StringComparison.Ordinal) ||
                        !TryGetRenderableFloorMesh(filter, out var mesh)) continue;
                    var piece = filter.transform;
                    var surface = new GameObject("Ground " + piece.name) { layer = 29 };
                    var t = surface.transform;
                    t.SetParent(_courtFloor, false);
                    t.SetLocalPositionAndRotation(piece.position, piece.rotation);
                    t.localScale = piece.lossyScale;
                    surface.AddComponent<MeshCollider>().sharedMesh = mesh;
                }
            }
        }

        private void BuildExteriorApproaches()
        {
            // The outgoing area's scenery owns these roots and retires them before this rebuild.
            _approachFlora = null;
            _approachHunter = _approachWitness = null;
            _approachHunterRig = null;
            bool exterior = OpenWorldPilotRuntimeEnabled && _entryProfile && _game.Progression.EntryAct != 0;
            var pose = exterior ? Exterior.Capture(_game) : default;
            bool atGate = pose.HasWorldPose &&
                (pose.Location == Exterior.Space.BellCourt || pose.Location == Exterior.Space.Village);
            bool showGateBuildings = atGate || (pose.HasWorldPose && pose.Location == Exterior.Space.BridgeTransit);
            SetPilgrimPavingVisible(atGate);
            if (showGateBuildings)
            {
                LoadGateBuildings();
                if (_villageBank == null) _villageBank = BorderlandLandscape.VillageBank(_gateBuildings);
            }
            if (_villageBank != null)
            {
                // The court uses rotated local coordinates. Leave the bank in the
                // village world frame, independent of the departing chapter roots.
                if (_villageBank.transform.parent != _gateBuildings)
                    _villageBank.transform.SetParent(_gateBuildings, true);
                _villageBank.ShowOuter(pose.Location != Exterior.Space.BellCourt);
            }
            bool road = pose.HasWorldPose && pose.Location == Exterior.Space.AshRoad;
            ShowGateBuildings(showGateBuildings, road);
            if (showGateBuildings || road)
            {
                SetVillageView(pose.Location == Exterior.Space.Village || pose.Location == Exterior.Space.BridgeTransit,
                    pose.Location == Exterior.Space.BellCourt);
                RegisterVillageDetails(_gateVillage, fixedBuilding: true);
                if (atGate && _gateBell != null) _gateBell.Project(_game.Progression.Bell);
            }
            if (_gateBend != null) _gateBend.gameObject.SetActive(atGate);
            if (_courtFloor != null) _courtFloor.gameObject.SetActive(atGate && pose.Location == Exterior.Space.BellCourt);
            if (!exterior) return;
            switch (pose.Location)
            {
                case Exterior.Space.BellCourt:
                {
                    foreach (var part in _chapterScenery)
                    {
                        var court = part == null ? null : part.Find("Art_EntryCourtWorld/Glockenhof");
                        if (court == null) continue;
                        FitProcessionVerge(court.parent);
                        foreach (Transform piece in court) FitCourtVerge(piece);
                        BindCourtFloor(court.parent);
                        foreach (Transform piece in court)
                            if (OnFixedBend(piece)) RetireBuildingCopy(piece, _gateBend);
                        RetireBuildingCopy(court.Find("Glockenturm"), _gateTower);
                        RetireBuildingCopy(court.Find("Chorkapelle"), _gateChoir);
                        break;
                    }
                    PlacePilgrimVillage();
                    break;
                }
                case Exterior.Space.BridgeTransit:
                case Exterior.Space.Village:
                {
                    if (_gateVillage != null) CollectWalkSurfaces(_gateVillage);
                    if (pose.Location == Exterior.Space.BridgeTransit) break;
                    PlacePilgrimCourt();
                    var slate = Resources.Load<Material>("ARE/Borderland/RoughSlate");
                    BuildRoadTiles(27f - RoadOffset, 34f, RoadOffset, RoadRise, slate);
                    var centre = new Vector3(0, RoadRise, RoadOffset);
                    PlaceStreetGround(false, centre);
                    PlaceStreetMarker(centre);
                    PlaceStreetVerge(false, centre);
                    PlaceStreetLantern(3, centre);
                    PlaceStreetLantern(4, centre + new Vector3(0, 0, RoadOffset));
                    PlaceRoadPlan(centre);
                    PlaceRoadPeople(centre);
                    break;
                }
                case Exterior.Space.AshRoad:
                    AddVerge(true, RoadOffset, 0f);
                    PlaceStreetLantern(4, new Vector3(0, 0, RoadOffset));
                    break;
                case Exterior.Space.OldMill:
                    AddVerge(false, -RoadOffset, 0f);
                    break;
            }
        }

        // Build in the road's own coordinates before moving the complete
        // passive layer. The active area alone owns the build tools and NPCs.
        private void PlaceRoadPlan(Vector3 centre)
        {
            const string area = "aschestrasse";
            var map = _journeyMaps?.Borderland?.Road ?? RoadsideVisualRecipe.LoadMap(area);
            var layout = BuildLayer.Load(area);
            if (map == null) return;
            var root = Approach("Road plan approach", Vector3.zero);
            BorderlandLandscape.Build(root, RegionNetwork.Aschenstrasse, map, roadApproach: true);
            OutdoorBackdrop.BuildRoadApproach(root);
            if (layout == null) { root.position = centre; return; }
            float Floor(float x, float z) => BorderlandMaps.HeightMm(map, (long)(x * 1000), (long)(z * 1000)) / 1000f;
            BuildLayer.Build(layout, Floor, root);
            var state = _game.Progression.Regions.IsCleared(RegionNetwork.Aschenstrasse) ? SiteAppearance.Secured :
                _game.Progression.Road.Bear.IsDead ? SiteAppearance.Ruined : SiteAppearance.Contested;
            bool reduced = _atmosphere != null && _atmosphere.ReducedEffects;
            DressRoadside(area, layout, map, state, reduced,
                (key, x, z, yaw, scale) => AddRegionalPiece(root, key, x, z, yaw, scale, Floor));
            AdjustEmbers(root, reduced);
            root.position = centre;
        }

        private void AddVerge(bool mill, float z, float rise)
        {
            var root = Approach(mill ? "Mill approach" : "Road approach", Vector3.zero);
            _approachFlora = root.gameObject.AddComponent<RefugeScenery>();
            _approachFlora.PlaceVerge(mill, z, rise);
            _approachFlora.AddAshFlora(mill, RoadOffset, z, rise);
            _approachFlora.SetReducedEffects(_atmosphere != null && _atmosphere.ReducedEffects);
        }

        // The north gate is physically beyond the village travel trigger.
        // On the road it is still ~4m ahead of an arriving player. Its actual
        // stonework, paving and wooden doors must also count as camera obstacles.
        private float PlaceVillageBorder()
        {
            var prefab = Resources.Load<GameObject>("ARE/Visuals/EntryVillageWorld");
            if (prefab == null) return -34f;
            LoadGateVillage(prefab);
            ShowGateBuildings(false, true);
            var street = _gateVillage == null ? null : _gateVillage.Find("Art_EntryVillageWorld/" + VillagePath);
            var surface = street == null ? null : street.GetComponentInChildren<MeshRenderer>();
            return surface == null ? -34f : surface.bounds.max.z - RoadOffset;
        }

        // These slabs belong to the physical street, not to either chapter.
        // Keep them in the world even while the actor chart uses native axes.
        // Matching both ends distinguishes a clipped verge from a whole slab.
        private readonly List<(float start, float end, Transform slab)> _roadSlabs =
            new List<(float, float, Transform)>();
        private Transform _streetGrid, _streetBed;
        private bool UsesStreetGrid => OpenWorldPilotRuntimeEnabled && _entryProfile &&
            _game.Progression.EntryAct >= 2 && _game.Progression.EntryAct <= 4;

        private Transform StreetGrid()
        {
            if (_streetGrid != null) return _streetGrid;
            _streetGrid = new GameObject("Ash road stone grid").transform;
            _streetGrid.SetParent(transform, true);
            return _streetGrid;
        }

        // Use the same fitted triangles as the visible surface. The fitting
        // host is often disabled. Its full box would hide dips in the stone.
        private static void BindStreetFloor(Transform part)
        {
            foreach (var filter in part.GetComponentsInChildren<MeshFilter>())
            {
                if (!TryGetRenderableFloorMesh(filter, out var mesh)) continue;
                var surface = new GameObject("Ground " + part.name) { layer = 29 };
                surface.transform.SetParent(filter.transform, false);
                surface.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
        }

        // One visible ash bed supports the bevels and the unpaved shoulders
        // in world coordinates. It never follows the changing actor chart.
        private void PlaceStreetBed(bool mill)
        {
            string label = mill ? "OldMill_Ground" : "AshRoad_Ground";
            if (_streetBed != null)
            {
                _streetBed.name = label;
                _chapterScenery.Add(_streetBed);
                return;
            }
            const float first = 27f, last = 2f * RoadOffset + 28.5f;
            _streetBed = ChapterShape(PrimitiveType.Cube, label,
                new Vector3(0f, RoadRise - .035f - .3f, (first + last) * .5f),
                new Vector3(57f, .6f, last - first), new Color(.42f, .42f, .43f));
            _streetBed.SetParent(StreetGrid(), true);
            BindStreetFloor(_streetBed);
        }

        private bool IsStreetSlab(Transform part) =>
            _streetGrid != null && part != null && part.parent == _streetGrid;

        private bool TakeStreetSlab(float start, float end)
        {
            foreach (var entry in _roadSlabs)
            {
                if (entry.start != start || entry.end != end || entry.slab == null) continue;
                _chapterScenery.Add(entry.slab);
                return true;
            }
            return false;
        }

        private void FinishStreetGrid()
        {
            // Only the intersection survives. The active list is also used by
            // camera, interior and shutdown code, so it must contain each live slab.
            for (int i = _roadSlabs.Count - 1; i >= 0; i--)
            {
                Transform slab = _roadSlabs[i].slab;
                if (slab != null)
                {
                    if (_chapterScenery.Contains(slab)) continue;
                    slab.gameObject.SetActive(false);
                    Destroy(slab.gameObject);
                }
                _roadSlabs.RemoveAt(i);
            }
            if (_streetGrid == null || _roadSlabs.Count != 0) return;
            _streetGrid.gameObject.SetActive(false);
            Destroy(_streetGrid.gameObject);
            _streetGrid = _streetBed = null;
        }

        // A single 4 m stone grid is shared by the road, mill and village.
        // Clip the first and last stones to the actual edge of the joined art.
        private void BuildRoadTiles(float start, float end, float offset, float y, Material slate)
        {
            const float length = 4f;
            bool shared = UsesStreetGrid;
            // Keep the full imported relief above the ash. In a thick slab
            // individual triangles were as low as 25 mm in the world frame.
            float thickness = shared ? .03f : .12f;
            for (float edge = Mathf.Floor((start + 2f) / length) * length - 2f; edge < end; edge += length)
            {
                float a = Mathf.Max(edge, start), b = Mathf.Min(edge + length, end);
                if (b - a < .001f) continue;
                if (shared && TakeStreetSlab(a, b)) continue;
                var centre = new Vector3(0, shared ? RoadRise - thickness * .5f : y - .08f,
                    (a + b) * .5f + (shared ? RoadOffset : offset));
                Transform slab = ChapterShape(PrimitiveType.Cube, "AshRoad_Paving", centre,
                    new Vector3(ArenaSimulation.AshRoadPavingHalfWidthMm * .002f, thickness, b - a),
                    new Color(.4f, .38f, .34f), "AshStoneFloor");
                ProjectRoadStone(slab, slate);
                if (!shared) continue;
                slab.SetParent(StreetGrid(), true);
                BindStreetFloor(slab);
                _roadSlabs.Add((a, b, slab));
            }
        }
    }
}
