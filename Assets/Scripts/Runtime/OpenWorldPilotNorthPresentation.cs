using System;
using System.Collections;
using System.IO;
using AreArpg.Core;
using UnityEngine;
using Input = AreArpg.UnityClient.PlayerDevice;
using UnityEngine.SceneManagement;
namespace AreArpg.UnityClient
{
    // The pilot crosses the actual source corridor at the original 100 ms tick.
    // Input stays in its original axes. The submitted camera uses the continuous exterior.
    public sealed partial class ArenaRuntime
    {
        private OpenWorldPilotNorthSurface _pilotNorthSurface;
        private float _pilotNorthAccumulator;
        private bool _pilotNorthMoved,_pilotNorthSnap;
        private bool _pilotNorthLandingPending;
        private long _pilotNorthLastX,_pilotNorthLastZ;
        private bool PilotNorthActive=>OpenWorldPilotRuntimeEnabled&&_game!=null&&
            (_game.Progression.PilotNorthTransit.HasValue||_game.Progression.PilotNorthVisit?.Returning==true);
        private bool PilotNorthReverse=>_game.Progression.PilotNorthVisit?.Returning==true;
        private bool PilotSouth=>PilotNorthReverse?_game.Progression.PilotNorthVisit.Value.Spoke==OpenWorldPilotSpoke.South:
            _game.Progression.PilotNorthTransit?.Spoke==OpenWorldPilotSpoke.South;
        private bool CanStartPilotNorth=>OpenWorldPilotRuntimeEnabled&&_resourceLand!=null&&
            OpenWorldPilotGates.Check(_game,OpenWorldPilotGates.Gate.AschenzollNorth)==OpenWorldPilotGates.Status.ExistingHandoffRequired&&
            OpenWorldPilotSpokeGeometry.ValidGate(OpenWorldPilotSpoke.North,_resourceLand.Xmm,_resourceLand.Zmm);
        private bool CanStartPilotSouth=>OpenWorldPilotRuntimeEnabled&&_resourceLand!=null&&
            OpenWorldPilotGates.Check(_game,OpenWorldPilotGates.Gate.RotwellenFjordSouth)==OpenWorldPilotGates.Status.ExistingHandoffRequired&&
            OpenWorldPilotSpokeGeometry.ValidGate(OpenWorldPilotSpoke.South,_resourceLand.Xmm,_resourceLand.Zmm);
        private bool TryWalkPilotHubFromWildwood(long x,long z)
        {
            if(!OpenWorldPilotRuntimeEnabled||SimulationPaused||_storageFault||_resourceBusy||
                _resourceLand==null||_resourceLand.InMansion||PilotNorthActive||PilotCliffActive)return false;
            long actualZ=_resourceLand.Zmm-_resourcePreviousZmm;
            bool north=OpenWorldPilotSpokeGeometry.ApproachingGate(z,x,actualZ)&&CanStartPilotNorth;
            bool south=OpenWorldPilotSpokeGeometry.ApproachingGate(-z,x,-actualZ)&&CanStartPilotSouth;
            return (north||south)&&QueueResourceLand();
        }

        private bool TryWalkPilotHubFromStation(long oldX,long oldZ)
        {
            if(!OpenWorldPilotRuntimeEnabled||SimulationPaused||_storageFault||_resourceBusy||
                _resourceLand!=null||PilotNorthActive||!_game.CanBeginPilotNorthReturn)return false;
            bool south=_game.Progression.PilotNorthVisit.Value.Spoke==OpenWorldPilotSpoke.South;
            bool outward=south
                ? OpenWorldPilotSpokeGeometry.ApproachingGate(_moveWorldX,_moveWorldZ,_game.PlayerXmm-oldX)
                : OpenWorldPilotSpokeGeometry.ApproachingGate(-_moveWorldZ,_moveWorldX,oldZ-_game.PlayerZmm);
            return outward&&QueueResourceLand();
        }

        private bool EnsurePilotNorthSurface(bool reverse,bool south)
        {
            if(_pilotNorthSurface!=null)return _pilotNorthSurface.Reverse==reverse&&_pilotNorthSurface.South==south;
            if(!OpenWorldPilotActivation.Active)return false;
            var bytes=Resources.Load<TextAsset>(south?OpenWorldPilotNorthSurface.SouthAsset:OpenWorldPilotNorthSurface.Asset);
            var material=Resources.Load<Material>("ARE/Visuals/WoodlandGround");
            if(bytes==null||material==null)return false;
            try
            {
                _pilotNorthSurface=OpenWorldPilotNorthSurface.Create(bytes,material,transform,reverse,south);
                _pilotNorthSnap=true;return true;
            }
            catch(Exception e){Debug.LogError("Pilot north connector rejected: "+e.Message);ReleasePilotNorthSurface();return false;}
        }

