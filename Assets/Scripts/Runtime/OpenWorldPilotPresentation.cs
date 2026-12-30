using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using AreArpg.Core;
using UnityEngine;
using Input = AreArpg.UnityClient.PlayerDevice;
using UnityEngine.Rendering;

namespace AreArpg.UnityClient
{
    // Separate opt-in modes. The private APK keeps its own save namespace; the
    // approved Pallisade migration preserves the original product and save keys.
    internal static class OpenWorldPilotActivation
    {
#if ASHEN_OPEN_WORLD_PILOT && ASHEN_OPEN_WORLD_PALLISADE
#error Open World private and Pallisade modes are mutually exclusive.
#endif
#if ASHEN_OPEN_WORLD_PILOT
        internal const bool Enabled = true;
        internal const bool PrivateMode = true;
        internal static bool MatchesIdentity(string company,string product) =>
            company == "OC_OpenWorldPilot_20261224" && product == "OpenWorldPilotGame_20261224";
#elif ASHEN_OPEN_WORLD_PALLISADE
        internal const bool Enabled = true;
        internal const bool PrivateMode = false;
        internal static bool MatchesIdentity(string company,string product) =>
            company == "OuroborosCollective" && product == "ARE Ashen Crypt";
#else
        internal const bool Enabled = false;
        internal const bool PrivateMode = false;
        internal static bool MatchesIdentity(string company,string product) => false;
#endif
        internal static bool Active => Enabled && MatchesIdentity(Application.companyName,Application.productName);
        internal static bool UsesPrivateSaveSlot => Active && PrivateMode;
    }

    public sealed partial class ArenaRuntime
    {
        private static bool OpenWorldPilotRuntimeEnabled => OpenWorldPilotActivation.Active;
        private OpenWorldPilotBridgeSurface _pilotBridgeSurface;
        private Material _pilotBridgeFallback;
        private bool _pilotBridgeLoadAttempted, _pilotBridgeMoved;
        private float _pilotBridgeAccumulator;
        private long _pilotBridgeLastX, _pilotBridgeLastZ;
        private ulong? _pilotVillageArrivalRebaseTick;
        private bool PilotBridgeActive => OpenWorldPilotRuntimeEnabled && _game != null && _game.Progression.OpenWorldPilotTransit.HasValue;

        // Exact pilot geometry exported from the actual native source terrain, held exclusively as a presentation.
        private bool EnsurePilotBridgeSurface()
        {
            if (_pilotBridgeSurface != null) return true;
            if (!OpenWorldPilotActivation.Active) return false;
            var bytes = Resources.Load<TextAsset>(OpenWorldPilotBridgeSurface.Asset);
            if (bytes == null) return false;
            try
            {
                // The original native Wildwood terrain actually uses this dark ash texture.
                // Match it along the connector instead of the bright snow variant.
                Material material = Resources.Load<Material>("ARE/Visuals/WoodlandGround") ?? WorldSurfacePresentation.AshSnow;
                if (material == null)
                {
                    var shader = Shader.Find("Universal Render Pipeline/Lit");
                    if (shader == null) return false;
                    _pilotBridgeFallback = new Material(shader);
                    _pilotBridgeFallback.SetColor("_BaseColor", new Color(.22f,.20f,.18f));
                    material = _pilotBridgeFallback;
                }
                _pilotBridgeSurface = OpenWorldPilotBridgeSurface.Create(bytes,material,transform,29);
                _pilotBridgeSurface.AddHorizon(Resources.Load<TextAsset>(OpenWorldPilotBridgeSurface.HorizonAsset),material);
                return true;
            }
            catch(Exception e){Debug.LogError("Pilot bridge surface rejected: "+e.Message);ReleasePilotBridgeSurface();return false;}
        }

        private void ReleasePilotBridgeSurface()
        {
            _pilotBridgeSurface?.Dispose();_pilotBridgeSurface=null;
            if(_pilotBridgeFallback!=null)Destroy(_pilotBridgeFallback);_pilotBridgeFallback=null;
        }

        private void RefreshPilotWildwoodBackdrop()
        {
            if(!OpenWorldPilotRuntimeEnabled||_resourceLand==null)return;
            if(EnsurePilotBridgeSurface())_pilotBridgeSurface.SetExteriorBackdrop(!_resourceLand.UnderMansionRoof);
        }

        private bool ShowPilotBridgeHero(out Exception contentFault)
        {
            contentFault = null;
            if(!PilotBridgeActive||!EnsurePilotBridgeSurface()||!OpenWorldPilotBridge.TryRestore(_game))return false;
            var pose=OpenWorldPilotProjection.Capture(_game);
            if(!pose.HasWorldPose||pose.Location!=OpenWorldPilotProjection.Space.BridgeTransit)return false;
            if(!_pilotBridgeSurface.Active)_pilotBridgeSurface.SetActive(true);
            float x=pose.WorldXmm*.001f,z=pose.WorldZmm*.001f;
            if(!_pilotBridgeSurface.TryGround(x,z,out float y))return false;
            if(_hero!=null)
            {
                _hero.position=new Vector3(x,y+1.05f,z);
                try
                {
#if UNITY_EDITOR
                    if (_outdoorWildwood == null) _resourceBeforeOutdoorLoadFaultForTests?.Invoke();
#endif
                    PlaceOutdoorWildwood(_hero.position);
                }
                catch (Exception fault)
                {
                    contentFault = fault;
                    return false;
                }
            }
            return true;
        }

