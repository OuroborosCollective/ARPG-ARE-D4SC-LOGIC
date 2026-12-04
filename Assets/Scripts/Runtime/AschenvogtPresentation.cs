using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>The crypt knight follows the simulation. Its polearm follows both authored hand sockets.</summary>
    public sealed class AschenvogtPresentation : MonoBehaviour
    {
        private Animator _rig;
        private Transform _rearGrip, _frontGrip, _spear;
        private int _previousWindup, _previousCooldown, _motion, _attack;
        private float _hitPhase;
        private bool _alerted;

        private static readonly int Idle = Animator.StringToHash("01_Idle"), Shuffle = Animator.StringToHash("02_Schlurfen");
        private static readonly int Discover = Animator.StringToHash("03_Entdecken"), Ready = Animator.StringToHash("04_Kampfbereit");
        private static readonly int Advance = Animator.StringToHash("05_Kampfschritt"), Thrust = Animator.StringToHash("06_Vorstoss");
        private static readonly int Sweep = Animator.StringToHash("07_Querhieb");

        public void Bind(Animator rig)
        {
            _rig = rig;
            foreach (Transform joint in rig.GetComponentsInChildren<Transform>(true))
            {
                if (joint.name == "PolearmSocket") _rearGrip = joint;
                if (joint.name == "SupportGrip") _frontGrip = joint;
            }
            if (!_rearGrip || !_frontGrip) return;
            var holder = new GameObject("Aschenvogt_Brennerspeer").transform;
            holder.SetParent(rig.transform, false);
            if (!PassiveArtVisuals.TryBind(holder, "Werkarsenal/B_Brennerspeer")) { Destroy(holder.gameObject); return; }
            holder.SetParent(_rearGrip, true);
            holder.localPosition = Vector3.zero;
            _spear = holder;
            AlignPolearm();
        }

        private void LateUpdate() => AlignPolearm();

        private void AlignPolearm()
        {
            if (!_spear) return;
            Vector3 shaft = _frontGrip.position - _rearGrip.position;
            if (shaft.sqrMagnitude > .00001f)
                _spear.rotation = Quaternion.FromToRotation(Vector3.up, shaft.normalized);
        }

        private void Motion(int state)
        {
            if (_motion == state) return;
            _motion = state;
            _rig.CrossFadeInFixedTime(state, .08f, 0, 0f);
        }

        public void Project(MonsterState enemy, ArenaSimulation game, Transform host)
        {
            int windup = enemy.BossWindupTicks;
            long dx = game.PlayerXmm - enemy.Xmm, dz = game.PlayerZmm - enemy.Zmm;
            long distance2 = dx * dx + dz * dz;
            bool warning = windup > 0 && _previousWindup == 0;
            bool immediate = windup == 0 && _previousWindup == 0 && enemy.AttackCooldownTicks > _previousCooldown;
            if (warning || immediate)
            {
                _attack = distance2 <= 1100L * 1100L ? Sweep : Thrust;
                _hitPhase = _attack == Sweep ? .72f : .69f;
                _motion = _attack;
                _alerted = true;
                if (dx != 0 || dz != 0) host.rotation = Quaternion.LookRotation(new Vector3(dx, 0, dz));
            }
            if (_attack != 0 && (windup > 0 || _previousWindup > 0 || immediate))
            {
                int ticks = Mathf.Max(1, CombatV2Rules.EnemyWindupTicks(enemy.Role, enemy.Kind));
                float phase = windup > 0 ? _hitPhase * (1f - Mathf.Clamp01(windup / (float)ticks)) : _hitPhase;
                _rig.speed = windup > 0 ? 0f : 1f;
                _rig.Play(_attack, 0, phase);
            }
            else
            {
                var current = _rig.GetCurrentAnimatorStateInfo(0);
                bool finishing = _attack != 0 && current.shortNameHash == _attack && current.normalizedTime < .96f;
                bool discovering = _motion == Discover && (current.shortNameHash == Discover && current.normalizedTime < .9f || _rig.IsInTransition(0));
                if (!finishing && !discovering)
                {
                    _attack = 0;
                    bool moved = enemy.Xmm != enemy.PreviousXmm || enemy.Zmm != enemy.PreviousZmm;
                    if (!_alerted && distance2 <= 8000L * 8000L) { _alerted = true; Motion(Discover); }
                    else Motion(_alerted ? (moved ? Advance : Ready) : (moved ? Shuffle : Idle));
                }
            }
            _previousWindup = windup;
            _previousCooldown = enemy.AttackCooldownTicks;
        }
    }
}
