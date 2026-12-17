using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        private sealed class TotenhainWatchView
        {
            public Transform Root;
            public Animator[] Rigs;
            public TotenhainWatchMember Shown;
            public int Health;
            public bool Warned, Fallen;
        }

        private TotenhainWatchView[] _totenhainViews;

        /// <summary>
        /// The Totenhain's undead (owner decision 2026-12-17, package 2): the owner's Rusted Revenants and Skeleton Warrior, rigged
        /// on the VPS, stand where the rules put them. Fixed-tick state turns into animation commands here (walk, wind-up, hit,
        /// fall); clips never decide movement, damage or rewards. Without the private prefabs the crypt's ghoul and knight stand in.
        /// </summary>
        private void UpdateTotenhainWatch()
        {
            var watch = _game != null && _game.InCourt ? _game.TotenhainWatch : null;
            if (watch == null)
            {
                if (_totenhainViews != null)
                    foreach (var view in _totenhainViews)
                        if (view != null && view.Root) Destroy(view.Root.gameObject);
                _totenhainViews = null;
                return;
            }
            if (_totenhainViews == null || _totenhainViews.Length != watch.Count) _totenhainViews = new TotenhainWatchView[watch.Count];
            float dt = Time.deltaTime;
            for (int i = 0; i < watch.Count; i++)
            {
                var member = watch[i];
                var view = _totenhainViews[i];
                // A rest at the lantern brings back new Revenants: a new member gets a new figure.
                if (view != null && (!view.Root || !ReferenceEquals(view.Shown, member)))
                {
                    if (view.Root) Destroy(view.Root.gameObject);
                    view = _totenhainViews[i] = null;
                }
                float x = member.Xmm * .001f, z = member.Zmm * .001f;
                var ground = new Vector3(x, GroundHeight(x, z), z);
                if (view == null)
                {
                    // A member that already lies dead when the court is built (the elite after his fall) is not shown at all.
                    if (member.IsDead) continue;
                    view = _totenhainViews[i] = BuildTotenhainView(member, ground);
                }
                if (view.Fallen) continue;
                var step = ground - view.Root.position; step.y = 0f;
                bool moving = step.sqrMagnitude > .0004f;
                view.Root.position = Vector3.Lerp(view.Root.position, ground, 1f - Mathf.Exp(-12f * dt));
                long dx = _game.PlayerXmm - member.Xmm, dz = _game.PlayerZmm - member.Zmm;
                if (moving) view.Root.rotation = Quaternion.RotateTowards(view.Root.rotation, Quaternion.LookRotation(step), 360f * dt);
                else if (member.Engaged && (dx != 0 || dz != 0))
                    view.Root.rotation = Quaternion.RotateTowards(view.Root.rotation, Quaternion.LookRotation(new Vector3(dx, 0f, dz)), 240f * dt);
                foreach (var rig in view.Rigs)
                {
                    if (rig == null || rig.runtimeAnimatorController == null) continue;
                    if (member.IsDead)
                    {
                        if (GuardParameter(rig, EnemyDeadParameter, AnimatorControllerParameterType.Bool)) rig.SetBool(EnemyDeadParameter, true);
                        if (rig.HasState(0, EnemyDeathState)) rig.CrossFadeInFixedTime(EnemyDeathState, .05f, 0);
                        continue;
                    }
                    if (GuardParameter(rig, WildwoodMove, AnimatorControllerParameterType.Float)) rig.SetFloat(WildwoodMove, moving ? 1f : 0f);
                    if (member.Windup > 0 && !view.Warned && rig.HasState(0, EnemyAttackState))
                    {
                        if (GuardParameter(rig, EnemyAttackSpeedParameter, AnimatorControllerParameterType.Float))
                            rig.SetFloat(EnemyAttackSpeedParameter, Mathf.Clamp(10f / member.Windup, .5f, 4f));
                        rig.CrossFadeInFixedTime(EnemyAttackState, .05f, 0);
                    }
                    else if (member.Health < view.Health && member.Windup == 0 && rig.HasState(0, EnemyHitState))
                        rig.CrossFadeInFixedTime(EnemyHitState, .04f, 0);
                }
                view.Health = member.Health; view.Warned = member.Windup > 0;
                if (member.IsDead) view.Fallen = true;
            }
        }

        private TotenhainWatchView BuildTotenhainView(TotenhainWatchMember member, Vector3 ground)
        {
            string label = "Totenhain · " + member.Name + " " + member.Index;
            var host = new GameObject(label).transform;
            host.position = ground;
            host.rotation = Quaternion.LookRotation(new Vector3(1f, 0f, 0f)); // facing the court gate, east
            if (!PassiveArtVisuals.TryBindGrounded(host, member.Art, ground.y) &&
                !PassiveArtVisuals.TryBindGrounded(host, "EntryEnemy" + member.Kind, ground.y) &&
                !PassiveArtVisuals.TryBindGrounded(host, "Enemy" + member.Kind, ground.y))
            {
                var body = Shape(PrimitiveType.Capsule, label + " · Körper", ground + Vector3.up * .94f,
                    new Vector3(.62f, .94f, .62f), member.Elite ? new Color(.22f, .22f, .26f) : new Color(.30f, .24f, .18f));
                body.SetParent(host, true);
            }
            foreach (var animator in host.GetComponentsInChildren<Animator>(true)) animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            _chapterScenery.Add(host);
            return new TotenhainWatchView { Root = host, Rigs = host.GetComponentsInChildren<Animator>(true), Shown = member, Health = member.Health };
        }
    }
}
