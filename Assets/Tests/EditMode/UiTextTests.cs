using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;

namespace AreArpg.EditMode.Tests
{
    /// <summary>
    /// The English menu table (owner decision 2026-12-17): German text is the key, unknown text stays German, the editor
    /// never stores a language choice, and the table loads from Resources.
    /// </summary>
    public sealed class UiTextTests
    {
        [TearDown]
        public void BackToGerman() => UiText.SetEnglish(false, false);

        [Test]
        public void EnglishTranslatesKnownTextAndLeavesEverythingElseGerman()
        {
            Assert.IsFalse(UiText.English, "The editor starts German");
            Assert.AreEqual("ZURÜCK", UiText.T("ZURÜCK"));
            UiText.SetEnglish(true, false);
            Assert.AreEqual("BACK", UiText.T("ZURÜCK"));
            Assert.AreEqual("OPTIONS", UiText.T("OPTIONEN"));
            Assert.AreEqual("PICK UP (E)", UiText.T("AUF-\nHEBEN (E)"), "A line break in the source is a line break in the key");
            Assert.AreEqual("Eine Zeile ohne Übersetzung", UiText.T("Eine Zeile ohne Übersetzung"));
            Assert.IsNull(UiText.T(null));
            Assert.AreEqual("", UiText.T(""));
            UiText.SetEnglish(false, false);
            Assert.AreEqual("ZURÜCK", UiText.T("ZURÜCK"));
        }

        [Test]
        public void TheEditorNeverStoresTheLanguage()
        {
            string before = PlayerPrefs.GetString(UiText.PrefKey, "<none>");
            UiText.SetEnglish(true);
            Assert.IsTrue(UiText.English);
            Assert.AreEqual(before, PlayerPrefs.GetString(UiText.PrefKey, "<none>"), "A choice in the editor stays out of PlayerPrefs");
        }

        [Test]
        public void TheTableReadsTabsLineBreaksAndKeepsTheFirstOfTwoKeys()
        {
            var table = UiText.Parse("# comment\nA\\nB\tX\\nY\r\nno tab here\n\tno key\nA\\nB\tsecond\nC \tD \n");
            Assert.AreEqual(2, table.Count);
            Assert.AreEqual("X\nY", table["A\nB"]);
            Assert.AreEqual("D ", table["C "], "Spaces around fragments are part of the text");
        }

        [Test]
        public void EveryPublishedAuthoredLineHasEnglishAndGermanRemainsCanonical()
        {
            var authored = Resources.Load<AshenFadenwerkText>(AshenFadenwerkText.ResourceName);
            Assert.IsNotNull(authored);
            Assert.IsTrue(authored.Valid);
            string before = authored.ContentHash();
            string loreBefore = authored.SerachLoreContentHash();
            var lists = new[] { new[] { authored.title }, authored.objectives, authored.labels, authored.responses,
                authored.chronicleTexts, authored.nordwechselObjectives, authored.serachTexts, authored.serachObjectives,
                authored.serachLoreTexts };
            UiText.SetEnglish(true, false);
            int total = 0;
            foreach (var list in lists)
                foreach (string german in list)
                {
                    total++;
                    Assert.IsNotEmpty(UiText.EnglishFor(german), german);
                    Assert.AreNotEqual(german, UiText.T(german), german);
                    if (german.Contains("\n\n"))
                        Assert.AreEqual(UiText.T(german).Replace("\n\n", " "), UiText.Dialogue(german.Replace("\n\n", " ")), german);
                }
            Assert.AreEqual(103, total);
            Assert.AreEqual(before, authored.ContentHash());
            Assert.AreEqual(loreBefore, authored.SerachLoreContentHash());
            UiText.SetEnglish(false, false);
            foreach (var list in lists)
                foreach (string german in list) Assert.AreEqual(german, UiText.T(german));
            Assert.IsTrue(authored.Valid);
        }

        [Test]
        public void BaseWeaponsAndRegionalRelicsHaveEnglishDisplayNamesAndLocations()
        {
            for (int i = 0; i < WeaponCatalog.Count; i++)
                Assert.IsNotEmpty(UiText.EnglishFor(WeaponCatalog.Get(i).Name), WeaponCatalog.Get(i).Name);
            foreach (var relic in RegionalRelics.All)
            {
                Assert.IsNotEmpty(UiText.EnglishFor(RegionalRelics.Name(relic)), RegionalRelics.Name(relic));
                Assert.IsNotEmpty(UiText.EnglishFor(RegionalRelics.Location(relic)), RegionalRelics.Location(relic));
            }
            foreach (var set in ThreeOrderSet.All)
            {
                Assert.IsNotEmpty(UiText.EnglishFor(set.Name), set.Name);
                Assert.IsNotEmpty(UiText.EnglishFor(set.BonusText), set.BonusText);
            }
        }


