using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using AreArpg.Core;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace AreArpg.UnityClient
{
    /// <summary>Source-pinned scenery in the isolated pilot. The host can transform its world
    /// coordinates into the existing city connector frame. No gameplay or collision authority.</summary>
    public sealed class OpenWorldPilotFjordGuestSurface : IDisposable
    {
        const string Resource="ARE/OpenWorldPilot/FjordGuest/";
        public const string BinarySha="f8de425a93d3d32c500897ad80f7005dd7177c5591d48eb340ef764ddbe9d633";
        public const string SettingsSha="22b6be73a23a93357b066c9d3779eb857a4a8421caacfc52cddeb2ff95c5d267";
        readonly List<Mesh> _meshes=new List<Mesh>();
        readonly List<Material> _materials=new List<Material>();
        readonly List<GameObject> _furnished=new List<GameObject>();
        readonly List<GameObject> _bag=new List<GameObject>();
        public GameObject Root{get;private set;}
        public long PlacedTriangles{get;private set;}
        OpenWorldPilotFjordGuestSurface(){}
        static void Need(bool b,string message){if(!b)throw new InvalidDataException(message);}
        static bool Fin(float f)=>!float.IsNaN(f)&&!float.IsInfinity(f);
        static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
        static Vector3 V(BinaryReader b)
        {
            var v=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
            Need(Fin(v.x)&&Fin(v.y)&&Fin(v.z),"fjord guest native vector");return v;
        }
        static string Name(BinaryReader b)
        {
            int n=b.ReadInt32();Need(n>0&&n<=2048,"fjord guest name length");var data=b.ReadBytes(n);
            Need(data.Length==n,"fjord guest name bytes");return System.Text.Encoding.UTF8.GetString(data);
        }
        static float Unit(string raw)
        {
            Need(float.TryParse(raw,NumberStyles.Float,CultureInfo.InvariantCulture,out float v)&&Fin(v)&&v>=0&&v<=1,"fjord guest material value");return v;
        }
        public static OpenWorldPilotFjordGuestSurface Create(Transform parent)
        {
            if(!OpenWorldPilotActivation.Active)
                throw new InvalidOperationException("fjord guest hut pilot identity");
            if(parent==null)throw new ArgumentNullException(nameof(parent));
            var s=new OpenWorldPilotFjordGuestSurface();
            try{s.Load(parent);return s;}catch{s.Dispose();throw;}
        }
        Material[] LoadMaterials(TextAsset settings,OpenWorldPilotFjordGuestMaterials source,int count)
        {
            var rows=settings.text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
            Need(rows.Length==count&&source!=null&&source.Albedo?.Length==count&&source.Normal?.Length==count,"fjord guest source references");
            var shader=Shader.Find("Universal Render Pipeline/Lit");Need(shader!=null,"fjord guest URP Lit");
            var result=new Material[count];
            for(int i=0;i<count;i++)
            {
                var fields=rows[i].Split('|');Need(fields.Length==5&&source.Albedo[i]!=null,"fjord guest source material row "+i);
                var m=new Material(shader){name="ARE Fjord guest source material "+i};_materials.Add(m);result[i]=m;
                m.SetTexture("_BaseMap",source.Albedo[i]);
                if(source.Normal[i]!=null){m.SetTexture("_BumpMap",source.Normal[i]);m.SetFloat("_BumpScale",.6f);m.EnableKeyword("_NORMALMAP");}
                var tint=new Color(Unit(fields[0]),Unit(fields[1]),Unit(fields[2]),1f);m.SetFloat("_Smoothness",Unit(fields[3]));
                Need(fields[4]=="0"||fields[4]=="1","fjord guest glass material");
                if(fields[4]=="1")
                {
                    tint.a=.7f;m.SetFloat("_Surface",1f);m.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);m.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_ZWrite",0f);m.SetOverrideTag("RenderType","Transparent");m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");m.renderQueue=(int)RenderQueue.Transparent;
                }
                m.SetColor("_BaseColor",tint);
            }
            return result;
        }
        void Load(Transform parent)
        {
            var data=Resources.Load<TextAsset>(Resource+"FjordGuestNative");
            var settings=Resources.Load<TextAsset>(Resource+"MaterialSettings");
            var source=Resources.Load<OpenWorldPilotFjordGuestMaterials>(Resource+"FjordGuestMaterials");
            Need(data!=null&&settings!=null&&Hash(data.bytes)==BinarySha&&Hash(settings.bytes)==SettingsSha,"fjord guest source identity");
            Root=new GameObject("ARE Fjord guest-right source");Root.transform.SetParent(parent,false);
            using(var b=new BinaryReader(new MemoryStream(data.bytes)))
            {
                Need(System.Text.Encoding.ASCII.GetString(b.ReadBytes(4))=="OWFG"&&b.ReadInt32()==2,"fjord guest native format");
                int nm=b.ReadInt32(),n=b.ReadInt32(),ni=b.ReadInt32();Need(nm==7&&n==5&&ni==5,"fjord guest native dimensions");
                var mats=LoadMaterials(settings,source,nm);var meshes=new Mesh[n];var groups=new Material[n][];
                long unique=0;
                for(int i=0;i<n;i++)
                {
                    var name=Name(b);int ng=b.ReadInt32();Need(ng>0&&ng<=nm,"fjord guest native groups");
                    var pos=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var ix=new List<int[]>();groups[i]=new Material[ng];
                    for(int j=0;j<ng;j++)
                    {
                        int mi=b.ReadInt32(),count=b.ReadInt32();Need(mi>=0&&mi<nm&&count>0&&count%3==0&&count<=1200000,"fjord guest native material group");
                        groups[i][j]=mats[mi];var indices=new int[count];int start=pos.Count;
                        for(int k=0;k<count;k++)
                        {
                            pos.Add(V(b));normals.Add(V(b));float u=b.ReadSingle(),v=b.ReadSingle();Need(Fin(u)&&Fin(v),"fjord guest UV");
                            uv.Add(new Vector2(u,v));indices[k]=start+k;
                        }
                        for(int k=start;k<start+count;k+=3)
                        {
                            if(normals[k].sqrMagnitude>.64f&&normals[k+1].sqrMagnitude>.64f&&normals[k+2].sqrMagnitude>.64f)continue;
                            var cross=Vector3.Cross(pos[k+1]-pos[k],pos[k+2]-pos[k]);Need(cross.sqrMagnitude>1e-16f,"fjord guest source normal");
                            for(int l=k;l<k+3;l++)if(normals[l].sqrMagnitude<=.64f)normals[l]=cross.normalized;
                        }
                        ix.Add(indices);unique+=count/3;
                    }
                    var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};_meshes.Add(mesh);meshes[i]=mesh;
                    mesh.SetVertices(pos);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.subMeshCount=ng;
                    for(int j=0;j<ng;j++)mesh.SetTriangles(ix[j],j,false);
                    mesh.RecalculateBounds();mesh.RecalculateTangents();
                }
                Need(unique==15736,"fjord guest unique triangle count");
                var roles=new int[4];
                for(int i=0;i<ni;i++)
                {
                    string name=Name(b);int mi=b.ReadInt32(),role=b.ReadInt32();Need(mi>=0&&mi<n&&role>=1&&role<=3,"fjord guest visual instance");roles[role]++;
                    Vector3 p=V(b);var q=new Quaternion(b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle());Vector3 s=V(b);
                    Need(Fin(q.x)&&Fin(q.y)&&Fin(q.z)&&Fin(q.w)&&Mathf.Abs(Quaternion.Dot(q,q)-1)<.01f&&s.x>0&&s.y>0&&s.z>0,"fjord guest placement");
                    var mesh=meshes[mi];for(int j=0;j<mesh.subMeshCount;j++)PlacedTriangles+=(long)mesh.GetIndexCount(j)/3;
                    var go=new GameObject(name);go.transform.SetParent(Root.transform,false);
                    go.transform.localPosition=p;go.transform.localRotation=q;go.transform.localScale=s;
                    go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterials=groups[mi];
                    if(role==2){_furnished.Add(go);go.SetActive(false);}else if(role==3){_bag.Add(go);go.SetActive(false);}
                }
                Need(b.BaseStream.Position==b.BaseStream.Length&&roles.SequenceEqual(new[]{0,2,2,1})&&PlacedTriangles==15736,"fjord guest instance readback");
            }
            Lamp("Fjord assembly warm practical",new Vector3(357f,20.0f,552.5f),7f,2.4f);
            Lamp("Fjord lodging warm practical",new Vector3(344f,19.5f,544f),5f,1.8f);
        }
        void Lamp(string name,Vector3 position,float range,float intensity)
        {
            var lamp=new GameObject(name);lamp.transform.SetParent(Root.transform,false);lamp.transform.localPosition=position;
            var light=lamp.AddComponent<Light>();light.type=LightType.Point;light.color=new Color(1f,.57f,.30f);
            light.range=range;light.intensity=intensity;light.shadows=LightShadows.None;
        }
        public void SetStage(PilotFjordGuestStage stage)
        {
            bool housed=stage>=PilotFjordGuestStage.Furnished;
            foreach(var p in _furnished)if(p!=null&&p.activeSelf!=housed)p.SetActive(housed);
            bool bag=stage>=PilotFjordGuestStage.Requested&&stage<PilotFjordGuestStage.Furnished;
            foreach(var p in _bag)if(p!=null&&p.activeSelf!=bag)p.SetActive(bag);
        }
        public void Dispose()
        {
            if(Root!=null){Root.SetActive(false);Object.Destroy(Root);}Root=null;PlacedTriangles=0;
            foreach(var m in _meshes)if(m!=null)Object.Destroy(m);_meshes.Clear();
            foreach(var m in _materials)if(m!=null)Object.Destroy(m);_materials.Clear();
        }
    }
}
