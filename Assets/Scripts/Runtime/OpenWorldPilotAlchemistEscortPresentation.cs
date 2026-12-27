using System;
using AreArpg.Core;
using UnityEngine;
using Input = AreArpg.UnityClient.PlayerDevice;

namespace AreArpg.UnityClient
{
    // This witness projects the accepted quest. It owns neither companion combat nor a new simulation.
    public sealed partial class ArenaRuntime
    {
        private Transform _pilotEscortActor;
        private bool _pilotFjordEscortRequested;
        private enum EscortSpace : byte { None, JourneyOrStation, Road, Fjord }
        private EscortSpace _pilotEscortSpace;
        private float _pilotEscortLastMotion=-100f;
        private bool EscortAccepted=>OpenWorldPilotRuntimeEnabled&&_game!=null&&_game.Progression.AcceptedAlchemistEscape&&!_game.GameOver;
        private void HidePilotEscort()
        {
            if(_pilotEscortActor!=null&&_pilotEscortActor.gameObject.activeSelf)_pilotEscortActor.gameObject.SetActive(false);
            _pilotEscortSpace=EscortSpace.None;_pilotEscortLastMotion=-100f;
        }
        private void ProjectPilotEscort(Vector3 at,EscortSpace space)
        {
            if(_pilotEscortActor==null)
            {
                var prefab=Resources.Load<GameObject>(OpenWorldPilotCitySurface.AlchemistVisualKey);
                if(prefab==null)return;
                var actor=new GameObject("ARE Meisteralchemist - journey escort").transform;
                actor.SetParent(transform,false);actor.position=at;
                if(!PassiveArtVisuals.TryBindGroundedPrefab(actor,prefab,at.y)){Destroy(actor.gameObject);return;}
                _pilotEscortActor=actor;
            }
            if(!_actorAnimations.ContainsKey(_pilotEscortActor))RegisterActorMotion(_pilotEscortActor);
            bool same=_pilotEscortActor.gameObject.activeSelf&&space==_pilotEscortSpace;
            Vector3 delta=same?at-_pilotEscortActor.position:Vector3.zero;
            _pilotEscortActor.position=at;_pilotEscortActor.gameObject.SetActive(true);_pilotEscortSpace=space;
            AnimatePilotAlchemistMotion(_pilotEscortActor,delta,same,ref _pilotEscortLastMotion);
        }

        // Projections can be presented twice per rendered frame and authority steps at 10 Hz.
        // Do not repeatedly reset an accepted walking pose between those steps. This is purely visual.
        private void AnimatePilotAlchemistMotion(Transform actor,Vector3 delta,bool same,ref float lastMotion)
        {
            if(!same)lastMotion=-100f;
            long dx=(long)(delta.x*1000),dz=(long)(delta.z*1000);
            if(dx!=0||dz!=0){lastMotion=Time.unscaledTime;AnimateActor(actor,dx,dz);}
            else if(Time.unscaledTime-lastMotion>.16f)AnimateActor(actor,0,0);
        }

