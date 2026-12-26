using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace AreArpg.UnityClient
{
    /// <summary>Separate source-bound technical interior projection; never an encounter, door or quest authority.
    /// The future canonical encounter owner supplies the two-side-boss eligibility to ProjectGate.</summary>
    public sealed class OpenWorldPilotRedCryptInteriorSurface : IDisposable
    {
        const string Resource="ARE/OpenWorldPilot/RedCryptInterior/";
        const string TextureResource="ARE/OpenWorldPilot/BlackCityRedCrypt/";
        public const string BinarySha="4281d9dc1f8ddc427141f39e808afee14caa20bb6ca83754d228f9aada229119";
        const string SettingsSha="191bef9ffbfb5c44b259482d030cdf990ab5e2a83dc0b1340ff5ed031597bec6";
        readonly List<Mesh> _meshes=new List<Mesh>();
        readonly List<Material> _materials=new List<Material>();
        readonly Transform[] _gate=new Transform[2];
        public GameObject Root{get;private set;}
        public MeshCollider GroundCollider{get;private set;}
        public MeshCollider StairCollider{get;private set;}
        public MeshCollider ShellCollider{get;private set;}
        public IReadOnlyList<Transform> GateLeaves=>_gate;
        public bool PresentedGateOpen{get;private set;}
        public int TriangleCount{get;private set;}
        static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
        static void Need(bool b,string text){if(!b)throw new InvalidDataException(text);}
        static bool Fin(float f)=>!float.IsNaN(f)&&!float.IsInfinity(f);
        static Vector3 V(BinaryReader b){var v=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());Need(Fin(v.x)&&Fin(v.y)&&Fin(v.z),"interior vector");return v;}
        static string ReadName(BinaryReader b){int n=b.ReadInt32();Need(n>0&&n<=512,"interior name length");var v=b.ReadBytes(n);Need(v.Length==n,"interior name bytes");return System.Text.Encoding.UTF8.GetString(v);}
        OpenWorldPilotRedCryptInteriorSurface(){}
        public static OpenWorldPilotRedCryptInteriorSurface Create(Transform parent)
        {
            if(!OpenWorldPilotActivation.Active)throw new InvalidOperationException("red crypt pilot identity");
            var s=new OpenWorldPilotRedCryptInteriorSurface();
            try{s.Load(parent);return s;}catch{s.Dispose();throw;}
        }
        Material[] Materials(TextAsset settings)
        {
            var ns=settings.text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);Need(ns.Length==22,"interior materials settings count");
            var shader=Shader.Find("Universal Render Pipeline/Lit");Need(shader!=null,"URP lit");
            var outM=new Material[22];
            for(int i=16;i<=21;i++)
            {
                var albedo=Resources.Load<Texture2D>(TextureResource+$"BC_material_{i:D2}");
                var row=ns[i].Split('|');Need(row.Length==4,"interior material row");
                var normal=string.IsNullOrEmpty(row[0])?null:Resources.Load<Texture2D>(TextureResource+row[0]);
                Need(albedo!=null&&(string.IsNullOrEmpty(row[0])||normal!=null),"source-bound interior texture "+i);
                var m=new Material(shader){name="ARE Red Crypt source material "+i};_materials.Add(m);
                m.SetTexture("_BaseMap",albedo);m.SetColor("_BaseColor",Color.white);
                if(normal!=null){m.SetTexture("_BumpMap",normal);m.SetFloat("_BumpScale",1f);m.EnableKeyword("_NORMALMAP");}
                float em=float.Parse(row[1],CultureInfo.InvariantCulture);Need(Fin(em)&&em>=0&&em<=1,"interior emission");
                if(em>0){m.SetTexture("_EmissionMap",albedo);m.SetColor("_EmissionColor",Color.white*em);m.EnableKeyword("_EMISSION");}
                if(row[2]=="1")m.SetFloat("_Cull",0f);
                m.SetFloat("_Smoothness",1-float.Parse(row[3],CultureInfo.InvariantCulture));m.SetFloat("_Metallic",0);
                outM[i]=m;
            }
            return outM;
        }
        void Load(Transform parent)
        {
            var bytes=Resources.Load<TextAsset>(Resource+"BlackCityRedCryptInteriorNative");
            var settings=Resources.Load<TextAsset>(TextureResource+"MaterialSettings");
            Need(bytes!=null&&settings!=null&&Hash(bytes.bytes)==BinarySha&&Hash(settings.bytes)==SettingsSha,"interior asset readback");
            Root=new GameObject("ARE Red Crypt separate interior");Root.transform.SetParent(parent,false);
            var mats=Materials(settings);
            using(var b=new BinaryReader(new MemoryStream(bytes.bytes)))
            {
                Need(System.Text.Encoding.ASCII.GetString(b.ReadBytes(4))=="OWRI"&&b.ReadInt32()==1&&b.ReadInt32()==5,"interior native format");
                for(int g=1;g<=5;g++)
                {
                    var name=ReadName(b);int role=b.ReadInt32();var origin=V(b);int ng=b.ReadInt32();Need(role==g&&ng>0&&ng<=6,"interior group");
                    var vs=new List<Vector3>();var ns=new List<Vector3>();var uv=new List<Vector2>();var ix=new List<int[]>();var material=new Material[ng];
                    int triangles=0;
                    for(int j=0;j<ng;j++)
                    {
                        int mi=b.ReadInt32(),n=b.ReadInt32();Need(mi>=16&&mi<=21&&n>0&&n%3==0&&n<100000,"interior per-material data");
                        material[j]=mats[mi];var indices=new int[n];int o=vs.Count;
                        for(int k=0;k<n;k++)
                        {
                            var v=V(b);var normal=V(b);float u=b.ReadSingle(),w=b.ReadSingle();
                            Need(Mathf.Abs(normal.sqrMagnitude-1)<.025f&&Fin(u)&&Fin(w),"interior normal & UV");
                            vs.Add(v);ns.Add(normal);uv.Add(new Vector2(u,w));indices[k]=o+k;
                        }
                        ix.Add(indices);triangles+=n/3;
                    }
                    int expected=role==1?22020:role==2?213:role==3?1008:12;Need(triangles==expected,"interior geometry count");
                    TriangleCount+=triangles;
                    var mesh=new Mesh{name=name,indexFormat=vs.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};_meshes.Add(mesh);mesh.SetVertices(vs);mesh.SetNormals(ns);mesh.SetUVs(0,uv);mesh.subMeshCount=ng;
                    for(int j=0;j<ng;j++)mesh.SetTriangles(ix[j],j,false);
                    mesh.RecalculateBounds();mesh.RecalculateTangents();
                    var go=new GameObject(name);go.transform.SetParent(Root.transform,false);go.transform.localPosition=origin;
                    go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterials=material;
                    // Each solid wood leaf has the exact box from its source mesh, independent pivot.
                    if(role>=4)
                    {
                        var coll=go.AddComponent<BoxCollider>();coll.center=mesh.bounds.center;coll.size=mesh.bounds.size;_gate[role-4]=go.transform;
                    }
                    else
                    {
                        var coll=go.AddComponent<MeshCollider>();coll.sharedMesh=mesh;
                        if(role==1)ShellCollider=coll;else if(role==2)GroundCollider=coll;else StairCollider=coll;
                    }
                }
                Need(b.BaseStream.Position==b.BaseStream.Length&&TriangleCount==23265&&ShellCollider!=null&&GroundCollider!=null&&StairCollider!=null&&_gate[0]!=null&&_gate[1]!=null,"interior readback");
            }
            ProjectGate(false);Physics.SyncTransforms();
        }
        /// <summary>Synchronize only from the actual technical encounter's canonical side-boss states.
        /// This projection neither awards a kill nor authorizes movement.</summary>
        public void SyncFromCore(AreArpg.Core.ArenaSimulation game)
        {
            if(game==null||!game.InPilotRedCryptTechnical)throw new InvalidOperationException("red crypt encounter owner missing");
            if(PresentedGateOpen!=game.PilotRedCryptGateEligible)ProjectGate(game.PilotRedCryptGateEligible);
        }
#if UNITY_EDITOR
        // Explicit geometry-only QA; never accessible as a gameplay authority outside the editor.
        public void ProbeGeometryGate(bool open)=>ProjectGate(open);
#endif
        private void ProjectGate(bool sideBossPairDefeated)
        {
            if(_gate[0]==null||_gate[1]==null)throw new InvalidOperationException("interior gate not loaded");
            _gate[0].localRotation=Quaternion.Euler(0,sideBossPairDefeated?90f:0f,0);
            _gate[1].localRotation=Quaternion.Euler(0,sideBossPairDefeated?-90f:0f,0);
            PresentedGateOpen=sideBossPairDefeated;Physics.SyncTransforms();
        }
        public void Dispose()
        {
            if(Root!=null){Root.SetActive(false);Object.Destroy(Root);}Root=null;
            foreach(var m in _meshes)if(m!=null)Object.Destroy(m);_meshes.Clear();
            foreach(var m in _materials)if(m!=null)Object.Destroy(m);_materials.Clear();
            ShellCollider=null;GroundCollider=null;StairCollider=null;_gate[0]=null;_gate[1]=null;
        }
    }
}
