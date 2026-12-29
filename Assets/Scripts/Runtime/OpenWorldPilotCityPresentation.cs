using System;
using AreArpg.Core;
using UnityEngine;
using Input = AreArpg.UnityClient.PlayerDevice;

namespace AreArpg.UnityClient
{
    // Pinned experimental corridor between original original road and published city.
    // The local native scene stays parked until a checked original passage is committed.
    public sealed partial class ArenaRuntime
    {
        private OpenWorldPilotCitySurface _pilotCitySurface;
        private float _pilotCityAccumulator;
        private bool _pilotCityMoved,_pilotCitySnap,_pilotCityCancelled,_pilotCityDepartureClearance;
        private void ArmPilotCityDepartureFromLoadedAnchor()
        {
            if(OpenWorldPilotRuntimeEnabled&&_game.InJourney&&!_game.InImmergruen&&!_game.InJourneyCave&&
                !_game.Progression.PilotCityTransit.HasValue&&_game.PlayerXmm==0&&_game.PlayerZmm==115000)
                _pilotCityDepartureClearance=true;
        }
        private bool SuppressPilotCityIdleReturn()
        {
            if(!_game.InJourney||_game.InImmergruen||_game.InJourneyCave){_pilotCityDepartureClearance=false;return false;}
            if(_pilotCityDepartureClearance&&(_game.PlayerZmm<109800||Math.Abs(_game.PlayerXmm)>2400))_pilotCityDepartureClearance=false;
            // A witnessed escape can be resumed anywhere along this road; idle input is not a request to return to the city.
            return _pilotCityDepartureClearance||_game.Progression.AcceptedAlchemistEscape;
        }
        private long _pilotCityX,_pilotCityZ;
        private bool _pilotAlchemistAction;
        private Transform _pilotAlchemistMotion;
        private bool PilotCityActive=>OpenWorldPilotRuntimeEnabled&&_game?.Progression.PilotCityTransit.HasValue==true;
        private bool EnsurePilotCitySurface(bool returning)
        {
            if(_pilotCitySurface!=null)return _pilotCitySurface.Reverse==returning;
            if(!OpenWorldPilotActivation.Active)return false;
            var bytes=Resources.Load<TextAsset>(OpenWorldPilotCitySurface.Asset);
            var material=Resources.Load<Material>("ARE/Visuals/WoodlandGround");
            if(bytes==null||material==null)return false;
            try
            {
                _pilotCitySurface=OpenWorldPilotCitySurface.Create(bytes,material,transform,returning);
                _pilotCitySnap=true;return true;
            }
            catch(Exception e){Debug.LogError("Pilot road-city surface rejected: "+e.Message);ReleasePilotCitySurface();return false;}
        }
        private void ReleasePilotCitySurface()
        {
            if(_pilotAlchemistMotion!=null)_actorAnimations.Remove(_pilotAlchemistMotion);
            _pilotAlchemistMotion=null;_pilotAlchemistAction=false;
            _pilotCitySurface?.Dispose();_pilotCitySurface=null;_pilotCityAccumulator=0;_pilotCityMoved=_pilotCitySnap=false;
        }
        private bool StartPilotCity()
        {
            if(_pilotCityCancelled||!EnsurePilotCitySurface(_game.InImmergruen))return false;
            if(!_game.TryBeginPilotCityTransit()){ReleasePilotCitySurface();return false;}
            _movementTouch.TransferTo(_resourceTouch);
            var pose=OpenWorldPilotProjection.Capture(_game);_pilotCityX=pose.WorldXmm;_pilotCityZ=pose.WorldZmm;
            _pilotCityAccumulator=0;_pilotCityMoved=false;SaveCharacter();return !_storageFault;
        }
        private bool ShowPilotCityHero()
        {
            if(!PilotCityActive||!EnsurePilotCitySurface(_game.Progression.PilotCityTransit.Value.Returning))return false;
            var p=OpenWorldPilotProjection.Capture(_game);
            if(!p.HasWorldPose||(p.Location!=OpenWorldPilotProjection.Space.CityTransit&&p.Location!=OpenWorldPilotProjection.Space.AlchemistHut))return false;
            float x=p.WorldXmm*.001f,z=p.WorldZmm*.001f;
            if(!_pilotCitySurface.UpdatePreview(x,z)||!_pilotCitySurface.TryGround(x,z,out float y))return false;
            var local=_pilotCitySurface.LocalFromWorld(new Vector3(x,_pilotCitySurface.Origin.y,z));local.y=y+1.05f;
            if(_hero!=null)_hero.position=local;
            PresentPilotAlchemist(x,z);
            if(_pilotCitySnap)
            {
                _pilotCitySnap=false;_pilotCityX=p.WorldXmm;_pilotCityZ=p.WorldZmm;
                _cameraRig?.SetOccluders(null);_cameraRig?.SnapToTarget();
            }
            long dx=p.WorldXmm-_pilotCityX,dz=p.WorldZmm-_pilotCityZ;
            if(_game.Progression.PilotCityTransit.Value.Returning)AnimateActor(_hero,-dx,-dz);else AnimateActor(_hero,dx,dz);
            _pilotCityX=p.WorldXmm;_pilotCityZ=p.WorldZmm;return true;
        }
        private float _pilotAlchemistLastMotion=-100f;
        private void PresentPilotAlchemist(float worldX,float worldZ)
        {
            var progress=_game.Progression;
            bool returning=progress.PilotCityTransit.Value.Returning;
            bool nearGate=Mathf.Abs(worldX-472f)<=64f&&Mathf.Abs(worldZ-1120f)<=48f;
            bool visit=progress.PilotAlchemistHutVisit.HasValue;
            bool escort=returning&&progress.AcceptedAlchemistEscape;
            bool present=returning&&progress.HeardAlchemistCurfewHint&&(nearGate||escort);
            float x=475.3f,z=1120.95f;
            if(escort)
            {
                if(visit){x=Mathf.Max(475.3f,worldX-1.0f);z=1120f;}
                else{x=worldX;z=worldZ+1.4f;}
            }
            var actor=_pilotCitySurface.AlchemistActor;
            bool wasVisible=actor!=null&&actor.gameObject.activeSelf;
            Vector3 old=wasVisible?actor.position:Vector3.zero;
            if(!_pilotCitySurface.PresentAlchemist(present,x,z))
            {
                _pilotCitySurface.PresentAlchemist(false,0,0);return;
            }
            actor=_pilotCitySurface.AlchemistActor;
            if(!present||actor==null)return;
            bool same=wasVisible&&_pilotAlchemistMotion==actor;
            if(_pilotAlchemistMotion!=actor){_pilotAlchemistMotion=actor;RegisterActorMotion(actor);}
            Vector3 delta=wasVisible?actor.position-old:Vector3.zero;
            AnimatePilotAlchemistMotion(actor,delta,same,ref _pilotAlchemistLastMotion);
        }

