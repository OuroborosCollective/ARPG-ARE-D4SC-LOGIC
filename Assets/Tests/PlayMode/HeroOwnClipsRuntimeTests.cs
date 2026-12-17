using System.Collections;
using System.Collections.Generic;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        /// <summary>
        /// Owner 2026-12-17 (Play 1.0.12/1.0.13 on tablet and phone): the hero stood stiff and floated in his strikes, guard
        /// and dodge. The HCAP captures of another skeleton were laid over his own humanoid clips without retargeting. Until a
        /// retargeted version passes the owner's look (option C), these actions show the hero's own animator clips only.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator StrikeGuardAndDodgeShowTheHerosOwnClipsWithoutForeignCaptures()
        {
            RequirePrivateArt("EntryHero", "Hero"); // GitHub's Unity run has no private hero and no EntryMelee clips
            foreach (var m in Game.Monsters) { m.Xmm = 25000; m.Zmm = 25000; m.AttackCooldownTicks = 99999; }
            var rig = Find("Wanderer").GetComponentInChildren<Animator>();
            Assert.NotNull(rig, "The hero has his humanoid animator");
            Time.captureDeltaTime = 1f / 30;
            for (int i = 0; i < 4; i++) yield return null;
            var queue = (Queue<int>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
            var shown = new HashSet<string>();
            int foreign = 0;
            string foreignClip = null;

            void Observe()
            {
                var projection = rig.GetComponent<HcapHeroProjection>();
                if (projection != null && projection.SampledClip != null) { foreign++; foreignClip = projection.SampledClip; }
                foreach (var state in new[] { "Melee", "Guard", "Dodge" })
                    if (rig.GetCurrentAnimatorStateInfo(0).IsName(state) || rig.GetNextAnimatorStateInfo(0).IsName(state)) shown.Add(state);
            }

            ulong before = Game.ActionSequence;
            queue.Enqueue(0);
            for (int i = 0; i < 45; i++) { yield return null; Observe(); }
            Assert.Greater(Game.ActionSequence, before, "The strike was accepted through the real input path");

            _runtime.ScriptGuard(true);
            try { for (int i = 0; i < 45; i++) { yield return null; Observe(); } }
            finally { _runtime.ScriptGuard(false); }
            for (int i = 0; i < 10; i++) yield return null;

            before = Game.ActionSequence;
            typeof(ArenaRuntime).GetField("_pendingDodge", Flags).SetValue(_runtime, true);
            for (int i = 0; i < 30; i++) { yield return null; Observe(); }
            Assert.Greater(Game.ActionSequence, before, "The dodge was accepted through the real input path");

            Assert.AreEqual(0, foreign, "No foreign capture is laid over the hero; last sampled: " + foreignClip);
            CollectionAssert.IsSupersetOf(shown, new[] { "Melee", "Guard", "Dodge" },
                "The hero's own clips play: " + string.Join(", ", shown));
            Time.captureDeltaTime = 0f;
        }
    }
}
