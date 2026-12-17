using System.Collections;
using System.Linq;
using System.Reflection;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// Combat sounds from the owner's weapon pack (Sword Sound Effects - Combat &amp; Foley, 2026-12-17). The slow, heavy
    /// tempo of revision 8 is played by rolling late through an announced blow, so the announcement must be heard, and
    /// every answer of the hero (roll, block, broken guard, a blow rolled through) and every broken stance must sound.
    /// The atmosphere records the keys it asks for even without the private clips, so these checks also run in CI.
    /// </summary>
    [Category("Presentation")]
    public sealed class AtmosphereCombatSoundTests
    {
        private GameObject _host;
        private AshenAtmosphere _audio;

        [SetUp]
        public void Create()
        {
            _host = new GameObject("Combat_Sound_Check");
            _audio = _host.AddComponent<AshenAtmosphere>();
            _audio.Initialize(_host.transform);
        }

        [TearDown]
        public void Remove() { Object.Destroy(_host); }

        /// <summary>A combat-v2 world whose creatures stand far away and hold their blows, like the Core tests' V2World.</summary>
        private static ArenaSimulation Arena()
        {
            var p = new CharacterProgression();
            p.UseCombatV2();
            var w = new ArenaSimulation(31, p);
            Assert.IsTrue(w.CombatV2, "fixture fights by combat v2");
            Assert.IsNotEmpty(w.Monsters, "fixture has creatures");
            foreach (var m in w.Monsters) { m.Xmm = 20000; m.Zmm = 20000; m.AttackCooldownTicks = 100000; }
            return w;
        }

        private bool Asked(string prefix) => _audio.RequestedEffects.Any(k => k.StartsWith(prefix, System.StringComparison.Ordinal));

        private static void Blow(ArenaSimulation w, int amount, long fromX, long fromZ) =>
            typeof(ArenaSimulation).GetMethod("ReceiveBlowFrom", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(w, new object[] { amount, fromX, fromZ });

        [UnityTest]
        public IEnumerator AnAnnouncedBlowAtTheHeroIsHeardButOneAtTheCompanionIsNot()
        {
            var w = Arena();
            var m = w.Monsters[0];
            m.Xmm = w.PlayerXmm + 2000; m.Zmm = w.PlayerZmm;
            var before = CombatSnapshot.Of(w);
            m.BossWindupTicks = 7; m.WindupAtCompanion = true;
            _audio.ObserveCombat(w, before);
            Assert.IsFalse(Asked("windup_"), "a blow announced at the companion is not the hero's cue");
            m.BossWindupTicks = 0; m.WindupAtCompanion = false;
            _audio.ObserveCombat(w, CombatSnapshot.Of(w));
            m.BossWindupTicks = 7;
            _audio.ObserveCombat(w, CombatSnapshot.Of(w));
            Assert.IsTrue(Asked("windup_"), "the blow announced at the hero sounds when it starts (" + string.Join(",", _audio.RequestedEffects) + ")");
            int heard = _audio.RequestedEffects.Count(k => k.StartsWith("windup_", System.StringComparison.Ordinal));
            m.BossWindupTicks = 6;
            _audio.ObserveCombat(w, CombatSnapshot.Of(w));
            Assert.AreEqual(heard, _audio.RequestedEffects.Count(k => k.StartsWith("windup_", System.StringComparison.Ordinal)),
                "one announcement sounds once, not on every warning tick");
            yield return null;
        }

        /// <summary>Review 2026-12-17: the road bear's swipes at the hunter and the Rattler's strike at a point far from the
        /// hero are not the hero's cue, and a bear or Rattler that is not among the region's creatures is never heard.</summary>
        [UnityTest]
        public IEnumerator OnlyBlowsAimedAtTheHeroAreHisCue()
        {
            var w = Arena();
            var bear = w.Progression.Road.Bear;
            bear.MaxHealth = bear.Health = 6500;
            bear.Xmm = w.PlayerXmm + 3000; bear.Zmm = w.PlayerZmm;
            bear.BossWindupTicks = 8;
            _audio.ObserveCombat(w, CombatSnapshot.Of(w));
            Assert.IsFalse(Asked("windup_"), "a bear that is not among the region's creatures is not heard");

            w.Monsters.Add(bear);
            bear.BossWindupTicks = 0;
            _audio.ObserveCombat(w, CombatSnapshot.Of(w));
            var strikePlayer = typeof(HunterEncounter).GetProperty("StrikePlayer");
            strikePlayer.SetValue(w.Progression.Road, false);
            bear.BossWindupTicks = 8;
            _audio.ObserveCombat(w, CombatSnapshot.Of(w));
            Assert.IsFalse(Asked("windup_"), "the bear's swipe at the hunter is not the hero's cue");
            bear.BossWindupTicks = 0;
            _audio.ObserveCombat(w, CombatSnapshot.Of(w));
            strikePlayer.SetValue(w.Progression.Road, true);
            bear.BossWindupTicks = 8;
            _audio.ObserveCombat(w, CombatSnapshot.Of(w));
            Assert.IsTrue(Asked("windup_"), "the bear's swipe at the hero is his cue");

            var den = Arena();
            var rattler = den.Progression.Rattler.Creature;
            rattler.MaxHealth = rattler.Health = 5200;
            rattler.Xmm = den.PlayerXmm + 3000; rattler.Zmm = den.PlayerZmm;
            den.Monsters.Add(rattler);
            var strikeX = typeof(RattlerEncounter).GetProperty("StrikeX");
            var strikeZ = typeof(RattlerEncounter).GetProperty("StrikeZ");
            var quiet = new GameObject("Den_Sound_Check").AddComponent<AshenAtmosphere>();
            try
            {
                quiet.Initialize(quiet.transform);
                strikeX.SetValue(den.Progression.Rattler, den.PlayerXmm + 12000L); strikeZ.SetValue(den.Progression.Rattler, den.PlayerZmm);
                rattler.BossWindupTicks = 10;
                quiet.ObserveCombat(den, CombatSnapshot.Of(den));
                Assert.IsFalse(quiet.RequestedEffects.Any(k => k.StartsWith("windup_", System.StringComparison.Ordinal)),
                    "the Rattler striking a point far from the hero is not his cue");
                rattler.BossWindupTicks = 0;
                quiet.ObserveCombat(den, CombatSnapshot.Of(den));
                strikeX.SetValue(den.Progression.Rattler, den.PlayerXmm); strikeZ.SetValue(den.Progression.Rattler, den.PlayerZmm);
                rattler.BossWindupTicks = 10;
                quiet.ObserveCombat(den, CombatSnapshot.Of(den));
                Assert.IsTrue(quiet.RequestedEffects.Any(k => k.StartsWith("windup_", System.StringComparison.Ordinal)),
                    "the Rattler striking where the hero stands is his cue");
            }
            finally { Object.Destroy(quiet.gameObject); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator ARollABlockAndABlowRolledThroughEachSound()
        {
            var w = Arena();
            // The runtime's order (review 2026-12-17): the pending roll is accepted before the snapshot, then the step.
            Assert.IsTrue(w.StartDodge(10000, 0), "the Core accepts the roll");
            var before = CombatSnapshot.Of(w);
            w.Step();
            _audio.ObserveCombat(w, before);
            Assert.IsTrue(Asked("roll_"), "the roll sounds when it starts");
            before = CombatSnapshot.Of(w);
            w.Step();
            _audio.ObserveCombat(w, before);
            Assert.AreEqual(1, _audio.RequestedEffects.Count(k => k.StartsWith("roll_", System.StringComparison.Ordinal)), "one roll sounds once");

            // Inside the roll's untouchable ticks a blow passes through: the whoosh of the blow is heard.
            before = CombatSnapshot.Of(w);
            Blow(w, 200, w.PlayerXmm + 1500, w.PlayerZmm);
            Assert.Greater(w.DodgedAttacks, before.Dodged, "fixture: the blow was rolled through");
            _audio.ObserveCombat(w, before);
            Assert.IsTrue(Asked("swing_heavy_"), "a blow rolled through rushes past");

            var g = Arena();
            g.SetGuard(true);
            for (int i = 0; i < 4 && !g.GuardRaised; i++) g.Step();
            Assert.IsTrue(g.GuardRaised, "fixture: the guard is up");
            before = CombatSnapshot.Of(g);
            Blow(g, 60, g.PlayerXmm, g.PlayerZmm + 1500);
            Assert.Greater(g.BlockedAttacks, before.Blocked, "fixture: the blow was blocked");
            Assert.IsNull(g.Progression.Equipment.Shield, "fixture: no shield");
            _audio.ObserveCombat(g, before);
            Assert.IsTrue(Asked("block_weapon_"), "a blade block clangs on the blade");
            Assert.IsFalse(Asked("hit_shield_"), "without a shield no shield is heard");

            // With a shield the blow lands on it (the Core tests' equipment fixture: a receipt per kill, then equipped).
            var p = new CharacterProgression();
            p.UseCombatV2();
            var sword = Give(p, WeaponFamily.Sword, false);
            var shield = Give(p, WeaponFamily.Shield, null);
            var s = new ArenaSimulation(12, p, 1, LootCatalog.Version1);
            foreach (var m in s.Monsters) { m.Xmm = 20000; m.Zmm = 20000; m.AttackCooldownTicks = 100000; }
            Assert.IsTrue(s.TryEquipWeapon(sword.KillOrdinal) && s.TryEquipWeapon(shield.KillOrdinal) && p.Equipment.Shield != null, "fixture: sword and shield");
            var held = new GameObject("Shield_Sound_Check").AddComponent<AshenAtmosphere>();
            try
            {
                held.Initialize(held.transform);
                s.SetGuard(true); s.Step(); s.Step();
                before = CombatSnapshot.Of(s);
                Blow(s, 100, s.PlayerXmm + 1000, s.PlayerZmm + 1500);
                Assert.Greater(s.BlockedAttacks, before.Blocked, "fixture: the shield took the blow");
                held.ObserveCombat(s, before);
                Assert.IsTrue(held.RequestedEffects.Any(k => k.StartsWith("hit_shield_", System.StringComparison.Ordinal)), "a blow on the shield is heard on the shield");
                Assert.IsFalse(held.RequestedEffects.Any(k => k.StartsWith("block_weapon_", System.StringComparison.Ordinal)), "not on the blade");
            }
            finally { Object.Destroy(held.gameObject); }
            yield return null;
        }

        /// <summary>The Core tests' equipment fixture: the first loot receipt of a family, collected for a kill.</summary>
        private static LootItem Give(CharacterProgression p, WeaponFamily family, bool? twoHanded)
        {
            if (!p.Equipment.Active) p.Equipment.Enable(p);
            var generate = typeof(LootCatalog).GetMethod("Generate", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var collect = typeof(CharacterProgression).GetMethod("CollectItem", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            for (ulong seed = 0; seed < 10000; seed++)
            {
                var item = (LootItem)generate.Invoke(LootCatalog.Version1, new object[] { seed, System.Numerics.BigInteger.One, 1UL, 1, 0, p.LifetimeKills + 1 });
                var gear = item == null ? null : p.Equipment.ForItem(item);
                if (gear == null || gear.Definition.Family != family || (twoHanded.HasValue && gear.Definition.TwoHanded != twoHanded.Value)) continue;
                p.RecordKill();
                Assert.IsTrue((bool)collect.Invoke(p, new object[] { item }), "fixture: the receipt is collected");
                return item;
            }
            Assert.Fail("fixture: no " + family + " receipt");
            return null;
        }

        [UnityTest]
        public IEnumerator ABrokenGuardClashes()
        {
            var w = Arena();
            w.SetGuard(true);
            for (int i = 0; i < 4 && !w.GuardRaised; i++) w.Step();
            for (int i = 0; i < 200 && w.Stamina > 0; i++) w.Step();
            Assert.IsTrue(w.GuardRaised && w.Stamina == 0, "fixture: the guard was held until the stamina ran out");
            var before = CombatSnapshot.Of(w);
            Blow(w, 400, w.PlayerXmm, w.PlayerZmm + 1500);
            Assert.Greater(w.GuardBreaks, before.Broken, "fixture: the blow broke the guard");
            Assert.AreEqual(before.Blocked, w.BlockedAttacks, "fixture: a break is no block");
            _audio.ObserveCombat(w, before);
            Assert.IsTrue(Asked("clash_heavy_"), "a guard broken by the blow clashes");
            yield return null;
        }

        /// <summary>Review 2026-12-17: a guard lowered on the tick a blow lands is no break and does not clash.</summary>
        [UnityTest]
        public IEnumerator ALoweredGuardHitIsNoClash()
        {
            var w = Arena();
            w.SetGuard(true);
            for (int i = 0; i < 4 && !w.GuardRaised; i++) w.Step();
            Assert.IsTrue(w.GuardRaised, "fixture: the guard is up");
            var before = CombatSnapshot.Of(w);
            w.SetGuard(false);
            w.Step();
            Assert.IsFalse(w.GuardRaised, "fixture: the guard went down in the step");
            int health = w.PlayerHealth;
            Blow(w, 200, w.PlayerXmm, w.PlayerZmm + 1500);
            Assert.Less(w.PlayerHealth, health, "fixture: the blow hit the unguarded hero");
            _audio.ObserveCombat(w, before);
            Assert.IsFalse(Asked("clash_heavy_"), "a lowered guard is no broken guard");
            yield return null;
        }

        [UnityTest]
        public IEnumerator AReelingAndAFallingCreatureSound()
        {
            var w = Arena();
            var m = w.Monsters[0];
            m.Xmm = w.PlayerXmm + 2000; m.Zmm = w.PlayerZmm;
            var staggered = typeof(MonsterState).GetProperty("Staggered");
            var knocked = typeof(MonsterState).GetProperty("KnockedDown");
            _audio.ObserveCombat(w, CombatSnapshot.Of(w));
            staggered.SetValue(m, true);
            _audio.ObserveCombat(w, CombatSnapshot.Of(w));
            Assert.IsTrue(Asked("deflect_"), "a broken stance glances off");
            knocked.SetValue(m, true);
            _audio.ObserveCombat(w, CombatSnapshot.Of(w));
            Assert.IsTrue(Asked("drop_"), "a creature knocked down falls with its weapon");
            yield return null;
        }

        [Test]
        public void EveryWeaponSwingsByItsWeightAndHitsByItsTarget()
        {
            // Each family and grip as its own definition: the catalog does not carry every one-handed family.
            WeaponDefinition Find(WeaponFamily family, bool twoHanded) =>
                (WeaponDefinition)typeof(WeaponDefinition).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic)[0]
                    .Invoke(new object[] { "qa." + family + (twoHanded ? ".2h" : ".1h"), "QA " + family, "qa", family, 10, 5, 1500L, twoHanded, null, "Weapons/", null });
            Assert.AreEqual("swing", AshenAtmosphere.SwingSound(null, 0), "bare hands keep the existing swing");
            Assert.AreEqual("swing_sword_", AshenAtmosphere.SwingSound(Find(WeaponFamily.Sword, false), 0), "swords keep their own pack (2026-11-26)");
            Assert.AreEqual("slash_heavy_", AshenAtmosphere.SwingSound(Find(WeaponFamily.Sword, false), 1), "a sword's heavy strike slashes");
            Assert.AreEqual("swing_light_", AshenAtmosphere.SwingSound(Find(WeaponFamily.Dagger, false), 0));
            Assert.AreEqual("swing_medium_", AshenAtmosphere.SwingSound(Find(WeaponFamily.Axe, false), 0));
            Assert.AreEqual("swing_medium_", AshenAtmosphere.SwingSound(Find(WeaponFamily.Mace, false), 0));
            Assert.AreEqual("swing_heavy_", AshenAtmosphere.SwingSound(Find(WeaponFamily.Mace, true), 0), "a two-handed mace swings heavy");
            Assert.AreEqual("swing_heavy_", AshenAtmosphere.SwingSound(Find(WeaponFamily.Axe, false), 1), "every heavy strike swings heavy");
            Assert.AreEqual("swing", AshenAtmosphere.SwingSound(Find(WeaponFamily.Bow, true), 0), "the bow keeps its own sound");

            var ghoul = new MonsterState { Kind = 0 };
            var knight = new MonsterState { Kind = 1 };
            var shield = new MonsterState { Kind = 0, Role = MonsterRole.Shield };
            var axe = Find(WeaponFamily.Axe, false);
            Assert.AreEqual("hit_flesh_", AshenAtmosphere.ImpactSound(axe, ghoul));
            Assert.AreEqual("hit_armor_", AshenAtmosphere.ImpactSound(axe, knight));
            Assert.AreEqual("hit_armor_", AshenAtmosphere.ImpactSound(axe, shield));
            Assert.AreEqual("impact_sword_", AshenAtmosphere.ImpactSound(Find(WeaponFamily.Sword, false), knight), "swords keep their hit");
            Assert.AreEqual("impact", AshenAtmosphere.ImpactSound(null, ghoul), "bare hands keep the existing hit");
        }

        [Test, Category("PrivateArt")]
        public void ThePackIsInTheReviewedLibrary()
        {
            // Gate only on the library itself (review 2026-12-17): a provisioned library without the pack is a failure.
            var library = Resources.Load<AtmosphereLibrary>("AshenAtmosphere");
            if (library == null && string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("ARE_REQUIRE_PRIVATE_ART")))
                Assert.Ignore("Requires the private audio library AshenAtmosphere.");
            Assert.IsNotNull(library, "The weapon pack must be in the reviewed private audio library.");
            foreach (string key in new[] { "windup", "roll", "block_weapon", "hit_shield", "clash_heavy", "swing_heavy", "swing_medium",
                         "swing_light", "slash_heavy", "deflect", "drop", "hit_flesh", "hit_armor" })
                for (int i = 0; i < 4; i++)
                    Assert.IsNotNull(library.Find(key + "_" + i), key + "_" + i + " is a reviewed clip");
        }
    }
}
