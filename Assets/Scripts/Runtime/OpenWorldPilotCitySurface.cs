using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Rendering;

namespace AreArpg.UnityClient
{
    // Geometry is pinned to the actual pilot V4 bake. Raycasts here affect presentation
    // height only, never the deterministic Core's permitted movement or story state.
    public sealed class OpenWorldPilotCitySurface : IDisposable
    {
        public const string Asset="ARE/OpenWorldPilot/CityTerrain";
        // A temporary owned character with a proven native humanoid locomotion controller.
        internal const string AlchemistVisualKey="ARE/Visuals/FolkArzt0";
        public const string SourceSha="8cae57cc3b2ea546429596181c63b674330eed0c3c5449be0e85c3cf0a76ca28";
        public static readonly Vector3 CityOrigin=new Vector3(519.65f,92.68634573364f,1330f);
        public static readonly Vector3 RoadOrigin=new Vector3(482.4f,14.8043212890625f,850f);
        readonly List<Mesh> _meshes=new List<Mesh>();
        readonly List<MeshCollider> _colliders=new List<MeshCollider>();
        GameObject _root;
        OpenWorldPilotAlchemistHutSurface _alchemistHut;
        Transform _alchemistActor;
        public GameObject AlchemistHutRoot=>_alchemistHut?.Root;
        public Transform AlchemistActor=>_alchemistActor;