        // Stage only visible scenery and its floor. The station still owns
        // quest state, workers, signs, minimap entries and movement.
        private Transform _stationApproach;
        private bool _approachIsHarbour;

        private void ClearStationApproach()
        {
            if (_stationApproach == null) return;
            _stationApproach.gameObject.SetActive(false);
            Destroy(_stationApproach.gameObject);
            _stationApproach = null;
        }

        private void ShowStationApproach()
        {
            var transit = _game.Progression.PilotNorthTransit;
            if (!transit.HasValue) return; // The return path still has its live station.
            long remaining = transit.Value.LengthMm - transit.Value.DistanceMm;
            bool harbour = transit.Value.Spoke == OpenWorldPilotSpoke.South;
            // A turn near the streaming distance must not recreate the art every tick.
            if (_stationApproach != null && (remaining > 80000 || harbour != _approachIsHarbour))
                ClearStationApproach();
            if (_stationApproach != null || remaining > 64000) return;

            var station = harbour ? OpenWorldPilotProjection.Space.RotwellenHarbour
                                  : OpenWorldPilotProjection.Space.AschenzollStation;
            if (!RegionalExteriorFrame.TryGet(_game, station, out var origin, out var rotation)) return;
            _approachIsHarbour = harbour;
            _stationApproach = new GameObject("Station approach").transform;
            _stationApproach.SetParent(transform, true);
            try
            {
                BuildStationLandmarks(harbour, _stationApproach);
                _stationApproach.SetPositionAndRotation(origin, rotation);
            }
            catch
            {
                ClearStationApproach();
                throw;
            }
        }

        private void InstallStationLandmarks(bool harbour, Transform parent = null)
        {
            if (_stationApproach == null || harbour != _approachIsHarbour)
            {
                BuildStationLandmarks(harbour, null, parent);
                return;
            }
            // Keep each host, renderer and authored local transform. Before the
            // next camera submission PresentExterior applies this same frame.
            for (int count = _stationApproach.childCount; count > 0; count--)
            {
                var part = _stationApproach.GetChild(0);
                part.SetParent(parent, false);
                _chapterScenery.Add(part);
            }
            ClearStationApproach();
        }

        private void BuildStationLandmarks(bool harbour, Transform approach, Transform parent = null)
        {
            void Place(string name, Vector3 at, Vector3 size, Color color, string visual = null)
            {
                if (approach == null)
                {
                    var installed = ChapterShape(PrimitiveType.Cube, name, at, size, color, visual);
                    if (parent != null) installed.SetParent(parent, true);
                    return;
                }
                var part = Shape(PrimitiveType.Cube, name, at, size, color);
                part.SetParent(approach, false);
                if (_lastShapeMaterial != null)
                    part.gameObject.AddComponent<WoodlandMeshOwner>().Material = _lastShapeMaterial;
                if (visual != null) FitHungerArt(part, visual);
            }

            if (harbour)
            {
                if (approach != null) StageFjordPier(approach);
                var rock = new Color(.26f, .3f, .29f) * .8f;
                foreach (var (south, north, height) in new[] { (-20f, -7f, 8.5f), (-1f, 15f, 9.5f) })
                    Place("Felsmassiv", new Vector3(-19.25f, height * .5f - .4f, (south + north) * .5f),
                        new Vector3(9.5f, height, north - south), rock);
                return;
            }
            var floor = Shape(PrimitiveType.Cube, "Aschenzoll_Arrival_Ground",
                new Vector3(0, -.15f, 0), new Vector3(30, .3f, 42), new Color(.3f, .29f, .27f));
            if (approach == null) _chapterScenery.Add(floor);
            else floor.SetParent(approach, false);
            var fallback = _lastShapeMaterial;
            FreightGroundMaterial(floor, "CryptSubfloor", new Vector2(7.5f, 10.5f));
            if (fallback != null)
            {
                if (floor.GetComponent<Renderer>().sharedMaterial != fallback) Destroy(fallback);
                else floor.gameObject.AddComponent<WoodlandMeshOwner>().Material = fallback;
            }
            Place("Aschenzoll_FreightShelter", new Vector3(-8, 2, 6), new Vector3(6, 4, 9),
                new Color(.34f, .27f, .19f), "AshRuin");
            for (int i = 0; i < 6; i++)
                Place("Aschenzoll_FreightCrate_" + i, new Vector3(5 + (i % 2) * 2, .55f, 2 + (i / 2) * 3),
                    new Vector3(1.5f, 1.1f, 1.5f), new Color(.43f, .3f, .17f), "AshCrate");
            Place("Aschenzoll_NoticeBoard", new Vector3(-5, 1.3f, -12), new Vector3(2, 2.6f, .2f),
                new Color(.41f, .3f, .21f));
        }

