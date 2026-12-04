using System.Collections.Generic;
using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        private Transform _fjordExterior, _fjordInterior;
        private readonly List<Light> _fjordLamps=new List<Light>();
        private void BuildFjordScenery()
        {
            _fjordLamps.Clear();
            var root=new GameObject("Rotwellen und Klippenburg").transform;
            _chapterScenery.Add(root);
            if(PassiveArtVisuals.TryBind(root,"FjordCastleRoute")){
                var bound=root.GetChild(0);
                _fjordExterior=bound.Find("Fjord und Außenburg");_fjordInterior=bound.Find("Saal und Seitenkammern");
            } else {
                _fjordExterior=new GameObject("Fjord und Außenburg").transform;_fjordExterior.SetParent(root,false);
                _fjordInterior=new GameObject("Saal und Seitenkammern").transform;_fjordInterior.SetParent(root,false);
                foreach(var tile in FjordRoute.Floors){
                    float x=(tile.West+tile.East)*.5f,z=(tile.South+tile.North)*.5f;
                    var deck=ChapterShape(PrimitiveType.Cube,tile.Name,new Vector3(x,FjordRoute.HeightMm((long)(x*1000),(long)(z*1000))*.001f-.1f,z),
                        new Vector3(tile.East-tile.West,.2f,tile.North-tile.South),new Color(.25f,.24f,.22f));
                    deck.SetParent(tile.Place==FjordPlace.Hall?_fjordInterior:_fjordExterior,true);
                    if(tile.Name=="Throntreppe")deck.rotation=Quaternion.Euler(-21.8f,0,0);
                }
                foreach(var solid in FjordRoute.Obstacles){
                    var block=ChapterShape(PrimitiveType.Cube,solid.Name,new Vector3((solid.West+solid.East)*.5f,1.5f,(solid.South+solid.North)*.5f),
                        new Vector3(solid.East-solid.West,3,solid.North-solid.South),new Color(.32f,.28f,.23f));
                    block.SetParent(solid.Place==FjordPlace.Hall?_fjordInterior:_fjordExterior,true);
                }
                var vault=ChapterShape(PrimitiveType.Cube,"Rittersaaldecke",new Vector3(-42,10,119),new Vector3(30,.3f,36),new Color(.15f,.14f,.16f));
                vault.SetParent(_fjordInterior,true);
            }
            FjordFire(_fjordExterior,"Hafenfenster",-55.5f,2.4f,1.8f,9f,2.7f);
            FjordFire(_fjordExterior,"Laterne am Nordtor",-46.5f,5.6f,15.3f,11f,3.8f);
            FjordFire(_fjordExterior,"Signalfeuer West",-48.1f,4.79f,65.6f,16f,7.1f);
            FjordFire(_fjordExterior,"Signalfeuer Ost",-35.9f,4.79f,65.6f,16f,7.1f);
            FjordFire(_fjordExterior,"Glut unter dem Wehrgang",-59,3.5f,84.8f,16f,4.7f);
            FjordFire(_fjordExterior,"Wachtfeuer der Saalpforte",-36,3.41f,97.8f,15f,6f);
            FjordFire(_fjordInterior,"Bogenfeuer West",-53,3.3f,107.8f,16f,5.8f);
            FjordFire(_fjordInterior,"Bogenfeuer Ost",-31,3.4f,120.8f,16f,5.1f);
            FjordFire(_fjordInterior,"Archivkerzen",-63.4f,2.1f,109.7f,9f,3f);
            FjordFire(_fjordInterior,"Feuer der Rüstkammer",-20.7f,2.1f,109.7f,9f,3f);
            FjordFire(_fjordInterior,"Thronglut",-48.8f,4.1f,133.7f,15f,6f);
            // FreightSign uses the ordinary inspectable 3D signs and its normal cleanup.
            FreightSign("Fjord_Westweg","← Rotwellen",new Vector3(-12.2f,1.1f,-1.15f));
            FreightSign("Fjord_Nordtor","↑ Klippenburg",new Vector3(-46.4f,1.1f,13.8f));
            RefreshFjordRooms();
        }
        private void FjordFire(Transform parent,string name,float x,float y,float z,float range,float intensity)
        {
            var lamp=new GameObject(name).AddComponent<Light>();
            lamp.transform.SetParent(parent,false);lamp.transform.position=new Vector3(x,y,z);
            lamp.type=LightType.Point;lamp.color=new Color(1f,.57f,.29f);
            lamp.range=range;lamp.intensity=intensity;lamp.shadows=LightShadows.None;
            lamp.enabled=false;_fjordLamps.Add(lamp);
        }
        private void RefreshFjordRooms()
        {
            if(_fjordExterior==null || _fjordInterior==null)return;
            var place=_game.FjordPlace;
            bool hall=place==FjordPlace.Hall;
            bool hallVisible=hall || place==FjordPlace.Bailey || place==FjordPlace.CastleRoad;
            if(_fjordExterior.gameObject.activeSelf==hall)_fjordExterior.gameObject.SetActive(!hall);
            if(_fjordInterior.gameObject.activeSelf!=hallVisible)_fjordInterior.gameObject.SetActive(hallVisible);
            var activeLights=hall?_fjordInterior:_fjordExterior;
            // Flame silhouettes share one mobile material. Only the two nearest flames in the current
            // room cast local light, and reduced effects uses one. The authored moon remains independent.
            Light first=null,second=null;
            float closest=32*32,next=32*32;
            float x=_game.PlayerXmm*.001f,z=_game.PlayerZmm*.001f;
            foreach(var lamp in _fjordLamps){
                if(lamp==null || lamp.transform.parent!=activeLights || !lamp.gameObject.activeInHierarchy)continue;
                var p=lamp.transform.position;float dx=p.x-x,dz=p.z-z,d=dx*dx+dz*dz;
                if(d<closest){second=first;next=closest;first=lamp;closest=d;}
                else if(d<next){second=lamp;next=d;}
            }
            if(_atmosphere!=null && _atmosphere.ReducedEffects)second=null;
            foreach(var lamp in _fjordLamps)
                if(lamp!=null)lamp.enabled=lamp==first || lamp==second;
        }
    }
}