        // Only a short clear line from the actual hero location is eligible. No collision or combat ownership.
        private bool LocalEscortPosition(long x,long z,Func<long,long,bool> legal,Func<long,long,float?> floor,out Vector3 at)
        {
            at=default;
            float? source=floor(x,z);if(!source.HasValue)return false;
            Vector3 back=_hero!=null?-_hero.forward:Vector3.back;back.y=0f;
            if(back.sqrMagnitude<.01f)back=Vector3.back;else back.Normalize();
            for(int radius=1400;radius>=700;radius-=700)
            for(int i=0;i<8;i++)
            {
                Vector3 dir=Quaternion.Euler(0,45*i,0)*back;
                long dx=(long)Math.Round(dir.x*radius),dz=(long)Math.Round(dir.z*radius);
                bool clear=true;for(int step=1;step<=4;step++)if(!legal(x+dx*step/4,z+dz*step/4)){clear=false;break;}
                if(!clear)continue;
                float? y=floor(x+dx,z+dz);if(!y.HasValue||Mathf.Abs(y.Value-source.Value)>1.25f)continue;
                at=new Vector3((x+dx)*.001f,y.Value,(z+dz)*.001f);return true;
            }
            return false;
        }
        private void PresentNormalPilotEscort()
        {
            bool originalRoute=_game!=null&&_game.Progression.PilotNorthVisit?.Spoke==OpenWorldPilotSpoke.North&&
                (_game.InAschenzoll&&!_game.InJourney||_game.InJourney&&!_game.InImmergruen&&!_game.InJourneyCave&&_game.LongRoadToImmergruen);
            if(!EscortAccepted||!originalRoute||PilotRoadActive||PilotCityActive||PilotHiddenFjordActive)
            {HidePilotEscort();return;}
            float? Floor(long x,long z)=>GroundHeight(x*.001f,z*.001f)+WalkSurfaceHeight(x*.001f,z*.001f);
            if(LocalEscortPosition(_game.PlayerXmm,_game.PlayerZmm,_game.CanStand,Floor,out var at))
                ProjectPilotEscort(at,EscortSpace.JourneyOrStation);
            else HidePilotEscort();
        }
        private void PresentRoadPilotEscort()
        {
            if(!EscortAccepted||_pilotRoadSurface==null||!_game.Progression.PilotRoadTransit.HasValue){HidePilotEscort();return;}
            var r=_game.Progression.PilotRoadTransit.Value;
            if(!r.Returning){HidePilotEscort();return;}
            long d=r.DistanceMm-1400;
            float x=(r.StartXmm+(r.TargetXmm-r.StartXmm)*d/r.LengthMm)*.001f;
            float z=(r.StartZmm+(r.TargetZmm-r.StartZmm)*d/r.LengthMm)*.001f;
            if(!_pilotRoadSurface.TryGround(x,z,out float y))
            {
                d=Math.Min(r.LengthMm,r.DistanceMm+1400);
                x=(r.StartXmm+(r.TargetXmm-r.StartXmm)*d/r.LengthMm)*.001f;
                z=(r.StartZmm+(r.TargetZmm-r.StartZmm)*d/r.LengthMm)*.001f;
                if(!_pilotRoadSurface.TryGround(x,z,out y)){HidePilotEscort();return;}
            }
            var at=_pilotRoadSurface.LocalFromWorld(new Vector3(x,_pilotRoadSurface.Origin.y,z));at.y=y;
            ProjectPilotEscort(at,EscortSpace.Road);
        }
        private void PresentFjordPilotEscort()
        {
            if(!EscortAccepted||!_game.Progression.AdmittedAlchemistFjordFissure||!_game.Progression.PilotHiddenFjordVisit.HasValue||
                _pilotHiddenFjordSurface==null){HidePilotEscort();return;}
            var v=_game.Progression.PilotHiddenFjordVisit.Value;
            if(_game.Progression.AlchemistLodgingFurnished)
            {
                const long x=345500,z=543000;
                if(OpenWorldPilotFjordGuestLayout.CanStand(x,z,true)&&_pilotHiddenFjordSurface.TryGround(x*.001f,z*.001f,out float y))
                    ProjectPilotEscort(new Vector3(x*.001f,y,z*.001f),EscortSpace.Fjord);
                else HidePilotEscort();
                return;
            }
            bool Legal(long x,long z)=>x<=OpenWorldPilotHiddenFjordLayout.EntryX?
                OpenWorldPilotFjordGuestLayout.CanStand(x,z,false):
                x<=v.AnchorXmm&&Math.Abs(z-v.AnchorZmm)<=350;
            float? Floor(long x,long z)
            {
                if(!Legal(x,z))return null;
                if(x>OpenWorldPilotHiddenFjordLayout.EntryX)return 14.804f;
                return _pilotHiddenFjordSurface.TryGround(x*.001f,z*.001f,out float y)?y:(float?)null;
            }
            if(LocalEscortPosition(v.WorldXmm,v.WorldZmm,Legal,Floor,out var at))
                ProjectPilotEscort(at,EscortSpace.Fjord);
            else HidePilotEscort();
        }
        private bool QueuePilotHiddenFjordEscort()
        {
            if(!EscortAccepted||SimulationPaused||_storageFault||!_game.CanBeginPilotHiddenFjordEscortVisit)return false;
            _pilotFjordEscortRequested=true;return true;
        }
        private bool DrawPilotHiddenFjordEscortHint(ArenaHudLayout layout)
        {
            if(!EscortAccepted||!_game.CanBeginPilotHiddenFjordEscortVisit)return false;
            Rect q=layout.QuestTrackerRect;
            if(GUI.Button(new Rect(q.x+4,q.yMax-39,q.width-8,35),UiText.T("Verborgene Felsspalte betreten")))QueuePilotHiddenFjordEscort();
            return true;
        }
        private bool PollPilotHiddenFjordEscortEntry()
        {
            if(OpenWorldPilotRuntimeEnabled&&Input.GetKeyDown(KeyCode.E))QueuePilotHiddenFjordEscort();
            if(!_pilotFjordEscortRequested)return false;
            _pilotFjordEscortRequested=false;
            if(SimulationPaused||_storageFault||!_game.TryBeginPilotHiddenFjordEscortVisit())return false;
            HidePilotEscort();
            if(!EnsurePilotHiddenFjordSurface())
            {
                _game.TryCancelPilotHiddenFjordTechnicalVisit();
                SetCanonicalMessage("Der gespeicherte Reiseweg ist nicht verfügbar.");return true;
            }
            SaveCharacter();
            if(_storageFault){UpdateHud();return true;}
            return PollPilotHiddenFjord();
        }
    }
}
