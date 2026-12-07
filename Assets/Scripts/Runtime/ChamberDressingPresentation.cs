using System.Collections.Generic;
using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// Dressing of the two chambers of newly laid runs (owner decision of 7 December 2026, presentation only):
    /// the side chamber of the journey cave (cave revision 2) is a former refuge in natural rock with old bedding,
    /// broken vessels, roots and a dead fire pit, explicitly not the crypt's masonry; the burial vault of the mill
    /// crypt (crypt revision 3) is a walled grave chamber with chest tombs, grave niches, bones, an ossuary pillar
    /// and a few faint candles. Everything stands at the walls of the chamber, off the walked middle, and is
    /// placed from the layout and its seed alone. No collider, no script; the Core never reads any of it.
    /// Private art (purchased packs first, built by the art tools into Resources/ARE/Visuals) is bound where
    /// present; otherwise plain primitives with the public rough-slate material stand in.
    /// </summary>
    public sealed partial class ArenaRuntime
    {
        private const int ChamberNone = 0, ChamberOwn = 1, ChamberVault = 2;
        /// <summary>Root objects of the chamber dressing; tests and photo probes find the chamber by these names.</summary>
        public const string SideChamberRoot = "Journey_Cave_Side_Chamber", BurialVaultRoot = "Dungeon_Burial_Vault";
        /// <summary>The vault's only light: a small warm point light at its candles, without shadows (mobile budget).</summary>
        public const string VaultCandleLight = "Dungeon_Vault_Candle_Light";

        // Swatch colours of the Aschenwacht originals (ashen_design_patterns): rock, earth, bark, linen, char, ash, bone, iron, wax.
        private static readonly Color RockTone = new Color(.34f, .30f, .26f), EarthTone = new Color(.50f, .43f, .35f),
            EarthFallback = new Color(.19f, .16f, .13f), RockShade = new Color(.50f, .44f, .38f), PlinthTone = new Color(.15f, .16f, .18f),
            BarkTone = new Color(.22f, .17f, .12f), LinenTone = new Color(.36f, .33f, .27f), CharTone = new Color(.09f, .09f, .09f),
            AshTone = new Color(.33f, .32f, .31f), BoneTone = new Color(.53f, .44f, .35f), IronTone = new Color(.29f, .31f, .33f),
            ClayTone = new Color(.47f, .30f, .20f), WaxTone = new Color(.62f, .53f, .40f), TombTone = new Color(.36f, .35f, .33f);

        private static bool InSideChamber(JourneyCaveLayout cave, int x, int z)
        {
            return cave != null && cave.HasSideChamber && Mathf.Abs(x - cave.SideChamberCellX) <= 1 &&
                   Mathf.Abs(z - JourneyCaveLayout.SideChamberCellZ) <= 1;
        }

        /// <summary>Wall of a vault tile: the grave-niche wall when built, otherwise the skull and candle relief of the crypt set.</summary>
        private static string VaultWallKey(int x, int z, int side, ulong seed, bool dressed)
        {
            if (!dressed) return "DungeonWall";
            if (PassiveArtVisuals.Has("VaultNiche")) return "VaultNiche";
            bool skull = CryptDungeonDressing.Hash(x, z, side + 40, seed) % 2u == 0u;
            if (skull && PassiveArtVisuals.Has("DungeonWallD")) return "DungeonWallD";
            if (PassiveArtVisuals.Has("DungeonWallC")) return "DungeonWallC";
            return PassiveArtVisuals.Has("DungeonWallD") ? "DungeonWallD" : "DungeonWall";
        }

        /// <summary>A wall of a chamber tile: the tile, the side it closes and a roll of its own.</summary>
        private struct ChamberWall
        {
            public int X, Z, Side; public uint Roll; public Vector3 Tile;
            public Vector3 Inward { get { return CryptDungeonDressing.Inward(Side); } }
            public Vector3 Along { get { var i = Inward; return new Vector3(i.z, 0f, i.x); } }
            public float Yaw { get { return CryptDungeonDressing.WallYaw(Side); } }
            /// <summary>A point in front of the wall: inset from the wall line, slid along it.</summary>
            public Vector3 At(float inset, float slide) { return Tile - Inward * (CryptDungeonDressing.TileMetres * .5f - inset) + Along * slide; }
        }

        private static List<ChamberWall> ChamberWalls(System.Func<int, int, bool> inChamber, System.Func<int, int, bool> isFloor,
            System.Func<int, float> centre, int min, int max, ulong seed)
        {
            var walls = new List<ChamberWall>();
            for (int z = min; z <= max; z++) for (int x = min; x <= max; x++)
            {
                if (!inChamber(x, z) || !isFloor(x, z)) continue;
                for (int side = CryptDungeonDressing.West; side <= CryptDungeonDressing.North; side++)
                {
                    Vector3 inward = CryptDungeonDressing.Inward(side);
                    if (isFloor(x - Mathf.RoundToInt(inward.x), z - Mathf.RoundToInt(inward.z))) continue;
                    walls.Add(new ChamberWall { X = x, Z = z, Side = side, Roll = CryptDungeonDressing.Hash(x, z, side + 64, seed), Tile = new Vector3(centre(x), 0f, centre(z)) });
                }
            }
            // A seeded order: the same floor always gives the same walls the same pieces.
            walls.Sort((a, b) => a.Roll != b.Roll ? a.Roll.CompareTo(b.Roll) : (a.X * 64 + a.Z * 4 + a.Side).CompareTo(b.X * 64 + b.Z * 4 + b.Side));
            return walls;
        }

        /// <summary>A primitive without collision under the chamber root.</summary>
        private static Transform ChamberPiece(Transform root, PrimitiveType primitive, string label, Vector3 at, Vector3 size, Color colour,
            Quaternion turn, bool stone = false, float metres = 2.4f)
        {
            Transform piece = Shape(primitive, label, at, size, colour);
            piece.rotation = turn;
            var collider = piece.GetComponent<Collider>();
            if (collider != null) { collider.enabled = false; Destroy(collider); }
            var renderer = piece.GetComponent<Renderer>();
            if (stone) ChamberSurface(renderer, "StoneMasonry", colour, metres);
            piece.SetParent(root, true);
            return piece;
        }

        /// <summary>
        /// A textured private ground or rock surface (URP/Lit, Resources/ARE/Visuals/WorldSurfaces) with its colour map tinted
        /// and tiled per metre; without it the plain colour stays. The tint keeps rock and earth dark and warm under the
        /// crypt's cool fill light (photo review 2026-12-07: the untextured surfaces read pale and blue).
        /// </summary>
        private static void ChamberSurface(Renderer renderer, string surface, Color tint, float metres)
        {
            if (renderer == null) return;
            var material = Resources.Load<Material>("ARE/Visuals/WorldSurfaces/" + surface);
            if (material == null || !material.HasProperty("_BaseColor")) return;
            renderer.sharedMaterial = material;
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetColor("_BaseColor", tint);
            Vector3 size = renderer.transform.lossyScale;
            float across = Mathf.Max(1f, Mathf.Max(size.x, size.z) / Mathf.Max(.5f, metres));
            block.SetVector("_BaseMap_ST", new Vector4(across, across, 0f, 0f));
            renderer.SetPropertyBlock(block);
        }

        /// <summary>Darkens and warms bound private art: every lit material's colour is multiplied by the tint.</summary>
        private static void ChamberShade(Transform art, Color tint)
        {
            if (art == null) return;
            var block = new MaterialPropertyBlock();
            foreach (var renderer in art.GetComponentsInChildren<Renderer>(true))
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] == null || !slots[i].HasProperty("_BaseColor")) continue;
                    renderer.GetPropertyBlock(block, i);
                    block.SetColor("_BaseColor", slots[i].GetColor("_BaseColor") * tint);
                    renderer.SetPropertyBlock(block, i);
                }
            }
        }

        /// <summary>Binds a private visual on a holder at the foot of a wall; false when the art is missing.</summary>
        private static Transform ChamberArt(Transform root, string label, string key, Vector3 at, float yaw)
        {
            if (!PassiveArtVisuals.Has(key)) return null;
            var holder = new GameObject(label).transform;
            holder.SetParent(root, false);
            holder.position = at; holder.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (PassiveArtVisuals.TryBind(holder, key)) return holder;
            Destroy(holder.gameObject);
            return null;
        }

        // ---------------------------------------------------------------- side chamber of the journey cave

        /// <summary>
        /// The refuge: earth floor and rough rock walls instead of the crypt's slabs and bricks, roots hanging down the
        /// rock, two old sleeping places, broken vessels and a fire pit that went out long ago (no light). The chest in the
        /// middle of the chamber stays free; every piece stands at a wall.
        /// </summary>
        private void BuildSideChamber(JourneyCaveLayout cave)
        {
            var root = new GameObject(SideChamberRoot).transform;
            _chapterScenery.Add(root);
            ulong seed = cave.LayoutHash ^ 0x5245465547UL;
            System.Func<int, int, bool> inside = (x, z) => InSideChamber(cave, x, z);
            System.Func<int, float> centre = index => cave.Centre(index) / 1000f;
            float tile = CryptDungeonDressing.TileMetres;
            for (int z = 0; z < cave.Size; z++) for (int x = 0; x < cave.Size; x++)
            {
                if (!inside(x, z) || !cave.IsFloor(x, z)) continue;
                // Dark earth with stones (textured soil of the private set), in the brightness range of the crypt floor around it.
                var floor = ChamberPiece(root, PrimitiveType.Cube, "Cave_Chamber_Floor_" + x + "_" + z, new Vector3(centre(x), -.1f, centre(z)),
                    new Vector3(tile, .2f, tile), EarthFallback, Quaternion.identity);
                ChamberSurface(floor.GetComponent<Renderer>(), "VillageSoil", EarthTone, 2f);
            }
            var walls = ChamberWalls(inside, cave.IsFloor, centre, 0, cave.Size - 1, seed);
            foreach (var wall in walls) CaveRockWall(root, wall);
            // Roots grow through the rock on about every second wall.
            foreach (var wall in walls) if (wall.Roll % 2u == 0u) CaveRoots(root, wall);
            int beds = 0, vessels = 0; bool fire = false;
            int chestX = cave.SideChamberCellX, chestZ = JourneyCaveLayout.SideChamberCellZ;
            foreach (var wall in walls)
            {
                if (wall.X == chestX && wall.Z == chestZ) continue; // the chest's tile stays clear
                float slide = ((wall.Roll >> 8) % 1000u) / 999f * 1.4f - .7f;
                if (!fire && CornerTile(cave.IsFloor, wall.X, wall.Z)) { CaveFirePit(root, wall, cave.IsFloor); fire = true; }
                else if (beds < 2) { CaveBedding(root, wall, slide, beds); beds++; }
                else if (vessels < 2) { CaveVessels(root, wall, slide, vessels); vessels++; }
                else CaveLooseRock(root, wall, slide);
            }
        }

        /// <summary>A tile closed on two sides that meet: room for the fire pit in its corner.</summary>
        private static bool CornerTile(System.Func<int, int, bool> isFloor, int x, int z)
        {
            bool w = !isFloor(x - 1, z), e = !isFloor(x + 1, z), s = !isFloor(x, z - 1), n = !isFloor(x, z + 1);
            return (w || e) && (s || n);
        }

        private void CaveRockWall(Transform root, ChamberWall wall)
        {
            string label = "Cave_Chamber_Rock_" + "WESN"[wall.Side] + "_" + wall.X + "_" + wall.Z;
            float lean = ((wall.Roll >> 4) % 9u) - 4f;
            var rock = ChamberArt(root, label, "CaveRockWall", wall.At(.3f, 0f), wall.Yaw + lean);
            if (rock != null) { ChamberShade(rock, RockShade); return; }
            // Rough rock in place of the crypt bricks: a leaning slab with a boulder at its foot, a little longer than the
            // tile so neighbouring walls close their corners.
            Quaternion turn = Quaternion.Euler(((wall.Roll >> 12) % 7u) - 3f, wall.Yaw + lean, ((wall.Roll >> 16) % 7u) - 3f);
            ChamberPiece(root, PrimitiveType.Cube, label, wall.At(.3f, 0f) + Vector3.up * 1.15f, new Vector3(4.4f, 2.3f, .8f), RockTone, turn, true, 2.2f);
            float foot = ((wall.Roll >> 20) % 1000u) / 999f * 2.4f - 1.2f;
            ChamberPiece(root, PrimitiveType.Cube, label + "_Boulder", wall.At(.75f, foot) + Vector3.up * .3f, new Vector3(1.0f, .65f, .8f),
                RockTone * .9f, Quaternion.Euler(8f, wall.Yaw + foot * 23f, -6f), true, 1.6f);
        }

        private static void CaveRoots(Transform root, ChamberWall wall)
        {
            // Dark roots hang over the crest of the rock down its face and end in a short tip on the floor; neither the
            // catalogue nor the installed packs hold root models, so these stay primitives (thick enough for the high camera).
            int count = 3 + (int)(wall.Roll % 2u);
            for (int i = 0; i < count; i++)
            {
                uint r = CryptDungeonDressing.Hash(wall.X, wall.Z, wall.Side * 8 + i, wall.Roll);
                float slide = (r % 1000u) / 999f * 3.2f - 1.6f, length = 1.3f + ((r >> 10) % 100u) / 99f * .9f;
                float sway = ((r >> 17) % 41u) - 20f, thick = .13f + ((r >> 24) % 5u) * .02f;
                Quaternion turn = Quaternion.LookRotation(wall.Inward, Vector3.up) * Quaternion.Euler(-14f, 0f, sway);
                ChamberPiece(root, PrimitiveType.Cylinder, "Cave_Chamber_Root", wall.At(.62f, slide) + Vector3.up * (2.45f - length * .5f),
                    new Vector3(thick, length * .5f, thick), BarkTone, turn);
                if (i % 2 == 0)
                    ChamberPiece(root, PrimitiveType.Cylinder, "Cave_Chamber_Root", wall.At(.85f, slide + .1f) + Vector3.up * .05f,
                        new Vector3(thick * .8f, .35f, thick * .8f), BarkTone, Quaternion.Euler(0f, wall.Yaw + sway * 3f, 0f) * Quaternion.Euler(88f, 0f, 0f));
            }
        }

        private void CaveFirePit(Transform root, ChamberWall wall, System.Func<int, int, bool> isFloor)
        {
            // Into the corner of the tile, off both walls: towards this wall and towards the closed side across it.
            Vector3 along = wall.Along;
            int ax = Mathf.RoundToInt(along.x), az = Mathf.RoundToInt(along.z);
            float toward = !isFloor(wall.X + ax, wall.Z + az) ? 1f : -1f;
            Vector3 corner = wall.Tile - wall.Inward * .65f + along * (toward * .65f);
            // Dead fire: a bed of grey ash, then the stone ring and the charred logs (art or primitives). No flame, no light.
            ChamberPiece(root, PrimitiveType.Cylinder, "Cave_Chamber_FirePit_Ash", corner + Vector3.up * .012f, new Vector3(1.6f, .012f, 1.6f), AshTone, Quaternion.identity);
            ChamberPiece(root, PrimitiveType.Cylinder, "Cave_Chamber_FirePit_Ash", corner + new Vector3(.25f, .02f, -.15f), new Vector3(.8f, .01f, .7f), CharTone, Quaternion.identity);
            var pit = ChamberArt(root, "Cave_Chamber_FirePit", "CaveFirePit", corner, wall.Roll % 360u);
            if (pit != null) { ChamberShade(pit, new Color(.55f, .5f, .46f)); return; }
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI * 2f / 7f + (wall.Roll % 100u) * .01f;
                ChamberPiece(root, PrimitiveType.Cube, "Cave_Chamber_FirePit_Stone", corner + new Vector3(Mathf.Cos(a) * .72f, .1f, Mathf.Sin(a) * .72f),
                    new Vector3(.3f, .2f, .26f), RockTone, Quaternion.Euler(0f, a * Mathf.Rad2Deg + 15f, 8f), true, 1f);
            }
            for (int i = 0; i < 3; i++)
                ChamberPiece(root, PrimitiveType.Cylinder, "Cave_Chamber_FirePit_Log", corner + new Vector3(0f, .09f, 0f),
                    new Vector3(.12f, .42f, .12f), CharTone, Quaternion.Euler(0f, i * 60f + wall.Roll % 30u, 0f) * Quaternion.Euler(84f, 0f, 0f));
        }

        private void CaveBedding(Transform root, ChamberWall wall, float slide, int index)
        {
            Vector3 at = wall.At(1.15f, slide * .6f);
            if (ChamberArt(root, "Cave_Chamber_Bedding_" + index, "CaveBedding", at, wall.Yaw) != null) return;
            // An old sleeping place along the wall: a flattened mat and a rolled blanket at its head.
            Quaternion turn = Quaternion.Euler(0f, wall.Yaw + (slide * 6f), 0f);
            ChamberPiece(root, PrimitiveType.Cube, "Cave_Chamber_Bedding_" + index, at + Vector3.up * .04f, new Vector3(1.9f, .08f, .85f), LinenTone, turn);
            ChamberPiece(root, PrimitiveType.Cylinder, "Cave_Chamber_Bedding_Roll", at + turn * new Vector3(-.78f, .15f, 0f), new Vector3(.28f, .38f, .28f),
                LinenTone * .85f, turn * Quaternion.Euler(90f, 0f, 0f));
        }

        private void CaveVessels(Transform root, ChamberWall wall, float slide, int index)
        {
            Vector3 at = wall.At(1.0f, slide);
            if (ChamberArt(root, "Cave_Chamber_Vessels_" + index, "CaveVessel", at, wall.Yaw + slide * 40f) != null) return;
            // One jar still stands, one lies on its side; shards around them.
            ChamberPiece(root, PrimitiveType.Cylinder, "Cave_Chamber_Vessels_" + index, at + Vector3.up * .22f, new Vector3(.34f, .22f, .34f), ClayTone, Quaternion.identity);
            ChamberPiece(root, PrimitiveType.Cylinder, "Cave_Chamber_Vessel_Tipped", at + wall.Along * .5f + Vector3.up * .15f, new Vector3(.3f, .2f, .3f),
                ClayTone * .9f, Quaternion.Euler(0f, wall.Yaw + 35f, 90f));
            for (int i = 0; i < 4; i++)
            {
                uint r = CryptDungeonDressing.Hash(wall.X, wall.Z, 90 + i, wall.Roll);
                var offset = new Vector3((r % 100u) / 99f - .5f, 0f, ((r >> 8) % 100u) / 99f - .5f) * 1.1f;
                ChamberPiece(root, PrimitiveType.Cube, "Cave_Chamber_Shard", at + offset + Vector3.up * .02f, new Vector3(.13f, .03f, .09f), ClayTone, Quaternion.Euler(0f, r % 360u, 0f));
            }
        }

        private void CaveLooseRock(Transform root, ChamberWall wall, float slide)
        {
            Vector3 at = wall.At(.9f, slide);
            var rock = ChamberArt(root, "Cave_Chamber_Loose_Rock", "CaveRock", at, wall.Roll % 360u);
            if (rock != null) { ChamberShade(rock, RockShade); return; }
            ChamberPiece(root, PrimitiveType.Cube, "Cave_Chamber_Loose_Rock", at + Vector3.up * .3f, new Vector3(.8f, .6f, .7f), RockTone, Quaternion.Euler(6f, wall.Roll % 360u, -4f), true, 1.2f);
        }

        /// <summary>
        /// The side chamber's chest: a plain iron-bound wooden chest. The purchased chest (CaveChest), else the cave's chest art (AshChest); else a
        /// wooden box with two iron bands and an iron lock plate. The seal on top marks it unopened, as on every cave chest.
        /// </summary>
        private void PlaceSideChamberChest(Transform chest, int index, Vector3 at)
        {
            // A purchased stylised wooden chest with iron fittings first, then the cave's usual chest art.
            if (PassiveArtVisuals.TryBindGrounded(chest, "CaveChest", at.y) || PassiveArtVisuals.TryBindGrounded(chest, "AshChest", at.y)) return;
            var body = ChapterShape(PrimitiveType.Cube, "Journey_Chest_Fallback_" + index, at + Vector3.up * .33f, new Vector3(1.2f, .66f, .75f), new Color(.36f, .25f, .14f), "AshCrate");
            body.SetParent(chest, true);
            for (int band = -1; band <= 1; band += 2)
                ChapterShape(PrimitiveType.Cube, "Journey_Chest_Iron_" + index, at + new Vector3(band * .36f, .34f, 0f), new Vector3(.08f, .7f, .79f), IronTone).SetParent(chest, true);
            ChapterShape(PrimitiveType.Cube, "Journey_Chest_Iron_" + index, at + new Vector3(0f, .42f, -.39f), new Vector3(.2f, .22f, .04f), IronTone).SetParent(chest, true);
        }

        // ---------------------------------------------------------------- burial vault of the mill crypt

        /// <summary>
        /// The burial vault: the crypt's masonry with grave niches on every wall (see <see cref="VaultWallKey"/>), chest tombs
        /// along the walls, bones, an ossuary pillar and one group of faint candles beside the reliquary with the vault's only
        /// small light. The reliquary's own tile carries candles at most.
        /// </summary>
        private void BuildBurialVault(CryptDungeonLayout map, ulong floorSeed, bool dressed)
        {
            var root = new GameObject(BurialVaultRoot).transform;
            _chapterScenery.Add(root);
            ulong seed = floorSeed ^ 0x4752554654UL;
            System.Func<int, float> centre = index => index * CryptDungeonDressing.TileMetres;
            var walls = ChamberWalls(map.InBurialVault, map.IsFloor, centre, -6, 6, seed);
            int chestX = map.BurialVaultCellX, chestZ = map.BurialVaultCellZ;
            // Candles go to the wall nearest the reliquary.
            int candleWall = -1; float nearest = float.MaxValue;
            var chestAt = new Vector3(centre(chestX), 0f, centre(chestZ));
            for (int i = 0; i < walls.Count; i++)
            {
                float d = (walls[i].At(.6f, 0f) - chestAt).sqrMagnitude;
                if (d < nearest - .001f) { nearest = d; candleWall = i; }
            }
            int tombs = 0, bones = 0; bool ossuary = false;
            for (int i = 0; i < walls.Count; i++)
            {
                var wall = walls[i];
                if (!dressed || !PassiveArtVisuals.Has("VaultNiche") && !PassiveArtVisuals.Has("DungeonWallD") && !PassiveArtVisuals.Has("DungeonWallC"))
                    VaultNicheFallback(root, wall);
                if (i == candleWall) { VaultCandles(root, wall); continue; }
                bool chestTile = wall.X == chestX && wall.Z == chestZ;
                float slide = ((wall.Roll >> 8) % 1000u) / 999f * 1.6f - .8f;
                if (!chestTile && tombs < 3 && (tombs <= bones || ossuary)) { VaultTomb(root, wall, tombs); tombs++; }
                else if (!chestTile && !ossuary && tombs > 0) { VaultOssuary(root, wall, slide); ossuary = true; }
                else { VaultBones(root, wall, slide, bones); bones++; }
            }
        }

        private void VaultTomb(Transform root, ChamberWall wall, int index)
        {
            // A chest tomb along the wall, its long side to the room.
            Vector3 at = wall.At(.95f, 0f);
            string label = "Dungeon_Vault_Tomb_" + index;
            if (ChamberArt(root, label, "VaultTomb", at, wall.Yaw) != null) return;
            Quaternion turn = Quaternion.Euler(0f, wall.Yaw, 0f);
            ChamberPiece(root, PrimitiveType.Cube, label, at + Vector3.up * .36f, new Vector3(2.2f, .72f, 1.0f), TombTone, turn, true, 1.8f);
            ChamberPiece(root, PrimitiveType.Cube, label + "_Lid", at + Vector3.up * .79f, new Vector3(2.36f, .14f, 1.14f), TombTone * 1.08f, turn, true, 1.8f);
            ChamberPiece(root, PrimitiveType.Cube, label + "_Effigy", at + Vector3.up * .92f, new Vector3(1.5f, .12f, .42f), TombTone * .92f, turn, true, 1.2f);
        }

        private void VaultOssuary(Transform root, ChamberWall wall, float slide)
        {
            Vector3 at = wall.At(.55f, Mathf.Sign(slide == 0f ? 1f : slide) * 1.2f);
            if (ChamberArt(root, "Dungeon_Vault_Ossuary", "VaultOssuary", at, wall.Yaw) != null) return;
            if (ChamberArt(root, "Dungeon_Vault_Ossuary", "DungeonProp7", at, wall.Yaw) != null) return;
            // A weathered pillar stub with skulls set into it.
            ChamberPiece(root, PrimitiveType.Cylinder, "Dungeon_Vault_Ossuary", at + Vector3.up * .9f, new Vector3(.7f, .9f, .7f), TombTone * .85f, Quaternion.identity, true, 1.4f);
            for (int i = 0; i < 3; i++)
                ChamberPiece(root, PrimitiveType.Sphere, "Dungeon_Vault_Ossuary_Skull", at + wall.Inward * .33f + wall.Along * ((i - 1) * .22f) + Vector3.up * (.6f + i % 2 * .5f),
                    Vector3.one * .19f, BoneTone, Quaternion.identity);
        }

        private void VaultBones(Transform root, ChamberWall wall, float slide, int index)
        {
            Vector3 at = wall.At(.8f, slide);
            string key = index % 3 == 0 ? "DungeonProp5" : index % 3 == 1 ? "DungeonProp0" : "DungeonProp1";
            if (ChamberArt(root, "Dungeon_Vault_Bones_" + index, key, at, CryptDungeonDressing.PropYaw(wall.Side, wall.Roll)) != null) return;
            ChamberPiece(root, PrimitiveType.Sphere, "Dungeon_Vault_Bones_" + index, at + Vector3.up * .1f, Vector3.one * .2f, BoneTone, Quaternion.identity);
            for (int i = 0; i < 3; i++)
                ChamberPiece(root, PrimitiveType.Cylinder, "Dungeon_Vault_Bone", at + wall.Along * ((i - 1) * .25f) + wall.Inward * .2f + Vector3.up * .04f,
                    new Vector3(.05f, .24f, .05f), BoneTone, Quaternion.Euler(90f, wall.Yaw + i * 37f + (wall.Roll % 40u), 0f));
        }

        private void VaultCandles(Transform root, ChamberWall wall)
        {
            Vector3 at = wall.At(.6f, 0f);
            var art = ChamberArt(root, "Dungeon_Vault_Candles", "VaultCandles", at, wall.Yaw) ?? ChamberArt(root, "Dungeon_Vault_Candles", "DungeonProp3", at, wall.Yaw);
            if (art != null) DungeonFlames(art);
            else
                for (int i = 0; i < 3; i++)
                    ChamberPiece(root, PrimitiveType.Cylinder, "Dungeon_Vault_Candles", at + wall.Along * ((i - 1) * .2f) + Vector3.up * (.12f + i % 2 * .05f),
                        new Vector3(.08f, .12f + i % 2 * .05f, .08f), WaxTone, Quaternion.identity);
            // Faint candle light: one small point light without shadows; it takes part in the crypt's closest-light budget.
            var glow = new GameObject(VaultCandleLight);
            glow.transform.SetParent(root, false);
            glow.transform.position = at + wall.Inward * .2f + Vector3.up * .8f;
            var light = glow.AddComponent<Light>();
            light.type = LightType.Point; light.color = new Color(1f, .62f, .32f); light.intensity = 2.2f; light.range = 5f;
            light.shadows = LightShadows.None;
            _dungeonLights.Add(light);
        }

        private static void VaultNicheFallback(Transform root, ChamberWall wall)
        {
            // Without the crypt art: two dark recesses in the wall with a skull in the lower one.
            for (int row = 0; row < 2; row++)
                ChamberPiece(root, PrimitiveType.Cube, "Dungeon_Vault_Niche", wall.At(.2f, 0f) + Vector3.up * (.75f + row * .95f), new Vector3(1.4f, .7f, .06f),
                    new Color(.06f, .06f, .07f), Quaternion.Euler(0f, wall.Yaw, 0f));
            ChamberPiece(root, PrimitiveType.Sphere, "Dungeon_Vault_Niche_Skull", wall.At(.3f, .2f) + Vector3.up * .7f, Vector3.one * .2f, BoneTone, Quaternion.identity);
        }

        /// <summary>
        /// The vault's reliquary: the crypt's ornamented treasure chest, raised on a stone plinth. Without that art a heavier
        /// box with three gilded bands and a gilded lid rim stands in.
        /// </summary>
        private void PlaceVaultReliquary(int index, Vector3 floor)
        {
            // Dark stone like the masonry around it (photo review 2026-12-07: a pale block glared).
            var plinth = ChapterShape(PrimitiveType.Cube, "Dungeon_Vault_Plinth", floor + Vector3.up * .13f, new Vector3(1.8f, .26f, 1.2f), PlinthTone);
            var plinthCollider = plinth.GetComponent<Collider>(); if (plinthCollider != null) plinthCollider.enabled = false;
            ChamberSurface(plinth.GetComponent<Renderer>(), "StoneMasonry", new Color(.30f, .31f, .34f), 1.2f);
            var raised = floor + Vector3.up * .26f;
            if (PlaceTreasureChest(index, raised))
            {
                // The chest is the last scenery added: make it heavier on its plinth.
                _chapterScenery[_chapterScenery.Count - 1].localScale = Vector3.one * 1.15f;
                return;
            }
            var at = raised + Vector3.up * .38f;
            _dungeonOpenAngles[index] = -65f;
            var gold = new Color(.72f, .55f, .24f);
            ChapterShape(PrimitiveType.Cube, "Dungeon_Chest_" + index, at, new Vector3(1.45f, .76f, .92f), new Color(.24f, .14f, .08f), "AshCrate");
            _dungeonLids[index] = ChapterShape(PrimitiveType.Cube, "Dungeon_Chest_Lid_" + index, at + Vector3.up * .48f, new Vector3(1.56f, .22f, 1.02f), new Color(.30f, .18f, .09f), "MillWood");
            for (int band = -1; band <= 1; band++)
                ChapterShape(PrimitiveType.Cube, "Dungeon_Reliquary_Trim", at + new Vector3(band * .5f, .02f, 0f), new Vector3(.1f, .8f, .96f), gold);
            ChapterShape(PrimitiveType.Cube, "Dungeon_Reliquary_Trim", at + new Vector3(0f, .37f, 0f), new Vector3(1.5f, .05f, .96f), gold);
        }
    }
}
