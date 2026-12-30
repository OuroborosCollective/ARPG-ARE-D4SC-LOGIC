using System;
using System.Collections;
using System.IO;
using AreArpg.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;
using Input = AreArpg.UnityClient.PlayerDevice;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        private const string ResourceLandScenePath = "Assets/PrivateArt/Ressourcenland/Ressourcenland_Wildwood.unity";
        private static readonly Vector3 ResourceLandOffset = OpenWorldPilotRuntimeEnabled ? new Vector3(OpenWorldPilotProjection.WildwoodOffsetXmm * .001f, OpenWorldPilotProjection.WildwoodOffsetYmm * .001f, OpenWorldPilotProjection.WildwoodOffsetZmm * .001f) : new Vector3(2048f, 0f, 2048f);
        private const string ResourceLandLayout = "ARE/ResourceLand/Wildwood";

        private ResourceLandExpedition _resourceLand;
        private Scene _resourceScene, _resourceDepartureScene;
        private Vector3 _resourceDeparturePosition;
        private Quaternion _resourceDepartureRotation;
        private bool _pilotReturnRequested;
        // Presentation only. Neither a loaded checkpoint nor an idle hero arms a crossing.
        private (ArenaSimulation source, ulong tick)? _villageBridgeStep;
        private ResourceLandExpedition _forestBridgeStep;
        private bool CanWalkToBridge => OpenWorldPilotRuntimeEnabled && !_storageFault && !_resourceBusy &&
            !SimulationPaused && _resourceLand != null && LiveWildwoodScene && _resourceLand.AtReturn &&
            !_resourceLand.InMansion && _resourceLand.ActiveEncounterIndex < 0 && !_game.GameOver &&
            !_game.LootOnGround && _game.Progression.ResourceLandRoute.HasValue && !PilotNorthActive &&
            !PilotCliffActive && _resourceDepartureScene.IsValid() && _resourceDepartureScene.isLoaded;

        private bool _resourceRequested, _resourceBusy, _resourceSunWasEnabled, _resourceHudWasEnabled;
        private bool _pilotBridgeLandingPending;
        private bool _resourceOwnerDestroyed;
        private float _resourceAccumulator, _resourceFarPlane;
        // The route in memory is always current. It is written to storage at fixed points, never while walking:
        // writing PlayerPrefs stalls a frame, and ten writes a second made the walk stutter.
        private bool _resourceUnsaved;
        // Where the hero stood one tick ago, so the picture can glide between two ticks instead of jumping.
        private long _resourcePreviousXmm, _resourcePreviousZmm, _resourcePreviousYmm;
        private Transform _resourceSign, _mansionEntrance, _mansionCandle, _mansionLanternkeeper;
        private bool? _mansionRequest;
        private bool _mansionCandleRequested, _mansionTravelerRequested, _mansionGuestBookRequested;
        private Transform _mansionTraveler, _mansionBowl, _mansionGuestBook;
        // The acquired mansion's boards are a separate mesh above the Wildwood DEM. Its own floor colliders define the visible feet.
        private BoxCollider[] _mansionBoards = Array.Empty<BoxCollider>();
        private readonly ArenaHudTouchCapture _resourceTouch = new ArenaHudTouchCapture();

        private WildwoodOutdoorContent _outdoorWildwood;
        private WildwoodOutdoorIndex _outdoorIndex;
        private bool _outdoorIndexRead;

        private WildwoodOutdoorIndex OutdoorIndex
        {
            get
            {
                if (_outdoorIndexRead) return _outdoorIndex;
                _outdoorIndexRead = true;
                var text = Resources.Load<TextAsset>(WildwoodOutdoorIndex.Key);
                if (text != null) _outdoorIndex = JsonUtility.FromJson<WildwoodOutdoorIndex>(text.text);
                return _outdoorIndex;
            }
        }

        private bool ResourceLandAvailable => _entryProfile && (OpenWorldPilotRuntimeEnabled
            ? OutdoorIndex?.cells?.Length > 0
            : SceneUtility.GetBuildIndexByScenePath(ResourceLandScenePath) >= 0);

        private void PlaceOutdoorWildwood(Vector3 worldPosition)
        {
            if (_outdoorWildwood == null)
                _outdoorWildwood = new WildwoodOutdoorContent(transform, ResourceLandOffset, OutdoorIndex);
            _outdoorWildwood.Place(worldPosition, _resourceLand != null && _resourceLand.UnderMansionRoof);
        }

        private void ReleaseOutdoorWildwood()
        {
            _outdoorWildwood?.Dispose();
            _outdoorWildwood = null;
        }

        private Exception _resourceOutdoorLoadFault;
        private IEnumerator LoadWildwoodContent()
        {
            _resourceOutdoorLoadFault = null;
            if (OpenWorldPilotRuntimeEnabled)
            {
                // Capture only the owner's scene. A neighbouring region never takes the active camera.
                try
                {
                    _resourceScene = gameObject.scene;
#if UNITY_EDITOR
                    _resourceBeforeOutdoorLoadFaultForTests?.Invoke();
#endif
                    PlaceOutdoorWildwood(_hero.position);
                }
                catch (Exception fault)
                {
                    _resourceOutdoorLoadFault = fault;
                    Debug.LogException(fault);
                }
                yield break;
            }
            yield return LoadLegacyWildwoodScene();
        }

        private IEnumerator ReleaseWildwoodContent()
        {
            if (OpenWorldPilotRuntimeEnabled)
            {
                _resourceScene = default;
                yield break;
            }
            if (_resourceScene.IsValid() && _resourceScene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(_resourceScene);
        }


        private void RefreshResourceLandGate()
        {
            if (_resourceSign != null) Destroy(_resourceSign.gameObject);
            _resourceSign = null;
            if (!ResourceLandAvailable || !_game.IsVillage || _game.Progression.EntryAct != 2 || _game.InsidePlace != VillagePlace.None) return;
            Vector3 position = new Vector3(ResourceLandExpedition.EntranceXmm * .001f, 1.65f,
                ResourceLandExpedition.EntranceZmm * .001f);
            var marker = new GameObject("ARE Ressourcenland · Wegweiser");
            marker.transform.position = position;
            var text = marker.AddComponent<TextMesh>();
            text.text = UiText.T("Ressourcenland");
            text.color = new Color(1f, .82f, .55f);
            text.anchor = TextAnchor.MiddleCenter;
            text.characterSize = .26f;
            text.fontSize = 34;
            marker.transform.rotation = Quaternion.Euler(0, 180, 0);
            if (OpenWorldPilotRuntimeEnabled)
            {
                position.z += 2.2f;
                position.y = GroundHeight(position.x, position.z) + 1.65f;
                marker.transform.position = position;
                text.characterSize = .064f;
                var post = Shape(PrimitiveType.Cube, "Wildwood gate post",
                    position + new Vector3(0f, -.85f, .14f), new Vector3(.14f, 1.9f, .14f), new Color(.26f, .16f, .09f));
                post.SetParent(marker.transform, true);
                var board = Shape(PrimitiveType.Cube, "Wildwood waypost",
                    position + Vector3.forward * .08f, new Vector3(2.40f, .48f, .09f), new Color(.16f, .10f, .07f));
                board.SetParent(marker.transform, true);
            }
            _resourceSign = marker.transform;
        }

        private void ResumeResourceLand()
        {
            if (PilotBridgeActive)
            {
                // A bridge checkpoint parks the village. Project the saved deck
                // before the first render, without ticking or rewriting the save.
                if (_storageFault) return;
                if (!ShowPilotBridgeHero(out var fault))
                {
                    if (fault != null) Debug.LogException(fault);
                    FailResourceLand(() => UiText.T("Der gespeicherte Open-World-Weg ist nicht verfügbar."));
                    _storageFault = true;
                    return;
                }
                var pose = OpenWorldPilotProjection.Capture(_game);
                _pilotBridgeLastX = pose.WorldXmm;
                _pilotBridgeLastZ = pose.WorldZmm;
                if (_cameraRig != null)
                {
                    _cameraRig.SetContext(false, false, false, Vector3.zero);
                    RefreshCameraOccluders();
                    _cameraRig.SnapToTarget();
                }
                return;
            }
            if (_storageFault || !_game.Progression.ResourceLandRoute.HasValue) return;
            if (ResourceLandAvailable) _resourceRequested = true;
            else FailResourceLand(() => UiText.T("Der gespeicherte Wildwood-Weg ist nicht verfügbar."));
        }

#if UNITY_EDITOR
        /// <summary>PlayMode fault probe (#303): thrown between the loaded Wildwood and the hero's first frame there.</summary>
        private static Action _resourceBeforeBindFaultForTests;
        private static Action _resourceBeforeOutdoorLoadFaultForTests;
        private static Action _resourceEntryFaultForTests;
#endif

        private void FailResourceLand(System.Func<string> message)
        {
            _resourceBusy = false;
            SetMessage(message);
            // Keep a saved excursion intact if its required layout or destination cannot be loaded.
            if (_game.Progression.ResourceLandRoute.HasValue) _storageFault = true;
        }

        private bool QueueResourceLand()
        {
            if (_resourceBusy || _resourceRequested || _pilotReturnRequested || _mansionRequest.HasValue || _mansionCandleRequested ||
                _mansionTravelerRequested || _mansionGuestBookRequested || _storageFault) return false;
            if(OpenWorldPilotRuntimeEnabled&&_resourceLand==null&&_game.CanBeginPilotNorthReturn)return StartPilotNorth(true);
            if(PilotCliffActive)return _game.Progression.PilotCliffVisit.Value.DistanceMm==0&&FinishPilotCliff();
            if(CanStartPilotCliff)return StartPilotCliff();
            if(CanStartPilotNorth)return StartPilotNorth(false);
            if(CanStartPilotSouth)return StartPilotNorth(false,true);
            if (_resourceLand == null && (!ResourceLandAvailable || !ImguiLayerVisible ||
                _villageBoardOpen || _sitePanelOpen || _orselPanelOpen ||
                !ResourceLandExpedition.CanDepart(_game))) return false;
            if (OpenWorldPilotRuntimeEnabled && _resourceLand == null) return StartPilotBridgeDeparture();
            if (_resourceLand != null)
            {
                if (_mansionEntrance != null && _resourceLand.CanSetMansion)
                {
                    _mansionRequest = !_resourceLand.InMansion;
                    return true;
                }
                if (!_resourceLand.AtReturn || _resourceLand.InMansion || !_resourceDepartureScene.IsValid() ||
                    !_resourceDepartureScene.isLoaded) return false;
                if (OpenWorldPilotRuntimeEnabled)
                {
                    if (!CanWalkToBridge || !EnsurePilotBridgeSurface()) return false;
                    _pilotReturnRequested = true;
                    return true;
                }
            }
            _resourceRequested = true;
            return true;
        }

        private bool CanTalkToMansionLanternkeeper => _mansionLanternkeeper != null &&
            _resourceLand?.CanReceiveMansionCandle == true;

        private bool CanSetMansionCandle => _mansionCandle != null && _resourceLand?.CanPlaceMansionCandle == true;
        private bool ShowMansionHandover => _mansionLanternkeeper != null && _resourceLand != null &&
            !_resourceLand.InMansion && _resourceLand.AtMansionApproach &&
            _game.Progression.MansionCandleReceived && !_game.Progression.MansionCandlePlaced;

        private bool QueueMansionCandle()
        {
            if (_resourceBusy || _resourceRequested || _storageFault || _mansionCandleRequested ||
                _mansionTravelerRequested || _mansionGuestBookRequested || _mansionRequest.HasValue ||
                !(CanTalkToMansionLanternkeeper || CanSetMansionCandle)) return false;
            _mansionCandleRequested = true;
            return true;
        }

        private bool CanTalkToMansionTraveler => _mansionTraveler != null && _mansionBowl != null &&
            _resourceLand?.CanHearMansionTraveler == true;

        private bool CanPickUpMansionBowl => _mansionBowl != null && _resourceLand?.CanTakeMansionBowl == true;

        // Elin's line stays readable while the bowl can still be taken, even if the accepted step carried the hero on.
        private bool ShowMansionTraveler => _mansionTraveler != null && _game.Progression.MansionTravelerHeard &&
            (_resourceLand?.AtMansionTraveler == true || CanPickUpMansionBowl);

        private bool QueueMansionTraveler()
        {
            if (_resourceBusy || _resourceRequested || _storageFault || _mansionCandleRequested ||
                _mansionTravelerRequested || _mansionGuestBookRequested || _mansionRequest.HasValue ||
                !(CanTalkToMansionTraveler || CanPickUpMansionBowl)) return false;
            _mansionTravelerRequested = true;
            return true;
        }

        private bool CanInspectMansionGuestBook => _mansionGuestBook != null &&
            _resourceLand?.CanInspectMansionGuestBook == true;

        private bool ShowMansionGuestBookClue => _mansionGuestBook != null &&
            _resourceLand?.AtMansionGuestBook == true && _game.Progression.MansionGuestBookMatched;

        private bool QueueMansionGuestBook()
        {
            if (_resourceBusy || _resourceRequested || _storageFault || _mansionRequest.HasValue ||
                _mansionCandleRequested || _mansionTravelerRequested || _mansionGuestBookRequested ||
                MansionCurseAction() == null) return false;
            _mansionGuestBookRequested = true;
            return true;
        }

        private void PublishBridgeLanding()
        {
            _pilotBridgeLandingPending = false;
            _resourceBusy = false;
            FollowHeroLight();
            UpdateWorldCamera();
            UpdateHud();
            UpdateMenu();
        }

        private bool PollResourceLand()
        {
            if(PilotHiddenFjordActive)return PollPilotHiddenFjord();
            if(PollPilotHiddenFjordEscortEntry())return true;
            if(PilotCityActive)return PollPilotCity();
            if(_pilotCityCancelled&&!_game.IsPilotRoadCityPassage)_pilotCityCancelled=false;
            if(PilotRoadActive)return PollPilotRoad();
            if(_pilotRoadCancelled&&!_game.IsPilotStationRoadPassage)_pilotRoadCancelled=false;
            // A pending return owns the busy flag for just one frame. If its
            // views vanished, hand control to the normal recovery poll without
            // stepping, saving or drawing through the missing presentation.
            if (_forestBridgeStep != null && !LiveWildwoodScene)
            {
                _forestBridgeStep = null;
                _resourceBusy = _pilotReturnRequested = false;
                _resourceTouch.Reset();
                return true;
            }
            if (WaitForWildwoodScene()) return true;
            if(PilotCliffActive&&!_resourceBusy&&_resourceLand!=null)return PollPilotCliff();
            if(PilotNorthActive&&!_resourceBusy&&(_resourceLand!=null||PilotNorthReverse))return PollPilotNorth();
            if (PilotBridgeActive && !_resourceBusy) return PollPilotBridge();
            // Give the inventory the same priority as on the bridge itself.
            // OpenMenu releases the pending step. Keep polling the modal until
            // it closes, without accumulating movement or spending a sky tick.
            if ((_forestBridgeStep != null || (_resourceLand != null && MenuOpen)) && PollMenuInput())
            {
                _pilotReturnRequested = false;
                _resourceTouch.Reset();
                _resourceAccumulator = 0f;
                UpdateMenu();
                return true;
            }
            if (Input.GetKeyDown(KeyCode.J) && QueueResourceLand() && PilotBridgeActive) return true;
            if(PilotCliffActive&&!_resourceBusy&&_resourceLand!=null)return PollPilotCliff();
            if(PilotNorthActive&&!_resourceBusy&&(_resourceLand!=null||PilotNorthReverse))return PollPilotNorth();
            if (Input.GetKeyDown(KeyCode.E) && !QueueMansionCandle() && !QueueMansionTraveler())
            {
                // #277 step 3: the guest book keeps its key; a Wildwood gathering spot takes E when nothing else does.
                if (!QueueMansionGuestBook()) QueueWildwoodGather();
            }
            if (_resourceRequested && !_resourceBusy)
            {
                _resourceRequested = false;
                if (_resourceLand != null) { _resourceBusy = true; StartCoroutine(ReturnFromResourceLand()); }
                else if (_game.Progression.ResourceLandRoute.HasValue || ResourceLandExpedition.CanDepart(_game))
                { _resourceBusy = true; StartCoroutine(EnterResourceLand()); }
                return true;
            }
            if (_resourceBusy && _forestBridgeStep == null)
            {
                if (!PilotNorthActive && _resourceHudCanvas != null) _resourceHudCanvas.enabled = false;
                if (_resourceTouch.IsCaptured)
                {
                    bool held = false;
                    for (int i = 0; i < Input.touchCount; ++i)
                    {
                        var touch = Input.GetTouch(i);
                        if (touch.fingerId == _resourceTouch.FingerId &&
                            (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary)) held = true;
                    }
                    if (!held) _resourceTouch.Reset();
                }
                // Publish the saved landing after checking contact ownership.
                // The next poll can walk from it.
                if (_pilotBridgeLandingPending) PublishBridgeLanding();
                return true;
            }
            if (_resourceLand == null) { ReleaseResourceHud(); return false; }
            if (Input.GetKeyDown(KeyCode.Space)) QueueWildwoodStrike();
            if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift)) QueueWildwoodDodge();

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
                if(ResourceHudVisible&&Input.GetMouseButtonDown(0)&&layout.IsWithinSafeArea(Input.mousePosition))
                    TryWildwoodTouch(layout,layout.ToGuiTouch(Input.mousePosition),TouchPhase.Began);
            }
            else _orbitMouseHeld = false;
            if (_cameraRig != null) _cameraRig.BeginTouchFrame();
            bool fingerPresent = false;
            for (int i = 0; i < Input.touchCount; i++)
            {
                var touch = Input.GetTouch(i);
                bool insideSafeArea = layout.IsWithinSafeArea(touch.position);
                Vector2 point = layout.ToGuiTouch(touch.position);
                if (insideSafeArea) TryWildwoodTouch(layout, point, touch.phase);
                // The rig sees every finger; one that starts on a panel of the expedition does not start a gesture.
                if (_cameraRig != null)
                    _cameraRig.ObserveTouch(touch.fingerId, touch.phase, point, insideSafeArea && !ResourceLandControlsAt(layout, point, true));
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
            if (_forestBridgeStep != null)
            {
                var step = _forestBridgeStep;
                _forestBridgeStep = null;
                _resourceBusy = false;
                bool west = _pilotReturnRequested || OpenWorldPilotBridge.WantsWildwoodReturn(x, z);
                _pilotReturnRequested = false;
                if (west && _resourceLand == step && CanWalkToBridge && step.AtBridgeAnchor)
                {
                    _resourceBusy = true;
                    StartCoroutine(ReturnFromResourceLand());
                    if (_pilotBridgeLandingPending) PublishBridgeLanding();
                    return true;
                }
            }
            _resourceAccumulator += Mathf.Min(Time.deltaTime, .25f);
            for (int i = 0; i < CatchUpLimit && _resourceAccumulator >= TickSeconds; i++)
            {
                _resourceAccumulator -= TickSeconds;
                bool align = (_pilotReturnRequested || OpenWorldPilotBridge.WantsWildwoodReturn(x, z)) &&
                    CanWalkToBridge && EnsurePilotBridgeSurface();
                if (!align) _pilotReturnRequested = false;
                bool ordinaryHubStep = !_wildwoodDodge && _resourceLand.ActiveEncounterIndex < 0;
                StepWildwoodTick(x, z, align);
                if (_storageFault) break;
                if (align && CanWalkToBridge && _resourceLand.AtBridgeAnchor)
                {
                    _resourceBusy = true;
                    ShowResourceLandHero();
                    // The synchronous return would replace the last interpolated
                    // step in this same frame. An idle arrival needs no delay.
                    if (_resourcePreviousXmm != _resourceLand.Xmm || _resourcePreviousZmm != _resourceLand.Zmm)
                    {
                        _forestBridgeStep = _resourceLand;
                        UpdateWildwoodCameraContext();
                        FollowHeroLight();
                        UpdateWorldCamera();
                    }
                    else
                    {
                        _pilotReturnRequested = false;
                        StartCoroutine(ReturnFromResourceLand());
                    }
                    return true;
                }
                // A normal outward step into the authored hub gate owns the next frame.
                // Keep the existing interaction, story and Core anchor checks; proximity alone is not consent.
                if (!align && ordinaryHubStep && (TryWalkPilotHubFromWildwood(x, z) ||
                    TryWalkPilotCliffFromWildwood(x, z))) return true;
            }
            // The hero has come to rest: the first quiet frame writes the stretch he just walked.
            // An engaged guard keeps the fight in memory; its fixed points (spotting, hits, rewards) save at once.
            if (_resourceUnsaved && x == 0 && z == 0 && _resourceLand.ActiveEncounterIndex < 0 && !_storageFault) SaveCharacter();
            ShowResourceLandHero();
            UpdateWildwoodCameraContext();
            RefreshWorldSky();
            FollowHeroLight();
            // The step of the last tick, not of this frame: the walk cycle holds between two ticks.
            AnimateActor(_hero, _resourceLand.Xmm - _resourcePreviousXmm, _resourceLand.Zmm - _resourcePreviousZmm);
            RefreshResourceHud(layout);
            return true;
        }

        // Expedition input owns the frame, so the village camera context is not refreshed here.
        private void UpdateWildwoodCameraContext()
        {
            if (_cameraRig == null) return;
            bool moving = _resourceLand.Xmm != _resourcePreviousXmm || _resourceLand.Zmm != _resourcePreviousZmm;
            bool engaged = _resourceLand.ActiveEncounterIndex >= 0;
            Bounds? impact = null;
            if (engaged && _resourceLand.EncounterWindup > 0 && _wildwoodWarning != null && _wildwoodWarning.enabled)
            {
                Vector3 centre = _cameraRig.NativePoint(_wildwoodWarning.transform.position);
                float diameter = CombatV2Rules.EnemyImpactReachMm * .002f;
                impact = new Bounds(centre, new Vector3(diameter, 0f, diameter));
            }
            _cameraRig.SetContext(moving, engaged, false, Vector3.zero, impact);
        }

        /// <summary>The expedition draws its own three panels; the move pad exists for fingers only.</summary>
        private static bool ResourceLandPanelAt(ArenaHudLayout layout, Vector2 point, bool touch)
        {
            return layout.StatusPanelRect.Contains(point) || layout.ContextActionRect.Contains(point) ||
                (touch && layout.MoveRect.Contains(point));
        }

        private bool ResourceLandControlsAt(ArenaHudLayout layout, Vector2 point, bool touch)
        {
            return ResourceLandPanelAt(layout, point, touch) || WildwoodControlAt(layout, point) ||
                ((CanTalkToMansionLanternkeeper || ShowMansionHandover || ShowMansionTraveler) &&
                    MansionTalkRect(layout).Contains(point)) ||
                (ShowMansionGuestBookClue && MansionBookRect(layout).Contains(point));
        }

        private void HandleResourceLandZoom(ArenaHudLayout layout, Vector2 screenPosition, float steps)
        {
            if (_cameraRig == null || steps == 0f || !layout.IsWithinSafeArea(screenPosition) ||
                ResourceLandControlsAt(layout, layout.ToGuiTouch(screenPosition), false)) return;
            _cameraRig.ZoomSteps(steps);
        }

        /// <summary>Right-drag orbit as in the village; a drag that starts on a panel turns nothing.</summary>
        private void HandleResourceLandOrbit(ArenaHudLayout layout, Vector2 screenPosition, bool pressed, bool held)
        {
            if (!held || _cameraRig == null) { _orbitMouseHeld = false; return; }
            Vector2 point = layout.ToGuiTouch(screenPosition);
            if (pressed)
            {
                _orbitMouseHeld = layout.IsWithinSafeArea(screenPosition) && !ResourceLandControlsAt(layout, point, false);
                _orbitMouse = point;
                return;
            }
            if (!_orbitMouseHeld) return;
            _cameraRig.Orbit(point - _orbitMouse);
            _orbitMouse = point;
        }

        private void StepResourceLand(long x, long z) => StepWildwoodTick(x, z, false);

        private void StepWildwoodTick(long x, long z, bool align)
        {
            // One sky tick per live fixed step; never while another scene owns the frame, and nothing else ticks then either.
            if (!LiveWildwoodScene) return;
            _resourceLand.AdvanceSkyTick();
            bool phaseChanged = false;
            _resourcePreviousXmm = _resourceLand.Xmm; _resourcePreviousZmm = _resourceLand.Zmm; _resourcePreviousYmm = _resourceLand.Ymm;
            if (_mansionRequest.HasValue)
            {
                bool enter = _mansionRequest.Value;
                _mansionRequest = null;
                if (_mansionEntrance != null) phaseChanged = _resourceLand.TrySetMansion(enter);
            }
            if (_mansionCandleRequested)
            {
                _mansionCandleRequested = false;
                if (_mansionCandle != null && _resourceLand.TryPlaceMansionCandle())
                {
                    _mansionCandle.gameObject.SetActive(true);
                    phaseChanged = true;
                }
                else if (_mansionLanternkeeper != null && _resourceLand.TryReceiveMansionCandle())
                {
                    phaseChanged = true;
                }
            }
            if (_mansionTravelerRequested)
            {
                _mansionTravelerRequested = false;
                if (CanTalkToMansionTraveler && _resourceLand.TryHearMansionTraveler())
                    phaseChanged = true;
                else if (CanPickUpMansionBowl && _resourceLand.TryTakeMansionBowl())
                {
                    _mansionBowl.gameObject.SetActive(false);
                    phaseChanged = true;
                }
            }
            if (_mansionGuestBookRequested)
            {
                _mansionGuestBookRequested = false;
                phaseChanged |= UseMansionCurseAction();
            }
            if (_gatherRequested)
            {
                _gatherRequested = false;
                ProcessWildwoodGather();
                phaseChanged = true;
            }
            bool moved = align && CanWalkToBridge
                ? _resourceLand.StepToBridgeAnchor(_game.Progression.MoveSpeedBp)
                : _resourceLand.MoveEncounterPlayer(x, z, _game.Progression.MoveSpeedBp, _wildwoodDodge);
            if (align && !moved && !_resourceLand.AtBridgeAnchor) _pilotReturnRequested = false;
            phaseChanged |= AdvanceWildwoodCombat(x, z);
            // After combat: a defeat moves an indoor hero back outside without passing the door.
            _atmosphere?.SyncWildwoodRegion(_resourceLand.UnderMansionRoof);
            RefreshGatherViews();
            moved |= _resourceLand.Xmm != _resourcePreviousXmm || _resourceLand.Zmm != _resourcePreviousZmm;
            // Entering or leaving the forecourt is a fixed point and is written at once. A step only marks the
            // route as unsaved; it is written when the hero rests, when the app pauses or quits, and on the way home.
            if (phaseChanged) SaveCharacter();
            else if (moved) _resourceUnsaved = true;
            TraceExteriorStep();
        }

        private IEnumerator EnterResourceLand()
        {
            bool resuming = _game.Progression.ResourceLandRoute.HasValue;
            var data = Resources.Load<TextAsset>(ResourceLandLayout);
            ResourceLandExpedition layout = null;
            try { if (data != null) layout = new ResourceLandExpedition(data.bytes,OpenWorldPilotRuntimeEnabled); }
            // The layout refuses foreign or damaged bytes with InvalidDataException, which is not an IOException.
            // Without it the coroutine would end here and leave _resourceBusy set, freezing the village.
            catch (Exception e) when (e is InvalidDataException || e is IOException || e is ArgumentException)
            { Debug.LogError("Ressourcenland input rejected: " + e.Message); }
            if (layout == null)
            {
                FailResourceLand(() => UiText.T("Der Weg ins Ressourcenland ist derzeit gesperrt."));
                yield break;
            }

            _resourceDepartureScene = SceneManager.GetActiveScene();
            _resourceDepartureRotation = _hero.rotation;
            _resourceScene = default;
            // During recovery the visible hero is still in the forest. Only
            // the parked village pose is a valid fallback before binding.
            _resourceDeparturePosition = OpenWorldPilotRuntimeEnabled ? ResourceVillageGatePose() : _hero.position;
            if (_sun != null) _resourceSunWasEnabled = _sun.enabled;
            if (_hudCanvas != null) _resourceHudWasEnabled = _hudCanvas.enabled;
            _resourceFarPlane = _camera.farClipPlane;
            yield return LoadWildwoodContent();
            if (_resourceOutdoorLoadFault != null)
            {
                var loadFault = _resourceOutdoorLoadFault;
                _resourceOutdoorLoadFault = null;
                yield return AbandonWildwoodEntry(layout, loadFault);
                yield break;
            }
            if (!_resourceScene.IsValid() || !_resourceScene.isLoaded)
            {
                SceneManager.sceneLoaded -= CaptureResourceLandScene;
                FailResourceLand(() => UiText.T("Das Ressourcenland konnte nicht geladen werden."));
                yield break;
            }
            GameObject[] importedRoots = null;
            bool bound = false;
            Exception fault = null;
            try
            {
#if UNITY_EDITOR
                _resourceBeforeBindFaultForTests?.Invoke();
#endif
                importedRoots = BindWildwoodRoots(layout);
                bound = !(_game.Progression.ResourceLandRoute?.InMansion == true && _mansionEntrance == null) && (PilotBridgeActive ? OpenWorldPilotBridge.TryCompleteDeparture(_game, layout) : layout.TryBind(_game));
            }
            catch (Exception e) { fault = e; }
            if (fault == null && !bound)
            {
                if (PilotBridgeActive)
                {
                    yield return AbandonWildwoodEntry(layout, null);
                    yield break;
                }
                yield return ReleaseWildwoodContent();
                // A saved route that no expedition can bind would lock the game at every start (owner 2026-12-12): forget it.
                try { if (ResourceLandExpedition.ForgetRoute(_game)) SaveCharacter(); }
                catch (Exception e) { Debug.LogException(e); }
                FailResourceLand(() => UiText.T("Der gespeicherte Weg passt nicht zum Wildwood-Eingang. Du bist zurück in Aschengrenze."));
                yield break;
            }
            if (fault == null)
            {
                try { CommitWildwoodEntry(layout, importedRoots, resuming); if (OpenWorldPilotRuntimeEnabled) RefreshPilotWildwoodBackdrop(); }
                catch (Exception e) { fault = e; }
            }
            if (fault != null)
            {
                // Play 1.0.3 on the owner's stream (#303): such an exception ended this coroutine with _resourceBusy set, and the
                // hero stood in the village without HUD behind UiText.T("Rückkehr nach Aschengrenze …") until the app was closed.
                Debug.LogException(fault);
                yield return AbandonWildwoodEntry(layout, fault);
            }
        }

        private IEnumerator LoadLegacyWildwoodScene()
        {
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
                if (!PilotBridgeActive && !PilotNorthActive)
                {
                    camera.cullingMask = 0;
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = new Color(.075f, .086f, .079f);
                    if (showHud) _hudCanvas.enabled = false;
                    RenderSettings.fog = false;
                    if (departurePost) post.renderPostProcessing = false;
                }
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
        }

        /// <summary>Binds the loaded Wildwood's roots (paving, mansion props, lights, offset) and returns them.</summary>
        private GameObject[] BindWildwoodRoots(ResourceLandExpedition layout)
        {
            ClearMansionBindings();
            var importedRoots = OpenWorldPilotRuntimeEnabled ? _outdoorWildwood.Roots : _resourceScene.GetRootGameObjects();
            foreach (var root in importedRoots)
            {
                if (root.name == "Wildwood" && root.transform.Find("Wildwood - Pilgerpflaster") == null)
                    AttachWildwoodPilgerpfadAt(root.transform, layout, OpenWorldPilotRuntimeEnabled ? ResourceLandOffset : Vector3.zero);
                if (root.name == "Bauwerke")
                {
                    var entrance = root.transform.Find("HauntedMansion_Seitenpfad/Mansion_Eingang");
                    if (entrance != null && entrance.GetComponent<MeshRenderer>() != null) _mansionEntrance = entrance;
                    _mansionLanternkeeper = root.transform.Find("HauntedMansion_Seitenpfad/Mansion_Laternenmeister");
                    _mansionTraveler = root.transform.Find("HauntedMansion_Seitenpfad/Mansion_Reisender");
                    _mansionBowl = root.transform.Find("HauntedMansion_Seitenpfad/Mansion_Holzschale");
                    if (_mansionBowl != null) _mansionBowl.gameObject.SetActive(!_game.Progression.MansionBowlTaken);
                    _mansionGuestBook = root.transform.Find(
                        "HauntedMansion_Seitenpfad/Mansion_WestbibliothekLesezimmer/Mansion_Leseplatz/Offenes_Buch");
                    _mansionCandle = root.transform.Find("HauntedMansion_Seitenpfad/Mansion_LoreKerze");
                    if (_mansionCandle != null)
                        _mansionCandle.gameObject.SetActive(_game.Progression.MansionCandlePlaced);
                    var mansion = root.transform.Find("HauntedMansion_Seitenpfad");
                    if (mansion != null) _mansionBoards = Array.FindAll(mansion.GetComponentsInChildren<BoxCollider>(true),
                        box => box.name.StartsWith("SM_Wood_Internal_Floor", StringComparison.Ordinal));
                    BindMansionDetail(mansion);
                }
                // The Wildwood shares the world's moon: its authored daylight key stays off.
                foreach (var light in root.GetComponentsInChildren<Light>(true))
                    if (light.type == LightType.Directional) light.enabled = false;
                foreach (var previewCamera in root.GetComponentsInChildren<Camera>(true)) previewCamera.enabled = false;
                foreach (var listener in root.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                if (!OpenWorldPilotRuntimeEnabled) root.transform.position += ResourceLandOffset;
            }
            return importedRoots;
        }

        private Vector3 ResourceVillageGatePose()
        {
            float gateX = _game.PlayerXmm * .001f, gateZ = _game.PlayerZmm * .001f;
            return new Vector3(gateX, 1.05f + GroundHeight(gateX, gateZ) + WalkSurfaceHeight(gateX, gateZ), gateZ);
        }

        /// <summary>Hands the frame to the bound Wildwood: active scene, camera, views, first save and the hero's first pose.</summary>
        private void CommitWildwoodEntry(ResourceLandExpedition layout, GameObject[] importedRoots, bool resuming)
            => CommitWildwoodEntryCore(layout, importedRoots, resuming, false);

        private void CommitWildwoodEntryCore(ResourceLandExpedition layout, GameObject[] importedRoots, bool resuming,
            bool preserveLiveHubTouch, Quaternion? liveHubHeading = null)
        {
            RegisterResourceExterior(importedRoots);
            CollectResourcePaving(importedRoots);
            // The boards were moved with their roots by the offset above; raycasts must see the new poses.
            if (_mansionBoards.Length > 0) Physics.SyncTransforms();
            _resourceDeparturePosition = ResourceVillageGatePose();
            if (!OpenWorldPilotRuntimeEnabled) SceneManager.SetActiveScene(_resourceScene);
            // Ambient, fog and the moon key come from the world sky (Dauernacht), not from a fixed day look.
            // Sun, HUD and far plane of the village were remembered before the binding (EnterResourceLand).
            if (_hudCanvas != null) _hudCanvas.enabled = false;
            _camera.farClipPlane = 760f;
            _pendingSkills.Clear();
            _pendingPickup = false;
            _pendingDodge = _pendingFlask = _pendingHeal = false;
            bool coldEntry = resuming && !preserveLiveHubTouch;
            if (!OpenWorldPilotRuntimeEnabled || coldEntry)
            {
                ReleasePresentationTouches();
                _resourceTouch.Reset();
            }
            else _meleeChain.Clear();
            _resourceAccumulator = 0f;
            _resourceLand = layout;
            bool initializeGatherSeed = !resuming || !layout.HasGatherSeed;
            if (initializeGatherSeed)
            {
                var route = _game.Progression.ResourceLandRoute.Value;
                layout.SetGatherSeed(unchecked(route.VillageSeed ^ route.ParkedTick * 0x9E3779B97F4A7C15UL),
                    preserveUses: resuming);
            }
            CreateWildwoodViews();
#if UNITY_EDITOR
            _resourceEntryFaultForTests?.Invoke();
#endif
            _resourcePreviousXmm = layout.Xmm; _resourcePreviousZmm = layout.Zmm; _resourcePreviousYmm = layout.Ymm;
            if (!resuming || initializeGatherSeed) SaveCharacter();
            if(PilotCliffActive)
            {
                if(!ShowPilotCliffHero())
                    throw new InvalidOperationException("Saved cliff route cannot be displayed.");
            }
            else if (coldEntry && PilotNorthActive && !PilotNorthReverse)
            {
                // The expedition is parked at the woodland edge while the
                // saved traveller is partway across the connector. The lens
                // must never acquire that parked pose, even for one frame.
                PlaceOutdoorWildwood(ResourceLandOffset +
                    new Vector3(layout.Xmm, layout.Ymm, layout.Zmm) * .001f);
                if (!ShowPilotNorthHero())
                {
                    // A missing surface must leave the saved journey intact.
                    FailResourceLand(() => UiText.T("Der gespeicherte Nordweg kann nicht dargestellt werden."));
                    UpdateHud();
                    return;
                }
            }
            else ShowResourceLandHero();
            _hero.rotation = liveHubHeading ?? (OpenWorldPilotRuntimeEnabled && !resuming ? _resourceDepartureRotation : Quaternion.Euler(0, 90, 0));
            if (_cameraRig != null) { _cameraRig.SetOccluders(null); if (!OpenWorldPilotRuntimeEnabled || coldEntry) _cameraRig.SnapToTarget(); }
            RefreshWorldSky();
            _atmosphere?.SyncWildwoodRegion(layout.UnderMansionRoof);
            _resourceBusy = false;
            RefreshResourceHud(CurrentHudLayout());
        }

        /// <summary>
        /// #303: an entry that broke after Wildwood loaded hands the village back instead of freezing behind the banner. Fresh
        /// or resumed, the hero comes home and the village stays playable: Play 1.0.4 kept a resumed route and raised the storage
        /// fault, and a fault that repeats on every start then locked the whole game (owner 2026-12-12). The route is dropped and
        /// the village written; what the expedition earned stays. The message names the exception for the next device report.
        /// </summary>
        private IEnumerator AbandonWildwoodEntry(ResourceLandExpedition layout, Exception fault)
        {
            // A failed return-to-forest attempt is still a valid return bridge.
            // No new expedition owns the player yet. Keep the deck, its touch
            // owner and the already saved anchor until the player steps away.
            if (PilotBridgeActive && _game.Progression.OpenWorldPilotTransit.Value.Returning &&
                _game.ActiveResourceLand == null && !_game.Progression.ResourceLandRoute.HasValue)
            {
                ClearMansionBindings();
                _resourceScene = default;
                _pilotBridgeLoadAttempted = true;
                _pilotBridgeAccumulator = 0f;
                _game.SetMoveInput(0, 0);
                string reason = fault == null ? string.Empty : " (" + fault.GetType().Name + ")";
                FailResourceLand(() => (UiText.English
                    ? "Wildwood unavailable. You are still on the bridge. Step back to try again."
                    : "Der Wildwald ist gesperrt. Du bist noch auf der Brücke. Geh für einen neuen Versuch kurz zurück.") + reason);
                UpdateHud();
                yield break;
            }
            // Until TryCompleteDeparture binds the expedition the Core still owns
            // the village. The most recent frame, however, shows the far end of the bridge.
            bool releasedBridge = PilotBridgeActive && OpenWorldPilotBridge.TryAbortFailedDeparture(_game);
            if (releasedBridge)
            {
                _pilotVillageArrivalRebaseTick = _game.CurrentTick;
                _pilotBridgeAccumulator = _accumulator = 0f;
                _pilotBridgeLoadAttempted = _pilotBridgeMoved = false;
                _resourceDeparturePosition = ResourceVillageGatePose();
            }
            else if (!layout.AbandonToVillage()) ResourceLandExpedition.ForgetRoute(_game);
            if(OpenWorldPilotRuntimeEnabled){ReleasePilotCliffSurface();ReleasePilotBridgeSurface();}
            ReleaseWildwoodViews();
            _resourceLand = null;
            _resourceExteriorRenderers.Clear();
            _resourceExteriorTerrains.Clear();
            ClearMansionBindings();
            _resourceTouch.Reset();
            if (!OpenWorldPilotRuntimeEnabled && _resourceDepartureScene.IsValid() && _resourceDepartureScene.isLoaded) SceneManager.SetActiveScene(_resourceDepartureScene);
            if (_hero != null) _hero.SetPositionAndRotation(_resourceDeparturePosition, _resourceDepartureRotation);
            if (_camera != null) _camera.farClipPlane = _resourceFarPlane;
            if (_sun != null) _sun.enabled = _resourceSunWasEnabled;
            if (_hudCanvas != null) _hudCanvas.enabled = _resourceHudWasEnabled;
            // The camera must see the village on the first rollback frame,
            // including a failed recovery with no bridge transit left.
            if ((releasedBridge || OpenWorldPilotRuntimeEnabled) && _cameraRig != null)
            {
                RefreshCameraOccluders();
                _cameraRig.SnapToTarget();
            }
            if (releasedBridge) SaveCharacter();
            yield return ReleaseWildwoodContent();
            if (OpenWorldPilotRuntimeEnabled) ReleaseOutdoorWildwood();
            // #337: the exception above is kept with its stack; the player can send it from OPTIONEN.
            if (fault == null)
                FailResourceLand(() => UiText.T("Der gespeicherte Weg passt nicht zum Wildwood-Eingang. Du bist zurück in Aschengrenze."));
            else
                FailResourceLand(() => UiText.T("Das Ressourcenland konnte nicht betreten werden (") + fault.GetType().Name + UiText.T("). Du bist zurück in Aschengrenze. ") +
                             UiText.T("Optionen › Fehlerbericht › Teilen schickt uns die Ursache."));
            try
            {
                if (!releasedBridge) SaveCharacter();
                if (_cameraRig != null) { RefreshCameraOccluders(); _cameraRig.SnapToTarget(); }
                RefreshWorldSky();
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        private void ShowResourceLandHero()
        {
            // Between two ticks the hero glides from where he stood to where he stands, as in the village.
            InterpolateWildwood();
            float alpha = Mathf.Clamp01(_resourceAccumulator / TickSeconds);
            _hero.position = ResourceLandOffset + new Vector3(
                Mathf.Lerp(_resourcePreviousXmm, _resourceLand.Xmm, alpha) * .001f,
                1.05f + Mathf.Lerp(_resourcePreviousYmm, _resourceLand.Ymm, alpha) * .001f,
                Mathf.Lerp(_resourcePreviousZmm, _resourceLand.Zmm, alpha) * .001f);
            Vector3 position = _hero.position;
            position.y = 1.05f + VisibleResourceFloor(position.x, position.z, position.y - 1.05f);
            _hero.position = position;
            if(OpenWorldPilotRuntimeEnabled) { PlaceOutdoorWildwood(position); RefreshPilotWildwoodBackdrop(); }
            ApplyMansionDetail();
        }

        private float VisibleMansionFloor(float x, float z, float terrain)
        {
            if (_resourceLand == null || !_resourceLand.InMansion) return terrain;
            float top = float.NegativeInfinity;
            foreach (var board in _mansionBoards)
            {
                if (board == null || !board.enabled || !board.gameObject.activeInHierarchy) continue;
                Bounds box = board.bounds;
                if (x < box.min.x || x > box.max.x || z < box.min.z || z > box.max.z) continue;
                var ray = new Ray(new Vector3(x, box.max.y + .2f, z), Vector3.down);
                if (board.Raycast(ray, out RaycastHit hit, box.size.y + .4f)) top = Mathf.Max(top, hit.point.y);
            }
            return float.IsNegativeInfinity(top) ? terrain : top;
        }

        /// <summary>Resources key of the private pilgrim paving that OssuaryAuthoring.BuildWildwoodPilgerpfad bakes.</summary>
        internal const string WildwoodPilgerpfadKey = "WildwoodPilgerpfad";

        /// <summary>
        /// Lay the private pilgrim paving (the arrival road and the short walk east of the mansion) on the loaded Wildwood
        /// terrain. Only a picture: no collider, and the Core keeps deciding where the wanderer walks. A checkout without the
        /// private prefab gets nothing, not even an empty holder. The pilgrim scenery (PathDressing.PlanPilgerpfad) hangs under the
        /// same holder and exists exactly when the paving does.
        /// </summary>
        internal static Transform AttachWildwoodPilgerpfad(Transform wildwood, ResourceLandExpedition layout = null)
            => AttachWildwoodPilgerpfadAt(wildwood, layout, Vector3.zero);

        private static Transform AttachWildwoodPilgerpfadAt(Transform wildwood, ResourceLandExpedition layout, Vector3 worldOffset)
        {
            if (wildwood == null || !PassiveArtVisuals.Has(WildwoodPilgerpfadKey)) return null;
            var trail = new GameObject("Wildwood - Pilgerpflaster").transform;
            trail.SetParent(wildwood, false);
            if (PassiveArtVisuals.TryBind(trail, WildwoodPilgerpfadKey))
            {
                // Pilgrim stones, devotion places with cold candle stubs, moss and broken setts beside the paving (pictures only).
                // The roots still have their authored positions here; Unity adds ResourceLandOffset after dressing.
                Func<Vector3, float> ground = null;
                if (layout != null)
                    ground = point => .001f * layout.MansionGroundHeight(
                        Mathf.RoundToInt((point.x-worldOffset.x) * 1000f), Mathf.RoundToInt((point.z-worldOffset.z) * 1000f)) + worldOffset.y;
                PathDressing.DressPilgerpfad(trail, ground);
                return trail;
            }
            if (Application.isPlaying) Destroy(trail.gameObject);
            else DestroyImmediate(trail.gameObject);
            return null;
        }

        private void ClearMansionBindings()
        {
            ClearResourcePaving();
            _mansionEntrance = null;
            _mansionCandle = _mansionLanternkeeper = null;
            _mansionTraveler = _mansionBowl = _mansionGuestBook = null;
            _mansionCandleRequested = _mansionTravelerRequested = _mansionGuestBookRequested = false;
            _mansionBoards = Array.Empty<BoxCollider>();
            _mansionHouse = null; _mansionInterior = _mansionExterior = Array.Empty<LODGroup>(); _mansionRooms = Array.Empty<Renderer>(); _mansionDetail = 0;
        }

        // The mansion's picture budget (#280 step 1, at most 350 000 triangles per frame on the tablet): with the camera more than
        // 6 m outside the house's walls its interior (except the walked floor) shows its last LOD level; with the camera inside,
        // the porch, the lamp posts and the roof do. Only the picture: the rules never see it.
        private Transform _mansionHouse;
        private LODGroup[] _mansionInterior = Array.Empty<LODGroup>(), _mansionExterior = Array.Empty<LODGroup>();
        private Renderer[] _mansionRooms = Array.Empty<Renderer>();
        private int _mansionDetail;
        private const float MansionWallMinX = .22f, MansionWallMaxX = 53.95f, MansionWallMinZ = 8.27f, MansionWallMaxZ = 42.88f;

        private void BindMansionDetail(Transform mansion)
        {
            _mansionHouse = mansion != null ? mansion.Find("Mansion_Hivemind") : null;
            _mansionDetail = 0;
            _mansionInterior = _mansionExterior = Array.Empty<LODGroup>();
            _mansionRooms = Array.Empty<Renderer>();
            if (_mansionHouse == null) return;
            var inside = new System.Collections.Generic.List<LODGroup>();
            var outside = new System.Collections.Generic.List<LODGroup>();
            foreach (Transform group in _mansionHouse)
                foreach (var lod in group.GetComponentsInChildren<LODGroup>(true))
                {
                    if (group.name == "Veranda" || group.name == "Umfeld" || group.name == "Dach") outside.Add(lod);
                    else if (group.name == "EG_Innen" || group.name == "EG_Moebel" || group.name == "OG" || (group.name == "Boeden" &&
                        _mansionHouse.InverseTransformPoint(lod.transform.TransformPoint(lod.localReferencePoint)).y > -6f)) inside.Add(lod);
                }
            _mansionInterior = inside.ToArray();
            _mansionExterior = outside.ToArray();
            var rooms = new System.Collections.Generic.HashSet<Renderer>();
            foreach (var lod in _mansionInterior)
                foreach (var level in lod.GetLODs())
                    foreach (var renderer in level.renderers) if (renderer != null) rooms.Add(renderer);
            // Also the rooms' renderers outside any LOD group, such as the upper floor's flat ceiling (OG_Decke).
            foreach (Transform group in _mansionHouse)
                if (group.name == "EG_Innen" || group.name == "EG_Moebel" || group.name == "OG")
                    foreach (var renderer in group.GetComponentsInChildren<Renderer>(true)) rooms.Add(renderer);
            _mansionRooms = new Renderer[rooms.Count];
            rooms.CopyTo(_mansionRooms);
        }

        private void ApplyMansionDetail()
        {
            if (_mansionHouse == null || _camera == null) return;
            Vector3 eye = _mansionHouse.InverseTransformPoint(_camera.transform.position);
            float ox = Mathf.Max(MansionWallMinX - eye.x, 0f, eye.x - MansionWallMaxX), oz = Mathf.Max(MansionWallMinZ - eye.z, 0f, eye.z - MansionWallMaxZ);
            int detail = ox == 0f && oz == 0f ? 2 : ox * ox + oz * oz > 36f ? 1 : 0;
            if (detail == _mansionDetail) return;
            // From more than 6 m outside the walls the rooms are not drawn at all: forcing their coarsest level would still draw
            // groups that distance alone culls (about 190 000 triangles on the forecourt path). Inside, the porch, the
            // surroundings and the roof draw their coarsest level.
            foreach (var room in _mansionRooms) if (room != null) room.forceRenderingOff = detail == 1;
            foreach (var lod in _mansionExterior) if (lod != null) lod.ForceLOD(detail == 2 ? lod.lodCount - 1 : -1);
            _mansionDetail = detail;
        }

        private IEnumerator ReturnFromResourceLand()
        {
            if (!_resourceDepartureScene.IsValid() || !_resourceDepartureScene.isLoaded ||
                !_resourceLand.AtReturn || (!OpenWorldPilotRuntimeEnabled && !SceneManager.SetActiveScene(_resourceDepartureScene)))
            { _resourceBusy = false; yield break; }
            if (!OpenWorldPilotRuntimeEnabled) yield return ReleaseWildwoodContent();
            if ((!OpenWorldPilotRuntimeEnabled && _resourceScene.isLoaded) ||
                !(OpenWorldPilotRuntimeEnabled ? OpenWorldPilotBridge.TryBeginReturn(_game) : _resourceLand.TryReturn()))
            {
                if (!OpenWorldPilotRuntimeEnabled && _resourceScene.isLoaded) SceneManager.SetActiveScene(_resourceScene);
                FailResourceLand(() => UiText.T("Der Dorfweg konnte nicht bestätigt werden."));
                yield break;
            }
            SaveCharacter();
            ReleaseWildwoodViews();
            if (OpenWorldPilotRuntimeEnabled) _resourceScene = default;
            _resourceLand = null;
            _resourceExteriorRenderers.Clear();
            _resourceExteriorTerrains.Clear();
            ClearMansionBindings();
            if (!PilotBridgeActive) _resourceTouch.Reset();
            if (PilotBridgeActive)
            {
                _pilotBridgeAccumulator = 0f;
                _pilotBridgeMoved = _pilotBridgeLoadAttempted = false;
                var pose = OpenWorldPilotProjection.Capture(_game);
                _pilotBridgeLastX = pose.WorldXmm;
                _pilotBridgeLastZ = pose.WorldZmm;
                PresentBridgeOrReportFailure();
            }
            else _hero.SetPositionAndRotation(_resourceDeparturePosition, _resourceDepartureRotation);
            _camera.farClipPlane = _resourceFarPlane;
            if (_sun != null) _sun.enabled = _resourceSunWasEnabled;
            if (_hudCanvas != null) _hudCanvas.enabled = _resourceHudWasEnabled;
            _accumulator = 0f;
            _regionFade = PilotBridgeActive ? 0f : 1f;
            SetMessage(() => UiText.T("Zurück in Aschengrenze."));
            _atmosphere?.EnterRegion(_game.CurrentAreaId);
            if (_cameraRig != null) { RefreshCameraOccluders(); if (!PilotBridgeActive) _cameraRig.SnapToTarget(); }
            RefreshWorldSky();
            _pilotBridgeLandingPending = PilotBridgeActive && !_storageFault;
            _resourceBusy = _pilotBridgeLandingPending;
        }

        private static Rect MansionTalkRect(ArenaHudLayout layout)
        {
            var action = layout.ContextActionRect;
            return new Rect(action.x, action.y - 68f, action.width, 62f);
        }

        private string ResourceRouteText()
        {
            if(PilotCliffActive)return PilotCliffRouteText();
            // Under the roof a straight-line bearing would point through walls; the way out leads back through the vestibule.
            string approach = ResourceBearing(ResourceLandExpedition.MansionApproachXmm, ResourceLandExpedition.MansionApproachZmm);
            string status = !_resourceLand.InMansion
                ? string.Format(UiText.T("Ressourcenland · Wildwood\nHerrenhaus {0}\nDorfweg {1}"), approach, ResourceBearing(_resourceLand.ReturnXmm, _resourceLand.ReturnZmm))
                : _resourceLand.UnderMansionRoof ? UiText.T("Herrenhaus · Halle\nAusgang durch die Vorhalle") : string.Format(UiText.T("Herrenhaus · Vorplatz\nAusgang {0}"), approach);
            if (_resourceLand.InMansion && _resourceLand.MansionGuestCount > 0)
                status = UiText.T("Herrenhaus") + "\n" + UiText.T("Gäste frei:") + " " +
                    _resourceLand.MansionFreedGuestCount + "/" + _resourceLand.MansionGuestCount +
                    "\n" + UiText.T(_resourceLand.MansionCurseLifted ? "Hausfluch gelöst" : "Hausfluch aktiv");
            if (OpenWorldPilotRuntimeEnabled && !_resourceLand.InMansion)
            {
                var trail = SlateObjective();
                if (trail != null) return trail + "\n" + ResourceBearing(OpenWorldPilotCliffPath.GateXmm, OpenWorldPilotCliffPath.GateZmm);
                var gate = OpenWorldPilotGates.Nearby(_game);
                if (gate != OpenWorldPilotGates.Gate.None && gate != OpenWorldPilotGates.Gate.Village)
                {
                    var check = OpenWorldPilotGates.Check(_game,gate);
                    string name = gate == OpenWorldPilotGates.Gate.AschenzollNorth ? "Aschenzoll / Immergrün" :
                        gate == OpenWorldPilotGates.Gate.RotwellenFjordSouth ? "Rotwellen-Fjord" : (UiText.English ? "Eastern cliffs" : "Ostklippen");
                    string reason = gate==OpenWorldPilotGates.Gate.BlackCityEast ?
                        (CanStartPilotCliff?(UiText.English?"Cliff approach open":"Klippenweg offen"):(UiText.English?"Approach the path marker":"Zum Weganfang gehen")) :
                        check == OpenWorldPilotGates.Status.OriginalStoryLocked ?
                        (UiText.English ? "Story gate locked" : "Geschichtsfreigabe fehlt") :
                        check == OpenWorldPilotGates.Status.BlackCityLunarGateClosed ?
                        (UiText.English ? "Entry requires night and half moon" : "Einreise nur bei Nacht und Halbmond") :
                        check == OpenWorldPilotGates.Status.ReservedNoCoreGate ?
                        (UiText.English ? "Moon condition met; route not connected" : "Mondbedingung erfüllt; Weg noch nicht angebunden") :
                        (UiText.English ? "Existing route not yet connected" : "Bestehender Übergang noch nicht angebunden");
                    status += "\n"+name+" · "+reason;
                }
            }
            return status;
        }

        private bool DrawResourceLandHud(ArenaHudLayout layout)
        {
            if (_resourceSign != null && _resourceSign.TryGetComponent<TextMesh>(out var signText))
            {
                string label = UiText.T("Ressourcenland");
                if (signText.text != label) signText.text = label;
            }
            if (_resourceBusy)
            {
                if (OpenWorldPilotRuntimeEnabled) return true;
                var notice = new Rect((layout.Width - 340f) * .5f, (layout.Height - 54f) * .5f, 340f, 54f);
                GUI.Box(notice, _resourceLand == null ? UiText.T("Der Weg nach Wildwood öffnet sich …") : UiText.T("Rückkehr nach Aschengrenze …"));
                return true;
            }
            if (_resourceLand != null)
            {
                if(PilotCliffActive)
                {
                    if (_game.CanWaitForSlateWindow)
                    {
                        if (GUI.Button(layout.ContextActionRect, UiText.English ? "Wait for night and a half moon" : "Auf Nacht und Halbmond warten"))
                            WaitForSlateWindow();
                        return true;
                    }
                    var action = _game.SlateAction;
                    if (action != SlateStage.None)
                    {
                        if (GUI.Button(layout.ContextActionRect, SlateLabel(action))) PerformSlateAction(action);
                    }
                    else if(PilotUpperCliffActive&&_game.Progression.PilotUpperCliffVisit.Value.DistanceMm==0&&GUI.Button(layout.ContextActionRect,UiText.English?"Return to waiting ledge":"Zurück zum Warteplatz"))FinishPilotUpperCliff();
                    else if(CanStartPilotUpperCliff&&GUI.Button(layout.ContextActionRect,UiText.English?"Follow the opening path":"Dem Weg im Nebel folgen"))StartPilotUpperCliff();
                    else if(!PilotUpperCliffActive&&_game.Progression.PilotCliffVisit.Value.DistanceMm==0&&GUI.Button(layout.ContextActionRect,UiText.English?"Return to resource land":"Zurück ins Ressourcenland"))FinishPilotCliff();
                    return true;
                }
                if(!ResourceHudVisible)DrawWildwoodCombat(layout);
                DrawWildwoodGatherResult(layout);
                if(!ResourceHudVisible)
                {
                    GUI.Box(layout.StatusPanelRect,ResourceRouteText());
                    if (Application.isMobilePlatform) GUI.Box(layout.MoveRect, UiText.T("Bewegen"));
                }
                if (CanTalkToMansionLanternkeeper &&
                    GUI.Button(MansionTalkRect(layout), UiText.T("Mit dem Laternenmeister sprechen")))
                    QueueMansionCandle();
                if (ShowMansionHandover)
                    GUI.Box(MansionTalkRect(layout), UiText.T("Laternenmeister\nNimm diese Kerze. Bring meiner\nSchwester Licht in die Vorhalle."));
                if (ShowMansionTraveler)
                    GUI.Box(MansionTalkRect(layout), _game.Progression.MansionBowlTaken
                        ? UiText.T("Hinweis gefunden\nHolzschale · eingeritzt: Elin")
                        : UiText.T("Reisender\nAuf der Schale steht Elin.\nSo heiße ich wohl."));
                if (ShowMansionGuestBookClue)
                {
                    _mansionBookStyle ??= new GUIStyle(GUI.skin.box) { wordWrap = true, fontSize = 14 };
                    GUI.Box(MansionBookRect(layout), MansionBookText(), _mansionBookStyle);
                }
                if (CanTalkToMansionTraveler || CanPickUpMansionBowl)
                {
                    if (GUI.Button(layout.ContextActionRect, CanTalkToMansionTraveler
                        ? UiText.T("Mit dem Reisenden sprechen") : UiText.T("Holzschale mitnehmen")))
                        QueueMansionTraveler();
                }
                else if (MansionCurseAction() is string mansionAction)
                {
                    if (GUI.Button(layout.ContextActionRect, mansionAction))
                        QueueMansionGuestBook();
                }
                else if (ResourceLandShowsGatherHud)
                {
                    // Drawn from ArenaRuntime.OnGUI; this branch only keeps the context-slot priority.
                }
                else if (CanSetMansionCandle)
                {
                    if (GUI.Button(layout.ContextActionRect, UiText.T("Kerze absetzen"))) QueueMansionCandle();
                }
                else if (_mansionEntrance != null && _resourceLand.CanSetMansion &&
                    GUI.Button(layout.ContextActionRect, _resourceLand.InMansion ? UiText.T("Zurück nach Wildwood") : UiText.T("Mansion-Vorplatz betreten")))
                    QueueResourceLand();
                else if(CanStartPilotCliff&&GUI.Button(layout.ContextActionRect,UiText.English?"Take cliff path":"Klippenweg betreten"))QueueResourceLand();
                else if(CanStartPilotNorth&&GUI.Button(layout.ContextActionRect,UiText.T("Nach Aschenzoll")))QueueResourceLand();
                else if(CanStartPilotSouth&&GUI.Button(layout.ContextActionRect,UiText.T("Nach Rotwellen")))QueueResourceLand();
                else if (_resourceLand.AtReturn && GUI.Button(layout.ContextActionRect, UiText.T("Zurück nach Aschengrenze")))
                    QueueResourceLand();
                return true;
            }
            if(OpenWorldPilotRuntimeEnabled&&_game.CanBeginPilotNorthReturn&&GUI.Button(layout.ContextActionRect,UiText.T("Zurück ins Ressourcenland")))QueueResourceLand();
            else if (ResourceLandAvailable && ResourceLandExpedition.CanDepart(_game) &&
                GUI.Button(layout.ContextActionRect, UiText.T("Ressourcenland betreten")))
                QueueResourceLand();
            return false;
        }

        private string ResourceBearing(long x, long z)
        {
            long dx = x - _resourceLand.Xmm, dz = z - _resourceLand.Zmm;
            long metres = FixedMath.IntegerSqrt(dx * dx + dz * dz) / 1000;
            string north = Math.Abs(dz) < 2600 ? "" : dz > 0 ? "N" : "S";
            string east = Math.Abs(dx) < 2600 ? "" : dx > 0 ? (UiText.English ? "E" : "O") : "W";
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
            if (OpenWorldPilotRuntimeEnabled) { ReleasePilotCliffSurface(); ReleasePilotBridgeSurface(); ReleasePilotNorthSurface(); ReleasePilotRoadSurface(); ReleasePilotCitySurface(); ReleasePilotHiddenFjordSurface(); }
            ReleaseWildwoodViews();
            ClearMansionBindings();
            _resourceExteriorRenderers.Clear();
            _resourceExteriorTerrains.Clear();
            if (OpenWorldPilotRuntimeEnabled) { ReleaseOutdoorWildwood(); return; }
            if (!_resourceScene.IsValid() || !_resourceScene.isLoaded || SceneManager.sceneCount <= 1) return;
            if (SceneManager.GetActiveScene() == _resourceScene &&
                _resourceDepartureScene.IsValid() && _resourceDepartureScene.isLoaded)
                SceneManager.SetActiveScene(_resourceDepartureScene);
            foreach (GameObject root in _resourceScene.GetRootGameObjects()) root.SetActive(false);
            SceneManager.UnloadSceneAsync(_resourceScene);
        }
    }
}
