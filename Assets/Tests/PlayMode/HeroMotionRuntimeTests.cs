using System.Collections;
using System.Collections.Generic;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// What the player sees of the hero, measured on his skeleton while the real runtime runs its frames (owner's TikTok
    /// stream of Play 1.0.3, 2026-12-11: rigid hero, gliding in one pose, sinking into the floor while fighting). Standing he
    /// breathes (idle), walking his legs swing, three strikes in a row play the combo's stages, and his feet stay on the
    /// ground through strikes and the dodge. Needs the private hero; without it the test is ignored.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        private sealed class HeroBones
        {
            public Animator Rig; public Transform Root, Hips, LeftFoot, RightFoot, RightHand, Head;
            public float LowestFootBelowGround, LowestHipsAboveGround = float.MaxValue;
            public string Worst = "", WorstHips = "";
            public void Ground(string phase)
            {
                float ground = Root.position.y - 1.05f;
                float foot = Mathf.Min(LeftFoot.position.y, RightFoot.position.y) - ground;
                float hips = Hips.position.y - ground;
                if (-foot > LowestFootBelowGround) { LowestFootBelowGround = -foot; Worst = phase + " feet " + foot.ToString("F2"); }
                // A forward roll curls the body (hips about 0.3 m); there 0.2 m is the floor's limit, elsewhere 0.35 m.
                if (phase == "dodge") hips += .15f;
                if (hips < LowestHipsAboveGround) { LowestHipsAboveGround = hips; WorstHips = phase + (Rig.GetComponent<HcapHeroProjection>()?.SampledClip ?? ""); }
            }
        }

        private HeroBones HeroSkeleton()
        {
            var animators = (Animator[])typeof(ArenaRuntime).GetField("_heroMeleeAnimations", Flags).GetValue(_runtime);
            Assert.Greater(animators.Length, 0, "The hero has his animated figure (EntryHero), not the capsule");
            var rig = animators[0];
            Assert.IsTrue(rig.isHuman, "The hero's figure is a humanoid rig");
            var b = new HeroBones { Rig = rig, Root = Find("Wanderer").transform, Hips = rig.GetBoneTransform(HumanBodyBones.Hips),
                LeftFoot = rig.GetBoneTransform(HumanBodyBones.LeftFoot), RightFoot = rig.GetBoneTransform(HumanBodyBones.RightFoot),
                RightHand = rig.GetBoneTransform(HumanBodyBones.RightHand), Head = rig.GetBoneTransform(HumanBodyBones.Head) };
            Assert.IsNotNull(b.Hips); Assert.IsNotNull(b.LeftFoot); Assert.IsNotNull(b.RightFoot); Assert.IsNotNull(b.RightHand);
            return b;
        }

        private void ScriptMove(long x, long z) => _runtime.ScriptMove(x == 0 && z == 0 ? ((long x, long z)?)null : (x, z));

        [UnityTest, Timeout(600000), Category("PrivateArt")]
        public IEnumerator HeroBreathesWalksStrikesHisComboAndStaysOnTheGround()
        {
            if (Resources.Load<GameObject>("ARE/Visuals/EntryHero") == null) Assert.Ignore("Requires the private hero (Resources/ARE/Visuals/EntryHero)");
            var hero = HeroSkeleton();
            var failures = new List<string>();
            void Expect(bool ok, string what) { if (!ok) failures.Add(what); }
            ArrangeCryptKill(); // an empty crypt: nobody interrupts the measured moves
            _runtime.enabled = true;
            try
            {
                for (int i = 0; i < 20; i++) yield return null;

                // Standing: the idle breathes, so the head is not frozen.
                Quaternion headStart = hero.Head.localRotation; float headTurn = 0f;
                for (float t = 0; t < 2f; t += Time.deltaTime)
                {
                    headTurn = Mathf.Max(headTurn, Quaternion.Angle(headStart, hero.Head.localRotation)); hero.Ground("idle");
                    yield return null;
                }
                Expect(headTurn > .5f, "Standing, the hero breathes (idle): head turned only " + headTurn.ToString("F2") + " deg");

                // Walking: the legs swing, the feet change places front to back several times.
                long startX = Game.PlayerXmm, startZ = Game.PlayerZmm;
                ScriptMove(0, 10000);
                int swaps = 0; float last = 0f; float handTravel = 0f; Vector3 handBefore = hero.Root.InverseTransformPoint(hero.RightHand.position);
                for (float t = 0; t < 2.5f; t += Time.deltaTime)
                {
                    float lead = hero.Root.InverseTransformPoint(hero.LeftFoot.position).z - hero.Root.InverseTransformPoint(hero.RightFoot.position).z;
                    if (Mathf.Abs(lead) > .08f) { if (last != 0f && Mathf.Sign(lead) != Mathf.Sign(last)) swaps++; last = lead; }
                    var hand = hero.Root.InverseTransformPoint(hero.RightHand.position); handTravel = Mathf.Max(handTravel, Vector3.Distance(hand, handBefore));
                    hero.Ground("walk");
                    yield return null;
                }
                ScriptMove(0, 0);
                long walked = System.Math.Abs(Game.PlayerZmm - startZ) + System.Math.Abs(Game.PlayerXmm - startX);
                Assert.Greater(walked, 1500, "The Core moved the hero (the test walks for real)");
                Expect(swaps >= 3, "Walking, the feet swap front and back: only " + swaps + " swaps");
                for (int i = 0; i < 30; i++) yield return null;

                // The combo: the player taps the strike again and again (every 0.35 s, as on a phone); the taps chain the weapon's
                // stages instead of being dropped while the previous swing is still running.
                var queue = (Queue<int>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
                var seen = new HashSet<string>(); float strikeReach = 0f;
                Vector3 handStart = hero.Root.InverseTransformPoint(hero.RightHand.position);
                float nextTap = 0f;
                for (float t = 0; t < 3.2f; t += Time.deltaTime)
                {
                    if (t >= nextTap) { queue.Enqueue(0); nextTap += .35f; }
                    var projection = hero.Rig.GetComponent<HcapHeroProjection>();
                    if (projection != null && projection.SampledClip != null) seen.Add(projection.SampledClip);
                    strikeReach = Mathf.Max(strikeReach, Vector3.Distance(hero.Root.InverseTransformPoint(hero.RightHand.position), handStart));
                    hero.Ground("combo");
                    yield return null;
                }
                Expect(strikeReach > .35f, "A strike swings the sword hand: only " + strikeReach.ToString("F2") + " m");
                Expect(seen.Count >= 3, "Tapping strike for 3 s plays at least three combo stages, seen: " + string.Join(", ", seen));

                // The dodge rolls and gets up again.
                for (int i = 0; i < 30; i++) yield return null;
                Assert.IsTrue(Game.StartDodge(0, 10000), "The Core accepts the dodge");
                for (float t = 0; t < 1.2f; t += Time.deltaTime) { hero.Ground("dodge"); yield return null; }

                Expect(hero.LowestFootBelowGround < .12f, "The feet never sink into the floor: worst " + hero.Worst);
                Expect(hero.LowestHipsAboveGround > .35f, "The hips never go down into the floor: lowest " + hero.LowestHipsAboveGround.ToString("F2") + " m in " + hero.WorstHips);
                Assert.IsEmpty(failures, string.Join(" | ", failures));
            }
            finally { ScriptMove(0, 0); _runtime.enabled = false; }
        }
    }
}
