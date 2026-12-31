#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.IO;
using System.Globalization;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEditor;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Unity.Profiling;
using Object=UnityEngine.Object;

namespace AreArpg.PlayMode.Tests
{
    public sealed class OpenWorldFixedWildwoodQualityTests
    {
        readonly PilotQaSaveSlot qaSlot=new PilotQaSaveSlot();
        const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        const string Zone="Assets/PrivateArt/Ressourcenland/Ressourcenland_Wildwood.unity";
#if ASHEN_OPEN_WORLD_PALLISADE
        const string Mode="pilot";
#else
        const string Mode="baseline";
#endif
        static readonly string Slot="ARE_OPENWORLD_PILOT_QA_fixedquality_20261225_d1_"+Mode;
        const string Fixture="Assets/Tests/PlayMode/OpenWorldImmergruenFixture/";
        static object Read(ArenaRuntime r,string field)=>typeof(ArenaRuntime).GetField(field,Hidden).GetValue(r);
        static bool Queue(ArenaRuntime r)=>(bool)typeof(ArenaRuntime).GetMethod("QueueResourceLand",Hidden).Invoke(r,null);
        static bool Busy(ArenaRuntime r)=>(bool)Read(r,"_resourceBusy");
        static ArenaSimulation Game(ArenaRuntime r)=>(ArenaSimulation)Read(r,"_game");
        static ResourceLandExpedition Land(ArenaRuntime r)=>(ResourceLandExpedition)Read(r,"_resourceLand");
        ArenaRuntime runtime; Scene previous,village; GameObject[] old; bool[] active;
        RenderTexture target; System.Diagnostics.Process process; int savedQuality=-1;
        ProfilerRecorder triangles,draws;
        long peakRss,peakAllocated,peakReserved; int frames,zeroMask;
        readonly Dictionary<string,long> profileTriangles=new Dictionary<string,long>();
        string Number(double n)=>n.ToString("F4",CultureInfo.InvariantCulture);
        void Memory()
        {
            process.Refresh();peakRss=Math.Max(peakRss,process.WorkingSet64);
            peakAllocated=Math.Max(peakAllocated,Profiler.GetTotalAllocatedMemoryLong());
            peakReserved=Math.Max(peakReserved,Profiler.GetTotalReservedMemoryLong());
        }
        IEnumerator Until(Func<bool> done,float seconds,string phase)
        {
            float end=Time.realtimeSinceStartup+seconds;
            while(!done()&&Time.realtimeSinceStartup<end)
            {
                if(Read(runtime,"_camera") is Camera c){frames++;if(c.cullingMask==0)zeroMask++;}
                if(frames%10==0)Memory();
                yield return null;
            }
            Assert.IsTrue(done(),phase);
            Assert.IsFalse((bool)Read(runtime,"_storageFault"),"no storage fault "+phase);
        }
        IEnumerator Gate()
        {
            var g=Game(runtime);
            if(!ResourceLandExpedition.CanDepart(g))
            {
                if(g.PlayerXmm<19500){runtime.ScriptMove((10000,0));yield return Until(()=>g.PlayerXmm>=19500,30,"gate east");}
                if(g.PlayerXmm>20500){runtime.ScriptMove((-10000,0));yield return Until(()=>g.PlayerXmm<=20500,30,"gate west");}
                if(g.PlayerZmm< -350){runtime.ScriptMove((0,10000));yield return Until(()=>g.PlayerZmm>=-350,30,"gate north");}
                if(g.PlayerZmm>350){runtime.ScriptMove((0,-10000));yield return Until(()=>g.PlayerZmm<=350,30,"gate south");}
                runtime.ScriptMove((0,0));yield return null;
            }
            Assert.IsTrue(ResourceLandExpedition.CanDepart(g));
        }
        static long FrustumTriangles(Camera camera)
        {
            var planes=GeometryUtility.CalculateFrustumPlanes(camera);long total=0;
            var method=typeof(Mesh).GetMethod("GetIndexCount",new[]{typeof(int),typeof(int)});
            foreach(var renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if(!renderer.enabled||renderer.forceRenderingOff||!renderer.gameObject.activeInHierarchy||(camera.cullingMask&(1<<renderer.gameObject.layer))==0||!GeometryUtility.TestPlanesAABB(planes,renderer.bounds))continue;
                Mesh m=null;int lod=0;
                if(renderer is MeshRenderer mr){var f=mr.GetComponent<MeshFilter>();if(f!=null){m=f.sharedMesh;if(m!=null)lod=Mathf.Clamp(mr.forceMeshLod,0,Math.Max(0,m.lodCount-1));}}
                else if(renderer is SkinnedMeshRenderer sr)m=sr.sharedMesh;
                if(m==null)continue;for(int i=0;i<m.subMeshCount;i++)total+=(long)(method==null?m.GetIndexCount(i):Convert.ToUInt32(method.Invoke(m,new object[]{i,lod})))/3;
            }
            return total;
        }
        IEnumerator Sample(int trip,string place,float yaw,bool releaseProfile=false)
        {
            var camera=(Camera)Read(runtime,"_camera");
            Assert.AreNotEqual(0,camera.cullingMask);
            var rig=camera.GetComponent<ArenaCameraRig>();Assert.IsNotNull(rig);
            bool rigWasEnabled=rig.enabled;var previousPosition=camera.transform.position;var previousRotation=camera.transform.rotation;
            var hero=(Transform)Read(runtime,"_hero");
            rig.enabled=false;
            Quaternion fixedRotation=Quaternion.Euler(12,yaw,0);
            Vector3 offset=Vector3.up*.6f-fixedRotation*Vector3.forward*4.2f;
            Vector3 fixedPosition=hero.position+offset;
            camera.transform.SetPositionAndRotation(fixedPosition,fixedRotation);
            RenderTexture prior=camera.targetTexture;
            Rect priorRect=camera.rect;float priorAspect=camera.aspect;
            camera.targetTexture=target;camera.rect=new Rect(0,0,1,1);camera.aspect=960f/540f;
            try
            {
                yield return new WaitForSecondsRealtime(1.0f);
                var frustum=FrustumTriangles(camera);
                var pos=camera.transform.position-hero.position;var rot=camera.transform.rotation.eulerAngles;
                TestContext.WriteLine("PERFPOSE "+Mode+" "+trip+" "+place+" local="+(Land(runtime)==null?Game(runtime).PlayerXmm+","+Game(runtime).PlayerZmm:Land(runtime).Xmm+","+Land(runtime).Zmm)+" relativeEye="+pos.ToString("F3")+" rot="+rot.ToString("F3")+" fov="+camera.fieldOfView+" quality="+QualitySettings.GetQualityLevel()+" screen="+Screen.width+"x"+Screen.height+" target="+target.width+"x"+target.height+" frustumMeshTriangles="+frustum+" farClip="+camera.farClipPlane+" terrainTiles="+Terrain.activeTerrains.Length);
                var samples=new List<double>();long maxTri=0,maxDraw=0;int validTri=0,validDraw=0;
                for(int f=0;f<45;f++)
                {
                    yield return null;
                    Assert.Less(Vector3.Distance(camera.transform.position-hero.position,offset),.03f,"actual fixed relative eye");
                    Assert.Less(Quaternion.Angle(camera.transform.rotation,fixedRotation),.1f,"actual fixed heading");
                    samples.Add(Time.unscaledDeltaTime*1000.0);
                    if(triangles.Valid&&triangles.LastValue>0){validTri++;maxTri=Math.Max(maxTri,triangles.LastValue);}
                    if(draws.Valid&&draws.LastValue>0){validDraw++;maxDraw=Math.Max(maxDraw,draws.LastValue);}
                    maxTri=Math.Max(maxTri,UnityStats.triangles);maxDraw=Math.Max(maxDraw,UnityStats.drawCalls);
                    if(f%10==0)Memory();
                    Assert.AreNotEqual(0,camera.cullingMask);
                }
                if(releaseProfile)
                {
                    Assert.AreEqual(45,validTri,place+" every frame has a real renderer triangle observation");
                    Assert.Greater(maxTri,0,place+" nonzero rendered frame evidence");
                    Assert.LessOrEqual(maxTri,AndroidGraphicsSettings.RenderedTriangleCeiling,place+" full frame ceiling");
                    profileTriangles.Add(place,maxTri);
                }
                samples.Sort();
                double Quant(double p)=>samples[Math.Max(0,(int)Math.Ceiling(p*samples.Count)-1)];
                process.Refresh();
                TestContext.WriteLine("PERFSAMPLE "+Mode+" "+trip+" "+place+" p50ms="+Number(Quant(.50))+" p95ms="+Number(Quant(.95))+" p99ms="+Number(Quant(.99))+" rss="+process.WorkingSet64+" unityAllocated="+Profiler.GetTotalAllocatedMemoryLong()+" unityReserved="+Profiler.GetTotalReservedMemoryLong()+" textureBytes="+Texture.currentTextureMemory+" trianglesCounterMax="+maxTri+" drawCallsCounterMax="+maxDraw+" validTriFrames="+validTri+" validDrawFrames="+validDraw+" samples="+string.Join(",",samples.Select(Number)));
            }
            finally{camera.targetTexture=prior;camera.rect=priorRect;camera.aspect=priorAspect;camera.transform.SetPositionAndRotation(previousPosition,previousRotation);rig.enabled=rigWasEnabled;rig.SnapToTarget();}
        }
        [UnityTearDown]
        public IEnumerator Clean()
        {
            if(savedQuality>=0)QualitySettings.SetQualityLevel(savedQuality,true);
            if(triangles.Valid)triangles.Dispose();if(draws.Valid)draws.Dispose();
            if(target!=null){target.Release();Object.DestroyImmediate(target);}
            if(process!=null)process.Dispose();
            if(runtime!=null){runtime.ScriptMove(null);Object.DestroyImmediate(runtime.gameObject);}
            for(int i=0;i<600&&SceneManager.GetSceneByPath(Zone).isLoaded;i++)yield return null;
            var zone=SceneManager.GetSceneByPath(Zone);
            if(zone.IsValid()&&zone.isLoaded&&SceneManager.sceneCount>1)yield return SceneManager.UnloadSceneAsync(zone);
            if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);
            if(village.IsValid()&&village.isLoaded&&SceneManager.sceneCount>1)yield return SceneManager.UnloadSceneAsync(village);
            if(old!=null)for(int i=0;i<old.Length;i++)if(old[i]!=null)old[i].SetActive(active[i]);
            qaSlot.Release();
        }
        [UnityTest,Timeout(1500000)]
        public IEnumerator FixedWildwoodTwoHeadingsTwoQualities()
        {
            Assert.AreEqual("OuroborosCollective",Application.companyName);
            var source=AssetDatabase.LoadAssetAtPath<TextAsset>(Fixture+"actual-unlocked-village.txt");Assert.IsNotNull(source);
            previous=SceneManager.GetActiveScene();old=previous.GetRootGameObjects().Where(r=>r.GetComponent<ArenaRuntime>()!=null||r.GetComponentsInChildren<Camera>(true).Length!=0||r.GetComponentsInChildren<Light>(true).Length!=0||r.GetComponentsInChildren<Renderer>(true).Length!=0).ToArray();
            active=old.Select(r=>r.activeSelf).ToArray();foreach(var r in old)r.SetActive(false);
            qaSlot.Acquire(Slot);PlayerPrefs.SetString(Slot,source.text);PlayerPrefs.Save();
            village=SceneManager.CreateScene("AshenEntry");SceneManager.SetActiveScene(village);
            var host=new GameObject("ARE matched roundtrip runtime");host.SetActive(false);runtime=host.AddComponent<ArenaRuntime>();typeof(ArenaRuntime).GetField("EditorTestSaveKey",Hidden).SetValue(runtime,Slot);host.SetActive(true);yield return null;
            Assert.IsTrue(Game(runtime).IsVillage&&Game(runtime).Progression.Freight.Reported);
            target=new RenderTexture(960,540,24);target.Create();
            process=System.Diagnostics.Process.GetCurrentProcess();
            triangles=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count",1);
            draws=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",1);
            TestContext.WriteLine("PERFENV "+Mode+" unity="+Application.unityVersion+" renderer="+SystemInfo.graphicsDeviceName+" api="+SystemInfo.graphicsDeviceType+" processor="+SystemInfo.processorType+" cores="+SystemInfo.processorCount+" systemMB="+SystemInfo.systemMemorySize+" quality="+QualitySettings.GetQualityLevel()+" triangleRecorder="+triangles.Valid+" drawRecorder="+draws.Valid);
            for(int trip=1;trip<=1;trip++)
            {
                yield return Gate();
                float begin=Time.realtimeSinceStartup;int z0=zeroMask,f0=frames;
                Assert.IsTrue(Queue(runtime));runtime.ScriptMove((10000,0));
                yield return Until(()=>Busy(runtime)||Land(runtime)!=null,180,"travel to Wildwood");
                float handed=Time.realtimeSinceStartup;runtime.ScriptMove((0,0));
                yield return Until(()=>!Busy(runtime)&&Land(runtime)!=null,180,"Wildwood load");
                Assert.IsTrue(Land(runtime).AtReturn);Assert.IsTrue(ResourceLandPlayTests.ForestRoots(runtime).Any(o => o.name == "Wildwood"));
                Assert.IsTrue(((Canvas)Read(runtime,"_resourceHudCanvas")).enabled);
                TestContext.WriteLine("PERFLOAD "+Mode+" "+trip+" outbound totalSeconds="+Number(Time.realtimeSinceStartup-begin)+" walkingSeconds="+Number(handed-begin)+" bindSeconds="+Number(Time.realtimeSinceStartup-handed)+" frames="+(frames-f0)+" zeroMask="+(zeroMask-z0));
                savedQuality=QualitySettings.GetQualityLevel();
                foreach(int quality in new[]{5,2})
                {
                    QualitySettings.SetQualityLevel(quality,true);
                    yield return new WaitForSecondsRealtime(1.0f);
                    var pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
                    TestContext.WriteLine("PERFQUALITY "+Mode+" index="+QualitySettings.GetQualityLevel()+" name="+QualitySettings.names[QualitySettings.GetQualityLevel()]+" lodBias="+QualitySettings.lodBias+" pipeline="+(pipeline==null?"none":AssetDatabase.GetAssetPath(pipeline))+" cameras="+string.Join(",",Camera.allCameras.Select(c=>c.name+":"+c.enabled+":"+c.cameraType)));
                    yield return Sample(trip,"wildwood"+quality+"_180",180);
                    yield return Sample(trip,"wildwood"+quality+"_90",90);
                }
                QualitySettings.SetQualityLevel(savedQuality,true);
                // Preserve both historical quality samples above. Separately test all three supported
                // release profiles at the same fixed poses with the simulation clock frozen.
                float previousScale=Time.timeScale;int previousMip=QualitySettings.globalTextureMipmapLimit;
                ulong worldHash=Game(runtime).ComputeWorldHash();
                profileTriangles.Clear();Time.timeScale=0;
                try
                {
                    foreach(var mode in new[]{AndroidGraphicsMode.Low,AndroidGraphicsMode.Medium,AndroidGraphicsMode.High})
                    {
                        int index=AndroidGraphicsSettings.FindQualityIndex(QualitySettings.names,mode);
                        Assert.GreaterOrEqual(index,0,mode+" actual authored preset");
                        QualitySettings.SetQualityLevel(index,true);
                        int mip=AndroidGraphicsSettings.TextureMipLimit(mode,3789,QualitySettings.globalTextureMipmapLimit);
                        QualitySettings.globalTextureMipmapLimit=mip;
                        var previousPipeline=QualitySettings.renderPipeline;
                        var sourcePipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                        Assert.IsNotNull(sourcePipeline,"actual URP asset for profile");
                        var profilePipeline=Object.Instantiate(sourcePipeline);
                        try
                        {
                            // Use a transient clone, never mutate the authored URP asset in an editor test.
                            profilePipeline.renderScale=ArenaRuntime.WorldRenderScaleFor(960,540,mode);
                            profilePipeline.shadowDistance=AndroidGraphicsSettings.ShadowDistance(mode);
                            QualitySettings.renderPipeline=profilePipeline;
                            yield return new WaitForSecondsRealtime(1.0f);
                            Assert.AreSame(profilePipeline,GraphicsSettings.currentRenderPipeline);
                            Assert.AreEqual(1,QualitySettings.globalTextureMipmapLimit,"4GB texture floor on every manual tier");
                            yield return Sample(trip,"profile"+mode+"_180",180,true);
                            yield return Sample(trip,"profile"+mode+"_90",90,true);
                            Assert.AreEqual(worldHash,Game(runtime).ComputeWorldHash(),"matched frozen Core state");
                        }
                        finally { QualitySettings.renderPipeline=previousPipeline;Object.DestroyImmediate(profilePipeline); }
                    }
                    long low=0,medium=0,high=0;
                    foreach(int yaw in new[]{180,90})
                    {
                        long l=profileTriangles["profileLow_"+yaw],m=profileTriangles["profileMedium_"+yaw],h=profileTriangles["profileHigh_"+yaw];
                        Assert.LessOrEqual(l,m,"Low must not render more triangles than Medium at the matched heading");
                        Assert.LessOrEqual(m,h,"Medium must not render more triangles than High at the matched heading");
                        low+=l;medium+=m;high+=h;
                    }
                    Assert.Less(low,medium,"Low must reduce observed rendered triangles at the matched poses");
                    Assert.Less(medium,high,"High must increase observed rendered triangles at the matched poses without exceeding the per-frame ceiling");
                }
                finally
                {
                    QualitySettings.SetQualityLevel(savedQuality,true);
                    QualitySettings.globalTextureMipmapLimit=previousMip;
                    Time.timeScale=previousScale;
                }
                savedQuality=-1;
                begin=Time.realtimeSinceStartup;z0=zeroMask;f0=frames;
                Assert.IsTrue(Queue(runtime));var g=Game(runtime);
                yield return Until(()=>!Busy(runtime)&&Land(runtime)==null,180,"return unloaded");
                handed=Time.realtimeSinceStartup;
                if(g.Progression.OpenWorldPilotTransit.HasValue)
                {
                    runtime.ScriptMove((-10000,0));
                    yield return Until(()=>!g.Progression.OpenWorldPilotTransit.HasValue,180,"bridge return");
                    runtime.ScriptMove((0,0));yield return null;
                }
                Assert.IsTrue(g.IsVillage);Assert.IsFalse(g.Progression.ResourceLandRoute.HasValue);
                Assert.IsFalse(SceneManager.GetSceneByPath(Zone).isLoaded);
                Assert.IsTrue(((Canvas)Read(runtime,"_hudCanvas")).enabled);
                TestContext.WriteLine("PERFLOAD "+Mode+" "+trip+" inbound totalSeconds="+Number(Time.realtimeSinceStartup-begin)+" walkingSeconds="+Number(Time.realtimeSinceStartup-handed)+" bindSeconds="+Number(handed-begin)+" frames="+(frames-f0)+" zeroMask="+(zeroMask-z0));
                Memory();
            }
            TestContext.WriteLine("PERFPEAK "+Mode+" trips=1 peakRss="+peakRss+" peakUnityAllocated="+peakAllocated+" peakUnityReserved="+peakReserved+" frames="+frames+" zeroMask="+zeroMask);
        }
    }
}
#endif
