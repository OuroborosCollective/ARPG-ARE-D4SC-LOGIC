using System;
using AreArpg.Core;
using UnityEngine;
using Input = AreArpg.UnityClient.PlayerDevice;

namespace AreArpg.UnityClient
{
    // Pinned experimental corridor between original station and independently owned Journey.
    // The local native scene stays parked until a checked original passage is committed.
    public sealed partial class ArenaRuntime
    {
        private OpenWorldPilotRoadSurface _pilotRoadSurface;
        private float _pilotRoadAccumulator;
        private bool _pilotRoadMoved,_pilotRoadSnap,_pilotRoadCancelled;
        private long _pilotRoadX,_pilotRoadZ;
        private bool PilotRoadActive=>OpenWorldPilotRuntimeEnabled&&_game?.Progression.PilotRoadTransit.HasValue==true;
        private bool EnsurePilotRoadSurface(bool returning)
        {
            if(_pilotRoadSurface!=null)return _pilotRoadSurface.Reverse==returning;
            if(!OpenWorldPilotActivation.Active)return false;
            var bytes=Resources.Load<TextAsset>(OpenWorldPilotRoadSurface.Asset);
            var material=Resources.Load<Material>("ARE/Visuals/WoodlandGround");
            if(bytes==null||material==null)return false;
            try
            {
                _pilotRoadSurface=OpenWorldPilotRoadSurface.Create(bytes,material,transform,returning);
                _pilotRoadSnap=true;return true;
            }
            catch(Exception e){Debug.LogError("Pilot station-road surface rejected: "+e.Message);ReleasePilotRoadSurface();return false;}
        }
        private void ReleasePilotRoadSurface()
        {
            _pilotRoadSurface?.Dispose();_pilotRoadSurface=null;_pilotRoadAccumulator=0;_pilotRoadMoved=_pilotRoadSnap=false;
        }
        private bool StartPilotRoad()
        {
            if(_pilotRoadCancelled||!EnsurePilotRoadSurface(_game.InJourney))return false;
            if(!_game.TryBeginPilotRoadTransit()){ReleasePilotRoadSurface();return false;}
            _movementTouch.TransferTo(_resourceTouch);
            var pose=OpenWorldPilotProjection.Capture(_game);_pilotRoadX=pose.WorldXmm;_pilotRoadZ=pose.WorldZmm;
            _pilotRoadAccumulator=0;_pilotRoadMoved=false;SaveCharacter();return !_storageFault;
        }
        private bool ShowPilotRoadHero()
        {
            if(!PilotRoadActive||!EnsurePilotRoadSurface(_game.Progression.PilotRoadTransit.Value.Returning))return false;
            var p=OpenWorldPilotProjection.Capture(_game);
            if(!p.HasWorldPose||p.Location!=OpenWorldPilotProjection.Space.RoadTransit)return false;
            float x=p.WorldXmm*.001f,z=p.WorldZmm*.001f;
            if(!_pilotRoadSurface.TryGround(x,z,out float y))return false;
            var local=_pilotRoadSurface.LocalFromWorld(new Vector3(x,_pilotRoadSurface.Origin.y,z));local.y=y+1.05f;
            if(_hero!=null)_hero.position=local;
            PresentRoadPilotEscort();
            if(_pilotRoadSnap)
            {
                _pilotRoadSnap=false;_pilotRoadX=p.WorldXmm;_pilotRoadZ=p.WorldZmm;
                _cameraRig?.SetOccluders(null);_cameraRig?.SnapToTarget();
            }
            AnimateActor(_hero,p.WorldXmm-_pilotRoadX,p.WorldZmm-_pilotRoadZ);
            _pilotRoadX=p.WorldXmm;_pilotRoadZ=p.WorldZmm;return true;
        }
        private bool PollPilotRoad()
        {
            var layout=CurrentHudLayout();
            if(PollPilotTravelMenu(layout,ref _pilotRoadAccumulator))return true;
            if(!ShowPilotRoadHero()){_storageFault=true;SetMessage(()=>UiText.T("Der gespeicherte Reiseweg ist nicht verfügbar."));UpdateHud();return true;}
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
            if(SimulationPaused){x=z=0;_pilotRoadAccumulator=0;}else _pilotRoadAccumulator+=Mathf.Min(Time.deltaTime,.25f);
            var movement = _game.Progression.PilotRoadTransit.Value.ReadInput(x, z);
            for(int i=0;i<CatchUpLimit&&_pilotRoadAccumulator>=TickSeconds;i++)
            {
                _pilotRoadAccumulator-=TickSeconds;long before=_game.Progression.PilotRoadTransit.Value.DistanceMm;
                _game.SetMoveInput(movement.X, movement.Z);StepObservedSimulation();_pilotRoadMoved|=before!=_game.Progression.PilotRoadTransit.Value.DistanceMm;
            }
            if(_pilotRoadMoved&&x==0&&z==0){_pilotRoadMoved=false;SaveCharacter();}
            if(!ShowPilotRoadHero())return true;
            RefreshWorldSky();FollowHeroLight();UpdateWorldCamera();UpdateHud();UpdateMenu();
            var state=_game.Progression.PilotRoadTransit.Value;
            if(state.DistanceMm==state.LengthMm)
            {
                var next=_game.TryPreparePilotRoadArrival();
                if(next==null){SetMessage(()=>UiText.T("Der ursprüngliche Reisezugang ist nicht verfügbar."));return true;}
                WriteCharacterCheckpoint(next.Progression,next.SaveHealthCheckpoint());
                if(_storageFault)return true;
                ReleasePilotRoadSurface();
                InstallNewRunPresented(next,()=>UiText.T(state.Returning?"Aschenzoll":"Reisewald"));
                _resourceTouch.TransferTo(_movementTouch);
                float hx=next.PlayerXmm*.001f,hz=next.PlayerZmm*.001f;
                _hero.position=new Vector3(hx,1.05f+GroundHeight(hx,hz)+WalkSurfaceHeight(hx,hz),hz);
                RefreshCameraOccluders();_cameraRig?.SnapToTarget();RefreshWorldSky();_regionFade=0;UpdateHud();return true;
            }
            if(state.DistanceMm==0&&movement.Reversing&&_game.TryCancelPilotRoadTransit())
            {
                _pilotRoadCancelled=true;SaveCharacter();ReleasePilotRoadSurface();_resourceTouch.TransferTo(_movementTouch);_accumulator=0;
            }
            return true;
        }
    }
}
