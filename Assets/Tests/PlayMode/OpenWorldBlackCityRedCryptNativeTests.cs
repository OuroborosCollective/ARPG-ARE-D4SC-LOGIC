#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using NUnit.Framework;
using UnityEditor;
using Unity.Profiling;
using Object=UnityEngine.Object;

namespace AreArpg.PlayMode.Tests
{
    public sealed class OpenWorldBlackCityRedCryptNativeTests
    {
        const string Fixture="Assets/Tests/PlayMode/OpenWorldBlackCityRedCryptFixture/";
        const int Ground=30, Wall=29, Urban=28, Relief=27;
        readonly List<Mesh> ownedMeshes=new List<Mesh>();
        readonly List<Material> ownedMats=new List<Material>();
        readonly List<Renderer> houses=new List<Renderer>();
        readonly List<GameObject> placed=new List<GameObject>();
        readonly List<MeshRenderer> batchSources=new List<MeshRenderer>();
        Renderer crypt;long beforeWaitingDraws;
        Scene original, scene; GameObject root; Camera cam; RenderTexture target;
        int originalQuality; ProfilerRecorder tri,draw,passes;
        int fixedNormals;
        static Vector3 V(BinaryReader b)=>new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
        static string ReadName(BinaryReader b){int n=b.ReadInt32();Assert.That(n,Is.InRange(1,2048));return System.Text.Encoding.UTF8.GetString(b.ReadBytes(n));}
        static bool Fin(float f)=>!float.IsNaN(f)&&!float.IsInfinity(f);
        static void Validate(Vector3 v){Assert.IsTrue(Fin(v.x)&&Fin(v.y)&&Fin(v.z));}
        Material[] Materials(int count)
        {
            var ns=File.ReadAllLines(Fixture+"normal-paths.txt");Assert.AreEqual(count,ns.Length);
            var shader=Shader.Find("Universal Render Pipeline/Lit");Assert.IsNotNull(shader);
            var outM=new Material[count];
            for(int i=0;i<count;i++)
            {
                var albedo=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/ARE/OpenWorldPilot/BlackCityRedCrypt/"+$"BC_material_{i:D2}.png");
                var row=ns[i].Split('|');Assert.AreEqual(4,row.Length);var normal=string.IsNullOrEmpty(row[0])?null:AssetDatabase.LoadAssetAtPath<Texture2D>(row[0]);
                Assert.IsNotNull(albedo);if(!string.IsNullOrEmpty(row[0]))Assert.IsNotNull(normal,row[0]);
                var m=new Material(shader){name="Black City source material "+i};ownedMats.Add(m);
                m.SetTexture("_BaseMap",albedo);m.SetColor("_BaseColor",Color.white);
                if(normal!=null){m.SetTexture("_BumpMap",normal);m.SetFloat("_BumpScale",1f);m.EnableKeyword("_NORMALMAP");}
                float em=float.Parse(row[1],CultureInfo.InvariantCulture);if(em>0){m.SetTexture("_EmissionMap",albedo);m.SetColor("_EmissionColor",Color.white*em);m.EnableKeyword("_EMISSION");}
                if(row[2]=="1")m.SetFloat("_Cull",0f);
                m.SetFloat("_Smoothness",1-float.Parse(row[3],CultureInfo.InvariantCulture));m.SetFloat("_Metallic",0);
                outM[i]=m;
            }
            return outM;
        }
        void Load()
        {
            var bytes=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Resources/ARE/OpenWorldPilot/BlackCityRedCrypt/BlackCityRedCryptExteriorNative.bytes");Assert.IsNotNull(bytes);
            using(var b=new BinaryReader(new MemoryStream(bytes.bytes)))
            {
                Assert.AreEqual("OWBC",System.Text.Encoding.ASCII.GetString(b.ReadBytes(4)));Assert.AreEqual(1,b.ReadInt32());
                int nm=b.ReadInt32(),n=b.ReadInt32(),ni=b.ReadInt32();Assert.AreEqual(22,nm);Assert.AreEqual(28,n);Assert.AreEqual(599,ni);
                var mats=Materials(nm);var meshes=new Mesh[n];var groups=new Material[n][];
                long unique=0,instanced=0;
                for(int i=0;i<n;i++)
                {
                    var name=ReadName(b);int ng=b.ReadInt32();Assert.That(ng,Is.InRange(1,nm));
                    var v=new List<Vector3>();var norm=new List<Vector3>();var uv=new List<Vector2>();var ix=new List<int[]>();groups[i]=new Material[ng];
                    for(int j=0;j<ng;j++)
                    {
                        int mi=b.ReadInt32(),count=b.ReadInt32();Assert.That(mi,Is.InRange(0,nm-1));Assert.IsTrue(count>0&&count%3==0);
                        groups[i][j]=mats[mi];var indices=new int[count];int o=v.Count;
                        for(int k=0;k<count;k++){var p=V(b);var t=V(b);float u=b.ReadSingle(),w=b.ReadSingle();Validate(p);Validate(t);Assert.IsTrue(Fin(u)&&Fin(w));v.Add(p);norm.Add(t);uv.Add(new Vector2(u,w));indices[k]=o+k;}
                        for(int k=o;k<o+count;k+=3)
                        {
                            if(norm[k].sqrMagnitude>.8f&&norm[k+1].sqrMagnitude>.8f&&norm[k+2].sqrMagnitude>.8f)continue;
                            var cross=Vector3.Cross(v[k+1]-v[k],v[k+2]-v[k]);Assert.Greater(cross.sqrMagnitude,1e-16f,name);
                            var face=cross/cross.magnitude;
                            for(int l=k;l<k+3;l++)if(norm[l].sqrMagnitude<.8f){norm[l]=face;fixedNormals++;}
                        }
                        ix.Add(indices);unique+=count/3;
                    }
                    var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};ownedMeshes.Add(mesh);mesh.SetVertices(v);mesh.SetNormals(norm);mesh.SetUVs(0,uv);mesh.subMeshCount=ng;
                    for(int j=0;j<ng;j++)mesh.SetTriangles(ix[j],j,false);
                    mesh.RecalculateBounds();mesh.RecalculateTangents();meshes[i]=mesh;
                }
                Assert.AreEqual(403258,unique);Assert.AreEqual(27,fixedNormals);
                var roles=new int[8];
                for(int i=0;i<ni;i++)
                {
                    string name=ReadName(b);int mi=b.ReadInt32(),role=b.ReadInt32();Assert.That(mi,Is.InRange(0,n-1));Assert.That(role,Is.InRange(1,7));roles[role]++;
                    Vector3 p=V(b);Quaternion q=new Quaternion(b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle());Vector3 s=V(b);
                    Validate(p);Validate(s);Assert.IsTrue(Fin(q.x)&&Fin(q.y)&&Fin(q.z)&&Fin(q.w));Assert.Greater(s.x*s.y*s.z,0);
                    var go=new GameObject(name);placed.Add(go);go.transform.SetParent(root.transform,false);go.transform.localPosition=p;go.transform.localRotation=q;go.transform.localScale=s;
                    var m=meshes[mi];go.AddComponent<MeshFilter>().sharedMesh=m;var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterials=groups[mi];
                    for(int j=0;j<m.subMeshCount;j++)instanced+=(long)m.GetIndexCount(j)/3;
                    if(role==3)houses.Add(renderer);if(role==4||role==6)batchSources.Add(renderer);if(role==7)crypt=renderer;
                    // Static query geometry of actual mesh; distant relief remains render-only outside this test.
                    if(role==1||role==2||role==3||role==4||role==6||role==7)
                    {
                        bool distanceRelief=role==2&&name.StartsWith("Ashen mountain relief");
                        go.layer=distanceRelief?Relief:role<=2?Ground:role==4?Wall:Urban;
                        if(!distanceRelief)go.AddComponent<MeshCollider>().sharedMesh=m;
                    }
                }
                Assert.AreEqual(b.BaseStream.Length,b.BaseStream.Position);Assert.AreEqual(1446702,instanced);
                CollectionAssert.AreEqual(new[]{0,2,2,57,499,1,37,1},roles);
                TestContext.WriteLine("BLACK_CITY_NATIVE_EXPORT meshes="+n+" instances="+ni+" tris="+instanced+" repairedSourceZeroNormals="+fixedNormals);
            }
        }
        static bool Hits(Vector3 p,Vector3 direction,float length,int mask)=>Physics.Raycast(p,direction,length,mask,QueryTriggerInteraction.Ignore);
        static bool BothWay(Vector3 p,Vector3 direction,float length,int mask)=>Hits(p,direction,length,mask)||Hits(p+direction*length,-direction,length,mask);
        static float GroundAt(float x,float z)
        {
            Assert.IsTrue(Physics.Raycast(new Vector3(x,650,z),Vector3.down,out var h,1400,1<<Ground,QueryTriggerInteraction.Ignore),"missing native ground "+x+","+z);
            return h.point.y;
        }
        void Geometry()
        {
            Physics.SyncTransforms();
            int ground=0,street=0,wall=0,gate=0,route=0;
            foreach(var r in houses)
            {
                var a=r.bounds;Assert.LessOrEqual(a.min.y,225.03f,r.name);Assert.Greater(a.max.y,225f,r.name);
                foreach(float x in new[]{.1f,.5f,.9f})foreach(float z in new[]{.1f,.5f,.9f})
                {Assert.AreEqual(225f,GroundAt(Mathf.Lerp(a.min.x,a.max.x,x),Mathf.Lerp(a.min.z,a.max.z,z)),.03f);ground++;}
            }
            Assert.IsNotNull(crypt);var cb=crypt.bounds;Assert.AreEqual(1687.4f,cb.min.x,.025f);Assert.AreEqual(-125.75f,cb.min.z,.025f);Assert.AreEqual(249.2f,cb.max.y,.025f);Assert.AreEqual(22014,Enumerable.Range(0,crypt.GetComponent<MeshFilter>().sharedMesh.subMeshCount).Sum(i=>(int)crypt.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(i)/3));
            var em=crypt.sharedMaterials.Single(m=>m.IsKeywordEnabled("_EMISSION"));Assert.IsNotNull(em.GetTexture("_EmissionMap"));Assert.Greater(em.GetColor("_EmissionColor").r,.8f);Assert.AreEqual(0,em.GetFloat("_Cull"));
            for(int i=0;i<=22;i++)for(int j=0;j<=13;j++){Assert.AreEqual(225f,GroundAt(Mathf.Lerp(1686.7f,1731.8f,i/22f),Mathf.Lerp(-126,-100,j/13f)),.03f);ground++;}
            foreach(var r in houses){var b=r.bounds;Assert.IsFalse(cb.min.x<b.max.x+.38f&&cb.max.x>b.min.x-.38f&&cb.min.z<b.max.z+.38f&&cb.max.z>b.min.z-.38f,"crypt vs "+r.name);}
            for(int i=0;i<houses.Count;i++)for(int j=0;j<i;j++)
            {var a=houses[i].bounds;var b=houses[j].bounds;Assert.IsFalse(a.min.x<b.max.x+.38f&&a.max.x>b.min.x-.38f&&a.min.z<b.max.z+.38f&&a.max.z>b.min.z-.38f,houses[i].name+" vs "+houses[j].name);}
            foreach(int z in new[]{-230,-203,-180,-157,-130})for(int x=1601;x<1764;x+=2)for(int dz=-1;dz<=1;dz++)
            {Assert.IsFalse(Hits(new Vector3(x,227.2f,z+dz),Vector3.down,2.1f,(1<<Wall)|(1<<Urban)),"street "+x+","+z);street++;}
            foreach(int x in new[]{1632,1682,1736})for(int z=-260;z<-99;z+=2)for(int dx=-1;dx<=1;dx++)
            {Assert.IsFalse(Hits(new Vector3(x+dx,227.2f,z),Vector3.down,2.1f,(1<<Wall)|(1<<Urban)),"street "+x+","+z);street++;}
            foreach(float c in new[]{1596f,1769f})for(float z=-263;z<=-97;z+=.75f)
            {if(c==1596&&Mathf.Abs(z+180)<5.9f)continue;foreach(float y in new[]{.3f,1.3f,2.4f}){Assert.IsTrue(BothWay(new Vector3(c-4,225+y,z),Vector3.right,8,1<<Wall),"wall "+c+","+z);wall++;}}
            foreach(float c in new[]{-264f,-96f})for(float x=1597;x<=1768;x+=.75f)
            foreach(float y in new[]{.3f,1.3f,2.4f}){Assert.IsTrue(BothWay(new Vector3(x,225+y,c-4),Vector3.forward,8,1<<Wall),"wall "+x+","+c);wall++;}
            for(int i=-18;i<=18;i++)foreach(float h in new[]{.25f,.7f,1.3f,1.9f,2.4f})
            {Assert.IsFalse(BothWay(new Vector3(1592,225+h,-180+i*.25f),Vector3.right,8,1<<Wall),"gate lane");gate++;}
            foreach(string row in File.ReadAllLines(Fixture+"route.txt"))
            {float[] a=row.Split(' ').Select(s=>float.Parse(s,CultureInfo.InvariantCulture)).ToArray();foreach(float z in new[]{-1.5f,-.75f,0,.75f,1.5f}){var h=GroundAt(a[0],a[1]+z);if(z==0)Assert.AreEqual(a[2],h,.03f);route++;}}
            Assert.AreEqual(132.778137f,GroundAt(1240,-180),.03f);
            int visible=0,samples=0;
            var eye=new Vector3(1240,134.5f,-180);
            for(int z=-260;z<-99;z+=8)for(int y=228;y<247;y+=3)
            {var v=new Vector3(1602,y,z)-eye;samples++;if(Physics.Raycast(eye,v.normalized,out var h,v.magnitude-.08f,(1<<Ground)|(1<<Relief)|(1<<Wall)|(1<<Urban),QueryTriggerInteraction.Ignore)&&(h.collider.gameObject.layer==Wall||h.collider.gameObject.layer==Urban))visible++;}
            Assert.GreaterOrEqual(visible,45,"native first sight samples; backface/mesh cooking differs");
            TestContext.WriteLine($"NATIVE_CITY_GEOMETRY foundation={ground} street={street} walls={wall} gate={gate} route={route} visibility={visible}/{samples}");
        }
        IEnumerator Measure(string place,Vector3 eye,Vector3 focus,float fov)
        {
            cam.transform.position=eye;cam.transform.LookAt(focus);cam.fieldOfView=fov;
            // Use this camera and target so color-space conversion and post-processing match the real shot.
            Color32[] background;
            int mask=cam.cullingMask;
            try
            {
                cam.cullingMask=0;
                yield return null;
                yield return null;
                var saved=RenderTexture.active;
                var clear=new Texture2D(960,540,TextureFormat.RGB24,false);
                try
                {
                    RenderTexture.active=target;
                    clear.ReadPixels(new Rect(0,0,960,540),0,0);
                    clear.Apply(false);
                    background=clear.GetPixels32();
                }
                finally{RenderTexture.active=saved;Object.DestroyImmediate(clear);}
            }
            finally{cam.cullingMask=mask;}
            yield return new WaitForSecondsRealtime(.35f);
            long t=0,d=0,s=0;int n=0;var ms=new List<float>();
            for(int i=0;i<24;i++){yield return null;ms.Add(Time.unscaledDeltaTime*1000f);if(tri.Valid&&tri.LastValue>0){t=Math.Max(t,tri.LastValue);n++;}if(draw.Valid)d=Math.Max(d,draw.LastValue);if(passes.Valid)s=Math.Max(s,passes.LastValue);}
            Assert.Greater(n,0);Assert.LessOrEqual(t,2530000L,place+" frame tri");
            var prior=RenderTexture.active;var shot=new Texture2D(960,540,TextureFormat.RGB24,false);
            try{RenderTexture.active=target;shot.ReadPixels(new Rect(0,0,960,540),0,0);shot.Apply(false);var colors=shot.GetPixels32();
                int foreground=0;
                for(int i=0;i<colors.Length;i++)
                {
                    var c=colors[i];var b=background[i];
                    if(c.r+c.g+c.b>18 && Math.Abs(c.r-b.r)+Math.Abs(c.g-b.g)+Math.Abs(c.b-b.b)>18)foreground++;
                }
                Assert.Greater(foreground,colors.Length/8,"actual city geometry must differ from the empty camera");
                if(place=="crypt_roof"){int red=colors.Count(c=>c.r>60&&c.r>c.g*1.6f&&c.r>c.b*1.35f);Assert.Greater(red,350,"visible red glass from actual camera");TestContext.WriteLine("RED_MOSAIC_NATIVE_PIXELS "+place+" "+red);}
                File.WriteAllBytes(Path.GetFullPath(Path.Combine(Application.temporaryCachePath,"native_black_city_redcrypt_"+place+".png")),shot.EncodeToPNG());}
            finally{RenderTexture.active=prior;Object.DestroyImmediate(shot);}
            if(place=="waiting_before")beforeWaitingDraws=d;if(place=="waiting_after")Assert.Less(d,beforeWaitingDraws*.65f,"static wall/prop batching should reduce draws by at least 35%");
            ms.Sort();TestContext.WriteLine($"NATIVE_CITY_PERF {place} tri={t} draws={d} setpass={s} p95ms={ms[22]} valid={n}");
        }
        void BatchWallProps()
        {
            // Keep canonical source geometry/colliders; combine ONLY wall and passive prop render meshes.
            // Fixed spatial cells limit culling granularity; other terrain/houses/crypt untouched.
            var batches=new Dictionary<(int,int,Material),List<CombineInstance>>();
            long before=0,after=0;int renderers=0;
            foreach(var r in batchSources)
            {
                var mf=r.GetComponent<MeshFilter>();var m=mf.sharedMesh;var p=r.bounds.center;
                for(int j=0;j<m.subMeshCount;j++)
                {
                    var mat=r.sharedMaterials[j];var key=(Mathf.FloorToInt(p.x/24),Mathf.FloorToInt(p.z/24),mat);
                    if(!batches.TryGetValue(key,out var list)){list=new List<CombineInstance>();batches.Add(key,list);}
                    list.Add(new CombineInstance{mesh=m,subMeshIndex=j,transform=r.localToWorldMatrix});before+=m.GetIndexCount(j)/3;
                }
            }
            foreach(var pair in batches)
            {
                // Source vertices are shared before batching; only these render groups gain new buffers.
                int off=0;while(off<pair.Value.Count)
                {
                    int n=0,v=0;while(off+n<pair.Value.Count&&(n==0||v+pair.Value[off+n].mesh.vertexCount<=240000)){v+=pair.Value[off+n].mesh.vertexCount;n++;}
                    var anchor=new Vector3(pair.Key.Item1*24,225,pair.Key.Item2*24);
                    var list=pair.Value.GetRange(off,n).ToArray();
                    for(int i=0;i<list.Length;i++)list[i].transform=Matrix4x4.Translate(-anchor)*list[i].transform;
                    var m=new Mesh{name="Native city wall prop cell",indexFormat=IndexFormat.UInt32};ownedMeshes.Add(m);m.CombineMeshes(list,true,true,false);
                    after+=m.GetIndexCount(0)/3;var go=new GameObject("Batch "+pair.Key.Item1+" "+pair.Key.Item2+" "+pair.Key.Item3.name);go.transform.SetParent(root.transform,false);go.transform.position=anchor;go.AddComponent<MeshFilter>().sharedMesh=m;go.AddComponent<MeshRenderer>().sharedMaterial=pair.Key.Item3;renderers++;off+=n;
                }
            }
            Assert.AreEqual(before,after,"batch geometry triangle equivalence");foreach(var r in batchSources)r.enabled=false;
            TestContext.WriteLine("NATIVE_CITY_RENDER_BATCH source="+batchSources.Count+" batches="+renderers+" exactTriangles="+after);
        }
        [UnityTest]
        public IEnumerator RealExportGeometryAndNativeViews()
        {
            original=SceneManager.GetActiveScene();originalQuality=QualitySettings.GetQualityLevel();QualitySettings.SetQualityLevel(2,true);
            scene=SceneManager.CreateScene("Black City isolated native exterior geometry");SceneManager.SetActiveScene(scene);
            root=new GameObject("Black City actual native export");Load();Geometry();
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.20f,.22f,.33f);
            RenderSettings.fog=false;var light=new GameObject("Test moonlight").AddComponent<Light>();light.type=LightType.Directional;light.color=new Color(.66f,.73f,1);light.intensity=.8f;light.transform.rotation=Quaternion.Euler(38,-35,0);
            target=new RenderTexture(960,540,24);cam=new GameObject("Actual native exterior test camera").AddComponent<Camera>();cam.targetTexture=target;cam.aspect=960f/540f;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.035f,.04f,.09f);cam.nearClipPlane=.15f;cam.farClipPlane=650;
            tri=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count",1);draw=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",1);passes=ProfilerRecorder.StartNew(ProfilerCategory.Render,"SetPass Calls Count",1);
            yield return Measure("waiting_before",new Vector3(1240,134.5f,-180),new Vector3(1660,232,-180),36);
            BatchWallProps();yield return Measure("waiting_after",new Vector3(1240,134.5f,-180),new Vector3(1660,232,-180),36);
            yield return Measure("gate",new Vector3(1586,228,-180),new Vector3(1632,230,-180),65);
            yield return Measure("avenue",new Vector3(1660,228,-180),new Vector3(1740,230,-180),65);
            yield return Measure("crypt_roof",new Vector3(1662,262,-163),new Vector3(1709,231,-113),42);
            yield return Measure("crypt_entrance",new Vector3(1682,228,-114),new Vector3(1702,235,-113),72);
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if(cam!=null)cam.targetTexture=null;if(target!=null){target.Release();Object.DestroyImmediate(target);}
            tri.Dispose();draw.Dispose();passes.Dispose();
            if(scene.IsValid()&&scene.isLoaded){if(original.IsValid())SceneManager.SetActiveScene(original);yield return SceneManager.UnloadSceneAsync(scene);}
            foreach(var m in ownedMeshes)Object.DestroyImmediate(m);foreach(var m in ownedMats)Object.DestroyImmediate(m);
            QualitySettings.SetQualityLevel(originalQuality,true);
        }
    }
}
#endif
