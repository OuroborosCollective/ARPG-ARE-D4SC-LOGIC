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
    /// <summary>Source-pinned exterior adapter for the isolated pilot. It owns visual meshes and
    /// ground-contact queries only. It never grants access, travels, saves, or changes quest state.</summary>
    public sealed class OpenWorldPilotHiddenFjordSurface : IDisposable
    {
        const string Resource="ARE/OpenWorldPilot/HiddenFjord/";
        public const string BinarySha="b24165bde850ebaec06e0a2dec253b954b44ce080ddae69fac882a5f0380d643";
        public const string SettingsSha="1d9b7cfbcc4eb0a41dc59e61c5f5cb96d37acb1df1a95863867187c07f1167b6";
        readonly List<Mesh> _meshes=new List<Mesh>();
        readonly List<Material> _materials=new List<Material>();
        readonly List<MeshCollider> _ground=new List<MeshCollider>();
        readonly List<Bounds> _cameraBlocks=new List<Bounds>();
        public GameObject Root{get;private set;}
        public int GroundColliderCount=>_ground.Count;
        public int InstanceCount{get;private set;}
        public long PlacedTriangles{get;private set;}
        public Bounds[] CameraOccluders{get;private set;}=Array.Empty<Bounds>();
        OpenWorldPilotHiddenFjordSurface(){}
        static void Need(bool condition,string message){if(!condition)throw new InvalidDataException(message);}
        static bool Fin(float f)=>!float.IsNaN(f)&&!float.IsInfinity(f);
        static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
        static Vector3 V(BinaryReader b)
        {
            var v=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
            Need(Fin(v.x)&&Fin(v.y)&&Fin(v.z),"hidden fjord finite vector");return v;
        }
        static string Name(BinaryReader b)
        {
            int n=b.ReadInt32();Need(n>0&&n<=2048,"hidden fjord name length");
            byte[] data=b.ReadBytes(n);Need(data.Length==n,"hidden fjord name bytes");
            return System.Text.Encoding.UTF8.GetString(data);
        }
        static float Unit(string raw)
        {
            Need(float.TryParse(raw,NumberStyles.Float,CultureInfo.InvariantCulture,out float v)&&Fin(v)&&v>=0&&v<=1,"hidden fjord material value");
            return v;
        }
        public static OpenWorldPilotHiddenFjordSurface Create(Transform parent)
        {
            if(!OpenWorldPilotActivation.Active)
                throw new InvalidOperationException("hidden fjord pilot identity");
            if(parent==null)throw new ArgumentNullException(nameof(parent));
            var s=new OpenWorldPilotHiddenFjordSurface();
            try{s.Load(parent);return s;}catch{s.Dispose();throw;}
        }
        Material[] LoadMaterials(TextAsset settings,int count)
        {
            var rows=settings.text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
            Need(rows.Length==count,"hidden fjord material rows");
            var shader=Shader.Find("Universal Render Pipeline/Lit");Need(shader!=null,"hidden fjord URP Lit");
            var result=new Material[count];
            var cemetery=Resources.Load<OpenWorldPilotFjordCemeteryMaterials>(Resource+"CemeteryGroundMaterials");
            Need(cemetery!=null&&cemetery.Ash!=null&&cemetery.Slate!=null,"real Pallisade cemetery material references");
            for(int i=0;i<count;i++)
            {
                var fields=rows[i].Split('|');Need(fields.Length==8,"hidden fjord material row");
                // Source slots 0, 1 and 9 use the same world-aligned 16m UV coordinates:
                // the ground, narrow station approach and four non-collider house foundations.
                // Share one ash material so the visible continuation has no pale seams.
                if(i==1||i==9)
                {
                    Need(result[0]!=null,"shared Totenhain ash exists");result[i]=result[0];continue;
                }
                // Slot 8 is the original coastal embankment. The Pallisade Totenhain materials
                // are cloned for the pilot; four repeats give a 4m tile without new meshes.
                if(i==0||i==8)
                {
                    var original=i==0?cemetery.Ash:cemetery.Slate;
                    Need(original.shader==shader&&original.GetTexture("_BaseMap")!=null&&original.GetTexture("_BumpMap")!=null,"cemetery URP texture identity");
                    var ground=new Material(original){name=i==0?"ARE Fjord Totenhain ash":"ARE Fjord Totenhain moss slate"};
                    foreach(var property in new[]{"_BaseMap","_BumpMap","_MetallicGlossMap","_OcclusionMap"})
                        if(ground.HasProperty(property)&&ground.GetTexture(property)!=null)ground.SetTextureScale(property,new Vector2(4,4));
                    ground.EnableKeyword("_NORMALMAP");
                    _materials.Add(ground);result[i]=ground;continue;
                }
                var m=new Material(shader){name="ARE Hidden Fjord source material "+i};_materials.Add(m);result[i]=m;
                var tint=new Color(Unit(fields[2]),Unit(fields[3]),Unit(fields[4]),1);
                m.SetColor("_BaseColor",tint);m.SetFloat("_Smoothness",Unit(fields[5]));m.SetFloat("_Metallic",Unit(fields[6]));
                if(!string.IsNullOrEmpty(fields[0]))
                {
                    var tex=Resources.Load<Texture2D>(Resource+fields[0]);Need(tex!=null,"hidden fjord albedo "+i);m.SetTexture("_BaseMap",tex);
                }
                else Need(i==7,"only sea may omit source albedo");
                if(!string.IsNullOrEmpty(fields[1]))
                {
                    var n=Resources.Load<Texture2D>(Resource+fields[1]);Need(n!=null,"hidden fjord normal "+i);
                    m.SetTexture("_BumpMap",n);m.SetFloat("_BumpScale",.65f);m.EnableKeyword("_NORMALMAP");
                }
                float emission=Unit(fields[7]);if(emission>0){m.SetColor("_EmissionColor",tint*emission);m.EnableKeyword("_EMISSION");}
            }
            return result;
        }
        void Load(Transform parent)
        {
            var data=Resources.Load<TextAsset>(Resource+"HiddenFjordExteriorNative");
            var settings=Resources.Load<TextAsset>(Resource+"MaterialSettings");
            Need(data!=null&&settings!=null&&Hash(data.bytes)==BinarySha&&Hash(settings.bytes)==SettingsSha,"hidden fjord source identity");
            Root=new GameObject("ARE Hidden Fjord technical exterior");Root.transform.SetParent(parent,true);
            Root.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            using(var b=new BinaryReader(new MemoryStream(data.bytes)))
            {
                Need(System.Text.Encoding.ASCII.GetString(b.ReadBytes(4))=="OWHF"&&b.ReadInt32()==1,"hidden fjord native format");
                int nm=b.ReadInt32(),n=b.ReadInt32(),ni=b.ReadInt32();
                Need(nm==10&&n==16&&ni==47,"hidden fjord native dimensions");
                var mats=LoadMaterials(settings,nm);var meshes=new Mesh[n];var groups=new Material[n][];
                long unique=0;
                for(int i=0;i<n;i++)
                {
                    string name=Name(b);int ng=b.ReadInt32();Need(ng>0&&ng<=nm,"hidden fjord mesh material groups");
                    var pos=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var ix=new List<int[]>();groups[i]=new Material[ng];
                    for(int j=0;j<ng;j++)
                    {
                        int mi=b.ReadInt32(),count=b.ReadInt32();Need(mi>=0&&mi<nm&&count>0&&count%3==0&&count<=1200000,"hidden fjord mesh group");
                        groups[i][j]=mats[mi];var indices=new int[count];int start=pos.Count;
                        for(int k=0;k<count;k++)
                        {
                            pos.Add(V(b));normals.Add(V(b));float u=b.ReadSingle(),v=b.ReadSingle();Need(Fin(u)&&Fin(v),"hidden fjord UV");
                            uv.Add(new Vector2(u,v));indices[k]=start+k;
                        }
                        for(int k=start;k<start+count;k+=3)
                        {
                            if(normals[k].sqrMagnitude>.64f&&normals[k+1].sqrMagnitude>.64f&&normals[k+2].sqrMagnitude>.64f)continue;
                            Vector3 cross=Vector3.Cross(pos[k+1]-pos[k],pos[k+2]-pos[k]);Need(cross.sqrMagnitude>1e-16f,"hidden fjord source triangle normal");
                            for(int l=k;l<k+3;l++)if(normals[l].sqrMagnitude<=.64f)normals[l]=cross.normalized;
                        }
                        ix.Add(indices);unique+=count/3;
                    }
                    var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};_meshes.Add(mesh);meshes[i]=mesh;
                    mesh.SetVertices(pos);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.subMeshCount=ng;
                    for(int j=0;j<ng;j++)mesh.SetTriangles(ix[j],j,false);
                    mesh.RecalculateBounds();mesh.RecalculateTangents();
                }
                Need(unique==39080,"hidden fjord unique triangle count");
                var roles=new int[6];
                for(int i=0;i<ni;i++)
                {
                    string name=Name(b);int mi=b.ReadInt32(),role=b.ReadInt32();
                    Need(mi>=0&&mi<n&&role>=1&&role<=5,"hidden fjord visual instance");roles[role]++;
                    Vector3 p=V(b);var q=new Quaternion(b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle());Vector3 s=V(b);
                    Need(Fin(q.x)&&Fin(q.y)&&Fin(q.z)&&Fin(q.w)&&Mathf.Abs(Quaternion.Dot(q,q)-1)<.01f&&s.x>0&&s.y>0&&s.z>0,"hidden fjord transform");
                    var mesh=meshes[mi];for(int j=0;j<mesh.subMeshCount;j++)PlacedTriangles+=(long)mesh.GetIndexCount(j)/3;
                    var go=new GameObject(name);go.transform.SetParent(Root.transform,false);
                    go.transform.localPosition=p;go.transform.localRotation=q;go.transform.localScale=s;
                    go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterials=groups[mi];InstanceCount++;
                    if(role==1)
                    {
                        go.layer=29;var c=go.AddComponent<MeshCollider>();c.sharedMesh=mesh;_ground.Add(c);
                    }
                    else if(role==2)
                    {
                        r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;
                    }
                    else if(role==4&&r.bounds.size.y>=1.2f)
                    {
                        var bounds=r.bounds;bounds.Expand(.18f);_cameraBlocks.Add(bounds);
                    }
                }
                Need(b.BaseStream.Position==b.BaseStream.Length&&roles.SequenceEqual(new[]{0,2,1,1,39,4})&&PlacedTriangles==124936&&_ground.Count==2,"hidden fjord instance readback");
            }
            CameraOccluders=_cameraBlocks.ToArray();
            // Two bounded, non-shadowing warm practicals on the courtyard side of the real huts.
            // No gameplay disposition or quest state. Keep the existing night silhouette.
            WarmPractical("Hidden Fjord courtyard south glow",new Vector3(351f,20.0f,541f));
            WarmPractical("Hidden Fjord courtyard north glow",new Vector3(365f,20.0f,555f));
        }
        private void WarmPractical(string name,Vector3 position)
        {
            var host=new GameObject(name);host.transform.SetParent(Root.transform,false);host.transform.position=position;
            var light=host.AddComponent<Light>();light.type=LightType.Point;light.color=new Color(1f,.57f,.30f);
            light.range=9f;light.intensity=2.8f;light.shadows=LightShadows.None;
        }
        public bool TryGround(float x,float z,out float y)
        {
            y=float.NegativeInfinity;
            foreach(var c in _ground)
                if(c!=null&&c.Raycast(new Ray(new Vector3(x,600,z),Vector3.down),out var h,1200))y=Mathf.Max(y,h.point.y);
            return !float.IsNegativeInfinity(y);
        }
        public void Dispose()
        {
            if(Root!=null){Root.SetActive(false);Object.Destroy(Root);}Root=null;
            _ground.Clear();_cameraBlocks.Clear();CameraOccluders=Array.Empty<Bounds>();InstanceCount=0;PlacedTriangles=0;
            foreach(var m in _meshes)if(m!=null)Object.Destroy(m);_meshes.Clear();
            foreach(var m in _materials)if(m!=null)Object.Destroy(m);_materials.Clear();
        }
    }
}
