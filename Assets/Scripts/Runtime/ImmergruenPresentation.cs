using System.Collections.Generic;
using AreArpg.Core;
using AshenCrypt.WorldForge.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// Immergrün's projection (owner order of 9 December 2026). The city is private art baked from the purchased Medieval Kingdom
    /// pack into 64 m tiles (Resources/ARE/Visuals/Immergruen); only the tiles near the hero are instantiated. The art and the
    /// Core's walk map belong to one bake: the art's manifest names the map's hash, and without a match the long road stays
    /// closed. Collision stays the Core's; the camera gets columns of tall city geometry as occluders. Presentation only.
    /// </summary>
    public sealed partial class ArenaRuntime
    {
        /// <summary>The pack's scene world sits this far from the Core's local coordinates (Core = scene world - (8, 136) m).</summary>
        internal static readonly Vector3 ImmergruenArtOffset = new Vector3(-8f, 0f, -136f);
        internal const string ImmergruenArtRoot = "ARE/Visuals/Immergruen/";
        internal const int ImmergruenTileCount = 8;
        internal const float ImmergruenTileSize = 64f, ImmergruenTileOriginX = -248f, ImmergruenTileOriginZ = -120f;
        /// <summary>Tiles closer than this (to their edge) are shown; farther than <see cref="ImmergruenHideMetres"/> they are hidden, beyond <see cref="ImmergruenDropMetres"/> released.</summary>
        internal const float ImmergruenShowMetres = 80f, ImmergruenHideMetres = 104f, ImmergruenDropMetres = 168f;
        /// <summary>Occluder columns within this distance of the hero reach the camera.</summary>
        internal const float ImmergruenOccluderMetres = 28f;

        private Transform _immergruenRoot;
        private readonly Dictionary<int, Transform> _immergruenTiles = new Dictionary<int, Transform>();
        private float _immergruenNextStream, _immergruenNextUnload;
        private Vector2 _immergruenOccluderCentre = new Vector2(float.MaxValue, float.MaxValue);
        private static Bounds[] _immergruenOccluders;

        /// <summary>True when the private art is a bake of exactly this walk map.</summary>
        internal static bool ImmergruenArtMatches(ForgedWorldMap map)
        {
            if (map == null) return false;
            var manifest = Resources.Load<TextAsset>(ImmergruenArtRoot + "manifest");
            return manifest != null && ImmergruenManifestMatches(manifest.text, map.ContentHash);
        }

        /// <summary>The manifest's "map &lt;hash&gt;" line names the bake; "tiles &lt;n&gt;" must cover the whole city.</summary>
        internal static bool ImmergruenManifestMatches(string manifest, ulong mapHash)
        {
            if (string.IsNullOrEmpty(manifest)) return false;
            bool map = false, tiles = false;
            foreach (string raw in manifest.Split('\n'))
            {
                string line = raw.Trim();
                if (line == "map " + mapHash.ToString("X16")) map = true;
                if (line == "tiles " + (ImmergruenTileCount * ImmergruenTileCount)) tiles = true;
            }
            return map && tiles;
        }

        /// <summary>The city map joins the catalog only when it is the published bake and its art is present.</summary>
        private static JourneyMapCatalog WithImmergruen(JourneyMapCatalog catalog)
        {
            var asset = Resources.Load<TextAsset>("ARE/JourneyMaps/" + ImmergruenLayout.MapAsset);
            if (catalog == null || asset == null) return catalog;
            var map = ForgedWorldMap.FromBytes(asset.bytes);
            return ImmergruenLayout.IsPublished(map) && ImmergruenArtMatches(map) ? catalog.WithCity(map) : catalog;
        }

        private void BuildImmergruenScenery()
        {
            RenderSettings.ambientLight = new Color(.47f, .49f, .52f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.58f, .63f, .69f); RenderSettings.fogDensity = .0145f;
            _immergruenRoot = new GameObject("Immergruen_City").transform;
            _immergruenRoot.position = ImmergruenArtOffset;
            _chapterScenery.Add(_immergruenRoot);
            _immergruenTiles.Clear();
            _immergruenNextStream = 0f;
            _immergruenOccluderCentre = new Vector2(float.MaxValue, float.MaxValue);
            var water = new GameObject("Immergruen_Water").transform; water.SetParent(_immergruenRoot, false);
            PassiveArtVisuals.TryBind(water, "Immergruen/Water");
            var map = (ImmergruenLayout)_game.JourneyGeometry;
            var throne = map.Map.FindPoi("throne");
            if (throne != null)
            {
                float x = throne.Xmm / 1000f, z = throne.Zmm / 1000f;
                var seat = new GameObject("Immergruen_KingOnThrone").transform;
                seat.SetPositionAndRotation(new Vector3(x, GroundHeight(x, z), z), Quaternion.Euler(0f, ImmergruenThroneYaw, 0f));
                _chapterScenery.Add(seat);
                ReportNeuroArt("König auf dem Thron", PassiveArtVisuals.TryBind(seat, "ImmergruenKingEnthroned"));
            }
            WoodlandPortal("Lange Straße zum Waldweg", map.ReturnX / 1000f, map.ReturnZ / 1000f);
            StreamImmergruen(true);
        }

        private TextMesh _onwardSign;
        private string OnwardSignText() => !_game.LongRoadToImmergruen ? "Weg zum nächsten Handelsposten" :
            _game.CityGateOpen ? "Lange Straße nach Immergrün" : "Lange Straße nach Immergrün\nDie Tore sind bis zum Morgen geschlossen";

        /// <summary>The sign at the road's end tells when Immergrün's gate is shut for the night.</summary>
        private void UpdateOnwardSign()
        {
            if (_game.InImmergruen || _game.InJourneyCave || !_game.LongRoadToImmergruen) return;
            if (_onwardSign == null) { var t = GameObject.Find("Journey_Onward_Sign"); if (t != null) _onwardSign = t.GetComponent<TextMesh>(); }
            if (_onwardSign != null) { string text = OnwardSignText(); if (_onwardSign.text != text) _onwardSign.text = text; }
        }

        /// <summary>The king faces down the hall, his back to its end wall (the hall is turned with the keep).</summary>
        internal const float ImmergruenThroneYaw = 225f;

        private void UpdateImmergruenPresentation()
        {
            if (!_game.InImmergruen || _immergruenRoot == null) return;
            if (Time.unscaledTime >= _immergruenNextStream) StreamImmergruen(false);
        }

        /// <summary>Shows the tiles near the hero, hides the far ones and releases the farthest; refreshes the camera's occluders.</summary>
        private void StreamImmergruen(bool force)
        {
            _immergruenNextStream = Time.unscaledTime + .5f;
            Vector3 hero = _hero != null ? _hero.position : new Vector3(_game.PlayerXmm / 1000f, 0f, _game.PlayerZmm / 1000f);
            Vector3 local = hero - ImmergruenArtOffset;
            bool released = false;
            for (int tz = 0; tz < ImmergruenTileCount; tz++)
                for (int tx = 0; tx < ImmergruenTileCount; tx++)
                {
                    float distance = ImmergruenTileDistance(local.x, local.z, tx, tz);
                    int key = tz * ImmergruenTileCount + tx;
                    _immergruenTiles.TryGetValue(key, out var tile);
                    if (distance <= ImmergruenShowMetres)
                    {
                        if (tile == null)
                        {
                            tile = new GameObject("Immergruen_Tile_" + tx + "_" + tz).transform;
                            tile.SetParent(_immergruenRoot, false);
                            tile.localPosition = new Vector3(ImmergruenTileOriginX + (tx + .5f) * ImmergruenTileSize, 0f, ImmergruenTileOriginZ + (tz + .5f) * ImmergruenTileSize);
                            ReportNeuroArt("Immergrün-Kachel " + tx + "_" + tz, PassiveArtVisuals.TryBind(tile, "Immergruen/Tile_" + tx + "_" + tz));
                            _immergruenTiles[key] = tile;
                        }
                        else if (!tile.gameObject.activeSelf) tile.gameObject.SetActive(true);
                    }
                    else if (tile != null && distance > ImmergruenDropMetres)
                    {
                        Destroy(tile.gameObject); _immergruenTiles.Remove(key); released = true;
                    }
                    else if (tile != null && distance > ImmergruenHideMetres && tile.gameObject.activeSelf) tile.gameObject.SetActive(false);
                }
            if (released && Time.unscaledTime >= _immergruenNextUnload)
            {
                _immergruenNextUnload = Time.unscaledTime + 20f;
                Resources.UnloadUnusedAssets();
            }
            var centre = new Vector2(hero.x, hero.z);
            if (force || (centre - _immergruenOccluderCentre).sqrMagnitude > 6f * 6f)
            {
                _immergruenOccluderCentre = centre;
                RefreshCameraOccluders();
            }
        }

        /// <summary>Distance in metres from a scene-world point to a tile's square (0 inside it).</summary>
        internal static float ImmergruenTileDistance(float x, float z, int tx, int tz)
        {
            float x0 = ImmergruenTileOriginX + tx * ImmergruenTileSize, z0 = ImmergruenTileOriginZ + tz * ImmergruenTileSize;
            float dx = Mathf.Max(0f, Mathf.Max(x0 - x, x - (x0 + ImmergruenTileSize)));
            float dz = Mathf.Max(0f, Mathf.Max(z0 - z, z - (z0 + ImmergruenTileSize)));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Columns of tall city geometry near the hero, for the chase camera (Core-local metres, as the hero).</summary>
        private void AddImmergruenOccluders(List<Bounds> boxes)
        {
            if (_immergruenOccluders == null)
            {
                var asset = Resources.Load<TextAsset>(ImmergruenArtRoot + "occluders");
                _immergruenOccluders = asset == null ? new Bounds[0] : ReadImmergruenOccluders(asset.bytes);
            }
            Vector2 centre = _immergruenOccluderCentre;
            float reach = ImmergruenOccluderMetres * ImmergruenOccluderMetres;
            foreach (var box in _immergruenOccluders)
            {
                float dx = Mathf.Max(0f, Mathf.Abs(box.center.x - centre.x) - box.extents.x), dz = Mathf.Max(0f, Mathf.Abs(box.center.z - centre.y) - box.extents.z);
                if (dx * dx + dz * dz <= reach) boxes.Add(box);
            }
        }

        /// <summary>
        /// "IOCC" 1, count, then per column six little-endian int16: x0, z0, x1, z1 in half metres (Core local) and y0, y1 in
        /// centimetres. Malformed data yields no occluders rather than wrong ones.
        /// </summary>
        internal static Bounds[] ReadImmergruenOccluders(byte[] data)
        {
            if (data == null || data.Length < 12 || data[0] != 'I' || data[1] != 'O' || data[2] != 'C' || data[3] != 'C' || System.BitConverter.ToInt32(data, 4) != 1) return new Bounds[0];
            int count = System.BitConverter.ToInt32(data, 8);
            if (count < 0 || data.Length != 12 + count * 12L) return new Bounds[0];
            var boxes = new Bounds[count];
            for (int i = 0; i < count; i++)
            {
                int o = 12 + i * 12;
                float x0 = System.BitConverter.ToInt16(data, o) * .5f, z0 = System.BitConverter.ToInt16(data, o + 2) * .5f;
                float x1 = System.BitConverter.ToInt16(data, o + 4) * .5f, z1 = System.BitConverter.ToInt16(data, o + 6) * .5f;
                float y0 = System.BitConverter.ToInt16(data, o + 8) * .01f, y1 = System.BitConverter.ToInt16(data, o + 10) * .01f;
                if (x1 <= x0 || z1 <= z0 || y1 <= y0) return new Bounds[0];
                var min = new Vector3(x0, y0, z0); var max = new Vector3(x1, y1, z1);
                boxes[i] = new Bounds((min + max) * .5f, max - min);
            }
            return boxes;
        }
    }
}
