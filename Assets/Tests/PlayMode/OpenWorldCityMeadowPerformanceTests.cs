#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.IO;
using System.Collections.Generic;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEditor;
using Unity.Profiling;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace AreArpg.PlayMode.Tests
{
    public sealed class OpenWorldCityMeadowPerformanceTests
    {
        readonly PilotQaSaveSlot qaSlot=new PilotQaSaveSlot();
        const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        const string Zone="Assets/PrivateArt/Ressourcenland/Ressourcenland_Wildwood.unity";
        const string Slot="ARE_OPENWORLD_PILOT_QA_native_cityperf_20261225_a1_meadow";
        const string Fixture="Assets/Tests/PlayMode/OpenWorldImmergruenFixture/";
        static object Read(ArenaRuntime r,string field)=>typeof(ArenaRuntime).GetField(field,Hidden).GetValue(r);
        static bool Queue(ArenaRuntime r)=>(bool)typeof(ArenaRuntime).GetMethod("QueueResourceLand",Hidden).Invoke(r,null);
        static bool Busy(ArenaRuntime r)=>(bool)Read(r,"_resourceBusy");
        static ArenaSimulation Game(ArenaRuntime r)=>(ArenaSimulation)Read(r,"_game");
        static ResourceLandExpedition Land(ArenaRuntime r)=>(ResourceLandExpedition)Read(r,"_resourceLand");
        static Transform Hero(ArenaRuntime r)=>(Transform)Read(r,"_hero");
        static string ActualSlot(ArenaRuntime r)=>(string)typeof(ArenaRuntime).GetProperty("CharacterSaveKey",Hidden).GetValue(r);
        static ArenaRuntime Open(Scene scene)
        {
            SceneManager.SetActiveScene(scene);var host=new GameObject("ARE actual north pilot runtime");host.SetActive(false);
            var r=host.AddComponent<ArenaRuntime>();typeof(ArenaRuntime).GetField("EditorTestSaveKey",Hidden).SetValue(r,Slot);host.SetActive(true);return r;
        }
        ArenaRuntime runtime;Scene previous,village;GameObject[] old;bool[] active;
        int frames;int originalQuality=-1;
        ProfilerRecorder triangles, draws, setPass;
        static string Number(double n)=>n.ToString("F3",System.Globalization.CultureInfo.InvariantCulture);
        // Retain names only. A test holding UnityEngine.Objects across the unload would bias the observation.
        static (string[] tiles,string[] originals,string[] variants) Residency(string label)
        {
            var variants=new List<Texture2D>();var originals=new List<Texture2D>();
            foreach(var texture in Resources.FindObjectsOfTypeAll<Texture2D>())
            {
                var path=AssetDatabase.GetAssetPath(texture);
                if(path.Contains("/OpenWorldPilot/ImmergruenMeadow/"))variants.Add(texture);
                else if(path.Contains("/PrivateArt/Immergruen/Baked/")&&path.EndsWith("_ground.png"))originals.Add(texture);
            }
            string Describe(List<Texture2D> a)=>string.Join(",",a.GroupBy(t=>t.format.ToString()).OrderBy(g=>g.Key).Select(g=>g.Key+":"+g.Count()));
            long V(List<Texture2D> a)=>a.Sum(t=>Profiler.GetRuntimeMemorySizeLong(t));
            TestContext.WriteLine("CITYRES "+label+" variantCount="+variants.Count+" variantBytes="+V(variants)+" variantFormats="+Describe(variants)+" originalCount="+originals.Count+" originalBytes="+V(originals)+" originalFormats="+Describe(originals)+" totalTextureBytes="+Texture.currentTextureMemory+" unityAllocated="+Profiler.GetTotalAllocatedMemoryLong());
            const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic;
            var cache=(Dictionary<string,GameObject>)typeof(PassiveArtVisuals).GetField("PrefabCache",flags).GetValue(null);
            var adapters=(Dictionary<Material,Material>)typeof(PassiveArtVisuals).GetField("PipelineAdapters",flags).GetValue(null);
            var keys=cache.Where(p=>p.Value!=null&&p.Key.StartsWith("Immergruen/Tile_",StringComparison.Ordinal))
                .Select(p=>p.Key).OrderBy(k=>k,StringComparer.Ordinal).ToArray();
            string[] Paths(List<Texture2D> textures)=>textures.Select(t=>AssetDatabase.GetAssetPath(t))
                .OrderBy(k=>k,StringComparer.Ordinal).ToArray();
            int adapterRefs=adapters.Count(p=>p.Value!=null&&p.Value.mainTexture is Texture2D texture&&originals.Contains(texture));
            TestContext.WriteLine("CITYCACHE878 "+label+" tiles="+keys.Length+" prefabs="+cache.Count+
                " adapters="+adapters.Count+" groundAdapters="+adapterRefs);
            var groups=Resources.FindObjectsOfTypeAll<Texture2D>().GroupBy(t=>
            {
                string path=AssetDatabase.GetAssetPath(t);
                if(string.IsNullOrEmpty(path))return "runtime";
                return string.Join("/",path.Split('/').Take(3));
            }).Select(g=>new{key=g.Key,count=g.Count(),bytes=g.Sum(t=>Profiler.GetRuntimeMemorySizeLong(t))})
                .OrderByDescending(g=>g.bytes).ThenBy(g=>g.key,StringComparer.Ordinal).Take(12);
            foreach(var group in groups)TestContext.WriteLine("CITYTEX878 "+label+" "+group.key+" count="+group.count+" bytes="+group.bytes);
            return (keys,Paths(originals),Paths(variants));
        }
        IEnumerator MeasureGrounds(string place,MeshRenderer[] grounds,float yaw)
        {
            Assert.Greater(grounds.Length,0);
            var camera=(Camera)Read(runtime,"_camera");var rig=camera.GetComponent<ArenaCameraRig>();Assert.IsNotNull(rig);
            var blocks=new MaterialPropertyBlock[grounds.Length];
            for(int i=0;i<grounds.Length;i++){blocks[i]=new MaterialPropertyBlock();grounds[i].GetPropertyBlock(blocks[i]);Assert.IsNotNull(blocks[i].GetTexture("_BaseMap"));}
            bool enabled=rig.enabled;var previousPosition=camera.transform.position;var previousRotation=camera.transform.rotation;var prior=camera.targetTexture;
            var priorRect=camera.rect;float priorAspect=camera.aspect;
            var target=RenderTexture.GetTemporary(960,540,24);var hero=Hero(runtime);
            Quaternion fixedRotation=Quaternion.Euler(18,yaw,0);
            Vector3 offset=Vector3.up*.6f-fixedRotation*Vector3.forward*7f,fixedPosition=hero.position+offset;
            try
            {
                rig.enabled=false;camera.targetTexture=target;camera.rect=new Rect(0,0,1,1);camera.aspect=960f/540f;
                camera.transform.SetPositionAndRotation(fixedPosition,fixedRotation);
                TestContext.WriteLine("CITYPOSE "+place+" hero="+hero.position+" eye="+fixedPosition+" yaw="+yaw+" quality="+QualitySettings.GetQualityLevel()+" lod="+QualitySettings.lodBias+" pipeline="+GraphicsSettings.currentRenderPipeline.name+" camera="+camera.name+" tiles="+grounds.Length+" target=960x540");
                Assert.AreEqual(2,QualitySettings.GetQualityLevel());Assert.AreEqual(.7f,QualitySettings.lodBias,.02f);
                Residency(place+"_before_render");
                // Same live scene, same texture residency and pose. Change only ground property blocks.
                foreach(var mode in new[]{"originalA","green","originalB"})
                {
                    for(int i=0;i<grounds.Length;i++)grounds[i].SetPropertyBlock(mode=="green"?blocks[i]:null);
                    yield return new WaitForSecondsRealtime(.8f);
                    var times=new List<float>();long maxTri=0,maxDraw=0,maxSet=0;int vt=0,vd=0,vs=0;
                    for(int i=0;i<24;i++)
                    {
                        yield return null;
                        Assert.Less(Vector3.Distance(camera.transform.position,fixedPosition),.03f);
                        Assert.Less(Quaternion.Angle(camera.transform.rotation,fixedRotation),.1f);
                        Assert.AreNotEqual(0,camera.cullingMask);
                        times.Add(Time.unscaledDeltaTime*1000f);
                        if(triangles.Valid&&triangles.LastValue>0){vt++;maxTri=Math.Max(maxTri,triangles.LastValue);}
                        if(draws.Valid&&draws.LastValue>0){vd++;maxDraw=Math.Max(maxDraw,draws.LastValue);}
                        if(setPass.Valid&&setPass.LastValue>0){vs++;maxSet=Math.Max(maxSet,setPass.LastValue);}
                    }
                    times.Sort();float Q(double n)=>times[Math.Max(0,(int)Math.Ceiling(n*times.Count)-1)];
                    TestContext.WriteLine("CITYPERF "+place+" "+mode+" p50ms="+Number(Q(.5))+" p95ms="+Number(Q(.95))+" p99ms="+Number(Q(.99))+" tri="+maxTri+" draw="+maxDraw+" setpass="+maxSet+" validTri="+vt+" validDraw="+vd+" validSetpass="+vs+" samples="+times.Count);
                    Assert.Greater(vt,0,"actual triangle counter available");Assert.Greater(vd,0,"actual draw counter available");
                }
            }
            finally
            {
                for(int i=0;i<grounds.Length;i++)if(grounds[i]!=null)grounds[i].SetPropertyBlock(blocks[i]);
                camera.targetTexture=prior;camera.rect=priorRect;camera.aspect=priorAspect;camera.transform.SetPositionAndRotation(previousPosition,previousRotation);rig.enabled=enabled;rig.SnapToTarget();
                RenderTexture.ReleaseTemporary(target);
            }
        }
        IEnumerator Until(Func<bool> done,float seconds,string phase,bool observeCamera=true)
        {
            float end=Time.realtimeSinceStartup+seconds;
            while(!done()&&Time.realtimeSinceStartup<end)
            {
                if(observeCamera&&runtime!=null&&Read(runtime,"_camera") is Camera c){Assert.AreNotEqual(0,c.cullingMask,"no blackout "+phase);frames++;}
                yield return null;
            }
            Assert.IsTrue(done(),phase);
            if(runtime!=null)Assert.IsFalse((bool)Read(runtime,"_storageFault"),"no storage fault "+phase);
        }
        IEnumerator ColdRestart()
        {
            runtime.ScriptMove((0,0));yield return new WaitForSeconds(.3f);
            Object.DestroyImmediate(runtime.gameObject);runtime=null;
            yield return Until(()=>!SceneManager.GetSceneByPath(Zone).isLoaded,120,"cold scene unload",false);
            Assert.IsTrue(SceneManager.SetActiveScene(previous));
            yield return SceneManager.UnloadSceneAsync(village);
            village=SceneManager.CreateScene("AshenEntry");runtime=Open(village);yield return null;
        }
        [UnityTearDown]
        public IEnumerator Clean()
        {
            if(originalQuality>=0)QualitySettings.SetQualityLevel(originalQuality,true);
            if(triangles.Valid)triangles.Dispose();if(draws.Valid)draws.Dispose();if(setPass.Valid)setPass.Dispose();
            if(runtime!=null){runtime.ScriptMove(null);Object.DestroyImmediate(runtime.gameObject);}
            for(int i=0;i<600&&SceneManager.GetSceneByPath(Zone).isLoaded;i++)yield return null;
            var zone=SceneManager.GetSceneByPath(Zone);
            if(zone.IsValid()&&zone.isLoaded&&SceneManager.sceneCount>1)yield return SceneManager.UnloadSceneAsync(zone);
            if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);
            if(village.IsValid()&&village.isLoaded&&SceneManager.sceneCount>1)yield return SceneManager.UnloadSceneAsync(village);
            if(old!=null)for(int i=0;i<old.Length;i++)if(old[i]!=null)old[i].SetActive(active[i]);
            qaSlot.Release();
        }
        void CityPose()
        {
            var p=OpenWorldPilotProjection.Capture(Game(runtime));
            Assert.AreEqual(OpenWorldPilotProjection.Space.CityTransit,p.Location);Assert.IsTrue(p.HasWorldPose);
            var surface=(OpenWorldPilotCitySurface)Read(runtime,"_pilotCitySurface");Assert.IsNotNull(surface);
            var actor=Hero(runtime);
            var world=actor.position;
            Assert.LessOrEqual(Vector3.Distance(world,surface.WorldFromLocal(actor.localPosition)),.0005f);
            Assert.AreEqual(p.WorldXmm*.001f,world.x,.15f);Assert.AreEqual(p.WorldZmm*.001f,world.z,.15f);
            Assert.IsTrue(surface.TryGround(world.x,world.z,out float actualGround));
            Assert.AreEqual(actualGround+1.05f,actor.localPosition.y,.12f,"actual corridor ray and hero feet");
            Assert.AreEqual(actualGround+surface.Origin.y+1.05f,world.y,.12f,"exterior ground and submitted actor");
            Assert.AreNotEqual(0,((Camera)Read(runtime,"_camera")).cullingMask);
            Assert.IsTrue(((Canvas)Read(runtime,"_hudCanvas")).enabled);
        }
        void CaptureApproach()
        {
            var surface=(OpenWorldPilotCitySurface)Read(runtime,"_pilotCitySurface");
            var preview=(Transform)typeof(OpenWorldPilotCitySurface).GetField("_previewRoot",Hidden).GetValue(surface);
            Assert.IsNotNull(preview);Assert.Greater(preview.GetComponentsInChildren<MeshRenderer>().Length,2,"original visible private city tile art at the approach");
            var grounds=preview.GetComponentsInChildren<MeshRenderer>().Where(r=>r.gameObject.name=="Ground"&&r.gameObject.activeInHierarchy).ToArray();
            Assert.Greater(grounds.Length,0,"actual approach terrain");
            foreach(var renderer in grounds)
            {
                var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);
                var texture=block.GetTexture("_BaseMap") as Texture2D;
                Assert.IsNotNull(texture,"approach has identical city meadow variant");
                StringAssert.Contains("/OpenWorldPilot/ImmergruenMeadow/",AssetDatabase.GetAssetPath(texture));
                Assert.AreNotSame(renderer.sharedMaterial.GetTexture("_BaseMap"),texture);
            }
            TestContext.WriteLine("ACTUAL_MEADOW_APPROACH_TILES="+grounds.Length);
            var camera=(Camera)Read(runtime,"_camera");
            var planes=GeometryUtility.CalculateFrustumPlanes(camera);
            long triangles=0;int renderers=0;
            var countWithLod=typeof(Mesh).GetMethod("GetIndexCount",new[]{typeof(int),typeof(int)});
            foreach(var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if(!renderer.enabled||!renderer.gameObject.activeInHierarchy||!GeometryUtility.TestPlanesAABB(planes,renderer.bounds))continue;
                var filter=renderer.GetComponent<MeshFilter>();if(filter==null||filter.sharedMesh==null)continue;var m=filter.sharedMesh;renderers++;
                int lod=Mathf.Clamp(renderer.forceMeshLod,0,Math.Max(0,m.lodCount-1));
                for(int i=0;i<m.subMeshCount;i++)
                    triangles+=(long)(countWithLod==null?m.GetIndexCount(i):Convert.ToUInt32(countWithLod.Invoke(m,new object[]{i,lod})))/3;
            }
            TestContext.WriteLine("ACTUAL_CITY_APPROACH_RENDERERS "+renderers+" meshTriangles="+triangles+" explicitLod="+(countWithLod!=null));
            RenderTexture prior=camera.targetTexture,oldRt=RenderTexture.active,target=RenderTexture.GetTemporary(960,540,24);
            var pixels=new Texture2D(960,540,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=target;camera.Render();RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,960,540),0,0);pixels.Apply();
                string path=Path.Combine(Application.temporaryCachePath,"actual_road_city_meadow_perf_connector_native.png");File.WriteAllBytes(path,pixels.EncodeToPNG());TestContext.WriteLine("ACTUAL_CITY_CONNECTOR_FRAME "+path);
            }
            finally{camera.targetTexture=prior;RenderTexture.active=oldRt;RenderTexture.ReleaseTemporary(target);Object.Destroy(pixels);}
        }
        IEnumerator CrossCity(bool returning)
        {
            var g=Game(runtime);Assert.IsTrue(g.Progression.PilotCityTransit.HasValue);
            var start=g.Progression.PilotCityTransit.Value;Assert.AreEqual(returning,start.Returning);
            ulong sourceTick=g.CurrentTick;long sx=g.PlayerXmm,sz=g.PlayerZmm;
            // Both source maps' local +Z is the appropriate direction: city is rotated 180 degrees in world space.
            runtime.ScriptMove((0,10000));
            yield return Until(()=>g.Progression.PilotCityTransit.Value.DistanceMm>=70000,100,"actual walked city-corridor midpoint");
            runtime.ScriptMove((0,0));yield return new WaitForSeconds(.3f);
            CityPose();var d=g.Progression.PilotCityTransit.Value.DistanceMm;
            Assert.AreEqual(sourceTick,g.CurrentTick);Assert.AreEqual(sx,g.PlayerXmm);Assert.AreEqual(sz,g.PlayerZmm);
            Assert.IsNull(g.TryTraversePassage(),"no original passage bypass");
            yield return ColdRestart();g=Game(runtime);Assert.IsTrue(g.Progression.PilotCityTransit.HasValue);
            yield return Until(()=>Read(runtime,"_pilotCitySurface")!=null,60,"cold city corridor surface",false);
            yield return null;CityPose();
            Assert.AreEqual(d,g.Progression.PilotCityTransit.Value.DistanceMm);Assert.AreEqual(sourceTick,g.CurrentTick);
            runtime.ScriptMove((0,10000));
            if(!returning)
            {
                yield return Until(()=>g.Progression.PilotCityTransit.Value.DistanceMm>=165000,100,"actual approach tiles");
                runtime.ScriptMove((0,0));yield return new WaitForSeconds(.2f);CityPose();
                var surf=(OpenWorldPilotCitySurface)Read(runtime,"_pilotCitySurface");
                var preview=(Transform)typeof(OpenWorldPilotCitySurface).GetField("_previewRoot",Hidden).GetValue(surf);
                Assert.IsNotNull(preview);
                yield return MeasureGrounds("seam",preview.GetComponentsInChildren<MeshRenderer>().Where(r=>r.gameObject.name=="Ground"&&r.gameObject.activeInHierarchy).ToArray(),0);
                CaptureApproach();
                runtime.ScriptMove((0,10000));
            }
            yield return Until(()=>!Game(runtime).Progression.PilotCityTransit.HasValue,120,"actual original city/road endpoint");
            runtime.ScriptMove((0,0));yield return null;var next=Game(runtime);
            Assert.AreNotSame(g,next);Assert.IsTrue(next.InJourney);Assert.AreEqual(!returning,next.InImmergruen);
            Assert.AreEqual(returning?0:37250,next.PlayerXmm);
            Assert.AreEqual(returning?115000:185250,next.PlayerZmm);
            Assert.IsTrue(next.Progression.Freight.Reported&&next.Progression.Woodland.ReachedAschenzoll);
            Assert.AreNotEqual(0,((Camera)Read(runtime,"_camera")).cullingMask);
            Assert.IsTrue(((Canvas)Read(runtime,"_hudCanvas")).enabled);
        }
        [UnityTest,Timeout(1200000)]
        public IEnumerator MatchedMediumViewsAndSettledReturnTextureResidency()
        {
            Assert.AreEqual("OuroborosCollective",Application.companyName);
            originalQuality=QualitySettings.GetQualityLevel();QualitySettings.SetQualityLevel(2,true);
            triangles=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count",1);
            draws=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",1);
            setPass=ProfilerRecorder.StartNew(ProfilerCategory.Render,"SetPass Calls Count",1);
            Assert.IsNotNull(Resources.Load<TextAsset>(OpenWorldPilotCitySurface.Asset));
            var source=AssetDatabase.LoadAssetAtPath<TextAsset>(Fixture+"actual-original-road-city-gate.txt");Assert.IsNotNull(source);
            previous=SceneManager.GetActiveScene();old=previous.GetRootGameObjects().Where(r=>r.GetComponent<ArenaRuntime>()!=null||r.GetComponentsInChildren<Camera>(true).Length!=0||r.GetComponentsInChildren<Light>(true).Length!=0||r.GetComponentsInChildren<Renderer>(true).Length!=0).ToArray();
            active=old.Select(r=>r.activeSelf).ToArray();foreach(var r in old)r.SetActive(false);
            qaSlot.Acquire(Slot);PlayerPrefs.SetString(Slot,source.text);PlayerPrefs.Save();
            village=SceneManager.CreateScene("AshenEntry");runtime=Open(village);yield return null;
            var g=Game(runtime);Assert.IsTrue(g.InJourney&&!g.InImmergruen&&g.Progression.Freight.Reported);
            var initial=Residency("initial_road");
            yield return Until(()=>g.Progression.PilotCityTransit.HasValue,50,"true original road-city gate");
            yield return CrossCity(false);
            g=Game(runtime);Assert.IsTrue(g.InImmergruen&&g.Progression.Journey.CityMapHash==ImmergruenLayout.PublishedMapHash);
            var city=GameObject.Find("Immergruen_City");Assert.IsNotNull(city);
            var cityGrounds=city.GetComponentsInChildren<MeshRenderer>().Where(r=>r.gameObject.name=="Ground"&&r.gameObject.activeInHierarchy).ToArray();
            Assert.Greater(cityGrounds.Length,0);
            foreach(var renderer in cityGrounds)
            {
                var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);
                var texture=block.GetTexture("_BaseMap") as Texture2D;
                Assert.IsNotNull(texture,"actual arrived city retains variant");
                StringAssert.Contains("/OpenWorldPilot/ImmergruenMeadow/",AssetDatabase.GetAssetPath(texture));
            }
            TestContext.WriteLine("ACTUAL_MEADOW_ARRIVAL_TILES="+cityGrounds.Length);
            yield return MeasureGrounds("city_gate_toward_city",cityGrounds,180);
            ulong citySeed=g.Progression.Journey.CitySeed;
            runtime.ScriptMove((0,-10000));yield return Until(()=>g.Progression.PilotCityTransit.HasValue,30,"actual original city return gate");
            runtime.ScriptMove((0,0));yield return CrossCity(true);
            g=Game(runtime);Assert.IsFalse(g.InImmergruen);Assert.AreEqual(citySeed,g.Progression.Journey.CitySeed);
            Assert.IsNull(GameObject.Find("Immergruen_City"));
            Residency("immediate_return_road");
            yield return new WaitForSecondsRealtime(21f);
            Residency("settled_return_road");
            // Explicit test-only unload, separately logged, distinguishes residual cache from live objects.
            yield return Resources.UnloadUnusedAssets();yield return null;
            var after=Residency("after_explicit_test_unload");
            // Compare against the actual road baseline, including assets held by other loaded scenes.
            CollectionAssert.IsSubsetOf(after.tiles,initial.tiles,"The prefab cache pins departed Immergruen tiles");
            CollectionAssert.IsSubsetOf(after.originals,initial.originals,"Original city grounds remain after test unload");
            CollectionAssert.IsSubsetOf(after.variants,initial.variants,"Meadow grounds remain after test unload");
            TestContext.WriteLine("NATIVE_CITY_CIRCUIT_PASS nonzero_camera_frames="+frames+" exact_source_checkpoint_and_both_cold_reloads=true");
        }
    }
}
#endif
