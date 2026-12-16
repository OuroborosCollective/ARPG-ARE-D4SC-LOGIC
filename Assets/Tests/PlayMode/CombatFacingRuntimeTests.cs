using System.Collections;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        /// <summary>
        /// Positions and enemy cooldowns are declared scene fixtures. Player movement, action acceptance and ticks
        /// run through the existing runtime input route; health, facing and action state are never assigned by a test.
        /// </summary>
        private Transform ArrangeFacingEncounter(bool targetAhead)
        {
            UseFrameClock(.05f);
            foreach (var monster in Game.Monsters)
            {
                monster.Xmm = monster.PreviousXmm = 25000;
                monster.Zmm = monster.PreviousZmm = 25000;
                monster.AttackCooldownTicks = 99999;
            }
            if (targetAhead)
            {
                var target = Game.Monsters[0];
                target.Xmm = target.PreviousXmm = Game.PlayerXmm;
                target.Zmm = target.PreviousZmm = Game.PlayerZmm + 1500;
            }
            var hero = Find("Wanderer").transform;
            Assert.NotNull(hero);
            _runtime.ScriptMove((10000L, 0L));
            return hero;
        }

        private void RouteFacingControl(ArenaHudControl control)
        { typeof(ArenaRuntime).GetMethod("RouteHudControl", Flags).Invoke(_runtime, new object[] { control }); }

        private Vector3 CoreAttackFacing()
        { return new Vector3(Game.FacingXbp, 0f, Game.FacingZbp).normalized; }

        private IEnumerator AwaitFacingAction(CombatActionKind kind, ulong sequence)
        {
            for (int frame = 0; frame < 8 && (Game.ActionSequence != sequence || Game.ActionKind != kind); frame++)
                yield return null;
            Assert.AreEqual(sequence, Game.ActionSequence, "The actual runtime input queue must accept the action once.");
            Assert.AreEqual(kind, Game.ActionKind);
            Assert.AreEqual(1, Game.ActionTick, "The fixture must observe the first real action tick.");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator CombatV2FacingFollowsHasteHeavyThroughEveryPhase()
        {
            Assert.IsTrue(Game.CombatV2);
            var receipt = OwnHasteRecoveryWeapon(Game.Progression);
            Assert.IsTrue(Game.TryEquipWeapon(receipt.KillOrdinal));
            Assert.IsTrue(CharacterProgression.TryLoad(Game.Progression.SaveString(), out var restored));
            Assert.AreEqual(Game.Progression.SaveString(), restored.SaveString(), "Use a real, valid equipped loot receipt.");
            var hero = ArrangeFacingEncounter(true);
            long startX = Game.PlayerXmm;
            ulong sequence = Game.ActionSequence + 1;
            RouteFacingControl(ArenaHudControl.Skill1);
            yield return AwaitFacingAction(CombatActionKind.HeavyStrike, sequence);
            ulong started = Game.CurrentTick - (ulong)Game.ActionTick;
            var timing = Game.CurrentActionTiming;
            Assert.AreEqual(11, timing.Startup, "Revision 8: the mace's heavy winds up 7 + 2 + 7/3 = 11 ticks.");
            Assert.AreEqual(1, timing.Active);
            Assert.AreEqual(7, timing.Recovery, "The admitted Haste mace shortens heavy recovery to seven ticks.");
            Vector3 acceptedFacing = CoreAttackFacing();
            float lateWindup = 1f, active = 1f, recovery = 1f;
            int lateWindupSamples = 0, activeSamples = 0, recoverySamples = 0;
            for (int frame = 0; frame < 60 && Game.ActionKind == CombatActionKind.HeavyStrike; frame++)
            {
                Assert.AreEqual(sequence, Game.ActionSequence);
                Assert.Greater(Vector3.Dot(acceptedFacing, CoreAttackFacing()), .999f, "The Core keeps its accepted direction.");
                float alignment = Vector3.Dot(hero.forward, acceptedFacing);
                if (Game.ActionPhase == CombatPhase.Windup && Game.ActionTick >= 6)
                { lateWindup = Mathf.Min(lateWindup, alignment); lateWindupSamples++; }
                if (Game.ActionPhase == CombatPhase.Active)
                { active = Mathf.Min(active, alignment); activeSamples++; }
                if (Game.ActionPhase == CombatPhase.Recovery)
                { recovery = Mathf.Min(recovery, alignment); recoverySamples++; }
                yield return null;
            }
            Assert.AreEqual(CombatActionKind.None, Game.ActionKind);
            Assert.AreEqual((ulong)timing.Total, Game.CurrentTick - started, "Release follows the accepted 19-tick action.");
            Assert.Greater(Game.PlayerXmm, startX, "Actual Core steering moved the player during the action.");
            Assert.Greater(lateWindupSamples, 0); Assert.Greater(activeSamples, 0); Assert.Greater(recoverySamples, 0);
            Debug.Log("COMBAT_FACING_HEAVY sequence=" + sequence + " startTick=" + started + " endTick=" + Game.CurrentTick +
                " lateWindup=" + lateWindup + " active=" + active + " recovery=" + recovery);
            Assert.Greater(lateWindup, .99f, "The visible hero must retain Core facing beyond the old 0.45-second hold.");
            Assert.Greater(active, .99f, "The visible impact faces the Core's committed direction.");
            Assert.Greater(recovery, .99f, "The same direction lasts through the actual shortened recovery.");
            ulong finished = Game.CurrentTick;
            for (int frame = 0; frame < 4 && Game.CurrentTick == finished; frame++) yield return null;
            Assert.Greater(Game.CurrentTick, finished);
            Assert.Greater(Vector3.Dot(hero.forward, Vector3.right), .99f, "The next free movement faces east again.");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator CombatV2FacingKeepsAnAcceptedSwingIntoEmptySpace()
        {
            Assert.IsTrue(Game.CombatV2);
            var hero = ArrangeFacingEncounter(false);
            _runtime.ScriptMove((0L, 10000L));
            ulong before = Game.CurrentTick;
            for (int frame = 0; frame < 4 && Game.CurrentTick == before; frame++) yield return null;
            Assert.Greater(Game.CurrentTick, before);
            Vector3 acceptedFacing = CoreAttackFacing();
            Assert.Greater(Vector3.Dot(acceptedFacing, Vector3.forward), .99f);
            _runtime.ScriptMove((10000L, 0L));
            ulong sequence = Game.ActionSequence + 1;
            RouteFacingControl(ArenaHudControl.Skill0);
            yield return AwaitFacingAction(CombatActionKind.Strike, sequence);
            float minimumAlignment = 1f;
            bool observedEmptyImpact = false;
            for (int frame = 0; frame < 20 && Game.ActionKind == CombatActionKind.Strike; frame++)
            {
                Assert.Greater(Vector3.Dot(acceptedFacing, CoreAttackFacing()), .999f);
                minimumAlignment = Mathf.Min(minimumAlignment, Vector3.Dot(hero.forward, acceptedFacing));
                foreach (var impact in Game.Impacts)
                {
                    Assert.IsFalse(impact.HasTarget);
                    Assert.AreEqual(0, impact.Hits);
                    observedEmptyImpact = true;
                }
                yield return null;
            }
            Assert.AreEqual(CombatActionKind.None, Game.ActionKind);
            Assert.IsTrue(observedEmptyImpact, "A genuine accepted swing produces its ordinary empty-space impact.");
            Debug.Log("COMBAT_FACING_EMPTY sequence=" + sequence + " minimumAlignment=" + minimumAlignment);
            Assert.Greater(minimumAlignment, .99f, "Facing is part of the accepted action even without a target record.");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator CombatV2FacingSurvivesPausedHeavyWithoutAdvancingTheCore()
        {
            Assert.IsTrue(Game.CombatV2);
            var hero = ArrangeFacingEncounter(true);
            ulong sequence = Game.ActionSequence + 1;
            RouteFacingControl(ArenaHudControl.Skill1);
            yield return AwaitFacingAction(CombatActionKind.HeavyStrike, sequence);
            Vector3 acceptedFacing = CoreAttackFacing();
            _runtime.OpenMenu(0);
            // Opening a menu legitimately releases movement input. Pin the owner state after that accepted action.
            ulong pausedTick = Game.CurrentTick, pausedHash = Game.ComputeWorldHash();
            int pausedActionTick = Game.ActionTick;
            string pausedSave = Game.Progression.SaveString();
            float began = Time.time;
            for (int frame = 0; frame < 16; frame++)
            {
                yield return null;
                Assert.AreEqual(pausedTick, Game.CurrentTick);
                Assert.AreEqual(pausedActionTick, Game.ActionTick);
                Assert.AreEqual(pausedHash, Game.ComputeWorldHash(), "Render frames cannot advance or rewrite the paused simulation.");
            }
            Assert.Greater(Time.time - began, .6f, "The pause must outlast the old presentation timer.");
            Assert.AreEqual(pausedSave, Game.Progression.SaveString());
            float pausedAlignment = Vector3.Dot(hero.forward, acceptedFacing);
            _runtime.CloseMenu();
            for (int frame = 0; frame < 4 && Game.CurrentTick == pausedTick; frame++) yield return null;
            Assert.Greater(Game.CurrentTick, pausedTick);
            Assert.AreEqual(CombatActionKind.HeavyStrike, Game.ActionKind);
            Debug.Log("COMBAT_FACING_PAUSE tick=" + pausedTick + " resumedTick=" + Game.CurrentTick +
                " pauseSeconds=" + (Time.time - began) + " pausedAlignment=" + pausedAlignment);
            Assert.Greater(pausedAlignment, .99f, "The paused hero must retain the unfinished action's direction.");
            Assert.Greater(Vector3.Dot(hero.forward, acceptedFacing), .99f, "Resuming still projects the same accepted action.");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator CombatV2FacingReleasesImmediatelyForRecoveryDodge()
        {
            Assert.IsTrue(Game.CombatV2);
            var hero = ArrangeFacingEncounter(true);
            ulong strikeSequence = Game.ActionSequence + 1;
            RouteFacingControl(ArenaHudControl.Skill0);
            yield return AwaitFacingAction(CombatActionKind.Strike, strikeSequence);
            float acceptedAt = Time.time;
            for (int frame = 0; frame < 24 && Game.ActionPhase != CombatPhase.Recovery; frame++) yield return null;
            Assert.AreEqual(CombatActionKind.Strike, Game.ActionKind);
            Assert.AreEqual(CombatPhase.Recovery, Game.ActionPhase);
            Assert.AreEqual(3, Game.CurrentActionTiming.Startup, "Revision 8: the unarmed strike winds up three ticks.");
            Assert.AreEqual(Game.CurrentActionTiming.Startup + Game.CurrentActionTiming.Active + 1, Game.ActionTick,
                "Unarmed recovery opens immediately after the single impact tick.");
            // Combat v2 holds the committed direction for the whole action, recovery included (HoldTargetFacing); the old
            // 0.45-second hold is legacy only. So the dodge must be the thing that releases it: right before the tap the hero
            // still faces the strike's target ahead, which is not the dodge's east.
            Vector3 strikeFacing = CoreAttackFacing();
            Assert.Greater(Vector3.Dot(hero.forward, strikeFacing), .99f, "In recovery the hero still holds the strike's direction.");
            Assert.Less(Vector3.Dot(strikeFacing, Vector3.right), .5f, "The strike faces the target ahead, away from the dodge's east.");
            long beforeX = Game.PlayerXmm;
            int staminaBefore = Game.Stamina;
            RouteFacingControl(ArenaHudControl.Dodge);
            yield return AwaitFacingAction(CombatActionKind.Dodge, strikeSequence + 1);
            Assert.Greater(Game.PlayerXmm, beforeX, "The accepted dodge actually moves east through the Core.");
            Assert.AreEqual(staminaBefore - Game.DodgeStaminaCost, Game.Stamina);
            Debug.Log("COMBAT_FACING_DODGE elapsed=" + (Time.time - acceptedAt) + " eastAlignment=" +
                Vector3.Dot(hero.forward, Vector3.right));
            Assert.Greater(Vector3.Dot(hero.forward, Vector3.right), .99f, "A cancelled attack must not hold the dodge's visual facing.");
        }
    }
}
