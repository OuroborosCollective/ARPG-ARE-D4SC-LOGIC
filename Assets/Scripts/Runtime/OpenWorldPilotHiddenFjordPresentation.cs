using System;
using System.Collections.Generic;
using AreArpg.Core;
using UnityEngine;
using Input = AreArpg.UnityClient.PlayerDevice;

namespace AreArpg.UnityClient
{
    // Isolated pilot only. Normal input never starts this technical visit; the genuine
    // story admission is a separate, as-yet-unimplemented owner decision.
    public sealed partial class ArenaRuntime
    {
        private OpenWorldPilotHiddenFjordSurface _pilotHiddenFjordSurface;
        private readonly List<Renderer> _pilotHiddenFjordParkedRenderers=new List<Renderer>();
        private float _pilotHiddenFjordAccumulator;
        private long _pilotHiddenFjordX,_pilotHiddenFjordZ;
        private bool _pilotHiddenFjordMoved,_pilotHiddenFjordSnap,_pilotHiddenFjordStepped;
        private bool PilotHiddenFjordActive=>OpenWorldPilotRuntimeEnabled&&_game?.Progression.PilotHiddenFjordVisit.HasValue==true;

        private void ParkHiddenFjordRenderer(Transform root)
        {
            if(root==null)return;
            foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if(renderer==null||renderer.forceRenderingOff||(_hero!=null&&renderer.transform.IsChildOf(_hero)))continue;
                renderer.forceRenderingOff=true;_pilotHiddenFjordParkedRenderers.Add(renderer);
            }
        }
        private bool EnsurePilotHiddenFjordSurface()
        {
            if(_pilotHiddenFjordSurface!=null)return true;
            if(!PilotHiddenFjordActive)return false;
            try
            {
                _pilotHiddenFjordSurface=OpenWorldPilotHiddenFjordSurface.Create(transform);
                foreach(var p in _chapterScenery)ParkHiddenFjordRenderer(p);
                foreach(var p in _monsterVisuals.Values)ParkHiddenFjordRenderer(p);
                foreach(var p in _npcVisuals.Values)ParkHiddenFjordRenderer(p);
                foreach(var p in _lootVisuals.Values)ParkHiddenFjordRenderer(p);
                ParkHiddenFjordRenderer(_worldPassage);
                ResetWorldInteractions();_resourceTouch.Reset();_movementTouch.Reset();
                _pilotHiddenFjordSnap=true;_worldSkyArea=int.MinValue;_worldSkyPhase=ulong.MaxValue;
                return true;
            }
            catch(Exception e)
            {
                Debug.LogError("Pilot hidden Fjord surface rejected: "+e.Message);
                ReleasePilotHiddenFjordSurface();return false;
            }
        }
        private void ReleasePilotHiddenFjordSurface()
        {
            ReleasePilotFjordGuestSurface();
            _pilotHiddenFjordSurface?.Dispose();_pilotHiddenFjordSurface=null;
            foreach(var r in _pilotHiddenFjordParkedRenderers)if(r!=null)r.forceRenderingOff=false;
            _pilotHiddenFjordParkedRenderers.Clear();_pilotHiddenFjordAccumulator=0;_pilotHiddenFjordMoved=_pilotHiddenFjordSnap=_pilotHiddenFjordStepped=false;
        }
        private bool ShowPilotHiddenFjordHero()
        {
            if(!PilotHiddenFjordActive||!EnsurePilotHiddenFjordSurface()||_hero==null)return false;
            var p=OpenWorldPilotProjection.Capture(_game);
            if(!p.HasWorldPose||p.Location!=OpenWorldPilotProjection.Space.HiddenFjordTechnical)return false;
            float x=p.WorldXmm*.001f,z=p.WorldZmm*.001f;
            float y;
            if(p.WorldXmm>OpenWorldPilotHiddenFjordLayout.EntryX)y=p.WorldYmm*.001f; // actual short original station seam
            else if(!_pilotHiddenFjordSurface.TryGround(x,z,out y))return false;
            _hero.position=new Vector3(x,y+1.05f,z);
            PresentFjordPilotEscort();
            if(!_pilotFjordGuestUnavailable&&!PresentPilotFjordGuest())
            {
                ReleasePilotFjordGuestSurface();
                _pilotFjordGuestUnavailable=true;
                ReportNeuroArt("Fjord-Gastrecht",false);
                SetMessage(()=>UiText.English?"Fjord characters unavailable. You can still return.":"Fjordfiguren fehlen. Der Rückweg bleibt offen.");
            }
            bool animate=_pilotHiddenFjordSnap||_pilotHiddenFjordStepped||SimulationPaused||
                p.WorldXmm!=_pilotHiddenFjordX||p.WorldZmm!=_pilotHiddenFjordZ;
            if(_pilotHiddenFjordSnap)
            {
                _pilotHiddenFjordSnap=false;_pilotHiddenFjordX=p.WorldXmm;_pilotHiddenFjordZ=p.WorldZmm;
                _cameraRig?.SetOccluders(_pilotHiddenFjordSurface.CameraOccluders);_cameraRig?.SnapToTarget();
            }
            if(animate)AnimateActor(_hero,p.WorldXmm-_pilotHiddenFjordX,p.WorldZmm-_pilotHiddenFjordZ);
            _pilotHiddenFjordStepped=false;
            _pilotHiddenFjordX=p.WorldXmm;_pilotHiddenFjordZ=p.WorldZmm;return true;
        }
        private void ClearHiddenFjordPendingActions()
        {
            // Technical walking never queues original station interactions to execute later.
            _pendingWorldInteraction=null;_pendingSkills.Clear();_pendingNpcActions.Clear();_pendingMastery.Clear();
            _pendingPickup=_pendingLantern=_pendingDodge=_pendingFlask=_pendingHeal=_guardMouse=false;
            _pendingCampDonation=_pendingTakeRation=false;
            _meleeChain.Clear();_guardFinger=-1;
        }
        private bool PollPilotHiddenFjord()
        {
            var layout=CurrentHudLayout();
            if(PollPilotTravelMenu(layout,ref _pilotHiddenFjordAccumulator))return true;
            if(!ShowPilotHiddenFjordHero()){SetMessage(()=>UiText.T("Der gespeicherte Reiseweg ist nicht verfügbar."));UpdateHud();return true;}
            ClearHiddenFjordPendingActions();
            if (Input.GetKeyDown(KeyCode.E) && !_pilotFjordGuestRequested)
            {
                var action = LodgingAction;
                if (action != SlateStage.None) PerformSlateAction(action);
                else QueuePilotFjordGuestAction();
            }
            ProcessPilotFjordGuestAction();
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
            if(SimulationPaused){x=z=0;_pilotHiddenFjordAccumulator=0;}else _pilotHiddenFjordAccumulator+=Mathf.Min(Time.deltaTime,.25f);
            for(int i=0;i<CatchUpLimit&&_pilotHiddenFjordAccumulator>=TickSeconds;i++)
            {
                _pilotHiddenFjordAccumulator-=TickSeconds;
                _pilotHiddenFjordStepped=true;
                var before=_game.Progression.PilotHiddenFjordVisit.Value;
                _game.SetMoveInput(x,z);StepObservedSimulation();
                var after=_game.Progression.PilotHiddenFjordVisit.Value;
                _pilotHiddenFjordMoved|=before.WorldXmm!=after.WorldXmm||before.WorldZmm!=after.WorldZmm;
                if(OpenWorldPilotHiddenFjordTechnicalVisit.WantsReturn(x,z)&&_game.TryCancelPilotHiddenFjordTechnicalVisit())
                {
                    ClearHiddenFjordPendingActions();SaveCharacter();ReleasePilotHiddenFjordSurface();_resourceTouch.Reset();_accumulator=0;
                    float hx=_game.PlayerXmm*.001f,hz=_game.PlayerZmm*.001f;
                    _hero.position=new Vector3(hx,1.05f+GroundHeight(hx,hz)+WalkSurfaceHeight(hx,hz),hz);
                    PresentNormalPilotEscort();
                    _game.SetMoveInput(0,0);_worldSkyArea=int.MinValue;_worldSkyPhase=ulong.MaxValue;
                    RefreshCameraOccluders();_cameraRig?.SnapToTarget();RefreshWorldSky();_regionFade=0;UpdateHud();return true;
                }
            }
            if(_pilotHiddenFjordMoved&&x==0&&z==0){_pilotHiddenFjordMoved=false;SaveCharacter();}
            if(!ShowPilotHiddenFjordHero())return true;
            RefreshWorldSky();FollowHeroLight();UpdateWorldCamera();UpdateHud();UpdateMenu();
            if(_hudChapter!=null&&_hudGameplay!=null&&_hudGameplay.activeSelf)
            {
                _hudChapter.text=UiText.T("Verborgenes Fjorddorf");
                _hudObjective.text=PilotFjordStoryActive?UiText.T(PilotFjordGuestObjective()):
                    UiText.English?"Technical walk: return by the same fissure.":"Technischer Rundgang: Rückweg durch dieselbe Felsspalte.";
                _hudMessage.text=PilotFjordStoryActive?MessageForDisplay:"";_hudNpc.SetActive(false);_hudCamp.SetActive(false);_hudMastery.SetActive(false);
            }
            return true;
        }
    }
}
