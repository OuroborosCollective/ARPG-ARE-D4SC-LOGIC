using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest]
        public IEnumerator EntryBalanceTelegraphsWoundsAndSoftCaps()
        {
            _runtime.enabled = false;
            Assert.IsTrue(Game.CombatV2);
            var p = CharacterProgression.CreateEntryProfile();
            Assert.IsTrue(p.UseCombatV2());
            var fresh = new ArenaSimulation(127, p, 1, LootCatalog.Version4);
            typeof(ArenaRuntime).GetMethod("InstallNewRun", Flags).Invoke(_runtime, new object[] { fresh, "Entry duel" });
            Assert.AreSame(fresh, Game);
            var ghoul = Game.Monsters[0];
            ghoul.Xmm = Game.PlayerXmm + 900;
            ghoul.Zmm = Game.PlayerZmm;
            var hp = Game.PlayerHealth;
            Assert.AreEqual(1200, hp);
            for (int t = 0; t < 40 && ghoul.BossWindupTicks == 0; t++)
            {
                Game.Step();
                Assert.AreEqual(hp, Game.PlayerHealth, "A waiting creature cannot deal damage");
            }
            Assert.AreEqual(7, ghoul.BossWindupTicks, "Observe the beginning of the committed swing");
            for (int tick = 2; tick <= 7; tick++)
            {
                Game.Step();
                Assert.AreEqual(hp, Game.PlayerHealth, "No damage during windup");
                Assert.AreEqual(8 - tick, ghoul.BossWindupTicks);
            }
            Game.Step();
            Debug.Log($"BALANCE_ENTRY tick={Game.CurrentTick} hp={hp}->{Game.PlayerHealth}");
            Assert.AreEqual(144, hp - Game.PlayerHealth, "A telegraphed ghoul hit has to matter");
            p.EarnExperience(CharacterProgression.RequiredExperienceForLevel(100));
            for (int r = 1; r <= 99; r++)
            {
                Assert.IsTrue(p.TrySpendMastery(MasteryPath.Vitality));
                if (r == 27) Assert.AreEqual(1740, Game.MaxPlayerHealth);
                if (r == 50) Assert.AreEqual(1970, Game.MaxPlayerHealth);
            }
            Assert.AreEqual(2166, Game.MaxPlayerHealth);
            Assert.AreEqual(hp - 144, Game.PlayerHealth, "A rank purchase never heals a wound");
            Assert.IsTrue(CharacterProgression.TryLoad(Game.SaveHealthCheckpoint(), out var saved));
            var resumed = new ArenaSimulation(saved.HealthCheckpointSeedOr(0), saved, 1, LootCatalog.Version4);
            Assert.IsTrue(resumed.ResumeHealthCheckpoint());
            Assert.AreEqual(Game.PlayerHealth, resumed.PlayerHealth);
            Assert.AreEqual(Game.MaxPlayerHealth, resumed.MaxPlayerHealth);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CryptBowHeavyAndMeleeRespectTheOpeningHealthBudget()
        {
            _runtime.enabled = false;
            Assert.IsTrue(Game.CombatV2);
            var ghoul = Game.Monsters[0];
            Assert.AreEqual(320, ghoul.MaxHealth);
            ghoul.Xmm = Game.PlayerXmm + 900;
            ghoul.Zmm = Game.PlayerZmm;
            int before = ghoul.Health;
            Assert.IsTrue(Game.ActivateSkill(1).Activated);
            for (int i = 0; i < 16 && Game.Impacts.Count == 0; i++) Game.Step();
            var heavy = Game.Impacts.Single();
            Assert.AreEqual(1, heavy.Slot);
            Assert.AreEqual(1, heavy.Hits);
            Assert.Greater(heavy.TotalDamage, 0);
            Assert.AreEqual(before - ghoul.Health, heavy.TotalDamage);
            Debug.Log($"Entry heavy hp={before}->{ghoul.Health} damage={heavy.TotalDamage} tick={Game.CurrentTick}");
            Assert.LessOrEqual(heavy.TotalDamage, ghoul.MaxHealth / 4);
            yield return null;
        }

        // #532. Exercise the inventory button and the runtime input queue in the entry crypt.
        private IEnumerator EquipCryptBow()
        {
            _runtime.enabled = false;
            var p = Game.Progression;
            p.Social.EnableForge();
            p.Equipment.Enable(p);
            for (ulong seed = 0; seed < 10000; seed++)
            {
                var item = (LootItem)typeof(LootCatalog).GetMethod("Generate", Flags).Invoke(LootCatalog.Version1,
                    new object[] { seed, System.Numerics.BigInteger.One, 1UL, 1, 0, p.LifetimeKills + 1 });
                if (p.Equipment.ForItem(item).Definition.Family != WeaponFamily.Bow) continue;
                p.RecordKill();
                Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("CollectItem", Flags).Invoke(p, new object[] { item }));
                yield return EquipPlayerBowTestItem(item);
                Assert.AreEqual(WeaponFamily.Bow, p.Equipment.Weapon.Definition.Family);
                yield break;
            }
            Assert.Fail("No bow in the real loot catalog.");
        }

        [UnityTest]
        public IEnumerator CryptBowWoundedMonstersKeepPursuing()
        {
            yield return EquipCryptBow();
            var enemies = Game.Monsters.Take(2).ToArray();
            Assert.AreEqual(2, enemies.Length);
            for (int i = 0; i < enemies.Length; i++)
            {
                var m = enemies[i];
                m.Xmm = Game.PlayerXmm + (i == 0 ? 5000 : -5000);
                m.Zmm = Game.PlayerZmm;
                m.Health = m.MaxHealth / 5;
            }
            for (int tick = 0; tick < 5; tick++)
            {
                Game.Step(); // One 100 ms decision. A rendered frame can advance more than one tick.
                foreach (var m in enemies)
                {
                    Assert.IsNotNull(m.Mind);
                    var state = m.Mind.DecisionState;
                    Debug.Log($"Crypt bow tick={Game.CurrentTick} id={m.Id} hp={m.Health} x={m.Xmm} z={m.Zmm} action={state.Action}");
                    Assert.AreEqual(AshenCrypt.MemoryForge.ForgeAction.Attack, state.Action);
                    Assert.Less(System.Math.Abs(m.Xmm - Game.PlayerXmm), System.Math.Abs(m.PreviousXmm - Game.PlayerXmm));
                }
            }
        }

        [UnityTest]
        public IEnumerator CryptBowSingleArrowLeavesNeighborsUnhurt()
        {
            yield return EquipCryptBow();
            var queue = (Queue<PendingSkillIntent>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
            var target = Game.Monsters[0];
            var others = Game.Monsters.Skip(1).ToArray();
            Assert.GreaterOrEqual(others.Length, 2);
            var health = others.Select(m => m.Health).ToArray();
            for (int shot = 0; shot < 12; shot++)
            {
                target.Xmm = Game.PlayerXmm + 1200;
                target.Zmm = Game.PlayerZmm;
                for (int i = 0; i < others.Length; i++)
                {
                    others[i].Xmm = Game.PlayerXmm - 3800 - 400 * i;
                    others[i].Zmm = Game.PlayerZmm;
                }
                int before = target.Health;
                queue.Enqueue(0);
                SkillResult impact = null;
                for (int tick = 0; tick < 16 && impact == null; tick++)
                {
                    if (tick == 0) TickOnce(); // Submit via the real runtime queue.
                    else Game.Step(); // Observe each impact before the next tick clears it.
                    CollectionAssert.AreEqual(health, others.Select(m => m.Health).ToArray());
                    if (Game.Impacts.Count != 0) impact = Game.Impacts.Single();
                }
                Assert.IsNotNull(impact);
                Debug.Log($"Crypt bow tick={Game.CurrentTick} slot={impact.Slot} ids={string.Join(",", impact.HitMonsterIds)} misses={impact.Misses} kills={impact.Kills}");
                Assert.AreEqual(0, impact.Slot);
                if (impact.Misses == 0)
                {
                    CollectionAssert.AreEqual(new[] { target.Id }, impact.HitMonsterIds);
                    Assert.Less(target.Health, before);
                    Assert.AreEqual(target.IsDead ? 1 : 0, impact.Kills);
                    Assert.LessOrEqual(before - target.Health, target.MaxHealth / 4);
                    yield break;
                }
                Assert.IsEmpty(impact.HitMonsterIds);
                Assert.AreEqual(before, target.Health);
                for (int tick = 0; tick < 20 && Game.ActionKind != CombatActionKind.None; tick++) TickOnce();
            }
            Assert.Fail("No confirmed arrow impact.");
        }

        /// <summary>Inspect the shared bow take on the real player after a Core hit, then restore melee through inventory.</summary>
        [UnityTest]
        public IEnumerator PlayerBowShotMovesAfterAcceptedHitAndInventoryRestoresMelee()
        {
            RequirePrivateArt("EntryHero", "Hero"); RequirePrivateClip("ARE/Visuals/WeaponBowShot"); AssertActorArt("Wanderer");
            _runtime.enabled=false;
            var p=Game.Progression;p.Equipment.Enable(p);
            var hero=Find("Wanderer");Assert.IsNotNull(hero);
            Assert.IsNotEmpty(hero.GetComponentsInChildren<SkinnedMeshRenderer>());
            var animator=hero.GetComponentInChildren<Animator>();Assert.IsNotNull(animator);Assert.IsTrue(animator.isHuman);
            Assert.IsFalse(animator.applyRootMotion);
            var gripProbe=animator.gameObject.AddComponent<BowGripReadback>();
            var meleeController=animator.runtimeAnimatorController;Assert.IsNotNull(meleeController);

            // Arrange owned inventory with real catalog generation and collection; equipping uses the actual UI/Core path.
            LootItem bowReceipt=null,swordReceipt=null;
            for(ulong seed=0;seed<10000&&(bowReceipt==null||swordReceipt==null);seed++)
            {
                var receipt=(LootItem)typeof(LootCatalog).GetMethod("Generate",Flags).Invoke(LootCatalog.Version1,
                    new object[]{seed,System.Numerics.BigInteger.One,1UL,1,0,p.LifetimeKills+1});
                var family=p.Equipment.ForItem(receipt).Definition.Family;
                if(!((family==WeaponFamily.Bow&&bowReceipt==null)||(family==WeaponFamily.Sword&&swordReceipt==null)))continue;
                p.RecordKill();Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("CollectItem",Flags).Invoke(p,new object[]{receipt}));
                if(family==WeaponFamily.Bow)bowReceipt=receipt;else swordReceipt=receipt;
            }
            Assert.IsNotNull(bowReceipt);Assert.IsNotNull(swordReceipt);
            yield return EquipPlayerBowTestItem(bowReceipt);
            Assert.AreEqual(WeaponFamily.Bow,p.Equipment.Weapon.Definition.Family);
            var bowVisual=(Transform)typeof(ArenaRuntime).GetField("_equippedVisual",Flags).GetValue(_runtime);
            Assert.IsNotNull(bowVisual);Assert.IsTrue(bowVisual.IsChildOf(animator.GetBoneTransform(HumanBodyBones.LeftHand)));
            var bowController=animator.runtimeAnimatorController as AnimatorOverrideController;
            Assert.IsNotNull(bowController);
            var overrides=new List<KeyValuePair<AnimationClip,AnimationClip>>();bowController.GetOverrides(overrides);
            var attacks=overrides.Where(pair=>pair.Key.name.Contains("Strike")).ToArray();Assert.AreEqual(1,attacks.Length);
            var shot=attacks[0].Value??attacks[0].Key;
            Assert.IsNotNull(shot);
            Assert.AreSame(Resources.Load<AnimationClip>("ARE/Visuals/WeaponBowShot"),shot);
            Assert.IsTrue(shot.humanMotion);Assert.Greater(shot.length,0f);
            int attackState=Animator.StringToHash("Melee"),idleState=Animator.StringToHash("Idle");
            animator.ResetTrigger("Melee");animator.SetFloat("MoveMagnitude",0);animator.Play(idleState,0,0);animator.Update(0);

            var queue=(Queue<PendingSkillIntent>)typeof(ArenaRuntime).GetField("_pendingSkills",Flags).GetValue(_runtime);
            Assert.IsNotEmpty(Game.Monsters);
            foreach(var enemy in Game.Monsters){enemy.Xmm=20000;enemy.Zmm=20000;}
            queue.Enqueue(0);TickOnce();animator.Update(.05f);
            Assert.AreNotEqual(attackState,animator.GetCurrentAnimatorStateInfo(0).shortNameHash,
                "An out-of-range rejected bow attack must not animate");
            var target=Game.Monsters[0];target.Xmm=Game.PlayerXmm+1400;target.Zmm=Game.PlayerZmm;
            int healthBeforeShot=target.Health;Assert.Greater(healthBeforeShot,0);
            queue.Enqueue(0);TickOnce();
            // Combat v2 winds a shot up for a few ticks before it lands; the old combat hits in the first tick. The shot's
            // animation starts with the accepted action, so the animator is left alone until this shot has landed or missed.
            // Owner decision 2026-11-17: a low-level bow can miss. Shoot again after the cooldown until the Core reports a hit.
            const int maximumShots = 13;
            for (int shotNumber = 1; shotNumber <= maximumShots; shotNumber++)
            {
                for(int tick=0;tick<10&&target.Health==healthBeforeShot;tick++)TickOnce();
                if (target.Health < healthBeforeShot || shotNumber == maximumShots) break;
                for(int wait=0;wait<12&&Game.Cooldowns[0]>0;wait++)TickOnce();
                yield return new WaitForSeconds(.6f); // real time between two shots, as in play; hero actions are spaced in real time
                target.Xmm=Game.PlayerXmm+1400;target.Zmm=Game.PlayerZmm;
                animator.ResetTrigger("Melee");animator.Play(idleState,0,0);animator.Update(0);
                queue.Enqueue(0);TickOnce();
            }
            Assert.Less(target.Health,healthBeforeShot,"The actual equipped bow must land a Core hit before presentation is inspected");
            animator.Update(0);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).shortNameHash==attackState||
                animator.IsInTransition(0)&&animator.GetNextAnimatorStateInfo(0).shortNameHash==attackState,
                "The real accepted hit must enter the equipped attack controller state");

            ulong hash=Game.ComputeWorldHash();string save=p.SaveString();
            var stored=_keys.Select(k=>PlayerPrefs.GetString(k,"")).ToArray();var hadKeys=_keys.Select(PlayerPrefs.HasKey).ToArray();
            var position=hero.transform.position;var rotation=hero.transform.rotation;
            var rigPosition=animator.transform.localPosition;var rigRotation=animator.transform.localRotation;
            for(int step=0;step<32;step++)animator.Update((shot.length+.2f)/32f);
            Assert.AreEqual(idleState,animator.GetCurrentAnimatorStateInfo(0).shortNameHash);
            Assert.IsFalse(animator.IsInTransition(0),"The actual bow controller must finish its recovery");

            var arms=new[]{HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm}
                .Select(animator.GetBoneTransform).ToArray();
            foreach(var bone in arms)Assert.IsNotNull(bone);
            var poses=new Quaternion[13][];
            var graph=PlayableGraph.Create("PlayerBowMotionRegression");
            try
            {
                // Remove controller transitions from measurement: sample the actual bound clip on the actual rig.
                animator.runtimeAnimatorController=null;graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var playable=AnimationClipPlayable.Create(graph,shot);
                playable.SetApplyFootIK(false);playable.SetApplyPlayableIK(false);playable.SetSpeed(0d);
                var output=AnimationPlayableOutput.Create(graph,"Player bow pose",animator);
                output.SetSourcePlayable(playable);output.SetWeight(1);graph.Play();
                playable.SetTime(0);graph.Evaluate(0);
                for(int sample=0;sample<poses.Length;sample++)
                {
                    playable.SetTime((double)shot.length*sample/(poses.Length-1));graph.Evaluate(0);
                    poses[sample]=arms.Select(b=>b.localRotation).ToArray();
                }
                playable.SetTime(0);graph.Evaluate(0);
                Assert.LessOrEqual(PlayerBowArmPoseDistance(poses[0],arms.Select(b=>b.localRotation).ToArray()),.1f,
                    "Repeated sampling of one clip time must reproduce the player's arm pose");
            }
            finally
            {
                if(graph.IsValid())graph.Destroy();
                animator.runtimeAnimatorController=bowController;
            }
            Assert.AreEqual(position,hero.transform.position);Assert.AreEqual(rotation,hero.transform.rotation);
            Assert.AreEqual(rigPosition,animator.transform.localPosition);Assert.AreEqual(rigRotation,animator.transform.localRotation);
            Assert.AreEqual(hash,Game.ComputeWorldHash());Assert.AreEqual(save,p.SaveString());
            for(int i=0;i<_keys.Length;i++)
            {Assert.AreEqual(hadKeys[i],PlayerPrefs.HasKey(_keys[i]));Assert.AreEqual(stored[i],PlayerPrefs.GetString(_keys[i],""));}

            float maximum=0;int second=-1,third=-1;
            for(int sample=1;sample<poses.Length;sample++)
            {
                float distance=PlayerBowArmPoseDistance(poses[0],poses[sample]);maximum=Mathf.Max(maximum,distance);
                if(distance<=.1f)continue;
                if(second<0)second=sample;else if(third<0&&PlayerBowArmPoseDistance(poses[second],poses[sample])>.1f)third=sample;
            }
            TestContext.WriteLine("Player bound bow clip: "+shot.name+", duration="+shot.length+"s, arm motion="+maximum+" degrees");
            Assert.Greater(maximum,.1f,"The player's equipped bow must move inside its clip, not merely blend to a frozen pose");
            Assert.Greater(third,second,"The player's bow take needs at least three distinct arm poses");

            // Pose the verified production controller only for native visual inspection; these are not gameplay inputs.
            float speed=animator.speed;
            try
            {
                foreach(float normalized in new[]{.2f,.5f,.8f})
                {
                    animator.speed=1;animator.Play(attackState,0,normalized);animator.Update(0);animator.speed=0;
                    if(normalized==.5f)
                    {
                        float angle=Vector3.Angle(hero.transform.up,bowVisual.up);
                        angle=Mathf.Min(angle,180f-angle);
                        TestContext.WriteLine("Player bow grip angle="+angle+"; boneToPalm="+(Quaternion.Inverse(animator.GetBoneTransform(HumanBodyBones.LeftHand).rotation)*gripProbe.LeftGoalRotation)+"; palm up/right/forward="+(gripProbe.LeftGoalRotation*Vector3.up)+" / "+(gripProbe.LeftGoalRotation*Vector3.right)+" / "+(gripProbe.LeftGoalRotation*Vector3.forward)+"; IK observed="+gripProbe.Observed);
                        Assert.Less(angle,30f,"The player must retain an upright bow at full draw");
                    }
                    yield return Capture("player-bow-"+Mathf.RoundToInt(normalized*100)+".jpg",heroDetail:true);
                }
            }
            finally{animator.speed=speed;}
            Assert.AreEqual(position,hero.transform.position);Assert.AreEqual(rotation,hero.transform.rotation);
            Assert.AreEqual(rigPosition,animator.transform.localPosition);Assert.AreEqual(rigRotation,animator.transform.localRotation);
            Assert.AreEqual(hash,Game.ComputeWorldHash());Assert.AreEqual(save,p.SaveString());
            for(int i=0;i<_keys.Length;i++)
            {Assert.AreEqual(hadKeys[i],PlayerPrefs.HasKey(_keys[i]));Assert.AreEqual(stored[i],PlayerPrefs.GetString(_keys[i],""));}

            yield return EquipPlayerBowTestItem(swordReceipt);
            Assert.AreEqual(WeaponFamily.Sword,p.Equipment.Weapon.Definition.Family);
            Assert.AreSame(meleeController,animator.runtimeAnimatorController,"Leaving the bow must restore the original melee controller");
            var swordVisual=(Transform)typeof(ArenaRuntime).GetField("_equippedVisual",Flags).GetValue(_runtime);
            Assert.IsNotNull(swordVisual);Assert.IsTrue(swordVisual.IsChildOf(animator.GetBoneTransform(HumanBodyBones.RightHand)));
            Assert.IsTrue(bowVisual==null,"Inventory switching must remove the old left-hand bow");
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]),out var saved));
            Assert.AreEqual(p.Equipment.Weapon.Definition.Id,saved.Equipment.Weapon.Definition.Id);
            Assert.IsTrue(saved.TryGetSection("combat.health",out _),"Inventory equip must persist the actual bow damage");
            var resumed=new ArenaSimulation(saved.HealthCheckpointSeedOr(0),saved,Game.CryptDepth);
            Assert.IsTrue(resumed.ResumeHealthCheckpoint(),"The inventory checkpoint must restore against the canonical roster");
            Assert.AreEqual(Game.PlayerHealth,resumed.PlayerHealth);
            CollectionAssert.AreEqual(Game.Monsters.Select(enemy=>enemy.Id).ToArray(),resumed.Monsters.Select(enemy=>enemy.Id).ToArray());
            CollectionAssert.AreEqual(Game.Monsters.Select(enemy=>enemy.Health).ToArray(),resumed.Monsters.Select(enemy=>enemy.Health).ToArray());
            CollectionAssert.AreEqual(Game.Monsters.Select(enemy=>enemy.MaxHealth).ToArray(),resumed.Monsters.Select(enemy=>enemy.MaxHealth).ToArray());
            CollectionAssert.AreEqual(Game.Monsters.Select(enemy=>enemy.IsDead).ToArray(),resumed.Monsters.Select(enemy=>enemy.IsDead).ToArray());
            CollectionAssert.AreEqual(Game.Monsters.Select(enemy=>enemy.LootGranted).ToArray(),resumed.Monsters.Select(enemy=>enemy.LootGranted).ToArray());
            Assert.AreEqual(Game.Kills,resumed.Kills);Assert.AreEqual(p.LifetimeKills,resumed.Progression.LifetimeKills);
            CollectionAssert.AreEqual(Game.GroundLoot.Select(drop=>drop.Id).ToArray(),resumed.GroundLoot.Select(drop=>drop.Id).ToArray());
            foreach(var enemy in Game.Monsters){enemy.Xmm=20000;enemy.Zmm=20000;}
            // Clear the real bow cooldown through scheduled Core ticks before checking the next accepted melee strike.
            for(int i=0;i<10;i++)TickOnce();
            var meleeTarget=Game.Monsters.FirstOrDefault(enemy=>enemy.Id!=target.Id&&!enemy.IsDead);
            Assert.IsNotNull(meleeTarget,"Melee uses another living crypt enemy; a bow kill must not be revived");
            meleeTarget.Xmm=Game.PlayerXmm+1000;meleeTarget.Zmm=Game.PlayerZmm;
            int healthBeforeMelee=meleeTarget.Health;
            animator.ResetTrigger("Melee");animator.SetFloat("MoveMagnitude",0);animator.Play(idleState,0,0);animator.Update(0);
            queue.Enqueue(0);TickOnce();
            for(int tick=0;tick<8&&meleeTarget.Health==healthBeforeMelee;tick++)TickOnce(); // combat v2 winds the strike up before it lands
            Assert.Less(meleeTarget.Health,healthBeforeMelee);
            hash=Game.ComputeWorldHash();save=p.SaveString();
            animator.Update(0);animator.Update(.15f);
            Assert.AreEqual(attackState,animator.GetCurrentAnimatorStateInfo(0).shortNameHash);
            Assert.IsFalse(animator.runtimeAnimatorController.animationClips.Contains(shot),"The sword must no longer use the bow override");
            Assert.AreEqual(hash,Game.ComputeWorldHash());Assert.AreEqual(save,p.SaveString());
        }

        private IEnumerator EquipPlayerBowTestItem(LootItem receipt)
        {
            var p=Game.Progression;
            typeof(ArenaRuntime).GetField("_selectedItem",Flags).SetValue(_runtime,p.Items.IndexOf(receipt));
            _runtime.OpenMenu(ArenaRuntime.MenuInventory);yield return null;
            var button=Find("EquipWeapon").GetComponent<Button>();Assert.IsTrue(button.interactable);
            button.onClick.Invoke();yield return null;_runtime.CloseMenu();yield return null;
            Assert.AreEqual(p.Equipment.ForItem(receipt).Definition.Id,p.Equipment.Weapon.Definition.Id);
        }

        private static float PlayerBowArmPoseDistance(Quaternion[] first,Quaternion[] second)
        {
            float angle=0;for(int i=0;i<first.Length;i++)angle=Mathf.Max(angle,Quaternion.Angle(first[i],second[i]));return angle;
        }
    }
}
