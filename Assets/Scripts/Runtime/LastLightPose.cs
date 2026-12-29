using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        private bool BindCampFigure(Transform host, NpcAgent npc)
        {
            string key = npc.Id == 0 ? "LightsIlyan" : npc.Id == 1 ? "LightsMara" : npc.Id == 2 ? "LightsDorn" : null;
            bool bound = (key != null && PassiveArtVisuals.TryBindGrounded(host, key, 0f))
                || PassiveArtVisuals.TryBindGrounded(host, "EntryNpc" + npc.Id, 0f);
            if (key != null) host.gameObject.AddComponent<LastLightPose>().Bind(this, npc);
            return bound;
        }

        private static void BindHunterModel(Transform host)
        {
            if (!PassiveArtVisuals.TryBindGrounded(host, "LightsHunter", 0))
                PassiveArtVisuals.TryBindGrounded(host, "RoadHunter", 0);
        }

        private void BindHuntsman(Transform host)
        {
            BindHunterModel(host);
            host.gameObject.AddComponent<LastLightPose>().Bind(this, null);
            RegisterFace(host);
        }

        internal bool IsSpeakingToPlayer(Transform figure) => SpeakingFigure() == figure;
    }

    /// <summary>Layer small gestures over the sampled animation. Never move a host, foot or weapon socket.</summary>
    [DisallowMultipleComponent]
    public sealed class LastLightPose : MonoBehaviour
    {
        private ArenaRuntime _owner;
        private NpcAgent _npc;
        private Animator _rig;
        private Transform _spine, _head;
        private Arm _left, _right;

        private sealed class Arm
        {
            readonly Transform upper, forearm, hand;
            Quaternion armBase, elbowBase;
            bool applied;
            public Arm(Animator rig, bool left)
            {
                upper = rig.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                forearm = rig.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                hand = rig.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            }
            public void Restore()
            {
                if (!applied) return;
                if (upper) upper.localRotation = armBase;
                if (forearm) forearm.localRotation = elbowBase;
                applied = false;
            }
            public void AtRest(Transform host, float side, float pitch, float gesture)
            {
                if (!upper || !forearm || !hand) return;
                armBase = upper.localRotation;
                elbowBase = forearm.localRotation;
                applied = true;
                var rest = Vector3.down + .16f * side * host.right + .05f * host.forward;
                var reach = Quaternion.AngleAxis(-pitch - gesture, host.right) * Vector3.down - .18f * side * host.right;
                upper.rotation = Quaternion.Slerp(Quaternion.identity,
                    Quaternion.FromToRotation(forearm.position - upper.position, rest), .88f) * upper.rotation;
                forearm.rotation = Quaternion.Slerp(Quaternion.identity,
                    Quaternion.FromToRotation(hand.position - forearm.position, reach), .89f) * forearm.rotation;
            }
        }
        private Renderer _pauldron;
        private Quaternion _spineBase, _headBase;
        private bool _posed;
        private float _gesture, _lean, _look;
        private bool _first = true;

        internal void Bind(ArenaRuntime owner, NpcAgent npc)
        {
            _owner = owner;
            _npc = npc;
            _rig = GetComponentInChildren<Animator>();
            if (!_rig || !_rig.isHuman) { enabled = false; return; }
            _spine = _rig.GetBoneTransform(HumanBodyBones.Spine);
            _head = _rig.GetBoneTransform(HumanBodyBones.Head);
            if (npc != null) { _left = new Arm(_rig, true); _right = new Arm(_rig, false); }
            else foreach (var piece in _rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (piece.name == "Armor_Shoulder_R") _pauldron = piece;
        }

        // The animator may be culled for many frames. Remove our last offsets before it samples again.
        private void OnDisable() => Restore();
        private void Update() => Restore();
        private void Restore()
        {
            if (!_posed) return;
            if (_spine) _spine.localRotation = _spineBase;
            if (_head) _head.localRotation = _headBase;
            _left?.Restore(); _right?.Restore();
            _posed = false;
        }

        private void LateUpdate()
        {
            if (!_owner || !_rig || !_spine || !_head || _owner.Simulation == null) return;
            var world = _owner.Simulation;
            float lean, tilt = 0f, yaw = 0f, arm = 0f;
            bool talking = _owner.IsSpeakingToPlayer(transform);
            if (_npc == null)
            {
                var road = world.Progression.Road;
                var ally = world.Progression.Companion;
                if (_pauldron) _pauldron.enabled = road.Rescued || ally.HasJoined;
                if (!_rig.isActiveAndEnabled || (ally.HasJoined ? ally.Health : road.HunterHealth) <= 0) return;
                // Leave the full draw and all weapon swaps to the combat animation.
                if (ally.HasJoined ? ally.AttackFlash > 0 : road.Started && !road.Bear.IsDead) return;
                float injury = 1f - (ally.HasJoined ? ally.Health : road.HunterHealth) / (float)CompanionState.MaximumHealth;
                float wear = ally.HasJoined ? Mathf.Max(ally.Hunger, ally.Fatigue) * .007f : 0f;
                lean = 3f + 12f * injury + wear;
                if (ally.HasJoined && ally.TotalExperience > 0) lean -= ally.Level > 1 ? 3f : 1.5f;
                tilt = injury * 5f;
            }
            else
            {
                var memory = _npc.Memory;
                if (!_rig.isActiveAndEnabled || memory.Health <= 0 || _npc.Behavior == NpcBehavior.Attack ||
                    _npc.Behavior == NpcBehavior.Flee) return;
                bool suspicious = memory.NegativePoints > memory.PositivePoints;
                bool resting = _npc.Behavior == NpcBehavior.Rest;
                float fatigue = Mathf.Max(memory.Hunger, memory.Fatigue) / 1000f;
                if (_npc.Id == 0)
                {
                    lean = (memory.NeedsHelp ? 10f : memory.HelpfulActions > 0 ? 2f : 5f) + fatigue * 7f;
                    if (resting) lean += 4f;
                    tilt = talking ? -lean * .9f : 2f;
                }
                else if (_npc.Id == 1)
                {
                    bool ration = _npc.Behavior == NpcBehavior.Eat || _npc.Behavior == NpcBehavior.SeekFood;
                    lean = suspicious ? -3f : 2f + fatigue * 4f;
                    arm = suspicious ? 13f : ration ? 42f : talking ? 26f : 0f;
                    tilt = ration ? 9f : suspicious ? -4f : 0f;
                }
                else
                {
                    lean = resting ? 5f : -2f;
                    yaw = talking ? 0f : Mathf.Sin(Time.time * .69f) * 13f;
                    arm = talking ? 16f : 0f;
                }
                Vector3 toHero = new Vector3(world.PlayerXmm * .001f - transform.position.x, 0,
                    world.PlayerZmm * .001f - transform.position.z);
                if (talking || toHero.sqrMagnitude < 12f)
                {
                    yaw = Mathf.Clamp(Vector3.SignedAngle(transform.forward, toHero, Vector3.up), -38f, 38f);
                    if (_npc.Id == 0) tilt = -lean * .9f;
                }
            }

            float weight = _first ? 1f : 1f - Mathf.Exp(-8f * Time.deltaTime);
            _first = false;
            _lean = Mathf.Lerp(_lean, lean, weight);
            _look = Mathf.Lerp(_look, yaw, weight);
            _gesture = Mathf.Lerp(_gesture, arm, weight);
            _spineBase = _spine.localRotation;
            _headBase = _head.localRotation;
            _posed = true;
            _spine.Rotate(transform.right, _lean, Space.World);
            _head.Rotate(Vector3.up, _look, Space.World);
            _head.Rotate(transform.right, tilt + (talking ? Mathf.Sin(Time.time * 4f) * 3f : 0f), Space.World);
            if (_npc != null && _npc.Xmm == _npc.PreviousXmm && _npc.Zmm == _npc.PreviousZmm)
            {
                _left.AtRest(transform, -1, _npc.Id == 0 ? 39f : 12f, 0f);
                _right.AtRest(transform, 1, _npc.Id == 1 ? 35f : 15f, _gesture);
            }
        }
    }
}
