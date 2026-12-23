using AreArpg.Core;
using AshenCrypt.WorldForge.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// "Burg innen" (owner decision of 10 December 2026): the castle of Immergrün is a scene of its own behind the castle gate.
    /// Inside, the city's tiles are not shown; the castle's private art (Resources/ARE/Visuals/ImmergruenBurg) stands in the
    /// Core's own coordinates of the castle map. Like the city, art and walk map belong to one bake: the art's manifest names
    /// the map's hash, and without a match the gate stays a wall. Presentation only.
    /// </summary>
    public sealed partial class ArenaRuntime
    {
        internal const string ImmergruenCastleArtRoot = "ARE/Visuals/ImmergruenBurg/";

        /// <summary>The castle art's manifest names the walk map it was baked with ("map HASH").</summary>
        public static bool ImmergruenCastleManifestMatches(string manifest, ulong mapHash)
        {
            if (string.IsNullOrEmpty(manifest)) return false;
            foreach (string raw in manifest.Split('\n'))
                if (raw.Trim() == "map " + mapHash.ToString("X16")) return true;
            return false;
        }

        /// <summary>The castle joins a catalog that has the city, as the published bake with art of the same bake.</summary>
        public static JourneyMapCatalog WithImmergruenCastle(JourneyMapCatalog catalog, ForgedWorldMap castle, string manifest) =>
            catalog?.City != null && ImmergruenCastle.IsPublished(castle) && ImmergruenCastleManifestMatches(manifest, castle.ContentHash)
                ? catalog.WithCastle(castle) : catalog;

        private static JourneyMapCatalog LoadImmergruenCastle(JourneyMapCatalog catalog)
        {
            var asset = Resources.Load<TextAsset>("ARE/JourneyMaps/" + ImmergruenCastle.MapAsset);
            if (catalog?.City == null || asset == null) return catalog;
            var manifest = Resources.Load<TextAsset>(ImmergruenCastleArtRoot + "manifest");
            return WithImmergruenCastleBytes(catalog, asset.bytes, manifest != null ? manifest.text : null);
        }

        /// <summary>A corrupt optional castle bake must not disable the otherwise valid journey catalog.</summary>
        public static JourneyMapCatalog WithImmergruenCastleBytes(JourneyMapCatalog catalog, byte[] bytes, string manifest)
        {
            if (catalog?.City == null || bytes == null) return catalog;
            try { return WithImmergruenCastle(catalog, ForgedWorldMap.FromBytes(bytes), manifest); }
            catch (System.FormatException ex)
            {
                Debug.LogWarning("Immergrün optional castle map ignored: " + ex.Message);
                return catalog;
            }
        }

        private void BuildImmergruenCastleScenery()
        {
            // Indoors: stone light and no city haze; the daylight of Immergrün falls in from its sky.
            RenderSettings.ambientLight = new Color(.44f, .42f, .40f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.16f, .15f, .14f); RenderSettings.fogDensity = .004f;
            var root = new GameObject("Immergruen_Burg").transform;
            _chapterScenery.Add(root);
            ReportNeuroArt("Burg innen", PassiveArtVisuals.TryBind(root, "ImmergruenBurg/Hall"));
            var hall = (ImmergruenLayout)_game.JourneyGeometry;
            var throne = hall.Map.FindPoi("throne");
            if (throne != null)
            {
                float x = throne.Xmm / 1000f, z = throne.Zmm / 1000f;
                var seat = new GameObject("Immergruen_KingOnThrone").transform;
                // The king looks down the hall towards its arrival.
                var toArrival = new Vector3(hall.ReturnX / 1000f - x, 0f, hall.ReturnZ / 1000f - z);
                seat.SetPositionAndRotation(new Vector3(x, GroundHeight(x, z), z),
                    toArrival.sqrMagnitude > .01f ? Quaternion.LookRotation(toArrival) : Quaternion.identity);
                _chapterScenery.Add(seat);
                ReportNeuroArt("König auf dem Thron", PassiveArtVisuals.TryBind(seat, "ImmergruenKingEnthroned"));
            }
            WoodlandPortal("Zur Stadt", hall.ReturnX / 1000f, hall.ReturnZ / 1000f);
        }
    }
}
