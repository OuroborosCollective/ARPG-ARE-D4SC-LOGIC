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
        internal const float ImmergruenShowMetres = 64f, ImmergruenHideMetres = 88f, ImmergruenDropMetres = 152f;
        /// <summary>Occluder columns within this distance of the hero reach the camera.</summary>
        internal const float ImmergruenOccluderMetres = 28f;
        /// <summary>
        /// Mesh LOD and shadows by a tile's distance (Wolfram, 2026-12-10): with every shown tile at LOD0 the worst place in the
        /// city keeps 4,881,729 triangles within the old hide distance of 104 m. Full detail and shadows only within 16 m, LOD1
        /// beyond, and tiles hidden beyond 88 m bring it to 2,358,186 (48 %). The coarser levels are not used: a whole tile
        /// simplified that far tears visibly (shards against the sky). The fog (density .02) lets through 90 %, 19 % and 5 %
        /// at 16, 64 and 88 m, so the edge of the shown city lies in the haze.
        /// </summary>
        internal const float ImmergruenNearMetres = 16f;
        internal static int ImmergruenTileLod(float distance) => distance <= ImmergruenNearMetres ? 0 : 1;

        private Transform _immergruenRoot;
        private readonly Dictionary<int, Transform> _immergruenTiles = new Dictionary<int, Transform>();
        private readonly Dictionary<int, int> _immergruenTileLod = new Dictionary<int, int>();
        private float _immergruenNextStream, _immergruenNextUnload;
        private bool _immergruenHaze;
        private Color _immergruenKeptBackground;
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
            return ImmergruenLayout.IsPublished(map) && ImmergruenArtMatches(map) ? LoadImmergruenCastle(catalog.WithCity(map)) : catalog;
        }

        private void BuildImmergruenScenery()
        {
            RenderSettings.ambientLight = new Color(.47f, .49f, .52f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.58f, .63f, .69f); RenderSettings.fogDensity = .02f;
            _immergruenRoot = new GameObject("Immergruen_City").transform;
            _immergruenRoot.position = ImmergruenArtOffset;
            _chapterScenery.Add(_immergruenRoot);
            _immergruenTiles.Clear(); _immergruenTileLod.Clear();
            _immergruenNextStream = 0f;
            _immergruenOccluderCentre = new Vector2(float.MaxValue, float.MaxValue);
            var water = new GameObject("Immergruen_Water").transform; water.SetParent(_immergruenRoot, false);
            PassiveArtVisuals.TryBind(water, "Immergruen/Water");
            var map = (ImmergruenLayout)_game.JourneyGeometry;
            var throne = map.Map.FindPoi("throne");
            // With the castle as a scene of its own the king sits in there, not in the streets.
            if (throne != null && _journeyMaps?.Castle == null)
            {
                float x = throne.Xmm / 1000f, z = throne.Zmm / 1000f;
                var seat = new GameObject("Immergruen_KingOnThrone").transform;
                seat.SetPositionAndRotation(new Vector3(x, GroundHeight(x, z), z), Quaternion.Euler(0f, ImmergruenThroneYaw, 0f));
                _chapterScenery.Add(seat);
                ReportNeuroArt("König auf dem Thron", PassiveArtVisuals.TryBind(seat, "ImmergruenKingEnthroned"));
            }
            WoodlandPortal("Lange Straße zum Waldweg", map.ReturnX / 1000f, map.ReturnZ / 1000f);
            // The castle gate is a way in once the castle has its own published scene (owner 2026-12-10).
            if (_journeyMaps?.Castle != null && map.HasGate) WoodlandPortal("Burgtor", map.GateX / 1000f, map.GateZ / 1000f);
            StreamImmergruen(true);
        }

        private TextMesh _onwardSign;
        private string OnwardSignText() => UiText.T(OnwardSignText(_game.LongRoadToImmergruen, _game.CityGateOpen));
        /// <summary>The road's end names Immergrün; while the city is not in the game yet (Play 1.0.3, owner 2026-12-10: it is
        /// rebuilt green first) the sign says it opens soon.</summary>
        internal static string OnwardSignText(bool longRoadOpen, bool gateOpen) => !longRoadOpen ? "Lange Straße nach Immergrün\nBald geöffnet" :
            gateOpen ? "Lange Straße nach Immergrün" : "Lange Straße nach Immergrün\nDie Tore sind bis zum Morgen geschlossen";

        /// <summary>The sign at the road's end tells when Immergrün's gate is shut for the night.</summary>
        private void UpdateOnwardSign()
        {
            if (_game.InImmergruen || _game.InJourneyCave) return;
            if (_onwardSign == null) { var t = GameObject.Find("Journey_Onward_Sign"); if (t != null) _onwardSign = t.GetComponent<TextMesh>(); }
            if (_onwardSign != null) { string text = OnwardSignText(); if (_onwardSign.text != text) _onwardSign.text = text; }
        }

        /// <summary>
        /// Immergrün is the only place in the world with a day and a change of day and night (owner 2026-12-10); everywhere
        /// else lies the Dauernacht. The sun is highest at noon (phase 0) and touches the horizon exactly when the night starts
        /// (the Torschluss bells) and when it ends. Wolfram 2026-12-10: 60 (cos 2πt + ½) / 1.5 degrees, noon 60°, midnight -20°.
        /// </summary>
        internal static float ImmergruenSunElevationDegrees(ulong phase)
        {
            float t = (phase % WorldSkyClock.TicksPerDay) / (float)WorldSkyClock.TicksPerDay;
            return 60f * (Mathf.Cos(2f * Mathf.PI * t) + .5f) / 1.5f;
        }

        /// <summary>1 by day, 0 by night; dusk and dawn over the sun's last 12 degrees (about 74 s of real time).</summary>
        internal static float ImmergruenDaylight(ulong phase) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(ImmergruenSunElevationDegrees(phase) / 12f));

        /// <summary>
        /// Immergrün's sky over the Dauernacht set by <see cref="RefreshWorldSky"/>: in the city the whole sky, the sun and the
        /// haze follow the city's day; on the journey road with the long road open, only a patch of sky ahead (where the road
        /// leads) shows the sun breaking through above the kingdom, and only while it is day there (owner 2026-12-10).
        /// </summary>
        private void ApplyImmergruenSky(ulong phase, bool reduced, Vector3 moon)
        {
            float day = ImmergruenDaylight(phase);
            bool city = _game.InImmergruen;
            bool road = ImmergruenOnTheLongRoad;
            // Seen from outside (owner 2026-12-10): the sun as high as the moon, opposite it, in a tear in the starry sky.
            _immergruenOutsideSun = ImmergruenSunFromMoon(moon);
            _immergruenOutsideDay = road ? day : 0f;
            if (_worldSkyMaterial != null)
            {
                _worldSkyMaterial.SetFloat("_Daylight", city ? day : 0f);
                _worldSkyMaterial.SetFloat("_SunTear", road ? day : 0f);
                _worldSkyMaterial.SetFloat("_SunBeam", road ? day : 0f);
            }
            if (!city && !road) return;
            float t = (phase % WorldSkyClock.TicksPerDay) / (float)WorldSkyClock.TicksPerDay;
            float elevation = Mathf.Max(ImmergruenSunElevationDegrees(phase), 2f) * Mathf.Deg2Rad;
            float azimuth = .62f + 2f * Mathf.PI * t;
            var sunDirection = road ? _immergruenOutsideSun
                : new Vector3(Mathf.Cos(elevation) * Mathf.Sin(azimuth), Mathf.Sin(elevation), Mathf.Cos(elevation) * Mathf.Cos(azimuth));
            if (_worldSkyMaterial != null)
            {
                _worldSkyMaterial.SetVector("_SunDirection", new Vector4(sunDirection.x, sunDirection.y, sunDirection.z, 0f));
                if (road) _worldSkyMaterial.SetVector("_SunTearDirection", new Vector4(sunDirection.x, sunDirection.y, sunDirection.z, ImmergruenTearRadius));
            }
            // City streaming concealment stays active after the last sunlight. The castle has its own stone haze.
            if (city && !_game.InImmergruenCastle)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = Color.Lerp(new Color(.10f, .12f, .17f), new Color(.68f, .79f, .90f), day);
                RenderSettings.fogDensity = .016f;
            }
            if (!city || day <= 0f) return;
            _worldSkyMaterial?.SetFloat("_CloudAmount", reduced ? 0f : Mathf.Lerp(.94f, .55f, day));
            if (_sun != null)
            {
                var sunRotation = Quaternion.LookRotation(-sunDirection, Vector3.up);
                _sun.transform.rotation = Quaternion.Slerp(_sun.transform.rotation, sunRotation, day);
                _sun.color = Color.Lerp(_sun.color, new Color(1f, .95f, .84f), day);
                _sun.intensity = Mathf.Lerp(_sun.intensity, 1.3f, day);
            }
            RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, new Color(.58f, .62f, .66f), day);
            RenderSettings.reflectionIntensity = Mathf.Lerp(RenderSettings.reflectionIntensity, .6f, day);
            Shader.SetGlobalColor(WorldTintId, Color.Lerp(new Color(.28f, .33f, .46f, 1f), Color.clear, day));
            foreach (var backdrop in _worldSkyBackdrops) if (backdrop != null) backdrop.SetDaylight(day);
            RefreshVillageLights(day, reduced);
            RefreshHeroLight(1f - day);

        }


        /// <summary>Tear radius around the sun in tangent units (about 9.6 degrees).</summary>
        internal const float ImmergruenTearRadius = .17f;
        /// <summary>Distance beyond the road's onward end where the light comes down (m); kept within the camera's sight.</summary>
        internal const float ImmergruenHorizonDistance = 650f;

        private Vector3 _immergruenOutsideSun = Vector3.up;
        private float _immergruenOutsideDay;
        private Transform _immergruenHorizonRoot, _immergruenShaft;
        private Material _immergruenShaftMaterial;
        private Renderer _immergruenShaftRenderer;

        /// <summary>Owner 2026-12-10: the sun stands as high as the moon, on the opposite side of the sky, never beside it.</summary>
        internal static Vector3 ImmergruenSunFromMoon(Vector3 moon) => new Vector3(-moon.x, moon.y, -moon.z).normalized;

        private bool ImmergruenOnTheLongRoad => _game != null && !_game.InImmergruen && _game.InJourney && !_game.InJourneyCave && _game.LongRoadToImmergruen;

        /// <summary>
        /// Immergrün's light on the horizon (owner 2026-12-10): the city itself is not seen from afar, it lies behind the
        /// mountains. Far ahead where the long road leads, the sunbeam from the tear around the sun comes down and glows
        /// behind the horizon; at Immergrün's night there is no light. Everything else stays in the Dauernacht.
        /// </summary>
        private void UpdateImmergruenHorizon()
        {
            if (!ImmergruenOnTheLongRoad || _camera == null)
            {
                if (_immergruenHorizonRoot != null && _immergruenHorizonRoot.gameObject.activeSelf) _immergruenHorizonRoot.gameObject.SetActive(false);
                return;
            }
            if (_immergruenHorizonRoot == null && !BuildImmergruenHorizon()) return;
            if (!_immergruenHorizonRoot.gameObject.activeSelf) _immergruenHorizonRoot.gameObject.SetActive(true);
            var route = _game.JourneyGeometry;
            var ahead = new Vector3(route.ForwardX - route.ReturnX, 0f, route.ForwardZ - route.ReturnZ);
            ahead = ahead.sqrMagnitude > 1f ? ahead.normalized : Vector3.forward;
            float distance = Mathf.Min(ImmergruenHorizonDistance, _camera.farClipPlane * .8f);
            float fx = route.ForwardX / 1000f, fz = route.ForwardZ / 1000f;
            // Where the light comes down: far ahead at the horizon; the city itself stays hidden behind the mountains.
            var foot = new Vector3(fx, GroundHeight(fx, fz), fz) + ahead * distance;
            float day = _immergruenOutsideDay;
            var sun = _immergruenOutsideSun;
            bool beam = day > .01f && sun.y > 0f;
            // The sky draws the beam from the tear down to that place.
            var cityDirection = (foot - _camera.transform.position).normalized;
            _worldSkyMaterial?.SetVector("_CityDirection", new Vector4(cityDirection.x, cityDirection.y, cityDirection.z, 0f));
            if (_immergruenShaftRenderer.enabled != beam) _immergruenShaftRenderer.enabled = beam;
            if (!beam) return;
            // The glow where the light lands rises behind the horizon and runs towards the sun; it turns about its own axis
            // to face the camera.
            var facing = Vector3.ProjectOnPlane(foot - _camera.transform.position, sun);
            if (facing.sqrMagnitude < 1e-4f) facing = Vector3.ProjectOnPlane(ahead, sun);
            _immergruenShaft.SetPositionAndRotation(foot, Quaternion.LookRotation(facing.normalized, sun));
            _immergruenShaft.localScale = new Vector3(distance * .32f, distance * .28f, 1f);
            _immergruenShaftMaterial.SetFloat("_Intensity", .85f * day);
        }

        private bool BuildImmergruenHorizon()
        {
            var shaftShader = Resources.Load<Shader>("ImmergruenSunShaft");
            if (shaftShader == null) return false;
            _immergruenHorizonRoot = new GameObject("Immergruen_HorizonRoot").transform;
            _chapterScenery.Add(_immergruenHorizonRoot);
            _immergruenShaftMaterial = new Material(shaftShader);
            _immergruenShaft = ImmergruenQuad("Immergruen_SunShaft", _immergruenShaftMaterial, -.5f, .5f).transform;
            _immergruenShaftRenderer = _immergruenShaft.GetComponent<Renderer>();
            return true;
        }

        /// <summary>A unit quad (x from left to right, y from 0 to 1, uv over it) under the horizon root, without shadows.</summary>
        private GameObject ImmergruenQuad(string name, Material material, float left, float right)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_immergruenHorizonRoot, false);
            var mesh = new Mesh { name = name };
            mesh.SetVertices(new[] { new Vector3(left, 0f, 0f), new Vector3(right, 0f, 0f), new Vector3(right, 1f, 0f), new Vector3(left, 1f, 0f) });
            mesh.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            // Each horizon quad owns its generated mesh and unique shaft material until chapter teardown.
            var owner = go.AddComponent<WoodlandMeshOwner>();
            owner.Mesh = mesh; owner.Material = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return go;
        }

        /// <summary>The king faces down the hall, his back to its end wall (the hall is turned with the keep).</summary>
        internal const float ImmergruenThroneYaw = 225f;

        private void UpdateImmergruenPresentation()
        {
            UpdateImmergruenHorizon();
            if (!_game.InImmergruen || _game.InImmergruenCastle || _immergruenRoot == null)
            {
                if (_immergruenHaze && _camera != null) { _camera.backgroundColor = _immergruenKeptBackground; _immergruenHaze = false; }
                return;
            }
            SyncCityGuardVisuals();
            // The city has no sky dome: beyond the shown tiles lies the haze, in the fog's colour of the hour.
            if (_camera != null)
            {
                if (!_immergruenHaze) { _immergruenKeptBackground = _camera.backgroundColor; _immergruenHaze = true; }
                if (_camera.backgroundColor != RenderSettings.fogColor) _camera.backgroundColor = RenderSettings.fogColor;
            }
            if (Time.unscaledTime >= _immergruenNextStream) StreamImmergruen(false);
        }

        /// <summary>
        /// The city watch is called and dismissed during play (Torschluss), not with the scenery: its figures follow the
        /// Core's guards. A dismissed guard's figure and every cosmetic state kept for its id are dropped, so a watch called
        /// again (the next night, after a defeat) starts fresh.
        /// </summary>
        private void SyncCityGuardVisuals()
        {
            for (int id = ArenaSimulation.CityGuardFirstId; id < ArenaSimulation.CityGuardFirstId + ArenaSimulation.CityGuardCount; id++)
            {
                MonsterState guard = null;
                foreach (var m in _game.Monsters) if (m.Id == id) { guard = m; break; }
                _monsterVisuals.TryGetValue(id, out var visual);
                if (guard != null && visual == null) { ForgetMonsterVisual(id, null); SpawnMonster(guard); }
                else if (guard == null && _monsterVisuals.ContainsKey(id)) ForgetMonsterVisual(id, visual);
            }
        }

        private void ForgetMonsterVisual(int id, Transform visual)
        {
            if (visual != null) { _actorAnimations.Remove(visual); _visualAnimators.Remove(visual); Destroy(visual.gameObject); }
            _monsterVisuals.Remove(id);
            _combatProjectedActors.Remove(id);
            _hitDirection.Remove(id); _hitTime.Remove(id); _hitBaseRotation.Remove(id); _hitAppliedRotation.Remove(id);
            _deathTime.Remove(id); _deathSeconds.Remove(id); _deathPosition.Remove(id); _deathRotation.Remove(id);
            _seenAlive.Remove(id); _enemyClips.Remove(id);
        }

        /// <summary>Shows the tiles near the hero, hides the far ones and releases the farthest; refreshes the camera's occluders.</summary>
        private void StreamImmergruen(bool force)
        {
            _immergruenNextStream = Time.unscaledTime + .5f;
            // The Core's position: right after arriving the hero's figure may still stand where the road ended.
            Vector3 hero = new Vector3(_game.PlayerXmm / 1000f, 0f, _game.PlayerZmm / 1000f);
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
                            if (OpenWorldPilotRuntimeEnabled && !OpenWorldPilotCitySurface.ApplyMeadowVariant(tile, tx, tz))
                                Debug.LogWarning("Pilot meadow variant unavailable for city tile " + tx + "_" + tz);
                            _immergruenTiles[key] = tile;
                        }
                        else if (!tile.gameObject.activeSelf) tile.gameObject.SetActive(true);
                        ApplyImmergruenTileLod(key, tile, distance);
                    }
                    else if (tile != null && distance > ImmergruenDropMetres)
                    {
                        Destroy(tile.gameObject); _immergruenTiles.Remove(key); _immergruenTileLod.Remove(key); released = true;
                    }
                    else if (tile != null && distance > ImmergruenHideMetres && tile.gameObject.activeSelf) tile.gameObject.SetActive(false);
                    else if (tile != null && tile.gameObject.activeSelf)
                        // Visible tiles retained by the 64–88 m hysteresis still need their current LOD and shadow band.
                        ApplyImmergruenTileLod(key, tile, distance);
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

        /// <summary>Sets a shown tile's Mesh LOD band (clamped to the levels each mesh has) and casts shadows only near the hero.</summary>
        private void ApplyImmergruenTileLod(int key, Transform tile, float distance)
        {
            int lod = ImmergruenTileLod(distance);
            if (_immergruenTileLod.TryGetValue(key, out int shown) && shown == lod) return;
            _immergruenTileLod[key] = lod;
            foreach (var r in tile.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.gameObject.name == "Ground") continue;
                var filter = r.GetComponent<MeshFilter>();
                int levels = filter != null && filter.sharedMesh != null ? filter.sharedMesh.lodCount : 1;
                r.forceMeshLod = (short)Mathf.Min(lod, Mathf.Max(0, levels - 1));
                r.shadowCastingMode = lod == 0 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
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
            // Inside the castle the city's walls are not around the hero.
            if (_game != null && _game.InImmergruenCastle) return;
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
