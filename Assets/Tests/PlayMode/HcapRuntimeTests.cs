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
        [UnityTest, Timeout(180000)]
        public IEnumerator HcapHasteShortensAcceptedPrimaryAndHeavyRecovery()
        {
            HcapHeroProjection.Enabled = true; // the dormant captures stay tested for the retargeted version (owner 12-17, C)
            var index = Resources.Load<TextAsset>("ARE/Hcap/index");
            if (index == null && string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("HCAP_REQUIRE_BANK")))
                Assert.Ignore("Requires the private EntryHero clip bank.");
            Assert.NotNull(index, "The required original EntryHero index must be imported.");
            Assert.IsTrue(Game.CombatV2);
            var receipt = OwnHasteRecoveryWeapon(Game.Progression);
            Assert.IsTrue(Game.TryEquipWeapon(receipt.KillOrdinal));
            Assert.IsNull(Game.Progression.Equipment.Shield);
            Assert.IsTrue(CharacterProgression.TryLoad(Game.Progression.SaveString(), out var saved));
            Assert.AreEqual(Game.Progression.Equipment.Bonus(WeaponAffix.Haste), saved.Equipment.Bonus(WeaponAffix.Haste),
                "The real equipped receipt must survive the canonical save validator.");
            Assert.AreEqual(Game.Progression.SaveString(), saved.SaveString());

            var rig = Find("Wanderer").GetComponentInChildren<Animator>();
            Assert.NotNull(rig);
            var hand = rig.GetBoneTransform(HumanBodyBones.RightHand);
            Assert.NotNull(hand);
            foreach (var monster in Game.Monsters)
            {
                // Test arrangement only: keep every canonical HP value and observe real missed-strike impacts.
                monster.Xmm = 25000;
                monster.Zmm = 25000;
                monster.AttackCooldownTicks = 99999;
            }
            Time.captureDeltaTime = 1f / 30;
            var queue = (Queue<PendingSkillIntent>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
            string[] clips = { "great_hammer__attack_01", "great_hammer__attack_02", "great_hammer__attack_04" };
            foreach (string clip in clips)
                Assert.NotNull(Resources.Load<AnimationClip>("ARE/Hcap/" + clip), clip + " is an original imported clip");
            for (int frame = 0; frame < 4; frame++) yield return null;
            var projection = rig.GetComponent<HcapHeroProjection>();
            Assert.NotNull(projection);
            ulong firstSequence = Game.ActionSequence;
            ulong primaryStarted = 0;
            for (int action = 0; action < 3; action++)
            {
                bool heavy = action == 2;
                if (heavy)
                {
                    for (int frame = 0; frame < 120 &&
                        (Game.ActionKind != CombatActionKind.None || Game.Stamina < Game.MaxStamina); frame++)
                        yield return null;
                    Assert.AreEqual(CombatActionKind.None, Game.ActionKind, "The second primary finishes through normal Core ticks.");
                    Assert.AreEqual(Game.MaxStamina, Game.Stamina, "No test reset supplies the heavy attack's stamina.");
                }
                int slot = heavy ? 1 : 0;
                var kind = heavy ? CombatActionKind.HeavyStrike : CombatActionKind.Strike;
                // Revision 8 with the two-handed cost of 24 (2026-12-16) and Haste 2038: primary 7/1/6 -> 7/1/5 for 24, heavy
                // 11/1/8 -> 11/1/7 for 36 (Wolfram).
                int startup = heavy ? 11 : 7, recovery = heavy ? 7 : 5, staminaCost = heavy ? 36 : 24;
                int staminaBefore = Game.Stamina, focusBefore = Game.Resource;
                ulong accepted = Game.ActionSequence + 1, started = 0;
                Quaternion poseBefore = hand.rotation;
                float maxRotation = 0f;
                int samples = 0;
                bool observed = false, completed = false;
                var impactTicks = new HashSet<ulong>();
                queue.Enqueue(slot);
                for (int frame = 0; frame < 100; frame++)
                {
                    yield return null;
                    if (Game.ActionSequence != accepted) continue;
                    if (!observed && Game.ActionKind == kind)
                    {
                        observed = true;
                        Assert.AreEqual(1, Game.ActionTick, "Observe acceptance before any stamina regeneration tick.");
                        started = Game.CurrentTick - (ulong)Game.ActionTick;
                        var timing = Game.CurrentActionTiming;
                        Assert.AreEqual(startup, timing.Startup, "Haste does not shorten the telegraph.");
                        Assert.AreEqual(1, timing.Active, "Haste keeps the original single impact tick.");
                        Assert.AreEqual(recovery, timing.Recovery, "Haste shortens only recovery, with the heavy base built first.");
                        Assert.AreEqual(staminaCost, timing.Stamina);
                        if (action != 1)
                            Assert.AreEqual(staminaBefore - staminaCost, Game.Stamina, "Acceptance pays the unchanged cost once.");
                        Assert.AreEqual(focusBefore - SkillCatalog.Get(slot).FocusCost, Game.Resource);
                        if (action == 0) primaryStarted = started;
                        if (action == 1)
                            Assert.AreEqual(13UL, started - primaryStarted,
                                "The real recovery buffer accepts the next R1 after the shortened full action, not after its cooldown alone.");
                    }
                    if (!observed) continue;
                    if (Game.Impacts.Count > 0)
                    {
                        Assert.AreEqual(1, Game.Impacts.Count);
                        Assert.AreEqual(slot, Game.Impacts[0].Slot);
                        Assert.IsFalse(Game.Impacts[0].HasTarget, "This declared fixture observes a real swing into empty space.");
                        Assert.AreEqual(started + (ulong)startup + 1, Game.CurrentTick, "The unchanged Core impact tick owns the result.");
                        impactTicks.Add(Game.CurrentTick);
                    }
                    if (Game.ActionKind == kind && projection.SampledClip == clips[action])
                    {
                        samples++;
                        maxRotation = Mathf.Max(maxRotation, Quaternion.Angle(poseBefore, hand.rotation));
                    }
                    if (heavy && Game.ActionKind == CombatActionKind.None)
                    {
                        Assert.AreEqual(19UL, Game.CurrentTick - started, "Heavy completes its shortened action without a test reset.");
                        completed = true;
                        break;
                    }
                    if (!heavy && Game.ActionKind == kind && Game.ActionPhase == CombatPhase.Recovery &&
                        Game.ActionTick == Game.CurrentActionTiming.Total - 1)
                    {
                        completed = true;
                        break; // the following R1 enters the actual queue in the last recovery tick
                    }
                }
                Assert.IsTrue(observed, clips[action] + " was accepted through the real input queue");
                Assert.IsTrue(completed, clips[action] + " reached its expected end/window");
                Assert.AreEqual(accepted, Game.ActionSequence);
                Assert.AreEqual(1, impactTicks.Count, "Render frames must not duplicate the one actual Core impact.");
                Assert.Greater(samples, 2, clips[action] + " was actually sampled");
                Assert.Greater(maxRotation, 3f, clips[action] + " moves the equipped wrist");
                Debug.Log("HCAP_HASTE clip=" + clips[action] + " sequence=" + accepted + " startTick=" + started +
                    " startup=" + startup + " recovery=" + recovery + " impacts=" + impactTicks.Count +
                    " samples=" + samples + " wristDegrees=" + maxRotation);
            }
            Assert.AreEqual(firstSequence + 3, Game.ActionSequence, "Two primaries and one heavy were accepted exactly once each.");
            Assert.AreEqual(0, queue.Count);
        }

        // Four weapon families with four strokes each: natively 358.9 s and 363 s on 2026-12-16 against a 360 s limit (the
        // software-rendered VPS, not the game); 600 s as the suite's other scene tests.
        [UnityTest, Timeout(600000)]
        public IEnumerator HcapAdditionalWeaponFamiliesFollowFourAcceptedPrimaryStrikes()
        {
            HcapHeroProjection.Enabled = true; // the dormant captures stay tested for the retargeted version (owner 12-17, C)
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
            var queue = (Queue<PendingSkillIntent>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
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
            HcapHeroProjection.Enabled = true; // the dormant captures stay tested for the retargeted version (owner 12-17, C)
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
            var queue = (Queue<PendingSkillIntent>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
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
            HcapHeroProjection.Enabled = true; // the dormant captures stay tested for the retargeted version (owner 12-17, C)
            if (Resources.Load<TextAsset>("ARE/Hcap/index") == null && string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("HCAP_REQUIRE_BANK")))
                Assert.Ignore("Private EntryHero bank is absent from this checkout.");
            var rig=Find("Wanderer").GetComponentInChildren<Animator>();
            Assert.NotNull(rig);
            var hand=rig.GetBoneTransform(HumanBodyBones.RightHand);
            var queue=(Queue<PendingSkillIntent>)typeof(ArenaRuntime).GetField("_pendingSkills",Flags).GetValue(_runtime);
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
            var importedClip = Resources.Load<AnimationClip>("ARE/Hcap/straight_sword__attack_01");
            Assert.NotNull(importedClip, "The imported HCAP clip must survive a fresh Editor process.");
            Assert.IsFalse(importedClip.legacy, "Unity 6.6 cannot persist the generated HCAP legacy clip artifact.");
            Assert.AreEqual(.9f, importedClip.length, .0001f);
            Assert.Greater(projection.SampleCount,before+2);
            Assert.Greater(turn,3f);
            Debug.Log("HCAP_GAMEPLAY samples="+(projection.SampleCount-before)+" wristDegrees="+turn+" sequence="+Game.ActionSequence);
        }

        [UnityTest,Timeout(120000)]
        public IEnumerator HcapDodgeSamplesTheNewBank()
        {
            HcapHeroProjection.Enabled = true; // the dormant captures stay tested for the retargeted version (owner 12-17, C)
            if (Resources.Load<TextAsset>("ARE/Hcap/index") == null && string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("HCAP_REQUIRE_BANK")))
                Assert.Ignore("Private EntryHero bank is absent from this checkout.");
            foreach (var m in Game.Monsters) { m.Xmm=25000; m.Zmm=25000; m.AttackCooldownTicks=99999; }
            var rig=Find("Wanderer").GetComponentInChildren<Animator>();
            Assert.NotNull(rig);
            Time.captureDeltaTime=1f/10;
            for(int i=0;i<5;i++) yield return null;
            var projection=rig.GetComponent<HcapHeroProjection>();
            Assert.NotNull(projection,"Importer and private bank are active on the game's humanoid.");
            Assert.IsFalse(rig.applyRootMotion,"The Core owns the dodge displacement; the clip must not move the rig.");
            ulong action=Game.ActionSequence;
            int dodgeSamples=0;
            // Without a direction the Core steps back; with the armor banks (#326) that is the light armor's backstep.
            string expected=Resources.Load<AnimationClip>("ARE/Hcap/armor_light__backstep")!=null?"armor_light__backstep":"dodge_forward";
            typeof(ArenaRuntime).GetField("_pendingDodge",Flags).SetValue(_runtime,true);
            for(int i=0;i<15;i++)
            {
                yield return null;
                if(projection.SampledClip==expected) dodgeSamples++;
            }
            Assert.Greater(Game.ActionSequence,action,"The dodge was accepted through the real input path.");
            Assert.Greater(dodgeSamples,2,expected+" was actually sampled");
            Debug.Log("HCAP_GAMEPLAY dodgeSamples="+dodgeSamples);
        }


        // Owner 2026-12-12 (#326): every weapon has its own flow, blocking and dodging included.
        private HcapHeroProjection RequireArmouryClips(string clip, out Animator rig)
        {
            rig = null;
            if (Resources.Load<AnimationClip>("ARE/Hcap/" + clip) == null &&
                string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("HCAP_REQUIRE_BANK")))
                Assert.Ignore("Requires the private block and dodge clips of the HCAP library.");
            foreach (var m in Game.Monsters) { m.Xmm = 25000; m.Zmm = 25000; m.AttackCooldownTicks = 99999; }
            rig = Find("Wanderer").GetComponentInChildren<Animator>();
            Assert.NotNull(rig);
            return rig.GetComponent<HcapHeroProjection>();
        }

        private IEnumerator CollectGuardClips(HcapHeroProjection projection, List<string> seen)
        {
            _runtime.ScriptGuard(true);
            try
            {
                for (int i = 0; i < 60; i++)
                {
                    yield return null;
                    string clip = projection.SampledClip;
                    if (Game.GuardHeld && clip != null && (seen.Count == 0 || seen[seen.Count - 1] != clip)) seen.Add(clip);
                }
            }
            finally { _runtime.ScriptGuard(false); }
            for (int i = 0; i < 10; i++) yield return null;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator HcapGuardShowsTheBlockOfTheEquippedGrip()
        {
            HcapHeroProjection.Enabled = true; // the dormant captures stay tested for the retargeted version (owner 12-17, C)
            var projection = RequireArmouryClips("one_handed__block_start", out var rig);
            Time.captureDeltaTime = 1f / 30;
            for (int i = 0; i < 4; i++) yield return null;
            projection = projection ?? rig.GetComponent<HcapHeroProjection>();
            Assert.NotNull(projection, "Importer and private bank are active on the game's humanoid.");

            var seen = new List<string>();
            yield return CollectGuardClips(projection, seen);
            CollectionAssert.AreEqual(new[] { "one_handed__block_start", "one_handed__block_hold" }, seen,
                "The starter sword raises its one-handed guard and holds it: " + string.Join(", ", seen));

            var claim = typeof(WeaponEquipment).GetMethod("ClaimRegionalRelic", Flags);
            claim.Invoke(Game.Progression.Equipment, new object[] { Game.Progression, RegionalRelic.M_Wehrsaebel });
            Assert.IsTrue(Game.TrySetRegionalRelicEquipped(RegionalRelic.M_Wehrsaebel, true));
            Assert.IsTrue(Game.Progression.Equipment.Weapon.Definition.TwoHanded, "The Wehrsaebel is two-handed");
            for (int i = 0; i < 4; i++) yield return null;
            seen.Clear();
            yield return CollectGuardClips(projection, seen);
            CollectionAssert.AreEqual(new[] { "two_handed__block_start", "two_handed__block_hold" }, seen,
                "A two-handed weapon guards with its own block: " + string.Join(", ", seen));
        }

        private IEnumerator DodgeAndCollect(HcapHeroProjection projection, long x, long z, HashSet<string> seen)
        {
            ScriptMove(x, z);
            try
            {
                yield return null;
                ulong action = Game.ActionSequence;
                typeof(ArenaRuntime).GetField("_pendingDodge", Flags).SetValue(_runtime, true);
                for (int i = 0; i < 15; i++)
                {
                    yield return null;
                    if (Game.ActionKind == CombatActionKind.Dodge && projection.SampledClip != null) seen.Add(projection.SampledClip);
                }
                Assert.Greater(Game.ActionSequence, action, "The dodge was accepted through the real input path.");
            }
            finally { ScriptMove(0, 0); }
            for (int i = 0; i < 10; i++) yield return null;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator HcapDodgeFollowsTheArmorLoadAndItsDirection()
        {
            HcapHeroProjection.Enabled = true; // the dormant captures stay tested for the retargeted version (owner 12-17, C)
            var projection = RequireArmouryClips("armor_light__backstep", out var rig);
            Time.captureDeltaTime = 1f / 10;
            for (int i = 0; i < 5; i++) yield return null;
            projection = projection ?? rig.GetComponent<HcapHeroProjection>();
            Assert.NotNull(projection);
            Assert.Less(Game.Progression.Armor.ProtectionBp, 1200, "The new hero wears light armor at most");

            var seen = new HashSet<string>();
            yield return DodgeAndCollect(projection, 0, 0, seen);
            CollectionAssert.AreEquivalent(new[] { "armor_light__backstep" }, seen, "No direction: the light backstep");
            seen.Clear();
            yield return DodgeAndCollect(projection, 0, 10000, seen);
            CollectionAssert.AreEquivalent(new[] { "armor_light__dodge_forward" }, seen, "With a direction: the light roll");

            for (int i = 0; i < ArmorCatalog.Count; i++)
            {
                var piece = ArmorCatalog.Get(i);
                if (piece.Material != ArmorMaterial.Plate) continue;
                Game.Progression.Armor.Grant(piece); Assert.IsTrue(Game.Progression.Armor.Wear(piece));
            }
            Assert.GreaterOrEqual(Game.Progression.Armor.ProtectionBp, 3600, "Full plate is the overloaded load");
            seen.Clear();
            yield return DodgeAndCollect(projection, 0, 10000, seen);
            CollectionAssert.AreEquivalent(new[] { "armor_overloaded__dodge_forward" }, seen, "Full plate rolls its own way");
        }
    }
}
