using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest]
        public IEnumerator ExplicitQueuedSkillDoesNotResumeAfterFocusPauseOrMenu()
        {
            _runtime.enabled = false;
            var queue = (Queue<PendingSkillIntent>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
            var enqueue = typeof(ArenaRuntime).GetMethod("QueueSkillInput", Flags);
            var focus = typeof(ArenaRuntime).GetMethod("OnApplicationFocus", Flags);
            var pause = typeof(ArenaRuntime).GetMethod("OnApplicationPause", Flags);
            Assert.IsTrue(Game.CombatV2);
            var target = Game.Monsters[0];
            target.Xmm = target.PreviousXmm = Game.PlayerXmm + 700;
            target.Zmm = target.PreviousZmm = Game.PlayerZmm;
            foreach (var m in Game.Monsters) m.AttackCooldownTicks = 99999;
            ulong sequence = Game.ActionSequence;
            int hp = target.Health;
            focus.Invoke(_runtime, new object[] { true });
            pause.Invoke(_runtime, new object[] { false });
            for (int boundary = 0; boundary < 3; boundary++)
            {
                Assert.IsTrue((bool)enqueue.Invoke(_runtime, new object[] { 0, (int?)target.Id }));
                Assert.AreEqual(1, queue.Count);
                Assert.IsTrue(queue.Peek().IsExplicit);
                if (boundary == 0) focus.Invoke(_runtime, new object[] { false });
                else if (boundary == 1) pause.Invoke(_runtime, new object[] { true });
                else _runtime.OpenMenu(0);
                Assert.AreEqual(0, queue.Count, "The actual boundary discards the queued target");
                Assert.IsFalse((bool)enqueue.Invoke(_runtime, new object[] { 0, (int?)target.Id }));
                if (boundary == 0) focus.Invoke(_runtime, new object[] { true });
                else if (boundary == 1) pause.Invoke(_runtime, new object[] { false });
                else _runtime.CloseMenu();
                TickOnce();
                Assert.AreEqual(sequence, Game.ActionSequence);
                Assert.AreEqual(hp, target.Health);
            }
            // Positive control: the same actual admission and tick drain can still accept an explicit action.
            target.Xmm = target.PreviousXmm = Game.PlayerXmm + 700;
            target.Zmm = target.PreviousZmm = Game.PlayerZmm;
            Assert.IsTrue((bool)enqueue.Invoke(_runtime, new object[] { 0, (int?)target.Id }));
            TickOnce();
            Assert.AreEqual(sequence + 1, Game.ActionSequence);
            Assert.AreEqual(target.Id, Game.CommittedTargetId);
            Assert.AreEqual(0, queue.Count);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ScriptedPhoneSelectsVisibleEnemyAndAttacksTheCapturedActor()
        {
            _runtime.enabled = false;
            var game = Game;
            typeof(ArenaRuntime).GetMethod("OnApplicationFocus", Flags).Invoke(_runtime, new object[] { true });
            typeof(ArenaRuntime).GetMethod("OnApplicationPause", Flags).Invoke(_runtime, new object[] { false });
            Assert.IsTrue(game.CombatV2);
            Assert.GreaterOrEqual(game.Monsters.Count, 2, "The public entry fixture must contain two real monsters");
            var a = game.Monsters[0]; var b = game.Monsters[1];
            foreach (var m in game.Monsters)
            { m.Xmm = m.PreviousXmm = 25000; m.Zmm = m.PreviousZmm = 25000; m.AttackCooldownTicks = 99999; }
            b.Health = b.MaxHealth = 100000;
            var camera = Camera.main;
            var rig = camera.GetComponent<ArenaCameraRig>();
            rig.SnapToTarget();
            // Fixed distances in the real camera heading, not a synthetic target-picker or forced selection.
            float yaw = rig.ViewYaw * Mathf.Deg2Rad;
            long bx = (long)Mathf.Round(Mathf.Sin(yaw) * 1700f), bz = (long)Mathf.Round(Mathf.Cos(yaw) * 1700f);
            long ax = (long)Mathf.Round(-Mathf.Cos(yaw) * 700f), az = (long)Mathf.Round(Mathf.Sin(yaw) * 700f);
            void Place()
            {
                a.Xmm = a.PreviousXmm = game.PlayerXmm + ax; a.Zmm = a.PreviousZmm = game.PlayerZmm + az;
                b.Xmm = b.PreviousXmm = game.PlayerXmm + bx; b.Zmm = b.PreviousZmm = game.PlayerZmm + bz;
                typeof(ArenaRuntime).GetMethod("UpdatePresentation", Flags).Invoke(_runtime, new object[] { 1f });
            }
            Place();
            Assert.IsTrue(game.TryCaptureCombatTarget(a.Id, out var captureA) && game.IsCapturedCombatTargetSelectable(captureA, game.AttackRange(0)));
            Assert.IsTrue(game.TryCaptureCombatTarget(b.Id, out var captureB) && game.IsCapturedCombatTargetSelectable(captureB, game.AttackRange(0)));
            Assert.Less(ax * ax + az * az, bx * bx + bz * bz, "A is nearer than the explicit B target");
            var layout = (ArenaHudLayout)typeof(ArenaRuntime).GetMethod("CurrentHudLayout", Flags).Invoke(_runtime, null);
            var reticle = typeof(ArenaRuntime).GetMethod("TryCombatReticle", Flags);
            var selection = typeof(ArenaRuntime).GetField("_combatSelection", Flags).GetValue(_runtime);
            var current = selection.GetType().GetProperty("Current", Flags);
            var poll = typeof(ArenaRuntime).GetMethod("PollInputs", Flags);
            var oldDevice = PlayerDevice.Scripted;
            var phone = new ScriptedPhone();
            bool Marker(out Rect r)
            {
                object[] args = { layout, default(Rect) };
                bool shown = (bool)reticle.Invoke(_runtime, args); r = (Rect)args[1]; return shown;
            }
            Vector2 ScreenPointB()
            {
                var actor = Find("Enemy_" + b.Id);
                Renderer renderer = null;
                foreach (var candidate in actor.GetComponentsInChildren<Renderer>())
                    if (candidate.enabled && (candidate is MeshRenderer || candidate is SkinnedMeshRenderer) &&
                        !candidate.forceRenderingOff && candidate.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)
                    { renderer = candidate; break; }
                Assert.NotNull(renderer);
                Vector3 screen = camera.WorldToScreenPoint(renderer.bounds.center);
                Assert.Greater(screen.z, 0f);
                Assert.IsTrue(layout.IsWithinSafeArea(screen));
                return layout.ToGuiTouch(screen);
            }
            try
            {
                PlayerDevice.Scripted = phone;
                int hpA = a.Health, hpB = b.Health; ulong sequence = game.ActionSequence;
                Vector2 target = ScreenPointB();
                // A real roster substitution with the same stable ID before the next projection must not
                // authorize the old on-screen geometry. After actual projection, a new tap may select it.
                var replacement = (MonsterState)typeof(object).GetMethod("MemberwiseClone", Flags).Invoke(b, null);
                game.Monsters[game.Monsters.IndexOf(b)] = replacement;
                phone.Tap(layout, target); phone.Commit(); poll.Invoke(_runtime, null);
                phone.Commit(); poll.Invoke(_runtime, null);
                Assert.IsNull(current.GetValue(selection), "Stale displayed incarnation cannot bind the substituted actor");
                Assert.IsFalse(Marker(out _));
                b = replacement; Place(); target = ScreenPointB();
                phone.Tap(layout, target); phone.Commit(); poll.Invoke(_runtime, null);
                Assert.IsFalse(Marker(out _), "Began is not a deliberate selection yet");
                phone.Commit(); poll.Invoke(_runtime, null);
                Assert.IsTrue(Marker(out Rect box), "Actual gameplay projection has the selected reticle");
                Assert.AreEqual(b.Id, ((CombatInputTarget)current.GetValue(selection)).TargetId);
                Assert.IsFalse(layout.OverlapsCombatControl(box));
                Assert.AreEqual(sequence, game.ActionSequence, "Selection itself is not a strike");
                phone.Tap(layout, layout.SkillRect(0).center); phone.Commit(); TickOnce();
                Assert.AreEqual(sequence + 1, game.ActionSequence);
                Assert.AreEqual(b.Id, game.CommittedTargetId);
                phone.Commit(); TickOnce();
                for (int i = 0; i < 30 && game.ActionKind != CombatActionKind.None; i++) TickOnce();
                Assert.AreEqual(hpA, a.Health);
                Assert.Less(b.Health, hpB, "Actual accepted strike contacts B, never nearer A");
                Assert.AreEqual(sequence + 1, game.ActionSequence);
                // Re-establish the same actual positions after actor motion. Same live B tap toggles off.
                Place();
                Assert.IsTrue(Marker(out _), "Still a live selected actor, not an automatic retarget");
                phone.Tap(layout, ScreenPointB()); phone.Commit(); poll.Invoke(_runtime, null);
                phone.Commit(); poll.Invoke(_runtime, null);
                Assert.IsFalse(Marker(out _)); Assert.IsNull(current.GetValue(selection));
                for (int i = 0; i < 20 && game.Cooldowns[0] > 0; i++) TickOnce();
                Place();
                phone.Tap(layout, layout.SkillRect(0).center); phone.Commit(); TickOnce();
                Assert.AreEqual(sequence + 2, game.ActionSequence);
                Assert.IsNull(game.CommittedTargetId, "Deliberate unlock restores the historical free command");
            }
            finally { PlayerDevice.Scripted = oldDevice; }
            yield return null;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator StandingWeaponChainsMoveTheEquippedHero()
        {
            var hero = Find("Wanderer").GetComponentInChildren<Animator>();
            string evidence = Environment.GetEnvironmentVariable("ARE_CHAIN_FRAMES");
            if ((hero == null || hero.GetComponent<EntryWeaponGrip>() == null) && string.IsNullOrEmpty(evidence))
                Assert.Ignore("Requires the private humanoid EntryHero and its socket");
            Assert.NotNull(hero);
            Assert.NotNull(hero.GetComponent<EntryWeaponGrip>());
            Time.captureDeltaTime = 1f/30;
            var queue = (Queue<PendingSkillIntent>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
            foreach (var m in Game.Monsters) { m.Xmm = 25000; m.Zmm = 25000; m.AttackCooldownTicks = 99999; }
            Transform hand = hero.GetBoneTransform(HumanBodyBones.RightHand);
            Transform hips = hero.GetBoneTransform(HumanBodyBones.Hips);
            var socket = hand.Find("EntryWeaponSocket");
            Assert.NotNull(socket);
            if (!string.IsNullOrEmpty(evidence))
            {
                // A front three-quarter inspection light makes hand paths readable in the dark entry vault.
                var light = new GameObject("Chain review light").AddComponent<Light>();
                light.type = LightType.Directional;
                light.transform.rotation = Quaternion.LookRotation(hero.transform.rotation * new Vector3(-.5f, -.7f, -1f));
                light.intensity = 2.8f;
            }
            int frame = 0;
            foreach (var weapon in new[] {RegionalRelic.M_Lotklinge, RegionalRelic.R_Rippenschild, RegionalRelic.R_Scharrbeil})
            {
                var gear = Game.Progression.Equipment;
                var claim = typeof(WeaponEquipment).GetMethod("ClaimRegionalRelic",Flags);
                if (weapon == RegionalRelic.R_Scharrbeil) Assert.True(Game.TrySetRegionalRelicEquipped(RegionalRelic.R_Rippenschild,false));
                claim.Invoke(gear,new object[]{Game.Progression, weapon});
                Assert.True(Game.TrySetRegionalRelicEquipped(weapon,true));
                for (int i = 0; i < 45; i++)
                {
                    yield return null;
                    if (i >= 30) CaptureChainFrame(evidence, hero.transform, ref frame);
                }
                Assert.NotNull(Find("Equipped_" + gear.Weapon.Definition.Id), "Visible equipped weapon");
                if (gear.Shield != null)
                {
                    var shield = Find("Equipped_" + gear.Shield.Definition.Id);
                    Assert.NotNull(shield, "Visible equipped shield");
                    Assert.Greater(Vector3.Dot(shield.transform.up, Vector3.up), .85f, "Shield stands upright at rest");
                    var oldFace = shield.transform.forward;
                    // Region transitions re-register the same hero without equipping the shield again.
                    typeof(ArenaRuntime).GetMethod("RegisterActorMotion", Flags)
                        .Invoke(_runtime, new object[] { Find("Wanderer").transform });
                    for (int i = 0; i < 30; i++) yield return null;
                    Assert.Greater(Vector3.Dot(oldFace, shield.transform.forward), .92f,
                        "Re-registering the hero preserves the exposed side of the shield");
                }
                if (weapon == RegionalRelic.M_Lotklinge)
                {
                    var left = hero.GetBoneTransform(HumanBodyBones.LeftHand);
                    var elbow = hero.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                    Assert.Less(left.position.y, elbow.position.y, "The free hand hangs below the elbow at rest");
                }
                var ends = new List<Vector3>();
                float maxBodyTurn = 0;
                Quaternion idle = hips.rotation;
                int count = weapon == RegionalRelic.M_Lotklinge ? 4 : 3;
                queue.Enqueue(0);
                ulong first = Game.ActionSequence + 1;
                for (int i=0;i<300;i++)
                {
                    yield return null;
                    CaptureChainFrame(evidence, hero.transform, ref frame);
                    if (Game.ActionKind != CombatActionKind.Strike) continue;
                    int index = (int)(Game.ActionSequence-first);
                    maxBodyTurn = Mathf.Max(maxBodyTurn,Quaternion.Angle(idle,hips.rotation));
                    if (Game.ActionTick != Game.CurrentActionTiming.Total-1 || ends.Count != index) continue;
                    ends.Add(hero.transform.InverseTransformDirection(socket.up));
                    if (ends.Count == count) break;
                    queue.Enqueue(0); // a real follow-up press inside the two-tick window
                }
                Debug.Log(weapon + " strokes=" + ends.Count + " maxHipsTurnDegrees=" + maxBodyTurn + " finishes=" + string.Join(", ", ends));
                Assert.AreEqual(count,ends.Count,weapon + " accepted every follow-up");
                Assert.Greater(maxBodyTurn,8f,weapon + " turns the body");
                for (int i=0;i<count;i++) Assert.Greater(Vector3.Angle(ends[i],ends[(i+1)%count]),12f,weapon + " distinct blade finish " + i);
            }
        }

        private static void CaptureChainFrame(string directory, Transform hero, ref int frame)
        {
            if (string.IsNullOrEmpty(directory)) return;
            string name = "chain-frame-" + (frame++).ToString("D4") + ".png";
            var camera = Camera.main;
            var position = camera.transform.position;
            var rotation = camera.transform.rotation;
            try
            {
                var focus = hero.position + Vector3.up * .95f;
                camera.transform.position = focus + hero.rotation * new Vector3(1.45f, .32f, 2.25f);
                camera.transform.LookAt(focus);
                SaveReviewFrame(name);
            }
            finally { camera.transform.SetPositionAndRotation(position, rotation); }
            string temp = System.IO.Path.Combine(Application.dataPath, "..", "Temp", name);
            File.Copy(temp, System.IO.Path.Combine(directory, name), true);
            File.Delete(temp);
        }
    }
}