        private void ReleasePilotNorthSurface()
        {
            ClearStationApproach();
            _pilotNorthSurface?.Dispose();
            _pilotNorthSurface = null;
            _pilotNorthAccumulator = 0;
            _pilotNorthMoved = _pilotNorthSnap = false;
        }
        private bool StartPilotNorth(bool reverse,bool south=false)
        {
            if(reverse)south=_game.Progression.PilotNorthVisit?.Spoke==OpenWorldPilotSpoke.South;
            if(!EnsurePilotNorthSurface(reverse,south))return false;
            if(!(reverse?_game.TryBeginPilotNorthReturn():south?_game.TryBeginPilotSouthTransit():_game.TryBeginPilotNorthTransit()))
            {ReleasePilotNorthSurface();return false;}
            if(reverse)_movementTouch.TransferTo(_resourceTouch);
            _regionFade=0;
            _pilotNorthAccumulator=0;_pilotNorthMoved=false;
            var p=OpenWorldPilotProjection.Capture(_game);_pilotNorthLastX=p.WorldXmm;_pilotNorthLastZ=p.WorldZmm;
            SaveCharacter();return !_storageFault;
        }
        private bool ShowPilotNorthHero()
        {
            if(!PilotNorthActive||!EnsurePilotNorthSurface(PilotNorthReverse,PilotSouth))return false;
            var p=OpenWorldPilotProjection.Capture(_game);
            if(!p.HasWorldPose||p.Location!=OpenWorldPilotProjection.Space.NorthTransit)return false;
            float x=p.WorldXmm*.001f,z=p.WorldZmm*.001f;
            if(!_pilotNorthSurface.TryGround(x,z,out float y))return false;
            ShowStationApproach();
            var at=_pilotNorthSurface.LocalFromWorld(new Vector3(x,_pilotNorthSurface.Origin.y,z));at.y=y+1.05f;
            if(_hero!=null)_hero.position=at;
            if(_pilotNorthSnap){_pilotNorthSnap=false;_pilotNorthLastX=p.WorldXmm;_pilotNorthLastZ=p.WorldZmm;_cameraRig?.SetOccluders(null);_cameraRig?.SnapToTarget();}
            long dx=p.WorldXmm-_pilotNorthLastX,dz=p.WorldZmm-_pilotNorthLastZ;
            if(PilotSouth&&PilotNorthReverse)AnimateActor(_hero,dz,-dx);else AnimateActor(_hero,dx,dz);
            _pilotNorthLastX=p.WorldXmm;_pilotNorthLastZ=p.WorldZmm;return true;
        }
        private bool PollPilotNorth()
        {
            var layout=CurrentHudLayout();
            if(PollPilotTravelMenu(layout,ref _pilotNorthAccumulator))return true;
            if(!ShowPilotNorthHero()){_storageFault=true;SetMessage(()=>UiText.T("Der gespeicherte Nordweg kann nicht dargestellt werden."));UpdateHud();return true;}
            long x=0,z=0;
            if(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow))x-=10000;
            if(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow))x+=10000;
            if(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow))z+=10000;
            if(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow))z-=10000;
            if(!Application.isMobilePlatform){HandleResourceLandZoom(layout,Input.mousePosition,Input.mouseScrollDelta.y);HandleResourceLandOrbit(layout,Input.mousePosition,Input.GetMouseButtonDown(1),Input.GetMouseButton(1));}
            else _orbitMouseHeld=false;
            _cameraRig?.BeginTouchFrame();bool captured=false;
            for(int i=0;i<Input.touchCount;i++)
            {
                var touch=Input.GetTouch(i);bool safe=layout.IsWithinSafeArea(touch.position);Vector2 point=layout.ToGuiTouch(touch.position);
                _cameraRig?.ObserveTouch(touch.fingerId,touch.phase,point,safe&&!layout.MoveRect.Contains(point)&&!layout.BlocksCameraGesture(point,false,false,false,false));
                var control=safe&&layout.MoveRect.Contains(point)?ArenaHudControl.Move:ArenaHudControl.None;
                if(!_resourceTouch.TryMove(touch.fingerId,touch.phase,point,layout,control,out Vector2 direction))continue;
                captured=true;x=(long)(direction.x*10000);z=(long)(direction.y*10000);
            }
            if(_resourceTouch.IsCaptured&&!captured)_resourceTouch.Reset();_cameraRig?.EndTouchFrame();
            if(_scriptedMove.HasValue){x=_scriptedMove.Value.x;z=_scriptedMove.Value.z;}else CameraRelativeMove(ref x,ref z);
            if(SimulationPaused){x=z=0;_pilotNorthAccumulator=0;}else _pilotNorthAccumulator+=Mathf.Min(Time.deltaTime,.25f);
            var axes=OpenWorldPilotSpokeGeometry.TravelAxes(x,z,PilotSouth,PilotNorthReverse);
            for(int i=0;i<CatchUpLimit&&_pilotNorthAccumulator>=TickSeconds;i++)
            {
                _pilotNorthAccumulator-=TickSeconds;
                long before=PilotNorthReverse?_game.Progression.PilotNorthVisit.Value.DistanceMm:_game.Progression.PilotNorthTransit.Value.DistanceMm;
                _game.SetMoveInput(axes.Across,axes.Along);StepObservedSimulation();
                long after=PilotNorthReverse?_game.Progression.PilotNorthVisit.Value.DistanceMm:_game.Progression.PilotNorthTransit.Value.DistanceMm;
                _pilotNorthMoved|=before!=after;
            }
            if(_pilotNorthMoved&&x==0&&z==0){_pilotNorthMoved=false;SaveCharacter();}
            if(!ShowPilotNorthHero())return true;
            RefreshWorldSky();FollowHeroLight();UpdateWorldCamera();
            if(_resourceLand!=null)RefreshResourceHud(layout);else{UpdateHud();UpdateMenu();}
            if(PilotNorthReverse)
            {
                var rev=_game.Progression.PilotNorthVisit.Value;
                if(rev.DistanceMm==0)
                {SaveCharacter();if(!_storageFault){_resourceBusy=true;StartCoroutine(CommitPilotNorthWildwood());}return true;}
                if(rev.DistanceMm==rev.LengthMm&&OpenWorldPilotSpokeGeometry.IsReversing(axes,PilotSouth,true)&&_game.TryCancelPilotNorthReturn())
                {SaveCharacter();ReleasePilotNorthSurface();_resourceTouch.TransferTo(_movementTouch);_accumulator=0;return true;}
            }
            else
            {
                var north=_game.Progression.PilotNorthTransit.Value;
                if(north.DistanceMm==north.LengthMm)
                {SaveCharacter();if(!_storageFault){_resourceBusy=true;StartCoroutine(CommitPilotNorthStation());}return true;}
                if(north.DistanceMm==0&&OpenWorldPilotSpokeGeometry.IsReversing(axes,PilotSouth,false)&&_game.TryCancelPilotNorthTransit())
                {SaveCharacter();ReleasePilotNorthSurface();_resourceAccumulator=0;return true;}
            }
            return true;
        }
        // Scene completion can resume on either side of Update. Publish from the
        // final busy poll, after it has checked whether the same contact survived.
        // The next ordinary 100 ms tick consumes the next live stick sample.
        private void PublishPilotNorthLanding()
        {
            _pilotNorthLandingPending=false;
            _resourceBusy=false;
            if(_resourceLand==null)
            {
                _resourceTouch.TransferTo(_movementTouch);
                UpdateHud();
            }
            else RefreshResourceHud(CurrentHudLayout());
        }

        private IEnumerator CommitPilotNorthStation()
        {
            var next=_game.TryPreparePilotNorthStation();
            if(next==null||!_resourceDepartureScene.IsValid()||!_resourceDepartureScene.isLoaded)
            {_resourceBusy=false;SetMessage(()=>UiText.T("Der ursprüngliche Aschenzoll-Zugang ist nicht verfügbar."));yield break;}
            // The old expedition and its last save remain valid until this verified checkpoint.
            WriteCharacterCheckpoint(next.Progression,next.SaveHealthCheckpoint());
            if(_storageFault){_resourceBusy=false;yield break;}
            bool south=PilotSouth;
            var heading=_hero.rotation;
            try
            {
                ReleaseWildwoodViews();_resourceLand=null;_resourceScene=default;_resourceRequested=false;
                _resourceExteriorRenderers.Clear();_resourceExteriorTerrains.Clear();ClearMansionBindings();ReleaseResourceHud();
                ReleaseOutdoorWildwood();
                ReleasePilotBridgeSurface();
                if(_hudCanvas!=null)_hudCanvas.enabled=_resourceHudWasEnabled;
                _camera.farClipPlane=_resourceFarPlane;if(_sun!=null)_sun.enabled=_resourceSunWasEnabled;
                InstallNewRunPresented(next,()=>UiText.T(next.Progression.PilotNorthVisit?.Spoke==OpenWorldPilotSpoke.South?"Rotwellen":"Aschenzoll"));
            }
            finally { ReleasePilotNorthSurface(); }
            // The harbour's local frame is +90 degrees relative to the exterior. Keep the same physical look and stick.
            if(south)_cameraRig?.RebaseHeading(90f);
            // The local checkpoint remains canonical. PresentExterior places the
            // actor and the camera in the same frame as the incoming path.
            float hx=next.PlayerXmm*.001f,hz=next.PlayerZmm*.001f;
            _hero.position=new Vector3(hx,1.05f+GroundHeight(hx,hz)+WalkSurfaceHeight(hx,hz),hz);
            if(south)_hero.rotation=Quaternion.Euler(0,90,0)*heading;
            RefreshCameraOccluders();_cameraRig?.SnapToTarget();RefreshWorldSky();_regionFade=0;
            _pilotNorthLandingPending=true;
        }
        private IEnumerator CommitPilotNorthWildwood()
        {
            var data=Resources.Load<TextAsset>(ResourceLandLayout);if(data==null){_resourceBusy=false;yield break;}
            ResourceLandExpedition layout;try{layout=new ResourceLandExpedition(data.bytes,OpenWorldPilotRuntimeEnabled);}catch(Exception e){Debug.LogException(e);_resourceBusy=false;yield break;}
            var next=_game.TryPreparePilotNorthWildwood(layout);
            if(next==null||!ResourceLandAvailable){_resourceBusy=false;yield break;}
            _resourceDepartureScene=SceneManager.GetActiveScene();_resourceDepartureRotation=_hero.rotation;
            _resourceScene = gameObject.scene;
            GameObject[] roots=null;Exception fault=null;
            try{PlaceOutdoorWildwood(ResourceLandOffset + new Vector3(layout.Xmm*.001f,layout.Ymm*.001f,layout.Zmm*.001f)); roots=BindWildwoodRoots(layout);}
            catch(Exception e){fault=e;}
            if(fault!=null){Debug.LogException(fault);ReleaseOutdoorWildwood();_resourceScene=default;ClearMansionBindings();_resourceBusy=false;yield break;}
            WriteCharacterCheckpoint(next.Progression,next.SaveHealthCheckpoint());
            if(_storageFault){ReleaseOutdoorWildwood();_resourceScene=default;ClearMansionBindings();_resourceBusy=false;yield break;}
            try
            {
                try
                {
                    // Build original parked village projection, then bind the already validated original source layout.
                    _resourceSunWasEnabled=_sun!=null&&_sun.enabled;_resourceHudWasEnabled=_hudCanvas!=null&&_hudCanvas.enabled;_resourceFarPlane=_camera.farClipPlane;
                    bool south=PilotSouth;
                    var heading=_hero.rotation;
                    InstallNewRunPresented(next,()=>UiText.T("Ressourcenland"));
                    ReleasePilotNorthSurface();_regionFade=0;
                    if(south){_cameraRig?.RebaseHeading(-90f);heading=Quaternion.Euler(0,-90,0)*heading;}
                    CommitWildwoodEntryCore(layout,roots,true,preserveLiveHubTouch:true,liveHubHeading:heading);
                    RefreshPilotWildwoodBackdrop();
                    if (!_storageFault) _pilotNorthLandingPending = true;
                }
                catch(Exception e){fault=e;}
                if(fault!=null)
                {
                    Debug.LogException(fault);
                    // The checkpoint already owns the returning expedition, even if installation failed early.
                    _game=next;
                    _resourceDeparturePosition=ResourceVillageGatePose();
                    _regionFade=0;
                    ReleasePilotNorthSurface();
                    yield return AbandonWildwoodEntry(layout,fault);
                }
            }
            finally { _resourceBusy = _pilotNorthLandingPending; }
        }
    }
}
