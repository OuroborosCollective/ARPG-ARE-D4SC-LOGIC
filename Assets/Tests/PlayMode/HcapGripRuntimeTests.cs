using System.Collections;
using System.Collections.Generic;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        private void RequireAdventurerGrip(string key, out Animator rig)
        {
            // A partial bank must fail even when the legacy raw clips are absent.
            const string path = "ARE/Hcap/Adventurer";
            if (Resources.LoadAll<HcapGripClip>(path).Length == 0 &&
                !Resources.Load<AnimationClip>("ARE/Hcap/" + key) &&
                string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("HCAP_REQUIRE_BANK")))
                RequirePrivateArt("EntryHero");
            Assert.NotNull(Resources.Load<HcapGripClip>(path + "/" + key), key);
            foreach (var m in Game.Monsters) { m.Xmm = 25000; m.Zmm = 25000; m.AttackCooldownTicks = 99999; }
            rig = Find("Wanderer").GetComponentInChildren<Animator>();
            Assert.NotNull(rig);
        }

        private static Quaternion RollJoint(HcapGripClip motion, float phase, int joint)
        {
            int width = HcapGripClip.RollBones.Length;
            int last = motion.roll.Length / width - 1;
            float t = Mathf.Clamp01(phase) * last;
            int index = Mathf.FloorToInt(t);
            return Quaternion.Slerp(motion.roll[index * width + joint],
                motion.roll[Mathf.Min(last, index + 1) * width + joint], t - index);
        }

        private static string GripFrame(HcapHeroProjection projection)
        {
            // The unretargeted overlay from #503 must stay off on the player path.
            Assert.IsFalse(HcapHeroProjection.Enabled);
            Assert.IsNull(projection.SampledClip);
            return projection.RetargetedClip;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator GripBankFollowsRealEquipmentMovementAndBlockedHits()
        {
            RequireAdventurerGrip("one_handed__block_start", out var rig);
            var view = new RenderTexture(320, 180, 16);
            var camera = Camera.main;
            var old = camera.targetTexture;
            float clock = Time.captureDeltaTime;
            try
            {
                camera.targetTexture = view;
                Time.captureDeltaTime = .1f;
                for (int i = 0; i < 6; i++) yield return null;
                var projection = rig.GetComponent<HcapHeroProjection>();
                Assert.NotNull(projection);
                Assert.IsFalse(rig.applyRootMotion);
                var blow = typeof(ArenaSimulation).GetMethod("ReceiveBlowFrom", Flags);
                var profiles = new[] {
                    (WeaponFamily.Sword, false, "one_handed"), (WeaponFamily.Sword, true, "two_handed"),
                    (WeaponFamily.Dagger, false, "one_handed"), (WeaponFamily.Axe, false, "one_handed"),
                    (WeaponFamily.Axe, true, "two_handed"), (WeaponFamily.Mace, false, "one_handed"),
                    (WeaponFamily.Mace, true, "two_handed"), (WeaponFamily.Bow, true, "bow"),
                    (WeaponFamily.Staff, true, "catalyst"), (WeaponFamily.Spear, true, "polearm"),
                    (WeaponFamily.Sword, false, "one_handed"), (WeaponFamily.Shield, false, "shield")
                };
                int sign = 1;
                foreach (var (family, heavy, grip) in profiles)
                {
                    var item = OwnImportedChainWeapon(Game.Progression, family, heavy);
                    Assert.IsTrue(Game.TryEquipWeapon(item.KillOrdinal), family.ToString());
                    for (int i = 0; i < 4; i++) yield return null;
                    Assert.AreEqual(grip + "__idle", GripFrame(projection), family + " idle");
                    ScriptMove(0, sign * 10000);
                    for (int i = 0; i < 3; i++) yield return null;
                    Assert.AreEqual(grip + "__run", GripFrame(projection), family + " running");
                    var monster = Game.Monsters[0];
                    monster.Xmm = Game.PlayerXmm + 3300; monster.Zmm = Game.PlayerZmm;
                    for (int i = 0; i < 2; i++) yield return null;
                    Assert.IsTrue(Game.InCombat);
                    Assert.AreEqual(grip + "__walk", GripFrame(projection), family + " combat pace");
                    monster.Xmm = monster.Zmm = 25000;
                    ScriptMove(0, 0); sign = -sign;
                    _runtime.ScriptGuard(true);
                    // Update consumes ScriptGuard, then LateUpdate applies the first pose.
                    // Yield once so the previous movement frame is not counted as a block.
                    yield return null;
                    var phases = new List<string>();
                    for (int i = 0; i < 15; i++)
                    {
                        yield return null;
                        string shown = GripFrame(projection);
                        if (shown != null && (phases.Count == 0 || phases[phases.Count-1] != shown)) phases.Add(shown);
                    }
                    CollectionAssert.AreEqual(new[] { grip + "__block_start", grip + "__block_hold" }, phases, family.ToString());
                    Assert.IsTrue(Game.GuardRaised);
                    int blocks = Game.BlockedAttacks;
                    blow.Invoke(Game, new object[] { 60, Game.PlayerXmm + Game.FacingXbp / 5, Game.PlayerZmm + Game.FacingZbp / 5 });
                    Assert.AreEqual(blocks + 1, Game.BlockedAttacks);
                    yield return null; yield return null;
                    Assert.AreEqual(grip + "__block_hit", GripFrame(projection));
                    for (int i = 0; i < 5; i++) yield return null;
                    Assert.AreEqual(grip + "__block_hold", GripFrame(projection));
                    _runtime.ScriptGuard(false);
                    for (int i = 0; i < 35 && (Game.ActionKind != CombatActionKind.None || Game.Stamina < Game.MaxStamina); i++)
                        yield return null;
                }
            }
            finally
            {
                _runtime.ScriptGuard(false); ScriptMove(0, 0);
                Time.captureDeltaTime = clock; camera.targetTexture = old;
                view.Release(); Object.Destroy(view);
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator GripDodgeUsesAcceptedRelativeDirectionAtEveryLoad()
        {
            RequireAdventurerGrip("armor_light__backstep", out var rig);
            var camera = Camera.main;
            var old = camera.targetTexture;
            var view = new RenderTexture(320, 180, 16);
            float clock = Time.captureDeltaTime;
            try
            {
                camera.targetTexture = view;
                Time.captureDeltaTime = .05f;
                for (int i = 0; i < 6; i++) yield return null;
                var projection = rig.GetComponent<HcapHeroProjection>();
                Assert.NotNull(projection);
                Assert.IsFalse(rig.applyRootMotion);
                foreach (var (load, material) in new[] { ("armor_light", -1), ("armor_medium", (int)ArmorMaterial.Leather),
                    ("armor_heavy", (int)ArmorMaterial.Chain), ("armor_overloaded", (int)ArmorMaterial.Plate) })
                {
                    for (int i = 0; material >= 0 && i < ArmorCatalog.Count; i++)
                    {
                        var piece = ArmorCatalog.Get(i);
                        if ((int)piece.Material != material) continue;
                        Game.Progression.Armor.Grant(piece); Assert.IsTrue(Game.Progression.Armor.Wear(piece));
                    }
                    foreach (var (side, forward, expected) in new[] {
                        (1, 0, "dodge_right"), (-1, 0, "dodge_left"), (0, -1, "dodge_back"),
                        (0, 1, load + "__dodge_forward"), (0, 0, load + "__backstep") })
                    {
                        var bones = HeroSkeleton();
                        long x = Game.FacingXbp, z = Game.FacingZbp;
                        ScriptMove(forward*x + side*z, forward*z - side*x);
                        ulong before = Game.ActionSequence;
                        typeof(ArenaRuntime).GetField("_pendingDodge", Flags).SetValue(_runtime, true);
                        var shown = new HashSet<string>();
                        bool relative = expected.StartsWith("dodge_");
                        var take = Resources.Load<HcapGripClip>("ARE/Hcap/Adventurer/" + expected);
                        var roll = Resources.Load<HcapGripClip>("ARE/Hcap/Adventurer/" + load + "__dodge_forward");
                        var facing = Quaternion.LookRotation(new Vector3(x, 0, z));
                        int poses = 0;
                        float facingError = 0, kneeError = 0;
                        for (int i = 0; i < 22; i++)
                        {
                            yield return null;
                            if (Game.ActionKind != CombatActionKind.Dodge) continue;
                            ScriptMove(0, 0);
                            bones.Ground(expected);
                            string key = GripFrame(projection);
                            if (key != null && !key.EndsWith("__idle"))
                            {
                                Assert.AreEqual(load, projection.RetargetedLoad);
                                shown.Add(key);
                                if (relative && projection.RetargetedWeight > .9999f)
                                {
                                    // AnimateActor turns the actor towards displacement. Check the actual
                                    // skeleton in the frame that was accepted before that turn.
                                    float phase = projection.RetargetedPhase;
                                    Quaternion parent = Quaternion.Inverse(bones.Root.rotation) * bones.Hips.parent.rotation;
                                    var target = facing * parent * RollJoint(take, phase, 0);
                                    facingError = Mathf.Max(facingError, Quaternion.Angle(target, bones.Hips.rotation));
                                    var knee = rig.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                                    var expectedKnee = Quaternion.Slerp(RollJoint(take, phase, 3), RollJoint(roll, phase, 3), .3f);
                                    kneeError = Mathf.Max(kneeError, Quaternion.Angle(expectedKnee, knee.localRotation));
                                    poses++;
                                }
                            }
                        }
                        Assert.Greater(Game.ActionSequence, before);
                        CollectionAssert.AreEquivalent(new[] { expected }, shown, load + " " + expected);
                        Debug.Log($"Grip roll {load} {expected} hips {bones.LowestHipsAboveGround:F3} sink {bones.LowestFootBelowGround:F3}");
                        if (relative)
                        {
                            Debug.Log($"Grip pose {load} {expected} samples {poses} facing error {facingError:F2} knee error {kneeError:F2}");
                            Assert.Greater(poses, 0);
                            Assert.Less(facingError, 12.2f, "Only the bounded load tilt can offset the accepted direction");
                            Assert.Less(kneeError, .2f, "The loaded knee must follow the actual blended rotations");
                        }
                        Assert.Greater(bones.LowestHipsAboveGround, .35f, bones.WorstHips);
                        Assert.Less(bones.LowestHipsAboveGround, .88f, "The dodge must lower the body");
                        Assert.Less(bones.LowestFootBelowGround, .12f);
                        for (int i = 0; i < 55 && Game.Stamina < Game.MaxStamina; i++) yield return null;
                    }
                }
            }
            finally
            {
                ScriptMove(0, 0); Time.captureDeltaTime = clock; camera.targetTexture = old;
                view.Release(); Object.Destroy(view);
            }
        }

        [UnityTest, Timeout(360000)]
        public IEnumerator AdventurerKeepsAVisibleReadyStanceAfterTheComboAndReturnsToRest()
        {
            RequireAdventurerGrip("one_handed__block_start", out var rig);
            var view = new RenderTexture(384, 216, 16);
            var camera = Camera.main;
            var old = camera.targetTexture;
            float clock = Time.captureDeltaTime;
            try
            {
                camera.targetTexture = view;
                Time.captureDeltaTime = .05f;
                var sword = OwnImportedChainWeapon(Game.Progression, WeaponFamily.Sword, false);
                Assert.IsTrue(Game.TryEquipWeapon(sword.KillOrdinal));
                var bones = HeroSkeleton();
                var chest = rig.GetBoneTransform(HumanBodyBones.Chest);
                Assert.NotNull(chest);
                Assert.IsFalse(rig.applyRootMotion);
                Assert.IsTrue(Game.CombatV2);
                var monster = Game.Monsters[0];
                var inputs = (Queue<int>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
                long hx = Game.PlayerXmm, hz = Game.PlayerZmm;
                var root = bones.Root.position;

                // Pin only the real enemy's location/cooldown; it remains a living Core enemy with original health.
                void Threat(bool near)
                {
                    monster.Xmm = near ? hx + 3600 : 25000; monster.Zmm = near ? hz : 25000;
                    monster.AttackCooldownTicks = 99999;
                }
                (float hips, float stance, Vector3 hand, Quaternion chest) ReadPose() =>
                    (bones.Hips.position.y - bones.Root.position.y,
                    Vector3.Dot(bones.LeftFoot.position-bones.RightFoot.position, rig.transform.forward),
                    rig.transform.InverseTransformDirection(bones.RightHand.position-bones.Hips.position),
                    Quaternion.Inverse(rig.transform.rotation)*chest.rotation);
                string Mode(bool shield) => shield ? "shield" : "sword";

                foreach (bool shield in new[] { false, true })
                {
                    if (shield)
                    {
                        var protection = OwnImportedChainWeapon(Game.Progression, WeaponFamily.Shield, false);
                        Assert.IsTrue(Game.TryEquipWeapon(protection.KillOrdinal));
                        Assert.IsNotNull(Game.Progression.Equipment.Shield);
                    }
                    for (int i = 0; i < 36; i++) { Threat(false); yield return null; }
                    Assert.IsFalse(Game.InCombat);
                    Assert.AreEqual(CombatActionKind.None, Game.ActionKind);
                    var rest = ReadPose();
                    ulong before = Game.ActionSequence;
                    int stamina = Game.Stamina;
                    yield return Capture("combat-ready-" + Mode(shield) + "-rest.jpg");
                    for (int i = 0; i < 28; i++) { Threat(true); yield return null; }
                    Assert.IsTrue(Game.InCombat);
                    Assert.AreEqual(CombatActionKind.None, Game.ActionKind);
                    Assert.IsFalse(Game.GuardRaised, "Readiness is not a guard or a gameplay action.");
                    Assert.AreEqual(before, Game.ActionSequence);
                    Assert.AreEqual(stamina, Game.Stamina);
                    AssertReady(rest, "before " + Mode(shield));
                    yield return Capture("combat-ready-" + Mode(shield) + "-ready.jpg");
                    for (int stroke = 0; stroke < 2; stroke++)
                    {
                        inputs.Enqueue(0);
                        ulong accepted = before + (ulong)stroke + 1;
                        bool recovery = false, firstAttackFrame = false;
                        float stanceBeforeStrike = ReadPose().stance;
                        for (int frame = 0; frame < 88; frame++)
                        {
                            Threat(true); yield return null;
                            if (stroke == 0 && !firstAttackFrame && Game.ActionSequence == accepted &&
                                Game.ActionKind == CombatActionKind.Strike)
                            {
                                firstAttackFrame = true;
                                // Sample the real projection at this accepted tick's boundary, independent of
                                // coroutine/Animator callback ordering in the rendered bone sample.
                                var grip = rig.GetComponent<EntryWeaponGrip>();
                                Assert.NotNull(grip);
                                typeof(EntryWeaponGrip).GetMethod("ProjectChain", Flags)
                                    .Invoke(grip, new object[] { Game, 0f, false, false });
                                object chain = typeof(EntryWeaponGrip).GetField("_chain", Flags).GetValue(grip);
                                Assert.That((float)chain.GetType().GetField("_readyBlend", Flags).GetValue(chain),
                                    Is.GreaterThan(.01f), "The current strike inherits its own ready-stance offset.");
                                Threat(true);
                                yield return null;
                                Assert.AreEqual(accepted, Game.ActionSequence);
                                Assert.AreEqual(CombatActionKind.Strike, Game.ActionKind);
                                Assert.Greater(ReadPose().stance - rest.stance,
                                    (stanceBeforeStrike - rest.stance) * .35f,
                                    "The first evaluated windup pose retains a visible part of the foot stagger.");
                            }
                            if (Game.ActionSequence == accepted && Game.ActionKind == CombatActionKind.Strike &&
                                Game.ActionPhase == CombatPhase.Recovery && Game.ActionTick == Game.CurrentActionTiming.Total - 1)
                            { recovery = true; break; }
                        }
                        if (stroke == 0) Assert.IsTrue(firstAttackFrame);
                        Assert.IsTrue(recovery, "Both real swings retain the normal accepted follow-up window.");
                    }
                    for (int i = 0; i < 38; i++) { Threat(true); yield return null; }
                    Assert.AreEqual(before + 2, Game.ActionSequence, "Only the two real inputs may start attacks.");
                    Assert.AreEqual(CombatActionKind.None, Game.ActionKind);
                    Assert.IsTrue(Game.InCombat);
                    AssertReady(rest, "beyond combo hold " + Mode(shield));
                    yield return Capture("combat-ready-" + Mode(shield) + "-after-combo.jpg");
                    for (int i = 0; i < 34; i++) { Threat(false); yield return null; }
                    Assert.IsFalse(Game.InCombat);
                    var quiet = ReadPose();
                    Assert.That(quiet.hips, Is.EqualTo(rest.hips).Within(.045f), "Hips return to neutral.");
                    Assert.That(quiet.stance, Is.EqualTo(rest.stance).Within(.075f), "Foot spacing returns to neutral.");
                    Assert.AreEqual(hx, Game.PlayerXmm);
                    Assert.AreEqual(hz, Game.PlayerZmm);
                    Assert.Less(Vector3.Distance(bones.Root.position, root), .01f);
                }

                void AssertReady((float hips, float stance, Vector3 hand, Quaternion chest) rest, string phase)
                {
                    var ready = ReadPose();
                    bones.Ground(phase);
                    Assert.That(rest.hips - ready.hips, Is.InRange(.025f,.14f), phase + " has bent knees, not idle hips");
                    Assert.Greater(ready.stance - rest.stance, .085f, phase + " staggers both feet");
                    Assert.Greater(Vector3.Distance(rest.hand, ready.hand), .075f, phase + " carries a visible attack-ready grip");
                    Assert.Greater(Quaternion.Angle(rest.chest, ready.chest), 5f, phase + " uses torso orientation");
                    Assert.Less(bones.LowestFootBelowGround, .10f, phase + " keeps feet out of the floor");
                }
            }
            finally
            {
                Time.captureDeltaTime = clock; camera.targetTexture = old;
                view.Release(); Object.Destroy(view);
            }
        }

        [UnityTest, Timeout(360000)]
        public IEnumerator GripChangesTheAdventurerPoseWithoutMovingHisRoot()
        {
            RequireAdventurerGrip("one_handed__block_start", out var rig);
            var camera = Camera.main;
            var old = camera.targetTexture;
            var view = new RenderTexture(384, 216, 16);
            float clock = Time.captureDeltaTime;
            try
            {
                camera.targetTexture = view;
                Time.captureDeltaTime = .05f;
                for (int i = 0; i < 10; i++) yield return null;
                var projection = rig.GetComponent<HcapHeroProjection>();
                Assert.NotNull(projection);
                var bones = HeroSkeleton();
                var start = bones.Root.position;
                foreach (var (family, heavy, grip) in new[] {
                    (WeaponFamily.Sword, true, "two_handed"),
                    (WeaponFamily.Sword, false, "one_handed"),
                    (WeaponFamily.Shield, false, "shield") })
                {
                    var item = OwnImportedChainWeapon(Game.Progression, family, heavy);
                    Assert.IsTrue(Game.TryEquipWeapon(item.KillOrdinal));
                    for (int i = 0; i < 10; i++) yield return null;
                    yield return Capture("grip-" + grip + "-idle.jpg", true);
                    _runtime.ScriptGuard(true);
                    float maxTurn = 0;
                    for (int i = 0; i < 18; i++)
                    {
                        yield return null;
                        bones.Ground(grip);
                        maxTurn = Mathf.Max(maxTurn, projection.RetargetedAngle);
                    }
                    Assert.Greater(maxTurn, 1f, grip + " changes actual target joint orientations");
                    Assert.AreEqual(grip + "__block_hold", GripFrame(projection));
                    if (grip == "shield")
                    {
                        var shield = Find("Equipped_" + Game.Progression.Equipment.Shield.Definition.Id);
                        Assert.NotNull(shield);
                        Assert.Greater(Vector3.Dot(shield.transform.up, Vector3.up), .85f, "The raised shield protects the torso");
                    }
                    yield return Capture("grip-" + grip + "-guard.jpg", true);
                    yield return Capture("grip-" + grip + "-game.jpg");
                    _runtime.ScriptGuard(false);
                    for (int i = 0; i < 30 && (Game.ActionKind != CombatActionKind.None || Game.Stamina < Game.MaxStamina); i++)
                        yield return null;
                    Assert.Less(Vector3.Distance(bones.Root.position, start), .01f);
                }
                Assert.Greater(bones.LowestHipsAboveGround, .35f);
                Assert.Less(bones.LowestFootBelowGround, .12f);
                ScriptMove(Game.FacingZbp, -Game.FacingXbp);
                typeof(ArenaRuntime).GetField("_pendingDodge", Flags).SetValue(_runtime, true);
                for (int i = 0; i < 7; i++) { yield return null; if (Game.ActionKind == CombatActionKind.Dodge) ScriptMove(0, 0); }
                Assert.AreEqual("dodge_right", GripFrame(projection));
                yield return Capture("grip-right.jpg", true);
                yield return Capture("grip-right-game.jpg");
            }
            finally
            {
                _runtime.ScriptGuard(false); ScriptMove(0, 0);
                Time.captureDeltaTime = clock; camera.targetTexture = old;
                view.Release(); Object.Destroy(view);
            }
        }
    }
}
