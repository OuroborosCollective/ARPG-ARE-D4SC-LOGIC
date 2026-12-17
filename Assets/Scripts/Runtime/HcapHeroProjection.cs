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
        private bool dodgeBackstep;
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
            }
            return added;
        }

        internal void Accept(ulong actionSequence,int acceptedStage)
        {
            sequence = actionSequence;
            stage = acceptedStage;
        }

        internal void AcceptDodge(ulong actionSequence, bool backstep)
        {
            dodgeSequence = actionSequence;
            dodgeBackstep = backstep;
        }

        /// <summary>The block bank of the equipped grip; null with a shield, which keeps its fitted off-hand guard.</summary>
        internal static string GuardGrip(WeaponDefinition weapon, bool shield)
        {
            if (shield) return null;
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

        private AnimationClip Clip(string key)
        {
            if (!loaded.TryGetValue(key, out var clip))
            {
                clip = Resources.Load<AnimationClip>(Folder + key);
                loaded.Add(key, clip);
            }
            return clip;
        }

        private void ProjectGuard(ArenaSimulation world, WeaponDefinition weapon)
        {
            string grip = GuardGrip(weapon, world.Progression.Equipment.Shield != null);
            if (grip == null) return;
            float now = Time.time;
            if (guardSince < 0f) { guardSince = now; blocksSeen = world.BlockedAttacks; }
            if (world.BlockedAttacks > blocksSeen) { blocksSeen = world.BlockedAttacks; blockHitAt = now; }
            float held = now - guardSince, sinceHit = now - blockHitAt;
            var start = Clip(grip + "__block_start");
            if (sinceHit < BlockHitSeconds && (motion = Clip(grip + "__block_hit")) != null)
                sampleTime = sinceHit / BlockHitSeconds * motion.length;
            else if (start != null && held < start.length) { motion = start; sampleTime = held; }
            else if ((motion = Clip(grip + "__block_hold")) != null)
                sampleTime = Mathf.Repeat(held - (start != null ? start.length : 0f), Mathf.Max(.01f, motion.length));
            weight = Mathf.SmoothStep(0, 1, Mathf.Clamp01(held * 6f));
        }

        internal void Project(ArenaSimulation world, float fraction, bool paused)
        {
            if (paused) return;
            motion = null;
            if (!Enabled) { guardSince = -1f; return; }
            if (!world.CombatV2 || world.GameOver) { guardSince = -1f; return; }
            var action = world.ActionKind;
            var weapon = world.Progression.Equipment.Weapon?.Definition;
            if (world.GuardHeld && (action == CombatActionKind.None || action == CombatActionKind.Guard))
            {
                ProjectGuard(world, weapon);
                return;
            }
            guardSince = -1f;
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
                string load = ArmorLoad(world.Progression.Armor.ProtectionBp);
                bool back = dodgeSequence == world.ActionSequence && dodgeBackstep;
                key = load + (back ? "__backstep" : "__dodge_forward");
                if (Clip(key) == null) key = "dodge_forward";
            }
            else return;
            float contact = 0f;
            if (attack && !markers.TryGetValue(key,out contact)) return;
            motion = Clip(key);
            if (motion == null) return;
            float impact = timing.Startup+1f;
            float phase = attack ? (tick <= impact ? contact * Mathf.InverseLerp(0,impact,tick) :
                Mathf.Lerp(contact,1,Mathf.InverseLerp(impact,timing.Total,tick))) : tick / timing.Total;
            sampleTime = phase * motion.length;
            // Return the weapon to the established finish and held chain pose in late recovery.
            weight = Mathf.SmoothStep(0,1,Mathf.Clamp01(tick*2)) *
                     Mathf.SmoothStep(0,1,Mathf.Clamp01((timing.Total-tick)/(attack ? Mathf.Max(1,timing.Recovery*.7f) : 1f)));
        }
        private static readonly string[] AttackSuffixes = {"__attack_01","__attack_02","__attack_03","__attack_04"};

        private void LateUpdate()
        {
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
