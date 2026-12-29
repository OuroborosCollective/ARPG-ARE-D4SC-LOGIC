using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Rendering;

namespace AreArpg.UnityClient
{
    /// <summary>Exact passive bridge presentation resource. Core state is never read or written here.
    /// The same loader is exercised by the isolated native geometry fixture.</summary>
    public sealed class OpenWorldPilotBridgeSurface : IDisposable
    {
        public const string Asset = "ARE/OpenWorldPilot/BridgeTerrain";
        public const string SourceSha = "bb012a5e948bbb3f778d59aa8d33f9b46c85907d748f76b3d81e5b47e100ea08";
        public const string HorizonAsset = "ARE/OpenWorldPilot/HorizonTerrain";
        public const string HorizonSha = "79e064e27c97841e935b7e10442172f5e152d3a6669fde836d9d2f4f7d3c7ec5";
        private GameObject _root,_baseHorizon;
        private readonly List<MeshCollider> _colliders=new List<MeshCollider>();
        private readonly List<Mesh> _meshes=new List<Mesh>();
        private readonly List<GameObject> _parts=new List<GameObject>();
        private bool _bridgeMode;
        public int Count => _colliders.Count;
        public bool Active => _root!=null&&_root.activeSelf&&_bridgeMode;
        private OpenWorldPilotBridgeSurface(){}
        // OWP1 carries one-sided walking surfaces. A strip exported with
        // reversed winding acts like a ceiling through the traveller's body.
        // Reorient only entire downward tiles. Never flatten a fold or touch
        // the separate OWH1 horizon, vertical faces or a mixed-winding mesh.
        public static bool SetGroundGeometry(Mesh target, Vector3[] vertices, int[] indices)
        {
            if (indices.Length == 0 || indices.Length % 3 != 0)
                throw new InvalidDataException("Invalid ground triangles.");
            bool down = true;
            for (int i = 0; i < indices.Length; i += 3)
            {
                var a = vertices[indices[i]];
                var b = vertices[indices[i + 1]];
                var c = vertices[indices[i + 2]];
                double y = ((double)b.z - a.z) * ((double)c.x - a.x)
                         - ((double)b.x - a.x) * ((double)c.z - a.z);
                if (!(y < 0)) { down = false; break; }
            }
            if (down)
            {
                indices = (int[])indices.Clone();
                for (int i = 0; i < indices.Length; i += 3)
                    (indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);
            }
            target.vertices = vertices;
            target.triangles = indices;
            return down;
        }

