#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Unity.Profiling;
using UnityEditor;
using NUnit.Framework;
using AreArpg.Core;
using AreArpg.UnityClient;
using Object=UnityEngine.Object;

namespace AreArpg.PlayMode.Tests
{
    public sealed class OpenWorldHiddenFjordBudgetTests
    {
        const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        const string Slot="ARE_OPENWORLD_PILOT_QA_HIDDEN_FJORD_BUDGET_20261225";
        const string Folder="Assets/Tests/PlayMode/HiddenFjordFixture/";
        const int AuditLayer=27;
        static object Read(ArenaRuntime r,string field)=>typeof(ArenaRuntime).GetField(field,Hidden).GetValue(r);
        static ArenaSimulation Game(ArenaRuntime r)=>(ArenaSimulation)Read(r,"_game");
        static Transform Hero(ArenaRuntime r)=>(Transform)Read(r,"_hero");
        ArenaRuntime runtime;Scene previous,w;GameObject[] old;bool[] active;
        float oldScale;int oldQuality=-1,ticks,bodyChecks,frames,valid;
        long maxTriangles,maxDraw,maxPass;string peak;
        ProfilerRecorder tri,draw,passes;RenderTexture target;
        ArenaRuntime Open(Scene scene)
        {
            SceneManager.SetActiveScene(scene);var host=new GameObject("ARE actual hidden Fjord budget runtime");host.SetActive(false);
            var r=host.AddComponent<ArenaRuntime>();typeof(ArenaRuntime).GetField("EditorTestSaveKey",Hidden).SetValue(r,Slot);host.SetActive(true);return r;
        }
        void BindTarget()
        {
            var c=(Camera)Read(runtime,"_camera");c.targetTexture=target;c.rect=new Rect(0,0,1,1);c.aspect=960f/540f;
        }
        OpenWorldPilotHiddenFjordSurface Surface()=>(OpenWorldPilotHiddenFjordSurface)Read(runtime,"_pilotHiddenFjordSurface");
        void MakeAudit()
        {
            var s=Surface();Assert.IsNotNull(s);int count=0;
            foreach(var r in s.Root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(!(r.name.StartsWith("Owned ")||r.name.StartsWith("Local source ")||r.name.StartsWith("Terrain-conforming foundation")))continue;
                var m=r.GetComponent<MeshFilter>().sharedMesh;Assert.IsNotNull(m);
                var go=new GameObject("Independent QA source triangle body audit");go.transform.SetParent(r.transform,false);go.layer=AuditLayer;go.AddComponent<MeshCollider>().sharedMesh=m;count++;
            }
            Assert.AreEqual(43,count,"all independent source bodies");Physics.SyncTransforms();
        }
        void Pose(bool body=true)
        {
            var game=Game(runtime);var p=OpenWorldPilotProjection.Capture(game);
            Assert.AreEqual(OpenWorldPilotProjection.Space.HiddenFjordTechnical,p.Location);Assert.IsTrue(p.HasWorldPose);
            var h=Hero(runtime).position;Assert.AreEqual(p.WorldXmm*.001f,h.x,.06f);Assert.AreEqual(p.WorldZmm*.001f,h.z,.06f);
            var c=(Camera)Read(runtime,"_camera");Assert.AreNotEqual(0,c.cullingMask,"no black frame");
            Assert.IsFalse((bool)Read(runtime,"_storageFault"));
            if(p.WorldXmm<=OpenWorldPilotHiddenFjordLayout.EntryX)
            {
                Assert.IsTrue(Surface().TryGround(h.x,h.z,out float y));Assert.AreEqual(y+1.05f,h.y,.03f);
                Assert.AreEqual(p.WorldYmm*.001f,y,.18f,"actual terrain and Core projection");
            }
            if(body)
            {
                var foot=h-Vector3.up*1.05f;
                var blocks=Physics.OverlapCapsule(foot+Vector3.up*.46f,foot+Vector3.up*1.65f,.45f,1<<AuditLayer,QueryTriggerInteraction.Ignore);
                Assert.AreEqual(0,blocks.Length,"actual source body obstruction at "+h+" "+string.Join(",",blocks.Select(b=>b.transform.parent.name)));
                bodyChecks++;
            }
        }
        void Frame()
        {
            Pose(false);Assert.IsNull(WorldHorizonSite.For(Game(runtime)),"hidden Fjord must not borrow the original castle skyline");
            var horizon=runtime.transform.Find("Weltferne");
            if(horizon!=null)Assert.IsNull(horizon.GetComponent<MeshFilter>().sharedMesh,"old horizon plate released");
            var lights=Surface().Root.GetComponentsInChildren<Light>(true);Assert.AreEqual(2,lights.Length,"bounded warm practicals");
            Assert.IsTrue(lights.All(l=>l.shadows==LightShadows.None&&l.range<=9f),"mobile light budget");
            var c=(Camera)Read(runtime,"_camera");var h=Hero(runtime).position;var view=c.WorldToViewportPoint(h);
            Assert.IsTrue(view.z>0&&view.x>=.03f&&view.x<=.97f&&view.y>=.03f&&view.y<=.97f,"hero not visible in actual view "+h+" cam="+c.transform.position);
            Assert.IsFalse(Physics.CheckSphere(c.transform.position,.12f,1<<AuditLayer,QueryTriggerInteraction.Ignore),"actual camera not inside source geometry");
            var ray=h-c.transform.position;float len=ray.magnitude;
            Assert.IsFalse(Physics.Raycast(c.transform.position,ray.normalized,out var hit,Mathf.Max(0,len-.35f),1<<AuditLayer,QueryTriggerInteraction.Ignore),"source mesh occludes hero "+h+" cam="+c.transform.position+(hit.collider!=null?" "+hit.collider.transform.parent.name:""));
            frames++;
            if(tri.Valid&&tri.LastValue>0){valid++;if(tri.LastValue>maxTriangles){maxTriangles=tri.LastValue;peak=h+" cam="+c.transform.position;}}
            if(draw.Valid)maxDraw=Math.Max(maxDraw,draw.LastValue);if(passes.Valid)maxPass=Math.Max(maxPass,passes.LastValue);
        }
        void Tick(long x,long z)
        {
            runtime.ScriptMove((x,z));typeof(ArenaRuntime).GetField("_pilotHiddenFjordAccumulator",Hidden).SetValue(runtime,.1f);
            Assert.IsTrue((bool)typeof(ArenaRuntime).GetMethod("PollPilotHiddenFjord",Hidden).Invoke(runtime,null));
            if(Game(runtime).Progression.PilotHiddenFjordVisit.HasValue){((ArenaCameraRig)Read(runtime,"_cameraRig")).AdvancePresentation(.1f);Pose();}
            ticks++;
        }
        IEnumerator Walk(string[] rows,bool reverse)
        {
            if(reverse)Array.Reverse(rows);
            foreach(string row in rows)
            {
                var f=row.Split('|');long x=long.Parse(f[0],CultureInfo.InvariantCulture),z=long.Parse(f[1],CultureInfo.InvariantCulture);int cap=0;
                while(true)
                {
                    var q=Game(runtime).Progression.PilotHiddenFjordVisit.Value;long dx=x-q.WorldXmm,dz=z-q.WorldZmm;
                    if(Math.Abs(dx)<=340&&Math.Abs(dz)<=340)break;
                    Assert.Less(++cap,400,"actual physical route "+row);
                    Tick(dx,dz);
                    if(ticks%4==0){runtime.ScriptMove((0,0));yield return null;Frame();}
                }
            }
        }
        IEnumerator Measure(string place)
        {
            runtime.ScriptMove((0,0));var rig=(ArenaCameraRig)Read(runtime,"_cameraRig");long prior=maxTriangles;
            foreach(int direction in new[]{1,-1})
            {
                for(int i=0;i<12;i++)
                {
                    rig.Orbit(new Vector2(direction*4f,0));rig.AdvancePresentation(.1f);yield return null;Frame();
                }
            }
            var priorTarget=RenderTexture.active;var shot=new Texture2D(960,540,TextureFormat.RGB24,false);
            try
            {
                RenderTexture.active=target;shot.ReadPixels(new Rect(0,0,960,540),0,0);shot.Apply(false);
                var file=Path.GetFullPath(Path.Combine(Application.temporaryCachePath,"hidden_fjord_native_"+place+".png"));
                File.WriteAllBytes(file,shot.EncodeToPNG());TestContext.WriteLine("FJORD_NATIVE_IMAGE "+place+" bytes="+new FileInfo(file).Length+" max="+maxTriangles);
            }
            finally{RenderTexture.active=priorTarget;Object.DestroyImmediate(shot);}
            Assert.LessOrEqual(maxTriangles,2530000L,"actual rendered frame triangle ceiling");
        }
        IEnumerator ColdRestart()
        {
            runtime.ScriptMove((0,0));typeof(ArenaRuntime).GetMethod("SaveCharacter",Hidden,null,Type.EmptyTypes,null).Invoke(runtime,null);
            Object.DestroyImmediate(runtime.gameObject);runtime=null;yield return null;
            SceneManager.SetActiveScene(previous);yield return SceneManager.UnloadSceneAsync(w);
            w=SceneManager.CreateScene("AshenEntry");runtime=Open(w);yield return null;BindTarget();MakeAudit();Pose();
        }
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale=oldScale;if(oldQuality>=0)QualitySettings.SetQualityLevel(oldQuality,true);
            if(tri.Valid)tri.Dispose();if(draw.Valid)draw.Dispose();if(passes.Valid)passes.Dispose();
            if(runtime!=null){runtime.ScriptMove(null);Object.DestroyImmediate(runtime.gameObject);}
            if(target!=null)RenderTexture.ReleaseTemporary(target);
            if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);
            if(w.IsValid()&&w.isLoaded&&SceneManager.sceneCount>1)yield return SceneManager.UnloadSceneAsync(w);
            if(old!=null)for(int i=0;i<old.Length;i++)if(old[i]!=null)old[i].SetActive(active[i]);
            foreach(var k in new[]{Slot,Slot+"_backup",Slot+"_regional_v1",Slot+"_regional_v1_backup"})PlayerPrefs.DeleteKey(k);PlayerPrefs.Save();
        }
        [UnityTest,Timeout(900000)]
        public IEnumerator GenuineWalkAllFjordSitesChecksBodyCameraAndFrameBudget()
        {
            Assert.AreEqual("OuroborosCollective",Application.companyName);
            var source=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"actual-station-seam.txt");Assert.IsNotNull(source);
            oldScale=Time.timeScale;Time.timeScale=0;oldQuality=QualitySettings.GetQualityLevel();QualitySettings.SetQualityLevel(2,true);
            tri=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count",1);draw=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",1);passes=ProfilerRecorder.StartNew(ProfilerCategory.Render,"SetPass Calls Count",1);
            target=RenderTexture.GetTemporary(960,540,24);previous=SceneManager.GetActiveScene();
            old=previous.GetRootGameObjects().Where(r=>r.GetComponent<ArenaRuntime>()!=null||r.GetComponentsInChildren<Camera>(true).Length!=0||r.GetComponentsInChildren<Light>(true).Length!=0||r.GetComponentsInChildren<Renderer>(true).Length!=0).ToArray();
            active=old.Select(r=>r.activeSelf).ToArray();foreach(var r in old)r.SetActive(false);
            Assert.IsFalse(PlayerPrefs.HasKey(Slot));PlayerPrefs.SetString(Slot,source.text.Trim());PlayerPrefs.Save();
            w=SceneManager.CreateScene("AshenEntry");runtime=Open(w);yield return null;BindTarget();
            var game=Game(runtime);Assert.IsTrue(game.InAschenzoll&&game.Progression.HeardAlchemistCurfewHint);
            Assert.IsFalse(game.Progression.PilotHiddenFjordVisit.HasValue);long sourceX=game.PlayerXmm,sourceZ=game.PlayerZmm;ulong sourceTick=game.CurrentTick;
            var begin=typeof(ArenaSimulation).GetMethod("TryBeginPilotHiddenFjordTechnicalVisit",Hidden);
            Assert.IsTrue((bool)begin.Invoke(game,null));yield return null;MakeAudit();Pose();yield return Measure("fissure_entry");
            foreach(string place in new[]{"courtyard","west_shore_look","north_house_view","south_house_view"})
            {
                var route=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+place+".txt");Assert.IsNotNull(route);
                var rows=route.text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
                yield return Walk(rows.ToArray(),false);
                var at=Game(runtime).Progression.PilotHiddenFjordVisit.Value;
                yield return Measure(place);yield return ColdRestart();
                var resumed=Game(runtime).Progression.PilotHiddenFjordVisit.Value;
                Assert.AreEqual(at.WorldXmm,resumed.WorldXmm);Assert.AreEqual(at.WorldZmm,resumed.WorldZmm);
                yield return Walk(rows.ToArray(),true);
            }
            for(int i=0;i<20&&Game(runtime).Progression.PilotHiddenFjordVisit.HasValue;i++)Tick(10000,0);
            game=Game(runtime);Assert.IsFalse(game.Progression.PilotHiddenFjordVisit.HasValue,"return same original station only");
            Assert.AreEqual(sourceX,game.PlayerXmm);Assert.AreEqual(sourceZ,game.PlayerZmm);Assert.AreEqual(sourceTick,game.CurrentTick);
            Assert.IsTrue(game.Progression.HeardAlchemistCurfewHint);Assert.IsFalse((bool)Read(runtime,"_storageFault"));Assert.Greater(valid,0,"actual renderer evidence");
            Assert.LessOrEqual(maxTriangles,2530000L,"observed actual frame budget");
            TestContext.WriteLine("HIDDEN_FJORD_NATIVE_BUDGET_PASS ticks="+ticks+" bodyChecks="+bodyChecks+" frames="+frames+" validTriangles="+valid+" maxTriangles="+maxTriangles+" maxDraws="+maxDraw+" maxSetPass="+maxPass+" peak="+peak);
        }
    }
}
#endif
