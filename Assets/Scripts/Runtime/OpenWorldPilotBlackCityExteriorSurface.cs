using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace AreArpg.UnityClient
{
    /// <summary>Isolated upper cliff + city scenery bound to tested native geometry. Ground queries are presentation only;
    /// no city admission, monster, quest, or gameplay authority. Never loaded by the original build.</summary>
    public sealed class OpenWorldPilotBlackCityExteriorSurface : IDisposable
    {
        const string Resource="ARE/OpenWorldPilot/BlackCityRedCrypt/";
        public const string BinarySha="7596265e5b889e988ffdc32066be78670c1361d190189a34ad29862baf5a03a6";
        const string SettingsSha="191bef9ffbfb5c44b259482d030cdf990ab5e2a83dc0b1340ff5ed031597bec6";
        readonly List<Mesh> _meshes=new List<Mesh>();
        readonly List<Material> _materials=new List<Material>();
        readonly List<MeshCollider> _ground=new List<MeshCollider>();
        readonly List<MeshRenderer> _batchSources=new List<MeshRenderer>();
        readonly List<Bounds> _cameraBlocks=new List<Bounds>();
        readonly List<(Renderer Renderer,ShadowCastingMode Original)> _cityShadowSources=new List<(Renderer,ShadowCastingMode)>();
        Vector3 _shadowFocus=new Vector3(float.PositiveInfinity,0,0);
        static long LodTriangles(LOD lod)
        {
            long sum=0;foreach(var r in lod.renderers)if(r!=null&&r.GetComponent<MeshFilter>()?.sharedMesh is Mesh m)
                for(int i=0;i<m.subMeshCount;i++)sum+=(long)m.GetIndexCount(i)/3;
            return sum;
        }
        void RegisterCityShadow(Renderer renderer)
        {
            var mode=renderer.shadowCastingMode;
            if(mode==ShadowCastingMode.On||mode==ShadowCastingMode.TwoSided)_cityShadowSources.Add((renderer,mode));
        }
        void UpdateCityShadowBudget(Vector3 focus)
        {
            if((_shadowFocus-focus).sqrMagnitude<9f)return;_shadowFocus=focus;
            // Keep the shadows of buildings near the player. Far background shadows do not improve the playable view.
            // Source materials and meshes remain unchanged; this is only instance presentation state.
            foreach(var item in _cityShadowSources)
            {
                if(item.Renderer==null)continue;float dist=item.Renderer.bounds.SqrDistance(focus);
                if(dist>35f*35f)item.Renderer.shadowCastingMode=ShadowCastingMode.Off;
                else if(dist<30f*30f)item.Renderer.shadowCastingMode=item.Original;
            }
        }
        public Bounds[] CameraOccluders{get;private set;}=Array.Empty<Bounds>();
        public GameObject Root{get;private set;}
        public int GroundColliderCount=>_ground.Count;
        public int BatchCount{get;private set;}
        public long BatchedTriangles{get;private set;}
        public Renderer CryptRenderer{get;private set;}
        public GameObject CryptOriginalRoot{get;private set;}
        static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
        static void Need(bool b,string text){if(!b)throw new InvalidDataException(text);}
        static bool Fin(float f)=>!float.IsNaN(f)&&!float.IsInfinity(f);
        static Vector3 V(BinaryReader b){var v=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());Need(Fin(v.x)&&Fin(v.y)&&Fin(v.z),"native city vector");return v;}
        static string ReadName(BinaryReader b){int n=b.ReadInt32();Need(n>0&&n<=2048,"native name length");var v=b.ReadBytes(n);Need(v.Length==n,"native name bytes");return System.Text.Encoding.UTF8.GetString(v);}
        OpenWorldPilotBlackCityExteriorSurface(){}
        public static OpenWorldPilotBlackCityExteriorSurface Create(Transform parent)
        {
            if(!OpenWorldPilotActivation.Active)throw new InvalidOperationException("black city pilot identity");
            var s=new OpenWorldPilotBlackCityExteriorSurface();
            try{s.Load(parent);return s;}catch{s.Dispose();throw;}
        }
        Material[] Materials(int count,TextAsset settings)
        {
            var ns=settings.text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);Need(ns.Length==count,"city materials settings count");
            var shader=Shader.Find("Universal Render Pipeline/Lit");Need(shader!=null,"URP lit");
            var outM=new Material[count];
            for(int i=0;i<count;i++)
            {
                var albedo=Resources.Load<Texture2D>(Resource+$"BC_material_{i:D2}");
                var row=ns[i].Split('|');Need(row.Length==4,"city material row");
                var normal=string.IsNullOrEmpty(row[0])?null:Resources.Load<Texture2D>(Resource+row[0]);
                Need(albedo!=null&&(string.IsNullOrEmpty(row[0])||normal!=null),"source-bound city textures "+i);
                var m=new Material(shader){name="ARE Black City source material "+i};_materials.Add(m);
                m.SetTexture("_BaseMap",albedo);m.SetColor("_BaseColor",Color.white);
                if(normal!=null){m.SetTexture("_BumpMap",normal);m.SetFloat("_BumpScale",1f);m.EnableKeyword("_NORMALMAP");}
                float em=float.Parse(row[1],CultureInfo.InvariantCulture);Need(Fin(em)&&em>=0&&em<=1,"city emission");
                if(em>0){m.SetTexture("_EmissionMap",albedo);m.SetColor("_EmissionColor",Color.white*em);m.EnableKeyword("_EMISSION");}
                if(row[2]=="1")m.SetFloat("_Cull",0f);
                m.SetFloat("_Smoothness",1-float.Parse(row[3],CultureInfo.InvariantCulture));m.SetFloat("_Metallic",0);
                outM[i]=m;
            }
            return outM;
        }
        void Load(Transform parent)
        {
            var bytes=Resources.Load<TextAsset>(Resource+"BlackCityRedCryptExteriorNative");
            var settings=Resources.Load<TextAsset>(Resource+"MaterialSettings");
            Need(bytes!=null&&settings!=null&&Hash(bytes.bytes)==BinarySha&&Hash(settings.bytes)==SettingsSha,"native city asset readback");
            Root=new GameObject("ARE upper cliff and Schieferstadt exterior");Root.transform.SetParent(parent,true);Root.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            using(var b=new BinaryReader(new MemoryStream(bytes.bytes)))
            {
                Need(System.Text.Encoding.ASCII.GetString(b.ReadBytes(4))=="OWBC"&&b.ReadInt32()==1,"native city format");
                int nm=b.ReadInt32(),n=b.ReadInt32(),ni=b.ReadInt32();Need(nm==22&&n==28&&ni==599,"native city counts");
                var mats=Materials(nm,settings);var meshes=new Mesh[n];var groups=new Material[n][];
                long unique=0,instanced=0;int fixedNormals=0;
                for(int i=0;i<n;i++)
                {
                    var name=ReadName(b);int ng=b.ReadInt32();Need(ng>0&&ng<=nm,"native material groups");
                    var v=new List<Vector3>();var norm=new List<Vector3>();var uv=new List<Vector2>();var ix=new List<int[]>();groups[i]=new Material[ng];
                    for(int j=0;j<ng;j++)
                    {
                        int mi=b.ReadInt32(),count=b.ReadInt32();Need(mi>=0&&mi<nm&&count>0&&count%3==0&&count<=1200000,"native group");
                        groups[i][j]=mats[mi];var indices=new int[count];int o=v.Count;
                        for(int k=0;k<count;k++){var p=V(b);var t=V(b);float u=b.ReadSingle(),w=b.ReadSingle();Need(Fin(u)&&Fin(w),"native UV");v.Add(p);norm.Add(t);uv.Add(new Vector2(u,w));indices[k]=o+k;}
                        for(int k=o;k<o+count;k+=3)
                        {
                            if(norm[k].sqrMagnitude>.8f&&norm[k+1].sqrMagnitude>.8f&&norm[k+2].sqrMagnitude>.8f)continue;
                            var cross=Vector3.Cross(v[k+1]-v[k],v[k+2]-v[k]);Need(cross.sqrMagnitude>1e-16f,"native zero normal source face");
                            var face=cross/cross.magnitude;
                            for(int l=k;l<k+3;l++)if(norm[l].sqrMagnitude<.8f){norm[l]=face;fixedNormals++;}
                        }
                        ix.Add(indices);unique+=count/3;
                    }
                    var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};_meshes.Add(mesh);mesh.SetVertices(v);mesh.SetNormals(norm);mesh.SetUVs(0,uv);mesh.subMeshCount=ng;
                    for(int j=0;j<ng;j++)mesh.SetTriangles(ix[j],j,false);
                    mesh.RecalculateBounds();mesh.RecalculateTangents();meshes[i]=mesh;
                }
                Need(unique==403258&&fixedNormals==27,"native mesh counts");
                var roles=new int[8];
                for(int i=0;i<ni;i++)
                {
                    string name=ReadName(b);int mi=b.ReadInt32(),role=b.ReadInt32();Need(mi>=0&&mi<n&&role>=1&&role<=7,"native instance");roles[role]++;
                    Vector3 p=V(b);Quaternion q=new Quaternion(b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle());Vector3 s=V(b);
                    Need(Fin(q.x)&&Fin(q.y)&&Fin(q.z)&&Fin(q.w)&&s.x>0&&s.y>0&&s.z>0,"native placement");
                    var m=meshes[mi];for(int j=0;j<m.subMeshCount;j++)instanced+=(long)m.GetIndexCount(j)/3;
                    if(role==7)continue; // Retired synthetic exterior. Exact original source assembly replaces it.
                    var go=new GameObject(name);go.transform.SetParent(Root.transform,false);go.transform.localPosition=p;go.transform.localRotation=q;go.transform.localScale=s;
                    go.AddComponent<MeshFilter>().sharedMesh=m;var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterials=groups[mi];
                    if(role==4||role==6)_batchSources.Add(renderer);
                    if(role==3)RegisterCityShadow(renderer);
                    // Presentation only; use actual solid source bounds, excluding the arch's open doorway.
                    if(role==3||role==4&&!name.StartsWith("Actual Duskbane west gate",StringComparison.Ordinal)||
                       role==6&&renderer.bounds.size.y>=1.8f)
                    {
                        var obstruction=renderer.bounds;
                        if(obstruction.size.y>=1.2f){obstruction.Expand(.18f);_cameraBlocks.Add(obstruction);}
                    }
                    if(role<=2)
                    {
                        bool distanceRelief=role==2&&name.StartsWith("Ashen mountain relief",StringComparison.Ordinal);
                        if(!distanceRelief){go.layer=29;var c=go.AddComponent<MeshCollider>();c.sharedMesh=m;_ground.Add(c);}
                        else{renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;}
                    }
                }
                Need(b.BaseStream.Position==b.BaseStream.Length&&instanced==1446702&&roles.SequenceEqual(new[]{0,2,2,57,499,1,37,1})&&_ground.Count==3,"native scene readback");
            }
            var original=Resources.Load<GameObject>("ARE/OpenWorldPilot/BlackCityOriginalCrypt");
            Need(original!=null,"required original authored crypt exterior");
            CryptOriginalRoot=Object.Instantiate(original,Root.transform,false);
            CryptOriginalRoot.name="ARE original Duskbane red crypt exterior";
            CryptOriginalRoot.transform.localPosition=new Vector3(1687.6f,225f,-113f);
            var crypt=CryptOriginalRoot.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.gameObject.activeInHierarchy&&r.GetComponent<MeshFilter>()?.sharedMesh!=null).ToArray();
            Need(crypt.Length>100,"original crypt renderers");
            var exteriorBounds=crypt[0].bounds;foreach(var renderer in crypt)exteriorBounds.Encapsulate(renderer.bounds);
            Need(exteriorBounds.min.x>=1687.4f&&exteriorBounds.max.x<=1731.35f&&exteriorBounds.min.z>=-125.75f&&exteriorBounds.max.z<=-100.25f&&Mathf.Abs(exteriorBounds.min.y-225f)<.03f,"original exterior must remain inside already verified clearance footprint");
            CryptRenderer=crypt.FirstOrDefault(r=>r.sharedMaterials.Any(mat=>mat!=null&&mat.IsKeywordEnabled("_EMISSION")))??crypt[0];
            // Keep the original material/mesh/LOD objects, but bring forward the existing authored LOD transitions
            // on this scaled exterior only. Never change the original source prefab or the player's other LODs.
            int adjusted=0,reduced=0;long potential=0;
            var groupsLod=CryptOriginalRoot.GetComponentsInChildren<LODGroup>(true)
                .Select(g=>(Group:g,Lods:g.GetLODs())).Where(q=>q.Lods.Length>=2)
                .OrderByDescending(q=>LodTriangles(q.Lods[0])-LodTriangles(q.Lods[1])).ToArray();
            foreach(var q in groupsLod)
            {
                var lods=q.Lods;
                // The scaled copy is a mobile outdoor shell. At the most expensive repeated detail pieces,
                // use the actual authored next detail level even close to the camera. Never simplify the mesh
                // procedurally and never disable LODGroup (which would enable every LOD simultaneously).
                long savings=LodTriangles(lods[0])-LodTriangles(lods[1]);
                if(savings>=1200&&potential<320000)
                {
                    var retained=lods.Skip(1).ToArray();
                    var retainedRenderers=new HashSet<Renderer>(retained.SelectMany(l=>l.renderers).Where(r=>r!=null));
                    foreach(var r in lods[0].renderers)if(r!=null&&!retainedRenderers.Contains(r))r.enabled=false;
                    lods=retained;potential+=savings;reduced++;
                }
                for(int l=0;l<lods.Length-1;l++)
                {
                    var tier=lods[l];tier.screenRelativeTransitionHeight=Mathf.Min(.99f,tier.screenRelativeTransitionHeight*1.35f);lods[l]=tier;
                }
                q.Group.SetLODs(lods);adjusted++;
            }
            foreach(var renderer in crypt)if(renderer.enabled)RegisterCityShadow(renderer);
            Need(adjusted>0&&reduced>0,"authored crypt LOD groups");
            Debug.Log("PILOT_ORIGINAL_CRYPT_LOD groups="+adjusted+" expensiveGroupFallbacks="+reduced+" possibleRawSavings="+potential);
            exteriorBounds.Expand(.18f);_cameraBlocks.Add(exteriorBounds);CameraOccluders=_cameraBlocks.ToArray();
            BatchWallProps();Physics.SyncTransforms();
        }
        void BatchWallProps()
        {
            var batches=new Dictionary<(int,int,Material),List<CombineInstance>>();
            long before=0,after=0;
            foreach(var r in _batchSources)
            {
                var m=r.GetComponent<MeshFilter>().sharedMesh;var p=r.bounds.center;
                for(int j=0;j<m.subMeshCount;j++)
                {
                    var mat=r.sharedMaterials[j];var key=(Mathf.FloorToInt(p.x/24),Mathf.FloorToInt(p.z/24),mat);
                    if(!batches.TryGetValue(key,out var list)){list=new List<CombineInstance>();batches.Add(key,list);}
                    list.Add(new CombineInstance{mesh=m,subMeshIndex=j,transform=r.localToWorldMatrix});before+=m.GetIndexCount(j)/3;
                }
            }
            foreach(var pair in batches)
            {
                int off=0;while(off<pair.Value.Count)
                {
                    int n=0,v=0;while(off+n<pair.Value.Count&&(n==0||v+pair.Value[off+n].mesh.vertexCount<=240000)){v+=pair.Value[off+n].mesh.vertexCount;n++;}
                    var anchor=new Vector3(pair.Key.Item1*24,225,pair.Key.Item2*24);
                    var list=pair.Value.GetRange(off,n).ToArray();
                    for(int i=0;i<list.Length;i++)list[i].transform=Matrix4x4.Translate(-anchor)*list[i].transform;
                    var m=new Mesh{name="ARE city wall prop cell",indexFormat=IndexFormat.UInt32};_meshes.Add(m);m.CombineMeshes(list,true,true,false);
                    after+=m.GetIndexCount(0)/3;var go=new GameObject("ARE city batch "+pair.Key.Item1+" "+pair.Key.Item2+" "+pair.Key.Item3.name);go.transform.SetParent(Root.transform,true);go.transform.position=anchor;go.AddComponent<MeshFilter>().sharedMesh=m;var combinedRenderer=go.AddComponent<MeshRenderer>();combinedRenderer.sharedMaterial=pair.Key.Item3;RegisterCityShadow(combinedRenderer);BatchCount++;off+=n;
                }
            }
            Need(before==766777&&after==before&&BatchCount==164,"native city batching readback");BatchedTriangles=after;foreach(var r in _batchSources)r.enabled=false;
        }
        public bool TryGround(float x,float z,out float y)
        {
            y=float.NegativeInfinity;
            foreach(var c in _ground)if(c!=null&&c.Raycast(new Ray(new Vector3(x,600,z),Vector3.down),out var h,1200))y=Mathf.Max(y,h.point.y);
            return !float.IsNegativeInfinity(y);
        }
        public Vector3 ClearCameraEye(Vector3 focus,Vector3 eye)
        {
            UpdateCityShadowBudget(focus);
            for(int i=0;i<12;i++)
            {
                if(TryGround(eye.x,eye.z,out float ground)&&eye.y<ground+.65f)eye.y=ground+.65f;
                Vector3 ray=eye-focus;float len=ray.magnitude;bool blocked=false;
                if(len>.2f)foreach(var c in _ground)if(c!=null&&c.Raycast(new Ray(focus,ray/len),out var hit,len-.18f)){blocked=true;break;}
                if(!blocked)
                {
                    // The interpolator can briefly lag behind the player at a corner. Clamp the final ray
                    // before a solid exterior even when the ordinary pull-in is still easing.
                    if(len>.2f)
                    {
                        var sight=new Ray(focus,ray/len);float safe=len;
                        foreach(var box in CameraOccluders)
                            if(!box.Contains(focus)&&box.IntersectRay(sight,out float hit)&&hit<safe)
                                safe=Mathf.Max(.12f,hit-.3f);
                        if(safe<len)eye=focus+ray/len*safe;
                    }
                    return eye;
                }
                eye.y+=1;
            }
            return focus+Vector3.up*6.8f+new Vector3(.1f,0f,.1f);
        }
        public void Dispose()
        {
            if(Root!=null){Root.SetActive(false);Object.Destroy(Root);}Root=null;CryptRenderer=null;CryptOriginalRoot=null;
            _ground.Clear();_batchSources.Clear();_cameraBlocks.Clear();_cityShadowSources.Clear();CameraOccluders=Array.Empty<Bounds>();foreach(var m in _meshes)if(m!=null)Object.Destroy(m);_meshes.Clear();
            foreach(var m in _materials)if(m!=null)Object.Destroy(m);_materials.Clear();
        }
    }
}
