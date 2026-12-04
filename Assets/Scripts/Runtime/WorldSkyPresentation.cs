using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>Only displays the existing persisted Core tick; it never controls game time or game rules.</summary>
    public sealed partial class ArenaRuntime
    {
        private Material _worldSkyMaterial;
        private Material _worldSkyOriginalMaterial;
        private Light _worldSkyOriginalSun;
        private Quaternion _worldSkyOriginalSunRotation;
        private Color _worldSkyOriginalSunColor;
        private float _worldSkyOriginalSunIntensity;
        private LightShadows _worldSkyOriginalSunShadows;
        private UnityEngine.Rendering.AmbientMode _worldSkyOriginalAmbientMode;
        private Color _worldSkyOriginalAmbientLight;
        private UnityEngine.Rendering.SphericalHarmonicsL2 _worldSkyOriginalAmbientProbe;
        private OutdoorBackdrop[] _worldSkyBackdrops = System.Array.Empty<OutdoorBackdrop>();
        private bool _worldSkyOriginalFog;
        private FogMode _worldSkyOriginalFogMode;
        private Color _worldSkyOriginalFogColor;
        private float _worldSkyOriginalFogDensity;
        private CameraClearFlags _worldSkyOriginalClear;
        private bool _worldSkyOriginalCaptured;
        private bool _worldSkyOutdoor;
        private int _worldSkyArea = int.MinValue;
        private ulong _worldSkyPhase = ulong.MaxValue;
        private bool _worldSkyReduced;

        private static readonly int EmberGainId = Shader.PropertyToID("_AREEmberGain");
        private static readonly int WorldTintId = Shader.PropertyToID("_AshenWorldTint");

        private void InitializeWorldSky()
        {
            var shader = Resources.Load<Shader>("AshenWorldSky");
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("ARE WorldSky: sky shader unavailable; using the night fog colour.");
            }
            else _worldSkyMaterial = new Material(shader) { name = "ARE Vollmond" };
            _worldSkyOriginalReflections = RenderSettings.reflectionIntensity;
            if (_camera != null) _worldSkyOriginalBackground = _camera.backgroundColor;
            if (_sun != null) _worldSkyOriginalSunEnabled = _sun.enabled;
            _worldSkyOriginalMaterial = RenderSettings.skybox;
            _worldSkyOriginalSun = RenderSettings.sun;
            if (_sun != null)
            {
                _worldSkyOriginalSunRotation = _sun.transform.rotation;
                _worldSkyOriginalSunColor = _sun.color;
                _worldSkyOriginalSunIntensity = _sun.intensity;
                _worldSkyOriginalSunShadows = _sun.shadows;
            }
            _worldSkyOriginalAmbientMode = RenderSettings.ambientMode;
            _worldSkyOriginalAmbientLight = RenderSettings.ambientLight;
            _worldSkyOriginalAmbientProbe = RenderSettings.ambientProbe;
            _worldSkyOriginalFog = RenderSettings.fog;
            _worldSkyOriginalFogMode = RenderSettings.fogMode;
            _worldSkyOriginalFogColor = RenderSettings.fogColor;
            _worldSkyOriginalFogDensity = RenderSettings.fogDensity;
            if (_camera != null) _worldSkyOriginalClear = _camera.clearFlags;
            _worldSkyOriginalCaptured = true;
            RefreshWorldSky();
        }

        private bool _worldSkyOriginalSunEnabled;
        private float _worldSkyOriginalReflections;
        private Color _worldSkyOriginalBackground;
        private ArenaSimulation _worldSkyGame;
        private string _worldSkySite;
        private Light _worldSkyBoundLight;
        private bool _worldSkyInExpedition;
        private readonly System.Collections.Generic.List<Renderer> _hiddenExterior = new System.Collections.Generic.List<Renderer>();
        private readonly System.Collections.Generic.List<Terrain> _hiddenResourceTerrain = new System.Collections.Generic.List<Terrain>();

        private readonly System.Collections.Generic.List<Renderer> _resourceExteriorRenderers = new System.Collections.Generic.List<Renderer>();
        private readonly System.Collections.Generic.List<Terrain> _resourceExteriorTerrains = new System.Collections.Generic.List<Terrain>();

        private void RegisterResourceExterior(GameObject[] importedRoots)
        {
            _resourceExteriorRenderers.Clear();
            _resourceExteriorTerrains.Clear();
            Transform mansion = _mansionEntrance != null ? _mansionEntrance.parent : null;
            // Collect only the incoming scene's authored geometry, before runtime actors and their telegraphs spawn.
            foreach (var root in importedRoots)
            {
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                    if (mansion == null || !renderer.transform.IsChildOf(mansion)) _resourceExteriorRenderers.Add(renderer);
                _resourceExteriorTerrains.AddRange(root.GetComponentsInChildren<Terrain>(true));
            }
        }

        private void RestoreExteriorGeometry()
        {
            foreach (var renderer in _hiddenExterior) if (renderer != null) renderer.forceRenderingOff = false;
            foreach (var terrain in _hiddenResourceTerrain) if (terrain != null) terrain.enabled = true;
            _hiddenExterior.Clear();
            _hiddenResourceTerrain.Clear();
        }

        private void HideExteriorRenderer(Renderer renderer)
        {
            if (renderer.forceRenderingOff) return;
            renderer.forceRenderingOff = true;
            _hiddenExterior.Add(renderer);
        }

        private void RebindSkyGeometry(bool outside)
        {
            RestoreExteriorGeometry();
            _worldSkyBackdrops = FindObjectsByType<OutdoorBackdrop>(FindObjectsSortMode.None);
            foreach (var backdrop in _worldSkyBackdrops)
            {
                backdrop.SetSkyDomeVisible(false);
                if (!outside || _game.ActiveResourceLand != null || _game.FjordPlace != FjordPlace.None)
                    foreach (var renderer in backdrop.GetComponentsInChildren<Renderer>(true)) HideExteriorRenderer(renderer);
            }
            // The western route has continuous local architecture. Hide the remote toll-yard terrain when it
            // would cross its neighbouring district, and all exterior relief when an interior owns the frame.
            if (!outside || _game.FjordPlace != FjordPlace.None || _game.ActiveResourceLand != null)
                foreach (var land in FindObjectsByType<BorderlandLandscape>(FindObjectsSortMode.None))
                    foreach (var renderer in land.GetComponentsInChildren<Renderer>(true)) HideExteriorRenderer(renderer);
            if (_game.ActiveResourceLand == null || outside || !_resourceScene.isLoaded || _mansionEntrance == null) return;
            foreach (var renderer in _resourceExteriorRenderers)
                if (renderer != null) HideExteriorRenderer(renderer);
            foreach (var terrain in _resourceExteriorTerrains)
                if (terrain != null && terrain.enabled) { terrain.enabled = false; _hiddenResourceTerrain.Add(terrain); }
        }

        private void RefreshWorldSky()
        {
            if (_game == null || !_worldSkyOriginalCaptured) return;
            bool outdoors = WorldHorizonSite.IsOutdoors(_game);
            string site = WorldHorizonSite.For(_game);
            bool expedition = _game.ActiveResourceLand != null;
            int area = _game.CurrentAreaId + 1000 * (int)_game.InsidePlace;
            bool changed = _worldSkyGame != _game || _worldSkyArea != area || _worldSkySite != site ||
                _worldSkyOutdoor != outdoors || _worldSkyInExpedition != expedition || _worldSkyBoundLight != _sun;
            bool reduced = _atmosphere != null && _atmosphere.ReducedEffects;
            if (changed)
            {
                if (_worldSkyBoundLight != null && _worldSkyBoundLight != _sun) _worldSkyBoundLight.enabled = false;
                _worldSkyGame = _game; _worldSkySite = site; _worldSkyArea = area;
                _worldSkyInExpedition = expedition; _worldSkyOutdoor = outdoors; _worldSkyBoundLight = _sun;
                _worldSkyPhase = ulong.MaxValue;
                RebindSkyGeometry(outdoors);
                if (_cameraRig != null) _cameraRig.OutdoorFogAllowed = outdoors;
            }
            if (!outdoors)
            {
                if (changed || RenderSettings.skybox != null || RenderSettings.sun != null || (_sun != null && _sun.enabled) ||
                    (_camera != null && _camera.clearFlags != CameraClearFlags.SolidColor))
                {
                    RenderSettings.skybox = null;
                    RenderSettings.sun = null;
                    RenderSettings.reflectionIntensity = 0f;
                    if (_sun != null) _sun.enabled = false;
                    if (_camera != null)
                    {
                        _camera.clearFlags = CameraClearFlags.SolidColor;
                        _camera.backgroundColor = new Color(.035f,.032f,.045f);
                    }
                    RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                    if (expedition || _game.FjordPlace == FjordPlace.Hall)
                    {
                        RenderSettings.ambientLight = new Color(.34f,.31f,.33f);
                        RenderSettings.fogColor = new Color(.075f,.061f,.081f);
                        RenderSettings.fog = false;
                    }
                    ApplyFlatWorldSkyProbe();
                    Shader.SetGlobalColor(WorldTintId, Color.clear);
                }
                Shader.SetGlobalFloat(EmberGainId, reduced ? .28f : 1f);
                RefreshHeroLight(0f);
                return;
            }
            if (_sun != null && !_sun.enabled) _sun.enabled = true;
            if (RenderSettings.sun != _sun) RenderSettings.sun = _sun;
            if (RenderSettings.skybox != _worldSkyMaterial) RenderSettings.skybox = _worldSkyMaterial;
            var clear = _worldSkyMaterial != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            if (_camera != null && _camera.clearFlags != clear) _camera.clearFlags = clear;
            ulong phase = WorldSkyClock.CurrentPhaseTicks(_game);
            if (!changed && phase == _worldSkyPhase && reduced == _worldSkyReduced && _villageLightGlow >= 0f) return;
            _worldSkyPhase = phase;
            _worldSkyReduced = reduced;
            // The eastern moon is already visible on a new save. Later it sets and crosses the horizon again;
            // low ambient starlight and the lamps keep the path legible throughout that part of the orbit.
            float angle = 2f * Mathf.PI * (phase / (float)WorldSkyClock.TicksPerDay);
            float degrees = 24f + 32f * Mathf.Sin(angle - .318f);
            float elevation = degrees * Mathf.Deg2Rad;
            float azimuth = .62f + angle;
            float c = Mathf.Cos(elevation);
            Vector3 moon = new Vector3(c * Mathf.Sin(azimuth), Mathf.Sin(elevation), c * Mathf.Cos(azimuth));
            if (_worldSkyMaterial != null)
            {
                _worldSkyMaterial.SetVector("_MoonDirection", new Vector4(moon.x,moon.y,moon.z,0f));
                _worldSkyMaterial.SetFloat("_Daylight",0f);
                _worldSkyMaterial.SetFloat("_CloudPhase",angle);
                _worldSkyMaterial.SetFloat("_CloudAmount",reduced ? 0f : .94f);
                _worldSkyMaterial.SetFloat("_StarAmount",reduced ? .55f : 1f);
            }
            if (_sun != null)
            {
                _sun.transform.rotation = Quaternion.LookRotation(-moon,Vector3.up);
                _sun.color = new Color(.62f,.72f,.96f);
                _sun.intensity = Mathf.Lerp(.85f,1.08f,moon.y) * Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(-1f,12f,degrees));
                _sun.shadows = LightShadows.Soft;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.31f,.35f,.45f);
            RenderSettings.reflectionIntensity = .32f;
            ApplyFlatWorldSkyProbe();
            Shader.SetGlobalFloat(EmberGainId,reduced ? .28f : 1.50f);
            foreach (var backdrop in _worldSkyBackdrops) if (backdrop != null) backdrop.SetDaylight(0f);
            RefreshVillageLights(0f,reduced);
            RefreshHeroLight(1f);
            Shader.SetGlobalColor(WorldTintId,new Color(.28f,.33f,.46f,1f));
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(.10f,.12f,.17f);
            RenderSettings.fogDensity = expedition ? .0045f : .003f;
        }

        private static void ApplyFlatWorldSkyProbe()
        {
            if (RenderSettings.ambientMode != UnityEngine.Rendering.AmbientMode.Flat) return;
            var probe = new UnityEngine.Rendering.SphericalHarmonicsL2();
            probe.AddAmbientLight(RenderSettings.ambientLight);
            RenderSettings.ambientProbe = probe;
        }

        private void DisposeWorldSky()
        {
            if (_worldSkyOriginalCaptured)
            {
                RestoreExteriorGeometry();
                RenderSettings.skybox = _worldSkyOriginalMaterial;
                RenderSettings.sun = _worldSkyOriginalSun;
                RenderSettings.reflectionIntensity = _worldSkyOriginalReflections;
                if (_camera != null) { _camera.clearFlags = _worldSkyOriginalClear; _camera.backgroundColor = _worldSkyOriginalBackground; }
                RenderSettings.ambientMode = _worldSkyOriginalAmbientMode;
                RenderSettings.ambientLight = _worldSkyOriginalAmbientLight;
                RenderSettings.ambientProbe = _worldSkyOriginalAmbientProbe;
                RenderSettings.fog = _worldSkyOriginalFog;
                RenderSettings.fogMode = _worldSkyOriginalFogMode;
                RenderSettings.fogColor = _worldSkyOriginalFogColor;
                RenderSettings.fogDensity = _worldSkyOriginalFogDensity;
                if (_sun != null)
                {
                    _sun.enabled = _worldSkyOriginalSunEnabled;
                    _sun.transform.rotation = _worldSkyOriginalSunRotation;
                    _sun.color = _worldSkyOriginalSunColor;
                    _sun.intensity = _worldSkyOriginalSunIntensity;
                    _sun.shadows = _worldSkyOriginalSunShadows;
                }
                foreach (var backdrop in FindObjectsOfType<OutdoorBackdrop>())
                {
                    backdrop.SetSkyDomeVisible(true);
                    backdrop.SetDaylight(1f);
                }
            }
            WorldSurfacePresentation.ReleaseAshPaint();
            Shader.SetGlobalFloat(EmberGainId, 0f);
            DisposeVillageLights();
            DisposeHeroLight();
            DisposePostProcessing();
            Shader.SetGlobalColor(WorldTintId, Color.clear);
            if (_worldSkyMaterial != null) Destroy(_worldSkyMaterial);
            _worldSkyMaterial = null;
            _worldSkyOriginalCaptured = false;
            _worldSkyOutdoor = false;
        }
    }
}
