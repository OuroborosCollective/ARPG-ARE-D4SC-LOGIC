using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using AreArpg.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace AreArpg.UnityClient
{
    // Geometry is pinned to actual native-tested source samples. Query colliders supply presentation
    // height only. The deterministic route coordinate owns all movement and crossing permissions.
    public sealed class OpenWorldPilotCliffSurface : IDisposable
    {
        public const string Asset="ARE/OpenWorldPilot/BlackCityCliffNative";
        public const string HorizonAsset="ARE/OpenWorldPilot/BlackCityCliffHorizon";
        public const string RoadMaskAsset="ARE/OpenWorldPilot/BlackCityCliffRoadMask";
        public const string RoadTextureAsset="ARE/OpenWorldPilot/BlackCityCliffRoadAsh";
        public const string RoadMaskSha="acffcd84e0f9e442f6720fe9623446436e7900ccd197e1f9537a24ffc9d86914";
        public const string HorizonSha="81f49d899217071db98fc82e6db2d8bb6fd1d4acd5c2bc9e364f71b3dc1bdc4b";
        readonly List<Mesh> _meshes=new List<Mesh>();
        readonly List<MeshCollider> _colliders=new List<MeshCollider>();
        GameObject _root;
        Material _roadMaterial;
        public int GroundColliderCount=>_colliders.Count;
        public GameObject Root=>_root;
        static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
        OpenWorldPilotCliffSurface(){}
        public static OpenWorldPilotCliffSurface Create(TextAsset route,TextAsset horizon,TextAsset roadMask,Texture2D roadTexture,Material material,Transform parent)
        {
            if(route==null||horizon==null||roadMask==null||roadTexture==null||material==null)throw new ArgumentNullException("cliff terrain inputs");
            var s=new OpenWorldPilotCliffSurface();
            try
            {
                if(Hash(route.bytes)!=OpenWorldPilotCliffPath.GeometrySha||Hash(horizon.bytes)!=HorizonSha||Hash(roadMask.bytes)!=RoadMaskSha)throw new InvalidDataException("cliff terrain hash");
                if(roadTexture.width!=1024||roadTexture.height!=1024)throw new InvalidDataException("cliff road texture dimensions");
                s._roadMaterial=new Material(material){name="ARE cliff ash road surface"};
                s._roadMaterial.SetTexture("_BaseMap",roadTexture);s._roadMaterial.SetTextureScale("_BaseMap",new Vector2(4,4));
                s._roadMaterial.SetTextureScale("_BumpMap",new Vector2(4,4));s._roadMaterial.SetTextureScale("_MetallicGlossMap",new Vector2(4,4));
                s._roadMaterial.SetFloat("_Smoothness",.30f);
                s._root=new GameObject("ARE OpenWorld Pilot east cliff");
                s._root.transform.SetParent(parent,true);s._root.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                using(var r=new BinaryReader(new MemoryStream(route.bytes)))
                using(var mask=new BinaryReader(new MemoryStream(roadMask.bytes)))
                {
                    if(System.Text.Encoding.ASCII.GetString(mask.ReadBytes(4))!="OWRM"||mask.ReadInt32()!=6)throw new InvalidDataException("cliff road mask header");
                    int roadTotal=0;
                    if(System.Text.Encoding.ASCII.GetString(r.ReadBytes(4))!="OWE1"||r.ReadInt32()!=6)throw new InvalidDataException("cliff terrain header");
                    int nv=0,nt=0;
                    for(int i=0;i<6;i++)
                    {
                        int n=r.ReadInt32();if(n<=0||n>4096)throw new InvalidDataException("cliff name");
                        string name=System.Text.Encoding.UTF8.GetString(r.ReadBytes(n));int vc=r.ReadInt32(),tc=r.ReadInt32();
                        var v=ReadVertices(r,vc);var idx=ReadTriangles(r,tc,vc);nv+=vc;nt+=tc;
                        if(mask.ReadInt32()!=tc)throw new InvalidDataException("cliff mask count");
                        var marks=mask.ReadBytes(tc);if(marks.Length!=tc)throw new InvalidDataException("cliff mask truncated");
                        foreach(byte mark in marks){if(mark>1)throw new InvalidDataException("cliff mask value");roadTotal+=mark;}
                        // Part 6 is the verified bounded passive subset from the geometry receipt.
                        // Replace it with the complete matching relief below; no double-drawing or passive collider.
                        if(i==5){if(!name.StartsWith("Passive cliff sides",StringComparison.Ordinal))throw new InvalidDataException("cliff passive part");continue;}
                        s.Attach(name,v,idx,material,i>=2,true,marks);
                    }
                    if(nv!=23956||nt!=46790||roadTotal!=9998||mask.BaseStream.Position!=mask.BaseStream.Length||r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("cliff binary readback");
                }
                using(var r=new BinaryReader(new MemoryStream(horizon.bytes)))
                {
                    if(System.Text.Encoding.ASCII.GetString(r.ReadBytes(4))!="OWEH")throw new InvalidDataException("cliff horizon header");
                    int vc=r.ReadInt32(),tc=r.ReadInt32();if(vc!=40451||tc!=74762)throw new InvalidDataException("cliff horizon dimensions");
                    var v=ReadVertices(r,vc);var idx=ReadTriangles(r,tc,vc);if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("cliff horizon trailing data");
                    s.Attach("ARE Cliff complementary passive relief",v,idx,material,true,false);
                }
                Physics.SyncTransforms();return s;
            }
            catch{s.Dispose();throw;}
        }
        static Vector3[] ReadVertices(BinaryReader r,int n)
        {
            if(n<3||n>100000)throw new InvalidDataException("cliff vertex count");
            var v=new Vector3[n];for(int j=0;j<n;j++)v[j]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());return v;
        }
        static int[] ReadTriangles(BinaryReader r,int n,int vc)
        {
            if(n<1||n>100000)throw new InvalidDataException("cliff triangle count");
            var ix=new int[n*3];for(int j=0;j<ix.Length;j++){ix[j]=r.ReadInt32();if(ix[j]<0||ix[j]>=vc)throw new InvalidDataException("cliff mesh index");}return ix;
        }
        void Attach(string name,Vector3[] v,int[] idx,Material material,bool render,bool collider,byte[] roadMarks=null)
        {
            var m=new Mesh{name=name,indexFormat=v.Length>65535?IndexFormat.UInt32:IndexFormat.UInt16};_meshes.Add(m);m.vertices=v;m.triangles=idx;
            var uv=new Vector2[v.Length];for(int j=0;j<v.Length;j++)uv[j]=new Vector2(v[j].x/16f,v[j].z/16f);m.uv=uv;m.RecalculateNormals();m.RecalculateBounds();
            var go=new GameObject(name);go.transform.SetParent(_root.transform,false);go.layer=29;
            go.AddComponent<MeshFilter>().sharedMesh=m;
            var ren=go.AddComponent<MeshRenderer>();ren.sharedMaterial=material;ren.enabled=render;
            if(render&&roadMarks!=null)
            {
                var dirt=new List<int>();var road=new List<int>();
                for(int i=0;i<roadMarks.Length;i++)
                {
                    var dest=roadMarks[i]!=0?road:dirt;dest.Add(idx[i*3]);dest.Add(idx[i*3+1]);dest.Add(idx[i*3+2]);
                }
                if(road.Count>0)
                {
                    // Same exact indexed geometry; only material partition changes. Native height queries include both groups.
                    m.subMeshCount=2;m.SetTriangles(dirt,0,false);m.SetTriangles(road,1,false);
                    ren.sharedMaterials=new[]{material,_roadMaterial};
                }
            }
            if(!collider){ren.shadowCastingMode=ShadowCastingMode.Off;ren.receiveShadows=false;ren.lightProbeUsage=LightProbeUsage.Off;ren.reflectionProbeUsage=ReflectionProbeUsage.Off;}
            if(collider){var c=go.AddComponent<MeshCollider>();c.sharedMesh=m;_colliders.Add(c);}
        }
        public bool SetUpperCliffVisualReplaced(bool replaced)
        {
            if(_root==null)return false;
            var patch=_root.transform.Find("Schiefern cliff approach - geometry only");
            var relief=_root.transform.Find("ARE Cliff complementary passive relief");
            if(patch==null||relief==null)return false;
            var a=patch.GetComponent<MeshRenderer>();var b=relief.GetComponent<MeshRenderer>();
            if(a==null||b==null)return false;
            a.enabled=!replaced;b.enabled=!replaced;return true;
        }
        public bool TryGround(float x,float z,out float y)
        {
            y=float.NegativeInfinity;
            foreach(var c in _colliders)if(c!=null&&c.Raycast(new Ray(new Vector3(x,500,z),Vector3.down),out var h,1000f))y=Mathf.Max(y,h.point.y);
            return !float.IsNegativeInfinity(y);
        }
        public Vector3 ClearCameraEye(Vector3 focus,Vector3 eye)
        {
            // Presentation only: keep the lens above the actual cut rock and preserve the view of the hero.
            for(int i=0;i<12;i++)
            {
                if(TryGround(eye.x,eye.z,out float ground)&&eye.y<ground+.65f)eye.y=ground+.65f;
                Vector3 ray=eye-focus;float len=ray.magnitude;
                bool blocked=false;
                if(len>.2f)foreach(var c in _colliders)
                    if(c!=null&&c.Raycast(new Ray(focus,ray/len),out var hit,len-.18f)){blocked=true;break;}
                if(!blocked)return eye;
                eye.y+=1f;
            }
            return focus+Vector3.up*6.8f+new Vector3(.1f,0f,.1f);
        }
        public void Dispose()
        {
            if(_root!=null){_root.SetActive(false);UnityEngine.Object.Destroy(_root);}_root=null;
            _colliders.Clear();foreach(var m in _meshes)if(m!=null)UnityEngine.Object.Destroy(m);_meshes.Clear();if(_roadMaterial!=null)UnityEngine.Object.Destroy(_roadMaterial);_roadMaterial=null;
        }
    }
}
