#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using AreArpg.Core;
using AreArpg.TestFixtures;
using System.IO;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace AreArpg.PlayMode.Tests
{
    public sealed class MansionCircuit874Tests
    {
        const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        const string Zone="Assets/PrivateArt/Ressourcenland/Ressourcenland_Wildwood.unity";
        const string Slot="ARE_PRIVATE_mansion_874_door_20261227";
        sealed class SaveSlot
        {
            static readonly string[] Keys={Slot,Slot+"_backup",Slot+"_regional_v1",Slot+"_regional_v1_backup"};
            public bool Owned { get; private set; }

            public bool TryClaim(Func<string,bool> exists)
            {
                if(Owned || Keys.Any(exists))return false;
                Owned=true;
                return true;
            }

            public void Release(Action<string> delete)
            {
                if(!Owned)return;
                Owned=false;
                foreach(var key in Keys)delete(key);
            }
        }
        readonly SaveSlot saves=new SaveSlot();

        [TestCase("")]
        [TestCase("_backup")]
        [TestCase("_regional_v1")]
        [TestCase("_regional_v1_backup")]
        public void RefusedRunPreservesExistingSave(string suffix)
        {
            var probe=new SaveSlot();
            var existing=Slot+suffix;
            Assert.IsFalse(probe.TryClaim(key=>key==existing));
            probe.Release(key=>Assert.Fail("Refused run deleted "+key));
        }

        [Test]
        public void AcceptedRunReleasesOnlyItsFourKeysOnce()
        {
            var probe=new SaveSlot();
            Assert.IsTrue(probe.TryClaim(key=>false));
            var removed=new System.Collections.Generic.List<string>();
            probe.Release(removed.Add);
            probe.Release(removed.Add);
            CollectionAssert.AreEquivalent(new[]{Slot,Slot+"_backup",Slot+"_regional_v1",Slot+"_regional_v1_backup"},removed);
        }

        static string ActualSlot(ArenaRuntime r)=>(string)typeof(ArenaRuntime).GetProperty("CharacterSaveKey",Hidden).GetValue(r);
        static object Read(ArenaRuntime r,string field)=>typeof(ArenaRuntime).GetField(field,Hidden).GetValue(r);
        static bool Queue(ArenaRuntime r)=>(bool)typeof(ArenaRuntime).GetMethod("QueueResourceLand",Hidden).Invoke(r,null);
        static bool Busy(ArenaRuntime r)=>(bool)Read(r,"_resourceBusy");
        static ArenaSimulation Game(ArenaRuntime r)=>(ArenaSimulation)Read(r,"_game");
        static Transform Hero(ArenaRuntime r)=>(Transform)Read(r,"_hero");
        static ArenaRuntime Open(Scene scene)
        {
            SceneManager.SetActiveScene(scene);
            var host=new GameObject("ARE isolated actual bridge runtime");
            host.SetActive(false);
            var r=host.AddComponent<ArenaRuntime>();
            typeof(ArenaRuntime).GetField("EditorTestSaveKey",Hidden).SetValue(r,Slot);
            host.SetActive(true);
            return r;
        }
        static IEnumerator Until(Func<bool> done,float seconds,string phase)
        {
            float end=Time.realtimeSinceStartup+seconds;
            while(!done()&&Time.realtimeSinceStartup<end)yield return null;
            Assert.IsTrue(done(),phase);
        }
        static void Pose(ArenaRuntime r,OpenWorldPilotProjection.Space expected)
        {
            var p=OpenWorldPilotProjection.Capture(Game(r));
            Assert.AreEqual(expected,p.Location);Assert.IsTrue(p.HasWorldPose);
            Assert.AreEqual(p.WorldXmm*.001f,Hero(r).position.x,.12f,"real hero world X");
            Assert.AreEqual(p.WorldZmm*.001f,Hero(r).position.z,.12f,"real hero world Z");
        }
        static ResourceLandExpedition Land(ArenaRuntime r)=>(ResourceLandExpedition)Read(r,"_resourceLand");
        static IEnumerator WalkWildwood(ArenaRuntime r,bool reverse)
        {
            var runs=MansionRouteFixture.WalkToOldApproach.Split(' ');
            if(reverse)Array.Reverse(runs);
            var step=typeof(ArenaRuntime).GetMethod("StepResourceLand",Hidden);
            int steps=0;
            foreach(string run in runs)
            {
                long x=run[0]=='E'?10000:run[0]=='W'?-10000:0;
                long z=run[0]=='N'?10000:run[0]=='S'?-10000:0;
                if(reverse){x=-x;z=-z;}
                int ticks=int.Parse(run.Substring(1));
                for(int i=0;i<ticks;i++)
                {
                    var land=Land(r);long oldX=land.Xmm,oldZ=land.Zmm;
                    step.Invoke(r,new object[]{x,z});
                    Assert.AreEqual(oldX+x*620/10000,land.Xmm,run+" X");
                    Assert.AreEqual(oldZ+z*620/10000,land.Zmm,run+" Z");
                    if(++steps%40==0)yield return null;
                }
            }
            TestContext.WriteLine("Actual Wildwood accepted fixed steps: "+steps);
            yield return null;
        }
        static IEnumerator WalkLegs(ArenaRuntime r,int[][] legs,long endX,long endZ)
        {
            var step=typeof(ArenaRuntime).GetMethod("StepResourceLand",Hidden);int ticks=0;
            foreach(var leg in legs)
            {
                long mag=FixedMath.IntegerSqrt((long)leg[0]*leg[0]+(long)leg[1]*leg[1]);
                long dx=leg[0]*ArenaSimulation.PlayerSpeedMmPerTick/mag,dz=leg[1]*ArenaSimulation.PlayerSpeedMmPerTick/mag;
                for(int i=0;i<leg[2];i++)
                {
                    var land=Land(r);long oldX=land.Xmm,oldZ=land.Zmm;
                    step.Invoke(r,new object[]{(long)leg[0],(long)leg[1]});
                    Assert.AreEqual(oldX+dx,land.Xmm);Assert.AreEqual(oldZ+dz,land.Zmm);
                    if(++ticks%40==0)yield return null;
                }
            }
            Assert.AreEqual(endX,Land(r).Xmm);Assert.AreEqual(endZ,Land(r).Zmm);yield return null;
        }
        static void Photo(ArenaRuntime r,string label)
        {
            var camera=(Camera)Read(r,"_camera");Assert.IsNotNull(camera);Assert.AreNotEqual(0,camera.cullingMask);
            var h=Hero(r).position;var viewport=camera.WorldToViewportPoint(h);
            Vector3 eye=camera.transform.position;
            TestContext.WriteLine("POSE "+label+" hero="+h.ToString("F3")+" eye="+eye.ToString("F3")+" viewport="+viewport.ToString("F3"));
            foreach(var hit in Physics.RaycastAll(new Ray(new Vector3(eye.x,eye.y+200f,eye.z),Vector3.down),400f).OrderByDescending(x=>x.point.y).Take(5))
                TestContext.WriteLine("CAMERA_GROUND "+label+" "+hit.collider.name+" y="+hit.point.y.ToString("F3"));

            RenderTexture prior=camera.targetTexture,old=RenderTexture.active,target=RenderTexture.GetTemporary(960,540,24);
            var pixels=new Texture2D(960,540,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=target;camera.Render();RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,960,540),0,0);pixels.Apply();
                string folder=System.Environment.GetEnvironmentVariable("QA874_OUT");
                Directory.CreateDirectory(folder);string path=Path.Combine(folder,label+".jpg");File.WriteAllBytes(path,pixels.EncodeToJPG(90));
                TestContext.WriteLine("Actual player camera: "+path);
            }
            finally{camera.targetTexture=prior;RenderTexture.active=old;RenderTexture.ReleaseTemporary(target);Object.Destroy(pixels);}
        }
        static PortalObservation874 Observe() => new PortalObservation874(SceneManager.GetSceneByPath(Zone));
        ArenaRuntime runtime;
        Scene village,previous;
        GameObject[] old; bool[] active;
        float oldScale;
        [UnityTearDown]
        public IEnumerator Clean()
        {
            if(!saves.Owned)yield break;
            if(runtime!=null){runtime.ScriptMove(null);Object.DestroyImmediate(runtime.gameObject);}
            for(int i=0;i<600&&SceneManager.GetSceneByPath(Zone).isLoaded;i++)yield return null;
            var zone=SceneManager.GetSceneByPath(Zone);
            if(zone.IsValid()&&zone.isLoaded&&SceneManager.sceneCount>1)yield return SceneManager.UnloadSceneAsync(zone);
            if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);
            if(village.IsValid()&&village.isLoaded&&SceneManager.sceneCount>1)yield return SceneManager.UnloadSceneAsync(village);
            if(old!=null)for(int i=0;i<old.Length;i++)if(old[i]!=null)old[i].SetActive(active[i]);
            saves.Release(PlayerPrefs.DeleteKey);
            PlayerPrefs.Save();
            if(oldScale>0)Time.timeScale=oldScale;
        }
        [UnityTest,Timeout(900000)]
        public IEnumerator DoorClearanceAndColdRestore()
        {
            Assert.AreEqual("OuroborosCollective",Application.companyName);
            Assert.AreEqual("ARE Ashen Crypt",Application.productName);
            Assert.GreaterOrEqual(SceneUtility.GetBuildIndexByScenePath(Zone),0);
            Assert.IsNotNull(Resources.Load<TextAsset>("ARE/ResourceLand/Wildwood"));
            Assert.IsNotNull(Resources.Load<TextAsset>("ARE/OpenWorldPilot/BridgeTerrain"));
            Assert.IsNotNull(Resources.Load<Shader>("AshenBackdrop"));
            Assert.IsTrue(saves.TryClaim(PlayerPrefs.HasKey),"A QA save or backup already exists.");
            oldScale=Time.timeScale;
            previous=SceneManager.GetActiveScene();old=previous.GetRootGameObjects().Where(root=>root.GetComponent<ArenaRuntime>()!=null||root.GetComponentsInChildren<Camera>(true).Length!=0||root.GetComponentsInChildren<Light>(true).Length!=0||root.GetComponentsInChildren<Renderer>(true).Length!=0).ToArray();active=old.Select(r=>r.activeSelf).ToArray();
            foreach(var r in old)r.SetActive(false);
            var p=CharacterProgression.CreateEntryProfile();
            Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("EnterVillage",Hidden).Invoke(p,null));
            p.Social.EnableForge();Assert.IsTrue(new ArenaSimulation(9863,p).CompleteArrivalScene());
            PlayerPrefs.SetString(Slot,p.SaveString());
            village=SceneManager.CreateScene("AshenEntry");runtime=Open(village);yield return null;
            Assert.IsFalse((bool)Read(runtime,"_storageFault"));
            var g=Game(runtime);Assert.AreEqual(2,g.Progression.EntryAct);
            Assert.IsFalse(Queue(runtime),"must walk to gate");
            runtime.ScriptMove((10000,0));
            yield return Until(()=>g.PlayerXmm>=19500,30,"actual village walk east");
            runtime.ScriptMove((0,10000));
            yield return Until(()=>g.PlayerZmm>=-350,30,"actual village north approach");
            runtime.ScriptMove((0,0));yield return null;
            Assert.IsTrue(ResourceLandExpedition.CanDepart(g));Assert.IsTrue(Queue(runtime));
            runtime.ScriptMove((10000,0));
            yield return Until(()=>g.Progression.OpenWorldPilotTransit.HasValue&&g.Progression.OpenWorldPilotTransit.Value.DistanceMm>=58500,60,"actual bridge fixed ticks");
            runtime.ScriptMove((0,0));yield return new WaitForSeconds(.3f);
            Pose(runtime,OpenWorldPilotProjection.Space.BridgeTransit);
            Assert.IsTrue(((Canvas)Read(runtime,"_hudCanvas")).enabled);
            string save=PlayerPrefs.GetString(ActualSlot(runtime),"");Assert.IsTrue(CharacterProgression.TryLoad(save,out var stored));Assert.IsTrue(stored.OpenWorldPilotTransit.HasValue);
            long distance=stored.OpenWorldPilotTransit.Value.DistanceMm;
            Assert.AreEqual(g.Progression.OpenWorldPilotTransit.Value.DistanceMm,distance);
            Object.DestroyImmediate(runtime.gameObject);runtime=null;yield return null;
            runtime=Open(village);yield return Until(()=>!Busy(runtime)&&Read(runtime,"_pilotBridgeSurface")!=null,30,"cold bridge restore");
            g=Game(runtime);Assert.IsFalse((bool)Read(runtime,"_storageFault"));
            Assert.AreEqual(distance,g.Progression.OpenWorldPilotTransit.Value.DistanceMm);
            Pose(runtime,OpenWorldPilotProjection.Space.BridgeTransit);
            runtime.ScriptMove((10000,0));
            yield return Until(()=>Busy(runtime)||Read(runtime,"_resourceLand")!=null,100,"actual bridge end queues original zone");
            runtime.ScriptMove((0,0));
            yield return Until(()=>!Busy(runtime)&&Read(runtime,"_resourceLand")!=null,180,"original additive Wildwood loaded");
            yield return null;
            Assert.IsTrue(SceneManager.GetSceneByPath(Zone).isLoaded);
            Assert.IsFalse(g.Progression.OpenWorldPilotTransit.HasValue);
            Assert.IsTrue(g.Progression.ResourceLandRoute.HasValue);
            Pose(runtime,OpenWorldPilotProjection.Space.WildwoodExterior);
            var hud=(Canvas)Read(runtime,"_resourceHudCanvas");
            Assert.IsTrue(hud!=null&&hud.enabled);
            Assert.IsFalse(((Canvas)Read(runtime,"_hudCanvas")).enabled);
            foreach(string name in new[]{"ExpeditionHealthFill","ExpeditionStaminaFill","ExpeditionStickKnob","ExpeditionStrike","ExpeditionDodge"})
                Assert.IsTrue(hud.GetComponentsInChildren<UnityEngine.UI.Image>().Any(x=>x.name==name),name);
            var land=(ResourceLandExpedition)Read(runtime,"_resourceLand");
            Assert.IsTrue(land.AtReturn);
            yield return new WaitForSeconds(.5f); Photo(runtime,"01-wildwood-start");
            yield return WalkWildwood(runtime,false);
            Assert.AreEqual(MansionRouteFixture.WalkEndXmm,land.Xmm);Assert.AreEqual(MansionRouteFixture.WalkEndZmm,land.Zmm);
            yield return WalkLegs(runtime,MansionRouteFixture.OntoOldApproach,MansionRouteFixture.OldApproachXmm,MansionRouteFixture.OldApproachZmm);
            yield return new WaitForSeconds(.3f);
            Pose(runtime,OpenWorldPilotProjection.Space.WildwoodExterior);yield return new WaitForSeconds(.5f); Photo(runtime,"02-mansion-forecourt");
            var portal=Observe();
            Assert.IsTrue(portal.Closed);
            int visible=portal.PixelContribution((Camera)Read(runtime,"_camera"),"forecourt");
            yield return WalkLegs(runtime,MansionRouteFixture.Forecourt,MansionRouteFixture.PorchXmm,MansionRouteFixture.PorchZmm);
            yield return WalkLegs(runtime,MansionRouteFixture.Keeper,MansionRouteFixture.KeeperXmm,MansionRouteFixture.KeeperZmm);
            Assert.IsFalse(land.UnderMansionRoof);Assert.IsTrue(land.AtMansionApproach);
            yield return new WaitForSeconds(.4f);
            Assert.IsTrue(portal.Closed);
            visible=Math.Max(visible,portal.PixelContribution((Camera)Read(runtime,"_camera"),"keeper"));
            Assert.IsTrue(Queue(runtime),"original Mansion door interaction");
            yield return Until(()=>land.InMansion,30,"Mansion entrance");
            yield return null;
            Assert.IsTrue(portal.Open && !land.UnderMansionRoof,"leaves clear before the roof change");
            Photo(runtime,"keeper-after-activation");
            yield return WalkLegs(runtime,MansionRouteFixture.Hall,MansionRouteFixture.HallXmm,MansionRouteFixture.HallZmm);
            yield return new WaitForSeconds(.3f);
            Assert.IsTrue(land.UnderMansionRoof);
            var interior=OpenWorldPilotProjection.Capture(g);
            Assert.AreEqual(OpenWorldPilotProjection.Space.MansionInteriorInstance,interior.Location);Assert.IsFalse(interior.HasWorldPose);
            Assert.IsNull(RenderSettings.skybox);Assert.IsFalse(RenderSettings.fog);
            var outside=SceneManager.GetSceneByPath(Zone).GetRootGameObjects().Single(r=>r.name=="Wildwood");
            Assert.IsTrue(outside.GetComponentsInChildren<MeshRenderer>(true).All(x=>x.forceRenderingOff));
            Assert.IsTrue(((Canvas)Read(runtime,"_resourceHudCanvas")).enabled);
            yield return new WaitForSeconds(.5f); Photo(runtime,"03-mansion-hall");
            string houseSave=PlayerPrefs.GetString(ActualSlot(runtime),"");
            Assert.IsTrue(CharacterProgression.TryLoad(houseSave,out var houseStored));Assert.IsTrue(houseStored.ResourceLandRoute.Value.InMansion);
            Object.DestroyImmediate(runtime.gameObject);runtime=null;
            yield return Until(()=>!SceneManager.GetSceneByPath(Zone).isLoaded,120,"cold close Mansion route");
            runtime=Open(village);yield return Until(()=>!Busy(runtime)&&Read(runtime,"_resourceLand")!=null,180,"cold open actual Mansion");
            g=Game(runtime);land=Land(runtime);Assert.IsTrue(land.InMansion);Assert.IsTrue(land.UnderMansionRoof);
            Assert.AreEqual(MansionRouteFixture.HallXmm,land.Xmm);Assert.AreEqual(MansionRouteFixture.HallZmm,land.Zmm);
            Assert.IsFalse(OpenWorldPilotProjection.Capture(g).HasWorldPose);
            Assert.IsTrue(portal.Root==null,"no abandoned exterior after unloading Wildwood");
            portal=Observe();Assert.IsTrue(portal.Open);
            Photo(runtime,"hall-reload");
            var reversed=MansionRouteFixture.Reversed(MansionRouteFixture.Hall);
            Assert.AreEqual(9,reversed[0][2]);Assert.AreEqual(2,reversed[1][2]);
            int[] leg=reversed[0];
            yield return WalkLegs(runtime,new[]{new[]{leg[0],leg[1],7}},482087,561466);
            yield return new WaitForSeconds(.4f);
            Assert.IsTrue(land.CanSetMansion&&!land.UnderMansionRoof&&portal.Open);
            Assert.IsTrue(Queue(runtime),"take first legal exit");
            yield return Until(()=>!land.InMansion,30,"immediate outside switch");
            yield return new WaitForSeconds(.4f);
            Assert.IsTrue(portal.Open,"early exit would clip the player");
            Photo(runtime,"threshold-exit");
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(ActualSlot(runtime)),out var exitState));
            Assert.IsTrue(exitState.ResourceLandRoute.HasValue&&!exitState.ResourceLandRoute.Value.InMansion);
            Object.DestroyImmediate(runtime.gameObject);runtime=null;
            yield return Until(()=>!SceneManager.GetSceneByPath(Zone).isLoaded,120,"unload early exit");
            runtime=Open(village);yield return Until(()=>!Busy(runtime)&&Land(runtime)!=null,180,"cold open early exit");
            g=Game(runtime);land=Land(runtime);Assert.IsFalse(land.InMansion);
            Assert.AreEqual(482087,land.Xmm);Assert.AreEqual(561466,land.Zmm);
            Assert.IsTrue(portal.Root==null);
            portal=Observe();yield return new WaitForSeconds(.3f);
            Assert.IsTrue(portal.Open,"restored radius must remain clear");
            Photo(runtime,"threshold-reload");
            yield return WalkLegs(runtime,new[]{new[]{leg[0],leg[1],1}},481962,560859);
            yield return new WaitForSeconds(.4f);
            Assert.IsTrue(portal.Closed,"door closes after stepping back");
            visible=Math.Max(visible,portal.PixelContribution((Camera)Read(runtime,"_camera"),"after-retreat"));
            Assert.IsTrue(Queue(runtime),"reopen from porch");
            yield return Until(()=>land.InMansion,30,"reopened");yield return null;
            Assert.IsTrue(portal.Open);
            yield return WalkLegs(runtime,new[]{new[]{leg[0],leg[1],1},reversed[1]},MansionRouteFixture.KeeperXmm,MansionRouteFixture.KeeperZmm);
            yield return new WaitForSeconds(.3f);
            Assert.IsFalse(land.UnderMansionRoof);Assert.IsNotNull(RenderSettings.skybox);
            Assert.IsTrue(Queue(runtime),"leave original Mansion");
            yield return Until(()=>!land.InMansion,30,"Mansion exit");
            yield return WalkLegs(runtime,MansionRouteFixture.Reversed(MansionRouteFixture.Keeper),MansionRouteFixture.PorchXmm,MansionRouteFixture.PorchZmm);
            yield return WalkLegs(runtime,MansionRouteFixture.Reversed(MansionRouteFixture.Forecourt),MansionRouteFixture.OldApproachXmm,MansionRouteFixture.OldApproachZmm);
            yield return WalkLegs(runtime,MansionRouteFixture.Reversed(MansionRouteFixture.OntoOldApproach),MansionRouteFixture.WalkEndXmm,MansionRouteFixture.WalkEndZmm);
            yield return WalkWildwood(runtime,true);Assert.IsTrue(land.AtReturn);
            Assert.IsTrue(Queue(runtime),"actual return action");
            yield return Until(()=>!Busy(runtime)&&g.Progression.OpenWorldPilotTransit.HasValue,180,"original scene return to bridge");
            Pose(runtime,OpenWorldPilotProjection.Space.BridgeTransit);
            runtime.ScriptMove((-10000,0));
            yield return Until(()=>!g.Progression.OpenWorldPilotTransit.HasValue,150,"actual bridge return to village");
            runtime.ScriptMove((0,0));yield return null;
            Assert.IsFalse(SceneManager.GetSceneByPath(Zone).isLoaded);
            Assert.IsFalse(g.Progression.ResourceLandRoute.HasValue);
            Assert.IsFalse((bool)Read(runtime,"_storageFault"));
            Assert.IsTrue(((Canvas)Read(runtime,"_hudCanvas")).enabled);
            Pose(runtime,OpenWorldPilotProjection.Space.Village);
            yield return new WaitForSeconds(.3f);
            Pose(runtime,OpenWorldPilotProjection.Space.Village);
            Assert.IsTrue(portal.Root==null);
            Assert.Greater(visible,0,"actual game camera never rendered the closed leaves");
            TestContext.WriteLine("V6_PORTAL_COLD_RESTORE_RETURN_PASS pixels="+visible);
        }
    }
}
#endif
