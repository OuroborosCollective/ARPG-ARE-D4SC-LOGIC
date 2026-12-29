#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.IO;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEditor;
using Object=UnityEngine.Object;

namespace AreArpg.PlayMode.Tests
{
    public sealed class OpenWorldHubOnlySouthRuntimeTests
    {
        readonly PilotQaSaveSlot qaSlot=new PilotQaSaveSlot();
        const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        const string Zone="Assets/PrivateArt/Ressourcenland/Ressourcenland_Wildwood.unity";
        const string Slot="ARE_OPENWORLD_PILOT_QA_native_hubonly_south_20261225_a1";
        const string Fixture="Assets/Tests/PlayMode/OpenWorldSouthFixture/";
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
        int frames;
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
        void Pose(OpenWorldPilotProjection.Space expected,bool localStation=false)
        {
            var p=OpenWorldPilotProjection.Capture(Game(runtime));Assert.AreEqual(expected,p.Location);Assert.IsTrue(p.HasWorldPose);
            var actor=Hero(runtime);
            var q=actor.position;
            if(localStation)
            {
                var native=actor.localPosition;
                var world=new Vector3(558f-native.z,27.769254f+native.y,-433f+native.x);
                Assert.LessOrEqual(Vector3.Distance(q,world),.00025f,"Original local chart must agree with the submitted pose");
            }
            Assert.AreEqual(p.WorldXmm*.001f,q.x,.15f,"actual global hero X");Assert.AreEqual(p.WorldZmm*.001f,q.z,.15f,"actual global hero Z");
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
        IEnumerator WalkNorth()
        {
            var path=AssetDatabase.LoadAssetAtPath<TextAsset>(Fixture+"south-route.txt");Assert.IsNotNull(path);
            int steps=0;long startX=Land(runtime).Xmm,startZ=Land(runtime).Zmm;var step=typeof(ArenaRuntime).GetMethod("StepResourceLand",Hidden);
            foreach(string row in path.text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries))
            {
                var fields=row.Split('\t');long tx=long.Parse(fields[0]),tz=long.Parse(fields[1]);int cap=0;
                while(true)
                {
                    var land=Land(runtime);long dx=tx-land.Xmm,dz=tz-land.Zmm;double length=Math.Sqrt((double)dx*dx+(double)dz*dz);
                    if(length<=80)break;
                    Assert.Less(++cap,2500,"actual pinned path cap");long scale=Math.Max(1L,Math.Max(Math.Abs(dx),Math.Abs(dz)));
                    long speed=(long)(Math.Min(620.0,length)*10000.0/ArenaSimulation.PlayerSpeedMmPerTick);
                    // The pinned original Core path uses the genuine MoveEncounterPlayer method
                    // with a fractional final step to each waypoint; no position fields are assigned.
                    Assert.IsTrue(land.MoveEncounterPlayer(dx*10000/scale,dz*10000/scale,speed,false),"original fixed movement");
                    if(++steps%40==0){step.Invoke(runtime,new object[]{0L,0L});yield return null;}
                }
            }
            step.Invoke(runtime,new object[]{0L,0L});yield return new WaitForSeconds(.3f);
            long totalX=Land(runtime).Xmm-startX,totalZ=Land(runtime).Zmm-startZ;
            int least=(int)Math.Floor(Math.Sqrt((double)totalX*totalX+(double)totalZ*totalZ)/ArenaSimulation.PlayerSpeedMmPerTick);
            Assert.GreaterOrEqual(steps,least,"at least the physically required fixed movement ticks");
            TestContext.WriteLine("ACTUAL_WILDWOOD_SOUTH_STEPS="+steps+" minimum="+least+" endpoint="+Land(runtime).Xmm+","+Land(runtime).Zmm);
        }
        [UnityTearDown]
        public IEnumerator Clean()
        {
            if(runtime!=null){runtime.ScriptMove(null);Object.DestroyImmediate(runtime.gameObject);}
            for(int i=0;i<600&&SceneManager.GetSceneByPath(Zone).isLoaded;i++)yield return null;
            var zone=SceneManager.GetSceneByPath(Zone);
            if(zone.IsValid()&&zone.isLoaded&&SceneManager.sceneCount>1)yield return SceneManager.UnloadSceneAsync(zone);
            if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);
            if(village.IsValid()&&village.isLoaded&&SceneManager.sceneCount>1)yield return SceneManager.UnloadSceneAsync(village);
            if(old!=null)for(int i=0;i<old.Length;i++)if(old[i]!=null)old[i].SetActive(active[i]);
            qaSlot.Release();
        }
        [UnityTest,Timeout(1200000)]
        public IEnumerator OriginalUnlockedSouthGateTravelsToFjordAndBack()
        {
            Assert.AreEqual("OuroborosCollective",Application.companyName);
            Assert.IsNotNull(Resources.Load<TextAsset>(OpenWorldPilotNorthSurface.SouthAsset));
            var source=AssetDatabase.LoadAssetAtPath<TextAsset>(Fixture+"actual-unlocked-village.txt");Assert.IsNotNull(source);
            previous=SceneManager.GetActiveScene();old=previous.GetRootGameObjects().Where(r=>r.GetComponent<ArenaRuntime>()!=null||r.GetComponentsInChildren<Camera>(true).Length!=0||r.GetComponentsInChildren<Light>(true).Length!=0||r.GetComponentsInChildren<Renderer>(true).Length!=0).ToArray();
            active=old.Select(r=>r.activeSelf).ToArray();foreach(var r in old)r.SetActive(false);
            qaSlot.Acquire(Slot);PlayerPrefs.SetString(Slot,source.text);PlayerPrefs.Save();
            village=SceneManager.CreateScene("AshenEntry");runtime=Open(village);yield return null;
            var g=Game(runtime);Assert.IsTrue(g.IsVillage&&g.Progression.Woodland.ReachedAschenzoll);Assert.IsFalse(g.Progression.Freight.Reported);
            TestContext.WriteLine("BOOT_VILLAGE "+g.PlayerXmm+","+g.PlayerZmm+" canDepart="+ResourceLandExpedition.CanDepart(g));
            if(!ResourceLandExpedition.CanDepart(g))
            {
                if(g.PlayerXmm<19500){runtime.ScriptMove((10000,0));yield return Until(()=>g.PlayerXmm>=19500,30,"actual village east");}
                if(g.PlayerXmm>20500){runtime.ScriptMove((-10000,0));yield return Until(()=>g.PlayerXmm<=20500,30,"actual village west");}
                if(g.PlayerZmm< -350){runtime.ScriptMove((0,10000));yield return Until(()=>g.PlayerZmm>=-350,30,"actual village north");}
                if(g.PlayerZmm>350){runtime.ScriptMove((0,-10000));yield return Until(()=>g.PlayerZmm<=350,30,"actual village south");}
                runtime.ScriptMove((0,0));yield return null;
            }
            Assert.IsTrue(ResourceLandExpedition.CanDepart(g),"original departure at "+g.PlayerXmm+","+g.PlayerZmm);
            Assert.IsTrue(Queue(runtime),"native original gate request available, sceneActive="+Read(runtime,"_sceneActive")+" storageFault="+Read(runtime,"_storageFault"));
            runtime.ScriptMove((10000,0));yield return Until(()=>Busy(runtime)||Land(runtime)!=null,100,"village bridge");
            runtime.ScriptMove((0,0));yield return Until(()=>!Busy(runtime)&&Land(runtime)!=null,180,"original Wildwood load");
            yield return WalkNorth();Assert.AreEqual(OpenWorldPilotGates.Gate.RotwellenFjordSouth,OpenWorldPilotGates.Nearby(g));
            Assert.IsTrue(Queue(runtime));Assert.IsTrue(g.Progression.PilotNorthTransit.HasValue);
            runtime.ScriptMove((0,-10000));
            yield return Until(()=>g.Progression.PilotNorthTransit.Value.DistanceMm>=70000,100,"real north intermediate");
            runtime.ScriptMove((0,0));yield return new WaitForSeconds(.3f);Pose(OpenWorldPilotProjection.Space.NorthTransit);
            long d=g.Progression.PilotNorthTransit.Value.DistanceMm;
            Assert.IsTrue(((Canvas)Read(runtime,"_resourceHudCanvas")).enabled);
            yield return ColdRestart();yield return Until(()=>Land(runtime)!=null&&!Busy(runtime),180,"cold north gate resume");
            g=Game(runtime);Assert.IsTrue(g.Progression.PilotNorthTransit.HasValue);Assert.AreEqual(d,g.Progression.PilotNorthTransit.Value.DistanceMm);
            yield return null;Pose(OpenWorldPilotProjection.Space.NorthTransit);
            runtime.ScriptMove((0,-10000));
            yield return Until(()=>Busy(runtime)||Game(runtime).Progression.EntryAct==10,120,"actual north endpoint");
            runtime.ScriptMove((0,0));
            yield return Until(()=>!Busy(runtime)&&Game(runtime).Progression.EntryAct==10,180,"native original station commit");
            g=Game(runtime);yield return null;Assert.IsFalse(SceneManager.GetSceneByPath(Zone).isLoaded);
            Assert.AreEqual(-15000,g.PlayerXmm);Assert.AreEqual(-4000,g.PlayerZmm);Assert.AreEqual(FjordPlace.HarbourRoad,g.FjordPlace);Assert.IsFalse(g.Progression.Freight.Reported);
            Assert.IsTrue(g.Progression.Woodland.ReachedAschenzoll);Assert.IsFalse(g.AtJourneyPassage);
            Assert.IsTrue(((Canvas)Read(runtime,"_hudCanvas")).enabled);Pose(OpenWorldPilotProjection.Space.RotwellenHarbour,true);
            var barrier=GameObject.Find("OpenWorld hub rock separation");Assert.IsNotNull(barrier,"visible new natural separation");
            Assert.IsTrue(barrier.GetComponentsInChildren<Renderer>().Length>0);
            foreach(var renderer in barrier.GetComponentsInChildren<Renderer>())Assert.GreaterOrEqual(renderer.bounds.min.x,-14.1f,"rock stays outside legal harbour");
            // Leave the return radius first. The harbour road is too narrow for a
            // pure eastbound barrier probe beside the gate, so walk towards the
            // dividing shore with alternating, z-dominant diagonal steps instead.
            runtime.ScriptMove((-10000,0));yield return Until(()=>g.PlayerXmm<=-18500,15,"actual away from southern return gate");
            Assert.IsFalse(g.CanBeginPilotNorthReturn);
            float probeEnd=Time.realtimeSinceStartup+30f;
            while(g.PlayerXmm<=-15100 && Time.realtimeSinceStartup<probeEnd)
            {
                runtime.ScriptMove((7000,g.PlayerZmm<=-4000?10000:-10000));yield return null;
                Assert.IsFalse(g.Progression.PilotNorthVisit.Value.Returning);
            }
            Assert.Greater(g.PlayerXmm,-15100,"actually reached the dividing harbour shore");
            probeEnd=Time.realtimeSinceStartup+1.3f;
            while(Time.realtimeSinceStartup<probeEnd)
            {
                runtime.ScriptMove((7000,g.PlayerZmm<=-4000?10000:-10000));yield return null;
                Assert.IsFalse(g.Progression.PilotNorthVisit.Value.Returning);
            }
            runtime.ScriptMove((0,0));
            Assert.Less(g.PlayerXmm,-14000);Assert.IsFalse(g.CanStand(-13000,-4000));Assert.IsTrue(g.InFjord);
            runtime.ScriptMove((-10000,0));yield return Until(()=>g.PlayerXmm<=-14800,15,"actual back to southern return gate");runtime.ScriptMove((0,0));yield return null;
            TestContext.WriteLine("NATIVE_HUB_ONLY_SOUTH_BREAKOUT_REFUSED visible_rock=true");
            Assert.IsTrue(g.CanBeginPilotNorthReturn);Assert.IsTrue(Queue(runtime));
            runtime.ScriptMove((10000,0));
            yield return Until(()=>g.Progression.PilotNorthVisit.Value.DistanceMm<g.Progression.PilotNorthVisit.Value.LengthMm-70000,100,"real reverse north transit");
            runtime.ScriptMove((0,0));yield return new WaitForSeconds(.3f);Pose(OpenWorldPilotProjection.Space.NorthTransit,true);
            d=g.Progression.PilotNorthVisit.Value.DistanceMm;
            yield return ColdRestart();g=Game(runtime);Assert.IsTrue(g.Progression.PilotNorthVisit.Value.Returning);Assert.AreEqual(d,g.Progression.PilotNorthVisit.Value.DistanceMm);
            yield return null;Pose(OpenWorldPilotProjection.Space.NorthTransit,true);
            runtime.ScriptMove((10000,0));
            yield return Until(()=>Busy(runtime)||Land(runtime)!=null,120,"reverse physical endpoint");
            runtime.ScriptMove((0,0));yield return Until(()=>!Busy(runtime)&&Land(runtime)!=null,180,"native original Wildwood rebind");
            g=Game(runtime);yield return null;Assert.AreEqual(OpenWorldPilotGates.Gate.RotwellenFjordSouth,OpenWorldPilotGates.Nearby(g));
            Assert.IsFalse(g.Progression.PilotNorthVisit.HasValue);Assert.IsFalse(g.Progression.PilotNorthTransit.HasValue);
            Assert.IsFalse(g.Progression.Freight.Reported);Assert.IsTrue(((Canvas)Read(runtime,"_resourceHudCanvas")).enabled);
            Pose(OpenWorldPilotProjection.Space.WildwoodExterior);
            TestContext.WriteLine("NATIVE_SOUTH_CIRCUIT_PASS nonzero_camera_frames="+frames);
        }
    }
}
#endif