        public static OpenWorldPilotBridgeSurface Create(TextAsset asset,Material material,Transform parent,int layer)
        {
            if(asset==null||material==null)throw new ArgumentNullException("bridge surface inputs");
            var s=new OpenWorldPilotBridgeSurface();
            try{
                byte[] bytes=asset.bytes;
                using(var sha=SHA256.Create())
                    if(BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant()!=SourceSha)throw new InvalidDataException("bridge terrain hash");
                s._root=new GameObject("ARE OpenWorld Pilot bridge presentation");
                if(parent!=null)s._root.transform.SetParent(parent,true);
                s._root.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);s._root.SetActive(false);
                using(var r=new BinaryReader(new MemoryStream(bytes))){
                    if(System.Text.Encoding.ASCII.GetString(r.ReadBytes(4))!="OWP1"||r.ReadInt32()!=6)throw new InvalidDataException("bridge terrain header");
                    int nv=0,nt=0;
                    for(int i=0;i<6;i++){
                        int n=r.ReadInt32();if(n<=0||n>4096)throw new InvalidDataException("bridge name");
                        string name=System.Text.Encoding.UTF8.GetString(r.ReadBytes(n));int vc=r.ReadInt32(),tc=r.ReadInt32();
                        if(vc<3||vc>100000||tc<1||tc>100000)throw new InvalidDataException("bridge dimensions");
                        var vertices=new Vector3[vc];for(int j=0;j<vc;j++)vertices[j]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                        var indices=new int[tc*3];for(int j=0;j<indices.Length;j++){indices[j]=r.ReadInt32();if(indices[j]<0||indices[j]>=vc)throw new InvalidDataException("bridge index");}
                        var m=new Mesh{name=name,indexFormat=vc>65535?IndexFormat.UInt32:IndexFormat.UInt16};s._meshes.Add(m);
                        SetGroundGeometry(m,vertices,indices);
                        var uv=new Vector2[vc];for(int j=0;j<vc;j++)uv[j]=new Vector2(vertices[j].x/16f,vertices[j].z/16f);
                        m.uv=uv;m.RecalculateNormals();m.RecalculateBounds();
                        var go=new GameObject(name);go.transform.SetParent(s._root.transform,false);go.layer=layer;s._parts.Add(go);
                        go.AddComponent<MeshFilter>().sharedMesh=m;go.AddComponent<MeshRenderer>().sharedMaterial=material;
                        var col=go.AddComponent<MeshCollider>();col.sharedMesh=m;s._colliders.Add(col);nv+=vc;nt+=tc;
                    }
                    if(nv!=10231||nt!=19520||r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("bridge readback");
                }
                return s;
            }catch{s.Dispose();throw;}
        }
        // Exact pilot V2 passive ridge geometry, including the already baked distant LODs.
        // Never attach collision or gameplay components to these meshes.
        public void AddHorizon(TextAsset asset,Material material)
        {
            if(_root==null||asset==null||material==null)throw new ArgumentNullException("pilot horizon");
            byte[] bytes=asset.bytes;
            using(var sha=SHA256.Create())
                if(BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant()!=HorizonSha)throw new InvalidDataException("pilot horizon hash");
            var root=new GameObject("ARE OpenWorld Pilot horizon - passive");
            root.transform.SetParent(_root.transform,false);
            using(var r=new BinaryReader(new MemoryStream(bytes))){
                if(System.Text.Encoding.ASCII.GetString(r.ReadBytes(4))!="OWH1"||r.ReadInt32()!=18)throw new InvalidDataException("horizon header");
                int nv=0,nt=0;
                for(int i=0;i<18;i++){
                    int n=r.ReadInt32();if(n<=0||n>4096)throw new InvalidDataException("horizon name");
                    string name=System.Text.Encoding.UTF8.GetString(r.ReadBytes(n));int vc=r.ReadInt32(),tc=r.ReadInt32();
                    if(vc<3||vc>100000||tc<1||tc>100000)throw new InvalidDataException("horizon dimensions");
                    var v=new Vector3[vc];for(int j=0;j<vc;j++)v[j]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                    var indices=new int[tc*3];for(int j=0;j<indices.Length;j++){indices[j]=r.ReadInt32();if(indices[j]<0||indices[j]>=vc)throw new InvalidDataException("horizon index");}
                    var mesh=new Mesh{name=name,indexFormat=vc>65535?IndexFormat.UInt32:IndexFormat.UInt16};_meshes.Add(mesh);mesh.vertices=v;mesh.triangles=indices;
                    var uv=new Vector2[vc];for(int j=0;j<vc;j++)uv[j]=new Vector2(v[j].x/16f,v[j].z/16f);
                    mesh.uv=uv;mesh.RecalculateNormals();mesh.RecalculateBounds();
                    var go=new GameObject(name);go.transform.SetParent(root.transform,false);go.layer=29;
                    if(i==0){if(name!="Ashen mountain relief outside terrain corridors - VISUAL ONLY")throw new InvalidDataException("horizon base identity");_baseHorizon=go;}
                    go.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var ren=go.AddComponent<MeshRenderer>();ren.sharedMaterial=material;ren.shadowCastingMode=ShadowCastingMode.Off;ren.receiveShadows=false;ren.lightProbeUsage=LightProbeUsage.Off;ren.reflectionProbeUsage=ReflectionProbeUsage.Off;
                    nv+=vc;nt+=tc;
                }
                if(nv!=73295||nt!=109943||r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("horizon readback");
            }
        }
        public void SetActive(bool value)
        {
            if(_root==null)return;
            _bridgeMode=value;
            foreach(var part in _parts)if(part!=null)part.SetActive(true);
            foreach(var col in _colliders)if(col!=null)col.enabled=value;
            _root.SetActive(value);if(value)Physics.SyncTransforms();
        }
        // Keep only the real village terrain and connector visible from the native
        // Wildwood. Its own source terrain owns the other four tiles and all collision.
        public void SetExteriorBackdrop(bool visible)
        {
            if(_root==null)return;
            if(!_bridgeMode && _root.activeSelf==visible && _parts.Count>=6 && !_parts[2].activeSelf) return;
            _bridgeMode=false;
            for(int i=0;i<_parts.Count;i++)if(_parts[i]!=null)_parts[i].SetActive(i<2);
            foreach(var col in _colliders)if(col!=null)col.enabled=false;
            _root.SetActive(visible);
        }
        public bool SetCliffReliefExcluded(bool excluded)
        {
            if(_baseHorizon==null)return false;
            _baseHorizon.SetActive(!excluded);return true;
        }
        public bool TryGround(float x,float z,out float y)
        {
            y=float.NegativeInfinity;
            if(!Active)return false;
            foreach(var col in _colliders)
                if(col!=null&&col.Raycast(new Ray(new Vector3(x,1000,z),Vector3.down),out var hit,2200f))y=Mathf.Max(y,hit.point.y);
            return !float.IsNegativeInfinity(y);
        }
        public void Dispose()
        {
            if(_root!=null){_root.SetActive(false);UnityEngine.Object.Destroy(_root);}_root=null;_colliders.Clear();_parts.Clear();_bridgeMode=false;
            foreach(var mesh in _meshes)if(mesh!=null)UnityEngine.Object.Destroy(mesh);_meshes.Clear();
        }
    }
}
