using System.Collections.Generic;
using AreArpg.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// Scenery along two old outdoor ways (owner decision of 7 December 2026): the ridge trail of the act-8 forest
    /// (WoodlandLayout revision 2) and the pilgrim paving of the Wildwood. Pictures only: every piece is bound through
    /// PassiveArtVisuals (no collider, no script, no light) or falls back to a collider-free primitive mesh, and the
    /// lanterns stay dark. Placement is a pure function of the layout or of the authored paving, so the same run always
    /// shows the same pieces; the Core, the saves and the world hash never see any of it.
    /// </summary>
    public static class PathDressing
    {
        public enum Shape { Block, Post }

        /// <summary>One planned piece: art key, world (forest) or paving-local (Wildwood) foot point, size and look.</summary>
        public readonly struct Piece
        {
            public readonly string Role, Key;
            public readonly Vector3 Foot;
            public readonly float Yaw, Height, MaxSpan;
            public readonly bool Shadow;
            public readonly Shape Fallback;
            public Piece(string role, string key, Vector3 foot, float yaw, float height, float maxSpan, bool shadow, Shape fallback = Shape.Block)
            { Role = role; Key = key; Foot = foot; Yaw = yaw; Height = height; MaxSpan = maxSpan; Shadow = shadow; Fallback = fallback; }
        }

        // Art keys under Resources/ARE/Visuals, tried in order ("A|B"). The Weg* prefabs are baked by the editor menu
        // "ARE ARPG/Art/Wege-Kulisse" (WegeKulisseArt) from bought packages imported in the main editor: rough upright stones and
        // mossy rocks from Daniel Mistage "Stylized Fantasy Armory", votive stations, cold candle stubs and broken setts from
        // "Stylized Dark Fantasy Asset". The older keys behind them are reviewed prefabs of the same or similar packages (3D Game
        // Kit wall, Synty ruin and rocks, "Multistory Dungeons 2" lantern with its light objects removed).
        public const string Waymark = "WegPilgerstein1|DungeonProp7", Waymark2 = "WegPilgerstein2|DungeonProp7",
            Waymark3 = "WegPilgerstein3|DungeonProp7", Station = "WegAndachtsnische|DungeonProp6", Candles = "WegKerzenrest|DungeonProp3",
            MossRock = "WegMoosstein1|AshFloraMoss", MossRock2 = "WegMoosstein2|AshRocks", Setts = "WegBruchpflaster|DungeonProp4",
            Rubble = "WegBruchpflaster|DungeonProp4", DroppedBook = "DungeonProp2", Wall = "AshBrokenWall", Ruin = "AshRuin",
            Crate = "AshCrate", Lantern = "OldMillLantern";

        /// <summary>Name of the holder under the Wildwood paving.</summary>
        public const string PilgrimHolder = "Wildwood - Pilgerkulisse";

        // ---------------------------------------------------------------- Ridge trail (act-8 forest, revision 2)

        private static int Cell(float metres) => Mathf.FloorToInt((metres + 2f) / 4f);

        /// <summary>True when the whole footprint lies on forest cells the Core does not let anyone stand on.</summary>
        public static bool OffTrail(WoodlandLayout map, float x, float z, float halfX, float halfZ)
        {
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    if (map.IsFloor(Cell(x + sx * halfX), Cell(z + sz * halfZ))) return false;
            return true;
        }

        /// <summary>How far a point lies inside the walkable forest floor: 0 off the floor, else the distance to the nearest
        /// thicket cell along the four axes (capped at 8 m).</summary>
        public static float FloorDepth(WoodlandLayout map, float x, float z)
        {
            if (!map.IsFloor(Cell(x), Cell(z))) return 0f;
            for (float d = .05f; d <= 8f; d += .05f)
                if (!map.IsFloor(Cell(x + d), Cell(z)) || !map.IsFloor(Cell(x - d), Cell(z)) ||
                    !map.IsFloor(Cell(x), Cell(z + d)) || !map.IsFloor(Cell(x), Cell(z - d))) return d;
            return 8f;
        }

        /// <summary>Deepest a ridge piece may stand inside the trail: its outer metre, so the trail keeps ten free metres.</summary>
        public const float RidgeMargin = .9f;

        /// <summary>
        /// Plan the ridge trail scenery, read from the close follow camera: rough way stones, broken walls and mossy rocks on
        /// the trail's outer metre (never deeper than <see cref="RidgeMargin"/>, only where the thicket begins right behind),
        /// dark lanterns on posts, two rest places in the thicket beside the trail (one with traces of earlier travellers, one
        /// at the north-east bend looking back over the forest). Empty for a revision 1 forest.
        /// </summary>
        public static List<Piece> PlanRidgeTrail(WoodlandLayout map) => PlanRidgeTrail(map, null);

        /// <summary>As above; <paramref name="restCells"/> receives the forest cells of the rest places, where the forest
        /// leaves out its boundary boulder so that the ruin and seats stand free.</summary>
        public static List<Piece> PlanRidgeTrail(WoodlandLayout map, HashSet<(int x, int z)> restCells)
        {
            var plan = new List<Piece>();
            if (map == null || !map.HasRidgeTrail) return plan;
            var rng = new DeterministicRng(map.Seed ^ 0x4B414D4D57454755UL);
            float Jitter(float span) => ((long)(rng.Next64() % 1001) - 500) / 500f * span;
            float Height(float x, float z) => map.HeightMm((long)(x * 1000), (long)(z * 1000)) / 1000f - .04f;
            // Outer edges of the painted trail (column x 7..9, rows z -12..-10 and 10..12) in metres.
            const float East = WoodlandLayout.RidgeTrailCellX * 4f + 6f, West = WoodlandLayout.RidgeTrailCellX * 4f - 6f;
            const float North = WoodlandLayout.RidgeTrailNorthCellZ * 4f + 6f, South = WoodlandLayout.RidgeTrailSouthCellZ * 4f - 6f;
            string[] stones = { Waymark, Waymark2, Waymark3 };
            int stoneIndex = 0;

            // A margin piece needs the thicket right behind it (outward) and stays in the trail's outer metre.
            void Edge(string role, string key, float x, float z, float outX, float outZ, float yaw, float height, float span, bool shadow)
            {
                if (!OffTrail(map, x + outX * 1.1f, z + outZ * 1.1f, .25f, .25f)) return;
                if (FloorDepth(map, x, z) > RidgeMargin) return;
                plan.Add(new Piece(role, key, new Vector3(x, Height(x, z), z), yaw, height, span, shadow));
            }
            void Stone(float x, float z, float outX, float outZ)
                => Edge("Wegstein", stones[stoneIndex++ % 3], x, z, outX, outZ, Jitter(30f), 1.55f + Jitter(.15f), 1.1f, false);

            // Way stones every 16 m on the east edge, offset by 8 m on the west edge, and along both bend rows.
            foreach (float z in new[] { -34f, -18f, -2f, 14f, 30f }) Stone(East - .7f, z + Jitter(.5f), 1f, 0f);
            foreach (float z in new[] { -26f, -10f, 6f, 22f }) Stone(West + .7f, z + Jitter(.5f), -1f, 0f);
            foreach (float x in new[] { 8f, 22f }) Stone(x + Jitter(.5f), North - .7f, 0f, 1f);
            foreach (float x in new[] { 10f, 24f }) Stone(x + Jitter(.5f), South + .7f, 0f, -1f);

            // Remains of old stone walls along the edge (long axis along the trail), half sunk into the thicket line.
            foreach (float z in new[] { -26f, 6f, 22f }) Edge("Mauerrest", Wall, East - .45f, z + Jitter(.3f), 1f, 0f, 90f + Jitter(5f), 1.35f, 4.2f, true);
            Edge("Mauerrest", Wall, 16f + Jitter(.4f), South + .45f, 0f, -1f, Jitter(5f), 1.25f, 4.2f, true);
            Edge("Mauerrest", Wall, 28f + Jitter(.4f), North - .45f, 0f, 1f, Jitter(5f), 1.25f, 4.2f, true);

            // Rocky trail: mossy rocks between the stones.
            foreach (float z in new[] { -10f, 18f }) Edge("Moosstein", MossRock, East - .5f, z + Jitter(.6f), 1f, 0f, Jitter(180f), .6f, 1.1f, false);
            foreach (float z in new[] { -18f, 14f }) Edge("Moosstein", MossRock2, West + .5f, z + Jitter(.6f), -1f, 0f, Jitter(180f), .55f, 1.1f, false);

            // Dark lanterns on posts at the edge.
            Lamp(East - .55f, -14f + Jitter(.3f), 1f, 0f);
            Lamp(West + .55f, 26f + Jitter(.3f), -1f, 0f);
            Lamp(East - .55f, North - 4f, 1f, 0f);

            // Rest place A on the climb: first candidate whose whole square beside the trail is thicket.
            var restA = new[] { new Vector3(West - 1.7f, -6f, -1f), new Vector3(East + 1.7f, -6f, 1f), new Vector3(West - 1.7f, 10f, -1f), new Vector3(East + 1.7f, 10f, 1f) };
            foreach (var spot in restA)
            {
                if (!OffTrail(map, spot.x, spot.y, 1.5f, 1.8f)) continue;
                RestPlace(spot.x, spot.y, spot.z, true);
                break;
            }
            // Rest place B at the north-east bend: the moonlit look back over the forest.
            if (OffTrail(map, East + 1.7f, North + 1.4f, 1.5f, 1.2f)) RestPlace(East + 1.7f, North + 1.4f, 1f, false);
            return plan;

            void Lamp(float x, float z, float outX, float outZ)
            {
                if (!OffTrail(map, x + outX * 1.1f, z + outZ * 1.1f, .25f, .25f) || FloorDepth(map, x, z) > RidgeMargin) return;
                float y = Height(x, z);
                plan.Add(new Piece("Laternenpfahl", null, new Vector3(x, y, z), 0f, 2.7f, .15f, false, Shape.Post));
                plan.Add(new Piece("Laterne", Lantern, new Vector3(x, y + 1.95f, z), 0f, .6f, .45f, false));
            }

            void RestPlace(float x, float z, float side, bool traces)
            {
                if (restCells != null)
                    for (int cx = Cell(x - 1.5f); cx <= Cell(x + 1.5f); cx++)
                        for (int cz = Cell(z - 1.8f); cz <= Cell(z + 1.8f); cz++) restCells.Add((cx, cz));
                // Low ruin at the back, two seat stones facing the trail, a dark lantern at the trail side.
                plan.Add(new Piece("Rastplatz-Ruine", Ruin, new Vector3(x + side * .9f, Height(x + side * .9f, z), z), side > 0 ? 90f : -90f, 1.9f, 3.2f, true));
                plan.Add(new Piece("Rastplatz-Sitzstein", MossRock2, new Vector3(x - side * .6f, Height(x - side * .6f, z - .8f), z - .8f), Jitter(40f), .5f, .9f, false));
                plan.Add(new Piece("Rastplatz-Sitzstein", MossRock, new Vector3(x - side * .6f, Height(x - side * .6f, z + .9f), z + .9f), 90f + Jitter(40f), .45f, .9f, false));
                if (traces)
                {
                    // Traces of earlier travellers: a left-behind crate and a weathered book on it.
                    plan.Add(new Piece("Reisespur-Kiste", Crate, new Vector3(x, Height(x, z + .1f), z + .1f), Jitter(30f), .7f, .9f, false));
                    plan.Add(new Piece("Reisespur-Buch", DroppedBook, new Vector3(x - side * .7f, Height(x - side * .7f, z + .05f), z + .05f), Jitter(60f), .3f, .7f, false));
                }
                float lx = x - side * 1.2f, lz = z + 1.6f;
                float ly = Height(lx, lz);
                plan.Add(new Piece("Laternenpfahl", null, new Vector3(lx, ly, lz), 0f, 2.7f, .15f, false, Shape.Post));
                plan.Add(new Piece("Laterne", Lantern, new Vector3(lx, ly + 1.95f, lz), 0f, .6f, .45f, false));
            }
        }

        // ---------------------------------------------------------------- Pilgrim paving (Wildwood)

        /// <summary>Vertices of the authored paving: 91 road and 31 walk centres, three each (left edge, centre, right edge).</summary>
        public const int PavingVertices = 366, RoadCentres = 91, WalkCentres = 31;

        /// <summary>
        /// Plan the pilgrim scenery in the paving's own coordinates, grouped in stations every eight to ten metres and read from
        /// the close follow camera: weathered upright pilgrim stones with mossy rocks and broken setts at their foot, small votive
        /// stations (stele, offering stone and cold candle stubs) with extra stubs and moss, and loose mossy rocks and setts in
        /// between. Everything stands beside the paving, never on it. Empty when the mesh is not the authored paving.
        /// </summary>
        public static List<Piece> PlanPilgerpfad(Mesh paving)
        {
            var plan = new List<Piece>();
            if (paving == null || !paving.isReadable || paving.vertexCount != PavingVertices) return plan;
            var v = paving.vertices;
            string[] stones = { Waymark, Waymark2, Waymark3 };
            int stoneIndex = 0;

            // side: -1 left edge vertex, +1 right edge vertex; offset in metres beyond that edge; along: metres along the road.
            void Add(string role, string key, int centre, int side, float offset, float height, float span, bool shadow, float turn = 0f, float along = 0f)
            {
                Vector3 edge = v[centre * 3 + 1 + side], middle = v[centre * 3 + 1];
                Vector3 outward = edge - middle; outward.y = 0f;
                if (outward.sqrMagnitude < 1e-4f) return;
                outward.Normalize();
                var forward = new Vector3(-outward.z, 0f, outward.x) * side;
                Vector3 foot = edge + outward * offset + forward * along;
                foot.y = edge.y - .048f - .05f; // the paving floats 4.8 cm above the Core's ground
                // Face the paving: the piece's forward axis points back towards the walking line.
                float yaw = Mathf.Atan2(-outward.x, -outward.z) * Mathf.Rad2Deg + turn;
                plan.Add(new Piece(role, key, foot, yaw, height, span, shadow));
            }
            int Walk(int i) => RoadCentres + i;

            void PilgrimStone(int centre, int side)
            {
                Add("Pilgerstein", stones[stoneIndex++ % 3], centre, side, .7f, 1.35f + (centre % 3) * .1f, 1.1f, false, (centre * 37) % 40 - 20);
                Add("Moosstein", centre % 2 == 0 ? MossRock : MossRock2, centre, side, .45f, .5f, 1f, false, centre * 53, .9f);
                Add("Bruchpflaster", Setts, centre, side, .2f, .16f, 1.2f, false, centre * 29, -1f);
            }
            void VotiveStation(int centre, int side)
            {
                Add("Andachtsnische", Station, centre, side, 1.1f, 1.5f, 1.3f, true);
                Add("Kerzenrest", Candles, centre, side, .35f, .26f, .6f, false, 20f, -.8f);
                Add("Moosstein", MossRock2, centre, side, .6f, .45f, 1f, false, centre * 41, 1.1f);
            }

            foreach (var (centre, side) in new[] { (8, 1), (28, -1), (38, 1), (58, -1), (68, 1), (87, -1), (Walk(4), -1), (Walk(24), 1) })
                PilgrimStone(centre, side);
            foreach (var (centre, side) in new[] { (18, -1), (48, 1), (78, -1), (Walk(14), 1) })
                VotiveStation(centre, side);
            // Loose mossy rocks and broken setts between the stations.
            foreach (var (centre, side) in new[] { (13, -1), (23, 1), (33, 1), (43, -1), (53, 1), (63, -1), (73, -1), (83, 1) })
                Add(centre % 2 == 0 ? "Bruchpflaster" : "Moosstein", centre % 2 == 0 ? Setts : MossRock, centre, side, .3f, centre % 2 == 0 ? .16f : .45f, 1.1f, false, centre * 31);
            return plan;
        }

        // ---------------------------------------------------------------- Binding

        private static Material _sharedFallback;
        private static Mesh _cube, _cylinder;

        /// <summary>One collider-free stand-in material for pieces whose art is missing (shared by all pieces).</summary>
        public static Material FallbackMaterial()
        {
            if (_sharedFallback != null) return _sharedFallback;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _sharedFallback = new Material(shader) { name = "PathDressing_Fallback", color = new Color(.3f, .29f, .26f), enableInstancing = true };
            return _sharedFallback;
        }

        private static Mesh Builtin(ref Mesh cache, PrimitiveType type)
        {
            if (cache != null) return cache;
            cache = Resources.GetBuiltinResource<Mesh>(type == PrimitiveType.Cylinder ? "Cylinder.fbx" : "Cube.fbx");
            return cache;
        }

        /// <summary>
        /// Place one planned piece under <paramref name="parent"/> (Foot in the parent's space when <paramref name="local"/>,
        /// else in world space). Binds the reviewed art scaled to the planned height (clamped to its span) and stood on the
        /// foot point, or a primitive stand-in with the material the callback supplies (asked only when needed). Never adds a collider, script or light.
        /// </summary>
        public static Transform Place(Transform parent, Piece piece, System.Func<Material> fallback, bool local)
            => PlaceWithPreferred(parent, piece, fallback, local, null);

        private static Transform PlaceWithPreferred(Transform parent, Piece piece, System.Func<Material> fallback,
            bool local, Piece? preferred)
        {
            var host = new GameObject("Weg_" + piece.Role).transform;
            host.SetParent(parent, false);
            string bound = null;
            // Keep the original pose and scale unless the preferred prefab actually binds.
            if (preferred is Piece candidate && PassiveArtVisuals.TryBind(host, candidate.Key))
            {
                piece = candidate;
                bound = candidate.Key;
                host.name = "Weg_" + piece.Role;
            }
            if (local) { host.localPosition = piece.Foot; host.localRotation = Quaternion.Euler(0, piece.Yaw, 0); }
            else { host.position = piece.Foot; host.rotation = Quaternion.Euler(0, piece.Yaw, 0); }
            Vector3 foot = host.position;
            if (bound == null && piece.Fallback != Shape.Post && !string.IsNullOrEmpty(piece.Key))
                foreach (var key in piece.Key.Split('|'))
                    if (PassiveArtVisuals.TryBind(host, key)) { bound = key; break; }
            if (bound != null)
            {
                var renderers = host.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0)
                {
                    var bounds = Encapsulate(renderers);
                    float fit = piece.Height / Mathf.Max(.01f, bounds.size.y);
                    fit = Mathf.Min(fit, piece.MaxSpan / Mathf.Max(.01f, Mathf.Max(bounds.size.x, bounds.size.z)));
                    host.localScale = Vector3.one * fit;
                    bounds = Encapsulate(renderers);
                    host.position += new Vector3(foot.x - bounds.center.x, foot.y - bounds.min.y, foot.z - bounds.center.z);
                    if (!piece.Shadow)
                        foreach (var r in renderers) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = true; }
                    // The older candle prefab is white wax that reads as lit without a light: dull it to warm dark wax.
                    if (bound == "DungeonProp3")
                        foreach (var r in renderers) r.sharedMaterials = System.Array.ConvertAll(r.sharedMaterials, DarkWax);
                }
                return host;
            }
            // Stand-in: a block for stones and walls, a slim post for lantern posts; a lantern without art is a dark box.
            bool post = piece.Fallback == Shape.Post;
            var mesh = post ? Builtin(ref _cylinder, PrimitiveType.Cylinder) : Builtin(ref _cube, PrimitiveType.Cube);
            var stand = new GameObject(post ? "Pfahl" : "Ersatz").transform;
            stand.SetParent(host, false);
            stand.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = stand.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = fallback?.Invoke() ?? FallbackMaterial();
            renderer.shadowCastingMode = piece.Shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            float width = post ? piece.MaxSpan : Mathf.Min(piece.MaxSpan, Mathf.Max(.3f, piece.Height * .8f));
            float depth = post ? piece.MaxSpan : Mathf.Min(width, .5f);
            stand.localScale = new Vector3(depth, post ? piece.Height * .5f : piece.Height, width);
            stand.localPosition = Vector3.up * piece.Height * .5f;
            if (post)
            {
                // A short iron arm under the lantern hook, same stand-in material.
                var arm = new GameObject("Arm").transform;
                arm.SetParent(host, false);
                arm.gameObject.AddComponent<MeshFilter>().sharedMesh = Builtin(ref _cube, PrimitiveType.Cube);
                var armRenderer = arm.gameObject.AddComponent<MeshRenderer>();
                armRenderer.sharedMaterial = renderer.sharedMaterial;
                armRenderer.shadowCastingMode = ShadowCastingMode.Off;
                arm.localScale = new Vector3(.08f, .08f, .08f);
                arm.localPosition = new Vector3(0f, piece.Height - .2f, 0f);
            }
            return host;
        }

        private static readonly Dictionary<Material, Material> DarkWaxCache = new Dictionary<Material, Material>();

        /// <summary>A shared warm dark, non-emissive copy of a candle material (one per source material).</summary>
        private static Material DarkWax(Material source)
        {
            if (source == null) return null;
            if (DarkWaxCache.TryGetValue(source, out var cached) && cached != null) return cached;
            var wax = new Material(source) { name = source.name + " (kalt)" };
            var tint = new Color(.45f, .34f, .23f);
            wax.color = tint;
            if (wax.HasProperty("_BaseColor")) wax.SetColor("_BaseColor", tint);
            wax.DisableKeyword("_EMISSION");
            if (wax.HasProperty("_EmissionColor")) wax.SetColor("_EmissionColor", Color.black);
            DarkWaxCache[source] = wax;
            return wax;
        }

        private static Bounds Encapsulate(Renderer[] renderers)
        {
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return bounds;
        }

        // Use the short house walk, not the forest's gateway or the Fjord: the verge is measured from the real paving.
        private static void DressMansionApproach(Transform parent, Mesh paving, System.Func<Vector3, float> ground)
        {
            var trail = new GameObject("Wildwood_MoonTrail").transform;
            trail.SetParent(parent, false);
            var vertices = paving.vertices;
            Vector3 Verge(int i, int side, float beyond)
            {
                int middle = (RoadCentres + i) * 3 + 1;
                Vector3 edge = vertices[middle + side];
                Vector3 normal = edge - vertices[middle]; normal.y = 0f;
                return edge + normal.normalized * beyond - Vector3.up * .05f;
            }
            bool hasGroundedGrass = ground != null && PassiveArtVisuals.Has("ProNatureGrass03");
            for (int i = 3; i < WalkCentres - 3; i += 3)
            {
                int side = i % 2 == 0 ? 1 : -1;
                // Three swaps in the short verge only. The existing silhouette/budget remains elsewhere.
                bool proNature = hasGroundedGrass && (i == 6 || i == 12 || i == 18);
                const string normalGrass = "AshFloraGrass|AshGrass|AshFloraMoss";
                Vector3 foot = Verge(i, side, 1.2f);
                Piece? preferred = null;
                if (proNature)
                {
                    // The edge vertex follows the paving, not the higher ground 1.2 m into this steep verge.
                    Vector3 point = trail.TransformPoint(foot);
                    point.y = ground(point) - .04f;
                    var groundedFoot = new Vector3(foot.x, trail.InverseTransformPoint(point).y, foot.z);
                    preferred = new Piece("Büschel am Herrenhaus", "ProNatureGrass03", groundedFoot, i * 31, .34f, .52f, false);
                }
                PlaceWithPreferred(trail, new Piece("Trockene Büschel", normalGrass, foot, i * 31, .46f, .52f, false),
                    null, true, preferred);
                if (i % 6 == 0)
                    Place(trail, new Piece("Efeu und Totholz", "AshFloraIvy|AshFloraMoss",
                        Verge(i, -side, 2.0f), i * 17, .74f, .9f, false), null, true);
            }
            var shader = Resources.Load<Shader>("WildwoodMoonbeam");
            if (shader == null) return;
            // Each shaft is a narrow collidable-free quad in the verge. They use the same material for this scene.
            var rays = new GameObject("Mondsäume").AddComponent<WildwoodMoonRays>();
            rays.transform.SetParent(trail, false);
            rays.Build(shader, Verge(7, -1, 2.0f), Verge(16, 1, 2.1f), Verge(22, -1, 2.3f));
        }

        // The acquired palette-textured props can display the whole colour atlas on these meshes.
        // Rebind only the actual offending renderer slots of Wildwood's decorative stone pieces.
        // The source vendor meshes/materials and all other regions retain their authored assets.
        internal static int ApplyWildwoodStoneSurfaces(Transform holder)
        {
            if(holder==null)return 0;
            var slate=Resources.Load<Material>("ARE/Borderland/RoughSlate");
            if(slate==null||slate.shader==null||!slate.shader.isSupported)return 0;
            int replaced=0;
            foreach(var renderer in holder.GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials=renderer.sharedMaterials;
                bool changed=false,moss=false;
                for(int i=0;i<materials.Length;i++)
                {
                    var src=materials[i];
                    if(src==null||src.mainTexture==null||src.mainTexture.name!="TEXTURE")continue;
                    if(src.name!="WegStein"&&!src.name.StartsWith("BASIC MATERIAL",System.StringComparison.Ordinal))continue;
                    moss|=src.name.StartsWith("BASIC MATERIAL",System.StringComparison.Ordinal);
                    materials[i]=slate;changed=true;replaced++;
                }
                if(!changed)continue;
                renderer.sharedMaterials=materials;
                var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);
                block.SetVector("_StoneTint",moss?new Vector4(.48f,.55f,.42f,1):new Vector4(.65f,.62f,.57f,1));
                block.SetFloat("_Metres",.7f);renderer.SetPropertyBlock(block);
            }
            return replaced;
        }

        /// <summary>Lay the pilgrim scenery under the bound paving holder. Returns the new holder, or null without the paving.</summary>
        public static Transform DressPilgerpfad(Transform pavingHolder, System.Func<Vector3, float> ground = null)
        {
            if (pavingHolder == null) return null;
            var art = pavingHolder.Find("Art_" + ArenaRuntime.WildwoodPilgerpfadKey);
            var filter = art != null ? art.GetComponent<MeshFilter>() : null;
            var plan = PlanPilgerpfad(filter != null ? filter.sharedMesh : null);
            if (plan.Count == 0) return null;
            var holder = new GameObject(PilgrimHolder).transform;
            holder.SetParent(pavingHolder, false);
            // The paving art sits at identity under its holder, so paving vertices are holder-local positions.
            foreach (var piece in plan) Place(holder, piece, null, true);
            DressMansionApproach(holder, filter.sharedMesh, ground);
            ApplyWildwoodStoneSurfaces(holder);
            return holder;
        }
    }
}
