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
using Object=UnityEngine.Object;

namespace AreArpg.PlayMode.Tests
{
    public sealed class OpenWorldTripleRuntimeTests
    {
        const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        const string Zone="Assets/PrivateArt/Ressourcenland/Ressourcenland_Wildwood.unity";
        const string Slot="ARE_OPENWORLD_PILOT_QA_native_triple_20261225_a1";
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
            if(runtime!=null){runtime.ScriptMove(null);Object.DestroyImmediate(runtime.gameObject);}
            for(int i=0;i<600&&SceneManager.GetSceneByPath(Zone).isLoaded;i++)yield return null;
            var zone=SceneManager.GetSceneByPath(Zone);
            if(zone.IsValid()&&zone.isLoaded&&SceneManager.sceneCount>1)yield return SceneManager.UnloadSceneAsync(zone);
            if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);
            if(village.IsValid()&&village.isLoaded&&SceneManager.sceneCount>1)yield return SceneManager.UnloadSceneAsync(village);
            if(old!=null)for(int i=0;i<old.Length;i++)if(old[i]!=null)old[i].SetActive(active[i]);
            foreach(var key in new[]{Slot,Slot+"_backup",Slot+"_regional_v1",Slot+"_regional_v1_backup"})PlayerPrefs.DeleteKey(key);PlayerPrefs.Save();
        }
        static readonly MethodInfo Step=typeof(ArenaRuntime).GetMethod("StepResourceLand",Hidden);
        static readonly MethodInfo Strike=typeof(ArenaRuntime).GetMethod("QueueWildwoodStrike",Hidden);
        static readonly MethodInfo Dodge=typeof(ArenaRuntime).GetMethod("QueueWildwoodDodge",Hidden);
        IEnumerator WalkPackSite()
        {
            var path=AssetDatabase.LoadAssetAtPath<TextAsset>(Fixture+"pack-triple-route.txt");Assert.IsNotNull(path);
            int steps=0;
            foreach(string row in path.text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries))
            {
                var fields=row.Split('\t');long tx=long.Parse(fields[0]),tz=long.Parse(fields[1]);int cap=0;
                while(true)
                {
                    var land=Land(runtime);long dx=tx-land.Xmm,dz=tz-land.Zmm;double length=Math.Sqrt((double)dx*dx+(double)dz*dz);
                    if(length<=40)break;
                    Assert.Less(++cap,2500,"actual pinned path cap");long scale=Math.Max(1L,Math.Max(Math.Abs(dx),Math.Abs(dz)));
                    long speed=(long)(Math.Min(620.0,length)*10000.0/ArenaSimulation.PlayerSpeedMmPerTick);
                    Assert.IsTrue(land.TryMove(dx*10000/scale,dz*10000/scale,speed),"physical terrain movement");
                    if(++steps%40==0){Step.Invoke(runtime,new object[]{0L,0L});yield return null;}
                }
            }
            Step.Invoke(runtime,new object[]{0L,0L});yield return null;
            TestContext.WriteLine("ACTUAL_PACK_PATH_STEPS="+steps+" endpoint="+Land(runtime).Xmm+","+Land(runtime).Zmm);
        }
        void CombatStep(bool strike,bool dodge,bool steer=true)
        {
            var land=Land(runtime);int target=land.ActiveEncounterIndex>=0?land.ActiveEncounterIndex:land.NearestEncounter();
            long dx=land.EncounterX(target)-land.Xmm,dz=land.EncounterZ(target)-land.Zmm;
            long x=0,z=0;
            if(steer&&dodge){x=-Math.Sign(dx)*10000;z=-Math.Sign(dz)*10000;}
            else if(steer&&(dx*dx+dz*dz)>2200L*2200){x=Math.Sign(dx)*10000;z=Math.Sign(dz)*10000;}
            if(strike)Strike.Invoke(runtime,null);if(dodge)Dodge.Invoke(runtime,null);
            Step.Invoke(runtime,new object[]{x,z});
        }
        Animator[] Rigs(int index)
        {
            var array=(Array)Read(runtime,"_wildwoodViews");var view=array.GetValue(index);
            Assert.IsNotNull(view,"live enemy view");
            return (Animator[])view.GetType().GetField("Rigs").GetValue(view);
        }
        bool IsAttack(Animator rig)=>rig.GetCurrentAnimatorStateInfo(0).shortNameHash==Animator.StringToHash("Attack")||
            (rig.IsInTransition(0)&&rig.GetNextAnimatorStateInfo(0).shortNameHash==Animator.StringToHash("Attack"));
        static int PackAction(ArenaSimulation g)
        {
            var p=typeof(CharacterProgression).GetProperty("PilotPacks",Hidden).GetValue(g.Progression);
            return (int)p.GetType().GetField("Action",Hidden).GetValue(p);
        }
        void CaptureBattle()
        {
            var camera=(Camera)Read(runtime,"_camera");var planes=GeometryUtility.CalculateFrustumPlanes(camera);
            long mesh=0,skin=0;int terrain=0;var method=typeof(Mesh).GetMethod("GetIndexCount",new[]{typeof(int),typeof(int)});
            foreach(var renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if(!renderer.enabled||!renderer.gameObject.activeInHierarchy||!GeometryUtility.TestPlanesAABB(planes,renderer.bounds))continue;
                Mesh m=null;int lod=0;
                if(renderer is MeshRenderer mr){var f=mr.GetComponent<MeshFilter>();if(f!=null){m=f.sharedMesh;if(m!=null)lod=Mathf.Clamp(mr.forceMeshLod,0,Math.Max(0,m.lodCount-1));}}
                else if(renderer is SkinnedMeshRenderer sr)m=sr.sharedMesh;
                if(m==null)continue;long n=0;for(int i=0;i<m.subMeshCount;i++)n+=(long)(method==null?m.GetIndexCount(i):Convert.ToUInt32(method.Invoke(m,new object[]{i,lod})))/3;
                if(renderer is SkinnedMeshRenderer)skin+=n;else mesh+=n;
            }
            foreach(var t in Terrain.activeTerrains)if(t!=null&&t.enabled&&GeometryUtility.TestPlanesAABB(planes,new Bounds(t.transform.position+t.terrainData.size*.5f,t.terrainData.size)))terrain++;
            RenderTexture prior=camera.targetTexture,oldRt=RenderTexture.active,target=RenderTexture.GetTemporary(960,540,24);var pixels=new Texture2D(960,540,TextureFormat.RGB24,false);
            Rect priorRect=camera.rect;float priorAspect=camera.aspect;
            try
            {
                camera.targetTexture=target;camera.rect=new Rect(0,0,1,1);camera.aspect=960f/540f;camera.Render();RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,960,540),0,0);pixels.Apply();
                string path=System.IO.Path.Combine(Application.temporaryCachePath,"actual_native_triple_attack.png");File.WriteAllBytes(path,pixels.EncodeToPNG());
                TestContext.WriteLine("ACTUAL_TRIPLE_FRAME "+path+" staticMeshTriangles="+mesh+" skinnedTriangles="+skin+" visibleTerrainTiles="+terrain+" UnityStatsFrameTriangles="+UnityStats.triangles);
            }
            finally{camera.targetTexture=prior;camera.rect=priorRect;camera.aspect=priorAspect;RenderTexture.active=oldRt;RenderTexture.ReleaseTemporary(target);Object.Destroy(pixels);}
        }
        [UnityTest,Timeout(1200000)]
        public IEnumerator LivePackBattleHasAnimationSoundRecoilAndPersistentReward()
        {
            Assert.AreEqual("OuroborosCollective",Application.companyName);
            var source=AssetDatabase.LoadAssetAtPath<TextAsset>(Fixture+"actual-unlocked-village.txt");Assert.IsNotNull(source);
            previous=SceneManager.GetActiveScene();old=previous.GetRootGameObjects().Where(r=>r.GetComponent<ArenaRuntime>()!=null||r.GetComponentsInChildren<Camera>(true).Length!=0||r.GetComponentsInChildren<Light>(true).Length!=0||r.GetComponentsInChildren<Renderer>(true).Length!=0).ToArray();
            active=old.Select(r=>r.activeSelf).ToArray();foreach(var r in old)r.SetActive(false);
            Assert.IsFalse(PlayerPrefs.HasKey(Slot));PlayerPrefs.SetString(Slot,source.text);PlayerPrefs.Save();
            village=SceneManager.CreateScene("AshenEntry");runtime=Open(village);yield return null;
            var g=Game(runtime);Assert.IsTrue(g.IsVillage&&g.Progression.Freight.Reported);
            if(!ResourceLandExpedition.CanDepart(g))
            {
                if(g.PlayerXmm<19500){runtime.ScriptMove((10000,0));yield return Until(()=>g.PlayerXmm>=19500,30,"actual village east");}
                if(g.PlayerXmm>20500){runtime.ScriptMove((-10000,0));yield return Until(()=>g.PlayerXmm<=20500,30,"actual village west");}
                if(g.PlayerZmm< -350){runtime.ScriptMove((0,10000));yield return Until(()=>g.PlayerZmm>=-350,30,"actual village north");}
                if(g.PlayerZmm>350){runtime.ScriptMove((0,-10000));yield return Until(()=>g.PlayerZmm<=350,30,"actual village south");}
                runtime.ScriptMove((0,0));yield return null;
            }
            Assert.IsTrue(ResourceLandExpedition.CanDepart(g));Assert.IsTrue(Queue(runtime));
            runtime.ScriptMove((10000,0));yield return Until(()=>Busy(runtime)||Land(runtime)!=null,100,"village bridge");
            runtime.ScriptMove((0,0));yield return Until(()=>!Busy(runtime)&&Land(runtime)!=null,180,"original Wildwood load");
            var land=Land(runtime);Assert.AreEqual(27,land.EncounterCount);Assert.IsTrue(((Canvas)Read(runtime,"_resourceHudCanvas")).enabled);
            var atmosphere=(AshenAtmosphere)Read(runtime,"_atmosphere");Assert.IsTrue(atmosphere.HasMedia,"original installed media library required, no fallback");
            yield return WalkPackSite();
            for(int t=0;t<100&&land.ActiveEncounterIndex<8;t++){CombatStep(false,false);if(t%8==0)yield return null;}
            Assert.GreaterOrEqual(land.ActiveEncounterIndex,8,"actual pack aggro");
            int first=land.ActiveEncounterIndex;
            var group=Enumerable.Range(8,land.EncounterCount-8).Where(i=>land.EncounterAt(i).HomeX==land.EncounterAt(first).HomeX&&land.EncounterAt(i).HomeZ==land.EncounterAt(first).HomeZ).ToArray();
            Assert.AreEqual(3,group.Length,"actual three member pack");
            foreach(int i in group)Assert.IsTrue(Rigs(i).Any(a=>a.runtimeAnimatorController!=null&&a.HasState(0,Animator.StringToHash("Attack"))),"original enemy rig attack state "+i);
            int hp=land.ExpeditionHealth;bool sawCue=false,sawAttack=false,sawHurt=false;long recoil=0;
            for(int t=0;t<180&&!sawHurt;t++)
            {
                long x=land.Xmm,z=land.Zmm;int oldHp=land.ExpeditionHealth;
                CombatStep(false,false,false);
                if(land.EncounterWindup>0&&land.EncounterAttackerIndex>=8)
                {
                    int attacker=land.EncounterAttackerIndex;
                    if(atmosphere.LastEffectKey.StartsWith("windup_"))
                    {sawCue=true;yield return new WaitForSeconds(.12f);bool attack=Rigs(attacker).Any(IsAttack);if(attack&&!sawAttack)CaptureBattle();sawAttack|=attack;}
                }
                if(land.ExpeditionHealth<oldHp)
                {
                    sawHurt=atmosphere.RequestedEffects.Contains("hurt")&&atmosphere.LastEffectKey=="hurt";
                    long dx=land.Xmm-x,dz=land.Zmm-z;recoil=dx*dx+dz*dz;
                    Assert.Greater(recoil,0,"actual bounded recoil");Assert.LessOrEqual(recoil,380L*380);
                }
                if(t%10==0)yield return null;
            }
            Assert.IsTrue(sawCue,"actual audio cue with installed clip");Assert.IsTrue(sawAttack,"native Animator actually entered attack");Assert.IsTrue(sawHurt&&land.ExpeditionHealth<hp,"accepted hit and actual sound");
            runtime.ScriptMove((0,0));var xp=Game(runtime).Progression.TotalExperience;
            bool hitSound=false,particles=false;
            for(int t=0;t<4000&&group.Any(i=>land.EncounterHealth(i)>0);t++)
            {
                bool roll=land.EncounterWindup>0&&land.EncounterWindup<=3&&PackAction(Game(runtime))==0;CombatStep(!roll,roll);
                string key=atmosphere.LastEffectKey;
                if(key.StartsWith("impact")||key.StartsWith("hit_armor")||key.StartsWith("hit_flesh")){hitSound=true;yield return null;var fx=(ParticleSystem)typeof(AshenAtmosphere).GetField("_sparks",Hidden).GetValue(atmosphere);particles|=fx!=null&&fx.particleCount>0;}
                if(t%12==0)yield return null;
            }
            foreach(int i in group)Assert.AreEqual(0,land.EncounterHealth(i),"actual member defeated "+i);
            Assert.IsTrue(hitSound&&particles,"actual hit clip and emitted particles");Assert.AreEqual(new System.Numerics.BigInteger(180),Game(runtime).Progression.TotalExperience-xp);
            typeof(ArenaRuntime).GetMethod("SaveCharacter",Hidden,null,Type.EmptyTypes,null).Invoke(runtime,null);
            var finalXp=Game(runtime).Progression.TotalExperience;
            yield return ColdRestart();yield return Until(()=>Land(runtime)!=null&&!Busy(runtime),180,"cold pack route reload",false);
            Assert.AreNotEqual(0,((Camera)Read(runtime,"_camera")).cullingMask,"cold load completed with live camera");
            land=Land(runtime);foreach(int i in group)Assert.AreEqual(0,land.EncounterHealth(i),"actual member defeated "+i);
            Assert.AreEqual(finalXp,Game(runtime).Progression.TotalExperience);
            Assert.IsTrue(((Canvas)Read(runtime,"_resourceHudCanvas")).enabled);
            TestContext.WriteLine("NATIVE_TRIPLE_PASS group="+string.Join(",",group)+" recoilSquaredMm="+recoil+" cue="+sawCue+" attack="+sawAttack+" hurt="+sawHurt+" impact="+hitSound+" particles="+particles+" cameraFrames="+frames);
        }
    }
}
#endif
