using AreArpg.Core;
using UnityEngine;
using Input = AreArpg.UnityClient.PlayerDevice;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        private OpenWorldPilotCliffSurface _pilotCliffSurface;
        private OpenWorldPilotBlackCityExteriorSurface _pilotUpperCitySurface;
        private bool PilotUpperCliffActive=>PilotCliffActive&&_game.Progression.PilotUpperCliffVisit.HasValue;
        private bool CanStartPilotUpperCliff=>PilotCliffActive&&_game.CanBeginPilotUpperCliffVisit;
        private bool EnsurePilotUpperCitySurface()
        {
            if(_pilotUpperCitySurface!=null)return true;
            if(!EnsurePilotCliffSurface())return false;
            try
            {
                _pilotUpperCitySurface=OpenWorldPilotBlackCityExteriorSurface.Create(transform);
                if(!_pilotCliffSurface.SetUpperCliffVisualReplaced(true)){ReleasePilotUpperCitySurface();return false;}
                _cameraRig?.SetScenicTerrain(_pilotUpperCitySurface.ClearCameraEye);
                _pilotCliffSnap=true;return true;
            }
            catch(System.Exception e){Debug.LogError("Pilot upper cliff exterior rejected: "+e.Message);ReleasePilotUpperCitySurface();return false;}
        }
        private void ReleasePilotUpperCitySurface()
        {
            _pilotUpperCitySurface?.Dispose();_pilotUpperCitySurface=null;
            if(_pilotCliffSurface!=null){_pilotCliffSurface.SetUpperCliffVisualReplaced(false);_cameraRig?.SetScenicTerrain(_pilotCliffSurface.ClearCameraEye);_cameraRig?.SetOccluders(null);}
        }
        private bool StartPilotUpperCliff()
        {
            if(!CanStartPilotUpperCliff||!EnsurePilotUpperCitySurface())return false;
            if(!_game.TryBeginPilotUpperCliffVisit()){ReleasePilotUpperCitySurface();return false;}
            _pilotCliffAccumulator=0;_pilotCliffMoved=false;_pilotCliffSnap=true;
            if(!ShowPilotCliffHero()){_game.TryEndPilotUpperCliffVisit();ReleasePilotUpperCitySurface();return false;}
            SaveCharacter();return !_storageFault;
        }
        private bool FinishPilotUpperCliff()
        {
            if(!_game.TryEndPilotUpperCliffVisit())return false;
            SaveCharacter();ReleasePilotUpperCitySurface();_pilotCliffAccumulator=0;_pilotCliffMoved=false;_game.SetMoveInput(0,0);_pilotCliffSnap=true;
            return ShowPilotCliffHero()&&!_storageFault;
        }
        private float _pilotCliffAccumulator;
        private bool _pilotCliffMoved,_pilotCliffSnap;
        private long _pilotCliffLastX,_pilotCliffLastZ;
        private bool PilotCliffActive=>OpenWorldPilotRuntimeEnabled&&_game!=null&&_game.Progression.PilotCliffVisit.HasValue;
        private bool CanStartPilotCliff=>OpenWorldPilotRuntimeEnabled&&_resourceLand!=null&&_game.CanBeginPilotCliffVisit;
        private bool TryWalkPilotCliffFromWildwood(long x,long z)
        {
            if(x<200||SimulationPaused||_storageFault||_resourceBusy||!CanStartPilotCliff||
                _resourceLand.Xmm<=_resourcePreviousXmm)return false;
            // The authored lower path leaves Wildwood on the eastern side.
            // Start only on a real approach toward its exact Core-validated join;
            // proximity, westbound return, incidental lateral motion and idle are not departure.
            long dx=OpenWorldPilotCliffPath.GateXmm-_resourceLand.Xmm;
            long dz=OpenWorldPilotCliffPath.GateZmm-_resourceLand.Zmm;
            long oldDx=OpenWorldPilotCliffPath.GateXmm-_resourcePreviousXmm;
            long oldDz=OpenWorldPilotCliffPath.GateZmm-_resourcePreviousZmm;
            // An east-side overshoot is intentionally not an automatic entry:
            // its saved join points west, so the existing east input would reverse it.
            // Keep the explicit original action and Core tangent unchanged.
            if(dx<0||dx*dx+dz*dz>=oldDx*oldDx+oldDz*oldDz||
                ((dx!=0||dz!=0)&&x*dx+z*dz<=0))return false;
            return QueueResourceLand();
        }
        private bool EnsurePilotCliffSurface()
        {
            if(_pilotCliffSurface!=null)return true;
            if(!OpenWorldPilotActivation.Active||!EnsurePilotBridgeSurface())return false;
            var route=Resources.Load<TextAsset>(OpenWorldPilotCliffSurface.Asset);
            var horizon=Resources.Load<TextAsset>(OpenWorldPilotCliffSurface.HorizonAsset);
            var mask=Resources.Load<TextAsset>(OpenWorldPilotCliffSurface.RoadMaskAsset);
            var roadTexture=Resources.Load<Texture2D>(OpenWorldPilotCliffSurface.RoadTextureAsset);
            var material=Resources.Load<Material>("ARE/Visuals/WoodlandGround");
            if(route==null||horizon==null||mask==null||roadTexture==null||material==null)return false;
            try
            {
                _pilotCliffSurface=OpenWorldPilotCliffSurface.Create(route,horizon,mask,roadTexture,material,transform);
                if(!_pilotBridgeSurface.SetCliffReliefExcluded(true)){ReleasePilotCliffSurface();return false;}
                _cameraRig?.SetScenicTerrain(_pilotCliffSurface.ClearCameraEye);
                _pilotCliffSnap=true;return true;
            }
            catch(System.Exception e){Debug.LogError("Pilot cliff connector rejected: "+e.Message);ReleasePilotCliffSurface();return false;}
        }
        private void ReleasePilotCliffSurface()
        {
            ReleasePilotUpperCitySurface();
            _cameraRig?.SetScenicTerrain(null);
            _pilotCliffSurface?.Dispose();_pilotCliffSurface=null;
            _pilotBridgeSurface?.SetCliffReliefExcluded(false);
            _pilotCliffAccumulator=0;_pilotCliffMoved=false;_pilotCliffSnap=false;
        }
        private bool StartPilotCliff()
        {
            if(!EnsurePilotCliffSurface())return false;
            if(!_game.TryBeginPilotCliffVisit()){ReleasePilotCliffSurface();return false;}
            // The lower path uses the same resource touch owner as Wildwood.
            _pilotCliffAccumulator=0;_pilotCliffMoved=false;
            if(!ShowPilotCliffHero()){_game.TryEndPilotCliffVisit();ReleasePilotCliffSurface();return false;}
            SaveCharacter();return !_storageFault;
        }
        private bool ShowPilotCliffHero()
        {
            if(!PilotCliffActive||!EnsurePilotCliffSurface())return false;
            var p=OpenWorldPilotProjection.Capture(_game);
            if(!p.HasWorldPose)return false;
            float x=p.WorldXmm*.001f,z=p.WorldZmm*.001f,y;
            if(p.Location==OpenWorldPilotProjection.Space.UpperCliffApproach||p.Location==OpenWorldPilotProjection.Space.BlackCityTechnical)
            {
                if(!EnsurePilotUpperCitySurface()||!_pilotUpperCitySurface.TryGround(x,z,out y))return false;
            }
            else if(p.Location!=OpenWorldPilotProjection.Space.CliffApproach||!_pilotCliffSurface.TryGround(x,z,out y))return false;
            if(_hero!=null)_hero.position=new Vector3(x,y+1.05f,z);
            if(_pilotCliffSnap)
            {
                _pilotCliffLastX=p.WorldXmm;_pilotCliffLastZ=p.WorldZmm;
                _cameraRig?.SetOccluders(_pilotUpperCitySurface?.CameraOccluders);_cameraRig?.SnapToTarget();_pilotCliffSnap=false;
            }
            return true;
        }
        private bool FinishPilotCliff()
        {
            if(!_game.TryEndPilotCliffVisit())return false;
            // Returning to Wildwood keeps the same finger captured until it is lifted.
            SaveCharacter();ReleasePilotCliffSurface();_resourceAccumulator=0;
            _resourcePreviousXmm=_resourceLand.Xmm;_resourcePreviousZmm=_resourceLand.Zmm;_resourcePreviousYmm=_resourceLand.Ymm;
            _game.SetMoveInput(0,0);ShowResourceLandHero();AnimateActor(_hero,0,0);RefreshWorldSky();FollowHeroLight();UpdateWorldCamera();RefreshResourceHud(CurrentHudLayout());
            return !_storageFault;
        }
        private bool PollPilotCliff()
        {
            var layout=CurrentHudLayout();
            if(PollPilotTravelMenu(layout,ref _pilotCliffAccumulator))return true;
            if(!ShowPilotCliffHero()){_storageFault=true;SetMessage(()=>UiText.English?"Saved cliff route cannot be displayed.":"Der gespeicherte Klippenweg kann nicht dargestellt werden.");return true;}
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
                _cameraRig?.ObserveTouch(touch.fingerId,touch.phase,point,safe&&!ResourceLandControlsAt(layout,point,true)&&!layout.BlocksCameraGesture(point,false,false,false,false));
                var control=safe&&layout.MoveRect.Contains(point)?ArenaHudControl.Move:ArenaHudControl.None;
                if(!_resourceTouch.TryMove(touch.fingerId,touch.phase,point,layout,control,out Vector2 direction))continue;
                captured=true;x=(long)(direction.x*10000);z=(long)(direction.y*10000);
            }
            if(_resourceTouch.IsCaptured&&!captured)_resourceTouch.Reset();_cameraRig?.EndTouchFrame();
            if(_scriptedMove.HasValue){x=_scriptedMove.Value.x;z=_scriptedMove.Value.z;}else CameraRelativeMove(ref x,ref z);
            if(SimulationPaused){x=z=0;_pilotCliffAccumulator=0;}else
            {
                if(CanStartPilotUpperCliff&&x>2000&&StartPilotUpperCliff())return true;
                _pilotCliffAccumulator+=Mathf.Min(Time.deltaTime,.25f);
            }
            for(int i=0;i<CatchUpLimit&&_pilotCliffAccumulator>=TickSeconds;i++)
            {
                _pilotCliffAccumulator-=TickSeconds;
                var before=_game.Progression.PilotCliffVisit.Value;var upperBefore=_game.Progression.PilotUpperCliffVisit;var cityBefore=_game.Progression.PilotBlackCityTechnicalVisit;_game.SetMoveInput(x,z);_game.Step();
                var after=_game.Progression.PilotCliffVisit.Value;var upperAfter=_game.Progression.PilotUpperCliffVisit;var cityAfter=_game.Progression.PilotBlackCityTechnicalVisit;
                _pilotCliffMoved|=before.DistanceMm!=after.DistanceMm||before.OffsetMm!=after.OffsetMm||
                    upperBefore?.DistanceMm!=upperAfter?.DistanceMm||upperBefore?.OffsetMm!=upperAfter?.OffsetMm||cityBefore?.Xmm!=cityAfter?.Xmm||cityBefore?.Zmm!=cityAfter?.Zmm;
                if((!before.AtWaitingPad&&after.AtWaitingPad)||(upperAfter?.AtCityThreshold==true&&upperBefore?.AtCityThreshold!=true)||(cityBefore.HasValue&&cityAfter.HasValue&&(cityBefore.Value.Xmm<OpenWorldPilotBlackCityTechnicalLayout.GateX)!=(cityAfter.Value.Xmm<OpenWorldPilotBlackCityTechnicalLayout.GateX))){SaveCharacter();_pilotCliffMoved=false;}
                if(_storageFault)break;
            }
            if(_pilotCliffMoved&&x==0&&z==0){_pilotCliffMoved=false;SaveCharacter();}
            var v=_game.Progression.PilotCliffVisit.Value;var u=_game.Progression.PilotUpperCliffVisit;var t=u.HasValue?u.Value.Tangent:v.Tangent;
            if(!_game.Progression.PilotBlackCityTechnicalVisit.HasValue&&u.HasValue&&u.Value.DistanceMm==0&&(x*t.X+z*t.Z< -2000000||Input.GetKeyDown(KeyCode.J))&&FinishPilotUpperCliff())return true;
            if(!u.HasValue&&v.DistanceMm==0&&(x*t.X+z*t.Z< -2000000||Input.GetKeyDown(KeyCode.J))&&FinishPilotCliff())return true;
            if(!ShowPilotCliffHero())return true;
            var p=OpenWorldPilotProjection.Capture(_game);
            long dx=p.WorldXmm-_pilotCliffLastX,dz=p.WorldZmm-_pilotCliffLastZ;
            AnimateActor(_hero,dx,dz);
            _cameraRig?.SetMovementIntent((-x*t.Z+z*t.X)/10000);
            _cameraRig?.SetContext(x!=0||z!=0,false,false,_hero.position);
            _pilotCliffLastX=p.WorldXmm;_pilotCliffLastZ=p.WorldZmm;
            RefreshWorldSky();FollowHeroLight();UpdateWorldCamera();RefreshResourceHud(layout);
            return true;
        }
        private string PilotCliffRouteText()
        {
            var v=_game.Progression.PilotCliffVisit.Value;
            if(_game.Progression.PilotUpperCliffVisit.HasValue)
            {
                var u=_game.Progression.PilotUpperCliffVisit.Value;
                if(_game.Progression.PilotBlackCityTechnicalVisit.HasValue)return UiText.English?"Schieferstadt · technical inspection\nStory admission not connected":"Schieferstadt · technische Begehung\nQuest-Zugang noch nicht angebunden";
                if(u.AtCityThreshold)return UiText.English?
                    (_game.PilotCliffCityTimeReady?"City gate · lunar condition met\nStory admission not connected":"City gate · wait for night and half moon\nReturn anytime"):
                    (_game.PilotCliffCityTimeReady?"Stadttor · Mondbedingung erfüllt\nQuest-Zugang noch nicht angebunden":"Stadttor · Nacht und Halbmond abwarten\nRückweg jederzeit frei");
                return (UiText.English?"Upper cliff · ":"Oberer Klippenweg · ")+(u.DistanceMm/1000)+"/"+(u.LengthMm/1000)+" m\n"+(UiText.English?"Return anytime":"Rückweg jederzeit frei");
            }
            if(v.AtWaitingPad)return UiText.English?
                (_game.PilotCliffCityTimeReady?"Waiting ledge · lunar condition met\nContinue toward the city gate":"Waiting ledge · wait for night and half moon\nReturn anytime"):
                (_game.PilotCliffCityTimeReady?"Warteplatz · Mondbedingung erfüllt\nWeiter zum Stadttor":"Warteplatz · Nacht und Halbmond abwarten\nRückweg jederzeit frei");
            return (UiText.English?"Cliff path · ":"Klippenweg · ")+(v.DistanceMm/1000)+"/"+(v.LengthMm/1000)+" m\n"+(UiText.English?"Return anytime":"Rückweg jederzeit frei");
        }
    }
}
