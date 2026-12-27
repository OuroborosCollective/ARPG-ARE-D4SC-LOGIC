#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEditor;
using NUnit.Framework;
using AreArpg.Core;
using AreArpg.UnityClient;
using Object=UnityEngine.Object;

namespace AreArpg.PlayMode.Tests
{
    public sealed class OpenWorldFjordGuestRightRuntimeTests
    {
        readonly PilotQaSaveSlot qaSlot=new PilotQaSaveSlot();
        const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        const string Slot="ARE_OPENWORLD_PILOT_QA_FJORD_GUEST_RIGHT";
        const string Fixture="Assets/Tests/PlayMode/AlchemistHutFixture/escort-accepted-courtyard.txt";
        ArenaRuntime runtime;Scene previous,w;GameObject[] old;bool[] active;float oldScale;int ticks;
        static object Read(ArenaRuntime r,string field)=>typeof(ArenaRuntime).GetField(field,Hidden).GetValue(r);
        ArenaSimulation Game()=>(ArenaSimulation)Read(runtime,"_game");
        Transform Hero()=>(Transform)Read(runtime,"_hero");
        ArenaRuntime Open(Scene scene)
        {
            SceneManager.SetActiveScene(scene);var host=new GameObject("ARE actual Fjord guest-right runtime");host.SetActive(false);
            var r=host.AddComponent<ArenaRuntime>();typeof(ArenaRuntime).GetField("EditorTestSaveKey",Hidden).SetValue(r,Slot);host.SetActive(true);return r;
        }
        void Pose()
        {
            var g=Game();var p=OpenWorldPilotProjection.Capture(g);
            Assert.AreEqual(OpenWorldPilotProjection.Space.HiddenFjordTechnical,p.Location);Assert.IsTrue(p.HasWorldPose);
            Assert.AreEqual(p.WorldXmm*.001f,Hero().position.x,.06f);Assert.AreEqual(p.WorldZmm*.001f,Hero().position.z,.06f);
            Assert.IsFalse((bool)Read(runtime,"_storageFault"));Assert.AreNotEqual(0,((Camera)Read(runtime,"_camera")).cullingMask);
        }
        void Tick(long x,long z)
        {
            runtime.ScriptMove((x,z));typeof(ArenaRuntime).GetField("_pilotHiddenFjordAccumulator",Hidden).SetValue(runtime,.1f);
            Assert.IsTrue((bool)typeof(ArenaRuntime).GetMethod("PollPilotHiddenFjord",Hidden).Invoke(runtime,null));
            ((ArenaCameraRig)Read(runtime,"_cameraRig")).AdvancePresentation(.1f);ticks++;Pose();
        }
        bool Queue()
        {
            var m=typeof(ArenaRuntime).GetMethod("QueuePilotFjordGuestAction",Hidden);
            Assert.IsNotNull(m,"actual player choice dispatch must exist");
            return (bool)m.Invoke(runtime,null);
        }
        void Show(string name,bool expected)
        {
            var root=GameObject.Find("ARE Fjord guest-right source");
            Assert.IsNotNull(root,"actual measured guest-right surface must be rendered");
            var child=root.GetComponentsInChildren<Transform>(true).SingleOrDefault(t=>t.name==name);
            Assert.IsNotNull(child,name+" source object");
            Assert.AreEqual(expected,child.gameObject.activeInHierarchy,name+" stage visibility");
            Assert.Greater(child.GetComponentsInChildren<MeshRenderer>(true).Length,0);
        }
        void Actor(string name,bool expected)
        {
            var obj=GameObject.Find(name);Assert.AreEqual(expected,obj!=null,name);
            if(expected)Assert.Greater(obj.GetComponentsInChildren<Renderer>(true).Length,0);
        }
        void CaptureFrame(string place)
        {
            var camera=(Camera)Read(runtime,"_camera");
            var prior=camera.targetTexture;var activeRT=RenderTexture.active;
            var target=RenderTexture.GetTemporary(960,540,24);
            var shot=new Texture2D(960,540,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=target;camera.Render();RenderTexture.active=target;
                shot.ReadPixels(new Rect(0,0,960,540),0,0);shot.Apply(false);
                var dir=Application.temporaryCachePath;
                var file=System.IO.Path.Combine(dir,"actual_fjord_guest_"+place+"_native.png");
                var pixels=shot.EncodeToPNG();Assert.Greater(pixels.Length,10000);
                System.IO.File.WriteAllBytes(file,pixels);TestContext.WriteLine("FJORD_GUEST_NATIVE_FRAME "+place+" bytes="+pixels.Length);
            }
            finally{camera.targetTexture=prior;RenderTexture.active=activeRT;RenderTexture.ReleaseTemporary(target);Object.Destroy(shot);}
        }
        void VerifyOwnerGuard()
        {
            var obj=GameObject.Find("ARE Fjord lodging guard - Hirschwacht");Assert.IsNotNull(obj);
            var skin=obj.GetComponentsInChildren<SkinnedMeshRenderer>().Single();
            Assert.AreEqual(85266L,Enumerable.Range(0,skin.sharedMesh.subMeshCount).Sum(i=>(long)skin.sharedMesh.GetIndexCount(i)/3));
            Assert.IsTrue(obj.GetComponentsInChildren<Transform>().Any(x=>x.name=="Hirschwacht_V2_InPlace"));
            Assert.AreEqual(0,obj.GetComponentsInChildren<Collider>().Length);
            var a=BodyAnimator(obj.name);Assert.IsFalse(a.avatar.isHuman);Assert.AreEqual(1,a.GetInteger("Stance"));
            Assert.AreEqual(Animator.StringToHash("Guard_Shield"),a.GetCurrentAnimatorStateInfo(0).shortNameHash);
            Assert.Greater(a.GetComponentsInChildren<Transform>().Single(x=>x.name=="Shield").localScale.magnitude,.5f);
            Assert.Greater(a.GetComponentsInChildren<Transform>().Single(x=>x.name=="Blade").localScale.magnitude,.5f);
            Assert.AreEqual(OpenWorldPilotFjordGuestLayout.GuardX*.001f,obj.transform.position.x,.02f);
            Assert.AreEqual(OpenWorldPilotFjordGuestLayout.GuardZ*.001f,obj.transform.position.z,.02f);
            var surf=(OpenWorldPilotHiddenFjordSurface)Read(runtime,"_pilotHiddenFjordSurface");
            Assert.IsTrue(surf.TryGround(obj.transform.position.x,obj.transform.position.z,out float ground));
            Assert.AreEqual(ground,obj.transform.position.y,.02f);
        }
        IEnumerator CaptureOwnerGuard()
        {
            VerifyOwnerGuard();var obj=GameObject.Find("ARE Fjord lodging guard - Hirschwacht");
            var camera=(Camera)Read(runtime,"_camera");var rig=(ArenaCameraRig)Read(runtime,"_cameraRig");
            var priorPos=camera.transform.position;var priorRot=camera.transform.rotation;var enabled=rig.enabled;
            var target=RenderTexture.GetTemporary(960,540,24);var oldTarget=camera.targetTexture;
            try
            {
                rig.enabled=false;camera.transform.position=obj.transform.position+obj.transform.forward*3.8f+obj.transform.right*.85f+Vector3.up*1.45f;
                camera.transform.LookAt(obj.transform.position+Vector3.up*1.05f);camera.targetTexture=target;
                yield return new WaitForSecondsRealtime(.35f);
                long max=0;int valid=0;
                using(var tris=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render,"Triangles Count",1))
                {
                    for(int i=0;i<24;i++){yield return null;long v=Math.Max((long)UnityStats.triangles,tris.Valid?tris.LastValue:0);if(v>0){valid++;max=Math.Max(max,v);}}
                }
                Assert.GreaterOrEqual(valid,12,"real renderer frame counters");Assert.LessOrEqual(max,2530000L,"actual frame budget at the new guard");
                TestContext.WriteLine("FJORD_OWNER_GUARD_RENDER trianglesMax="+max+" validFrames="+valid);
                CaptureFrame("hirschwacht_guard");
            }
            finally{camera.targetTexture=oldTarget;camera.transform.SetPositionAndRotation(priorPos,priorRot);rig.enabled=enabled;RenderTexture.ReleaseTemporary(target);rig.SnapToTarget();}
        }
        IEnumerator Walk(long tx,long tz,bool furnished)
        {
            var v=Game().Progression.PilotHiddenFjordVisit.Value;
            (long,long) Cell(long x,long z)=>(328500+(long)Math.Round((x-328500)/500.0,MidpointRounding.AwayFromZero)*500,530000+(long)Math.Round((z-530000)/500.0,MidpointRounding.AwayFromZero)*500);
            bool Stand(long x,long z)=>OpenWorldPilotFjordGuestLayout.CanStand(x,z,furnished);
            var start=Cell(v.WorldXmm,v.WorldZmm);var end=Cell(tx,tz);Assert.IsTrue(Stand(start.Item1,start.Item2)&&Stand(end.Item1,end.Item2));
            var before=new Dictionary<(long,long),(long,long)>{[start]=start};var q=new Queue<(long,long)>();q.Enqueue(start);
            while(q.Count>0&&!before.ContainsKey(end))
            {
                var c=q.Dequeue();
                foreach(var n in new[]{(c.Item1-500,c.Item2),(c.Item1+500,c.Item2),(c.Item1,c.Item2-500),(c.Item1,c.Item2+500)})
                    if(!before.ContainsKey(n)&&Stand(n.Item1,n.Item2)&&Math.Abs(OpenWorldPilotHiddenFjordLayout.GroundMm(n.Item1,n.Item2)-OpenWorldPilotHiddenFjordLayout.GroundMm(c.Item1,c.Item2))<=190)
                    {before[n]=c;q.Enqueue(n);}
            }
            Assert.IsTrue(before.ContainsKey(end),"connected actual guest path");
            var path=new List<(long,long)>();for(var n=end;n!=start;n=before[n])path.Add(n);path.Reverse();path.Insert(0,start);path.Add((tx,tz));
            foreach(var p in path)
            {
                for(int cap=0;;cap++)
                {
                    v=Game().Progression.PilotHiddenFjordVisit.Value;long dx=p.Item1-v.WorldXmm,dz=p.Item2-v.WorldZmm;
                    if(Math.Sqrt((double)dx*dx+(double)dz*dz)<=340)break;
                    Assert.Less(cap,120,"actual physical route "+p);
                    var angle=Math.Atan2(dz,dx);long bx=0,bz=0;double best=double.MaxValue;
                    foreach(var off in new[]{0,15,-15,30,-30,45,-45,60,-60,90,-90,120,-120,150,-150,180})
                    {
                        double theta=angle+off*Math.PI/180;long ix=(long)(Math.Cos(theta)*10000),iz=(long)(Math.Sin(theta)*10000);
                        long mag=(long)Math.Sqrt((double)(ix*ix+iz*iz));if(mag==0)continue;
                        long mx=ArenaSimulation.PlayerSpeedMmPerTick*(ix*10000/mag)/10000,mz=ArenaSimulation.PlayerSpeedMmPerTick*(iz*10000/mag)/10000;
                        int checks=(int)Math.Max(1,(Math.Max(Math.Abs(mx),Math.Abs(mz))+99)/100);
                        bool clear=true;for(int k=1;k<=checks;k++)if(!Stand(v.WorldXmm+mx*k/checks,v.WorldZmm+mz*k/checks)){clear=false;break;}
                        if(!clear)continue;double dist=(double)(dx-mx)*(dx-mx)+(double)(dz-mz)*(dz-mz);
                        if(dist<best){best=dist;bx=ix;bz=iz;}
                    }
                    Assert.Less(best,double.MaxValue);Tick(bx,bz);if(ticks%8==0)yield return null;
                }
            }
            runtime.ScriptMove((0,0));Tick(0,0);
        }
        IEnumerator ColdRestart()
        {
            runtime.ScriptMove((0,0));typeof(ArenaRuntime).GetMethod("SaveCharacter",Hidden,null,Type.EmptyTypes,null).Invoke(runtime,null);
            Object.DestroyImmediate(runtime.gameObject);runtime=null;yield return null;SceneManager.SetActiveScene(previous);yield return SceneManager.UnloadSceneAsync(w);
            w=SceneManager.CreateScene("AshenEntry");runtime=Open(w);yield return null;Pose();
        }
        [SetUp]
        public void CaptureTimeScale(){oldScale=Time.timeScale;}

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale=oldScale;if(runtime!=null){runtime.ScriptMove(null);Object.DestroyImmediate(runtime.gameObject);}
            if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);
            if(w.IsValid()&&w.isLoaded&&SceneManager.sceneCount>1)yield return SceneManager.UnloadSceneAsync(w);
            if(old!=null)for(int i=0;i<old.Length;i++)if(old[i]!=null)old[i].SetActive(active[i]);
            qaSlot.Release();
        }
        static Animator BodyAnimator(string host)
        {
            var obj=GameObject.Find(host);Assert.IsNotNull(obj,host);
            var anim=obj.GetComponentsInChildren<Animator>(true).FirstOrDefault(a=>a.avatar!=null&&a.avatar.isValid);
            Assert.IsNotNull(anim,host+" valid imported rig avatar");
            TestContext.WriteLine("LIVE_GUEST_RIG "+host+" human="+anim.avatar.isHuman+" controller="+anim.runtimeAnimatorController?.name+" hierarchy="+anim.transform.name);
            Assert.IsFalse(anim.applyRootMotion,host+" no root motion");
            Assert.IsTrue(PassiveArtVisuals.HasPlayableClip(anim.runtimeAnimatorController),host+" playable clip");
            return anim;
        }
        static float ArmDown(Animator a,HumanBodyBones upper,HumanBodyBones lower)
        {
            Transform u,l;
            if(a.avatar.isHuman){u=a.GetBoneTransform(upper);l=a.GetBoneTransform(lower);}
            else
            {
                string side=upper==HumanBodyBones.LeftUpperArm?"_l":"_r";
                var bones=a.GetComponentsInChildren<Transform>(true);
                u=bones.FirstOrDefault(b=>b.name=="upperarm"+side);
                l=bones.FirstOrDefault(b=>b.name=="lowerarm"+side);
            }
            Assert.IsNotNull(u,"imported upper arm");Assert.IsNotNull(l,"imported lower arm");
            return Vector3.Dot((l.position-u.position).normalized,Vector3.down);
        }
        [UnityTest,Timeout(120000)]
        public IEnumerator ActualCemeteryGroundKeepsSourceTerrainAndGuestPath()
        {
            Assert.AreEqual("OuroborosCollective",Application.companyName);
            var source=AssetDatabase.LoadAssetAtPath<TextAsset>(Fixture);Assert.IsNotNull(source);
            Time.timeScale=0;previous=SceneManager.GetActiveScene();
            old=previous.GetRootGameObjects().Where(r=>r.GetComponent<ArenaRuntime>()!=null||r.GetComponentsInChildren<Camera>(true).Length!=0||r.GetComponentsInChildren<Light>(true).Length!=0||r.GetComponentsInChildren<Renderer>(true).Length!=0).ToArray();
            active=old.Select(r=>r.activeSelf).ToArray();foreach(var r in old)r.SetActive(false);
            qaSlot.Acquire(Slot);PlayerPrefs.SetString(Slot,source.text.Trim());PlayerPrefs.Save();
            w=SceneManager.CreateScene("AshenEntry");runtime=Open(w);yield return null;Pose();
            var surface=(OpenWorldPilotHiddenFjordSurface)Read(runtime,"_pilotHiddenFjordSurface");
            Assert.IsNotNull(surface);Assert.AreEqual(2,surface.GroundColliderCount);Assert.AreEqual(47,surface.InstanceCount);Assert.AreEqual(124936L,surface.PlacedTriangles);
            var originalAsh=AssetDatabase.LoadAssetAtPath<Material>("Assets/PrivateArt/Aschenwacht_II_Game/Materials/Ash.mat");
            var originalSlate=AssetDatabase.LoadAssetAtPath<Material>("Assets/PrivateArt/Aschenwacht_II_Game/OssuaryStone/Moosschiefer.mat");
            Assert.IsNotNull(originalAsh);Assert.IsNotNull(originalSlate);
            var before=Game().Progression.SaveString();
            var ash=surface.Root.transform.Find("Actual Aschenzoll western terrain patch").GetComponent<MeshRenderer>();
            var slate=surface.Root.transform.Find("Source-edge coastal embankment, not separate travel authority").GetComponent<MeshRenderer>();
            Assert.IsNotNull(ash);Assert.IsNotNull(slate);
            foreach(var pair in new[]{(ash,originalAsh),(slate,originalSlate)})
            {
                var m=pair.Item1.sharedMaterial;var original=pair.Item2;
                Assert.AreNotSame(original,m,"only an isolated visual instance, no original material edits");
                Assert.AreSame(original.GetTexture("_BaseMap"),m.GetTexture("_BaseMap"),"real Pallisade cemetery albedo");
                Assert.AreSame(original.GetTexture("_BumpMap"),m.GetTexture("_BumpMap"),"real Pallisade cemetery normal");
                Assert.IsTrue(m.IsKeywordEnabled("_NORMALMAP"));
                Assert.AreEqual(new Vector2(4,4),m.GetTextureScale("_BaseMap"),"4m repeated source texture across original 16m UV tile");
                Assert.AreNotEqual(original.GetTextureScale("_BaseMap"),m.GetTextureScale("_BaseMap"),"no source material mutation");
                Assert.IsNotNull(pair.Item1.GetComponent<MeshCollider>());Assert.AreSame(pair.Item1.GetComponent<MeshFilter>().sharedMesh,pair.Item1.GetComponent<MeshCollider>().sharedMesh);
                TestContext.WriteLine("FJORD_GROUND_NATIVE "+pair.Item1.name+" albedo="+m.GetTexture("_BaseMap").name+" normal="+m.GetTexture("_BumpMap").name+" scale="+m.GetTextureScale("_BaseMap"));
            }
            // Original world-aligned UVs cover the narrow approach and four non-collider house foundations.
            // Their former pale materials must not leave seams across the real ash floor.
            var continuation=surface.Root.GetComponentsInChildren<MeshRenderer>().Where(r=>
                r.name=="Actual source-ground narrow approach from station west edge"||
                r.name.StartsWith("Terrain-conforming foundation ",StringComparison.Ordinal)).ToArray();
            Assert.AreEqual(5,continuation.Length,"one approach and four original house pads");
            foreach(var renderer in continuation)
            {
                Assert.AreSame(originalAsh.GetTexture("_BaseMap"),renderer.sharedMaterial.GetTexture("_BaseMap"),renderer.name+" seamless original ash");
                Assert.AreSame(ash.sharedMaterial,renderer.sharedMaterial,"shared material and world UV preserve seam");
                Assert.IsNull(renderer.GetComponent<MeshCollider>(),"no new collision owner");
                TestContext.WriteLine("FJORD_GROUND_CONTINUITY "+renderer.name);
            }
            Assert.AreEqual(before,Game().Progression.SaveString(),"materials do not change authority");
            yield return Walk(OpenWorldPilotFjordGuestLayout.MeetingX,OpenWorldPilotFjordGuestLayout.MeetingZ,false);
            runtime.ScriptMove((0,0));Time.timeScale=1;yield return new WaitForSeconds(.45f);Time.timeScale=0;Pose();
            CaptureFrame("cemetery_ground_continuous_assembly");
            yield return ColdRestart();Pose();
            var after=(OpenWorldPilotHiddenFjordSurface)Read(runtime,"_pilotHiddenFjordSurface");
            Assert.AreEqual(124936L,after.PlacedTriangles);Assert.AreEqual(2,after.GroundColliderCount);
            Assert.AreSame(originalAsh.GetTexture("_BaseMap"),after.Root.transform.Find("Actual Aschenzoll western terrain patch").GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_BaseMap"));
        }
        [UnityTest,Timeout(120000)]
        public IEnumerator ActualRunningGuestActorsIdleAndEscortLocomote()
        {
            Assert.AreEqual("OuroborosCollective",Application.companyName);
            var source=AssetDatabase.LoadAssetAtPath<TextAsset>(Fixture);Assert.IsNotNull(source);
            Time.timeScale=0;previous=SceneManager.GetActiveScene();
            old=previous.GetRootGameObjects().Where(r=>r.GetComponent<ArenaRuntime>()!=null||r.GetComponentsInChildren<Camera>(true).Length!=0||r.GetComponentsInChildren<Light>(true).Length!=0||r.GetComponentsInChildren<Renderer>(true).Length!=0).ToArray();
            active=old.Select(r=>r.activeSelf).ToArray();foreach(var r in old)r.SetActive(false);
            qaSlot.Acquire(Slot);PlayerPrefs.SetString(Slot,source.text.Trim());PlayerPrefs.Save();
            w=SceneManager.CreateScene("AshenEntry");runtime=Open(w);yield return null;Pose();
            var actor=BodyAnimator("ARE Meisteralchemist - journey escort");
            var speaker=BodyAnimator("ARE Fjord village speaker - source stand-in");
            runtime.ScriptMove((0,0));Time.timeScale=1;yield return new WaitForSeconds(.45f);
            var clips=actor.GetCurrentAnimatorClipInfo(0);
            float left=ArmDown(actor,HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm),right=ArmDown(actor,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm);
            TestContext.WriteLine("LIVE_GUEST_IDLE controller="+actor.runtimeAnimatorController.name+" clips="+string.Join(",",clips.Select(c=>c.clip.name))+" leftDown="+left+" rightDown="+right+" speakerDown="+ArmDown(speaker,HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm));
            foreach(var clip in actor.runtimeAnimatorController.animationClips)
            {
                foreach(var binding in AnimationUtility.GetCurveBindings(clip).Where(b=>b.path.IndexOf("upperarm",StringComparison.OrdinalIgnoreCase)>=0||b.path.IndexOf("pelvis",StringComparison.OrdinalIgnoreCase)>=0).Take(20))
                    TestContext.WriteLine("LIVE_GUEST_CURVE "+binding.path+" "+binding.propertyName+" binds="+(actor.transform.Find(binding.path)!=null));
            }
            foreach(var bone in actor.GetComponentsInChildren<Transform>(true).Where(b=>b.name.IndexOf("upperarm",StringComparison.OrdinalIgnoreCase)>=0||b.name=="pelvis"))
                TestContext.WriteLine("LIVE_GUEST_BONE "+AnimationUtility.CalculateTransformPath(bone,actor.transform));
            Assert.IsNotEmpty(clips,"genuine idle animation sampled in live Unity");
            Assert.Greater(Mathf.Max(left,right),.25f,"no T-pose in actual running idle");
            Assert.IsTrue(actor.parameters.Any(p=>p.name=="MoveMagnitude"&&p.type==AnimatorControllerParameterType.Float),"the escort needs the existing idle/walk control, not an idle-only vendor controller");
            var from=Game().Progression.PilotHiddenFjordVisit.Value;
            Assert.IsTrue(OpenWorldPilotFjordGuestLayout.CanStand(from.WorldXmm,from.WorldZmm+620,false));
            runtime.ScriptMove((0,10000));bool locomotion=false;float movement=0;
            for(int i=0;i<30;i++)
            {
                yield return null;
                movement=Mathf.Max(movement,actor.GetFloat("MoveMagnitude"));
                locomotion|=actor.GetCurrentAnimatorClipInfo(0).Any(c=>c.clip.name=="EntryMove"||c.clip.name.IndexOf("walk",StringComparison.OrdinalIgnoreCase)>=0||c.clip.name.IndexOf("run",StringComparison.OrdinalIgnoreCase)>=0);
                if(Game().Progression.PilotHiddenFjordVisit.Value.WorldZmm-from.WorldZmm>=1860&&locomotion)break;
            }
            runtime.ScriptMove((0,0));yield return new WaitForSeconds(.5f);Pose();Time.timeScale=0;
            var at=Game().Progression.PilotHiddenFjordVisit.Value;
            TestContext.WriteLine("LIVE_GUEST_MOVE distance="+(at.WorldZmm-from.WorldZmm)+" magnitude="+movement+" walk="+locomotion);
            Assert.Greater(at.WorldZmm-from.WorldZmm,620L,"actual player movement");
            Assert.Greater(movement,.5f,"accepted movement reaches native animator");
            Assert.IsTrue(locomotion,"real locomotion clip evaluated");
            Assert.Less(actor.GetFloat("MoveMagnitude"),.1f,"back to idle");
            CaptureFrame("live_animation");
        }
        [UnityTest,Timeout(300000)]
        public IEnumerator GenuineGuestPetitionFurnishesAndGuardsBeforeHearingCrescent()
        {
            Assert.AreEqual("OuroborosCollective",Application.companyName);
            var source=AssetDatabase.LoadAssetAtPath<TextAsset>(Fixture);Assert.IsNotNull(source);
            Time.timeScale=0;previous=SceneManager.GetActiveScene();
            old=previous.GetRootGameObjects().Where(r=>r.GetComponent<ArenaRuntime>()!=null||r.GetComponentsInChildren<Camera>(true).Length!=0||r.GetComponentsInChildren<Light>(true).Length!=0||r.GetComponentsInChildren<Renderer>(true).Length!=0).ToArray();
            active=old.Select(r=>r.activeSelf).ToArray();foreach(var r in old)r.SetActive(false);
            qaSlot.Acquire(Slot);PlayerPrefs.SetString(Slot,source.text.Trim());PlayerPrefs.Save();
            w=SceneManager.CreateScene("AshenEntry");runtime=Open(w);yield return null;Pose();
            Assert.IsTrue(Game().Progression.EnteredAlchemistFjordFissure&&Game().Progression.AcceptedAlchemistEscape);
            Assert.IsFalse(Game().Progression.AlchemistFluchtProtectionFulfilled);
            Show("Fjord covered assembly shelter",true); // RED: actual new source absent until bound
            Show("Fjord actual lodging tent",true);Show("Fjord furnished bed",false);Show("Fjord furnished table",false);
            Actor("ARE Fjord village speaker - source stand-in",true);Actor("ARE Fjord lodging guard - Hirschwacht",false);
            Assert.IsFalse(Queue(),"remote petition denied");
            yield return Walk(OpenWorldPilotFjordGuestLayout.MeetingX,OpenWorldPilotFjordGuestLayout.MeetingZ,false);
            Assert.IsTrue(Queue());Tick(0,0);Assert.AreEqual(PilotFjordGuestStage.Requested,Game().Progression.PilotFjordGuestStage);
            Show("Alchemist own travel bag",true);Assert.IsFalse(Game().Progression.AlchemistFluchtProtectionFulfilled);runtime.ScriptMove((0,0));Time.timeScale=1;yield return new WaitForSeconds(.45f);Time.timeScale=0;Pose();CaptureFrame("assembly_animated");
            Assert.IsTrue(Queue());Tick(0,0);Assert.AreEqual(PilotFjordGuestStage.Granted,Game().Progression.PilotFjordGuestStage);Show("Fjord furnished bed",false);
            yield return Walk(OpenWorldPilotFjordGuestLayout.LodgingX,OpenWorldPilotFjordGuestLayout.LodgingZ,false);
            Assert.IsTrue(Queue());Tick(0,0);Assert.AreEqual(PilotFjordGuestStage.Furnished,Game().Progression.PilotFjordGuestStage);
            Show("Fjord furnished bed",true);Show("Fjord furnished table",true);Actor("ARE Fjord lodging guard - Hirschwacht",false);
            Assert.IsFalse(Game().Progression.AlchemistFluchtProtectionFulfilled);
            yield return Walk(OpenWorldPilotFjordGuestLayout.GuardX,OpenWorldPilotFjordGuestLayout.GuardZ,true);
            Assert.IsTrue(Queue());Tick(0,0);Actor("ARE Fjord lodging guard - Hirschwacht",true);
            yield return null;VerifyOwnerGuard();yield return CaptureOwnerGuard();
            Assert.IsTrue(Game().Progression.AlchemistFluchtProtectionFulfilled);Assert.IsFalse(Game().Progression.KnowsAlchemistCrescentMark);
            yield return ColdRestart();Show("Fjord furnished bed",true);Show("Fjord furnished table",true);Actor("ARE Fjord lodging guard - Hirschwacht",true);VerifyOwnerGuard();
            yield return Walk(OpenWorldPilotFjordGuestLayout.LodgingX,OpenWorldPilotFjordGuestLayout.LodgingZ,true);
            Assert.IsTrue(Queue());Tick(0,0);Assert.IsTrue(Game().Progression.KnowsAlchemistCrescentMark);runtime.ScriptMove((0,0));Time.timeScale=1;yield return new WaitForSeconds(.45f);Time.timeScale=0;Pose();CaptureFrame("protected_lodging_animated");
            Assert.IsFalse(Queue(),"statement does not replay");
            var perform = typeof(ArenaRuntime).GetMethod("PerformSlateAction", Hidden);
            Assert.IsNotNull(perform);
            Assert.AreEqual(SlateStage.Lesson, Game().SlateAction);
            perform.Invoke(runtime, new object[]{SlateStage.Accepted});
            Assert.AreEqual(SlateStage.None, Game().Progression.SlateTrail, "No acceptance before the lesson");
            perform.Invoke(runtime, new object[]{SlateStage.Lesson});
            Assert.AreEqual(SlateStage.Lesson, Game().Progression.SlateTrail);
            Assert.IsFalse(Queue());
            Assert.AreEqual(SlateStage.Accepted, Game().SlateAction);
            perform.Invoke(runtime, new object[]{SlateStage.Accepted});
            yield return ColdRestart();
            Assert.AreEqual(SlateStage.Accepted, Game().Progression.SlateTrail);
            Assert.IsTrue(Game().AtPilotFjordLodging);
            Assert.AreEqual(SlateStage.None, Game().SlateAction);
            TestContext.WriteLine("FJORD_GUEST_NATIVE_PASS actualTicks="+ticks+" realShelterFurnishingGuardAndCrescent=true");
        }
    }
}
#endif
