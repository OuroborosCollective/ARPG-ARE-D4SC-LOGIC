using System;
using System.Collections;
using System.IO;
using AreArpg.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        private const string ResourceLandScenePath = "Assets/PrivateArt/Ressourcenland/Ressourcenland_Wildwood.unity";
        private static readonly Vector3 ResourceLandOffset = new Vector3(2048f, 0f, 2048f);
        private const string ResourceLandLayout = "ARE/ResourceLand/Wildwood";

        private ResourceLandExpedition _resourceLand;
        private Scene _resourceScene, _resourceDepartureScene;
        private Vector3 _resourceDeparturePosition;
        private Quaternion _resourceDepartureRotation;
        private bool _resourceRequested, _resourceBusy, _resourceSunWasEnabled, _resourceHudWasEnabled;
        private bool _resourceOwnerDestroyed;
        private float _resourceAccumulator, _resourceFarPlane;
        // The route in memory is always current. It is written to storage at fixed points, never while walking:
        // writing PlayerPrefs stalls a frame, and ten writes a second made the walk stutter.
        private bool _resourceUnsaved;
        // Where the hero stood one tick ago, so the picture can glide between two ticks instead of jumping.
        private long _resourcePreviousXmm, _resourcePreviousZmm, _resourcePreviousYmm;
        private Transform _resourceSign, _mansionEntrance;
        private bool? _mansionRequest;
        private readonly ArenaHudTouchCapture _resourceTouch = new ArenaHudTouchCapture();

        private bool ResourceLandAvailable => _entryProfile &&
            SceneUtility.GetBuildIndexByScenePath(ResourceLandScenePath) >= 0;

        private void RefreshResourceLandGate()
        {
            if (_resourceSign != null) Destroy(_resourceSign.gameObject);
            _resourceSign = null;
            if (!ResourceLandAvailable || _game.Progression.EntryAct != 2 || _game.InsidePlace != VillagePlace.None) return;
            Vector3 position = new Vector3(ResourceLandExpedition.EntranceXmm * .001f, 1.65f,
                ResourceLandExpedition.EntranceZmm * .001f);
            var marker = new GameObject("ARE Ressourcenland · Wegweiser");
            marker.transform.position = position;
            var text = marker.AddComponent<TextMesh>();
            text.text = "Ressourcenland";
            text.color = new Color(1f, .82f, .55f);
            text.anchor = TextAnchor.MiddleCenter;
            text.characterSize = .26f;
            text.fontSize = 34;
            marker.transform.rotation = Quaternion.Euler(0, 180, 0);
            _resourceSign = marker.transform;
        }

        private void ResumeResourceLand()
        {
            if (_storageFault || !_game.Progression.ResourceLandRoute.HasValue) return;
            if (ResourceLandAvailable) _resourceRequested = true;
            else FailResourceLand("Der gespeicherte Wildwood-Weg ist nicht verfügbar.");
        }

        private void FailResourceLand(string message)
        {
            _resourceBusy = false;
            _message = message;
            // Keep a saved excursion intact if its required layout or destination cannot be loaded.
            if (_game.Progression.ResourceLandRoute.HasValue) _storageFault = true;
        }

        private bool QueueResourceLand()
        {
            if (_resourceBusy || _resourceRequested || _mansionRequest.HasValue || _storageFault) return false;
            if (_resourceLand == null && (!ResourceLandAvailable || !ImguiLayerVisible ||
                _villageBoardOpen || _sitePanelOpen || _orselPanelOpen ||
                !ResourceLandExpedition.CanDepart(_game))) return false;
            if (_resourceLand != null)
            {
                if (_mansionEntrance != null && _resourceLand.AtMansionApproach)
                {
                    _mansionRequest = !_resourceLand.InMansion;
                    return true;
                }
                if (!_resourceLand.AtReturn || _resourceLand.InMansion || !_resourceDepartureScene.IsValid() ||
                    !_resourceDepartureScene.isLoaded) return false;
            }
            _resourceRequested = true;
            return true;
        }

        private bool PollResourceLand()
        {
            if (Input.GetKeyDown(KeyCode.J)) QueueResourceLand();
            if (_resourceRequested && !_resourceBusy)
            {
                _resourceRequested = false;
                if (_resourceLand != null) { _resourceBusy = true; StartCoroutine(ReturnFromResourceLand()); }
                else if (_game.Progression.ResourceLandRoute.HasValue || ResourceLandExpedition.CanDepart(_game))
                { _resourceBusy = true; StartCoroutine(EnterResourceLand()); }
                return true;
            }
            if (_resourceBusy) return true;
            if (_resourceLand == null) return false;

            long x = 0, z = 0;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 10000;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 10000;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) z += 10000;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) z -= 10000;
            var layout = CurrentHudLayout();
            // The camera keeps its village controls on the long route: wheel zoom, right-drag orbit, touch orbit and pinch.
            if (!Application.isMobilePlatform)
            {
                HandleResourceLandZoom(layout, Input.mousePosition, Input.mouseScrollDelta.y);
                HandleResourceLandOrbit(layout, Input.mousePosition, Input.GetMouseButtonDown(1), Input.GetMouseButton(1));
            }
            else _orbitMouseHeld = false;
            if (_cameraRig != null) _cameraRig.BeginTouchFrame();
            bool fingerPresent = false;
            for (int i = 0; i < Input.touchCount; i++)
            {
                var touch = Input.GetTouch(i);
                bool insideSafeArea = layout.IsWithinSafeArea(touch.position);
                Vector2 point = layout.ToGuiTouch(touch.position);
                // The rig sees every finger; one that starts on a panel of the expedition does not start a gesture.
                if (_cameraRig != null)
                    _cameraRig.ObserveTouch(touch.fingerId, touch.phase, point, insideSafeArea && !ResourceLandPanelAt(layout, point, true));
                var control = insideSafeArea && layout.MoveRect.Contains(point)
                    ? ArenaHudControl.Move : ArenaHudControl.None;
                if (!_resourceTouch.TryMove(touch.fingerId, touch.phase, point, layout, control, out Vector2 direction)) continue;
                fingerPresent = true;
                x = (long)(direction.x * 10000f);
                z = (long)(direction.y * 10000f);
            }
            if (_resourceTouch.IsCaptured && !fingerPresent) _resourceTouch.Reset();
            if (_cameraRig != null) _cameraRig.EndTouchFrame();
            if (_scriptedMove.HasValue) { x = _scriptedMove.Value.x; z = _scriptedMove.Value.z; }
            else CameraRelativeMove(ref x, ref z);
            _resourceAccumulator += Mathf.Min(Time.deltaTime, .25f);
            for (int i = 0; i < CatchUpLimit && _resourceAccumulator >= TickSeconds; i++)
            {
                _resourceAccumulator -= TickSeconds;
                StepResourceLand(x, z);
                if (_storageFault) break;
            }
            // The hero has come to rest: the first quiet frame writes the stretch he just walked.
            if (_resourceUnsaved && x == 0 && z == 0 && !_storageFault) SaveCharacter();
            ShowResourceLandHero();
            RefreshWorldSky();
            FollowHeroLight();
            // The step of the last tick, not of this frame: the walk cycle holds between two ticks.
            AnimateActor(_hero, _resourceLand.Xmm - _resourcePreviousXmm, _resourceLand.Zmm - _resourcePreviousZmm);
            return true;
        }

        /// <summary>The expedition draws its own three panels; the move pad exists for fingers only.</summary>
        private static bool ResourceLandPanelAt(ArenaHudLayout layout, Vector2 point, bool touch)
        {
            return layout.StatusPanelRect.Contains(point) || layout.ContextActionRect.Contains(point) ||
                (touch && layout.MoveRect.Contains(point));
        }

        private void HandleResourceLandZoom(ArenaHudLayout layout, Vector2 screenPosition, float steps)
        {
            if (_cameraRig == null || steps == 0f || !layout.IsWithinSafeArea(screenPosition) ||
                ResourceLandPanelAt(layout, layout.ToGuiTouch(screenPosition), false)) return;
            _cameraRig.ZoomSteps(steps);
        }

        /// <summary>Right-drag orbit as in the village; a drag that starts on a panel turns nothing.</summary>
        private void HandleResourceLandOrbit(ArenaHudLayout layout, Vector2 screenPosition, bool pressed, bool held)
        {
            if (!held || _cameraRig == null) { _orbitMouseHeld = false; return; }
            Vector2 point = layout.ToGuiTouch(screenPosition);
            if (pressed)
            {
                _orbitMouseHeld = layout.IsWithinSafeArea(screenPosition) && !ResourceLandPanelAt(layout, point, false);
                _orbitMouse = point;
                return;
            }
            if (!_orbitMouseHeld) return;
            _cameraRig.Orbit(point - _orbitMouse);
            _orbitMouse = point;
        }

        private void StepResourceLand(long x, long z)
        {
            bool phaseChanged = false;
            _resourcePreviousXmm = _resourceLand.Xmm; _resourcePreviousZmm = _resourceLand.Zmm; _resourcePreviousYmm = _resourceLand.Ymm;
            if (_mansionRequest.HasValue)
            {
                bool enter = _mansionRequest.Value;
                _mansionRequest = null;
                if (_mansionEntrance != null) phaseChanged = _resourceLand.TrySetMansion(enter);
            }
            bool moved = _resourceLand.TryMove(x, z, _game.Progression.MoveSpeedBp);
            // Entering or leaving the forecourt is a fixed point and is written at once. A step only marks the
            // route as unsaved; it is written when the hero rests, when the app pauses or quits, and on the way home.
            if (phaseChanged) SaveCharacter();
            else if (moved) _resourceUnsaved = true;
        }

        private IEnumerator EnterResourceLand()
        {
            bool resuming = _game.Progression.ResourceLandRoute.HasValue;
            var data = Resources.Load<TextAsset>(ResourceLandLayout);
            ResourceLandExpedition layout = null;
            try { if (data != null) layout = new ResourceLandExpedition(data.bytes); }
            // The layout refuses foreign or damaged bytes with InvalidDataException, which is not an IOException.
            // Without it the coroutine would end here and leave _resourceBusy set, freezing the village.
            catch (Exception e) when (e is InvalidDataException || e is IOException || e is ArgumentException)
            { Debug.LogError("Ressourcenland input rejected: " + e.Message); }
            if (layout == null)
            {
                FailResourceLand("Der Weg ins Ressourcenland ist derzeit gesperrt.");
                yield break;
            }

            _resourceDepartureScene = SceneManager.GetActiveScene();
            _resourceDepartureRotation = _hero.rotation;
            _resourceScene = default;
            SceneManager.sceneLoaded += CaptureResourceLandScene;
            AsyncOperation load = null;
            try
            {
                load = SceneManager.LoadSceneAsync(SceneUtility.GetBuildIndexByScenePath(ResourceLandScenePath), LoadSceneMode.Additive);
            }
            finally
            {
                if (load == null) SceneManager.sceneLoaded -= CaptureResourceLandScene;
            }
            if (load == null)
            {
                FailResourceLand("Das Ressourcenland konnte nicht geladen werden.");
                yield break;
            }
            // The outgoing village is parked. Keep drawing its loading message without rendering
            // the settlement behind it while the additive scene streams.
            Camera camera = _camera;
            int departureMask = camera.cullingMask;
            CameraClearFlags departureClear = camera.clearFlags;
            Color departureBackground = camera.backgroundColor;
            bool showHud = _hudCanvas != null && _hudCanvas.enabled;
            bool departureFog = RenderSettings.fog;
            var post = camera.GetComponent<UniversalAdditionalCameraData>();
            bool departurePost = post != null && post.renderPostProcessing;
            try
            {
                camera.cullingMask = 0;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.075f, .086f, .079f);
                if (showHud) _hudCanvas.enabled = false;
                RenderSettings.fog = false;
                if (departurePost) post.renderPostProcessing = false;
                yield return load;
            }
            finally
            {
                if (camera != null)
                {
                    camera.cullingMask = departureMask;
                    camera.clearFlags = departureClear;
                    camera.backgroundColor = departureBackground;
                }
                if (_resourceDepartureScene.IsValid() && SceneManager.GetActiveScene() == _resourceDepartureScene)
                    RenderSettings.fog = departureFog;
                if (departurePost && post != null) post.renderPostProcessing = true;
                if (showHud && _hudCanvas != null) _hudCanvas.enabled = true;
            }
            if (!_resourceScene.IsValid() || !_resourceScene.isLoaded)
            {
                SceneManager.sceneLoaded -= CaptureResourceLandScene;
                FailResourceLand("Das Ressourcenland konnte nicht geladen werden.");
                yield break;
            }
            _mansionEntrance = null;
            foreach (var root in _resourceScene.GetRootGameObjects())
            {
                if (root.name == "Bauwerke")
                {
                    var entrance = root.transform.Find("HauntedMansion_Seitenpfad/Mansion_Eingang");
                    if (entrance != null && entrance.GetComponent<MeshRenderer>() != null) _mansionEntrance = entrance;
                }
                // The Wildwood shares the world's moon: its authored daylight key stays off.
                foreach (var light in root.GetComponentsInChildren<Light>(true))
                    if (light.type == LightType.Directional) light.enabled = false;
                foreach (var previewCamera in root.GetComponentsInChildren<Camera>(true)) previewCamera.enabled = false;
                foreach (var listener in root.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                root.transform.position += ResourceLandOffset;
            }
            if ((_game.Progression.ResourceLandRoute?.InMansion == true && _mansionEntrance == null) ||
                !layout.TryBind(_game))
            {
                yield return SceneManager.UnloadSceneAsync(_resourceScene);
                FailResourceLand("Der gespeicherte Weg passt nicht zum Wildwood-Eingang.");
                yield break;
            }
            float gateX = _game.PlayerXmm * .001f, gateZ = _game.PlayerZmm * .001f;
            _resourceDeparturePosition = new Vector3(gateX, 1.05f + GroundHeight(gateX, gateZ) + WalkSurfaceHeight(gateX, gateZ), gateZ);
            SceneManager.SetActiveScene(_resourceScene);
            // Ambient, fog and the moon key come from the world sky (Dauernacht), not from a fixed day look.
            if (_sun != null) _resourceSunWasEnabled = _sun.enabled;
            if (_hudCanvas != null) { _resourceHudWasEnabled = _hudCanvas.enabled; _hudCanvas.enabled = false; }
            _resourceFarPlane = _camera.farClipPlane;
            _camera.farClipPlane = 760f;
            _pendingSkills.Clear();
            _pendingPickup = false;
            _pendingDodge = _pendingFlask = _pendingHeal = false;
            ReleasePresentationTouches();
            _resourceTouch.Reset();
            _resourceAccumulator = 0f;
            _resourceLand = layout;
            _resourcePreviousXmm = layout.Xmm; _resourcePreviousZmm = layout.Zmm; _resourcePreviousYmm = layout.Ymm;
            if (!resuming) SaveCharacter();
            ShowResourceLandHero();
            _hero.rotation = Quaternion.Euler(0, 90, 0);
            if (_cameraRig != null) { _cameraRig.SetOccluders(null); _cameraRig.SnapToTarget(); }
            RefreshWorldSky();
            _resourceBusy = false;
        }

        private void ShowResourceLandHero()
        {
            // Between two ticks the hero glides from where he stood to where he stands, as in the village.
            float alpha = Mathf.Clamp01(_resourceAccumulator / TickSeconds);
            _hero.position = ResourceLandOffset + new Vector3(
                Mathf.Lerp(_resourcePreviousXmm, _resourceLand.Xmm, alpha) * .001f,
                1.05f + Mathf.Lerp(_resourcePreviousYmm, _resourceLand.Ymm, alpha) * .001f,
                Mathf.Lerp(_resourcePreviousZmm, _resourceLand.Zmm, alpha) * .001f);
        }

        private IEnumerator ReturnFromResourceLand()
        {
            if (!_resourceDepartureScene.IsValid() || !_resourceDepartureScene.isLoaded ||
                !_resourceLand.AtReturn || !SceneManager.SetActiveScene(_resourceDepartureScene))
            { _resourceBusy = false; yield break; }
            AsyncOperation unload = SceneManager.UnloadSceneAsync(_resourceScene);
            if (unload != null) yield return unload;
            if (_resourceScene.isLoaded || !_resourceLand.TryReturn())
            {
                if (_resourceScene.isLoaded) SceneManager.SetActiveScene(_resourceScene);
                FailResourceLand("Der Dorfweg konnte nicht bestätigt werden.");
                yield break;
            }
            SaveCharacter();
            _resourceLand = null;
            _mansionEntrance = null;
            _resourceTouch.Reset();
            _hero.SetPositionAndRotation(_resourceDeparturePosition, _resourceDepartureRotation);
            _camera.farClipPlane = _resourceFarPlane;
            if (_sun != null) _sun.enabled = _resourceSunWasEnabled;
            if (_hudCanvas != null) _hudCanvas.enabled = _resourceHudWasEnabled;
            _accumulator = 0f;
            _regionFade = 1f;
            _message = "Zurück in Aschengrenze.";
            if (_cameraRig != null) { RefreshCameraOccluders(); _cameraRig.SnapToTarget(); }
            RefreshWorldSky();
            _resourceBusy = false;
        }

        private bool DrawResourceLandHud(ArenaHudLayout layout)
        {
            if (_resourceBusy)
            {
                var notice = new Rect((layout.Width - 340f) * .5f, (layout.Height - 54f) * .5f, 340f, 54f);
                GUI.Box(notice, _resourceLand == null ? "Der Weg nach Wildwood öffnet sich …" : "Rückkehr nach Aschengrenze …");
                return true;
            }
            if (_resourceLand != null)
            {
                string heading = _resourceLand.InMansion ? "Herrenhaus · Vorplatz" : "Ressourcenland · Wildwood";
                string destination = _resourceLand.InMansion ? "Ausgang " : "Herrenhaus ";
                GUI.Box(layout.StatusPanelRect, heading + "\n" + destination +
                    ResourceBearing(ResourceLandExpedition.MansionApproachXmm, ResourceLandExpedition.MansionApproachZmm) +
                    (_resourceLand.InMansion ? "" : "\nDorfweg " + ResourceBearing(_resourceLand.ReturnXmm, _resourceLand.ReturnZmm)));
                if (Application.isMobilePlatform) GUI.Box(layout.MoveRect, "Bewegen");
                if (_mansionEntrance != null && _resourceLand.AtMansionApproach &&
                    GUI.Button(layout.ContextActionRect, _resourceLand.InMansion ? "Zurück nach Wildwood" : "Mansion-Vorplatz betreten"))
                    QueueResourceLand();
                else if (_resourceLand.AtReturn && GUI.Button(layout.ContextActionRect, "Zurück nach Aschengrenze"))
                    QueueResourceLand();
                return true;
            }
            if (ResourceLandAvailable && ResourceLandExpedition.CanDepart(_game) &&
                GUI.Button(layout.ContextActionRect, "Ressourcenland betreten"))
                QueueResourceLand();
            return false;
        }

        private string ResourceBearing(long x, long z)
        {
            long dx = x - _resourceLand.Xmm, dz = z - _resourceLand.Zmm;
            long metres = FixedMath.IntegerSqrt(dx * dx + dz * dz) / 1000;
            string north = Math.Abs(dz) < 2600 ? "" : dz > 0 ? "N" : "S";
            string east = Math.Abs(dx) < 2600 ? "" : dx > 0 ? "O" : "W";
            return metres + " m " + north + east;
        }

        private void CaptureResourceLandScene(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Additive || scene.path != ResourceLandScenePath) return;
            SceneManager.sceneLoaded -= CaptureResourceLandScene;
            _resourceScene = scene;
            // Unity can finish the additive load after the coroutine's owner is gone.
            if (_resourceOwnerDestroyed) DisposeResourceLand();
        }

        private void DisposeResourceLand()
        {
            _resourceOwnerDestroyed = true;
            if (!_resourceScene.IsValid() || !_resourceScene.isLoaded || SceneManager.sceneCount <= 1) return;
            if (SceneManager.GetActiveScene() == _resourceScene &&
                _resourceDepartureScene.IsValid() && _resourceDepartureScene.isLoaded)
                SceneManager.SetActiveScene(_resourceDepartureScene);
            foreach (GameObject root in _resourceScene.GetRootGameObjects()) root.SetActive(false);
            SceneManager.UnloadSceneAsync(_resourceScene);
        }
    }
}
