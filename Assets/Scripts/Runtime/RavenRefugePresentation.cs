using System;
using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>Silent, optional Raven encounter. The Core archive owns its state; art remains replaceable.</summary>
    public sealed partial class ArenaRuntime
    {
        private Transform _ravenGuide, _ravenArm, _ravenPlate, _ravenPlateLid;
        private Animator _ravenAnimator;
        private RavenFilmView _ravenFilm;
        private bool _ravenFilmReceiptPending;
        public bool RavenFilmOpen => _ravenFilm != null;
        private Quaternion _ravenArmRest;
        private readonly Transform[] _ravenSigns = new Transform[3];
        private static readonly RavenLead[] RavenRitual = { RavenLead.Life, RavenLead.Death, RavenLead.Dream };
        private static readonly RavenLead[] RavenTargets = { RavenLead.Guide,RavenLead.Life,RavenLead.Death,RavenLead.Dream,RavenLead.Open };
        private int _ravenProjected = -1;
        private static readonly Color RavenStone = new Color(.07f,.075f,.10f);
        private static readonly Color RavenRed = new Color(.52f,.035f,.055f);
        private static readonly Color RavenDormant = new Color(.19f,.17f,.20f);

        private void ResetRavenProjection()
        {
            _ravenGuide = _ravenArm = _ravenPlate = _ravenPlateLid = null;
            _ravenAnimator=null;
            Array.Clear(_ravenSigns,0,_ravenSigns.Length);_ravenProjected=-1;
        }

        private Transform RavenPiece(Transform parent,PrimitiveType shape,string name,Vector3 position,Vector3 scale,Color color,float metallic=0f)
        {
            var part=Shape(shape,name,position,scale,color,metallic);
            part.SetParent(parent,true);
            var col=part.GetComponent<Collider>();if(col!=null){col.enabled=false;Destroy(col);}
            return part;
        }

        private Transform SpawnRavenGuide(Vector3 at,bool chamber)
        {
            var host=new GameObject(chamber?"ARE_Rabentod_Refuge":"ARE_Rabentod_Guide").transform;
            host.position=at; _chapterScenery.Add(host);
            var asset=Resources.Load<GameObject>("ARE/Raben/Rabentod_Placeholder");
            if(PassiveArtVisuals.TryBindPrefab(host,asset))
            {
                _ravenAnimator=host.GetComponentInChildren<Animator>(true);
                foreach(Transform t in host.GetComponentsInChildren<Transform>(true))
                    if(t.name=="Rabentod_GesteArm"){_ravenArm=t;_ravenArmRest=t.localRotation;break;}
            }
            else
            {
                RavenPiece(host,PrimitiveType.Capsule,"Rabentod_Ersatzkoerper",at+Vector3.up*.90f,new Vector3(.43f,.73f,.32f),RavenStone,.35f);
                RavenPiece(host,PrimitiveType.Sphere,"Rabentod_Ersatzkopf",at+Vector3.up*1.63f,new Vector3(.25f,.31f,.29f),RavenStone,.35f);
                RavenPiece(host,PrimitiveType.Cube,"Rabentod_Ersatzschnabel",at+new Vector3(0,1.56f,.18f),new Vector3(.10f,.10f,.22f),RavenStone,.4f);
                RavenPiece(host,PrimitiveType.Sphere,"Rabentod_Ersatzauge",at+new Vector3(-.085f,1.66f,.098f),Vector3.one*.034f,RavenRed);
                RavenPiece(host,PrimitiveType.Sphere,"Rabentod_Ersatzauge",at+new Vector3(.085f,1.66f,.098f),Vector3.one*.034f,RavenRed);
            }
            return host;
        }

        private void BuildRavenSign(RavenLead lead,int i)
        {
            RavenRefuge.Locate(lead,out long x,out long z);var at=new Vector3(x*.001f,GroundHeight(x*.001f,z*.001f),z*.001f);
            var root=new GameObject("ARE_RavenSign_"+lead).transform;root.position=at;_chapterScenery.Add(root);
            RavenPiece(root,PrimitiveType.Cube,"Rabenzeichen_Stein",at+Vector3.up*.09f,new Vector3(.72f,.18f,.72f),RavenStone,.15f);
            var glyph=new GameObject("Rabenzeichen_Glyphe").transform;glyph.SetParent(root,false);glyph.position=at+Vector3.up*.20f;
            // Each original glyph is recognisable even without the interaction label: living stem, closed cross, tilted dream diamond.
            void Line(Vector3 a,Vector3 b)
            {
                var delta=b-a;var part=RavenPiece(glyph,PrimitiveType.Cube,"Rabenzeichen_Linie",glyph.position+(a+b)*.5f,
                    new Vector3(.05f,.035f,delta.magnitude),RavenDormant,.45f);
                part.rotation=Quaternion.LookRotation(delta,Vector3.up);
            }
            if(lead==RavenLead.Life)
            {
                Line(new Vector3(0,0,-.22f),new Vector3(0,0,.24f));
                Line(new Vector3(0,0,.02f),new Vector3(-.21f,0,.20f));
                Line(new Vector3(0,0,.02f),new Vector3(.21f,0,.20f));
            }
            else if(lead==RavenLead.Death)
            {
                Line(new Vector3(-.20f,0,-.20f),new Vector3(.20f,0,.20f));
                Line(new Vector3(-.20f,0,.20f),new Vector3(.20f,0,-.20f));
            }
            else
            {
                var a=new Vector3(0,0,.24f);var b=new Vector3(.24f,0,0);var c=new Vector3(0,0,-.24f);var e=new Vector3(-.24f,0,0);
                Line(a,b);Line(b,c);Line(c,e);Line(e,a);Line(e,b);
            }
            _ravenSigns[i]=root;
        }

        private void BuildRavenPlate()
        {
            float x=RavenRefuge.DoorX*.001f,z=RavenRefuge.DoorZ*.001f;var at=new Vector3(x,GroundHeight(x,z),z);
            var root=new GameObject("ARE_RavenRefuge_Plate").transform;root.position=at;_chapterScenery.Add(root);
            RavenPiece(root,PrimitiveType.Cube,"Verborgener_Kammerzugang",at+Vector3.up*.028f,new Vector3(1.05f,.05f,1.05f),Color.black);
            _ravenPlateLid=RavenPiece(root,PrimitiveType.Cube,"Raben_Steinplatte",at+Vector3.up*.10f,new Vector3(1.05f,.16f,1.05f),RavenStone);
            _ravenPlate=root;
        }

        private void RefreshRavenCourt()
        {
            if(!_game.InCourt || !_game.Progression.RavenProtectionEligible)return;
            var p=_game.Progression;
            int state=(p.HasRavenLead(RavenLead.Guide)?1:0)|(p.HasRavenLead(RavenLead.Life)?2:0)|
                (p.HasRavenLead(RavenLead.Death)?4:0)|(p.HasRavenLead(RavenLead.Dream)?8:0)|(p.RavenRefugeOpen?16:0);
            if(_ravenProjected==state)return;
            int previous=_ravenProjected;
            _ravenProjected=state;
            if(_ravenGuide==null)
            {
                float x=RavenRefuge.GuideX*.001f,z=RavenRefuge.GuideZ*.001f;
                _ravenGuide=SpawnRavenGuide(new Vector3(x,GroundHeight(x,z),z),false);
            }
            bool guide=p.HasRavenLead(RavenLead.Guide);
            // After the accepted encounter he wordlessly turns to the plate. The model's separate arm may pivot.
            Vector3 direction=guide?new Vector3(RavenRefuge.DoorX-RavenRefuge.GuideX,0,RavenRefuge.DoorZ-RavenRefuge.GuideZ):Vector3.back;
            _ravenGuide.rotation=Quaternion.LookRotation(direction);
            if(_ravenArm!=null)_ravenArm.localRotation=_ravenArmRest*Quaternion.Euler(guide?0f:35f,0,0);
            if(guide&&previous>=0&&(previous&1)==0&&_ravenAnimator!=null&&_ravenAnimator.HasState(0,Animator.StringToHash("Base Layer.Point")))
                _ravenAnimator.Play("Point",0,0f);
            if(!guide)return;
            for(int i=0;i<3;i++)
            {
                if(_ravenSigns[i]==null)BuildRavenSign(RavenRitual[i],i);
                bool active=p.HasRavenLead(RavenRitual[i]);
                var glyph=_ravenSigns[i].Find("Rabenzeichen_Glyphe");
                foreach(var renderer in glyph.GetComponentsInChildren<MeshRenderer>())
                {
                    var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);
                    block.SetColor("_BaseColor",active?RavenRed:RavenDormant);
                    block.SetColor("_Color",active?RavenRed:RavenDormant);renderer.SetPropertyBlock(block);
                }
            }
            if(_ravenPlate==null)BuildRavenPlate();
            _ravenPlateLid.localPosition=p.RavenRefugeOpen?new Vector3(-.84f,.10f,.05f):new Vector3(0,.10f,0);
            _ravenPlateLid.localRotation=p.RavenRefugeOpen?Quaternion.Euler(0,16f,0):Quaternion.identity;
        }

        private void BuildRavenRefugeRoom()
        {
            var root=new GameObject("ARE_Raven_Refuge").transform;
            root.position=new Vector3((RavenRefuge.MinX+RavenRefuge.MaxX)*.0005f,RavenRefuge.FloorY*.001f,(RavenRefuge.MinZ+RavenRefuge.MaxZ)*.0005f);
            _chapterScenery.Add(root);
            var art=Resources.Load<GameObject>("ARE/Raben/RavenRefugeRoom");
            if(!PassiveArtVisuals.TryBindPrefab(root,art))
            {
                var c=root.position;
                RavenPiece(root,PrimitiveType.Cube,"Raben_Kammer_Boden",c+Vector3.down*.05f,new Vector3(8f,.1f,9.5f),RavenStone);
                RavenPiece(root,PrimitiveType.Cube,"Raben_Kammer_Westwand",c+new Vector3(-4.15f,1.67f,0),new Vector3(.3f,3.35f,9.8f),RavenStone);
                RavenPiece(root,PrimitiveType.Cube,"Raben_Kammer_Ostwand",c+new Vector3(4.15f,1.67f,0),new Vector3(.3f,3.35f,9.8f),RavenStone);
                RavenPiece(root,PrimitiveType.Cube,"Raben_Kammer_Nordwand",c+new Vector3(0,1.67f,4.90f),new Vector3(8.3f,3.35f,.3f),RavenStone);
                RavenPiece(root,PrimitiveType.Cube,"Raben_Kammer_Suedwand_West",c+new Vector3(-3.15f,1.67f,-4.90f),new Vector3(1.70f,3.35f,.3f),RavenStone);
                RavenPiece(root,PrimitiveType.Cube,"Raben_Kammer_Suedwand_Ost",c+new Vector3(1.65f,1.67f,-4.90f),new Vector3(4.70f,3.35f,.3f),RavenStone);
            }
            for(int i=0;i<2;i++)
            {
                var lamp=new GameObject("Raben_Zuflucht_Licht_"+i);lamp.transform.SetParent(root,false);
                lamp.transform.localPosition=new Vector3(i==0?-3.67f:3.67f,1.2f,4.1f);
                var light=lamp.AddComponent<Light>();light.type=LightType.Point;light.color=new Color(.94f,.49f,.31f);light.range=6;light.intensity=2.2f;light.shadows=LightShadows.None;
            }
            _ravenGuide=SpawnRavenGuide(root.position+new Vector3(0,0,3.2f),true);_ravenGuide.rotation=Quaternion.LookRotation(Vector3.back);
        }

        private static string RavenLabel(RavenLead lead)
        {
            switch(lead)
            {
                case RavenLead.Guide:return "Rabentod ansehen";
                case RavenLead.Life:return "Zeichen: Leben";
                case RavenLead.Death:return "Zeichen: Tod";
                case RavenLead.Dream:return "Zeichen: Traum";
                case RavenLead.Open:return "Steinplatte öffnen";
                default:return "";
            }
        }

        private void AddRavenTargets()
        {
            foreach(RavenLead lead in RavenTargets)
                if(_game.TryLocateRavenLead(lead,out long x,out long z))
                    AddWorldTarget(WorldTargetKind.RavenLead,(int)lead,x,z,UiText.T(RavenLabel(lead)),lead==RavenLead.Guide?1.50f:1.15f);
        }

        private void ExecuteRavenLead(RavenLead lead)
        {
            if(lead==RavenLead.Guide)
            {
                if(RavenFilmOpen || !_game.TryLocateRavenLead(lead,out _,out _))return;
                if(_ravenGuide!=null)_atmosphere?.Effect("raven_dialogue",_ravenGuide.position+Vector3.up*1.35f,.7f);
                BeginRavenFilm();
                return;
            }
            AcceptRavenLead(lead);
        }

        private void BeginRavenFilm()
        {
            if(_hudCanvas==null)BuildHud();
            _game.SetMoveInput(0,0);ReleasePresentationTouches();DiscardQueuedStoryInput();
            _accumulator=0;_pendingWorldInteraction=null;
            var cover=AshenUiTheme.Image("RavenMandatoryFilm",_hudCanvas.transform,null,Color.black,false);
            AshenUiTheme.Stretch(cover.rectTransform);cover.raycastTarget=true;
            _ravenFilm=cover.gameObject.AddComponent<RavenFilmView>();
            // The opaque overlay owns the screen; do not burn the device's render budget on a hidden court.
            var worldCamera=_camera;bool restoreCamera=worldCamera!=null&&worldCamera.enabled;
            try
            {
                _ravenFilm.Open(_atmosphere==null?1f:_atmosphere.Muted?0f:_atmosphere.EffectsVolume, completed =>
                {
                    if(restoreCamera&&worldCamera!=null)worldCamera.enabled=true;
                    if(this==null)return;
                    _ravenFilm=null;_accumulator=0;
                    // Receipt is written only on the next authoritative tick following the actual complete film.
                    if(completed){_ravenFilmReceiptPending=true;_pendingWorldInteraction=()=>{_ravenFilmReceiptPending=false;AcceptRavenLead(RavenLead.Guide);};}
                });
                if(restoreCamera)worldCamera.enabled=false;
            }
            catch
            {
                if(restoreCamera&&worldCamera!=null)worldCamera.enabled=true;
                _ravenFilm=null;Destroy(cover.gameObject);throw;
            }
        }

        private void AcceptRavenLead(RavenLead lead)
        {
            if(!_game.TryFollowRavenLead(lead))return;
            SaveCharacter();
            if(_storageFault)return;
            RefreshRavenCourt();
            SetMessage(()=>UiText.T(lead==RavenLead.Guide?"Rabentod deutet schweigend auf den Turm.":
                lead==RavenLead.Open?"Die Steinplatte gibt den Weg unter den Turm frei.":
                lead==RavenLead.Dream?"Das dritte Zeichen antwortet. Die Steinplatte lässt sich öffnen.":"Das Zeichen antwortet mit einem schwachen roten Schimmer."));
        }
    }
}
