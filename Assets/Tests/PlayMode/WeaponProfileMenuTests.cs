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
    public sealed partial class EntryJourneyRuntimeTests
    {
        private LootItem OwnWeapon(CharacterProgression p, System.Func<WeaponDefinition, bool> wanted)
        {
            var generate = typeof(LootCatalog).GetMethod("Generate", Flags);
            var collect = typeof(CharacterProgression).GetMethod("CollectItem", Flags);
            for (ulong seed = 0; seed < 20000; seed++)
            {
                var receipt = (LootItem)generate.Invoke(LootCatalog.Version1, new object[] { seed, System.Numerics.BigInteger.One, 1UL, 1, 0, p.LifetimeKills + 1 });
                var item = p.Equipment.ForItem(receipt);
                if (item == null || !wanted(item.Definition)) continue;
                p.RecordKill();
                Assert.IsTrue((bool)collect.Invoke(p, new object[] { receipt }));
                return receipt;
            }
            Assert.Fail("No matching weapon could be generated");
            return null;
        }

        /// <summary>Declared equipment fixture from the real revision-3 loot roll, shared with the Core Haste test.</summary>
        private LootItem OwnHasteRecoveryWeapon(CharacterProgression p)
        {
            Assert.AreEqual(System.Numerics.BigInteger.Zero, p.LifetimeKills, "The pinned receipt belongs to the first kill.");
            Assert.AreEqual(System.Numerics.BigInteger.Zero,
                typeof(CharacterProgression).GetProperty("LootOrdinal", Flags).GetValue(p));
            p.Equipment.Enable(p);
            var receipt = (LootItem)typeof(LootCatalog).GetMethod("Generate", Flags).Invoke(LootCatalog.Version3,
                new object[] { 2456UL, System.Numerics.BigInteger.One, 1UL, 3, 3, System.Numerics.BigInteger.One });
            Assert.NotNull(receipt);
            Assert.AreEqual(ItemRarity.Legendary, receipt.Rarity);
            Assert.AreEqual(System.Numerics.BigInteger.One, receipt.KillOrdinal);
            var item = p.Equipment.ForItem(receipt);
            Assert.NotNull(item);
            Assert.AreEqual("glut.12", item.Definition.Id);
            Assert.AreEqual(2038, item.Bonus(WeaponAffix.Haste));
            p.RecordKill();
            Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("CollectItem", Flags).Invoke(p, new object[] { receipt }),
                "The canonical collector accepts the generated receipt; no affix or stat is injected.");
            return receipt;
        }

        private IEnumerator CaptureMenu(string name, int width, int height)
        {
            string directory = System.Environment.GetEnvironmentVariable("ARE_ENTRY_EVIDENCE_DIR");
            if (string.IsNullOrEmpty(directory)) yield break;
            ArenaRuntime.HudScreenOverride = new Vector2(width, height);
            _runtime.OpenMenu(_runtime.MenuTab);
            yield return null;
            var camera = (Camera)typeof(ArenaRuntime).GetField("_camera", Flags).GetValue(_runtime);
            var canvases = _runtime.GetComponentsInChildren<Canvas>();
            var target = new RenderTexture(width, height, 24);
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previous = camera.targetTexture; var active = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = camera; c.planeDistance = camera.nearClipPlane + 0.05f; }
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0); pixels.Apply();
                System.IO.Directory.CreateDirectory(directory);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(directory, name), pixels.EncodeToPNG());
            }
            finally
            {
                foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceOverlay; c.worldCamera = null; }
                camera.targetTexture = previous; RenderTexture.active = active;
                Object.Destroy(pixels); target.Release(); Object.Destroy(target);
                ArenaRuntime.HudScreenOverride = null;
                _runtime.OpenMenu(_runtime.MenuTab);
            }
        }

        [UnityTest]
        public IEnumerator CombatV2ValuesUseHasteRecoveryForTempoAndDps()
        {
            _runtime.enabled = false;
            var p = Game.Progression;
            Assert.IsTrue(Game.CombatV2);
            var receipt = OwnHasteRecoveryWeapon(p);
            Assert.IsTrue(Game.TryEquipWeapon(receipt.KillOrdinal));
            Assert.AreEqual(4, Game.AttackCooldown(0), "The receipt shortens the separate cooldown to four ticks.");
            Assert.IsTrue(CharacterProgression.TryLoad(p.SaveString(), out var loaded));
            Assert.AreEqual(p.Equipment.Bonus(WeaponAffix.Haste), loaded.Equipment.Bonus(WeaponAffix.Haste));
            string save = p.SaveString();
            Assert.AreEqual(save, loaded.SaveString(), "The equipped receipt round-trips byte for byte.");
            ulong hash = Game.ComputeWorldHash();

            _runtime.OpenMenu(ValuesTab());
            yield return null;
            // Mace 2H, combat revision 8 (slow, heavy tempo): 7/1 plus ceil(6 * (10000 - Haste) / 10000) = 5 recovery ticks = 13.
            Assert.AreEqual(13, CombatV2Rules.Primary(p.Equipment.Weapon.Definition, p.GearBonus(WeaponAffix.Haste)).Total,
                "Revision 8 pins the Haste mace's accepted primary at thirteen ticks.");
            Assert.AreEqual("0,76/s", MenuText("StatValue_Tempo").text,
                "Combat v2 must show the thirteen-tick accepted-primary interval, not its four-tick cooldown.");
            Assert.AreEqual(ExpectedHasteFixtureDps(p, 13).ToString(), MenuText("StatValue_Dps").text);
            StringAssert.Contains("0,76 Schläge/s", TapValue("Dps"));
            string tempo = TapValue("Tempo");
            StringAssert.Contains("13 Ticks (1,3 s)", tempo);
            StringAssert.Contains("0,76 Schläge pro Sekunde", tempo);
            Assert.AreEqual(save, p.SaveString(), "Inspecting the new timing neither equips gear nor changes the save.");
            Assert.AreEqual(hash, Game.ComputeWorldHash());
            yield return CaptureMenu("ui-menu-werte-haste.png", 1920, 1080);
            _runtime.CloseMenu();
        }

        [UnityTest]
        public IEnumerator LegacyValuesKeepHasteCooldownTempoAndDps()
        {
            _runtime.enabled = false;
            var p = CharacterProgression.CreateEntryProfile();
            var receipt = OwnHasteRecoveryWeapon(p);
            typeof(ArenaRuntime).GetMethod("InstallNewRun", Flags).Invoke(_runtime,
                new object[] { new ArenaSimulation(71, p, 1, LootCatalog.Version1, NativeJourneyMaps), "Kampfversion 1" });
            Assert.IsFalse(Game.CombatV2, "Create the actual legacy profile rather than mutating a v2 world backwards.");
            Assert.IsTrue(Game.TryEquipWeapon(receipt.KillOrdinal));
            Assert.AreEqual(4, Game.AttackCooldown(0));
            Assert.IsTrue(CharacterProgression.TryLoad(p.SaveString(), out var loaded));
            Assert.AreEqual(1, loaded.CombatVersion);
            Assert.AreEqual(p.Equipment.Bonus(WeaponAffix.Haste), loaded.Equipment.Bonus(WeaponAffix.Haste));
            string save = p.SaveString();
            Assert.AreEqual(save, loaded.SaveString(), "The same receipt is valid in the retained legacy profile.");
            ulong hash = Game.ComputeWorldHash();

            _runtime.OpenMenu(ValuesTab());
            yield return null;
            Assert.AreEqual("2,5/s", MenuText("StatValue_Tempo").text, "Legacy instant strikes retain their Haste-adjusted cooldown.");
            Assert.AreEqual(ExpectedHasteFixtureDps(p, 4).ToString(), MenuText("StatValue_Dps").text);
            StringAssert.Contains("2,5 Schläge/s", TapValue("Dps"));
            string tempo = TapValue("Tempo");
            StringAssert.Contains("4 Ticks", tempo);
            StringAssert.Contains("2,5 Schläge pro Sekunde", tempo);
            Assert.AreEqual(save, p.SaveString());
            Assert.AreEqual(hash, Game.ComputeWorldHash());
            yield return CaptureMenu("ui-menu-werte-haste-legacy.png", 1920, 1080);
            _runtime.CloseMenu();
        }

        private static long ExpectedHasteFixtureDps(CharacterProgression p, int acceptedInterval)
        {
            var stats = new CombatStats(p, 0);
            int power = SkillCatalog.Get(0).PowerBp;
            long normal = CombatRules.PreviewDamage(stats, power, 0, false);
            long crit = CombatRules.PreviewDamage(stats, power, 0, true);
            long mean = (normal * (10000 - stats.CritChanceBp) + crit * stats.CritChanceBp) / 10000L;
            return mean * p.WeaponAccuracyBp / 10000L * 10L / acceptedInterval;
        }

        /// <summary>Combat v2 projects active guard and shield stamina savings alongside the existing weapon profiles.</summary>
        [UnityTest]
        public IEnumerator ValuesTabShowsShieldBlockBowAccuracyAndWeaponProfile()
        {
            _runtime.enabled = false;
            var p = Game.Progression;
            Assert.IsTrue(Game.CombatV2, "A new entry uses the active guard rules");
            p.Equipment.Enable(p);
            var sword = OwnWeapon(p, d => d.Family == WeaponFamily.Sword && !d.TwoHanded);
            var shield = OwnWeapon(p, d => d.Family == WeaponFamily.Shield);
            var bow = OwnWeapon(p, d => d.Family == WeaponFamily.Bow);
            Assert.IsTrue(Game.TryEquipWeapon(sword.KillOrdinal) && Game.TryEquipWeapon(shield.KillOrdinal));
            Assert.IsFalse(Game.TryEquipWeapon(bow.KillOrdinal), "With a shield only one-handed weapons can be equipped");

            var record = typeof(WeaponMasteryState).GetMethod("Record", BindingFlags.Instance | BindingFlags.NonPublic);
            record.Invoke(p.WeaponMastery, new object[] { WeaponFamily.Sword, WeaponMasteryRules.ExperienceForLevel(12) });
            record.Invoke(p.WeaponMastery, new object[] { WeaponFamily.Shield, WeaponMasteryRules.ExperienceForLevel(20) });
            record.Invoke(p.WeaponMastery, new object[] { WeaponFamily.Bow, WeaponMasteryRules.ExperienceForLevel(8) });
            _runtime.OpenMenu(ArenaRuntime.MenuSkills);
            yield return null;
            Assert.AreEqual("Stufe 20 / 99", MenuText("Level_Shield").text);
            StringAssert.Contains("Trefferkosten −5 %", MenuText("Detail_Shield").text, "Shield level 20 reduces hit stamina costs before integer rounding");
            StringAssert.DoesNotContain("Block je Stufe", MenuText("Intro").text, "Combat v2 has no passive block-chance training bonus");
            StringAssert.Contains("Treffsicherheit 70 %", MenuText("Detail_Bow").text, "60 % + 8 x 1.25 %");
            StringAssert.Contains("+2 Wertepunkte", MenuText("Detail_Sword").text, "Sword level 12 grants two points");

            _runtime.OpenMenu(ValuesTab());
            yield return null;
            StringAssert.Contains("Einhandschwert", MenuText("CombatHead").text);
            Assert.AreEqual("86 %", MenuText("StatValue_Move").text, "98 % sword minus 12 points for the shield");
            Assert.AreEqual("Aktiv", MenuText("StatValue_Block").text);
            string guard = TapValue("Block");
            StringAssert.Contains("120°", guard);
            StringAssert.Contains("Front", guard);
            StringAssert.Contains("Ausdauer", guard);
            StringAssert.Contains("50 %", guard, "A broken guard lets half the blow through before armor");
            StringAssert.Contains("nur Einhandwaffen", guard);
            StringAssert.Contains("7 aus Waffenkünsten", TapValue("Points"), "sword 2 + shield 4 + bow 1, none spent");
            yield return CaptureMenu("ui-menu-werte-ausgeruestet.png", 1920, 1080);
            yield return CaptureMenu("ui-menu-werte-ausgeruestet-phone.png", 2400, 1080);

            Assert.IsTrue(Game.TryUnequipWeapon(true) && Game.TryEquipWeapon(bow.KillOrdinal));
            _runtime.OpenMenu(ValuesTab());
            yield return null;
            StringAssert.Contains("Bogen", MenuText("CombatHead").text);
            Assert.AreEqual("70 %", MenuText("StatValue_Hit").text);
            Assert.AreEqual("22 % ×1,5", MenuText("StatValue_Crit").text);
            Assert.AreEqual("Parade", MenuText("StatValue_Block").text);
            string parry = TapValue("Block");
            StringAssert.Contains("90°", parry);
            StringAssert.Contains("Ausdauer", parry);
            StringAssert.Contains("30 %", parry, "Weapon parry leaves chip damage before armor");
            StringAssert.Contains("50 %", parry);
            yield return CaptureMenu("ui-menu-werte-bogen.png", 1920, 1080);
            _runtime.CloseMenu();
        }

        [UnityTest]
        public IEnumerator CombatV2ValuesNameUnlearnedWundschlussInsteadOfFreeGuardHealing()
        {
            _runtime.enabled = false;
            var p = Game.Progression;
            Assert.IsTrue(Game.CombatV2);
            Assert.IsFalse(p.Healing.Learned);
            int health = Game.PlayerHealth;
            Assert.IsFalse(Game.ActivateSkill(2).Activated, "The old free heal is unavailable in combat v2");
            Assert.AreEqual(health, Game.PlayerHealth);
            string save = p.SaveString();
            ulong hash = Game.ComputeWorldHash();

            _runtime.OpenMenu(ValuesTab());
            yield return null;
            Assert.AreEqual("Nicht erlernt", MenuText("StatValue_Healing").text);
            string healing = TapValue("Healing");
            StringAssert.Contains("Wundschluss", healing);
            StringAssert.Contains("Orsel", healing);
            StringAssert.DoesNotContain("Schutz heilt", healing);
            string resolve = TapValue("Resolve");
            StringAssert.Contains("Wundschluss", resolve);
            StringAssert.Contains("+10 je Punkt", resolve);
            StringAssert.DoesNotContain("Schutz", resolve);
            Assert.AreEqual(save, p.SaveString(), "Inspecting unavailable healing grants neither the lesson nor items");
            Assert.AreEqual(hash, Game.ComputeWorldHash());
            _runtime.CloseMenu();
        }

        /// <summary>
        /// Prepared earlier-story fixture, using the existing real runtime installer. Orsel's payment, lesson and item
        /// grants below execute through the production Core; neither the healing state nor its UI is substituted.
        /// </summary>
        private CharacterProgression InstallLearnedWundschlussMenuFixture()
        {
            _runtime.enabled = false;
            var p = CharacterProgression.CreateEntryProfile();
            Assert.IsTrue(p.UseCombatV2());
            p.Social.EnableForge();
            p.Equipment.Enable(p);
            for (int i = 0; i < 3; i++)
                typeof(CharacterProgression).GetMethod("DiscoverHungerClue", Flags).Invoke(p, null);
            typeof(CharacterProgression).GetMethod("TravelHunger", Flags).Invoke(p, new object[] { 4, false });
            typeof(ArenaRuntime).GetMethod("InstallNewRun", Flags).Invoke(_runtime,
                new object[] { new ArenaSimulation(71, p, 1, LootCatalog.Version1, NativeJourneyMaps), "Heilwerte an der Mühle" });
            MoveStory(0, -2000);
            MoveStory(-4000, -2000);
            MoveStory(-4000, HealingRules.OrselMillZmm);
            MoveStory(HealingRules.OrselMillXmm + 900, HealingRules.OrselMillZmm);
            Assert.IsTrue(Game.OrselInReach);
            var provisions = p.Social.Provisions;
            Assert.IsTrue(Game.HelpOrsel(HealingCoursePath.Supplies).Accepted);
            Assert.AreEqual(provisions - HealingRules.SupplyRations, p.Social.Provisions);
            Assert.IsTrue(Game.LearnWundschluss().Accepted);
            Assert.IsTrue(p.Healing.Learned);
            Assert.IsTrue(p.Equipment.IsRegionalRelicEquipped(RegionalRelic.M_Heilerstab));
            return p;
        }

        [UnityTest]
        public IEnumerator CombatV2ValuesRequireAStaffAfterLearningWundschluss()
        {
            var p = InstallLearnedWundschlussMenuFixture();
            Assert.IsTrue(Game.TryUnequipWeapon());
            Assert.IsNull(p.Equipment.Weapon);
            StringAssert.Contains("Stab", Game.WundschlussBlocker(out _, out _));
            string save = p.SaveString();
            ulong hash = Game.ComputeWorldHash();

            _runtime.OpenMenu(ValuesTab());
            yield return null;
            Assert.AreEqual("Stab fehlt", MenuText("StatValue_Healing").text);
            string healing = TapValue("Healing");
            StringAssert.Contains("Wundschluss", healing);
            StringAssert.Contains("Stab", healing);
            StringAssert.DoesNotContain("Schutz heilt", healing);
            StringAssert.Contains("Wundschluss", TapValue("Resolve"));
            Assert.AreEqual(save, p.SaveString(), "A detail tap cannot silently re-equip the lesson's staff");
            Assert.AreEqual(hash, Game.ComputeWorldHash());
            _runtime.CloseMenu();
        }

        [UnityTest]
        public IEnumerator CombatV2ValuesPreviewWundschlussWithStaffAndEffectiveArmor()
        {
            var p = InstallLearnedWundschlussMenuFixture();
            // A declared training fixture supplies one real stat point; the Core spends it on Resolve.
            typeof(WeaponMasteryState).GetMethod("Record", Flags).Invoke(p.WeaponMastery,
                new object[] { WeaponFamily.Staff, WeaponMasteryRules.ExperienceForLevel(5) });
            Assert.IsTrue(p.TrySpendMastery(MasteryPath.Resolve));
            Assert.AreEqual(10, p.ResolveHealBonus);
            Assert.AreEqual(190, Game.WundschlussBaseHealing);
            Assert.AreEqual(Game.MaxPlayerHealth, Game.PlayerHealth, "The sheet previews potential healing even at full player health");
            Assert.AreEqual(110, p.Healing.PatientWound(2), "The nearby patient's smaller wound must not cap the displayed spell power");
            Assert.IsNull(Game.WundschlussBlocker(out var target, out int patient));
            Assert.AreEqual(HealTargetKind.Patient, target);
            Assert.AreEqual(2, patient);
            Assert.AreEqual(HealingRules.OneHandStaffBp, HealingRules.StaffBp(p.Equipment.Weapon.Definition));
            Assert.AreEqual(10000, p.WornHealingEfficiencyBp);

            _runtime.OpenMenu(ValuesTab());
            yield return null;
            int amount = HealingRules.Healing(Game.WundschlussBaseHealing, HealingRules.OneHandStaffBp, p.WornHealingEfficiencyBp);
            Assert.AreEqual(152, amount);
            Assert.AreEqual(amount + " LP", MenuText("StatValue_Healing").text);
            string healing = TapValue("Healing");
            StringAssert.Contains("bis zu " + amount + " LP", healing);
            StringAssert.Contains("Stab 80 %", healing);
            StringAssert.Contains("Rüstung 100 %", healing);
            StringAssert.Contains("+10", TapValue("Resolve"));

            var plate = ArmorCatalog.Find("armor.plate.cuirass");
            Assert.IsTrue(p.Armor.Grant(plate) && p.Armor.Wear(plate));
            Assert.AreEqual(7000, p.WornHealingEfficiencyBp);
            _runtime.OpenMenu(ValuesTab());
            yield return null;
            amount = HealingRules.Healing(Game.WundschlussBaseHealing, HealingRules.OneHandStaffBp, p.WornHealingEfficiencyBp);
            Assert.AreEqual(106, amount, "One integer rounding follows both staff and armor factors");
            Assert.AreEqual(amount + " LP", MenuText("StatValue_Healing").text);
            StringAssert.Contains("Rüstung 70 %", TapValue("Healing"));

            Assert.IsTrue(p.Armor.Wear(ArmorCatalog.Find("armor.cloth.robe.healer")));
            // Declared regional ownership fixture; equipping and its effective armor projection are production paths.
            Assert.AreEqual(true, typeof(WeaponEquipment).GetMethod("ClaimRegionalRelic", Flags).Invoke(p.Equipment,
                new object[] { p, RegionalRelic.A_Kuerass }));
            Assert.IsTrue(Game.TrySetRegionalRelicEquipped(RegionalRelic.A_Kuerass, true));
            Assert.AreEqual(10000, p.Armor.HealingEfficiencyBp, "The underlying cloth alone is not the effective regional armor");
            Assert.AreEqual(7000, p.WornHealingEfficiencyBp, "The worn regional plate owns the chest slot");
            var staff = OwnWeapon(p, d => d.Family == WeaponFamily.Staff && d.TwoHanded);
            Assert.IsTrue(Game.TryEquipWeapon(staff.KillOrdinal));
            Assert.AreEqual(HealingRules.TwoHandStaffBp, HealingRules.StaffBp(p.Equipment.Weapon.Definition));
            string save = p.SaveString();
            ulong hash = Game.ComputeWorldHash();

            _runtime.OpenMenu(ValuesTab());
            yield return null;
            amount = HealingRules.Healing(Game.WundschlussBaseHealing, HealingRules.TwoHandStaffBp, p.WornHealingEfficiencyBp);
            Assert.AreEqual(133, amount);
            Assert.AreEqual(amount + " LP", MenuText("StatValue_Healing").text);
            healing = TapValue("Healing");
            StringAssert.Contains("Wundschluss", healing);
            StringAssert.Contains("bis zu " + amount + " LP", healing);
            StringAssert.Contains("Stab 100 %", healing);
            StringAssert.Contains("Rüstung 70 %", healing);
            StringAssert.DoesNotContain("Schutz heilt", healing);
            StringAssert.Contains("Wundschluss", TapValue("Resolve"));
            Assert.AreEqual(save, p.SaveString());
            Assert.AreEqual(hash, Game.ComputeWorldHash(), "The native sheet is a read-only projection of the current Core loadout");
            yield return CaptureMenu("ui-menu-werte-wundschluss-regional.png", 1920, 1080);
            _runtime.CloseMenu();
        }

        [UnityTest]
        public IEnumerator LegacyValuesKeepFreeGuardHealingAndPassiveShieldChance()
        {
            _runtime.enabled = false;
            // A genuine version-1 entry profile, never a combat-v2 state mutated backwards.
            var p = CharacterProgression.CreateEntryProfile();
            p.Equipment.Enable(p);
            var sword = OwnWeapon(p, d => d.Family == WeaponFamily.Sword && !d.TwoHanded);
            var shield = OwnWeapon(p, d => d.Family == WeaponFamily.Shield);
            typeof(WeaponMasteryState).GetMethod("Record", Flags).Invoke(p.WeaponMastery,
                new object[] { WeaponFamily.Shield, WeaponMasteryRules.ExperienceForLevel(20) });
            typeof(ArenaRuntime).GetMethod("InstallNewRun", Flags).Invoke(_runtime,
                new object[] { new ArenaSimulation(71, p, 1, LootCatalog.Version1, NativeJourneyMaps), "Kampfversion 1" });
            Assert.IsFalse(Game.CombatV2);
            Assert.IsTrue(Game.TryEquipWeapon(sword.KillOrdinal));
            typeof(ArenaSimulation).GetMethod("ApplyEnvironmentalDamage", Flags).Invoke(Game, new object[] { 350 });
            int health = Game.PlayerHealth, focus = Game.Resource;
            int legacyHealing = SkillCatalog.Get(2).BaseHealing + p.ResolveHealBonus + p.PracticeHealingBonus;
            Assert.Greater(Game.MaxPlayerHealth - health, legacyHealing);
            Assert.IsTrue(Game.ActivateSkill(2).Activated);
            Assert.AreEqual(health + legacyHealing, Game.PlayerHealth);
            Assert.AreEqual(focus, Game.Resource, "The retained version-1 heal consumes no focus");
            Assert.IsFalse(p.Healing.Learned, "Legacy healing does not grant Wundschluss");
            Assert.IsTrue(Game.TryEquipWeapon(shield.KillOrdinal));
            Assert.AreEqual(500, p.BlockChanceBp);
            legacyHealing = SkillCatalog.Get(2).BaseHealing + p.ResolveHealBonus + p.PracticeHealingBonus;
            string save = p.SaveString();
            ulong hash = Game.ComputeWorldHash();

            _runtime.OpenMenu(ValuesTab());
            yield return null;
            Assert.AreEqual(legacyHealing.ToString(), MenuText("StatValue_Healing").text);
            StringAssert.Contains("Schutz heilt " + legacyHealing, TapValue("Healing"));
            StringAssert.Contains("Schutz", TapValue("Resolve"));
            Assert.AreEqual("5 %", MenuText("StatValue_Block").text);
            StringAssert.Contains("Block 5 %", TapValue("Block"));
            _runtime.OpenMenu(ArenaRuntime.MenuSkills);
            yield return null;
            StringAssert.Contains("Block 5 %", MenuText("Detail_Shield").text);
            StringAssert.DoesNotContain("Trefferkosten", MenuText("Detail_Shield").text);
            Assert.AreEqual(save, p.SaveString());
            Assert.AreEqual(hash, Game.ComputeWorldHash());
            _runtime.CloseMenu();

            // Deterministic incoming-hit fixture executes the retained RNG branch without raising a guard.
            int blocked = Game.BlockedAttacks, incoming = Game.IncomingAttacks;
            var receive = typeof(ArenaSimulation).GetMethod("ReceiveBlowFrom", Flags);
            for (int i = 0; i < 128; i++)
                receive.Invoke(Game, new object[] { 1, Game.PlayerXmm + 1000, Game.PlayerZmm });
            Assert.AreEqual(128, Game.IncomingAttacks - incoming);
            Assert.Greater(Game.BlockedAttacks - blocked, 0, "The fixed-seed legacy shield actually blocks some incoming blows");
            Assert.Less(Game.BlockedAttacks - blocked, 128, "Passive chance does not turn into guaranteed active guard");
            Assert.IsFalse(Game.GameOver);
        }

        /// <summary>Owner decision 2026-11-18: the staff is the magic focus; the menu shows Ruin's extra share.</summary>
        [UnityTest]
        public IEnumerator ValuesTabShowsTheStaffsMagicFocus()
        {
            _runtime.enabled = false;
            var p = Game.Progression;
            p.Equipment.Enable(p);
            var staff = OwnWeapon(p, d => d.Family == WeaponFamily.Staff);
            Assert.IsTrue(Game.TryEquipWeapon(staff.KillOrdinal));
            _runtime.OpenMenu(ValuesTab());
            yield return null;
            StringAssert.Contains("Stab", MenuText("CombatHead").text);
            Assert.AreEqual("Ruin +25 %", MenuText("StatValue_Focus").text);
            Assert.AreEqual("100 %", MenuText("StatValue_Hit").text, "The staff never misses");
            StringAssert.Contains("Magiefokus 25 %", TapValue("Ruin"), "Ruin's detail names the staff's share");
            Assert.AreEqual(4500, new CombatStats(p, CombatStats.RuinSkillSlot).AdditiveDamageBp, "base 20 % + focus 25 %");
            Assert.AreEqual(2000, new CombatStats(p, 0).AdditiveDamageBp, "Strikes get no focus");
            yield return CaptureMenu("ui-menu-werte-stab.png", 1920, 1080);
            _runtime.CloseMenu();
        }
    }
}
