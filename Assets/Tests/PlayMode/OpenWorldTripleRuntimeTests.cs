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
        readonly PilotQaSaveSlot qaSlot=new PilotQaSaveSlot();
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
            qaSlot.Release();
        }
        static readonly MethodInfo Step=typeof(ArenaRuntime).GetMethod("StepResourceLand",Hidden);
        static readonly MethodInfo Strike=typeof(ArenaRuntime).GetMethod("QueueWildwoodStrike",Hidden);
        static readonly MethodInfo Dodge=typeof(ArenaRuntime).GetMethod("QueueWildwoodDodge",Hidden);
        IEnumerator WalkPackSite(bool stopBeforeFinalLane=false)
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
                if(stopBeforeFinalLane&&tx==435000&&tz==425000)break;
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
        // #871 A renderer intersecting the frustum can still leave the attacker outside the image.
        // Inspect the real warning frame without advancing time, rotating the lens or moving a rig.
        bool AttackFits871(int index)
        {
            var camera=(Camera)Read(runtime,"_camera");
            var rig=(ArenaCameraRig)Read(runtime,"_cameraRig");
            var entries=(Array)Read(runtime,"_wildwoodViews");
            var actor=entries.GetValue(index);
            var root=(Transform)actor.GetType().GetField("Root").GetValue(actor);
            var ring=(LineRenderer)Read(runtime,"_wildwoodWarning");
            Assert.IsTrue(root.gameObject.activeInHierarchy && ring.enabled && ring.positionCount==40);
            bool inside=true;
            var prior=camera.aspect;
            try
            {
                foreach(float aspect in new[]{16f/10f,16f/9f})
                {
                    camera.aspect=aspect;
                    var hero=camera.WorldToViewportPoint(Hero(runtime).position);
                    var centre=camera.WorldToViewportPoint(root.position);
                    var arc=camera.WorldToViewportPoint(ring.transform.position);
                    bool InShot(Vector3 p) => p.z>camera.nearClipPlane && p.x>=.05f && p.x<=.95f &&
                        p.y>=.05f && p.y<=.95f;
                    int rim=0;
                    for(int j=0;j<ring.positionCount;j++)
                    {
                        var v=camera.WorldToViewportPoint(ring.transform.TransformPoint(ring.GetPosition(j)));
                        if(v.z>camera.nearClipPlane && v.x>0 && v.x<1 && v.y>0 && v.y<1)rim++;
                    }
                    TestContext.WriteLine($"WINDUP871 aspect={aspect:F3} id={index} automatic={rig.Automatic} framing={rig.Framing} hero={hero:F3} enemy={centre:F3} warning={arc:F3} rim={rim}/40");
                    inside &= InShot(hero) && InShot(centre) && InShot(arc) && rim>=20;
                }
            }
            finally {camera.aspect=prior;}
            return inside;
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
        IEnumerator OpenPackVillage871()
        {
            Assert.AreEqual("OuroborosCollective",Application.companyName);
            var source=AssetDatabase.LoadAssetAtPath<TextAsset>(Fixture+"actual-unlocked-village.txt");Assert.IsNotNull(source);
            previous=SceneManager.GetActiveScene();old=previous.GetRootGameObjects().Where(r=>r.GetComponent<ArenaRuntime>()!=null||r.GetComponentsInChildren<Camera>(true).Length!=0||r.GetComponentsInChildren<Light>(true).Length!=0||r.GetComponentsInChildren<Renderer>(true).Length!=0).ToArray();
            active=old.Select(r=>r.activeSelf).ToArray();foreach(var r in old)r.SetActive(false);
            qaSlot.Acquire(Slot);PlayerPrefs.SetString(Slot,source.text);PlayerPrefs.Save();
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
        }

        [UnityTest,Timeout(1200000)]
        public IEnumerator Issue871LiveStickApproachKeepsTheFirstPackWarningOnScreen()
        {
            yield return OpenPackVillage871();
            yield return WalkPackSite(true);
            var land=Land(runtime);
            Assert.LessOrEqual(Math.Abs(land.Xmm-435000),40L);
            Assert.LessOrEqual(Math.Abs(land.Zmm-425000),40L);
            long start=land.Zmm;
            var rig=(ArenaCameraRig)Read(runtime,"_cameraRig");
            Assert.IsTrue(rig.Automatic);
            // The final approach uses ordinary frame input, without injected ticks or camera commands.
            runtime.ScriptMove((0,10000));
            int observed=0;
            float deadline=Time.realtimeSinceStartup+180;
            while(land.EncounterWindup==0&&Time.realtimeSinceStartup<deadline)
            {
                if(land.Zmm>=434500)runtime.ScriptMove((0,0));
                Assert.IsFalse(Busy(runtime));
                Assert.AreNotEqual(0,((Camera)Read(runtime,"_camera")).cullingMask);
                observed++;
                yield return null;
            }
            runtime.ScriptMove((0,0));
            int attacker=land.EncounterAttackerIndex;
            Assert.GreaterOrEqual(attacker,8,"first warning on the actual pack lane");
            Assert.Greater(land.Zmm,start,"normal forward movement required");
            Assert.Greater(observed,1);
            // Observe after LateUpdate has processed this warning.
            yield return null;
            Assert.AreEqual(attacker,land.EncounterAttackerIndex);
            Assert.Greater(land.EncounterWindup,0,"still in the same warning");
            TestContext.WriteLine($"LIVE871 frames={observed} moved={land.Zmm-start} attacker={attacker} remaining={land.EncounterWindup}");
            ObserveRoad871("live");
            bool visible=AttackFits871(attacker);
            bool combat=rig.Automatic&&rig.Framing==HeroFraming.Combat;
            rig.ZoomSteps(1f);
            yield return null;
            Assert.IsFalse(rig.Automatic,"manual zoom survives active combat");
            Assert.AreEqual(HeroFraming.Manual,rig.Framing);
            Assert.IsFalse((bool)Read(runtime,"_storageFault"));
            Assert.IsTrue(combat,"automatic camera must recognize an attacking pack");
            Assert.IsTrue(visible,"keep hero, attacker and warning visible on a live approach");
        }

        [UnityTest,Timeout(1200000)]
        public IEnumerator LivePackBattleHasAnimationSoundRecoilAndPersistentReward()
        {
            yield return OpenPackVillage871();
            var land=Land(runtime);Assert.AreEqual(27,land.EncounterCount);Assert.IsTrue(((Canvas)Read(runtime,"_resourceHudCanvas")).enabled);
            var atmosphere=(AshenAtmosphere)Read(runtime,"_atmosphere");Assert.IsTrue(atmosphere.HasMedia,"original installed media library required, no fallback");
            yield return WalkPackSite();
            for(int t=0;t<100&&land.ActiveEncounterIndex<8;t++){CombatStep(false,false);if(t%8==0)yield return null;}
            Assert.GreaterOrEqual(land.ActiveEncounterIndex,8,"actual pack aggro");
            int first=land.ActiveEncounterIndex;
            var group=Enumerable.Range(8,land.EncounterCount-8).Where(i=>land.EncounterAt(i).HomeX==land.EncounterAt(first).HomeX&&land.EncounterAt(i).HomeZ==land.EncounterAt(first).HomeZ).ToArray();
            Assert.AreEqual(3,group.Length,"actual three member pack");
            foreach(int i in group)Assert.IsTrue(Rigs(i).Any(a=>a.runtimeAnimatorController!=null&&a.HasState(0,Animator.StringToHash("Attack"))),"original enemy rig attack state "+i);
            int hp=land.ExpeditionHealth;bool attackInView=false;bool sawCue=false,sawAttack=false,sawHurt=false;long recoil=0;
            for(int t=0;t<180&&!sawHurt;t++)
            {
                long x=land.Xmm,z=land.Zmm;int oldHp=land.ExpeditionHealth;
                CombatStep(false,false,false);
                if(land.EncounterWindup>0&&land.EncounterAttackerIndex>=8)
                {
                    int attacker=land.EncounterAttackerIndex;
                    if(atmosphere.LastEffectKey.StartsWith("windup_"))
                    {sawCue=true;yield return new WaitForSeconds(.12f);bool attack=Rigs(attacker).Any(IsAttack);if(attack&&!sawAttack){CaptureBattle();ObserveRoad871("attack");attackInView=AttackFits871(attacker);}sawAttack|=attack;}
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
            Assert.IsTrue(attackInView,"Keep the hero, attacker and red warning in view during the first pack windup");
            TestContext.WriteLine("NATIVE_TRIPLE_PASS group="+string.Join(",",group)+" recoilSquaredMm="+recoil+" cue="+sawCue+" attack="+sawAttack+" hurt="+sawHurt+" impact="+hitSound+" particles="+particles+" cameraFrames="+frames);
        }

        // QA capture after the original stream completes. Do not pan or recenter the live camera.
        void ObserveRoad871(string label)
        {
            var land=Land(runtime);var hero=Hero(runtime);var camera=(Camera)Read(runtime,"_camera");
            Assert.IsTrue(camera.isActiveAndEnabled && camera.cullingMask!=0);
            Assert.IsTrue(((Canvas)Read(runtime,"_resourceHudCanvas")).isActiveAndEnabled);
            Assert.IsFalse((bool)Read(runtime,"_storageFault"));
            var p=camera.WorldToViewportPoint(hero.position);
            Assert.IsTrue(p.z>0&&p.x>0&&p.x<1&&p.y>0&&p.y<1,"hero must be on screen at "+label);
            var view=(Array)Read(runtime,"_wildwoodViews");
            Assert.AreEqual(land.EncounterCount,view.Length);
            var planes=GeometryUtility.CalculateFrustumPlanes(camera);
            int near=0,live=0,inFrustum=0;
            for(int i=0;i<view.Length;++i)
            {
                long dx=land.EncounterX(i)-land.Xmm,dz=land.EncounterZ(i)-land.Zmm;
                bool expected=!land.EncounterAt(i).Mansion&&land.EncounterHealth(i)>0&&dx*dx+dz*dz<78000L*78000;
                if(expected)near++;
                var v=view.GetValue(i);
                var tx=v==null?null:(Transform)v.GetType().GetField("Root").GetValue(v);
                bool present=tx!=null&&tx.gameObject.activeInHierarchy;
                Assert.AreEqual(expected,present,"active enemy view "+i+" at "+label);
                if(!present)continue;
                live++;
                var parts=tx.GetComponentsInChildren<Renderer>().Where(r=>r.enabled&&
                    ((camera.cullingMask&(1<<r.gameObject.layer))!=0)&&(r is SkinnedMeshRenderer||r is MeshRenderer)).ToArray();
                Assert.IsNotEmpty(parts,"no visible rig on "+i);
                bool inside=parts.Any(r=>GeometryUtility.TestPlanesAABB(planes,r.bounds));
                if(inside)inFrustum++;
                var screen=camera.WorldToViewportPoint(tx.position+Vector3.up);
                TestContext.WriteLine($"ACTOR871 {label} id={i} frustum={inside} centre={screen:F3} dist2={dx*dx+dz*dz}");
            }
            TestContext.WriteLine($"HILL871 {label} player={land.Xmm},{land.Ymm},{land.Zmm} hero={p:F3} nearby={near} active={live} inFrustum={inFrustum} attacker={land.EncounterAttackerIndex}");
            string dir=Environment.GetEnvironmentVariable("ARE_878_EVIDENCE_DIR");
            if(string.IsNullOrEmpty(dir))return;
            var target=RenderTexture.GetTemporary(960,600,24);
            var oldTarget=camera.targetTexture;var prior=RenderTexture.active;var rect=camera.rect;float aspect=camera.aspect;
            var pixels=new Texture2D(960,600,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=target;camera.rect=new Rect(0,0,1,1);camera.aspect=1.6f;
                camera.Render();RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,960,600),0,0);pixels.Apply();
                string path=System.IO.Path.Combine(dir,"wildwood-"+label+".png");
                var bytes=pixels.EncodeToPNG();
                using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    output.Write(bytes,0,bytes.Length);
                Assert.IsTrue(pixels.GetPixels32().Any(c=>c.r+c.g+c.b>60),"empty camera image "+label);
            }
            finally
            {
                camera.targetTexture=oldTarget;camera.rect=rect;camera.aspect=aspect;
                RenderTexture.active=prior;RenderTexture.ReleaseTemporary(target);Object.Destroy(pixels);
            }
        }

        [UnityTest,Timeout(900000)]
        public IEnumerator Issue871VillageToFirstHillUsesRealPavingStonesAndEncounterViews()
        {
            Assert.AreEqual("OuroborosCollective",Application.companyName);
            var source=AssetDatabase.LoadAssetAtPath<TextAsset>(Fixture+"actual-unlocked-village.txt");Assert.IsNotNull(source);
            previous=SceneManager.GetActiveScene();old=previous.GetRootGameObjects().Where(r=>r.GetComponent<ArenaRuntime>()!=null||r.GetComponentsInChildren<Camera>(true).Length!=0||r.GetComponentsInChildren<Light>(true).Length!=0||r.GetComponentsInChildren<Renderer>(true).Length!=0).ToArray();
            active=old.Select(r=>r.activeSelf).ToArray();foreach(var r in old)r.SetActive(false);
            qaSlot.Acquire(Slot);PlayerPrefs.SetString(Slot,source.text);PlayerPrefs.Save();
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
            yield return null;
            var zone=SceneManager.GetSceneByPath(Zone);
            Assert.AreEqual(zone,SceneManager.GetActiveScene());
            var world=zone.GetRootGameObjects().Single(r=>r.name=="Wildwood");
            var trail=world.transform.Find("Wildwood - Pilgerpflaster");Assert.IsNotNull(trail);
            var path=trail.Find("Art_WildwoodPilgerpfad").GetComponent<MeshFilter>();
            var props=trail.Find(PathDressing.PilgrimHolder);Assert.IsNotNull(props);
            var slate=Resources.Load<Material>("ARE/Borderland/RoughSlate");
            Assert.IsNotNull(slate);Assert.IsNotNull(slate.shader);
            Assert.IsTrue(slate.shader.isSupported&&!ShaderUtil.ShaderHasError(slate.shader));
            Assert.AreEqual("ARE/World/Schneeasche",slate.shader.name);
            Assert.AreEqual("UniversalPipeline",slate.GetTag("RenderPipeline",false));
            Assert.IsTrue(slate.HasProperty("_Mask"));
            Assert.AreEqual("9502f1bb3ebea6f098bd0e737259fd06",AssetDatabase.AssetPathToGUID(
                AssetDatabase.GetAssetPath(slate.GetTexture("_Mask"))));
            int rebound=0;float nearest=float.PositiveInfinity;
            foreach(var renderer in props.GetComponentsInChildren<MeshRenderer>())
            foreach(var material in renderer.sharedMaterials)
            {
                Assert.IsNotNull(material,renderer.name);
                Assert.IsFalse(material.mainTexture!=null&&material.mainTexture.name=="TEXTURE"&&
                    (material.name=="WegStein"||material.name.StartsWith("BASIC MATERIAL",StringComparison.Ordinal)),renderer.name);
                if(material==slate&&renderer.enabled)
                {
                    rebound++;
                    nearest=Mathf.Min(nearest,Vector3.Distance(Hero(runtime).position,renderer.bounds.center));
                }
            }
            TestContext.WriteLine($"STONES871 slots={rebound} nearest={nearest:F2} shader={slate.shader.name} texture={slate.GetTexture("_Mask").name}");
            Assert.Greater(rebound,0);Assert.IsFalse(float.IsInfinity(nearest));
            var vertices=path.sharedMesh.vertices;Assert.AreEqual(366,vertices.Length);
            var origin=new Vector3(OpenWorldPilotProjection.WildwoodOffsetXmm*.001f,
                OpenWorldPilotProjection.WildwoodOffsetYmm*.001f,OpenWorldPilotProjection.WildwoodOffsetZmm*.001f);
            var measure=typeof(ResourceLandPlayTests).GetMethod("MeasuredPavingTop",BindingFlags.NonPublic|BindingFlags.Static);
            Assert.IsNotNull(measure);
            long startX=land.Xmm;int moving=0,samples=0;
            ObserveRoad871("arrival");
            // Steer continuously. A low frame rate may advance several real ticks in one frame.
            // Compare each displayed pose with the actual mesh, not a resampled road height.
            int centre=1;int checkpoint=1;
            try
            {
                for(int frame=0;frame<900&&centre<=23;frame++)
                {
                    var aim=path.transform.TransformPoint(vertices[centre*3+1])-origin;
                    long dx=Mathf.RoundToInt(aim.x*1000)-land.Xmm,dz=Mathf.RoundToInt(aim.z*1000)-land.Zmm;
                    long reach=centre==23?1050:1400;
                    if(dx*dx+dz*dz<=reach*reach){centre++;continue;}
                    long scale=Math.Max(Math.Abs(dx),Math.Abs(dz));
                    runtime.ScriptMove((dx*10000/scale,dz*10000/scale));
                    long lastX=land.Xmm,lastZ=land.Zmm;
                    yield return null;
                    Assert.IsTrue(ReferenceEquals(land,Land(runtime))&&!Busy(runtime));
                    if(lastX!=land.Xmm||lastZ!=land.Zmm)moving++;
                    Assert.IsTrue(land.CanStand(land.Xmm,land.Zmm),"fixed movement left walkable ground");
                    var feet=Hero(runtime).position-Vector3.up*1.05f;
                    var core=origin+new Vector3(land.Xmm*.001f,land.Ymm*.001f,land.Zmm*.001f);
                    Assert.LessOrEqual(Vector2.Distance(new Vector2(feet.x,feet.z),new Vector2(core.x,core.z)),.85f,"one interpolated step");
                    float top=(float)measure.Invoke(null,new object[]{path,feet,feet.y-1f});
                    Assert.AreEqual(top,feet.y,.004f,"visible paving contact "+centre);
                    samples++;
                    if(centre>=checkpoint*7&&checkpoint<=3)ObserveRoad871("road"+checkpoint++);
                }
            }
            finally { if(runtime!=null)runtime.ScriptMove((0,0)); }
            Assert.AreEqual(24,centre,"hill must be traversable on the authored route");
            Assert.Greater(land.Xmm-startX,14000L);Assert.Greater(moving,0);Assert.AreEqual(4,checkpoint);
            yield return Until(()=>!(bool)Read(runtime,"_resourceUnsaved"),30,"walk checkpoint");
            ObserveRoad871("crest");
            Assert.IsTrue(g.Progression.ResourceLandRoute.HasValue);
            long x=land.Xmm,z=land.Zmm;
            TestContext.WriteLine($"GROUND871 checked={samples} moving={moving} deltaX={x-startX}");
            yield return ColdRestart();yield return Until(()=>Land(runtime)!=null&&!Busy(runtime),180,"hill cold restart",false);
            yield return null;
            Assert.AreEqual(x,Land(runtime).Xmm);Assert.AreEqual(z,Land(runtime).Zmm);
            ObserveRoad871("resume");
        }
    }
}
#endif