        private bool StartPilotBridgeDeparture()
        {
            if(!EnsurePilotBridgeSurface()||!OpenWorldPilotBridge.TryBeginDeparture(_game)){ReleasePilotBridgeSurface();return false;}
            _movementTouch.TransferTo(_resourceTouch);
            _regionFade = 0f;
            _pilotBridgeLoadAttempted=false;_pilotBridgeMoved=false;_pilotBridgeAccumulator=0;
            _pilotBridgeLastX=_game.PlayerXmm;_pilotBridgeLastZ=_game.PlayerZmm;
            SaveCharacter();
            // The stick, the travel key and the context button can all start
            // transit after this frame's expedition poll. Bind the real deck
            // now without polling input again or spending a second tick.
            PresentBridgeOrReportFailure();
            return true;
        }

        private bool PresentBridgeOrReportFailure()
        {
            if (ShowPilotBridgeHero(out var contentFault)) return true;
            if (contentFault != null)
            {
                Debug.LogException(contentFault);
                // Only a failed exterior content operation may trigger this emergency
                // recovery. The parked Core village, not presentation, owns the save.
                if (OpenWorldPilotBridge.TryAbortUnavailableExterior(_game))
                {
                    ReleaseOutdoorWildwood();
                    ReleasePilotBridgeSurface();
                    _resourceBusy = _resourceRequested = _pilotBridgeLoadAttempted = _pilotBridgeMoved = false;
                    _pilotBridgeAccumulator = _resourceAccumulator = _accumulator = 0f;
                    _resourceTouch.Reset();
                    _movementTouch.Reset();
                    _game.SetMoveInput(0, 0);
                    _pilotVillageArrivalRebaseTick = _game.CurrentTick;
                    _regionFade = 0f;
                    if (_hero != null)
                    {
                        _hero.position = ResourceVillageGatePose();
                        AnimateActor(_hero, 0, 0);
                    }
                    SaveCharacter();
                    SetMessage(() => UiText.T("Wildwood konnte nicht geladen werden: ") + contentFault.GetType().Name);
                    RefreshWorldSky(); FollowHeroLight(); UpdateWorldCamera(); UpdateHud(); UpdateMenu();
                    return false;
                }
            }
            FailResourceLand(() => UiText.T("Der Open-World-Weg kann derzeit nicht dargestellt werden."));
            _storageFault = true;
            UpdateHud();
            return false;
        }

        // Route only the controls available on the travel HUD. Combat and interactions stay local.
        private void RoutePilotTravelTap(ArenaHudLayout layout, Vector2 position)
        {
            if (!layout.IsWithinSafeArea(position)) return;
            var control = layout.HitTest(layout.ToGuiTouch(position), false, false, false, false);
            if ((control >= ArenaHudControl.MenuCharacter && control <= ArenaHudControl.MenuSettings) ||
                (control >= ArenaHudControl.CameraCloser && control <= ArenaHudControl.CameraReset))
                RouteHudControl(control);
        }

        private bool PollPilotTravelMenu(ArenaHudLayout layout, ref float accumulator)
        {
            if (!PollMenuInput())
            {
                for (int i = 0; i < Input.touchCount && !MenuOpen; i++)
                {
                    var touch = Input.GetTouch(i);
                    if (touch.phase == TouchPhase.Began) RoutePilotTravelTap(layout, touch.position);
                }
                if (!MenuOpen && !Application.isMobilePlatform && Input.touchCount == 0 && Input.GetMouseButtonDown(0))
                    RoutePilotTravelTap(layout, Input.mousePosition);
                if (!MenuOpen) return false;
            }
            _resourceTouch.Reset();
            _orbitMouseHeld = false;
            _game.SetMoveInput(0, 0);
            accumulator = 0;
            if (_hero != null) AnimateActor(_hero, 0, 0);
            UpdateHud();
            UpdateMenu();
            return true;
        }

