using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace AreArpg.UnityClient
{
    /// <summary>Source-pinned scenery in the isolated pilot. The host can transform its world
    /// coordinates into the existing city connector frame. No gameplay or collision authority.</summary>
    public sealed class OpenWorldPilotAlchemistHutSurface : IDisposable
    {
        const string Resource="ARE/OpenWorldPilot/AlchemistGateHut/";
        public const string BinarySha="17f328022b5745b5fd230dc7e38a44997cc8773126f412caae029ec37370f272";
        public const string SettingsSha="58d3bffac41ad8cd7cb57ed6a02d0a554ab7a551edf2d8e561818eeb17a0067e";
        readonly List<Mesh> _meshes=new List<Mesh>();
        readonly List<Material> _materials=new List<Material>();
        public GameObject Root{get;private set;}
        public long PlacedTriangles{get;private set;}
        OpenWorldPilotAlchemistHutSurface(){}
        static void Need(bool b,string message){if(!b)throw new InvalidDataException(message);}
        static bool Fin(float f)=>!float.IsNaN(f)&&!float.IsInfinity(f);
        static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
        static Vector3 V(BinaryReader b)
        {
            var v=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
            Need(Fin(v.x)&&Fin(v.y)&&Fin(v.z),"alchemist native vector");return v;
        }
        static string Name(BinaryReader b)
        {
            int n=b.ReadInt32();Need(n>0&&n<=2048,"alchemist name length");var data=b.ReadBytes(n);
            Need(data.Length==n,"alchemist name bytes");return System.Text.Encoding.UTF8.GetString(data);
        }
        static float Unit(string raw)
        {
            Need(float.TryParse(raw,NumberStyles.Float,CultureInfo.InvariantCulture,out float v)&&Fin(v)&&v>=0&&v<=1,"alchemist material value");return v;
        }
        public static OpenWorldPilotAlchemistHutSurface Create(Transform parent)
        {
            if(!OpenWorldPilotActivation.Active)
                throw new InvalidOperationException("alchemist hut pilot identity");
            if(parent==null)throw new ArgumentNullException(nameof(parent));
            var s=new OpenWorldPilotAlchemistHutSurface();
            try{s.Load(parent);return s;}catch{s.Dispose();throw;}
        }
        Material[] LoadMaterials(TextAsset settings,OpenWorldPilotAlchemistHutMaterials source,int count)
        {
            var rows=settings.text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
            Need(rows.Length==count&&source!=null&&source.Albedo?.Length==count&&source.Normal?.Length==count,"alchemist source references");
            var shader=Shader.Find("Universal Render Pipeline/Lit");Need(shader!=null,"alchemist URP Lit");
            var result=new Material[count];
            for(int i=0;i<count;i++)
            {
                var fields=rows[i].Split('|');Need(fields.Length==5&&source.Albedo[i]!=null&&source.Normal[i]!=null,"alchemist source material row "+i);
                var m=new Material(shader){name="ARE Alchemist source material "+i};_materials.Add(m);result[i]=m;
                m.SetTexture("_BaseMap",source.Albedo[i]);m.SetTexture("_BumpMap",source.Normal[i]);m.SetFloat("_BumpScale",.6f);m.EnableKeyword("_NORMALMAP");
                var tint=new Color(Unit(fields[0]),Unit(fields[1]),Unit(fields[2]),1f);m.SetFloat("_Smoothness",Unit(fields[3]));
                Need(fields[4]=="0"||fields[4]=="1","alchemist glass material");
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
            var data=Resources.Load<TextAsset>(Resource+"AlchemistGateHutNative");
            var settings=Resources.Load<TextAsset>(Resource+"MaterialSettings");
            var source=Resources.Load<OpenWorldPilotAlchemistHutMaterials>(Resource+"AlchemistHutMaterials");
            Need(data!=null&&settings!=null&&Hash(data.bytes)==BinarySha&&Hash(settings.bytes)==SettingsSha,"alchemist source identity");
            Root=new GameObject("ARE original gate alchemist hut");Root.transform.SetParent(parent,false);
            using(var b=new BinaryReader(new MemoryStream(data.bytes)))
            {
                Need(System.Text.Encoding.ASCII.GetString(b.ReadBytes(4))=="OWAH"&&b.ReadInt32()==1,"alchemist native format");
                int nm=b.ReadInt32(),n=b.ReadInt32(),ni=b.ReadInt32();Need(nm==7&&n==10&&ni==10,"alchemist native dimensions");
                var mats=LoadMaterials(settings,source,nm);var meshes=new Mesh[n];var groups=new Material[n][];
                long unique=0;
                for(int i=0;i<n;i++)
                {
                    var name=Name(b);int ng=b.ReadInt32();Need(ng>0&&ng<=nm,"alchemist native groups");
                    var pos=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var ix=new List<int[]>();groups[i]=new Material[ng];
                    for(int j=0;j<ng;j++)
                    {
                        int mi=b.ReadInt32(),count=b.ReadInt32();Need(mi>=0&&mi<nm&&count>0&&count%3==0&&count<=1200000,"alchemist native material group");
                        groups[i][j]=mats[mi];var indices=new int[count];int start=pos.Count;
                        for(int k=0;k<count;k++)
                        {
                            pos.Add(V(b));normals.Add(V(b));float u=b.ReadSingle(),v=b.ReadSingle();Need(Fin(u)&&Fin(v),"alchemist UV");
                            uv.Add(new Vector2(u,v));indices[k]=start+k;
                        }
                        for(int k=start;k<start+count;k+=3)
                        {
                            if(normals[k].sqrMagnitude>.64f&&normals[k+1].sqrMagnitude>.64f&&normals[k+2].sqrMagnitude>.64f)continue;
                            var cross=Vector3.Cross(pos[k+1]-pos[k],pos[k+2]-pos[k]);Need(cross.sqrMagnitude>1e-16f,"alchemist source normal");
                            for(int l=k;l<k+3;l++)if(normals[l].sqrMagnitude<=.64f)normals[l]=cross.normalized;
                        }
                        ix.Add(indices);unique+=count/3;
                    }
                    var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};_meshes.Add(mesh);meshes[i]=mesh;
                    mesh.SetVertices(pos);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.subMeshCount=ng;
                    for(int j=0;j<ng;j++)mesh.SetTriangles(ix[j],j,false);
                    mesh.RecalculateBounds();mesh.RecalculateTangents();
                }
                Need(unique==10619,"alchemist unique triangle count");
                var roles=new int[4];
                for(int i=0;i<ni;i++)
                {
                    string name=Name(b);int mi=b.ReadInt32(),role=b.ReadInt32();Need(mi>=0&&mi<n&&role>=1&&role<=3,"alchemist visual instance");roles[role]++;
                    Vector3 p=V(b);var q=new Quaternion(b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle());Vector3 s=V(b);
                    Need(Fin(q.x)&&Fin(q.y)&&Fin(q.z)&&Fin(q.w)&&Mathf.Abs(Quaternion.Dot(q,q)-1)<.01f&&s.x>0&&s.y>0&&s.z>0,"alchemist placement");
                    var mesh=meshes[mi];for(int j=0;j<mesh.subMeshCount;j++)PlacedTriangles+=(long)mesh.GetIndexCount(j)/3;
                    var go=new GameObject(name);go.transform.SetParent(Root.transform,false);
                    go.transform.localPosition=p;go.transform.localRotation=q;go.transform.localScale=s;
                    go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterials=groups[mi];
                }
                Need(b.BaseStream.Position==b.BaseStream.Length&&roles.SequenceEqual(new[]{0,1,1,8})&&PlacedTriangles==10619,"alchemist instance readback");
            }
            var lamp=new GameObject("Alchemist gate hut warm practical");lamp.transform.SetParent(Root.transform,false);
            lamp.transform.localPosition=new Vector3(475f,11.3f,1122f);var light=lamp.AddComponent<Light>();
            light.type=LightType.Point;light.color=new Color(1f,.57f,.30f);light.range=8f;light.intensity=2.8f;light.shadows=LightShadows.None;
        }
        public void Dispose()
        {
            if(Root!=null){Root.SetActive(false);Object.Destroy(Root);}Root=null;PlacedTriangles=0;
            foreach(var m in _meshes)if(m!=null)Object.Destroy(m);_meshes.Clear();
            foreach(var m in _materials)if(m!=null)Object.Destroy(m);_materials.Clear();
        }
    }
}
