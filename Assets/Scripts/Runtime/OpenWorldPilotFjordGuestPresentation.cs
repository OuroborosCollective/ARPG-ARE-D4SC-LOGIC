using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    // Projects only the deterministic guest-right stages. Story admission owns the visible addition.
    public sealed partial class ArenaRuntime
    {
        private OpenWorldPilotFjordGuestSurface _pilotFjordGuestSurface;
        private Transform _pilotFjordSpeaker,_pilotFjordGuard;
        private const string PilotFjordGuardResource="ARE/Fjordwellen/Guard";
        private bool _pilotFjordGuestRequested, _pilotFjordGuestUnavailable;
        private bool PilotFjordStoryActive=>PilotHiddenFjordActive&&_game.Progression.AdmittedAlchemistFjordFissure&&_game.Progression.AcceptedAlchemistEscape;
        private bool EnsurePilotFjordGuestSurface()
        {
            if(!PilotFjordStoryActive)return true;
            if(_pilotFjordGuestSurface!=null)return true;
            try
            {
                _pilotFjordGuestSurface=OpenWorldPilotFjordGuestSurface.Create(transform);
                return true;
            }
            catch(System.Exception e)
            {
                Debug.LogError("Fjord guest source rejected: "+e.Message);ReleasePilotFjordGuestSurface();return false;
            }
        }
        private bool PresentPilotFjordGuestActor(ref Transform actor,string name,string asset,long x,long z,Vector3 toward,bool visible)
        {
            if(!visible){if(actor!=null)actor.gameObject.SetActive(false);return true;}
            if(_pilotHiddenFjordSurface==null||!_pilotHiddenFjordSurface.TryGround(x*.001f,z*.001f,out float y))return false;
            if(!OpenWorldPilotFjordGuestLayout.CanStand(x,z,_game.Progression.AlchemistLodgingFurnished))return false;
            Vector3 at=new Vector3(x*.001f,y,z*.001f);
            if(actor==null)
            {
                var prefab=Resources.Load<GameObject>(asset);
                if(prefab==null)return false;
                var host=new GameObject(name).transform;host.SetParent(transform,false);host.position=at;
                if(!PassiveArtVisuals.TryBindGroundedPrefab(host,prefab,y)){Destroy(host.gameObject);return false;}
                if(asset==PilotFjordGuardResource)
                {
                    var anim=host.GetComponentInChildren<Animator>(true);
                    if(anim==null||anim.avatar==null||!anim.avatar.isValid||anim.applyRootMotion||anim.runtimeAnimatorController==null)
                    {Destroy(host.gameObject);return false;}
                    // The accepted story action posts the faction's armed visual; it grants no combat authority.
                    var culling=anim.cullingMode;anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                    anim.Rebind();anim.Update(0f);
                    if(!anim.HasState(0,Animator.StringToHash("Base Layer.Guard_Shield"))){Destroy(host.gameObject);return false;}
                    anim.SetInteger("Stance",1);anim.Play("Base Layer.Guard_Shield",0,0f);anim.Update(0f);anim.cullingMode=culling;
                }
                actor=host;RegisterActorMotion(actor);
            }
            actor.position=at;Vector3 facing=toward-at;facing.y=0f;
            if(facing.sqrMagnitude>.01f)actor.rotation=Quaternion.LookRotation(facing);
            actor.gameObject.SetActive(true);return true;
        }
        private bool PresentPilotFjordGuest()
        {
            if(!PilotFjordStoryActive)return true;
            if(!EnsurePilotFjordGuestSurface())return false;
            var stage=_game.Progression.PilotFjordGuestStage;
            _pilotFjordGuestSurface.SetStage(stage);
            bool speaker=PresentPilotFjordGuestActor(ref _pilotFjordSpeaker,"ARE Fjord village speaker - source stand-in","ARE/Visuals/FolkAlter0",
                OpenWorldPilotFjordGuestLayout.SpeakerX,OpenWorldPilotFjordGuestLayout.SpeakerZ,new Vector3(358f,0,552f),true);
            bool guard=PresentPilotFjordGuestActor(ref _pilotFjordGuard,"ARE Fjord lodging guard - Hirschwacht",PilotFjordGuardResource,
                OpenWorldPilotFjordGuestLayout.GuardX,OpenWorldPilotFjordGuestLayout.GuardZ,new Vector3(349f,0,546f),_game.Progression.AlchemistFluchtProtectionFulfilled);
            return speaker&&guard;
        }
        private void ReleasePilotFjordGuestSurface()
        {
            _pilotFjordGuestSurface?.Dispose();_pilotFjordGuestSurface=null;_pilotFjordGuestRequested=false;_pilotFjordGuestUnavailable=false;
            if(_pilotFjordSpeaker!=null){_actorAnimations.Remove(_pilotFjordSpeaker);_pilotFjordSpeaker.gameObject.SetActive(false);Destroy(_pilotFjordSpeaker.gameObject);_pilotFjordSpeaker=null;}
            if(_pilotFjordGuard!=null){_actorAnimations.Remove(_pilotFjordGuard);_pilotFjordGuard.gameObject.SetActive(false);Destroy(_pilotFjordGuard.gameObject);_pilotFjordGuard=null;}
        }
        private string PilotFjordGuestObjective()
        {
            switch(_game.Progression.PilotFjordGuestStage)
            {
                case PilotFjordGuestStage.None:return "Begleite den Meisteralchemisten zum Versammlungsplatz.";
                case PilotFjordGuestStage.Requested:return "Bitte den Dorfsprecher um Schutz.";
                case PilotFjordGuestStage.Granted:return "Richte die Unterkunft ein.";
                case PilotFjordGuestStage.Furnished:return "Gehe zum Wachposten und stelle die Wache auf.";
                case PilotFjordGuestStage.Guarded:return "Sprich mit dem Meisteralchemisten.";
                default:return SlateObjective();
            }
        }
        private string PilotFjordGuestActionLabel()
        {
            if(_pilotFjordGuestUnavailable||!PilotFjordStoryActive)return null;
            switch(_game.Progression.PilotFjordGuestStage)
            {
                case PilotFjordGuestStage.None:return _game.AtPilotFjordMeeting?"Zuflucht erbitten":null;
                case PilotFjordGuestStage.Requested:return _game.AtPilotFjordMeeting?"Schutzgespräch führen":null;
                case PilotFjordGuestStage.Granted:return _game.AtPilotFjordLodging?"Unterkunft einrichten":null;
                case PilotFjordGuestStage.Furnished:return _game.AtPilotFjordGuard?"Wache aufstellen":null;
                case PilotFjordGuestStage.Guarded:return _game.AtPilotFjordLodging?"Transportzeichen erfragen":null;
                default:return null;
            }
        }
        private bool QueuePilotFjordGuestAction()
        {
            if(_storageFault||SimulationPaused||PilotFjordGuestActionLabel()==null)return false;
            _pilotFjordGuestRequested=true;return true;
        }
        private SlateStage LodgingAction =>
            !_pilotFjordGuestUnavailable && PilotFjordStoryActive ? _game.SlateAction : SlateStage.None;

        private void DrawPilotFjordGuestInteraction(ArenaHudLayout layout)
        {
            var action = LodgingAction;
            if (action != SlateStage.None)
            {
                if (GUI.Button(layout.ContextActionRect, SlateLabel(action))) PerformSlateAction(action);
                return;
            }
            var label=PilotFjordGuestActionLabel();
            if(label==null)return;
            Rect q=layout.QuestTrackerRect;
            if(GUI.Button(new Rect(q.x+4,q.yMax-39,q.width-8,35),UiText.T(label)))QueuePilotFjordGuestAction();
        }
        private void ProcessPilotFjordGuestAction()
        {
            if(!_pilotFjordGuestRequested)return;
            _pilotFjordGuestRequested=false;
            if(_storageFault||SimulationPaused||PilotFjordGuestActionLabel()==null)return;
            SocialResult result;
            switch(_game.Progression.PilotFjordGuestStage)
            {
                case PilotFjordGuestStage.None:result=_game.TryRequestAlchemistRefuge();break;
                case PilotFjordGuestStage.Requested:result=_game.TryGrantAlchemistRefuge();break;
                case PilotFjordGuestStage.Granted:result=_game.TryFurnishAlchemistLodging();break;
                case PilotFjordGuestStage.Furnished:result=_game.TryPostAlchemistGuard();break;
                case PilotFjordGuestStage.Guarded:result=_game.TryHearAlchemistTransportClue();break;
                default:return;
            }
            SetCanonicalMessage(result.Text);
            if(result.Accepted)SaveCharacter();
        }
    }
}