        [Test]
        public void VillageBoardLocalizationKeepsActualCountsReportsAndSavedState()
        {
            var profile = CharacterProgression.CreateEntryProfile();
            typeof(CharacterProgression).GetMethod("EnterVillage", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(profile, null);
            profile.Social.EnableForge();
            var world = new ArenaSimulation(71, profile, 1, LootCatalog.Version1);
            world.CompleteMainQuest();
            for (int i = 0; i < 100; i++) world.Step();
            var p = world.Progression;
            Assert.IsTrue(p.Economy.Started);
            Assert.AreEqual(1, p.Economy.Residents.Count);
            string save = p.SaveString();
            var hash = p.StableHash;
            var german = VillageBoard.StockLines(p);
            var germanNeeds = VillageBoard.LocalNeeds(p);
            var resident = p.Economy.Residents[0];
            string germanNotice = VillageBoard.ResidentNotice(resident);
            UiText.SetEnglish(false, false);
            CollectionAssert.AreEqual(german, VillageBoard.StockLines(p, UiText.T));
            CollectionAssert.AreEqual(germanNeeds, VillageBoard.LocalNeeds(p, UiText.T));
            Assert.AreEqual(germanNotice, VillageBoard.ResidentNotice(resident, UiText.T));

            UiText.SetEnglish(true, false);
            foreach (VillageGood good in System.Enum.GetValues(typeof(VillageGood)))
                Assert.IsNotEmpty(UiText.EnglishFor(VillageEconomyRules.GoodName(good)), good.ToString());
            foreach (VillageWork work in System.Enum.GetValues(typeof(VillageWork)))
                Assert.IsNotEmpty(UiText.EnglishFor(VillageEconomyRules.WorkName(work)), work.ToString());
            var english = VillageBoard.StockLines(p, UiText.T);
            Assert.AreEqual(german.Count, english.Count);
            StringAssert.Contains(UiText.T("Werkstatt: "), english[0]);
            StringAssert.Contains(UiText.T(VillageEconomyRules.GoodName(VillageGood.Wood)) + " " +
                p.Economy.Commons(VillageGood.Wood), english[0]);
            StringAssert.Contains(p.Social.CampProvisions + "/" + SocialLedger.CampCapacity, english[1]);
            Assert.AreNotEqual(german[0], english[0]);
            var englishNeeds = VillageBoard.LocalNeeds(p, UiText.T);
            Assert.AreEqual(germanNeeds.Count, englishNeeds.Count);
            StringAssert.StartsWith("Resident ", VillageBoard.ResidentNotice(resident, UiText.T));
            Assert.AreEqual(save, p.SaveString());
            Assert.AreEqual(hash, p.StableHash);
            CollectionAssert.AreEqual(german, VillageBoard.StockLines(p), "Canonical Core output is independent of the UI language");
            UiText.SetEnglish(false, false);
            CollectionAssert.AreEqual(german, VillageBoard.StockLines(p, UiText.T));
            Assert.AreEqual(germanNotice, VillageBoard.ResidentNotice(resident, UiText.T));
        }


        [TestCase(0, "Schlag")]
        [TestCase(1, "Schwerer Schlag")]
        public void HudNamesDoNotRewriteAttackResults(int slot, string german)
        {
            var profile = CharacterProgression.NewEntryGame();
            string before = profile.SaveString();
            string skill = SkillCatalog.Get(slot).DisplayName;
            string source = skill + ": ins Leere";
            var hit = new SkillResult { Slot = slot, Activated = true, Message = source };
            string Render(bool english) => UiText.RenderInLanguage(english,
                () => ArenaRuntime.PresentedSkillFeedback(hit, slot, profile));
            Assert.AreEqual(german + ": ins Leere", Render(false));
            Assert.AreEqual(skill + ": struck empty air", Render(true));
            Assert.AreEqual(german + ": ins Leere", Render(false));
            Assert.AreEqual(source, hit.Message);
            Assert.AreEqual(before, profile.SaveString());
        }

        [Test]
        public void CombatFeedbackPreservesActualNumericResultsAndCanonicalMessages()
        {
            var profile = CharacterProgression.CreateEntryProfile();
            var impact = new SkillResult { Slot = 0, Activated = true, TotalDamage = 43, Kills = 2,
                Message = "Strike: 43 damage / 2 kills" };
            var windup = new SkillResult { Slot = 0, Activated = true, Message = "Strike: holt aus" };
            var heal = new HealResult { Activated = true, Target = HealTargetKind.Patient, TargetIndex = 2,
                Amount = 27, Message = "Wundschluss: +27 für Verletzte im Bett 3" };
            UiText.SetEnglish(true, false);
            Assert.AreEqual("Strike: 43 damage / 2 kills", ArenaRuntime.LocalizedSkillFeedback(impact, 0, profile));
            Assert.AreEqual("Strike: winding up", ArenaRuntime.LocalizedSkillFeedback(windup, 0, profile));
            Assert.AreEqual("Mend: +27 for Patient in bed 3", ArenaRuntime.LocalizedHealFeedback(heal));
            Assert.AreEqual(43, impact.TotalDamage);
            Assert.AreEqual(2, impact.Kills);
            Assert.AreEqual(27, heal.Amount);
            Assert.AreEqual("Wundschluss: +27 für Verletzte im Bett 3", heal.Message);
            UiText.SetEnglish(false, false);
            Assert.AreEqual(windup.Message, ArenaRuntime.LocalizedSkillFeedback(windup, 0, profile));
            Assert.AreEqual(heal.Message, ArenaRuntime.LocalizedHealFeedback(heal));
        }

        [Test]
        public void DynamicGameplayFeedbackKeepsTheActualCoreEventInBothLanguages()
        {
            var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            string Social(SocialResult result) => (string)typeof(ArenaRuntime).GetMethod("PresentedSocialText", flags).Invoke(null, new object[] { result });
            string Lantern(CheckpointLanternResult result, int charges, int capacity) =>
                (string)typeof(ArenaRuntime).GetMethod("PresentedLanternMessage", flags).Invoke(null, new object[] { result, charges, capacity });
            string Excess(int count) => (string)typeof(ArenaRuntime).GetMethod("PresentedExcessFlaskMessage", flags).Invoke(null, new object[] { count });
            var attack = new SocialResult { AttackDamage = 37, Text = "Uebergriff: 37 Schaden. Diese Tat bleibt in Erinnerung." };
            var help = new SocialResult { HelpedRole = "Versorger", Text = "Du teilst Proviant und versorgst Versorger." };
            var ration = new SocialResult { MissingCampRations = 2, Text = "Mara nimmt eine echte Ration an. Noch 2 Rationen fehlen." };
            var greet = new SocialResult { GreetingParts = new[] { "Sei gegruesst, Reisender.",
                "Der Reisende sah, wie du den toten Jaeger beraubt hast.", "Mir wurde erzählt: Bei Mara wurden Rationen abgeliefert." } };
            greet.Text = string.Join(" ", greet.GreetingParts);
            var personal = new SocialResult { GreetingParts = new[] { "Sei gegruesst, Reisender.", "", "",
                NpcSpeech.Text(SpeechLine.RememberedHelp) }, FollowupSpeech = SpeechLine.RememberedHelp };
            personal.Text = personal.GreetingParts[0] + " " + personal.GreetingParts[3];
            var rest = new CheckpointLanternResult { Accepted = true, Refilled = 2,
                Text = "Du rastest an der Glockenlaterne. Flasche 3/3 – aufgefüllt." };
            var full = new CheckpointLanternResult { Accepted = true,
                Text = "Du rastest an der Glockenlaterne. Flasche voll, die normalen Gegner sind zurück." };
            UiText.SetEnglish(true, false);
            Assert.AreEqual("Assault: 37 damage. This deed will be remembered.", Social(attack));
            Assert.AreEqual("You share provisions and tend to the quartermaster.", Social(help));
            Assert.AreEqual("Mara accepts a ration. 2 rations still needed.", Social(ration));
            Assert.AreEqual("Greetings, traveller. The traveller saw you rob the dead hunter. I was told: Rations were delivered to Mara.", Social(greet));
            Assert.AreEqual("Greetings, traveller. " + UiText.EnglishFor(NpcSpeech.Text(SpeechLine.RememberedHelp)), Social(personal));
            Assert.IsNotEmpty(UiText.EnglishFor(NpcSpeech.Text(SpeechLine.RememberedHelp)));
            Assert.AreEqual("You rest at the Bell Lantern. Flask 3/3 – refilled.", Lantern(rest, 3, 3));
            Assert.AreEqual("You rest at the Bell Lantern. Flask full; ordinary enemies have returned.", Lantern(full, 3, 3));
            StringAssert.StartsWith("Flask full: 4 excess healing potions", Excess(4));
            Assert.AreEqual("Skeleton Warrior", UiText.T("Skelettkrieger"));
            UiText.SetEnglish(false, false);
            foreach (var result in new[] { attack, help, ration, greet, personal }) Assert.AreEqual(result.Text, Social(result));
            Assert.AreEqual(rest.Text, Lantern(rest, 3, 3));
            Assert.AreEqual(full.Text, Lantern(full, 3, 3));
            Assert.AreEqual(HealingFlask.ExcessReturnedLabel(4), Excess(4));
        }

        [Test]
        public void TheShippedTableLoadsFromResources()
        {
            Assert.Greater(UiText.Table.Count, 300);
            Assert.AreEqual("BAG", UiText.EnglishFor("TASCHE"));
            Assert.AreEqual("Hunter", UiText.EnglishFor("Jäger"));
            Assert.IsNull(UiText.EnglishFor("Serach"), "Names are not in the table, so they stay German");
        }
    }
}
