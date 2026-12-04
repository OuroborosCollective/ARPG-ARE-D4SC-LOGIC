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
        [UnityTest,Timeout(300000)]
        public IEnumerator HcapAcceptedStrikeSamplesPrivateHero()
        {
            if (Resources.Load<TextAsset>("ARE/Hcap/index") == null && string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("HCAP_REQUIRE_BANK")))
                Assert.Ignore("Private EntryHero bank is absent from this checkout.");
            var rig=Find("Wanderer").GetComponentInChildren<Animator>();
            Assert.NotNull(rig);
            var hand=rig.GetBoneTransform(HumanBodyBones.RightHand);
            var queue=(Queue<int>)typeof(ArenaRuntime).GetField("_pendingSkills",Flags).GetValue(_runtime);
            foreach (var m in Game.Monsters) { m.Xmm=25000; m.Zmm=25000; m.AttackCooldownTicks=99999; }
            Time.captureDeltaTime=1f/10;
            for(int i=0;i<4;i++) yield return null;
            var projection=rig.GetComponent<HcapHeroProjection>();
            Assert.NotNull(projection,"Importer and private bank are active on the game's humanoid.");
            int before=projection.SampleCount;
            Quaternion rest=hand.localRotation;
            float turn=0; bool named=false;
            queue.Enqueue(0);
            ulong sequence=Game.ActionSequence;
            for(int i=0;i<15;i++)
            {
                yield return null;
                if(projection.SampledClip=="straight_sword__attack_01")
                {
                    named=true; turn=Mathf.Max(turn,Quaternion.Angle(rest,hand.localRotation));
                }
            }
            Assert.Greater(Game.ActionSequence,sequence);
            Assert.IsTrue(named);
            var importedClip = Resources.Load<AnimationClip>("ARE/Hcap/straight_sword__attack_01");
            Assert.NotNull(importedClip, "The imported HCAP clip must survive a fresh Editor process.");
            Assert.IsFalse(importedClip.legacy, "Unity 6.6 cannot persist the generated HCAP legacy clip artifact.");
            Assert.AreEqual(.9f, importedClip.length, .0001f);
            Assert.Greater(projection.SampleCount,before+2);
            Assert.Greater(turn,3f);
            Debug.Log("HCAP_GAMEPLAY samples="+(projection.SampleCount-before)+" wristDegrees="+turn+" sequence="+Game.ActionSequence);
        }

        [UnityTest,Timeout(300000)]
        public IEnumerator HcapEquippedGreatswordAndDodgeSampleTheNewBank()
        {
            if (Resources.Load<TextAsset>("ARE/Hcap/index") == null && string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("HCAP_REQUIRE_BANK")))
                Assert.Ignore("Private EntryHero bank is absent from this checkout.");
            var progression = Game.Progression;
            progression.Equipment.Enable(progression);
            var twoHandedSword = OwnWeapon(progression, definition => definition.Family == WeaponFamily.Sword && definition.TwoHanded);
            Assert.IsTrue(Game.TryEquipWeapon(twoHandedSword.KillOrdinal));
            foreach (var monster in Game.Monsters)
            {
                monster.Xmm = 25000;
                monster.Zmm = 25000;
                monster.AttackCooldownTicks = 99999;
            }

            var rig = Find("Wanderer").GetComponentInChildren<Animator>();
            Assert.IsNotNull(rig);
            var skills = (Queue<int>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
            Time.captureDeltaTime = 1f / 10;
            for (int frame = 0; frame < 5; frame++) yield return null;
            var projection = rig.GetComponent<HcapHeroProjection>();
            Assert.IsNotNull(projection);
            Assert.IsFalse(rig.applyRootMotion);

            ulong action = Game.ActionSequence;
            int greatswordSamples = 0;
            skills.Enqueue(0);
            for (int frame = 0; frame < 20; frame++)
            {
                yield return null;
                if (projection.SampledClip == "greatsword__attack_01") greatswordSamples++;
            }
            Assert.Greater(Game.ActionSequence, action);
            Assert.Greater(greatswordSamples, 2);
            var greatswordClip = Resources.Load<AnimationClip>("ARE/Hcap/greatsword__attack_01");
            Assert.AreEqual(40f / 30, greatswordClip.length, .0001f);

            action = Game.ActionSequence;
            int dodgeSamples = 0;
            typeof(ArenaRuntime).GetField("_pendingDodge", Flags).SetValue(_runtime, true);
            for (int frame = 0; frame < 15; frame++)
            {
                yield return null;
                if (projection.SampledClip == "dodge_forward") dodgeSamples++;
            }
            Assert.Greater(Game.ActionSequence, action);
            Assert.Greater(dodgeSamples, 2);
            Debug.Log("HCAP_GAMEPLAY greatswordSamples=" + greatswordSamples + " dodgeSamples=" + dodgeSamples);
        }
    }
}
