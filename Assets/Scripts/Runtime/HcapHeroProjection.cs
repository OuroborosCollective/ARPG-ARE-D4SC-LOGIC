using System;
using System.Collections.Generic;
using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    // Presentation only. Sample after humanoid IK so an imported clip can drive this exact rig.
    [DefaultExecutionOrder(1200)]
    public sealed class HcapHeroProjection : MonoBehaviour
    {
        [Serializable] public sealed class Marker { public string name; public float contact; }
        [Serializable] public sealed class Index { public Marker[] clips; }
        private const string Folder = "ARE/Hcap/";
        private static Dictionary<string,float> markers;
        private static bool checkedIndex;
        private readonly Dictionary<string,AnimationClip> loaded = new Dictionary<string,AnimationClip>();
        private Transform[] bones;
        private Transform hips, leftFoot, rightFoot;
        private Quaternion[] before;
        private Vector3[] positions;
        private AnimationClip motion;
        private float sampleTime, weight;
        private ulong sequence;
        private int stage = -1;
        // Owner 2026-12-12 (#326): every weapon has its own flow, blocking and dodging included. Blocks follow the grip of the
        // equipped weapon, dodges the load of the worn armor; a dodge without a direction is the load's backstep.
        private ulong dodgeSequence;
        private float guardSince = -1f, blockHitAt = -10f;
        private int blocksSeen = -1;
        internal const float BlockHitSeconds = .35f;
        /// <summary>
        /// Owner 2026-12-17 (option C): the captures come from another skeleton and were laid over the hero's own humanoid
        /// clips without retargeting; on tablet and phone he stood stiff and floated in strikes, guard and dodge. The
        /// projection stays off until a retargeted version passes the owner's look; the animator's own clips show these actions.
        /// </summary>
        public static bool Enabled;
        public string SampledClip { get; private set; }
        public int SampleCount { get; private set; }

        internal static HcapHeroProjection Bind(Animator rig)
        {
            if (!checkedIndex)
            {
                checkedIndex = true;
                var index = Resources.Load<TextAsset>(Folder+"index");
                if (index != null)
                {
                    markers = new Dictionary<string,float>();
                    foreach (var row in JsonUtility.FromJson<Index>(index.text).clips)
                        markers.Add(row.name,row.contact);
                }
            }
            if (markers == null || rig == null || rig.GetComponent<EntryWeaponGrip>() == null) return null;
            if (rig.TryGetComponent<HcapHeroProjection>(out var bound)) return bound;
            var added = rig.gameObject.AddComponent<HcapHeroProjection>();
            added.bones = rig.GetComponentsInChildren<Transform>(true);
            added.before = new Quaternion[added.bones.Length];
            added.positions = new Vector3[added.bones.Length];
            if (rig.isHuman)
            {
                added.hips = rig.GetBoneTransform(HumanBodyBones.Hips);
                added.leftFoot = rig.GetBoneTransform(HumanBodyBones.LeftFoot);
                added.rightFoot = rig.GetBoneTransform(HumanBodyBones.RightFoot);
                added.BindUpperBody(rig);
            }
            return added;
        }

        internal void Accept(ulong actionSequence,int acceptedStage)
        {
            sequence = actionSequence;
            stage = acceptedStage;
        }

        private Transform dodgeActor;
        private Quaternion dodgeFacing;

        internal void AcceptDodge(ulong actionSequence, string direction, Transform actor, Quaternion facing)
        {
            dodgeSequence = actionSequence;
            dodgeDirection = direction;
            dodgeActor = actor;
            dodgeFacing = facing;
        }

        /// <summary>The off-hand shield takes precedence for locomotion and guard.</summary>
        internal static string GuardGrip(WeaponDefinition weapon, bool shield)
        {
            if (shield) return "shield";
            if (weapon == null) return "one_handed"; // The starting hand shows the starter sword.
            switch (weapon.Family)
            {
                case WeaponFamily.Bow: return "bow";
                case WeaponFamily.Staff: return "catalyst";
                case WeaponFamily.Spear: return "polearm";
                case WeaponFamily.Sword: case WeaponFamily.Axe: case WeaponFamily.Mace:
                    return weapon.TwoHanded ? "two_handed" : "one_handed";
                case WeaponFamily.Dagger: return "one_handed";
                default: return "unarmed";
            }
        }

        /// <summary>The dodge bank of the worn armor, by the protection the Core computes (cloth 0 … full plate 4500 bp).</summary>
        internal static string ArmorLoad(int protectionBp) =>
            protectionBp < 1200 ? "armor_light" : protectionBp < 2400 ? "armor_medium" : protectionBp < 3600 ? "armor_heavy" : "armor_overloaded";

        // The player path uses rig-specific rotations. The historical raw
        // overlay stays opt-in for its comparison tests (#503).
        public string RetargetedClip { get; private set; }
        public float RetargetedAngle { get; private set; }
        private Transform[] upper;
        private readonly Quaternion[] pose = new Quaternion[HcapGripClip.Bones.Length], loadPose = new Quaternion[HcapGripClip.Bones.Length];
        private HcapGripClip loadRoll, gripMotion;
        private string gripKey;
        private string dodgeDirection, lastGrip, lastLoad;
        private string[] gripKeys, rollKeys;
        private float clock, strideStart;
        private int pace = -1;
        private ulong guardSequence;
        private ArenaSimulation owner;
        private int projectedFrame = -1;
        private Animator humanoid;
        private EntryWeaponGrip fittedGrip;
        private Transform[] rollJoints;
        private readonly Quaternion[] rollPose = new Quaternion[HcapGripClip.RollBones.Length];
        private readonly Quaternion[] loadLegs = new Quaternion[HcapGripClip.RollBones.Length];
        private float rollRadius;
        private bool dodging, shieldGuard;
        public string RetargetedLoad { get; private set; }
        public float RetargetedPhase { get; private set; }
        public float RetargetedWeight { get; private set; }
        private static readonly int GripWeight = Animator.StringToHash(EntryWeaponGrip.WeightParameter);

        private void BindUpperBody(Animator rig)
        {
            if (rig.transform.Find("root/pelvis") != hips) return;
            humanoid = rig;
            fittedGrip = rig.GetComponent<EntryWeaponGrip>();
            rollJoints = Array.ConvertAll(HcapGripClip.RollBones, b => rig.GetBoneTransform(b));
            foreach (var joint in rollJoints) if (!joint) { rollJoints = null; return; }
            // The folded thigh sets the pivot radius when both soles are airborne.
            rollRadius = Vector3.Distance(rollJoints[1].position, rollJoints[3].position);
            upper = Array.ConvertAll(HcapGripClip.Bones, b => rig.GetBoneTransform(b));
            foreach (var joint in upper) if (!joint) { upper = null; return; }
        }

        internal static string RelativeDodge(long x, long z, long fx, long fz)
        {
            if (x == 0 && z == 0) return "backstep";
            long along = x * fx + z * fz, right = x * fz - z * fx;
            if (Math.Abs(along) >= Math.Abs(right)) return along >= 0 ? "dodge_forward" : "dodge_back";
            return right > 0 ? "dodge_right" : "dodge_left";
        }

        private void SelectGrip(string grip)
        {
            if (lastGrip == grip) return;
            lastGrip = grip;
            guardSince = -1;
            pace = -1;
            gripKeys = new[] { grip + "__idle", grip + "__walk", grip + "__run",
                grip + "__block_start", grip + "__block_hold", grip + "__block_hit" };
        }

        private void ProjectTravel(ArenaSimulation world)
        {
            long x = world.PlayerXmm - world.PrevPlayerXmm, z = world.PlayerZmm - world.PrevPlayerZmm;
            long threshold = (ArenaSimulation.PlayerSpeedMmPerTick + CombatV2Rules.CombatSpeedMmPerTick)
                             * world.Progression.MoveSpeedBp / 20000;
            int next = x == 0 && z == 0 ? 0 : x*x + z*z > threshold*threshold ? 2 : 1;
            if (next != pace) { pace = next; strideStart = clock; }
            if (!SelectMotion(gripKeys[pace])) return;
            float age = clock - strideStart;
            sampleTime = Mathf.Repeat(age, gripMotion.Length);
            weight = .62f * Mathf.SmoothStep(0, 1, Mathf.Clamp01((age + .03f) * 7));
        }

        // EntryDodge finishes sitting on the floor. Use the actual load/direction
        // capture for the tuck and the recovery. Solve the height on this figure,
        // never copy the other skeleton's pelvis position or move the actor.
        private void ApplyDodge()
        {
            if (rollJoints == null || gripMotion.roll == null || gripMotion.roll.Length == 0) return;
            gripMotion.SampleRoll(sampleTime, rollPose);
            if (loadRoll != null && loadRoll.roll != null && loadRoll.roll.Length != 0)
            {
                loadRoll.SampleRoll(RetargetedPhase * loadRoll.Length, loadLegs);
                for (int i = 0; i < rollJoints.Length; i++)
                {
                    var take = rollPose[i];
                    var mixed = Quaternion.Slerp(take, loadLegs[i], .3f);
                    // Opposing somersaults must not reverse the directional pelvis.
                    // Fade the tilt near a half turn, where shortest-path blending flips.
                    float alignment = Mathf.Abs(Quaternion.Dot(take, loadLegs[i]));
                    float tilt = 12f * Mathf.SmoothStep(0f, 1f, alignment / .35f);
                    rollPose[i] = i == 0 ? Quaternion.RotateTowards(take, mixed, tilt) : mixed;
                }
            }
            // Keep the accepted facing on the skeleton only. The actor must still turn
            // into the dodge, including an immediate cancellation of strike recovery.
            if (dodgeActor && dodgeSequence == owner.ActionSequence)
            {
                var parent = hips.parent.rotation;
                var correction = dodgeFacing * Quaternion.Inverse(dodgeActor.rotation);
                rollPose[0] = Quaternion.Inverse(parent) * correction * parent * rollPose[0];
            }
            for (int i = 0; i < rollJoints.Length; i++)
                rollJoints[i].localRotation = Quaternion.Slerp(rollJoints[i].localRotation, rollPose[i], weight);

            // Support on boots, knees, shoulders or head as the contact changes.
            float contact = Mathf.Min(leftFoot.position.y, rightFoot.position.y) - .085f;
            contact = Mathf.Min(contact, Mathf.Min(rollJoints[3].position.y, rollJoints[4].position.y) - .08f);
            contact = Mathf.Min(contact, Mathf.Min(upper[4].position.y, upper[5].position.y) - .10f);
            contact = Mathf.Min(contact, rollJoints[7].position.y - .14f);
            float height = Mathf.Max(rollRadius, hips.position.y - contact);
            var position = hips.position;
            position.y = Mathf.Lerp(position.y, transform.position.y + height, weight);
            hips.position = position;
        }

        private void ApplyUpperBody()
        {
            if (upper == null || gripMotion == null || weight <= 0f) return;
            if (pace >= 0 && (fittedGrip.ActionPose || humanoid.GetCurrentAnimatorStateInfo(0).IsName("Hit"))) return;
            gripMotion.Sample(sampleTime, pose);
            // The bank has a forward roll for each load, but only one take per lateral direction.
            if (loadRoll != null) loadRoll.Sample(sampleTime * loadRoll.Length / gripMotion.Length, loadPose);
            bool rightGrip = pace >= 0 && humanoid.GetFloat(GripWeight) > .5f;
            for (int i = 0; i < upper.Length; i++)
            {
                // During armed travel the wrist is IK-locked to a socket beneath the chest.
                // Keep the solved right arm in that same chest frame.
                if (rightGrip && i >= 2 && (i & 1) != 0) continue;
                var native = upper[i].localRotation;
                var wanted = pose[i];
                if (loadRoll != null) wanted = Quaternion.Slerp(wanted, loadPose[i], .3f);
                // Keep the hero's own hand fit and limit the twist on the chest.
                float limit = dodging ? 180f : i < 2 ? 12f : i < 4 ? 18f : 48f;
                var mixed = Quaternion.Slerp(native, wanted, weight);
                upper[i].localRotation = Quaternion.RotateTowards(native, mixed, limit);
                RetargetedAngle = Mathf.Max(RetargetedAngle, Quaternion.Angle(native, upper[i].localRotation));
            }
            if (dodging) ApplyDodge();
            if (shieldGuard) fittedGrip.FaceGuardShield(weight);
            if (RetargetedAngle > .001f)
            {
                RetargetedClip = gripKey;
                if (dodging && (loadRoll != null || gripKey == rollKeys[0] || gripKey == rollKeys[1]))
                    RetargetedLoad = lastLoad;
            }
        }

        private readonly Dictionary<string,HcapGripClip> retargeted = new Dictionary<string,HcapGripClip>();

        private HcapGripClip Baked(string key)
        {
            if (!retargeted.TryGetValue(key, out var clip))
            {
                clip = Resources.Load<HcapGripClip>(Folder + "Adventurer/" + key);
                retargeted.Add(key, clip);
            }
            return clip;
        }

        private bool SelectMotion(string key)
        {
            if (Enabled) return (motion = Clip(key)) != null;
            gripKey = key;
            return (gripMotion = Baked(key)) != null;
        }

        private float MotionLength => Enabled ? motion.length : gripMotion.Length;

        private AnimationClip Clip(string key)
        {
            if (!loaded.TryGetValue(key, out var clip))
            {
                clip = Resources.Load<AnimationClip>(Folder + key);
                loaded.Add(key, clip);
            }
            return clip;
        }

        private void ProjectGuard(ArenaSimulation world)
        {
            if (guardSince < 0f || guardSequence != world.ActionSequence)
            {
                guardSince = clock;
                guardSequence = world.ActionSequence;
                blockHitAt = -10;
            }
            if (blocksSeen >= 0 && world.BlockedAttacks > blocksSeen) blockHitAt = clock;
            blocksSeen = world.BlockedAttacks;
            float held = clock - guardSince, sinceHit = clock - blockHitAt;
            float startLength = SelectMotion(gripKeys[3]) ? MotionLength : 0f;
            if (sinceHit < BlockHitSeconds && SelectMotion(gripKeys[5]))
                sampleTime = sinceHit / BlockHitSeconds * MotionLength;
            else if (held < startLength && blockHitAt < guardSince)
            {
                sampleTime = held;
            }
            else if (SelectMotion(gripKeys[4]))
                sampleTime = Mathf.Repeat(Mathf.Max(0, held - startLength), MotionLength);
            weight = Mathf.SmoothStep(0, 1, Mathf.Clamp01((held + .03f) * 6f));
        }

        internal void Project(ArenaSimulation world, float fraction, bool paused)
        {
            if (paused) return;
            projectedFrame = Time.frameCount;
            clock += Time.deltaTime;
            motion = null;
            gripMotion = loadRoll = null;
            dodging = shieldGuard = false;
            if (!ReferenceEquals(world, owner))
            {
                owner = world;
                guardSince = -1;
                pace = -1;
                blocksSeen = world.BlockedAttacks;
            }
            if (!world.CombatV2 || world.GameOver) { guardSince = -1; pace = -1; return; }
            var action = world.ActionKind;
            var weapon = world.Progression.Equipment.Weapon?.Definition;
            SelectGrip(GuardGrip(weapon, world.Progression.Equipment.Shield != null));
            if (action == CombatActionKind.Guard && world.GuardHeld && world.ActionPhase != CombatPhase.Recovery)
            {
                pace = -1;
                shieldGuard = lastGrip == "shield";
                ProjectGuard(world);
                return;
            }
            blocksSeen = world.BlockedAttacks;
            guardSince = -1f;
            if (!Enabled && action == CombatActionKind.None) { ProjectTravel(world); return; }
            pace = -1;
            if (!Enabled && action != CombatActionKind.Dodge) return;
            var timing = world.CurrentActionTiming;
            if (timing.Total <= 0) return;
            float tick = Mathf.Clamp(world.ActionTick + fraction,0,timing.Total);
            string key;
            bool attack = action == CombatActionKind.Strike || action == CombatActionKind.HeavyStrike;
            if (attack)
            {
                string family = "straight_sword";
                if (weapon != null)
                {
                    switch (weapon.Family)
                    {
                        case WeaponFamily.Sword: family = weapon.TwoHanded ? "greatsword" : "straight_sword"; break;
                        case WeaponFamily.Dagger: family = "dagger"; break;
                        case WeaponFamily.Axe: family = weapon.TwoHanded ? "greataxe" : "axe"; break;
                        case WeaponFamily.Mace: family = weapon.TwoHanded ? "great_hammer" : "hammer"; break;
                        case WeaponFamily.Spear: family = "spear"; break;
                        case WeaponFamily.Bow: family = "bow"; break;
                        case WeaponFamily.Staff: family = "staff"; break;
                        default: return;
                    }
                }
                // The equipped shield has a fitted off-hand IK path and its own accepted chain.
                if (world.Progression.Equipment.Shield != null) return;
                int stroke = sequence == world.ActionSequence && stage >= 0 ? stage : (action == CombatActionKind.HeavyStrike ? 3 : 0);
                key = family + AttackSuffixes[Mathf.Clamp(stroke,0,3)];
            }
            else if (action == CombatActionKind.Dodge)
            {
                dodging = true;
                string load = ArmorLoad(world.Progression.Armor.ProtectionBp);
                if (load != lastLoad)
                {
                    lastLoad = load;
                    rollKeys = new[] { load + "__dodge_forward", load + "__backstep" };
                }
                string direction = dodgeSequence == world.ActionSequence ? dodgeDirection : "dodge_forward";
                if (direction == "backstep") key = rollKeys[1];
                else if (direction == "dodge_forward" || direction == null) key = rollKeys[0];
                else
                {
                    key = direction;
                    if (!Enabled) loadRoll = Baked(rollKeys[0]);
                    if (!SelectMotion(key)) { key = rollKeys[0]; loadRoll = null; }
                }
                if (Enabled && Clip(key) == null) key = "dodge_forward";
            }
            else return;
            float contact = 0f;
            if (attack && !markers.TryGetValue(key,out contact)) return;
            if (!SelectMotion(key)) return;
            float impact = timing.Startup+1f;
            float phase = attack ? (tick <= impact ? contact * Mathf.InverseLerp(0,impact,tick) :
                Mathf.Lerp(contact,1,Mathf.InverseLerp(impact,timing.Total,tick))) : tick / timing.Total;
            sampleTime = phase * MotionLength;
            // Return the weapon to the established finish and held chain pose in late recovery.
            weight = Mathf.SmoothStep(0,1,Mathf.Clamp01(tick*2)) *
                     Mathf.SmoothStep(0,1,Mathf.Clamp01((timing.Total-tick)/(attack ? Mathf.Max(1,timing.Recovery*.7f) : 1f)));
        }
        private static readonly string[] AttackSuffixes = {"__attack_01","__attack_02","__attack_03","__attack_04"};

        private void LateUpdate()
        {
            if (projectedFrame != Time.frameCount) return;
            RetargetedClip = null;
            RetargetedAngle = 0f;
            RetargetedLoad = null;
            RetargetedPhase = gripMotion != null ? sampleTime / gripMotion.Length : 0f;
            RetargetedWeight = gripMotion != null ? weight : 0f;
            if (!Enabled)
            {
                SampledClip = null;
                ApplyUpperBody();
                return;
            }
            if (motion == null || weight <= 0f || bones == null) { SampledClip = null; return; }
            for (int i=0;i<bones.Length;i++)
            {
                var bone=bones[i];
                if (bone == null) continue;
                before[i]=bone.localRotation; positions[i]=bone.localPosition;
            }
            motion.SampleAnimation(gameObject,sampleTime);
            // The captures come from another rig: only their bone rotations are this hero's. Their pelvis height is the
            // capture actor's and put the hero into the floor (Play 1.0.3 stream, issue #298), so every bone keeps the
            // position the animator gave it.
            for (int i=0;i<bones.Length;i++)
            {
                var bone=bones[i]; if (bone == null) continue;
                if (weight < 1f) bone.localRotation=Quaternion.Slerp(before[i],bone.localRotation,weight);
                bone.localPosition=positions[i];
            }
            // The capture's rotations on this hero's leg lengths can put a foot through the floor (the roll curls the legs
            // deeper than the animator's hips allow): lift the body until the lower foot stands on the figure's sole plane.
            if (hips != null && leftFoot != null && rightFoot != null)
            {
                float below = transform.position.y - Mathf.Min(leftFoot.position.y, rightFoot.position.y);
                if (below > 0f) hips.position += Vector3.up * below;
            }
            SampledClip=motion.name; SampleCount++;
        }
    }
}
