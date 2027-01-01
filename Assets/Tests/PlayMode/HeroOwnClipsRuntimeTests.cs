using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
            // Where the private hero is provisioned the capture bank is too: without it "no foreign capture" would prove nothing.
            Assert.NotNull(Resources.Load<TextAsset>("ARE/Hcap/index"), "The HCAP capture bank is provisioned beside the private hero");
            Time.captureDeltaTime = 1f / 30;
            for (int i = 0; i < 4; i++) yield return null;
            var queue = (Queue<PendingSkillIntent>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
            var shown = new HashSet<string>();
            int foreign = 0;
            string foreignClip = null;

            void Observe()
            {
                var projection = rig.GetComponent<HcapHeroProjection>();
                if (projection != null && projection.SampledClip != null) { foreign++; foreignClip = projection.SampledClip; }
                // A state counts only while it plays a real clip of the hero's own controller, not by its name alone.
                var clips = rig.GetCurrentAnimatorClipInfo(0);
                foreach (var state in new[] { "Melee", "Guard", "Dodge" })
                    if (rig.GetCurrentAnimatorStateInfo(0).IsName(state) && clips.Length > 0 && clips[0].clip != null && clips[0].clip.length > 0f)
                        shown.Add(state + ":" + clips[0].clip.name);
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
            foreach (var state in new[] { "Melee", "Guard", "Dodge" })
                Assert.IsTrue(shown.Any(s => s.StartsWith(state + ":")), state + " plays a clip of the hero's own controller: " + string.Join(", ", shown));

            // Positive control: with the projection switched on, the same strike does sample a capture, so the zero above is
            // the switch at work and not a missing bank or binding.
            HcapHeroProjection.Enabled = true;
            for (int i = 0; i < 20; i++) yield return null;
            foreign = 0;
            queue.Enqueue(0);
            for (int i = 0; i < 45; i++) { yield return null; Observe(); }
            Assert.Greater(foreign, 2, "With the projection on, the strike samples a capture (control)");
            Time.captureDeltaTime = 0f;
        }
    }
}