        private bool PollPilotBridge()
        {
            var layout=CurrentHudLayout();
            if (PollPilotTravelMenu(layout, ref _pilotBridgeAccumulator))
            {
                _cameraRig?.SetContext(false, false, false, Vector3.zero);
                return true;
            }
            if (!PresentBridgeOrReportFailure()) return true;
            long x=0,z=0;
            if(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow))x-=10000;
            if(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow))x+=10000;
            if(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow))z+=10000;
            if(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow))z-=10000;
            if(!Application.isMobilePlatform){HandleResourceLandZoom(layout,Input.mousePosition,Input.mouseScrollDelta.y);HandleResourceLandOrbit(layout,Input.mousePosition,Input.GetMouseButtonDown(1),Input.GetMouseButton(1));}
            else _orbitMouseHeld=false;
            if(_cameraRig!=null)_cameraRig.BeginTouchFrame();
            bool present=false;
            for(int i=0;i<Input.touchCount;i++)
            {
                var touch=Input.GetTouch(i);bool safe=layout.IsWithinSafeArea(touch.position);Vector2 point=layout.ToGuiTouch(touch.position);
                if(_cameraRig!=null)_cameraRig.ObserveTouch(touch.fingerId,touch.phase,point,safe&&!layout.MoveRect.Contains(point)&&!layout.BlocksCameraGesture(point,false,false,false,false));
                var control=safe&&layout.MoveRect.Contains(point)?ArenaHudControl.Move:ArenaHudControl.None;
                if(!_resourceTouch.TryMove(touch.fingerId,touch.phase,point,layout,control,out Vector2 direction))continue;
                present=true;x=(long)(direction.x*10000f);z=(long)(direction.y*10000f);
            }
            if(_resourceTouch.IsCaptured&&!present)_resourceTouch.Reset();
            if(_cameraRig!=null)_cameraRig.EndTouchFrame();
            if(_scriptedMove.HasValue){x=_scriptedMove.Value.x;z=_scriptedMove.Value.z;}else CameraRelativeMove(ref x,ref z);
            if(SimulationPaused){x=z=0;_pilotBridgeAccumulator=0;}
            else _pilotBridgeAccumulator+=Mathf.Min(Time.deltaTime,.25f);
            bool stepped = false;
            for(int i=0;i<CatchUpLimit&&_pilotBridgeAccumulator>=TickSeconds;i++)
            {
                _pilotBridgeAccumulator-=TickSeconds;
                var before=_game.Progression.OpenWorldPilotTransit.Value.DistanceMm;
                _game.SetMoveInput(x,z);StepObservedSimulation();
                stepped = true;
                _pilotBridgeMoved|=before!=_game.Progression.OpenWorldPilotTransit.Value.DistanceMm;
            }
            if(_pilotBridgeMoved&&x==0&&z==0){_pilotBridgeMoved=false;SaveCharacter();}
            var state=_game.Progression.OpenWorldPilotTransit.Value;
            if(state.DistanceMm!=state.LengthMm)_pilotBridgeLoadAttempted=false;
            if(state.DistanceMm==0&&(state.Returning||OpenWorldPilotBridge.WantsRetreat(x,z)||Input.GetKeyDown(KeyCode.J))&&OpenWorldPilotBridge.TryFinishAtVillage(_game))
            {
                SaveCharacter();ReleasePilotBridgeSurface();_resourceTouch.TransferTo(_movementTouch);_pilotBridgeAccumulator=0;_accumulator=0;
                // The parked Core checkpoint retains its genuine prior tick for replay.
                // Do not interpolate the returning hero backwards to that pre-departure pose.
                _pilotVillageArrivalRebaseTick=_game.CurrentTick;
                float homeX=_game.PlayerXmm*.001f,homeZ=_game.PlayerZmm*.001f;
                if(_hero!=null){_hero.position=new Vector3(homeX,1.05f+GroundHeight(homeX,homeZ)+WalkSurfaceHeight(homeX,homeZ),homeZ);AnimateActor(_hero,0,0);}
                _game.SetMoveInput(0,0);
                SetMessage(()=>UiText.T("Zurück in Aschengrenze."));
                RefreshWorldSky();FollowHeroLight();UpdateWorldCamera();UpdateHud();UpdateMenu();return true;
            }
            if(!PresentBridgeOrReportFailure())return true;
            var p=OpenWorldPilotProjection.Capture(_game);
            // Bridge travel parks the village Core pose. Between bridge
            // steps retain the last accepted locomotion; neutral input stops
            // both animation and automatic camera follow on this render.
            long dx = p.WorldXmm - _pilotBridgeLastX, dz = p.WorldZmm - _pilotBridgeLastZ;
            bool stopped = x == 0 && z == 0;
            if (stepped || stopped)
            {
                if (stopped) dx = dz = 0;
                _cameraRig?.SetContext(dx != 0 || dz != 0, false, false, Vector3.zero);
                AnimateActor(_hero, dx, dz);
            }
            _pilotBridgeLastX=p.WorldXmm;_pilotBridgeLastZ=p.WorldZmm;
            RefreshWorldSky();FollowHeroLight();UpdateWorldCamera();UpdateHud();UpdateMenu();
            // The final step still belongs to the bridge. Publish it before
            // EnterResourceLand can yield and leave this frame visible.
            // A saved return at the landing may stand still. Only an actual
            // eastward bridge tick can turn it into a new Wildwood visit.
            if ((!state.Returning || stepped) && _game.AtWildwoodBridgeEntry &&
                (!_pilotBridgeLoadAttempted || Input.GetKeyDown(KeyCode.J)))
            {
                _pilotBridgeLoadAttempted = true;
                SaveCharacter();
                _resourceBusy = true;
                StartCoroutine(EnterResourceLand());
            }
            return true;
        }
    }
}
