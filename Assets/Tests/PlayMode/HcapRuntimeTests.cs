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
        [UnityTest, Timeout(360000)]
        public IEnumerator HcapAdditionalWeaponFamiliesFollowFourAcceptedPrimaryStrikes()
        {
            var index = Resources.Load<TextAsset>("ARE/Hcap/index");
            if (index == null && string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("HCAP_REQUIRE_BANK")))
                Assert.Ignore("Requires the private EntryHero clip bank.");
            Assert.NotNull(index, "The required original EntryHero index must be imported.");
            Assert.IsTrue(Game.CombatV2);
            var rig = Find("Wanderer").GetComponentInChildren<Animator>();
            Assert.NotNull(rig);
            var hand = rig.GetBoneTransform(HumanBodyBones.RightHand);
            Assert.NotNull(hand);
            foreach (var monster in Game.Monsters)
            {
                // Position only: retain the canonical roster's HP and loot/save contracts.
                monster.Xmm = 25000;
                monster.Zmm = 25000;
                monster.AttackCooldownTicks = 99999;
            }
            Time.captureDeltaTime = 1f / 30;
            var queue = (Queue<int>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
            var profiles = new[]
            {
                (WeaponFamily.Dagger, false, "dagger"), (WeaponFamily.Axe, false, "axe"),
                (WeaponFamily.Mace, false, "hammer"), (WeaponFamily.Mace, true, "great_hammer"),
                (WeaponFamily.Spear, true, "spear"), (WeaponFamily.Staff, true, "staff")
            };
            foreach (var profile in profiles)
            {
                for (int frame = 0; frame < 150 &&
                    (Game.ActionKind != CombatActionKind.None || Game.Stamina < Game.MaxStamina || Game.Cooldowns[0] > 0); frame++)
                    yield return null;
                Assert.AreEqual(CombatActionKind.None, Game.ActionKind, "The previous action must finish normally.");
                Assert.AreEqual(Game.MaxStamina, Game.Stamina, "Stamina recovers through real Core ticks.");
                var receipt = OwnImportedChainWeapon(Game.Progression, profile.Item1, profile.Item2);
                Assert.IsTrue(Game.TryEquipWeapon(receipt.KillOrdinal));
                Assert.IsNull(Game.Progression.Equipment.Shield, "This clip bank has no new shield combinations.");
                for (int stroke = 1; stroke <= 4; stroke++)
                {
                    string expected = profile.Item3 + "__attack_0" + stroke;
                    Assert.NotNull(Resources.Load<AnimationClip>("ARE/Hcap/" + expected), expected + " is a real imported clip");
                }
                for (int frame = 0; frame < 4; frame++) yield return null;
                var projection = rig.GetComponent<HcapHeroProjection>();
                Assert.NotNull(projection);
                for (int stroke = 1; stroke <= 4; stroke++)
                {
                    ulong accepted = Game.ActionSequence + 1;
                    string expected = profile.Item3 + "__attack_0" + stroke;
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
                            break; // the next tap is consumed by the real runtime recovery buffer
                        }
                    }
                    Assert.IsTrue(reachedWindow, expected + " reached its legal follow-up window");
                    Assert.AreEqual(accepted, Game.ActionSequence, expected + " was accepted exactly once");
                    Assert.Greater(samples, 2, expected + " was actually sampled");
                    Assert.Greater(maxRotation, 3f, expected + " moves the equipped wrist");
                    Debug.Log("HCAP_PRIMARY_CHAIN clip=" + expected + " sequence=" + accepted +
                        " samples=" + samples + " wristDegrees=" + maxRotation);
                }
            }
        }

        private LootItem OwnImportedChainWeapon(CharacterProgression progression, WeaponFamily family, bool twoHanded)
        {
            progression.Equipment.Enable(progression);
            var generate = typeof(LootCatalog).GetMethod("Generate", Flags);
            var collect = typeof(CharacterProgression).GetMethod("CollectItem", Flags);
            for (ulong seed = 1; seed <= 20000; seed++)
            {
                var receipt = (LootItem)generate.Invoke(LootCatalog.Version3,
                    new object[] { seed, System.Numerics.BigInteger.One, 1UL, 3, 3, progression.LifetimeKills + 1 });
                var weapon = progression.Equipment.ForItem(receipt);
                if (weapon == null || weapon.Definition.Family != family || weapon.Definition.TwoHanded != twoHanded) continue;
                progression.RecordKill();
                Assert.IsTrue((bool)collect.Invoke(progression, new object[] { receipt }), "The actual loot receipt must validate.");
                return receipt;
            }
            Assert.Fail("No catalog weapon for imported chain " + family + "/" + twoHanded);
            return null;
        }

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