        private string PilotAlchemistActionLabel()
        {
            if(!PilotCityActive)return null;
            if(_game.CanBeginPilotAlchemistHutVisit)return "Zur Alchemistenhütte gehen";
            if(!_game.AtPilotMasterAlchemist)return null;
            if(!_game.Progression.MetMasterAlchemist)return "Mit dem Meisteralchemisten sprechen";
            return _game.Progression.AcceptedAlchemistEscape?null:"Fluchthilfe zusagen";
        }
        private bool QueuePilotAlchemistAction()
        {
            if(SimulationPaused||_storageFault||PilotAlchemistActionLabel()==null)return false;
            _pilotAlchemistAction=true;return true;
        }
        private bool DrawPilotAlchemistInteraction(ArenaHudLayout layout)
        {
            if(!PilotCityActive)return false;
            var label=PilotAlchemistActionLabel();
            if(label!=null)
            {
                var rect=layout.QuestTrackerRect;
                if(GUI.Button(new Rect(rect.x+4,rect.yMax-39,rect.width-8,35),UiText.T(label)))QueuePilotAlchemistAction();
            }
            return true;
        }
        private void ProcessPilotAlchemistAction()
        {
            if(!_pilotAlchemistAction)return;
            _pilotAlchemistAction=false;
            if(SimulationPaused||_storageFault)return;
            if(_game.CanBeginPilotAlchemistHutVisit)
            {
                if(_game.TryBeginPilotAlchemistHutVisit()){ResetWorldInteractions();SaveCharacter();}
                return;
            }
            if(!_game.AtPilotMasterAlchemist)return;
            if(_game.Progression.AcceptedAlchemistEscape)return;
            var result=_game.Progression.MetMasterAlchemist?_game.AcceptPilotAlchemistEscape():_game.TalkToPilotMasterAlchemist();
            SetCanonicalMessage(result.Text);
            if(result.Accepted)SaveCharacter();
        }
        private bool PollPilotCity()
        {
            var layout=CurrentHudLayout();
            if(PollPilotTravelMenu(layout,ref _pilotCityAccumulator))return true;
            if(!ShowPilotCityHero()){_storageFault=true;SetMessage(()=>UiText.T("Der gespeicherte Reiseweg ist nicht verfügbar."));UpdateHud();return true;}
            if(Input.GetKeyDown(KeyCode.E))QueuePilotAlchemistAction();
            ProcessPilotAlchemistAction();
            if(_storageFault){UpdateHud();return true;}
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
            if(SimulationPaused){x=z=0;_pilotCityAccumulator=0;}else _pilotCityAccumulator+=Mathf.Min(Time.deltaTime,.25f);
            for(int i=0;i<CatchUpLimit&&_pilotCityAccumulator>=TickSeconds;i++)
            {
                _pilotCityAccumulator-=TickSeconds;long before=_game.Progression.PilotCityTransit.Value.DistanceMm;
                bool returning=_game.Progression.PilotCityTransit.Value.Returning;
                long worldZ=returning?-z:z,worldX=returning?-x:x;
                var side=_game.Progression.PilotAlchemistHutVisit;
                _game.SetMoveInput(side.HasValue?worldX:0,side.HasValue?0:worldZ);StepObservedSimulation();
                if(side.HasValue)
                {
                    var current=_game.Progression.PilotAlchemistHutVisit.Value;
                    _pilotCityMoved|=side.Value.DistanceMm!=current.DistanceMm;
                    if(current.DistanceMm==0&&worldX>200&&_game.TryCancelPilotAlchemistHutVisit())
                    { _pilotCityMoved=false;SaveCharacter();break; }
                }
                else _pilotCityMoved|=before!=_game.Progression.PilotCityTransit.Value.DistanceMm;
            }
            if(_pilotCityMoved&&x==0&&z==0){_pilotCityMoved=false;SaveCharacter();}
            if(!ShowPilotCityHero())return true;
            RefreshWorldSky();FollowHeroLight();UpdateWorldCamera();UpdateHud();UpdateMenu();
            var state=_game.Progression.PilotCityTransit.Value;
            if(_game.Progression.PilotAlchemistHutVisit.HasValue)return true;
            if(state.DistanceMm==state.LengthMm)
            {
                var next=_game.TryPreparePilotCityArrival();
                if(next==null){SetMessage(()=>UiText.T("Der ursprüngliche Reisezugang ist nicht verfügbar."));return true;}
                WriteCharacterCheckpoint(next.Progression,next.SaveHealthCheckpoint());
                if(_storageFault)return true;
                bool curfew=state.Returning&&_game.ImmergruenCurfew;
                var heading=_hero.rotation;
                ReleasePilotCitySurface();
                InstallNewRunPresented(next,()=>UiText.T(curfew?ArenaSimulation.ImmergruenLeaveText:state.Returning?"Reisewald":"Immergrün"));
                _resourceTouch.TransferTo(_movementTouch);
                _pilotCityDepartureClearance=state.Returning;
                float hx=next.PlayerXmm*.001f,hz=next.PlayerZmm*.001f;
                _hero.position=new Vector3(hx,1.05f+GroundHeight(hx,hz)+WalkSurfaceHeight(hx,hz),hz);
                _hero.rotation=Quaternion.Euler(0,180,0)*heading;_cameraRig?.RebaseHeading(180);
                RefreshCameraOccluders();_cameraRig?.SnapToTarget();RefreshWorldSky();_regionFade=0;UpdateHud();return true;
            }
            long progressInput=z;
            if(state.DistanceMm==0&&progressInput< -200&&_game.TryCancelPilotCityTransit())
            {
                _pilotCityCancelled=true;SaveCharacter();ReleasePilotCitySurface();_resourceTouch.TransferTo(_movementTouch);_accumulator=0;
            }
            return true;
        }
    }
}
