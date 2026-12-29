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
    public sealed class OpenWorldPilotRoadSurface : IDisposable
    {
        public const string Asset="ARE/OpenWorldPilot/RoadTerrain";
        public const string SourceSha="edaa5b8ac1d0d97208240d27fa55e79fad67f57aab8bb356c07a90ac7dec3c55";
        public static readonly Vector3 StationOrigin=new Vector3(456f,14.8043212890625f,530f);
        public static readonly Vector3 RoadOrigin=new Vector3(482.4f,14.8043212890625f,850f);
        readonly List<Mesh> _meshes=new List<Mesh>();
        readonly List<MeshCollider> _colliders=new List<MeshCollider>();
        GameObject _root;
        public bool Reverse {get;private set;}
        public Vector3 Origin=>Reverse?RoadOrigin:StationOrigin;
        private Quaternion WorldToLocal=>Quaternion.identity;
        public Vector3 LocalFromWorld(Vector3 world)=>WorldToLocal*(world-Origin);
        public Vector3 WorldFromLocal(Vector3 local)=>Quaternion.Inverse(WorldToLocal)*local+Origin;
        OpenWorldPilotRoadSurface(){}
        public static OpenWorldPilotRoadSurface Create(TextAsset asset,Material material,Transform parent,bool reverse)
        {
            if(asset==null||material==null)throw new ArgumentNullException("station-road terrain");
            var s=new OpenWorldPilotRoadSurface{Reverse=reverse};
            try
            {
                byte[] bytes=asset.bytes;using(var sha=SHA256.Create())
                    if(BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant()!=SourceSha)throw new InvalidDataException("station-road terrain hash");
                s._root=new GameObject("ARE OpenWorld Pilot station-road connector");s._root.transform.SetParent(parent,true);
                // The baked vertices already use exterior metres. Keep the collider
                // fixed on both approaches, independent of the source of the stick.
                s._root.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                using(var r=new BinaryReader(new MemoryStream(bytes)))
                {
                    if(System.Text.Encoding.ASCII.GetString(r.ReadBytes(4))!="OWR1"||r.ReadInt32()!=3)throw new InvalidDataException("station-road terrain header");
                    int nv=0,nt=0;
                    for(int i=0;i<3;i++)
                    {
                        int n=r.ReadInt32();if(n<=0||n>4096)throw new InvalidDataException("station-road terrain name");
                        string name=System.Text.Encoding.UTF8.GetString(r.ReadBytes(n));int vc=r.ReadInt32(),tc=r.ReadInt32();
                        if(vc<3||vc>100000||tc<1||tc>100000)throw new InvalidDataException("station-road terrain dimensions");
                        var v=new Vector3[vc];for(int j=0;j<vc;j++)v[j]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                        var indices=new int[tc*3];for(int j=0;j<indices.Length;j++){indices[j]=r.ReadInt32();if(indices[j]<0||indices[j]>=vc)throw new InvalidDataException("station-road terrain index");}
                        var m=new Mesh{name=name,indexFormat=vc>65535?IndexFormat.UInt32:IndexFormat.UInt16};s._meshes.Add(m);m.vertices=v;m.triangles=indices;
                        var uv=new Vector2[vc];for(int j=0;j<vc;j++)uv[j]=new Vector2(v[j].x/16f,v[j].z/16f);m.uv=uv;m.RecalculateNormals();m.RecalculateBounds();
                        var go=new GameObject(name);go.transform.SetParent(s._root.transform,false);go.layer=29;
                        go.AddComponent<MeshFilter>().sharedMesh=m;
                        var ren=go.AddComponent<MeshRenderer>();ren.sharedMaterial=material;
                        // The live journey road owns its matching terrain on the return.
                        ren.enabled=!reverse||i!=2;
                        var c=go.AddComponent<MeshCollider>();c.sharedMesh=m;s._colliders.Add(c);nv+=vc;nt+=tc;
                    }
                    if(nv!=25123||nt!=49152||r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("station-road terrain readback");
                }
                Physics.SyncTransforms();return s;
            }
            catch{s.Dispose();throw;}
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
            if(_root!=null){_root.SetActive(false);UnityEngine.Object.Destroy(_root);}_root=null;_colliders.Clear();
            foreach(var m in _meshes)if(m!=null)UnityEngine.Object.Destroy(m);_meshes.Clear();
        }
    }
}
