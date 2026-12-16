using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>Owner report 2026-11-15: attacks at the start enemies made combat sounds but showed no attack animation.</summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        /// <summary>Sample presentation timing at a device frame rate: every rendered frame advances game time by
        /// exactly 1/60 s. The validation editor renders on a software display at about 5 frames per second, where a
        /// 0.28 s knockback or a 0.6 s readable line falls between two frames. The fixture teardown resets it.</summary>
        private static void UseDeviceFrameClock() { UseFrameClock(1f / 60f); }

        /// <summary>Fixed game time per rendered frame. Scene flows that only wait for game time may use coarse steps:
        /// the village renders at about 2 frames per second here (measured), so 1/60 s steps would take minutes.</summary>
        private static void UseFrameClock(float secondsPerFrame) { Time.captureDeltaTime = secondsPerFrame; }

        /// <summary>Every executed ability shows a visible hero action in the real runtime flow (HUD route, fixed ticks, real frames).</summary>
        [UnityTest]
        public IEnumerator EveryExecutedAbilityShowsAVisibleHeroAction()
        {
            RequirePrivateArt("EntryHero", "Hero"); AssertActorArt("Wanderer");
            UseDeviceFrameClock();
            var hero = Find("Wanderer");
            Assert.IsNotNull(hero);
            var animator = hero.GetComponentInChildren<Animator>();
            Assert.IsNotNull(animator, "The private hero rig must be bound");
            Debug.Log("COMBAT_RIG controller=" + (animator.runtimeAnimatorController ? animator.runtimeAnimatorController.name : "none") +
                " culling=" + animator.cullingMode + " enabled=" + animator.enabled);
            var missing = new List<string>();
            for (int slot = 0; slot < 4; slot++)
            {
                // Under combat v2 slot 2 is no ability any more: the guard is held, and HeroClipsFollowTheCoresActions
                // checks that the hero raises and lowers it with the Core.
                if (Game.CombatV2 && slot == 2) continue;
                var target = Game.Monsters.Find(m => !m.IsDead);
                Assert.IsNotNull(target);
                target.Xmm = Game.PlayerXmm + 900; target.Zmm = Game.PlayerZmm; target.Health = 100000;
                for (int i = 0; i < Game.Cooldowns.Length; i++) Game.Cooldowns[i] = 0;
                typeof(ArenaSimulation).GetProperty("Resource").SetValue(Game, 100);
                if (slot == 2) typeof(ArenaSimulation).GetProperty("PlayerHealth").SetValue(Game, Game.MaxPlayerHealth / 2);
                // The slow, heavy tempo (revision 8) lets the unarmed heavy run 1.3 s: the next ability is tapped only once the
                // Core is idle again, as a player can only start it then.
                for (int frame = 0; frame < 120 && Game.ActionKind != CombatActionKind.None; frame++) yield return null;
                yield return null;
                int before = Animator.StringToHash("Idle");
                var seen = new List<string>();
                typeof(ArenaRuntime).GetMethod("RouteHudControl", Flags).Invoke(_runtime, new object[] { ArenaHudControl.Skill0 + slot });
                bool action = false;
                float until = Time.time + 1.2f;
                while (Time.time < until)
                {
                    yield return null;
                    var state = animator.GetCurrentAnimatorStateInfo(0);
                    string name = state.IsName("Melee") ? "Melee" : state.IsName("Cast") ? "Cast" : state.IsName("Guard") ? "Guard" :
                        state.IsName("Move") ? "Move" : state.IsName("Idle") ? "Idle" : "other";
                    if (seen.Count == 0 || seen[seen.Count - 1] != name) seen.Add(name);
                    if (name == "Melee" || name == "Cast" || name == "Guard") action = true;
                }
                Debug.Log("COMBAT_SLOT " + slot + " message=" + Message() + " states=" + string.Join(">", seen));
                if (!action) missing.Add("slot " + slot + " (" + Message() + ")");
                if (slot == 1) yield return Capture("combat-heavy-strike.png", true);
            }
            Assert.IsEmpty(missing, "Executed abilities without a visible hero action: " + string.Join(", ", missing));
        }

        /// <summary>Hits knock the visual back and let it spring onto the Core position; kills topple; level-ups shine.</summary>
        [UnityTest]
        public IEnumerator HitsReactOpticallyKillsToppleAndLevelUpsShine()
        {
            RequirePrivateArt("EntryHero", "Hero"); AssertActorArt("Wanderer");
            UseDeviceFrameClock();
            var target = Game.Monsters.Find(m => !m.IsDead);
            foreach (var other in Game.Monsters) if (other != target) { other.Xmm = 20000; other.Zmm = 20000; }
            target.Xmm = target.PreviousXmm = Game.PlayerXmm + 900; target.Zmm = target.PreviousZmm = Game.PlayerZmm; target.Health = 100000;
            var visuals = (Dictionary<int, Transform>)typeof(ArenaRuntime).GetField("_monsterVisuals", Flags).GetValue(_runtime);
            var visual = visuals[target.Id];
            var rig = Camera.main.GetComponent<ArenaCameraRig>();
            yield return null;
            for (int i = 0; i < Game.Cooldowns.Length; i++) Game.Cooldowns[i] = 0;
            typeof(ArenaRuntime).GetMethod("RouteHudControl", Flags).Invoke(_runtime, new object[] { ArenaHudControl.Skill0 });
            float maxOffset = 0f, finalOffset = 0f; bool shook = false;
            float until = Time.time + .9f;
            while (Time.time < until)
            {
                yield return null;
                var core = new Vector3(target.Xmm / 1000f, 0f, target.Zmm / 1000f);
                var seen = visual.position; seen.y = 0f;
                finalOffset = Vector3.Distance(seen, core);
                maxOffset = Mathf.Max(maxOffset, finalOffset);
                shook |= rig != null && rig.Shaking;
            }
            Debug.Log("COMBAT_HIT maxOffset=" + maxOffset.ToString("0.000") + " finalOffset=" + finalOffset.ToString("0.000") + " shook=" + shook);
            Assert.That(maxOffset, Is.InRange(.15f, .6f), "A hit must visibly knock the enemy back, but only a short distance");
            Assert.Less(finalOffset, .06f, "The knockback is optical and returns onto the Core position");
            Assert.IsTrue(shook, "Accepted hits shake the camera briefly");

            // A kill shows the fall instead of making the visual vanish at once: a figure with a death clip plays it
            // (and lies still for a moment), any other figure topples.
            Animator dying = ClipEnemy(visual.gameObject);
            target.Health = 1; for (int i = 0; i < Game.Cooldowns.Length; i++) Game.Cooldowns[i] = 0;
            typeof(ArenaRuntime).GetMethod("RouteHudControl", Flags).Invoke(_runtime, new object[] { ArenaHudControl.Skill0 });
            float maxTilt = 0f; bool visibleWhileDead = false; bool hiddenLater = false; bool deathClip = false;
            until = Time.time + (dying != null ? 5.2f : 2.2f);
            bool captured = false;
            while (Time.time < until)
            {
                yield return null;
                if (!target.IsDead) continue;
                if (visual.gameObject.activeSelf)
                {
                    visibleWhileDead = true; maxTilt = Mathf.Max(maxTilt, Vector3.Angle(visual.up, Vector3.up));
                    deathClip |= dying != null && EnemyShows(dying, "Death");
                }
                else hiddenLater = true;
                if (!captured && (dying != null ? deathClip : maxTilt > 40f)) { captured = true; yield return Capture("combat-topple.png"); }
            }
            Debug.Log("COMBAT_DEATH tilt=" + maxTilt.ToString("0.0") + " deathClip=" + deathClip + " visibleWhileDead=" + visibleWhileDead + " hiddenLater=" + hiddenLater);
            Assert.IsTrue(target.IsDead);
            Assert.IsTrue(visibleWhileDead, "A defeated enemy stays visible while it falls");
            if (dying != null)
            {
                Assert.IsTrue(deathClip, "A defeated enemy with a death clip plays it");
                Assert.Less(maxTilt, 5f, "The clip does the falling; the visual is not toppled on top of it");
            }
            else Assert.Greater(maxTilt, 50f, "A defeated enemy topples over");
            Assert.IsTrue(hiddenLater, "The fallen enemy is removed after its fall");

            // Level-up: explicit fixture through the canonical Core experience method used by kills and loot.
            var level = Game.Progression.Level;
            Game.Progression.EarnExperience(CharacterProgression.RequiredExperienceForLevel(level + 1) - Game.Progression.TotalExperience);
            Assert.AreEqual(level + 1, Game.Progression.Level);
            _runtime.enabled = true;
            yield return null; yield return null;
            var light = GameObject.Find("Level-up light");
            var banner = (UnityEngine.UI.Text)typeof(ArenaRuntime).GetField("_hudLevelBanner", Flags).GetValue(_runtime);
            Debug.Log("COMBAT_LEVEL level=" + Game.Progression.Level + " light=" + (light != null && light.GetComponent<Light>().enabled) + " banner=" + (banner != null && banner.gameObject.activeInHierarchy ? banner.text : "hidden"));
            Assert.IsTrue(light != null && light.GetComponent<Light>().enabled, "A level-up flashes a light at the hero");
            Assert.IsTrue(banner != null && banner.gameObject.activeInHierarchy && banner.text.Contains("STUFE"), "A level-up shows the new level");
            yield return Capture("combat-level-up.png", true);
        }

        /// <summary>
        /// Path A (owner 2026-12-16): a heavy strike breaks a ghoul's stance and it reels back; a follow-up while it
        /// reels knocks it down, it lies on the ground, and it gets up when the Core ends its pause. Real HUD route.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator BrokenStanceReelsAndAKnockedDownCreatureLiesAndRises()
        {
            RequirePrivateArt("EntryHero", "Hero"); AssertActorArt("Wanderer");
            UseDeviceFrameClock();
            var target = Game.Monsters.Find(m => !m.IsDead);
            foreach (var other in Game.Monsters) if (other != target) { other.Xmm = 20000; other.Zmm = 20000; }
            target.Kind = 0; target.Role = MonsterRole.None; target.BossWindupTicks = 0; target.AttackCooldownTicks = 100000;
            target.Xmm = target.PreviousXmm = Game.PlayerXmm + 900; target.Zmm = target.PreviousZmm = Game.PlayerZmm;
            target.MaxHealth = 100000; target.Health = 100000;
            var visuals = (Dictionary<int, Transform>)typeof(ArenaRuntime).GetField("_monsterVisuals", Flags).GetValue(_runtime);
            var visual = visuals[target.Id];
            yield return null;
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            yield return null;
            Assert.IsTrue(Game.CombatV2, "The entry game fights by combat v2");
            for (int i = 0; i < Game.Cooldowns.Length; i++) Game.Cooldowns[i] = 0;
            typeof(ArenaRuntime).GetMethod("RouteHudControl", Flags).Invoke(_runtime, new object[] { ArenaHudControl.Skill1 });
            float until = Time.time + 2f, reel = 0f;
            while (Time.time < until && !target.Staggered) yield return null;
            Assert.IsTrue(target.Staggered, "The heavy strike breaks the ghoul's stance");
            until = Time.time + .4f;
            while (Time.time < until && target.Staggered) { yield return null; reel = Mathf.Max(reel, Vector3.Angle(visual.up, Vector3.up)); }
            Debug.Log("COMBAT_STAGGER reel=" + reel.ToString("0.0"));
            Assert.That(reel, Is.InRange(10f, 50f), "A staggering ghoul visibly reels back, but stays on its feet");

            until = Time.time + 2f;
            while (Time.time < until && Game.ActionKind != CombatActionKind.None) yield return null;
            Assert.IsTrue(target.Staggered, "The ghoul still reels when the hero can strike again");
            for (int i = 0; i < Game.Cooldowns.Length; i++) Game.Cooldowns[i] = 0;
            typeof(ArenaRuntime).GetMethod("RouteHudControl", Flags).Invoke(_runtime, new object[] { ArenaHudControl.Skill0 });
            until = Time.time + 2f;
            while (Time.time < until && !target.KnockedDown) yield return null;
            Assert.IsTrue(target.KnockedDown, "A follow-up on the reeling ghoul knocks it down");
            float lying = 0f; bool captured = false;
            until = Time.time + 3f;
            while (Time.time < until && target.KnockedDown)
            {
                yield return null;
                lying = Mathf.Max(lying, Vector3.Angle(visual.up, Vector3.up));
                if (!captured && lying > 60f) { captured = true; yield return Capture("combat-knockdown.png"); }
            }
            Assert.IsFalse(target.KnockedDown, "The ghoul gets up when its pause is over");
            until = Time.time + 1f;
            while (Time.time < until) yield return null;
            float upright = Vector3.Angle(visual.up, Vector3.up);
            Debug.Log("COMBAT_KNOCKDOWN lying=" + lying.ToString("0.0") + " upright=" + upright.ToString("0.0"));
            Assert.Greater(lying, 60f, "A knocked-down ghoul lies on the ground");
            Assert.Less(upright, 12f, "Back on its feet it stands upright again");
        }

        /// <summary>
        /// Review of #419: a figure with attack and death clips must not swing while its stance is broken (its blow was lost),
        /// a figure killed while it lies on the ground dies from an upright base instead of keeping the fall tilt, and a new
        /// run starts every figure upright.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator AStaggeringFigureShowsNoBlowAndAFallenOneDiesFromItsOwnPose()
        {
            RequirePrivateArt("EntryHero", "Hero"); AssertActorArt("Wanderer");
            UseDeviceFrameClock();
            var target = Game.Monsters.FirstOrDefault(m => !m.IsDead && m.Kind <= 2 && ClipEnemy(Find("Enemy_" + m.Id)) != null);
            Assert.IsNotNull(target, "The crypt has a figure with attack and death clips");
            foreach (var other in Game.Monsters) if (other != target) { other.Xmm = 20000; other.Zmm = 20000; }
            target.Role = MonsterRole.None; target.BossWindupTicks = 0; target.AttackCooldownTicks = 100000;
            target.Xmm = target.PreviousXmm = Game.PlayerXmm + 15000; target.Zmm = target.PreviousZmm = Game.PlayerZmm;
            target.MaxHealth = 100000; target.Health = 100000;
            var visuals = (Dictionary<int, Transform>)typeof(ArenaRuntime).GetField("_monsterVisuals", Flags).GetValue(_runtime);
            var visual = visuals[target.Id];
            Animator rig = ClipEnemy(visual.gameObject);
            var staggered = typeof(MonsterState).GetProperty("Staggered");
            var problems = new List<string>();
            yield return null;
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            // The fixture's own cooldown jump reads as an old-combat blow. A cross-fade shows on the animator only after its
            // next update, so let it take hold before waiting for that swing to end: the window below must start clean.
            for (int frame = 0; frame < 4; frame++) yield return null;
            float until = Time.time + 6f;
            while (Time.time < until && EnemyShows(rig, "Attack")) yield return null;
            Assert.IsFalse(EnemyShows(rig, "Attack"), "The fixture's own swing is over before the stance breaks");

            // A creature on its way to the hero (no windup, no pause) whose stance breaks: the Core starts a pause without a blow.
            target.AttackCooldownTicks = 0;
            for (int frame = 0; frame < 4; frame++) yield return null;
            Assert.IsFalse(EnemyShows(rig, "Attack"), "A creature on its way starts no swing of its own");
            staggered.SetValue(target, true);
            target.AttackCooldownTicks = CombatV2Rules.EnemyRecoveryTicks(target.Role, target.Kind) + 1;
            bool swung = false;
            until = Time.time + .4f;
            while (Time.time < until) { yield return null; swung |= EnemyShows(rig, "Attack"); }
            if (swung) problems.Add("a staggering figure played its attack although it lost its blow");
            staggered.SetValue(target, false); target.AttackCooldownTicks = 100000;
            for (int frame = 0; frame < 4; frame++) yield return null;
            until = Time.time + 6f;
            while (Time.time < until && EnemyShows(rig, "Attack")) yield return null;

            // Knocked down, then killed while it lies.
            target.Xmm = target.PreviousXmm = Game.PlayerXmm + 900; target.Zmm = target.PreviousZmm = Game.PlayerZmm;
            yield return null;
            var route = typeof(ArenaRuntime).GetMethod("RouteHudControl", Flags);
            for (int i = 0; i < Game.Cooldowns.Length; i++) Game.Cooldowns[i] = 0;
            route.Invoke(_runtime, new object[] { ArenaHudControl.Skill1 });
            until = Time.time + 2f;
            while (Time.time < until && !target.Staggered) yield return null;
            Assert.IsTrue(target.Staggered, "The heavy strike breaks the figure's stance");
            until = Time.time + 2f;
            while (Time.time < until && Game.ActionKind != CombatActionKind.None) yield return null;
            for (int i = 0; i < Game.Cooldowns.Length; i++) Game.Cooldowns[i] = 0;
            route.Invoke(_runtime, new object[] { ArenaHudControl.Skill0 });
            until = Time.time + 2f;
            while (Time.time < until && !target.KnockedDown) yield return null;
            Assert.IsTrue(target.KnockedDown, "A follow-up knocks the figure down");
            until = Time.time + .5f;
            while (Time.time < until) yield return null;
            until = Time.time + 2f;
            while (Time.time < until && Game.ActionKind != CombatActionKind.None) yield return null;
            target.Health = 1;
            for (int i = 0; i < Game.Cooldowns.Length; i++) Game.Cooldowns[i] = 0;
            route.Invoke(_runtime, new object[] { ArenaHudControl.Skill0 });
            until = Time.time + 2f;
            while (Time.time < until && !target.IsDead) yield return null;
            Assert.IsTrue(target.IsDead, "The strike kills the fallen figure");
            float deathTilt = 0f;
            until = Time.time + .5f;
            while (Time.time < until) { yield return null; if (visual.gameObject.activeSelf) deathTilt = Mathf.Max(deathTilt, Vector3.Angle(visual.up, Vector3.up)); }
            if (deathTilt >= 20f) problems.Add("its death froze the knockdown tilt (" + deathTilt.ToString("0.0") + " degrees) instead of falling from its own pose");

            var weight = (Dictionary<int, float>)typeof(ArenaRuntime).GetField("_stanceWeight", Flags).GetValue(_runtime);
            typeof(ArenaRuntime).GetMethod("ResetCombatFeel", Flags).Invoke(_runtime, null);
            if (weight.Count != 0) problems.Add("a new run kept " + weight.Count + " stance poses");
            Debug.Log("COMBAT_DOWN_DEATH swung=" + swung + " deathTilt=" + deathTilt.ToString("0.0") + " kept=" + weight.Count);
            Assert.IsEmpty(problems, string.Join("; ", problems));
        }

        [UnityTest]
        public IEnumerator EnemyDeathFinishesAfterAnimatorHitStop()
        {
            var enemy = Game.Monsters.Find(m => !m.IsDead && ClipEnemy(Find("Enemy_" + m.Id)) != null);
            if (enemy == null && string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("ARE_ENTRY_EVIDENCE_DIR")))
                Assert.Ignore("No spawned enemy has a bound death animator.");
            Assert.IsNotNull(enemy, "Native character acceptance requires a living enemy with an animated defeat.");
            _runtime.enabled = false;
            UseFrameClock(.05f);
            enemy.Xmm = enemy.PreviousXmm = Game.PlayerXmm + 1700;
            enemy.Zmm = enemy.PreviousZmm = Game.PlayerZmm;
            var visual = Find("Enemy_" + enemy.Id);
            var animator = ClipEnemy(visual);

            yield return EnemyFrames(6);
            enemy.Health = 0;
            for (int frame = 0; frame < 20 && !animator.GetCurrentAnimatorStateInfo(0).IsName("Death"); frame++)
                yield return EnemyFrames(1);
            var death = animator.GetCurrentAnimatorStateInfo(0);
            Assert.IsTrue(death.IsName("Death"), "The visible figure must complete its transition into the death state.");
            Assert.Greater(death.length, 0f);
            Assert.IsFalse(float.IsInfinity(death.length));

            float speed = animator.speed;
            try
            {
                animator.speed = 0f;
                yield return EnemyFrames(2);
                Assert.IsTrue(visual.activeSelf, "The figure must stay visible while its motion is paused.");
            }
            finally { animator.speed = speed; }

            yield return EnemyFrames(Mathf.CeilToInt(death.length / Time.captureDeltaTime));
            Assert.IsTrue(visual.activeSelf, "The figure remains visible through its complete death motion.");
            for (int frame = 0; frame < 60 && visual.activeSelf; frame++) yield return EnemyFrames(1);
            Assert.IsFalse(visual.activeSelf, "The resumed motion, rest and sink must finish.");
        }

        /// <summary>The retained legacy instant attack uses its original finite facing hold while movement continues.</summary>
        [UnityTest]
        public IEnumerator TargetFacingHoldsWhileRunningDuringTheAction()
        {
            _runtime.enabled = false;
            var progression = CharacterProgression.CreateEntryProfile();
            typeof(ArenaRuntime).GetMethod("InstallNewRun", Flags).Invoke(_runtime,
                new object[] { new ArenaSimulation(71, progression, 1, LootCatalog.Version1, NativeJourneyMaps), "Kampfversion 1" });
            Assert.IsFalse(Game.CombatV2, "Use the real legacy profile; do not turn a v2 action backwards into v1.");
            var hero = ArrangeFacingEncounter(true);
            long initialX = Game.PlayerXmm;
            _runtime.enabled = true;
            RouteFacingControl(ArenaHudControl.Skill0);
            for (int frame = 0; frame < 4 && Game.Cooldowns[0] == 0; frame++) yield return null;
            Assert.Greater(Game.Cooldowns[0], 0, "The legacy skill was accepted by the runtime input queue.");
            float start = Time.time; float duringAction = -1f, afterAction = -1f;
            while (Time.time - start < .8f)
            {
                yield return null;
                float north = Vector3.Dot(hero.forward, Vector3.forward), east = Vector3.Dot(hero.forward, Vector3.right);
                if (Time.time - start > .15f && Time.time - start < .35f) duringAction = Mathf.Max(duringAction, north);
                if (Time.time - start > .6f) afterAction = Mathf.Max(afterAction, east);
            }
            Assert.Greater(Game.PlayerXmm, initialX, "The scene must contain real accepted eastward movement.");
            Debug.Log("COMBAT_FACING_LEGACY duringAction=" + duringAction.ToString("0.00") + " afterAction=" + afterAction.ToString("0.00"));
            Assert.Greater(duringAction, .8f, "While its action plays the running hero faces the accepted target");
            Assert.Greater(afterAction, .8f, "After the action the hero faces its movement again");
        }

        /// <summary>Review fix: two abilities resolved in the same tick each show their own hero action.</summary>
        [UnityTest]
        public IEnumerator SameTickAbilitiesEachShowAnAction()
        {
            RequirePrivateArt("EntryHero", "Hero"); AssertActorArt("Wanderer");
            var target = Game.Monsters.Find(m => !m.IsDead);
            foreach (var other in Game.Monsters) if (other != target) { other.Xmm = 20000; other.Zmm = 20000; }
            target.Xmm = target.PreviousXmm = Game.PlayerXmm + 900; target.Zmm = target.PreviousZmm = Game.PlayerZmm; target.Health = 100000;
            var animator = Find("Wanderer").GetComponentInChildren<Animator>();
            yield return null;
            for (int i = 0; i < Game.Cooldowns.Length; i++) Game.Cooldowns[i] = 0;
            typeof(ArenaSimulation).GetProperty("Resource").SetValue(Game, 100);
            var route = typeof(ArenaRuntime).GetMethod("RouteHudControl", Flags);
            route.Invoke(_runtime, new object[] { ArenaHudControl.Skill0 });
            route.Invoke(_runtime, new object[] { ArenaHudControl.Skill1 });
            int starts = 0; bool inMelee = false; float lastTime = 0f;
            float until = Time.time + 1.6f;
            while (Time.time < until)
            {
                yield return null;
                var state = animator.GetCurrentAnimatorStateInfo(0);
                bool melee = state.IsName("Melee");
                if (melee && (!inMelee || state.normalizedTime + .05f < lastTime)) starts++;
                inMelee = melee; lastTime = melee ? state.normalizedTime : 0f;
            }
            Debug.Log("COMBAT_SAME_TICK starts=" + starts + " message=" + Message());
            // Combat v2 runs one action at a time: the first tap starts its strike, the second is refused until it ends.
            if (Game.CombatV2) Assert.GreaterOrEqual(starts, 1, "The accepted strike must be visible");
            else Assert.GreaterOrEqual(starts, 2, "Strike and Heavy Strike in one tick must both be visible");
        }

        /// <summary>Review fix: a defeated enemy's skeleton stays frozen after the brief hit-stop ends.</summary>
        [UnityTest]
        public IEnumerator DefeatedEnemiesStayFrozenAfterHitStop()
        {
            RequirePrivateArt("EntryHero", "Hero"); AssertActorArt("Wanderer");
            var target = Game.Monsters.Find(m => !m.IsDead);
            foreach (var other in Game.Monsters) if (other != target) { other.Xmm = 20000; other.Zmm = 20000; }
            target.Xmm = target.PreviousXmm = Game.PlayerXmm + 900; target.Zmm = target.PreviousZmm = Game.PlayerZmm; target.Health = 1;
            var visuals = (Dictionary<int, Transform>)typeof(ArenaRuntime).GetField("_monsterVisuals", Flags).GetValue(_runtime);
            var dying = visuals[target.Id];
            yield return null;
            for (int i = 0; i < Game.Cooldowns.Length; i++) Game.Cooldowns[i] = 0;
            typeof(ArenaRuntime).GetMethod("RouteHudControl", Flags).Invoke(_runtime, new object[] { ArenaHudControl.Skill0 });
            // The check runs a moment after the kill, when the hit-stop (0.06 s) is over, whatever the frame rate is.
            float start = Time.time, deadAt = -1f; bool checkedFrozen = false;
            while (Time.time - start < 1.4f)
            {
                yield return null;
                if (target.IsDead && deadAt < 0f) deadAt = Time.time;
                if (target.IsDead && Time.time - deadAt > .2f && dying.gameObject.activeSelf && !checkedFrozen)
                {
                    checkedFrozen = true;
                    // A toppling figure stays frozen; a figure with a death clip must keep playing it once the hit-stop ends.
                    bool clip = ClipEnemy(dying.gameObject) != null;
                    foreach (var animator in dying.GetComponentsInChildren<Animator>())
                        if (clip) Assert.Greater(animator.speed, 0f, "An enemy with a death clip keeps playing it after hit-stop");
                        else Assert.AreEqual(0f, animator.speed, "The falling enemy's skeleton must stay frozen after hit-stop");
                }
            }
            Assert.IsTrue(target.IsDead && checkedFrozen, "The frozen check must run during the fall");
        }

        /// <summary>Review fix: hits on the road bear reach its dedicated visual (bosses are not pooled enemies).</summary>
        [UnityTest]
        public IEnumerator RoadBearReactsToHitsOptically()
        {
            RequirePrivateArt("RoadBear");
            UseDeviceFrameClock();
            _runtime.enabled = false;
            ArrangeCryptKill(); CollectCryptLoot();
            MoveStory(0, 24000); TravelStory();
            var ilyan = Game.Npcs.Find(n => n.Id == 0); ilyan.Xmm = Game.PlayerXmm + 1000; ilyan.Zmm = Game.PlayerZmm;
            yield return StoryAction(HungerAction.HearIlyan);
            MoveStory(0, 24000); TravelStory(); MoveStory(0, 3000);
            Assert.IsTrue(Game.Progression.Road.Started, "The road encounter must be running");
            var bear = Game.Progression.Road.Bear;
            bear.Xmm = bear.PreviousXmm = Game.PlayerXmm + 900; bear.Zmm = bear.PreviousZmm = Game.PlayerZmm; bear.Health = bear.MaxHealth; bear.BossWindupTicks = 0;
            _runtime.enabled = true;
            yield return null;
            // The arrangement above sets the hero down 24 m up the road without a frame in between, so the camera would
            // glide after him through the whole measurement. A player's camera is with him when the fight begins.
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            yield return null;
            var bearVisual = Find("ARE_Road_Bear").transform;
            for (int i = 0; i < Game.Cooldowns.Length; i++) Game.Cooldowns[i] = 0;
            typeof(ArenaRuntime).GetMethod("RouteHudControl", Flags).Invoke(_runtime, new object[] { ArenaHudControl.Skill0 });
            float maxOffset = 0f, finalOffset = 0f; float start = Time.time;
            while (Time.time - start < .7f)
            {
                yield return null;
                var core = new Vector3(bear.Xmm / 1000f, 0f, bear.Zmm / 1000f);
                var seen = bearVisual.position; seen.y = 0f;
                finalOffset = Vector3.Distance(seen, core); maxOffset = Mathf.Max(maxOffset, finalOffset);
            }
            Debug.Log("COMBAT_BOSS maxOffset=" + maxOffset.ToString("0.000") + " finalOffset=" + finalOffset.ToString("0.000") + " message=" + Message());
            Assert.That(maxOffset, Is.InRange(.15f, .6f), "A hit on the road bear knocks its own visual back");
            Assert.Less(finalOffset, .06f, "The bear springs back onto its Core position");
        }
    }
}
