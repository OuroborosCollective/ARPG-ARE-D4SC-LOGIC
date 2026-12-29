using AreArpg.Core;
using UnityEngine;
using Exterior = AreArpg.Core.OpenWorldPilotProjection;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        private Transform _gateBuildings, _gateTown, _gateTower, _gateChoir;
        private CourtBellVisual _gateBell;

        private static void RetireBuildingCopy(Transform copy, Transform fixedBuilding)
        {
            if (copy == null || fixedBuilding == null) return;
            copy.gameObject.SetActive(false);
            Destroy(copy.gameObject);
        }

        // Keep authored buildings in the common exterior scene independently of
        // district actors. The court's native axes have one fixed quarter turn.
        private void LoadGateBuildings()
        {
            if (_gateBuildings != null) return;
            _gateBuildings = new GameObject("Glockenhof und Aschengrenze").transform;
            _gateBuildings.SetParent(transform, true);
            var village = Resources.Load<GameObject>("ARE/Visuals/EntryVillageWorld");
            _gateTown = BorderPiece(_gateBuildings, village, "AschengrenzeDorfumbau");
            if (_gateTown != null) MarketGoodsPresentation.Dress(_gateTown);
            var court = Resources.Load<GameObject>("ARE/Visuals/EntryCourtWorld");
            if (court == null) return;
            var frame = new GameObject("Glockenhof").transform;
            frame.SetParent(_gateBuildings, false);
            frame.SetPositionAndRotation(CourtOrigin, Quaternion.Euler(0, 90, 0));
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
            public bool FixedBuilding;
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
                if (levels < 2 && renderer.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off) continue;
                _villageDetails.Add(new VillageDetail
                {
                    Renderer = renderer, FixedBuilding = fixedBuilding, Casting = renderer.shadowCastingMode,
                    NativeBounds = fixedBuilding ? GateBuildingBounds(renderer.bounds) : renderer.bounds,
                    Levels = levels, LastBand = -1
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
                    item.Renderer.forceMeshLod = (short)Mathf.Min(level, item.Levels - 1);
                }
                if (item.Casting != UnityEngine.Rendering.ShadowCastingMode.Off)
                    item.Renderer.shadowCastingMode = band < 4 ? item.Casting : UnityEngine.Rendering.ShadowCastingMode.Off;
                item.LastBand = band;
                _villageDetails[i] = item;
            }
        }

        // Install the same static village on either approach, without actors or
        // interactions. The market, roofs and whole street share the original
        // transforms. Truncating the road had rescaled all its paving, too.
        private Transform PlaceVillageArt(Transform frame, GameObject prefab, bool fixedTown = false)
        {
            var town = fixedTown && _gateTown != null ? _gateTown : BorderPiece(frame, prefab, "AschengrenzeDorfumbau");
            var wall = BorderPiece(frame, prefab, "VillagePalisadeRimPass1");
            if (wall != null) OpenVillageSouthGate(wall.Find("Art_VillagePalisadeRimPass1/SouthWall"));
            BorderPiece(frame, prefab, "VillageHeroPass1");
            var ring = BorderPiece(frame, prefab, "VillageRollingHorizonPass1");
            var abbey = BorderPiece(frame, prefab, "Abtei am Aschengrat");
            SetVillageBackdrop(ring == null ? null : ring.GetChild(0), abbey == null ? null : abbey.GetChild(0));

            var forest = prefab.transform.Find("VillageForestBehindPalisadePass1");
            if (forest != null)
                foreach (Transform piece in forest)
                    if (Mathf.Abs(piece.position.x) < 14f) BorderPiece(frame, piece);

            var soil = BorderPiece(frame, prefab, "Ground");
            if (soil != null)
            {
                var plane = soil.GetChild(0);
                WorldSurfacePresentation.DressVillageSoil(plane.GetComponent<MeshRenderer>());
                FitVillageGround(plane);
            }
            RegisterVillageDetails(frame);
            return town == null ? null : town.Find("Art_" + VillagePath);
        }

        private void PlacePilgrimVillage()
        {
            var village = Resources.Load<GameObject>("ARE/Visuals/EntryVillageWorld");
            if (village == null) return;
            var south = Approach("Village southern approach", Quaternion.Euler(0, -90, 0) * -CourtOrigin, -90);
            // The southern half of the lane is in view before the handoff.
            // Copy its authored clusters before registering the village LODs.
            foreach (Transform piece in village.transform)
                if (piece.name == "bush" && piece.position.z < 0f && Mathf.Abs(piece.position.x) <= 16f)
                    BorderPiece(south, piece);
            PlaceVillageArt(south, village, fixedTown: true);
            BuildWarmVillageWindows(south);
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
                if ((piece.name == "Glockenturm" && _gateTower != null) ||
                    (piece.name == "Chorkapelle" && _gateChoir != null)) continue;
                if (piece.name == "Dochtpilger") continue; // replaced by the saved court resident
                var p = piece.position;
                if (p.z < 47f || p.z > 68f || p.x < -11f || p.x > 10f) continue;
                if ((piece.name == "Witwengras" || piece.name == "Rispengras") &&
                    (p.z > 61f || p.z < 51f || Mathf.Abs(p.x) > 5f)) continue;
                var item = BorderPiece(yard, piece);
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

        private Transform _courtFloor;

        // Keep the 2-D walk grid authoritative. Only the displayed feet
        // follow an actual nearby triangle on the seated, fixed court meshes.
        private float HeroFloor(float x, float z)
        {
            float baseY = GroundHeight(x, z) + WalkSurfaceHeight(x, z);
            if (!_game.InCourt || _courtFloor == null || !_courtFloor.gameObject.activeInHierarchy) return baseY;
            const float contact = .2f;
            Vector3 from = _courtFloor.TransformPoint(new Vector3(x, baseY + contact, z));
            if (Physics.Raycast(from, Vector3.down, out var hit, 2f * contact, 1 << 29, QueryTriggerInteraction.Ignore) &&
                hit.transform.parent == _courtFloor && hit.normal.y > 0f)
                return _courtFloor.InverseTransformPoint(hit.point).y;
            return baseY;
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

            void AddSurface(string groupName, string prefix)
            {
                var group = art.Find(groupName);
                if (group == null) return;
                foreach (var filter in group.GetComponentsInChildren<MeshFilter>())
                {
                    if (filter.sharedMesh == null || !filter.name.StartsWith(prefix, System.StringComparison.Ordinal) ||
                        !filter.TryGetComponent(out MeshRenderer face) || !face.enabled || face.forceRenderingOff) continue;
                    var piece = filter.transform;
                    var surface = new GameObject("Ground " + piece.name) { layer = 29 };
                    var t = surface.transform;
                    t.SetParent(_courtFloor, false);
                    t.SetLocalPositionAndRotation(piece.position, piece.rotation);
                    t.localScale = piece.lossyScale;
                    surface.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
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
            if (showGateBuildings) LoadGateBuildings();
            if (_gateBuildings != null) _gateBuildings.gameObject.SetActive(showGateBuildings);
            if (atGate)
            {
                RegisterVillageDetails(_gateTown, fixedBuilding: true);
                if (_gateBell != null) _gateBell.Project(_game.Progression.Bell);
            }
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
                        BindCourtFloor(court.parent);
                        RetireBuildingCopy(court.Find("Glockenturm"), _gateTower);
                        RetireBuildingCopy(court.Find("Chorkapelle"), _gateChoir);
                        break;
                    }
                    PlacePilgrimVillage();
                    break;
                }
                case Exterior.Space.Village:
                {
                    foreach (var part in _chapterScenery)
                    {
                        var village = part == null ? null : part.Find("Art_EntryVillageWorld");
                        if (village == null) continue;
                        RetireBuildingCopy(village.Find("AschengrenzeDorfumbau"), _gateTown);
                        FitVillageGround(village.Find("Ground"));
                        SetVillageBackdrop(village.Find("VillageRollingHorizonPass1"), village.Find("Abtei am Aschengrat"));
                        RegisterVillageDetails(village);
                        break;
                    }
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
            var north = Approach("Village northern approach", new Vector3(0, -RoadRise, -RoadOffset));
            var street = PlaceVillageArt(north, prefab);
            var surface = street == null ? null : street.GetComponentInChildren<MeshRenderer>();
            return surface == null ? -34f : surface.bounds.max.z;
        }

        // A single 4 m stone grid is shared by the road, mill and village.
        // Clip the first and last stones to the actual edge of the joined art.
        private void BuildRoadTiles(float start, float end, float offset, float y, Material slate)
        {
            const float length = 4f;
            for (float edge = Mathf.Floor((start + 2f) / length) * length - 2f; edge < end; edge += length)
            {
                float a = Mathf.Max(edge, start), b = Mathf.Min(edge + length, end);
                if (b - a < .001f) continue;
                ProjectRoadStone(ChapterShape(PrimitiveType.Cube, "AshRoad_Paving", new Vector3(0, y - .08f, (a + b) * .5f + offset),
                    new Vector3(ArenaSimulation.AshRoadPavingHalfWidthMm * .002f, .12f, b - a),
                    new Color(.4f, .38f, .34f), "AshStoneFloor"), slate);
            }
        }
    }
}
