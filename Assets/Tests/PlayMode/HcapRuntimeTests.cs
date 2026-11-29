using System.Collections;
using System.Collections.Generic;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest, Timeout(120000)]
        public IEnumerator HcapGreatswordFollowsFourAcceptedStrikes()
        {
            if (Resources.Load<TextAsset>("ARE/Hcap/index") == null &&
                string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("HCAP_REQUIRE_BANK")))
                Assert.Ignore("Requires the private EntryHero clip bank.");

            var rig = Find("Wanderer").GetComponentInChildren<Animator>();
            Assert.NotNull(rig);
            var hand = rig.GetBoneTransform(HumanBodyBones.RightHand);
            Assert.NotNull(hand);
            Time.captureDeltaTime = 1f / 30;
            foreach (var monster in Game.Monsters)
            {
                monster.Xmm = 25000;
                monster.Zmm = 25000;
                monster.AttackCooldownTicks = 99999;
            }
            var claim = typeof(WeaponEquipment).GetMethod("ClaimRegionalRelic", Flags);
            claim.Invoke(Game.Progression.Equipment, new object[] { Game.Progression, RegionalRelic.M_Wehrsaebel });
            Assert.IsTrue(Game.TrySetRegionalRelicEquipped(RegionalRelic.M_Wehrsaebel, true));
            for (int i = 0; i < 4; i++) yield return null;
            var projection = rig.GetComponent<HcapHeroProjection>();
            Assert.NotNull(projection);
            var queue = (Queue<int>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
            for (int stroke = 1; stroke <= 4; stroke++)
            {
                ulong accepted = Game.ActionSequence + 1;
                string expected = "greatsword__attack_0" + stroke;
                Quaternion start = hand.rotation;
                float maxRotation = 0f;
                int samples = 0;
                bool reachedWindow = false;
                queue.Enqueue(0);
                for (int frame = 0; frame < 75; frame++)
                {
                    yield return null;
                    if (Game.ActionSequence != accepted || Game.ActionKind != CombatActionKind.Strike) continue;
                    if (projection.SampledClip == expected)
                    {
                        samples++;
                        maxRotation = Mathf.Max(maxRotation, Quaternion.Angle(start, hand.rotation));
                    }
                    if (Game.ActionPhase == CombatPhase.Recovery && Game.ActionTick == Game.CurrentActionTiming.Total - 1)
                    {
                        reachedWindow = true;
                        break; // next press goes through the real recovery input window
                    }
                }
                Assert.IsTrue(reachedWindow, expected + " reached the follow-up input window");
                Assert.AreEqual(accepted, Game.ActionSequence);
                Assert.Greater(samples, 2, expected);
                Assert.Greater(maxRotation, 3f, expected + " moves the equipped wrist");
            }
        }

        [UnityTest,Timeout(120000)]
        public IEnumerator HcapAcceptedStrikeSamplesPrivateHero()
        {
            if (Resources.Load<TextAsset>("ARE/Hcap/index") == null && string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("HCAP_REQUIRE_BANK")))
                Assert.Ignore("Private EntryHero bank is absent from this checkout.");
            var rig=Find("Wanderer").GetComponentInChildren<Animator>();
            Assert.NotNull(rig);
            var hand=rig.GetBoneTransform(HumanBodyBones.RightHand);
            var queue=(Queue<int>)typeof(ArenaRuntime).GetField("_pendingSkills",Flags).GetValue(_runtime);
            foreach (var m in Game.Monsters) { m.Xmm=25000; m.Zmm=25000; m.AttackCooldownTicks=99999; }
            Time.captureDeltaTime=1f/30;
            for(int i=0;i<4;i++) yield return null;
            var projection=rig.GetComponent<HcapHeroProjection>();
            Assert.NotNull(projection,"Importer and private bank are active on the game's humanoid.");
            int before=projection.SampleCount;
            Quaternion rest=hand.localRotation;
            float turn=0; bool named=false;
            queue.Enqueue(0);
            ulong sequence=Game.ActionSequence;
            for(int i=0;i<45;i++)
            {
                yield return null;
                if(projection.SampledClip=="straight_sword__attack_01")
                {
                    named=true; turn=Mathf.Max(turn,Quaternion.Angle(rest,hand.localRotation));
                }
            }
            Assert.Greater(Game.ActionSequence,sequence);
            Assert.IsTrue(named);
            Assert.Greater(projection.SampleCount,before+2);
            Assert.Greater(turn,3f);
            Debug.Log("HCAP_GAMEPLAY samples="+(projection.SampleCount-before)+" wristDegrees="+turn+" sequence="+Game.ActionSequence);
        }
    }
}
