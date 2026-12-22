using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.TestTools;
using UnityEngine.UI;
using AshenCrypt.MemoryForge;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest]
        public IEnumerator RattlerExecutesItsExplicitlyAdmittedWaitPolicyInTheActualRuntime()
        {
            _runtime.enabled=false;var p=CharacterProgression.CreateEntryProfile();
            typeof(CharacterProgression).GetMethod("EnterVillage",Flags).Invoke(p,null);
            for(int i=0;i<4;i++)typeof(CharacterProgression).GetMethod("DiscoverHungerClue",Flags).Invoke(p,null);
            typeof(CharacterProgression).GetMethod("ChooseHungerSupply",Flags).Invoke(p,new object[]{HungerChoice.Protect});
            typeof(CharacterProgression).GetMethod("TravelHunger",Flags).Invoke(p,new object[]{7,false});p.Social.EnableForge();
            DungeonFixtureSet(p.Investigation,"Clues",7);DungeonFixtureSet(p.Investigation,"Approach",SealApproach.Investigated);DungeonFixtureSet(p.Investigation,"TraceFound",true);DungeonFixtureSet(p.Rattler,"Active",true);
            var world=new ArenaSimulation(73,p,1,LootCatalog.Version1);var creature=p.Rattler.Creature;
            var registry=(NpcArchetypeControllerRegistry)typeof(NpcForgeState).GetField("Registry",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static).GetValue(null);
            var candidate=new ControllerArtifact(creature.Mind.Controller.Archetype,"test.native.calm-animal",1,new[]{new UtilityRule(ForgeAction.Wait,0,0,new int[(int)Feature.Count])});
            var input=new ObservationFrame(ActionSet.Of(ForgeAction.Wait,ForgeAction.Attack),new[]{new Observation(Feature.Danger,10000)});
            registry.Register(candidate,candidate.Hash,ControllerAdmission.Run(candidate,"test.native.calm",new[]{new RegressionCase(input,ForgeAction.Wait)}),false);
            Assert.IsTrue(world.TryMigrateNpcController(creature.Mind.Id,candidate.ControllerId,1,candidate.Hash));
            // Arrange only proximity; actual perception, policy and runtime tick execute normally.
            creature.Xmm=world.PlayerXmm+1000;creature.Zmm=world.PlayerZmm;
            typeof(ArenaRuntime).GetMethod("InstallNewRun",Flags).Invoke(_runtime,new object[]{world,"Geprüfter Testcontroller"});yield return null;
            int health=world.PlayerHealth;for(int i=0;i<20;i++)TickOnce();
            Assert.AreEqual(ForgeAction.Wait,creature.Mind.DecisionState.Action);Assert.AreEqual(0,creature.BossWindupTicks);Assert.AreEqual(health,world.PlayerHealth);
        }

        /// <summary>A real companion strike needs moving arm poses inside its clip, not just blends to and from a still.</summary>
        [UnityTest]
        public IEnumerator HunterBowShotMovesTheHumanoidArmsAndReturnsWithoutChangingCoreOrSave()
        {
            RequirePrivateArt("RoadHunter"); RequirePrivateClip("ARE/Visuals/WeaponBowShot");
            _runtime.enabled=false;
            var p=CharacterProgression.CreateEntryProfile();
            typeof(CharacterProgression).GetMethod("EnterVillage",Flags).Invoke(p,null);
            typeof(CharacterProgression).GetMethod("DiscoverHungerClue",Flags).Invoke(p,null);
            typeof(CharacterProgression).GetMethod("TravelHunger",Flags).Invoke(p,new object[]{3,false});p.Social.EnableForge();p.Equipment.Enable(p);
            var world=new ArenaSimulation(73,p,1,LootCatalog.Version1);
            // Arrange encounter contact only; rescue and recruitment use the existing gameplay path.
            DungeonFixtureSet(p.Road,"Started",true);p.Road.Bear.Xmm=world.PlayerXmm+1000;p.Road.Bear.Zmm=world.PlayerZmm;p.Road.Bear.Health=1;
            Assert.Greater(world.ActivateSkill(0).Hits,0);
            typeof(ArenaRuntime).GetMethod("InstallNewRun",Flags).Invoke(_runtime,new object[]{world,"Jäger gerettet"});
            MoveStory(2000,9000);
            // The test crosses the entire approach in one frame. Settle the camera before observing the rig (#312).
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            yield return null;
            typeof(ArenaRuntime).GetMethod("QueueCompanionAction",Flags).Invoke(_runtime,new object[]{0});TickOnce();yield return null;
            Assert.AreEqual(CompanionStatus.Following,p.Companion.Status);

            var actor=Find("ARE_Companion_Hunter");Assert.IsNotNull(actor);
            Assert.IsNotEmpty(actor.GetComponentsInChildren<SkinnedMeshRenderer>(),"Inspect the actual skinned hunter, not its fallback capsule");
            var animator=actor.GetComponentInChildren<Animator>();Assert.IsNotNull(animator);Assert.IsTrue(animator.isHuman);
            Assert.IsFalse(animator.applyRootMotion);
            var gripProbe=animator.gameObject.AddComponent<BowGripReadback>();
            var bow=actor.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="CompanionWeapon_bow_newbie.1");
            Assert.IsNotNull(bow);Assert.IsTrue(bow.IsChildOf(animator.GetBoneTransform(HumanBodyBones.LeftHand)));
            var arms=new[]{HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm}
                .Select(animator.GetBoneTransform).ToArray();
            foreach(var bone in arms)Assert.IsNotNull(bone,"The real humanoid arms must be available for pose inspection");
            int attackState=Animator.StringToHash("Melee"),idleState=Animator.StringToHash("Idle");
            animator.ResetTrigger("Melee");animator.SetFloat("MoveMagnitude",0f);animator.Play(idleState,0,0f);animator.Update(0f);

            var target=new MonsterState{Id=91,Kind=0,Xmm=p.Companion.Xmm+1400,Zmm=p.Companion.Zmm,Health=1000,MaxHealth=1000};
            Game.Monsters.Add(target);
            for(int tick=0;tick<40&&target.Health==1000;tick++)TickOnce();
            Assert.Less(target.Health,1000,"A real companion hit must precede the bow presentation");
            Assert.Greater(p.Companion.AttackFlash,0);
            animator.Update(0f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).shortNameHash==attackState||
                animator.IsInTransition(0)&&animator.GetNextAnimatorStateInfo(0).shortNameHash==attackState,
                "The accepted companion strike must enter the actual attack controller state");

            ulong hash=Game.ComputeWorldHash();string save=p.SaveString();
            var stored=_keys.Select(key=>PlayerPrefs.GetString(key,"")).ToArray();
            var hadKeys=_keys.Select(PlayerPrefs.HasKey).ToArray();
            var actorPosition=actor.transform.position;var actorRotation=actor.transform.rotation;
            var rigPosition=animator.transform.localPosition;var rigRotation=animator.transform.localRotation;
            var controller=animator.runtimeAnimatorController as AnimatorOverrideController;
            Assert.IsNotNull(controller,"Inspect the actual equipped bow controller");
            var overrides=new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<AnimationClip,AnimationClip>>();
            controller.GetOverrides(overrides);
            var attacks=overrides.Where(pair=>pair.Key.name.Contains("Strike")).ToArray();
            Assert.AreEqual(1,attacks.Length,"The production controller must expose one attack binding");
            var shot=attacks[0].Value??attacks[0].Key;
            Assert.IsNotNull(shot);Assert.IsTrue(shot.humanMotion);Assert.Greater(shot.length,0f);
            Assert.AreSame(Resources.Load<AnimationClip>("ARE/Visuals/WeaponBowShot"),shot,
                "Sample the bow clip actually bound to the production attack state");

            // Finish the genuinely triggered controller cycle before isolated clip inspection.
            // Positive, bounded presentation steps traverse its .04 entry and .08 exit blends.
            animator.SetFloat("MoveMagnitude",0f);
            for(int step=0;step<32;step++)animator.Update((shot.length+.2f)/32f);
            Assert.AreEqual(idleState,animator.GetCurrentAnimatorStateInfo(0).shortNameHash,"The accepted shot must recover to locomotion");
            Assert.IsFalse(animator.IsInTransition(0),"The actual attack exit must complete");

            var poses=new Quaternion[13][];
            var graph=PlayableGraph.Create("HunterBowMotionRegression");
            try
            {
                // A single clip drives the real humanoid with manual evaluation. No controller
                // transition or empty ClipInfo result can substitute for movement inside the clip.
                animator.runtimeAnimatorController=null;
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var playable=AnimationClipPlayable.Create(graph,shot);
                playable.SetApplyFootIK(false);playable.SetApplyPlayableIK(false);playable.SetSpeed(0d);
                var output=AnimationPlayableOutput.Create(graph,"Hunter bow pose",animator);
                output.SetSourcePlayable(playable);output.SetWeight(1f);graph.Play();
                playable.SetTime(0d);graph.Evaluate(0f); // Initialize native bindings before recording.
                for(int sample=0;sample<poses.Length;sample++)
                {
                    playable.SetTime((double)shot.length*sample/(poses.Length-1));graph.Evaluate(0f);
                    poses[sample]=arms.Select(bone=>bone.localRotation).ToArray();
                }
                playable.SetTime(0d);graph.Evaluate(0f);
                Assert.LessOrEqual(HunterArmPoseDistance(poses[0],arms.Select(bone=>bone.localRotation).ToArray()),.1f,
                    "Sampling the same clip time twice must reproduce the same arm pose");
            }
            finally
            {
                if(graph.IsValid())graph.Destroy();
                animator.runtimeAnimatorController=controller;
            }
            Assert.AreEqual(actorPosition,actor.transform.position);Assert.AreEqual(actorRotation,actor.transform.rotation);
            Assert.AreEqual(rigPosition,animator.transform.localPosition);Assert.AreEqual(rigRotation,animator.transform.localRotation);
            Assert.AreEqual(hash,Game.ComputeWorldHash(),"Animation must not advance or mutate the authoritative world");
            Assert.AreEqual(save,p.SaveString(),"Animation must not change companion progress or save contents");
            for(int i=0;i<_keys.Length;i++)
            {Assert.AreEqual(hadKeys[i],PlayerPrefs.HasKey(_keys[i]));Assert.AreEqual(stored[i],PlayerPrefs.GetString(_keys[i],""));}

            // Match the existing rig-motion test's .1-degree noise tolerance; this is a still-pose
            // regression gate, not an invented art-direction threshold for the final draw timing.
            int second=-1,third=-1;float maximumMotion=0f;
            for(int sample=1;sample<poses.Length;sample++)
            {
                float fromStart=HunterArmPoseDistance(poses[0],poses[sample]);maximumMotion=Mathf.Max(maximumMotion,fromStart);
                if(fromStart<=.1f)continue;
                if(second<0)second=sample;
                else if(third<0&&HunterArmPoseDistance(poses[second],poses[sample])>.1f)third=sample;
            }
            TestContext.WriteLine("Actual bow clip: "+shot.name+", length="+shot.length+"s, sampled arm motion="+maximumMotion+" degrees");
            Assert.Greater(maximumMotion,.1f,"The actual bow clip is a still pose: the hunter's arms must move within the attack, independently of transition blends");
            Assert.Greater(third,second,"The bow shot needs at least three distinct arm poses through its motion, not a switch between two frozen poses");

            float speed=animator.speed;float gripAngle=0;
            try
            {
                foreach(float normalized in new[]{.2f,.5f,.8f})
                {
                    animator.speed=1;animator.Play(attackState,0,normalized);animator.Update(0);animator.speed=0;
                    if(normalized==.5f)
                    {
                        gripAngle=Vector3.Angle(actor.transform.up,bow.up);
                        gripAngle=Mathf.Min(gripAngle,180f-gripAngle); // A bow's long axis is undirected.
                        TestContext.WriteLine("Hunter bow grip angle="+gripAngle+"; boneToPalm="+(Quaternion.Inverse(animator.GetBoneTransform(HumanBodyBones.LeftHand).rotation)*gripProbe.LeftGoalRotation)+"; palm up/right/forward="+(gripProbe.LeftGoalRotation*Vector3.up)+" / "+(gripProbe.LeftGoalRotation*Vector3.right)+" / "+(gripProbe.LeftGoalRotation*Vector3.forward)+"; IK observed="+gripProbe.Observed);
                    }
                    yield return Capture("hunter-bow-"+Mathf.RoundToInt(normalized*100)+".jpg",actorDetail:actor.transform);
                }
            }
            finally{animator.speed=speed;}
            Assert.AreEqual(actorPosition,actor.transform.position);Assert.AreEqual(actorRotation,actor.transform.rotation);
            Assert.AreEqual(rigPosition,animator.transform.localPosition);Assert.AreEqual(rigRotation,animator.transform.localRotation);
            Assert.AreEqual(hash,Game.ComputeWorldHash());Assert.AreEqual(save,p.SaveString());
            for(int i=0;i<_keys.Length;i++)
            {Assert.AreEqual(hadKeys[i],PlayerPrefs.HasKey(_keys[i]));Assert.AreEqual(stored[i],PlayerPrefs.GetString(_keys[i],""));}

            // Observe repeated real hits at the unchanged six-tick cadence. Pause automatic frame
            // time so TickOnce cannot absorb slow capture frames; presentation advances explicitly.
            Assert.AreEqual("bow_newbie.1",Game.CompanionWeaponDefinition.Id);
            target.Health=target.MaxHealth=100000;
            float timeScale=Time.timeScale;
            var hitTicks=new System.Collections.Generic.List<ulong>();
            Quaternion[] cycleStart=null;float cycleMotion=0;
            try
            {
                Time.timeScale=0;yield return null;
                animator.speed=1;animator.ResetTrigger("Melee");animator.Play(idleState,0,0);animator.Update(0);
                for(int attempt=0;attempt<30&&hitTicks.Count<3;attempt++)
                {
                    ulong tick=Game.CurrentTick;int health=target.Health;
                    TickOnce();
                    Assert.AreEqual(tick+1,Game.CurrentTick,"Each cadence observation must contain exactly one canonical tick");
                    bool hit=target.Health<health;
                    if(hit)
                    {
                        Assert.AreEqual(target.Id,p.Companion.TargetId);Assert.AreEqual(3,p.Companion.AttackFlash);
                        if(hitTicks.Count>0)Assert.AreEqual(6UL,Game.CurrentTick-hitTicks[hitTicks.Count-1],"Default bow hits must stay six ticks apart");
                        hitTicks.Add(Game.CurrentTick);
                    }
                    hash=Game.ComputeWorldHash();save=p.SaveString();
                    animator.Update(0);animator.Update(.1f);
                    if(hit)
                    {
                        var state=animator.GetCurrentAnimatorStateInfo(0);
                        Assert.AreEqual(attackState,state.shortNameHash,"Each accepted hit must enter the production attack state");
                        Assert.Less(state.normalizedTime,.25f,"Each accepted hit must restart the take, not remain inside the previous shot");
                    }
                    if(hitTicks.Count==2)
                    {
                        int elapsed=(int)(Game.CurrentTick-hitTicks[1]);
                        var pose=arms.Select(bone=>bone.localRotation).ToArray();
                        if(cycleStart==null)cycleStart=pose;else cycleMotion=Mathf.Max(cycleMotion,HunterArmPoseDistance(cycleStart,pose));
                        if(elapsed==0||elapsed==2||elapsed==5)
                        {
                            animator.speed=0;
                            yield return Capture("hunter-bow-cadence-"+((elapsed+1)*100)+"ms.jpg",actorDetail:actor.transform);
                            animator.speed=1;
                        }
                    }
                    Assert.AreEqual(hash,Game.ComputeWorldHash(),"Presentation between cadence ticks must not advance the Core");
                    Assert.AreEqual(save,p.SaveString(),"Presentation between cadence ticks must not change progression/save data");
                }
                Assert.AreEqual(3,hitTicks.Count,"Observe three genuine companion hits, including two full repeat intervals");
                Assert.Greater(cycleMotion,.1f,"The production controller must move the arms between repeated hits");
                TestContext.WriteLine("Continuous bow hits at Core ticks "+string.Join(",",hitTicks)+"; repeated-cycle arm motion="+cycleMotion+" degrees");
            }
            finally{animator.speed=speed;Time.timeScale=timeScale;}
            Assert.Less(gripAngle,30f,"The hunter must hold the bow upright at full draw rather than across his forearm/neck");
        }

        private static float HunterArmPoseDistance(Quaternion[] first,Quaternion[] second)
        {
            float angle=0f;
            for(int bone=0;bone<first.Length;bone++)angle=Mathf.Max(angle,Quaternion.Angle(first[bone],second[bone]));
            return angle;
        }

        [UnityTest]
        public IEnumerator JewelryInventoryEquipsBothSlotsAndPersistsThem()
        {
            _runtime.enabled = false;
            var p = Game.Progression;
            p.EnableJewelryDrops();
            var award = typeof(CharacterProgression).GetMethod("AwardJewelry", Flags);
            for (int kill = 0; kill < 200 && !(p.Jewelry.Any(j => j.IsRing) && p.Jewelry.Any(j => !j.IsRing)); kill++)
            {
                p.RecordKill();
                award.Invoke(p, new object[] { 73UL });
            }
            var pieces = p.Jewelry.ToArray();
            var ring = pieces.FirstOrDefault(j => j.IsRing);
            var necklace = pieces.FirstOrDefault(j => !j.IsRing);
            Assert.IsNotNull(ring);
            Assert.IsNotNull(necklace);
            Assert.IsEmpty(p.Items, "Fresh fixture has no weapon receipts before the jewelry cells");

            _runtime.OpenMenu(ArenaRuntime.MenuInventory);
            yield return null;
            foreach (var piece in new[] { ring, necklace })
            {
                var cell = Find("Cell" + System.Array.IndexOf(pieces, piece));
                Assert.IsNotNull(cell);
                cell.GetComponent<Button>().onClick.Invoke();
                yield return null;
                var detail = Find("Detail").transform.Find("Text").GetComponent<Text>();
                StringAssert.Contains(piece.Name, detail.text);
                StringAssert.Contains((piece.BonusBp / 100m).ToString("0.##") + " %", detail.text);
                var equip = Find("EquipJewelry").GetComponent<Button>();
                Assert.IsTrue(equip.interactable);
                equip.onClick.Invoke();
                yield return null;
            }

            Assert.AreSame(ring, p.EquippedRing);
            Assert.AreSame(necklace, p.EquippedNecklace);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), out var saved));
            Assert.AreEqual(ring.Ordinal, saved.EquippedRing?.Ordinal);
            Assert.AreEqual(necklace.Ordinal, saved.EquippedNecklace?.Ordinal);
            Assert.AreEqual(ring.BonusBp, saved.EquippedRing?.BonusBp);
            Assert.AreEqual(necklace.BonusBp, saved.EquippedNecklace?.BonusBp);
        }

        [UnityTest, Timeout(600000)]   // scene loads on this software-rendered VPS take minutes (as on main 2026-12-10: 211-307 s)
        public IEnumerator CompanionJewelryIsSavedOnItsWinningTick()
        {
            _runtime.enabled = false;
            var p = CharacterProgression.CreateEntryProfile();
            typeof(CharacterProgression).GetMethod("EnterVillage", Flags).Invoke(p, null);
            typeof(CharacterProgression).GetMethod("DiscoverHungerClue", Flags).Invoke(p, null);
            typeof(CharacterProgression).GetMethod("TravelHunger", Flags).Invoke(p, new object[] { 3, false });
            p.Social.EnableForge(); p.Equipment.Enable(p);
            var world = new ArenaSimulation(73, p, 1, LootCatalog.Version1);
            DungeonFixtureSet(p.Road, "Started", true);
            p.Road.Bear.Xmm = world.PlayerXmm + 1000; p.Road.Bear.Zmm = world.PlayerZmm; p.Road.Bear.Health = 1;
            Assert.Greater(world.ActivateSkill(0).Hits, 0);
            typeof(ArenaRuntime).GetMethod("InstallNewRun", Flags).Invoke(_runtime, new object[] { world, "Jäger gerettet" });
            MoveStory(2000, 9000);
            // The test crosses the entire approach in one frame. Settle the camera before observing the rig (#312).
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            yield return null;
            typeof(ArenaRuntime).GetMethod("QueueCompanionAction", Flags).Invoke(_runtime, new object[] { 0 });
            TickOnce();
            Assert.AreEqual(CompanionStatus.Following, p.Companion.Status);
            p.EnableJewelryDrops();
            var ordinal = typeof(CharacterProgression).GetProperty("LootOrdinal", Flags);
            var roll = typeof(JewelryItem).GetMethod("Roll", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(ordinal); Assert.IsNotNull(roll);
            // Advance only the deterministic receipt ordinal; the next real companion kill wins jewelry.
            for (int i = 0; i < 200 && roll.Invoke(null, new object[] { 73UL, (System.Numerics.BigInteger)ordinal.GetValue(p) + 1 }) == null; i++) p.RecordKill();
            Assert.IsNotNull(roll.Invoke(null, new object[] { 73UL, (System.Numerics.BigInteger)ordinal.GetValue(p) + 1 }));
            typeof(ArenaRuntime).GetMethod("SaveCharacter", Flags, null, System.Type.EmptyTypes, null).Invoke(_runtime, null);
            while ((Game.CurrentTick + 1) % 10 == 0) TickOnce();
            DungeonFixtureSet(p.Companion, "AttackCooldown", 0);
            var enemy = new MonsterState { Id = 91, Kind = 0, Xmm = p.Companion.Xmm + 1400, Zmm = p.Companion.Zmm, Health = 1, MaxHealth = 1000 };
            Game.Monsters.Add(enemy);
            for (int i = 0; i < 9 && !enemy.IsDead; i++)
            {
                Assert.AreNotEqual(0, (Game.CurrentTick + 1) % 10, "Keep the periodic road checkpoint out of this test");
                TickOnce();
            }
            Assert.IsTrue(enemy.IsDead, "A real companion strike must win the encounter");
            Assert.AreEqual(1, p.Jewelry.Count, "The deterministic next roll must award jewelry");
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), out var saved));
            Assert.AreEqual(1, saved.Jewelry.Count, "The win must be persisted before another checkpoint or application pause");
            Assert.AreEqual(p.Jewelry.First().ModelKey, saved.Jewelry.Single().ModelKey);
        }

        [UnityTest, Timeout(600000)]   // scene loads on this software-rendered VPS take minutes (as on main 2026-12-10: 211-307 s)
        public IEnumerator RescuedCompanionHasRealModelControlsCombatAndSavedIndividualProgress()
        {
            RequirePrivateArt("RoadHunter");
            _runtime.enabled=false;
            var p=CharacterProgression.CreateEntryProfile();
            typeof(CharacterProgression).GetMethod("EnterVillage",Flags).Invoke(p,null);
            typeof(CharacterProgression).GetMethod("DiscoverHungerClue",Flags).Invoke(p,null);
            typeof(CharacterProgression).GetMethod("TravelHunger",Flags).Invoke(p,new object[]{3,false});p.Social.EnableForge();p.Equipment.Enable(p);
            var w=new ArenaSimulation(73,p,1,LootCatalog.Version1);
            // Only encounter health/contact are arranged. The strike, rescue, input, combat and persistence are real.
            DungeonFixtureSet(p.Road,"Started",true);p.Road.Bear.Xmm=w.PlayerXmm+1000;p.Road.Bear.Zmm=w.PlayerZmm;p.Road.Bear.Health=1;
            Assert.Greater(w.ActivateSkill(0).Hits,0);
            typeof(ArenaRuntime).GetMethod("InstallNewRun",Flags).Invoke(_runtime,new object[]{w,"Jäger gerettet"});
            MoveStory(2000,9000);
            // The test crosses the entire approach in one frame. Settle the camera before observing the rig (#312).
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            yield return null;
            var queue=typeof(ArenaRuntime).GetMethod("QueueCompanionAction",Flags);
            Assert.IsNotNull(queue,"The rescued hunter needs a playable companion control");
            queue.Invoke(_runtime,new object[]{0});TickOnce();yield return null;
            Assert.AreEqual(CompanionStatus.Following,p.Companion.Status);
            var actor=Find("ARE_Companion_Hunter");Assert.IsNotNull(actor);Assert.IsNotEmpty(actor.GetComponentsInChildren<SkinnedMeshRenderer>());
            Assert.IsFalse(Find("ARE_Road_Hunter").activeSelf,"Recruitment must not leave a duplicate hunter behind");
            if (Resources.Load<GameObject>("ARE/Visuals/LightsHunter"))
            {
                Assert.IsNotNull(actor.transform.Find("Art_LightsHunter"));
                var rig = actor.GetComponentInChildren<Animator>();
                foreach (bool left in new[] { true, false })
                {
                    var armor = actor.GetComponentsInChildren<SkinnedMeshRenderer>()
                        .Single(s => s.name == (left ? "Armor_Shoulder_L" : "Armor_Shoulder_R"));
                    Assert.IsTrue(armor.enabled, "Both shoulder plates return after rescue");
                    var mesh = new Mesh();
                    try
                    {
                        armor.BakeMesh(mesh);
                        mesh.RecalculateBounds();
                        var center = armor.transform.TransformPoint(mesh.bounds.center);
                        var upper = rig.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                        Assert.Less(Vector3.Distance(center, upper.position), .32f, armor.name);
                        Assert.Greater(center.y, rig.GetBoneTransform(HumanBodyBones.Hips).position.y + .25f, armor.name);
                    }
                    finally { UnityEngine.Object.Destroy(mesh); }
                }
            }
            // The bow in his hand may be skinned too; the face is the figure's own mesh.
            var face=actor.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault(s=>s.sharedMesh!=null&&s.sharedMesh.GetBlendShapeIndex("Expression_Eyes_UpperClosed_L")>=0);
            Assert.IsNotNull(face,"The companion keeps a face that blinks");int brows=face.sharedMesh.GetBlendShapeIndex("Expression_Brows_Lowered_L");
            Assert.GreaterOrEqual(brows,0);Assert.AreEqual(20f,face.GetBlendShapeWeight(brows),.01f,"and the hunter's watchful mood");
            Assert.IsNotNull(actor.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="CompanionWeapon_bow_newbie.1"));
            var animator=actor.GetComponentInChildren<Animator>();Assert.IsNotNull(animator);Assert.IsTrue(animator.isHuman);Assert.IsFalse(animator.applyRootMotion);
            Assert.IsTrue(animator.HasState(0,Animator.StringToHash("Move")));
            Assert.IsTrue(animator.runtimeAnimatorController.animationClips.Any(c=>c.name=="WeaponBowShot"));
            var playerXp=p.TotalExperience;var playerKills=p.LifetimeKills;var runKills=Game.Kills;
            var enemy=new MonsterState{Id=91,Kind=0,Xmm=p.Companion.Xmm+1400,Zmm=p.Companion.Zmm,Health=1,MaxHealth=1000};Game.Monsters.Add(enemy);
            for(int i=0;i<40&&p.Companion.TotalExperience.IsZero;i++)TickOnce();
            Assert.Greater(p.Companion.TotalExperience,System.Numerics.BigInteger.Zero);Assert.Less(enemy.Health,1000);
            Assert.IsTrue(enemy.IsDead);Assert.AreEqual(playerXp,p.TotalExperience);Assert.AreEqual(playerKills,p.LifetimeKills);Assert.AreEqual(runKills,Game.Kills);
            MoveStory(enemy.Xmm,enemy.Zmm);Assert.IsTrue(Game.TryCollectLoot());Assert.AreEqual(1,p.Items.Count);
            var xp=p.Companion.TotalExperience;
            _runtime.OpenMenu(4);yield return null;
            var wait=Find("CompanionWait");Assert.IsNotNull(wait);wait.GetComponent<Button>().onClick.Invoke();TickOnce();
            Assert.AreEqual(CompanionStatus.Waiting,p.Companion.Status);
            typeof(ArenaRuntime).GetMethod("SaveCharacter",Flags,null,System.Type.EmptyTypes,null).Invoke(_runtime,null);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]),out var loaded));
            Assert.AreEqual(xp,loaded.Companion.TotalExperience);Assert.AreEqual(CompanionStatus.Waiting,loaded.Companion.Status);
            Assert.AreEqual(playerXp,loaded.TotalExperience);Assert.AreEqual(playerKills,loaded.LifetimeKills);Assert.AreEqual(1,loaded.Items.Count);
            typeof(ArenaRuntime).GetMethod("InstallNewRun",Flags).Invoke(_runtime,new object[]{new ArenaSimulation(73,loaded,1,LootCatalog.Version1),"Jäger wartet"});
            queue.Invoke(_runtime,new object[]{0});TickOnce();yield return null;
            Assert.AreEqual(CompanionStatus.Following,Game.Progression.Companion.Status);
            Assert.AreEqual(xp,Game.Progression.Companion.TotalExperience);
            Assert.AreEqual(10000,Game.Progression.Social.Forge.Archive.Get("hunter").RelationshipTo("player").Gratitude);
            MoveStory(2000,13000);
            typeof(ArenaRuntime).GetMethod("UpdateCompanionPresentation",Flags).Invoke(_runtime,new object[]{1f});DungeonProject();
            actor=Find("ARE_Companion_Hunter");animator=actor.GetComponentInChildren<Animator>();
            animator.Update(.15f);var leg=animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);var pose=leg.localRotation;animator.Update(.25f);
            Assert.Greater(Quaternion.Angle(pose,leg.localRotation),.1f,"The actual owned walk clip must move the companion rig");
            Assert.Less(Vector3.Distance(actor.transform.position,new Vector3(Game.Progression.Companion.Xmm/1000f,1,Game.Progression.Companion.Zmm/1000f)),.02f);
            yield return null;
            yield return Capture("forge-hunter-companion-after-load.png");
            if (actor.transform.Find("Art_LightsHunter"))
            {
                MoveStory(Game.Progression.Companion.Xmm, Game.Progression.Companion.Zmm);
                var character = Game.Progression;
                var generate = typeof(LootCatalog).GetMethod("Generate", Flags);
                var collect = typeof(CharacterProgression).GetMethod("CollectItem", Flags);
                // As in the hand audit, issue catalog receipts through the inventory, never edit slots.
                foreach (var family in new[] { WeaponFamily.Sword, WeaponFamily.Shield })
                {
                    bool equipped = false;
                    for (ulong seed = 0; seed < 1000 && !equipped; seed++)
                    {
                        var item = (LootItem)generate.Invoke(LootCatalog.Version1, new object[] {
                            seed, System.Numerics.BigInteger.One, 1UL, 1, 0, character.LifetimeKills + character.Companion.LifetimeKills + 1 });
                        var def = character.Equipment.ForItem(item)?.Definition;
                        if (def == null || def.Family != family || def.TwoHanded || !PassiveArtVisuals.Has(def.VisualKey)) continue;
                        character.RecordKill();
                        Assert.IsTrue((bool)collect.Invoke(character, new object[] { item }));
                        Assert.IsTrue(Game.TryEquipCompanionWeapon(item.KillOrdinal));
                        equipped = true;
                    }
                    Assert.IsTrue(equipped, family.ToString());
                }
                typeof(ArenaRuntime).GetMethod("UpdateCompanionPresentation",Flags).Invoke(_runtime,new object[]{1f});
                yield return null;
                var weapon = Find("CompanionWeapon_" + Game.CompanionWeaponDefinition.Id).transform;
                var shield = Find("CompanionShield_" + Game.CompanionShield.Definition.Id).transform;
                Assert.IsTrue(weapon.IsChildOf(animator.GetBoneTransform(HumanBodyBones.RightHand)));
                Assert.IsTrue(shield.IsChildOf(animator.GetBoneTransform(HumanBodyBones.LeftHand)));
                Assert.IsNotNull(weapon.GetComponentInChildren<Renderer>());
                Assert.IsNotNull(shield.GetComponentInChildren<Renderer>());
                Assert.IsNull(Find("CompanionWeapon_bow_newbie.1"));
                Assert.IsTrue(CharacterProgression.TryLoad(character.SaveString(), out var equippedSave));
                Assert.AreEqual(character.Companion.WeaponOrdinal, equippedSave.Companion.WeaponOrdinal);
                Assert.AreEqual(character.Companion.ShieldOrdinal, equippedSave.Companion.ShieldOrdinal);
                yield return Capture("hunter-equipped.png", overridePosition: actor.transform.position + actor.transform.forward * 3f,
                    overrideFocus: actor.transform.position);
            }
        }
    }

    /// <summary>Read Unity's canonical humanoid palm frame during the valid IK callback; never writes a pose.</summary>
    public sealed class BowGripReadback : MonoBehaviour
    {
        public Quaternion LeftGoalRotation;
        public bool Observed;
        private void OnAnimatorIK(int layer)
        {
            if(layer!=0)return;
            LeftGoalRotation=GetComponent<Animator>().GetIKRotation(AvatarIKGoal.LeftHand);Observed=true;
        }
    }
}
