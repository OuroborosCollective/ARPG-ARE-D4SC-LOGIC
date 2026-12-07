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

        // Existing reviewed keys under Resources/ARE/Visuals. All but the moss come from bought packages that are already
        // in the project: the stone stele, rubble, candles and candle altar from "Stylized Dark Fantasy Asset", the broken
        // wall from the 3D Game Kit, the ruin and stones from Synty, the lantern from "Multistory Dungeons 2" (its light
        // objects are removed in the prefab).
        public const string Waymark = "DungeonProp7", Rubble = "DungeonProp4", Candles = "DungeonProp3", CandleAltar = "DungeonProp6",
            DroppedBook = "DungeonProp2", Wall = "AshBrokenWall", Ruin = "AshRuin", Crate = "AshCrate", Lantern = "OldMillLantern",
            Moss = "AshFloraMoss";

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

        /// <summary>
        /// Plan the ridge trail scenery: weathered way stones, broken walls, two rest places (one with traces of earlier
        /// travellers, one at the north-east bend looking back over the forest) and three dark lanterns. Empty for a
        /// revision 1 forest. Pieces stand between the trees of the cell rows (z = 4k + 2) on cells beside the trail.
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
            const float East = WoodlandLayout.RidgeTrailCellX * 4f + 6f, West = WoodlandLayout.RidgeTrailCellX * 4f - 6f;
            const float North = WoodlandLayout.RidgeTrailNorthCellZ * 4f + 6f, South = WoodlandLayout.RidgeTrailSouthCellZ * 4f - 6f;

            void Add(string role, string key, float x, float z, float yaw, float height, float span, float halfX, float halfZ, bool shadow, Shape shape = Shape.Block)
            {
                if (OffTrail(map, x, z, halfX, halfZ)) plan.Add(new Piece(role, key, new Vector3(x, Height(x, z), z), yaw, height, span, shadow, shape));
            }

            // Weathered way stones, alternating sides along the climb and one on each bend row.
            float[] stones = { -30f, -14f, 2f, 18f, 34f };
            for (int i = 0; i < stones.Length; i++)
            {
                bool east = i % 2 == 0;
                Add("Wegstein", Waymark, east ? East + .55f : West - .55f, stones[i] + Jitter(.4f), Jitter(25f), 1.15f, .9f, .4f, .4f, false);
            }
            Add("Wegstein", Waymark, 14f + Jitter(.5f), North + .55f, 90f + Jitter(25f), 1.05f, .9f, .4f, .4f, false);
            Add("Wegstein", Waymark, 18f + Jitter(.5f), South - .55f, 90f + Jitter(25f), 1.05f, .9f, .4f, .4f, false);

            // Remains of old stone walls: long axis along the trail.
            foreach (float z in new[] { -22f, 10f, 26f })
                Add("Mauerrest", Wall, East + .75f, z + Jitter(.3f), 90f + Jitter(6f), 1.1f, 3.4f, .65f, 1.75f, true);
            Add("Mauerrest", Wall, 24f + Jitter(.4f), South - .75f, Jitter(6f), 1f, 3.4f, 1.75f, .65f, true);

            // Rest place A on the climb: first candidate whose whole 3.6 m square is off the trail.
            var restA = new[] { new Vector2(West - 1.9f, -6f), new Vector2(East + 1.9f, -6f), new Vector2(West - 1.9f, 6f), new Vector2(East + 1.9f, 14f) };
            foreach (var spot in restA)
            {
                if (!OffTrail(map, spot.x, spot.y, 1.8f, 1.8f)) continue;
                float side = spot.x < WoodlandLayout.RidgeTrailCellX * 4f ? -1f : 1f;
                RestPlace(spot.x, spot.y, side, true);
                break;
            }
            // Rest place B at the north-east bend: the moonlit look back over the forest.
            if (OffTrail(map, East + 1.9f, North + 1.4f, 1.8f, 1.2f)) RestPlace(East + 1.9f, North + 1.4f, 1f, false);

            // A third dark lantern on the climb, opposite the walls.
            Lamp(West - .5f, 22f + Jitter(.3f), 0f);
            return plan;

            void Lamp(float x, float z, float yaw)
            {
                if (!OffTrail(map, x, z, .35f, .35f)) return;
                float y = Height(x, z);
                plan.Add(new Piece("Laternenpfahl", null, new Vector3(x, y, z), yaw, 2.4f, .14f, false, Shape.Post));
                plan.Add(new Piece("Laterne", Lantern, new Vector3(x, y + 1.72f, z), yaw, .5f, .4f, false));
            }

            void RestPlace(float x, float z, float side, bool traces)
            {
                if (restCells != null)
                    for (int cx = Cell(x - 1.8f); cx <= Cell(x + 1.8f); cx++)
                        for (int cz = Cell(z - 1.8f); cz <= Cell(z + 1.8f); cz++) restCells.Add((cx, cz));
                // Low ruin at the back, two seat stones, a dark lantern at the trail side.
                plan.Add(new Piece("Rastplatz-Ruine", Ruin, new Vector3(x + side * 1.1f, Height(x + side * 1.1f, z), z), side > 0 ? 90f : -90f, 1.3f, 2.8f, true));
                plan.Add(new Piece("Rastplatz-Sitzstein", Rubble, new Vector3(x - side * .2f, Height(x - side * .2f, z - .8f), z - .8f), Jitter(40f), .45f, .9f, false));
                plan.Add(new Piece("Rastplatz-Sitzstein", Rubble, new Vector3(x - side * .3f, Height(x - side * .3f, z + .9f), z + .9f), 90f + Jitter(40f), .4f, .9f, false));
                if (traces)
                {
                    // Traces of earlier travellers: a left-behind crate and a weathered book on a stone.
                    plan.Add(new Piece("Reisespur-Kiste", Crate, new Vector3(x + side * .35f, Height(x + side * .35f, z + .1f), z + .1f), Jitter(30f), .55f, .8f, false));
                    plan.Add(new Piece("Reisespur-Buch", DroppedBook, new Vector3(x - side * .25f, Height(x - side * .25f, z + .1f), z + .1f), Jitter(60f), .32f, .7f, false));
                }
                float lx = x - side * 1.4f, lz = z + 1.5f;
                float ly = Height(lx, lz);
                plan.Add(new Piece("Laternenpfahl", null, new Vector3(lx, ly, lz), 0f, 2.4f, .14f, false, Shape.Post));
                plan.Add(new Piece("Laterne", Lantern, new Vector3(lx, ly + 1.72f, lz), 0f, .5f, .4f, false));
            }
        }

        // ---------------------------------------------------------------- Pilgrim paving (Wildwood)

        /// <summary>Vertices of the authored paving: 91 road and 31 walk centres, three each (left edge, centre, right edge).</summary>
        public const int PavingVertices = 366, RoadCentres = 91, WalkCentres = 31;

        /// <summary>
        /// Plan the pilgrim scenery in the paving's own coordinates: weathered pilgrim stones, three small devotion places
        /// (a candle altar with cold candle stubs at its foot), moss and broken setts at the paving edge. Everything stands
        /// beside the paving, never on it. Empty when the mesh is not the authored paving.
        /// </summary>
        public static List<Piece> PlanPilgerpfad(Mesh paving)
        {
            var plan = new List<Piece>();
            if (paving == null || !paving.isReadable || paving.vertexCount != PavingVertices) return plan;
            var v = paving.vertices;

            // side: -1 left edge vertex, +1 right edge vertex; offset in metres beyond that edge.
            void Add(string role, string key, int centre, int side, float offset, float height, float span, bool shadow, float turn = 0f)
            {
                Vector3 edge = v[centre * 3 + 1 + side], middle = v[centre * 3 + 1];
                Vector3 outward = edge - middle; outward.y = 0f;
                if (outward.sqrMagnitude < 1e-4f) return;
                outward.Normalize();
                Vector3 foot = edge + outward * offset;
                foot.y = edge.y - .048f - .05f; // the paving floats 4.8 cm above the Core's ground
                // Face the paving: the piece's forward axis points back towards the walking line.
                float yaw = Mathf.Atan2(-outward.x, -outward.z) * Mathf.Rad2Deg + turn;
                plan.Add(new Piece(role, key, foot, yaw, height, span, shadow));
            }
            int Walk(int i) => RoadCentres + i;

            // Weathered pilgrim stones.
            Add("Pilgerstein", Waymark, 12, 1, .75f, 1.1f, .9f, false);
            Add("Pilgerstein", Waymark, 44, -1, .75f, 1.15f, .9f, false);
            Add("Pilgerstein", Waymark, 76, 1, .75f, 1.05f, .9f, false);
            Add("Pilgerstein", Waymark, Walk(6), -1, .65f, 1.05f, .9f, false);
            Add("Kerzenrest", Candles, 44, -1, .25f, .3f, .6f, false, 30f);

            // Small devotion places: a candle altar set back in the trees, cold candle stubs at its foot.
            foreach (var (centre, side) in new[] { (28, -1), (60, 1), (Walk(18), 1) })
            {
                Add("Andachtsnische", CandleAltar, centre, side, 1.5f, 1.5f, .9f, true);
                Add("Kerzenrest", Candles, centre, side, .6f, .32f, .6f, false, 15f);
            }

            // Moss and broken setts along the old paving.
            foreach (var (centre, side) in new[] { (9, -1), (36, 1), (52, -1), (84, 1), (Walk(12), -1) })
                Add("Moos", Moss, centre, side, .25f, .22f, 1.1f, false);
            foreach (var (centre, side) in new[] { (20, 1), (68, -1), (Walk(26), 1) })
                Add("Bruchstein", Rubble, centre, side, .5f, .32f, .9f, false);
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
        {
            var host = new GameObject("Weg_" + piece.Role).transform;
            host.SetParent(parent, false);
            if (local) { host.localPosition = piece.Foot; host.localRotation = Quaternion.Euler(0, piece.Yaw, 0); }
            else { host.position = piece.Foot; host.rotation = Quaternion.Euler(0, piece.Yaw, 0); }
            Vector3 foot = host.position;
            if (piece.Fallback != Shape.Post && !string.IsNullOrEmpty(piece.Key) && PassiveArtVisuals.TryBind(host, piece.Key))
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

        private static Bounds Encapsulate(Renderer[] renderers)
        {
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return bounds;
        }

        /// <summary>Lay the pilgrim scenery under the bound paving holder. Returns the new holder, or null without the paving.</summary>
        public static Transform DressPilgerpfad(Transform pavingHolder)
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
            return holder;
        }
    }
}
