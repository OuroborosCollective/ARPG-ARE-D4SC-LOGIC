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
    /// <summary>
    /// What the player sees of the hero, measured on his skeleton while the real runtime runs its frames (owner's TikTok
    /// stream of Play 1.0.3, 2026-12-11: rigid hero, gliding in one pose, sinking into the floor while fighting). Standing he
    /// breathes (idle), walking his legs swing, three strikes in a row play the combo's stages, and his feet stay on the
    /// ground through strikes and the dodge. Needs the private hero; without it the test is ignored.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        private sealed class HeroBones
        {
            public Animator Rig; public Transform Root, Hips, LeftFoot, RightFoot, RightHand, Head;
            public float LowestFootBelowGround, LowestHipsAboveGround = float.MaxValue;
            public string Worst = "", WorstHips = "";
            public void Ground(string phase)
            {
                float ground = Root.position.y - 1.05f;
                float foot = Mathf.Min(LeftFoot.position.y, RightFoot.position.y) - ground;
                float hips = Hips.position.y - ground;
                if (-foot > LowestFootBelowGround) { LowestFootBelowGround = -foot; Worst = phase + " feet " + foot.ToString("F2"); }
                // One measure for every phase, the dodge included (issue #336). Measured at a fixed 60 Hz, every dodge of
                // every armour load keeps the hips at 0.68 m (standing: 0.99 m): far above the 0.35 m that tells a body in
                // the floor, so the dodge needs no limit of its own.
                if (hips < LowestHipsAboveGround)
                {
                    LowestHipsAboveGround = hips;
                    WorstHips = phase + (Rig.GetComponent<HcapHeroProjection>()?.SampledClip ?? "");
                }
            }
        }

        private HeroBones HeroSkeleton()
        {
            var animators = (Animator[])typeof(ArenaRuntime).GetField("_heroMeleeAnimations", Flags).GetValue(_runtime);
            Assert.Greater(animators.Length, 0, "The hero has his animated figure (EntryHero), not the capsule");
            var rig = animators[0];
            Assert.IsTrue(rig.isHuman, "The hero's figure is a humanoid rig");
            var b = new HeroBones { Rig = rig, Root = Find("Wanderer").transform, Hips = rig.GetBoneTransform(HumanBodyBones.Hips),
                LeftFoot = rig.GetBoneTransform(HumanBodyBones.LeftFoot), RightFoot = rig.GetBoneTransform(HumanBodyBones.RightFoot),
                RightHand = rig.GetBoneTransform(HumanBodyBones.RightHand), Head = rig.GetBoneTransform(HumanBodyBones.Head) };
            Assert.IsNotNull(b.Hips); Assert.IsNotNull(b.LeftFoot); Assert.IsNotNull(b.RightFoot); Assert.IsNotNull(b.RightHand);
            return b;
        }

        private void ScriptMove(long x, long z) => _runtime.ScriptMove(x == 0 && z == 0 ? ((long x, long z)?)null : (x, z));


        /// <summary>A test of private art ignores itself only where none of the named private prefabs is provisioned (GitHub's
        /// Unity run has no private art); a provisioned prefab that does not bind still fails.</summary>
        private static void RequirePrivateArt(params string[] anyOf)
        {
            if (!anyOf.Any(PassiveArtVisuals.Has) && string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("ARE_REQUIRE_PRIVATE_ART")))
                Assert.Ignore("Requires the private art " + string.Join(" or ", anyOf));
        }

        /// <summary>A private animation clip that is loaded on its own (the bow shot): absent, the test has nothing to show.</summary>
        private static void RequirePrivateClip(string resourcePath)
        {
            if (Resources.Load<AnimationClip>(resourcePath) == null && string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("ARE_REQUIRE_PRIVATE_ART")))
                Assert.Ignore("Requires the private animation clip " + resourcePath);
        }

        /// <summary>The recorded sound library is private too. A sound test ignores itself only where the library is not
        /// provisioned, never because no evidence folder is named (issue #312).</summary>
        private static void RequirePrivateAudio()
        {
            if (Resources.Load<AtmosphereLibrary>("AshenAtmosphere") == null && string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("ARE_REQUIRE_PRIVATE_ART")))
                Assert.Ignore("Requires the private sound library AshenAtmosphere");
        }

        /// <summary>
        /// Issue #336: a dodge is measured like every other phase, with the true height of the hips against the same
        /// 0.35 m. Runs on plain transforms, so it needs no private art.
        /// </summary>
        [Test]
        public void TheGroundMeasureTakesTheHipsOfADodgeAsTheyAre()
        {
            var root = new GameObject("GroundMeasure_Root");
            try
            {
                root.transform.position = new Vector3(0f, 1.05f, 0f); // the measure takes the floor 1.05 m below the hero's root
                Transform At(string name, float height)
                {
                    var bone = new GameObject(name).transform;
                    bone.SetParent(root.transform, false); bone.position = new Vector3(0f, height, 0f);
                    return bone;
                }
                var bones = new HeroBones { Rig = root.AddComponent<Animator>(), Root = root.transform, Hips = At("Hips", .1f),
                    LeftFoot = At("LeftFoot", .02f), RightFoot = At("RightFoot", .02f) };
                bones.Ground("dodge");
                Assert.AreEqual(.1f, bones.LowestHipsAboveGround, .001f, "Hips 0.10 m above the floor in a dodge are measured as 0.10 m");
                Assert.IsFalse(bones.LowestHipsAboveGround > .35f, "… and such a dodge fails the hero's 0.35 m");
                bones.Ground("walk");
                Assert.AreEqual(0f, bones.LowestFootBelowGround, .001f, "Feet above the floor are not counted as sunk");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [UnityTest, Timeout(600000), Category("PrivateArt")]
        public IEnumerator HeroBreathesWalksStrikesHisComboAndStaysOnTheGround()
        {
            HcapHeroProjection.Enabled = true; // the dormant captures stay tested for the retargeted version (owner 12-17, C)
            if (Resources.Load<GameObject>("ARE/Visuals/EntryHero") == null) Assert.Ignore("Requires the private hero (Resources/ARE/Visuals/EntryHero)");
            var hero = HeroSkeleton();
            var failures = new List<string>();
            void Expect(bool ok, string what) { if (!ok) failures.Add(what); }
            float previousCaptureDeltaTime = Time.captureDeltaTime;
            ArrangeCryptKill(); // an empty crypt: nobody interrupts the measured moves
            _runtime.enabled = true;
            try
            {
                for (int i = 0; i < 20; i++) yield return null;

                // Sample every phase at 60 Hz. At the software renderer's variable frame
                // rate complete changes of the leading foot can fall between two samples.
                Time.captureDeltaTime = 1f / 60f;
                // Standing: the idle breathes, so the head is not frozen.
                Quaternion headStart = hero.Head.localRotation; float headTurn = 0f;
                for (float t = 0; t < 2f; t += Time.deltaTime)
                {
                    headTurn = Mathf.Max(headTurn, Quaternion.Angle(headStart, hero.Head.localRotation)); hero.Ground("idle");
                    yield return null;
                }
                Expect(headTurn > .5f, "Standing, the hero breathes (idle): head turned only " + headTurn.ToString("F2") + " deg");

                // Walking: the legs swing, the feet change places front to back several times.
                long startX = Game.PlayerXmm, startZ = Game.PlayerZmm;
                ScriptMove(0, 10000);
                int swaps = 0; float last = 0f; float handTravel = 0f; Vector3 handBefore = hero.Root.InverseTransformPoint(hero.RightHand.position);
                const int walkFrames = 150; // 2.5 seconds at the same cadence as the dodge
                for (int frame = 0; frame < walkFrames; frame++)
                {
                    float lead = hero.Root.InverseTransformPoint(hero.LeftFoot.position).z - hero.Root.InverseTransformPoint(hero.RightFoot.position).z;
                    if (Mathf.Abs(lead) > .08f) { if (last != 0f && Mathf.Sign(lead) != Mathf.Sign(last)) swaps++; last = lead; }
                    var hand = hero.Root.InverseTransformPoint(hero.RightHand.position); handTravel = Mathf.Max(handTravel, Vector3.Distance(hand, handBefore));
                    hero.Ground("walk");
                    yield return null;
                }
                ScriptMove(0, 0);
                long walked = System.Math.Abs(Game.PlayerZmm - startZ) + System.Math.Abs(Game.PlayerXmm - startX);
                Assert.Greater(walked, 1500, "The Core moved the hero (the test walks for real)");
                Debug.Log($"Walked {walked} mm in {walkFrames} samples, {swaps} changes of the leading foot");
                Expect(swaps >= 3, "Walking, the feet swap front and back: only " + swaps + " swaps");
                for (int i = 0; i < 30; i++) yield return null;

                // The combo: the player taps the strike again and again (every 0.35 s, as on a phone); the taps chain the weapon's
                // stages instead of being dropped while the previous swing is still running.
                var queue = (Queue<PendingSkillIntent>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
                var seen = new HashSet<string>(); float strikeReach = 0f;
                Vector3 handStart = hero.Root.InverseTransformPoint(hero.RightHand.position);
                float nextTap = 0f;
                for (float t = 0; t < 3.2f; t += Time.deltaTime)
                {
                    if (t >= nextTap) { queue.Enqueue(0); nextTap += .35f; }
                    var projection = hero.Rig.GetComponent<HcapHeroProjection>();
                    if (projection != null && projection.SampledClip != null) seen.Add(projection.SampledClip);
                    strikeReach = Mathf.Max(strikeReach, Vector3.Distance(hero.Root.InverseTransformPoint(hero.RightHand.position), handStart));
                    hero.Ground("combo");
                    yield return null;
                }
                Expect(strikeReach > .35f, "A strike swings the sword hand: only " + strikeReach.ToString("F2") + " m");
                Expect(seen.Count >= 3, "Tapping strike for 3 s plays at least three combo stages, seen: " + string.Join(", ", seen));

                // The dodge rolls and gets up again.
                for (int i = 0; i < 30; i++) yield return null;
                Assert.IsTrue(Game.StartDodge(0, 10000), "The Core accepts the dodge");
                // Sample the complete 1.2 s dodge at a fixed 60 Hz so frame pacing cannot move the minimum.
                Time.captureDeltaTime = 1f / 60f;
                for (int frame = 0; frame < 72; frame++) { hero.Ground("dodge"); yield return null; }

                Expect(hero.LowestFootBelowGround < .12f, "The feet never sink into the floor: worst " + hero.Worst);
                Expect(hero.LowestHipsAboveGround > .35f, "The hips never go down into the floor, in the dodge neither: lowest " + hero.LowestHipsAboveGround.ToString("F2") + " m in " + hero.WorstHips);
                Assert.IsEmpty(failures, string.Join(" | ", failures));
            }
            finally { Time.captureDeltaTime = previousCaptureDeltaTime; ScriptMove(0, 0); _runtime.enabled = false; }
        }

        /// <summary>
        /// Issue #336: every dodge the game can show, the roll and the backstep of the four armour loads, measured on the
        /// hero's skeleton at a fixed 60 Hz. Each plays its own clip, the hips stay above the hero's 0.35 m and the feet on
        /// the floor. Measured in the main editor on 2026-12-15, twice each: lowest hips 0.68 m in all eight (standing
        /// 0.99 m), the feet never below the floor, the same to the millimetre in both rounds.
        /// </summary>
        [UnityTest, Timeout(900000), Category("PrivateArt")]
        public IEnumerator EveryDodgeOfEveryArmourLoadKeepsTheHeroOverTheFloor()
        {
            HcapHeroProjection.Enabled = true; // the dormant captures stay tested for the retargeted version (owner 12-17, C)
            var projection = RequireArmouryClips("armor_light__backstep", out var rig);
            var standingHero = HeroSkeleton();
            float clock = Time.captureDeltaTime;
            // A full frame takes a third of a second on a server without a graphics card: the game camera draws small here.
            var view = new RenderTexture(192, 108, 16) { name = "DodgeMeasure_View" };
            var camera = Camera.main; var shown = camera != null ? camera.targetTexture : null;
            if (camera != null) camera.targetTexture = view;
            _runtime.enabled = true;
            var failures = new List<string>(); var measured = new List<string>();
            try
            {
                Time.captureDeltaTime = 1f / 60f; // fixed sampling: frame pacing cannot move the lowest point
                for (int i = 0; i < 30; i++) yield return null;
                projection = projection ?? rig.GetComponent<HcapHeroProjection>();
                Assert.NotNull(projection, "The hero shows the HCAP library");
                float standing = standingHero.Hips.position.y - (standingHero.Root.position.y - 1.05f);
                var loads = new (string load, int material)[] { ("armor_light", -1), ("armor_medium", (int)ArmorMaterial.Leather),
                    ("armor_heavy", (int)ArmorMaterial.Chain), ("armor_overloaded", (int)ArmorMaterial.Plate) };
                foreach (var (load, material) in loads)
                {
                    for (int i = 0; material >= 0 && i < ArmorCatalog.Count; i++)
                    {
                        var piece = ArmorCatalog.Get(i);
                        if ((int)piece.Material != material) continue;
                        Game.Progression.Armor.Grant(piece); Assert.IsTrue(Game.Progression.Armor.Wear(piece));
                    }
                    foreach (bool roll in new[] { true, false })
                    {
                        string expected = load + (roll ? "__dodge_forward" : "__backstep");
                        for (int i = 0; i < 400 && (i < 60 || Game.ActionKind != CombatActionKind.None); i++) yield return null;
                        var bones = HeroSkeleton();
                        ScriptMove(0, roll ? 10000 : 0);
                        yield return null;
                        ulong before = Game.ActionSequence;
                        typeof(ArenaRuntime).GetField("_pendingDodge", Flags).SetValue(_runtime, true);
                        var clips = new HashSet<string>(); int frames = 0;
                        for (int frame = 0; frame < 140; frame++)
                        {
                            yield return null;
                            bool dodging = Game.ActionKind == CombatActionKind.Dodge;
                            if (!dodging && frames > 0) break;
                            if (!dodging) continue;
                            bones.Ground("dodge"); frames++;
                            if (projection.SampledClip != null) clips.Add(projection.SampledClip);
                        }
                        ScriptMove(0, 0);
                        string what = expected + " (lowest hips " + bones.LowestHipsAboveGround.ToString("F2") + " m, feet sunk " +
                            bones.LowestFootBelowGround.ToString("F2") + " m, " + frames + " frames)";
                        measured.Add(what);
                        if (Game.ActionSequence <= before || frames < 30) { failures.Add("Not played through: " + what); continue; }
                        if (clips.Count != 1 || !clips.Contains(expected)) failures.Add(expected + " shows " + string.Join(", ", clips));
                        if (!(bones.LowestHipsAboveGround > .35f)) failures.Add("The hips go into the floor: " + what);
                        if (!(bones.LowestFootBelowGround < .12f)) failures.Add("The feet sink into the floor: " + what);
                        if (!(bones.LowestHipsAboveGround < standing - .1f))
                            failures.Add("The body does not move (standing hips " + standing.ToString("F2") + " m): " + what);
                    }
                }
            }
            finally
            {
                Time.captureDeltaTime = clock; ScriptMove(0, 0); _runtime.enabled = false;
                if (camera != null) camera.targetTexture = shown;
                view.Release(); Object.Destroy(view);
            }
            Debug.Log("Dodges measured: " + string.Join(" | ", measured));
            Assert.AreEqual(8, measured.Count, "All eight dodges were tried");
            Assert.IsEmpty(failures, string.Join(" | ", failures) + " || measured: " + string.Join(" | ", measured));
        }

        private HeroBones RequireIssue299Hero(out HcapHeroProjection projection, out string bank)
        {
            if (Resources.Load<GameObject>("ARE/Visuals/EntryHero") == null || Resources.Load<TextAsset>("ARE/Hcap/index") == null)
            {
                if (string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("HCAP_REQUIRE_BANK")))
                    Assert.Ignore("Requires private EntryHero and the original HCAP bank");
                Assert.Fail("The required private EntryHero/HCAP fixture is missing");
            }
            var hero = HeroSkeleton(); projection = hero.Rig.GetComponent<HcapHeroProjection>();
            Assert.NotNull(projection, "The runtime binds HCAP to the real EntryHero");
            var weapon = Game.Progression.Equipment.Weapon?.Definition;
            Assert.IsTrue(weapon == null || (weapon.Family == WeaponFamily.Sword && !weapon.TwoHanded) || weapon.Family == WeaponFamily.Dagger,
                "Use the starter sword, or the fixture's actual dagger bank");
            Assert.IsNull(Game.Progression.Equipment.Shield); Assert.IsTrue(Game.CombatV2);
            bank = weapon?.Family == WeaponFamily.Dagger ? "dagger" : "straight_sword";
            for (int stage = 1; stage <= 3; stage++)
                Assert.NotNull(Resources.Load<AnimationClip>("ARE/Hcap/" + bank + "__attack_0" + stage), "Original attack clip " + stage);
            return hero;
        }

        private int Issue299ChainValue(string field)
        {
            var chain = typeof(ArenaRuntime).GetField("_meleeChain", Flags).GetValue(_runtime);
            return (int)chain.GetType().GetField(field, Flags).GetValue(chain);
        }

        private IEnumerator Issue299Tick(HeroBones hero, string phase)
        {
            ulong before = Game.CurrentTick;
            TickOnce(); // Real Update consumes _pendingSkills, calls Core.Step and projects the accepted action.
            yield return null; // Let the native animator/HCAP LateUpdate sample before reading the skeleton.
            Assert.AreEqual(before + 1, Game.CurrentTick, "Exactly one Core tick; no skipped rhythm or paused runtime");
            hero.Ground(phase);
        }

        private IEnumerator Issue299Rest(HeroBones hero)
        {
            // Time.captureDeltaTime applies from the next frame. Without this frame the first TickOnce adds the long frame
            // of the software-rendered editor (capped at 0.25 s) and steps the Core three times. The runtime is disabled,
            // so this frame steps nothing.
            yield return null;
            for (int tick = 0; tick < 16; tick++) yield return Issue299Tick(hero, "idle");
            Assert.AreEqual(CombatActionKind.None, Game.ActionKind);
            Assert.AreEqual(0, Game.Cooldowns[0]);
            Assert.AreEqual(-1, Issue299ChainValue("_stage"), "Standing chain expires through real Core ticks");
        }

        [UnityTest, Timeout(600000), Category("PrivateArt")]
        public IEnumerator ThreeStandingTapsAtSixAndNineCoreTicksPlayThreeAcceptedHcapStages()
        {
            HcapHeroProjection.Enabled = true; // the dormant captures stay tested for the retargeted version (owner 12-17, C)
            var hero = RequireIssue299Hero(out var projection, out string bank);
            float clock = Time.captureDeltaTime; _runtime.enabled = false;
            Time.captureDeltaTime = 1f / 30; // TickOnce's accumulator plus this frame clock cannot catch up twice.
            var queue = (Queue<PendingSkillIntent>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
            try
            {
                ArrangeCryptKill(); ScriptMove(0, 0);
                foreach (int interval in new[] { 6, 9 })
                {
                    yield return Issue299Rest(hero);
                    ulong start = Game.CurrentTick, sequence = Game.ActionSequence, last = sequence;
                    var stages = new List<int>(); var hcapStages = new List<int>(); var clips = new HashSet<string>();
                    int taps = 0;
                    while (Game.CurrentTick - start < (ulong)(2 * interval + 16))
                    {
                        if (taps < 3 && Game.CurrentTick - start == (ulong)(taps * interval)) { queue.Enqueue(0); taps++; }
                        yield return Issue299Tick(hero, "combo");
                        if (Game.ActionKind != CombatActionKind.Strike) continue; // Idle is never a combo stage.
                        int hcapStage = (int)typeof(HcapHeroProjection).GetField("stage", Flags).GetValue(projection);
                        if (Game.ActionSequence != last)
                        {
                            last = Game.ActionSequence; stages.Add(Issue299ChainValue("_stage")); hcapStages.Add(hcapStage);
                            Assert.AreEqual(sequence + (ulong)stages.Count, last, "Each tap accepts one consecutive Core action");
                            Debug.Log("ISSUE299 interval=" + interval + " tick=" + Game.CurrentTick + " accepted=" + last +
                                " chainStage=" + stages[stages.Count - 1] + " hcapStage=" + hcapStage + " clip=" + projection.SampledClip);
                        }
                        if (projection.SampledClip != null)
                        {
                            Assert.AreEqual(bank + "__attack_0" + stages.Count, projection.SampledClip, "Clip belongs to this accepted strike");
                            clips.Add(projection.SampledClip);
                        }
                    }
                    Assert.AreEqual(3, taps); Assert.IsEmpty(queue, "All three requests passed through the runtime queue");
                    CollectionAssert.AreEqual(new[] { 0, 1, 2 }, stages, "Three accepted standing stages, interval=" + interval);
                    CollectionAssert.AreEqual(new[] { 0, 1, 2 }, hcapStages, "HCAP receives the same accepted stages");
                    CollectionAssert.AreEquivalent(new[] { bank + "__attack_01", bank + "__attack_02", bank + "__attack_03" }, clips);
                    Assert.AreEqual(sequence + 3, Game.ActionSequence, "No fourth action without a fourth tap");
                }
                Assert.Less(hero.LowestFootBelowGround, .12f, hero.Worst);
                Assert.Greater(hero.LowestHipsAboveGround, .35f, hero.WorstHips);
            }
            finally { ScriptMove(0, 0); _runtime.enabled = false; Time.captureDeltaTime = clock; }
        }

        [UnityTest, Timeout(600000), Category("PrivateArt")]
        public IEnumerator ForwardSteeringKeepsTheAcceptedStrikeAndItsBufferedFollowUp()
        {
            HcapHeroProjection.Enabled = true; // the dormant captures stay tested for the retargeted version (owner 12-17, C)
            var hero = RequireIssue299Hero(out var projection, out string bank);
            float clock = Time.captureDeltaTime; _runtime.enabled = false; Time.captureDeltaTime = 1f / 30;
            var queue = (Queue<PendingSkillIntent>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
            try
            {
                ArrangeCryptKill(); yield return Issue299Rest(hero);
                ulong accepted = Game.ActionSequence + 1; long windup = 0, recovery = 0; bool sampled = false;
                ScriptMove(0, 10000); queue.Enqueue(0);
                for (int tick = 0; tick < 12; tick++)
                {
                    long z = Game.PlayerZmm;
                    yield return Issue299Tick(hero, "forward strike");
                    Assert.AreEqual(accepted, Game.ActionSequence, "Steering must not cancel or replace the accepted strike");
                    if (Game.ActionKind == CombatActionKind.None) break;
                    Assert.AreEqual(CombatActionKind.Strike, Game.ActionKind);
                    if (Game.ActionPhase == CombatPhase.Windup) windup += Game.PlayerZmm - z;
                    if (Game.ActionPhase == CombatPhase.Recovery) recovery += Game.PlayerZmm - z;
                    sampled |= projection.SampledClip == bank + "__attack_01";
                }
                Assert.Greater(windup, 0, "Core position advances during the strike's Windup");
                Assert.Greater(recovery, 0, "Core position advances during the strike's Recovery");
                Assert.IsTrue(sampled, "The moving strike is actually sampled from attack_01");
                Assert.AreEqual(CombatActionKind.None, Game.ActionKind, "The strike finishes within the tick bound");
                Debug.Log("ISSUE299 forward accepted=" + accepted + " windupMm=" + windup + " recoveryMm=" + recovery);
                ScriptMove(0, 0); yield return Issue299Rest(hero);
                accepted = Game.ActionSequence + 1; queue.Enqueue(0);
                for (int tick = 0; tick < 12 && Game.ActionPhase != CombatPhase.Active; tick++)
                    yield return Issue299Tick(hero, "combo");
                Assert.AreEqual(accepted, Game.ActionSequence); Assert.AreEqual(CombatPhase.Active, Game.ActionPhase);
                queue.Enqueue(0); yield return Issue299Tick(hero, "combo");
                Assert.AreEqual(0, Issue299ChainValue("_buffer"), "A real same-slot tap is buffered from Active into Recovery");
                Assert.AreEqual(CombatPhase.Recovery, Game.ActionPhase); Assert.AreEqual(CombatActionKind.Strike, Game.ActionKind);
                long beforeMove = Game.PlayerZmm; ScriptMove(0, 10000);
                yield return Issue299Tick(hero, "forward strike");
                Assert.Greater(Game.PlayerZmm, beforeMove, "Core steers the already accepted strike in Recovery");
                Assert.AreEqual(accepted, Game.ActionSequence, "Movement preserves the current strike's acceptance");
                // Owner 2026-12-12 (#324): the stick only steers. On a phone the thumb stays on it while the other taps, so
                // steering keeps the tapped follow-up, which then plays as the chain's second stroke.
                Assert.AreEqual(0, Issue299ChainValue("_buffer"), "Steering keeps the tapped follow-up");
                for (int tick = 0; tick < 12 && Game.ActionSequence == accepted; tick++) yield return Issue299Tick(hero, "forward strike");
                Assert.AreEqual(accepted + 1, Game.ActionSequence, "The kept follow-up becomes the next strike");
                Assert.AreEqual(1, Issue299ChainValue("_stage"), "It is the chain's second stroke");
                ScriptMove(0, 0); yield return Issue299Rest(hero);
                Assert.AreEqual(accepted + 1, Game.ActionSequence, "One tap, one follow-up: no ghost strike");
                Assert.IsEmpty(queue); Assert.Less(hero.LowestFootBelowGround, .12f, hero.Worst);
                Assert.Greater(hero.LowestHipsAboveGround, .35f, hero.WorstHips);
            }
            finally { ScriptMove(0, 0); _runtime.enabled = false; Time.captureDeltaTime = clock; }
        }

        [UnityTest, Timeout(600000), Category("PrivateArt")]
        public IEnumerator TapsWithTheStickHeldChainTheWeaponsStrokesAndWalkingOffStartsOver()
        {
            HcapHeroProjection.Enabled = true; // the dormant captures stay tested for the retargeted version (owner 12-17, C)
            // Owner 2026-12-12 (#324): on a phone one thumb holds the stick while the other taps strike. The stick only steers:
            // the taps still run through the weapon's own strokes. Only walking off between two strokes starts the combo over.
            var hero = RequireIssue299Hero(out var projection, out string bank);
            float clock = Time.captureDeltaTime; _runtime.enabled = false; Time.captureDeltaTime = 1f / 30;
            var queue = (Queue<PendingSkillIntent>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
            var chain = typeof(ArenaRuntime).GetField("_meleeChain", Flags).GetValue(_runtime);
            try
            {
                ArrangeCryptKill(); yield return Issue299Rest(hero);
                ulong start = Game.CurrentTick, last = Game.ActionSequence;
                var stages = new List<int>(); var clips = new HashSet<string>(); int taps = 0;
                ScriptMove(0, 10000);
                while (Game.CurrentTick - start < 2 * 6 + 16)
                {
                    if (taps < 3 && Game.CurrentTick - start == (ulong)(taps * 6)) { queue.Enqueue(0); taps++; }
                    yield return Issue299Tick(hero, "steered combo");
                    if (Game.ActionKind != CombatActionKind.Strike) continue;
                    if (Game.ActionSequence != last) { last = Game.ActionSequence; stages.Add(Issue299ChainValue("_stage")); }
                    if (projection.SampledClip != null) clips.Add(projection.SampledClip);
                }
                ScriptMove(0, 0);
                CollectionAssert.AreEqual(new[] { 0, 1, 2 }, stages, "Three taps with the stick held play three strokes");
                CollectionAssert.AreEquivalent(new[] { bank + "__attack_01", bank + "__attack_02", bank + "__attack_03" }, clips,
                    "The weapon's own first three strokes are shown: " + string.Join(", ", clips));

                // One standing stroke, then the hero walks off inside the chain's hold window: the next tap starts over.
                yield return Issue299Rest(hero);
                ulong single = Game.ActionSequence + 1; queue.Enqueue(0);
                for (int tick = 0; tick < 20 && (Game.ActionSequence != single || Game.ActionKind != CombatActionKind.None); tick++)
                    yield return Issue299Tick(hero, "single strike");
                Assert.AreEqual(single, Game.ActionSequence); Assert.AreEqual(CombatActionKind.None, Game.ActionKind);
                Assert.AreEqual(0, Issue299ChainValue("_stage"), "The stroke still holds its chain");
                ulong expires = (ulong)chain.GetType().GetField("_expires", Flags).GetValue(chain);
                long x = Game.PlayerXmm, z = Game.PlayerZmm; ScriptMove(10000, 0);
                for (int tick = 0; tick < 3; tick++) yield return Issue299Tick(hero, "walk off");
                ScriptMove(0, 0);
                long walked = System.Math.Abs(Game.PlayerXmm - x) + System.Math.Abs(Game.PlayerZmm - z);
                Assert.Greater(walked, 1100, "The hero really walked off (more than the chain's 1 m)");
                Assert.LessOrEqual(Game.CurrentTick, expires, "Still inside the hold window, so only the walk can end the chain");
                Assert.AreEqual(-1, Issue299ChainValue("_stage"), "Walking off between strokes ends the combo");
                queue.Enqueue(0);
                for (int tick = 0; tick < 6 && Game.ActionSequence == single; tick++) yield return Issue299Tick(hero, "new combo");
                Assert.AreEqual(single + 1, Game.ActionSequence); Assert.AreEqual(0, Issue299ChainValue("_stage"), "The next tap starts over");
                Assert.Less(hero.LowestFootBelowGround, .12f, hero.Worst);
            }
            finally { ScriptMove(0, 0); _runtime.enabled = false; Time.captureDeltaTime = clock; }
        }
    }
}