        Transform _previewRoot;
        readonly Dictionary<int,Transform> _previewTiles=new Dictionary<int,Transform>();
        readonly Dictionary<int,int> _previewLods=new Dictionary<int,int>();
        public bool Reverse {get;private set;}
        public Vector3 Origin=>Reverse?CityOrigin:RoadOrigin;
        private Quaternion WorldToLocal=>Reverse?Quaternion.Euler(0,180,0):Quaternion.identity;
        public Vector3 LocalFromWorld(Vector3 world)=>WorldToLocal*(world-Origin);
        public Vector3 WorldFromLocal(Vector3 local)=>Quaternion.Inverse(WorldToLocal)*local+Origin;
        OpenWorldPilotCitySurface(){}
        public static OpenWorldPilotCitySurface Create(TextAsset asset,Material material,Transform parent,bool reverse)
        {
            if(asset==null||material==null)throw new ArgumentNullException("road-city terrain");
            var s=new OpenWorldPilotCitySurface{Reverse=reverse};
            try
            {
                byte[] bytes=asset.bytes;using(var sha=SHA256.Create())
                    if(BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant()!=SourceSha)throw new InvalidDataException("road-city terrain hash");
                s._root=new GameObject("ARE OpenWorld Pilot road-city connector");s._root.transform.SetParent(parent,true);
                // The baked vertices already use exterior metres. Keep the collider
                // fixed on both approaches, independent of the source of the stick.
                s._root.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                using(var r=new BinaryReader(new MemoryStream(bytes)))
                {
                    if(System.Text.Encoding.ASCII.GetString(r.ReadBytes(4))!="OWC1"||r.ReadInt32()!=4)throw new InvalidDataException("road-city terrain header");
                    int nv=0,nt=0;
                    for(int i=0;i<4;i++)
                    {
                        int n=r.ReadInt32();if(n<=0||n>4096)throw new InvalidDataException("road-city terrain name");
                        string name=System.Text.Encoding.UTF8.GetString(r.ReadBytes(n));int vc=r.ReadInt32(),tc=r.ReadInt32();
                        if(vc<3||vc>100000||tc<1||tc>100000)throw new InvalidDataException("road-city terrain dimensions");
                        var v=new Vector3[vc];for(int j=0;j<vc;j++)v[j]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                        var indices=new int[tc*3];for(int j=0;j<indices.Length;j++){indices[j]=r.ReadInt32();if(indices[j]<0||indices[j]>=vc)throw new InvalidDataException("road-city terrain index");}
                        var m=new Mesh{name=name,indexFormat=vc>65535?IndexFormat.UInt32:IndexFormat.UInt16};s._meshes.Add(m);m.vertices=v;m.triangles=indices;
                        var uv=new Vector2[vc];for(int j=0;j<vc;j++)uv[j]=new Vector2(v[j].x/16f,v[j].z/16f);m.uv=uv;m.RecalculateNormals();m.RecalculateBounds();
                        var go=new GameObject(name);go.transform.SetParent(s._root.transform,false);go.layer=29;
                        go.AddComponent<MeshFilter>().sharedMesh=m;
                        var ren=go.AddComponent<MeshRenderer>();ren.sharedMaterial=material;
                        // Source road and original private city tiles own visible texture and architecture; these receive only presentation rays.
                        ren.enabled=i==1||(reverse&&i==0);
                        var c=go.AddComponent<MeshCollider>();c.sharedMesh=m;s._colliders.Add(c);nv+=vc;nt+=tc;
                    }
                    if(nv!=28276||nt!=55296||r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("road-city terrain readback");
                }
                if(!reverse)
                {
                    var preview=new GameObject("Original Immergruen tile approach preview");
                    s._previewRoot=preview.transform;s._previewRoot.SetParent(s._root.transform,false);
                    s._previewRoot.localPosition=CityOrigin;s._previewRoot.localRotation=Quaternion.Euler(0,180,0);
                }
                Physics.SyncTransforms();return s;
            }
            catch{s.Dispose();throw;}
        }
        // Identical meadow variant on actual city and approach previews. The original
        // material and texture assets are never modified; no additional geometry.
        internal static bool ApplyMeadowVariant(Transform tile,int tx,int tz)
        {
            var ground=System.Array.Find(tile.GetComponentsInChildren<MeshRenderer>(true),r=>r.gameObject.name=="Ground");
            if(ground==null||ground.sharedMaterial==null||!ground.sharedMaterial.HasProperty("_BaseMap"))return false;
            var texture=Resources.Load<Texture2D>("ARE/OpenWorldPilot/ImmergruenMeadow/tile_"+tx+"_"+tz+"_ground");
            if(texture==null)return false;
            var block=new MaterialPropertyBlock();
            ground.GetPropertyBlock(block);block.SetTexture("_BaseMap",texture);ground.SetPropertyBlock(block);
            return true;
        }
        // Original private tiles staged only near the actual approach; original city steam/quests
        // still bind through the existing destination owner. The same near/far LOD bands limit load.
        public bool UpdatePreview(float worldX,float worldZ)
        {
            if(!UpdateAlchemistHut(worldX,worldZ))return false;
            if(Reverse)return true;
            float x=CityOrigin.x-worldX,z=CityOrigin.z-worldZ;
            for(int tz=5;tz<=7;tz++)for(int tx=3;tx<=5;tx++)
            {
                float cx=-224+64*tx,cz=-224+64*tz;
                float dx=Mathf.Max(0,Mathf.Abs(x-cx)-32),dz=Mathf.Max(0,Mathf.Abs(z-cz)-32);
                float distance=Mathf.Sqrt(dx*dx+dz*dz);
                int key=tz*8+tx;
                _previewTiles.TryGetValue(key,out var tile);
                if(tile==null&&distance<=64)
                {
                    tile=new GameObject("Original approach tile "+tx+"_"+tz).transform;
                    tile.SetParent(_previewRoot,false);tile.localPosition=new Vector3(cx,0,cz);
                    if(!PassiveArtVisuals.TryBind(tile,"Immergruen/Tile_"+tx+"_"+tz)){UnityEngine.Object.Destroy(tile.gameObject);return false;}
                    if(!ApplyMeadowVariant(tile,tx,tz)){UnityEngine.Object.Destroy(tile.gameObject);return false;}
                    _previewTiles[key]=tile;
                }
                if(tile==null)continue;
                bool visible=distance<=88;
                if(tile.gameObject.activeSelf!=visible)tile.gameObject.SetActive(visible);
                if(!visible)continue;
                int lod=distance<=16?0:1;
                if(_previewLods.TryGetValue(key,out var oldLod)&&oldLod==lod)continue;
                _previewLods[key]=lod;
                foreach(var renderer in tile.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if(renderer.gameObject.name=="Ground")continue;
                    var filter=renderer.GetComponent<MeshFilter>();
                    int levels=filter!=null&&filter.sharedMesh!=null?filter.sharedMesh.lodCount:1;
                    renderer.forceMeshLod=(short)Mathf.Min(lod,Mathf.Max(0,levels-1));
                    renderer.shadowCastingMode=lod==0?ShadowCastingMode.On:ShadowCastingMode.Off;
                }
            }
            return true;
        }
        // Original gate hut is staged near the genuine connector in both directions. No source textures
        // or terrain are replaced, no collision or passage authority is delegated to the visual.
        bool UpdateAlchemistHut(float worldX,float worldZ)
        {
            bool near=Mathf.Abs(worldX-472f)<=64f&&Mathf.Abs(worldZ-1120f)<=48f;
            if(!near){if(_alchemistHut?.Root!=null)_alchemistHut.Root.SetActive(false);if(_alchemistActor!=null)_alchemistActor.gameObject.SetActive(false);return true;}
            if(_alchemistHut==null)
            {
                try{_alchemistHut=OpenWorldPilotAlchemistHutSurface.Create(_root.transform);}
                catch(Exception e){Debug.LogError("Pilot alchemist hut source rejected: "+e.Message);return false;}
            }
            if(!_alchemistHut.Root.activeSelf)_alchemistHut.Root.SetActive(true);
            return true;
        }
        // The NPC is a technical generic source model until the owner selects a final look. It never writes gameplay.
        public bool PresentAlchemist(bool visible,float worldX,float worldZ)
        {
            if(!visible){if(_alchemistActor!=null)_alchemistActor.gameObject.SetActive(false);return true;}
            if(!TryGround(worldX,worldZ,out float y))return false;
            y+=Origin.y;
            var at=new Vector3(worldX,y,worldZ);
            if(_alchemistActor==null)
            {
                var prefab=Resources.Load<GameObject>(AlchemistVisualKey);
                if(prefab==null)return false;
                var actor=new GameObject("ARE Meisteralchemist - source stand-in").transform;actor.SetParent(_root.transform,false);actor.position=at;
                if(!PassiveArtVisuals.TryBindGroundedPrefab(actor,prefab,y)){UnityEngine.Object.Destroy(actor.gameObject);return false;}
                _alchemistActor=actor;
            }
            _alchemistActor.position=at;if(!_alchemistActor.gameObject.activeSelf)_alchemistActor.gameObject.SetActive(true);
            return true;
        }
        public bool TryGround(float worldX,float worldZ,out float y)
        {
            y=float.NegativeInfinity;
            var at=new Vector3(worldX,1000,worldZ);
            foreach(var c in _colliders)
                if(c!=null&&c.Raycast(new Ray(at,Vector3.down),out var hit,2200f))y=Mathf.Max(y,hit.point.y-Origin.y);
            return !float.IsNegativeInfinity(y);
        }
        public void Dispose()
        {
            _alchemistHut?.Dispose();_alchemistHut=null;_alchemistActor=null;
            if(_root!=null){_root.SetActive(false);UnityEngine.Object.Destroy(_root);}_root=null;_previewRoot=null;_previewTiles.Clear();_previewLods.Clear();_colliders.Clear();
            foreach(var m in _meshes)if(m!=null)UnityEngine.Object.Destroy(m);_meshes.Clear();
        }
    }
}
