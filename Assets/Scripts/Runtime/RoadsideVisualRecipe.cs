using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using AreArpg.Core;
using AshenCrypt.WorldForge.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>A bounded, passive roadside dressing derived once per layout/condition change.</summary>
    public static class RoadsideVisualRecipe
    {
        public const int Revision = 1;

        [Serializable]
        public sealed class Piece
        {
            public string id, key;
            public int xmm, zmm, yaw, scalePermille;
        }

        [Serializable]
        public sealed class Overlay
        {
            public string area, state, inputDigest, overlayDigest, layoutDigest, paletteDigest, mapHash;
            public int revision, recipeRevision, seed;
            public Piece[] pieces;
            public string[] rejected;
        }

        // Relative to each site's existing, reviewed dressing socket, never across the whole area.
        private static readonly int[] SlotX = { 0, 1300, -1300, 0, 2000, -2000, 0, 1400, -1400 };
        private static readonly int[] SlotZ = { 0, 1800, 1800, 2900, 2800, 2800, -1600, -1200, -1200 };
        private const int SurfaceMarginMm = 300;

        public static string MapKey(string area)
        {
            switch (area)
            {
                case "muehle": return RegionNetwork.AlteMuehle;
                case "aschestrasse": return RegionNetwork.Aschenstrasse;
                default: throw new ArgumentException("Nicht unterstützter Gebietsbauplan.");
            }
        }

        public static int AuthoredSeed(string area)
        {
            switch (area)
            {
                case "aschestrasse": return 842012;
                case "muehle": return 842013;
                default: throw new ArgumentException("Unbekannter Gebiets-Seed.");
            }
        }

        public static ForgedWorldMap LoadMap(string area)
        {
            var bytes = Resources.Load<TextAsset>("ARE/RegionalMaps/" + MapKey(area));
            return bytes == null ? null : ForgedWorldMap.FromBytes(bytes.bytes);
        }

        public static void Place(Overlay overlay, Action<string,float,float,float,float> place)
        {
            foreach (var piece in overlay.pieces)
                place(piece.key, piece.xmm * .001f, piece.zmm * .001f, piece.yaw, piece.scalePermille * .001f);
        }

        public static Overlay Bake(BuildLayoutData layout, ForgedWorldMap map, SiteAppearance state, bool reduced, int seed)
        {
            if (layout == null || !BorderlandArt.TryRoadsideSocket(layout.area, out var socket))
                throw new ArgumentException("Für diesen Bauplan fehlen freigegebene Standortanker.");
            string layoutError = BuildLayoutRules.Validate(layout, layout.area);
            if (layoutError != null) throw new ArgumentException(layoutError);
            if (map == null || map.WidthMm != 256000 || map.DepthMm != 256000)
                throw new ArgumentException("Regionalkarte fehlt oder hat unpassende Maße.");
            foreach (string anchor in new[]{"arrival", "onward", "centre", "west", "east"})
                if (map.FindPoi(anchor) == null) throw new ArgumentException("Fehlender WorldForge-Anker: " + anchor);

            var pieces = new List<Piece>(2);
            var rejected = new List<string>();
            // Quantized layout and reviewed catalog properties are part of the derivation, even when no piece fits.
            var canonical = layout.Clone();
            canonical.pieces.Sort((a,b) => string.CompareOrdinal(a.id,b.id));
            var palette = new StringBuilder("ashen.roadside.palette.v1");
            var output = new Overlay { area = layout.area, revision = layout.revision, recipeRevision = Revision,
                mapHash = map.ContentHash.ToString("X16"), state = state.ToString(), seed = seed,
                layoutDigest = Digest(BuildLayoutRules.ToJson(canonical)) };

            var blocked = new List<(int x,int z,int radius)>();
            foreach (var piece in canonical.pieces)
            {
                var catalog = BuildCatalog.Find(piece.key);
                float width = catalog.Kind == BuildKind.Surface ? piece.w : catalog.Width * piece.scale;
                float depth = catalog.Kind == BuildKind.Surface ? piece.d : catalog.Depth * piece.scale;
                int radius = Circumradius(width, depth);
                palette.Append('/').Append(piece.key).Append('/').Append(radius.ToString(System.Globalization.CultureInfo.InvariantCulture));
                blocked.Add((Mm(piece.x), Mm(piece.z), radius));
            }
            int ordinal = 0;
            BorderlandArt.ConditionPieces(state, socket, reduced, (key, sx, sz, yaw, scale) =>
            {
                ordinal++;
                var entry = BuildCatalog.Find(key);
                var visual = entry == null || !entry.Regional ? null : BorderlandArt.LoadVisual(key);
                palette.Append('/').Append(key).Append(visual == null ? "/missing" : "/available");
                if (visual == null) { rejected.Add(key + ":missing-approved-art"); return; }
                int radius = Circumradius(entry.Width * scale, entry.Depth * scale);
                palette.Append('/').Append(radius.ToString(System.Globalization.CultureInfo.InvariantCulture));
                uint mix = unchecked((uint)seed * 16777619u ^ (uint)map.ContentHash ^ (uint)ordinal);
                int start = (int)(mix % (uint)SlotX.Length);
                for (int i = 0; i < SlotX.Length; i++)
                {
                    int slot = (start + i) % SlotX.Length;
                    int x = Mm(sx) + SlotX[slot], z = Mm(sz) + SlotZ[slot];
                    string rejection = Rejection(layout.area, map, blocked, x, z, radius);
                    if (rejection != null)
                    {
                        rejected.Add(key + "/" + slot.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + rejection);
                        continue;
                    }
                    pieces.Add(new Piece { id = "roadside/" + (ordinal == 1 ? "primary" : "detail"),
                        key = key, xmm = x, zmm = z, yaw = (int)yaw, scalePermille = Mm(scale) });
                    blocked.Add((x,z,radius));
                    return;
                }
            });
            output.paletteDigest = Digest(palette.ToString());
            output.inputDigest = Digest(JsonUtility.ToJson(output) + (reduced ? "/reduced" : "/full"));
            output.pieces = pieces.ToArray();
            output.rejected = rejected.ToArray();
            output.overlayDigest = Digest(JsonUtility.ToJson(output));
            return output;
        }

        private static int Mm(float metres) => Mathf.RoundToInt(metres * 1000f);
        private static int Circumradius(float width, float depth) =>
            Mathf.CeilToInt(500f * Mathf.Sqrt(width * width + depth * depth));

        private static string Rejection(string area, ForgedWorldMap map, List<(int x,int z,int radius)> blocked,
            int x, int z, int radius)
        {
            int buffer = radius + SurfaceMarginMm;
            if (!map.CanStand(x, z, buffer)) return "map-clearance";
            if (Math.Abs(map.HeightMm(x+buffer,z)-map.HeightMm(x-buffer,z)) > buffer ||
                Math.Abs(map.HeightMm(x,z+buffer)-map.HeightMm(x,z-buffer)) > buffer) return "slope";
            bool Near(long px, long pz, long margin)
            {
                long dx = px-x, dz = pz-z, r = margin+buffer;
                return dx*dx + dz*dz <= r*r;
            }
            foreach (var poi in map.Pois)
                if (Near(poi.Xmm,poi.Zmm,poi.RadiusMm)) return "worldforge-anchor";
            // Both story regions use the authored central route and the same two passage centers.
            if (Math.Abs(x) <= 1800 + buffer ||
                Near(ArenaSimulation.PassageXmm,ArenaSimulation.PassageZmm,ArenaSimulation.PassageRadiusMm) ||
                Near(0,ArenaSimulation.ReturnPassageZmm,ArenaSimulation.PassageRadiusMm)) return "story-route";
            if (area == "aschestrasse" && Near(ArenaSimulation.AshRoadBandageXmm,ArenaSimulation.AshRoadBandageZmm,
                ArenaSimulation.NpcInteractionRadiusMm)) return "trail";
            if (area == "muehle")
            {
                if (Near(ArenaSimulation.MillShortcutXmm,ArenaSimulation.MillShortcutZmm,ArenaSimulation.PassageRadiusMm)) return "shortcut";
                foreach (int dx in new[]{-buffer,0,buffer})
                    foreach (int dz in new[]{-buffer,0,buffer})
                        if (!ArenaSimulation.CanStandInHungerRegion(4,x+dx,z+dz)) return "mill-geometry";
            }
            foreach (var item in blocked)
                if (Near(item.x,item.z,item.radius)) return "occupied";
            return null;
        }

        private static string Digest(string value)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "").ToLowerInvariant();
        }
    }
}
