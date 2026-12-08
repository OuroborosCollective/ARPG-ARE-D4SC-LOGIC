using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using AreArpg.Core;

/// <summary>
/// Serach's trade for Wärme (#181, owner decisions 2026-12-08). Wärme is earned only by deeds and read from the lantern
/// quest's saved values (names spoken + embers returned); only the spending side is saved, in one section that appears with
/// the first purchase. Every state is reached on foot with real ticks from the f60219a saves; every purchase is saved, read
/// back byte-identically and continued; every state the trade cannot reach is refused on load.
/// </summary>
internal static class SerachTradeTests
{
    private const SerachEmberChoice Speak = SerachEmberChoice.SpeakAndTake;
    private const SerachWare Oil = SerachWare.LanternOil, Pendant = SerachWare.BrassPendant, Core = SerachWare.LanternCore;
    private static readonly SerachWare[] Wares = { Oil, Pendant, Core };

    public static void Run(Action<bool, string> check)
    {
        string[] legacy = OldSavesStayUnchanged(check);
        string[] earned = EarnedOnFoot(check, legacy[5]);
        PricesTextsAndEffects(check);
        string oil = OilWhileWarmthLasts(check, earned[1], earned[2]);
        string pendant = PendantProtectsALittle(check, earned[2]);
        string core = LanternCoreIsOwnedOnce(check, earned[2]);
        NoTradeOutOfReachOrDefeated(check, earned[2]);
        ForgedSectionsAreRefused(check, legacy, earned, oil, pendant, core);
    }

    /// <summary>Every f60219a save loads byte-identically, without the section and with its old world hash.</summary>
    private static string[] OldSavesStayUnchanged(Action<bool, string> check)
    {
        string[] lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Fixtures", "serach-quest-v1-f60219a-saves.txt"));
        var saves = new string[lines.Length];
        for (int i = 0; i < lines.Length; i++)
        {
            ulong hash = ulong.Parse(lines[i].Substring(0, 16), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            saves[i] = lines[i].Substring(17);
            bool loaded = CharacterProgression.TryLoad(saves[i], out var p);
            check(loaded && p.SaveString() == saves[i] && !p.TryGetSection(SerachTrade.Section, out _) && Nothing(p) &&
                new ArenaSimulation(91, p, BigInteger.One, LootCatalog.Version1).ComputeWorldHash() == hash,
                "serach-trade-old-save-unchanged-" + i);
        }

        // A stranger is not traded with: the court reached from the crypt as the fixture capture does, before any word.
        var crypt = new ArenaSimulation(91, CharacterProgression.CreateEntryProfile(), BigInteger.One, LootCatalog.Version1);
        foreach (var enemy in crypt.Monsters) { enemy.Xmm = 1000; enemy.Zmm = 0; enemy.Health = 1; }
        crypt.ActivateSkill(3);
        while (crypt.LootOnGround) if (!crypt.TryCollectLoot()) break;
        HunterEncounterTests.Move(crypt, 0, 24000);
        var stranger = crypt.TryTraversePassage();
        check(stranger != null && SerachEmberTests.Walk(stranger, SerachEmberTests.SerachSpot) && stranger.CanSpeakToSerach &&
            !stranger.Progression.SerachFirstMeeting && !stranger.CanTradeWithSerach && !stranger.TryBuyFromSerach(Oil) &&
            Wares.All(x => stranger.SerachWareOffer(x) == SerachOffer.Unavailable) && Nothing(stranger.Progression),
            "serach-trade-not-before-the-first-meeting");

        // Met, but nothing done yet: before the acceptance and with the quest accepted, nothing can be paid for.
        foreach (int i in new[] { 0, 4, 5 })
        {
            var w = SerachEmberTests.World(saves[i]);
            string before = w.Progression.SaveString();
            check(SerachEmberTests.Walk(w, SerachEmberTests.SerachSpot) && w.Progression.SerachFirstMeeting && !w.TryBuyFromSerach(Oil) &&
                !w.TryBuyFromSerach(Pendant) && !w.TryBuyFromSerach(Core) && Nothing(w.Progression) &&
                (i == 5 ? w.CanTradeWithSerach && Wares.All(x => w.SerachWareOffer(x) == SerachOffer.TooExpensive) :
                    !w.CanTradeWithSerach && Wares.All(x => w.SerachWareOffer(x) == SerachOffer.Unavailable)),
                "serach-trade-nothing-without-deeds-" + i);
        }
        return saves;
    }

    /// <summary>
    /// The lantern quest walked on foot: Wärme follows the names spoken at once and the embers only at the return. Quest
    /// progress comes before trade: while a report or the return waits, Serach does not trade. Returns the saves with 1, 2
    /// and 6 Wärme earned and nothing spent.
    /// </summary>
    private static string[] EarnedOnFoot(Action<bool, string> check, string accepted)
    {
        var w = SerachEmberTests.World(accepted);
        var states = new List<SerachEmberState>();
        int heard = 0;
        bool Earned(int expected, string what)
        {
            var p = w.Progression;
            bool ok = p.SerachWarmthEarned == expected && p.SerachWarmthEarned == p.SerachNamesPreserved + p.SerachEmbersReturned &&
                SerachWarmth.From(SerachWarmthSource.NamesSpoken, p) == p.SerachNamesPreserved &&
                SerachWarmth.From(SerachWarmthSource.EmbersReturned, p) == p.SerachEmbersReturned &&
                p.SerachWarmthSpent == 0 && p.SerachWarmthLeft == expected && !p.TryGetSection(SerachTrade.Section, out _);
            check(ok, "serach-trade-earned-" + what + "-" + expected);
            return ok;
        }

        Earned(0, "accepted");
        check(SerachEmberTests.Walk(w, SerachEmberTests.Spot(SerachSite.NorthGrave)) && w.TryReadSerachNorthGrave(), "serach-trade-walk-north-grave");
        Earned(0, "north-grave");
        check(SerachEmberTests.Walk(w, SerachEmberTests.Spot(SerachSite.BellGuard)) && w.TryTakeSerachEmber(SerachSite.BellGuard, Speak),
            "serach-trade-walk-bell");
        states.Add(SerachEmberState.Spoken);
        Earned(1, "bell-name-spoken");
        check(SerachEmberTests.Walk(w, SerachEmberTests.SerachSpot) && w.SerachQuestOpening == SerachQuestLine.EmberBell &&
            !w.CanTradeWithSerach && w.SerachWareOffer(Oil) == SerachOffer.Unavailable && !w.TryBuyFromSerach(Oil),
            "serach-trade-waits-for-the-first-report");
        heard = SerachEmberTests.Report(check, w, "serach-trade-report-bell", states, heard, false);
        string before = w.Progression.SaveString();
        check(w.CanTradeWithSerach && w.SerachWareOffer(Oil) == SerachOffer.TooExpensive && !w.TryBuyFromSerach(Oil) &&
            w.SerachWareOffer(Pendant) == SerachOffer.TooExpensive && w.SerachWareOffer(Core) == SerachOffer.TooExpensive &&
            w.Progression.SaveString() == before, "serach-trade-one-warmth-buys-nothing");
        Earned(1, "bell-reported");
        string one = w.Progression.SaveString();

        check(SerachEmberTests.Walk(w, SerachEmberTests.ChapelDoorSpot) && w.TryOpenChildChapel() &&
            SerachEmberTests.Walk(w, SerachEmberTests.ChapelInsideSpot) && w.TryTakeSerachEmber(SerachSite.ChildChapel, Speak),
            "serach-trade-walk-chapel");
        states.Add(SerachEmberState.Spoken);
        Earned(2, "chapel-name-spoken");
        check(SerachEmberTests.Walk(w, SerachEmberTests.SerachSpot) && w.SerachQuestOpening == SerachQuestLine.None &&
            !w.CanTradeWithSerach && !w.TryBuyFromSerach(Oil), "serach-trade-waits-for-a-pending-report");
        heard = SerachEmberTests.Report(check, w, "serach-trade-report-chapel", states, heard, false);
        check(w.CanTradeWithSerach && w.SerachWareOffer(Oil) == SerachOffer.Buyable && w.SerachWareOffer(Pendant) == SerachOffer.TooExpensive,
            "serach-trade-two-warmth-offers-the-oil");
        Earned(2, "chapel-reported");
        string two = w.Progression.SaveString();

        check(SerachEmberTests.Walk(w, SerachEmberTests.Spot(SerachSite.OpenGrave)) && w.TryTakeSerachEmber(SerachSite.OpenGrave, Speak),
            "serach-trade-walk-open-grave");
        states.Add(SerachEmberState.Spoken);
        Earned(3, "grave-name-spoken");
        check(SerachEmberTests.Walk(w, SerachEmberTests.SerachSpot) && !w.CanTradeWithSerach && !w.TryBuyFromSerach(Oil),
            "serach-trade-waits-for-the-return");
        heard = SerachEmberTests.Report(check, w, "serach-trade-report-return", states, heard, true);
        check(w.TryAnswerSerachQuest(SerachQuestLine.ReturnGood, SerachQuestAnswer.Complete, out _) &&
            w.Progression.SerachQuestStatus == "completed" && w.CanTradeWithSerach, "serach-trade-walk-return");
        Earned(6, "returned-good");
        string six = w.Progression.SaveString();
        check(CharacterProgression.TryLoad(six, out var loaded) && loaded.SaveString() == six && loaded.SerachWarmthEarned == 6,
            "serach-trade-earned-read-from-the-quest-save");
        return new[] { one, two, six };
    }

    private static void PricesTextsAndEffects(Action<bool, string> check)
    {
        // "knapp, sehr knapp": even the best outcome buys only a small part (owner decision 2026-12-08).
        check(SerachTrade.Price(Oil) == 2 && SerachTrade.Price(Pendant) == 4 && SerachTrade.Price(Core) == 5 &&
            !SerachTrade.OneTime(Oil) && SerachTrade.OneTime(Pendant) && SerachTrade.OneTime(Core) &&
            SerachTrade.Price(Pendant) + SerachTrade.Price(Core) > 6, "serach-trade-prices");
        check(SerachTrade.Name(Oil) == "Laternenöl" && SerachTrade.Name(Pendant) == "Serachs Messinganhänger" &&
            SerachTrade.Name(Core) == "Laternenkern" && RegionalRelics.Name(SerachTrade.Pendant) == SerachTrade.Name(Pendant),
            "serach-trade-names");
        // Owner template ASCHENWACHT chapter 10, word for word.
        check(string.Join("|", SerachTrade.Opening) == "Ich besitze keine Dinge, die du brauchst.|Nur Dinge, die dich länger leben lassen könnten.|Das ist nicht dasselbe." &&
            SerachTrade.OilQuestion == "Was ist das für ein Öl?" &&
            string.Join("|", SerachTrade.OilAnswer) == "Aus den Tränen einer Stadt, die niemand mehr findet.|Es brennt nicht lange.|Aber lange genug, um eine falsche Tür zu erkennen." &&
            string.Join("|", SerachTrade.PendantWords) == "Trag es nicht am Herzen.|Dort ist es zu nah an deinen eigenen Lügen." &&
            SerachTrade.Decline == "Zu teuer." &&
            string.Join("|", SerachTrade.DeclineReply) == "Dann bezahle mit Zeit.|Zeit ist die Währung, die jeder besitzt und niemand zählen kann." &&
            SerachTrade.AlreadyReceived == "Bereits erhalten", "serach-trade-template-chapter-10-word-for-word");
        // Effects anchor to existing values: the pendant protects like leather in a 10 % slot, the oil heals like the
        // small heal potion (and the crypt shrine); the pendant is a fixed, authored belt piece handed over by Serach.
        check(SerachTrade.PendantProtectionBp == 150 &&
            SerachTrade.PendantProtectionBp == ArmorRules.SlotWeight(ArmorSlot.Hands) * ArmorRules.MaterialProtection(ArmorMaterial.Leather) / 10000 &&
            RegionalRelics.Slot(SerachTrade.Pendant) == RegionalRelicSlot.Belt && RegionalRelics.GrantedOnly(SerachTrade.Pendant) &&
            RegionalRelics.HandDefinition(SerachTrade.Pendant) == null && RegionalRelics.All.Contains(SerachTrade.Pendant) &&
            CraftingRules.HealAmount(SerachTrade.OilTier) == 200 && SerachTrade.OilTier == PotionTier.Small, "serach-trade-effects-anchor-to-existing-values");
    }

    /// <summary>The oil, repeatable while Wärme lasts; each one is a small heal potion in the existing pack, used once.</summary>
    private static string OilWhileWarmthLasts(Action<bool, string> check, string two, string six)
    {
        var w = AtSerach(two);
        var p = w.Progression;
        int potions = p.Crafting.PotionCount(PotionType.Heal, PotionTier.Small), all = p.Crafting.PotionCount(PotionType.Heal);
        int memories = p.Social.Forge.Archive.Events.Count;
        string[] quest = SerachEmberTests.SerachQuestEvents(p);
        ulong hash = w.ComputeWorldHash();
        check(w.TryBuyFromSerach(Oil) && p.SerachWarmthSpent == 2 && p.SerachWarmthLeft == 0 && p.SerachWareCount(Oil) == 1 &&
            p.Crafting.PotionCount(PotionType.Heal, PotionTier.Small) == potions + 1 && Section(p) == "1,2,1,0,0" &&
            w.ComputeWorldHash() != hash, "serach-trade-oil-bought");
        check(p.Social.Forge.Archive.Events.Count == memories && SerachEmberTests.SerachQuestEvents(p).SequenceEqual(quest) &&
            p.SerachQuestStatus == "active", "serach-trade-purchase-is-no-memory-and-no-quest-step");
        string bought = RoundTrip(check, w, "serach-trade-oil-saved");
        check(w.SerachWareOffer(Oil) == SerachOffer.TooExpensive && !w.TryBuyFromSerach(Oil) && p.SaveString() == bought,
            "serach-trade-oil-not-without-warmth");

        // Used once through the existing flask: it heals like the small heal potion, then it is gone.
        w.ReceiveBlowFrom(400, w.PlayerXmm, w.PlayerZmm - 1000);
        int hurt = w.PlayerHealth;
        bool drank = !w.GameOver && hurt < w.MaxPlayerHealth && w.DrinkPotion(PotionType.Heal);
        for (int tick = 0; drank && tick < 20 && p.Crafting.PotionCount(PotionType.Heal) != all; tick++) w.Step();
        check(drank && p.Crafting.PotionCount(PotionType.Heal) == all && p.Crafting.LastHealAmount == 200 &&
            w.PlayerHealth >= Math.Min(w.MaxPlayerHealth, hurt + 200) && (all != 0 || !w.DrinkPotion(PotionType.Heal)) &&
            Section(p) == "1,2,1,0,0" && p.SerachWarmthLeft == 0, "serach-trade-oil-used-once");
        RoundTrip(check, w, "serach-trade-oil-used-saved");

        // With the best outcome three oils exhaust the Wärme; the section counts them, the pack holds them. Three heal potions
        // need a flask with room for them (#277; the start flask takes one oil, HealingFlaskTests).
        w = AtSerach(six);
        p = w.Progression;
        p.SetFlaskLevel(2);
        potions = p.Crafting.PotionCount(PotionType.Heal, PotionTier.Small);
        for (int n = 1; n <= 3; n++)
        {
            check(w.SerachWareOffer(Oil) == SerachOffer.Buyable && w.TryBuyFromSerach(Oil) && p.SerachWareCount(Oil) == n &&
                p.SerachWarmthLeft == 6 - 2 * n && Section(p) == "1," + 2 * n + "," + n + ",0,0" &&
                p.Crafting.PotionCount(PotionType.Heal, PotionTier.Small) == potions + n, "serach-trade-oil-repeatable-" + n);
            RoundTrip(check, w, "serach-trade-oil-repeatable-saved-" + n);
        }
        string spent = p.SaveString();
        check(!w.TryBuyFromSerach(Oil) && !w.TryBuyFromSerach(Pendant) && !w.TryBuyFromSerach(Core) &&
            Wares.All(x => w.SerachWareOffer(x) == SerachOffer.TooExpensive) && p.SaveString() == spent, "serach-trade-warmth-exhausted");
        return spent;
    }

    /// <summary>The brass pendant: once, a regional belt piece that protects a little only while worn.</summary>
    private static string PendantProtectsALittle(Action<bool, string> check, string six)
    {
        var w = AtSerach(six);
        var p = w.Progression;
        int protection = p.WornProtectionBp, damage = w.DamageAfterProtection(10000);
        check(w.SerachWareOffer(Pendant) == SerachOffer.Buyable && w.TryBuyFromSerach(Pendant) &&
            p.Equipment.OwnsRegionalRelic(SerachTrade.Pendant) && !p.Equipment.IsRegionalRelicEquipped(SerachTrade.Pendant) &&
            p.WornProtectionBp == protection && p.SerachWarmthLeft == 2 && p.SerachWareCount(Pendant) == 1 && Section(p) == "1,4,0,1,0",
            "serach-trade-pendant-bought");
        RoundTrip(check, w, "serach-trade-pendant-saved");
        check(w.SerachWareOffer(Pendant) == SerachOffer.AlreadyOwned && !w.TryBuyFromSerach(Pendant) &&
            w.SerachWareOffer(Core) == SerachOffer.TooExpensive && !w.TryBuyFromSerach(Core) && Section(p) == "1,4,0,1,0",
            "serach-trade-pendant-once");
        check(w.TrySetRegionalRelicEquipped(SerachTrade.Pendant, true) && p.WornProtectionBp == protection + 150 &&
            w.DamageAfterProtection(10000) == damage - 150, "serach-trade-pendant-worn-protects-150bp");
        string worn = RoundTrip(check, w, "serach-trade-pendant-worn-saved");
        check(CharacterProgression.TryLoad(worn, out var back) && back.Equipment.IsRegionalRelicEquipped(SerachTrade.Pendant) &&
            back.WornProtectionBp == protection + 150, "serach-trade-pendant-worn-read-back");
        check(w.TrySetRegionalRelicEquipped(SerachTrade.Pendant, false) && p.WornProtectionBp == protection &&
            w.TrySetRegionalRelicEquipped(SerachTrade.Pendant, true), "serach-trade-pendant-taken-off");
        check(w.TryBuyFromSerach(Oil) && p.SerachWarmthLeft == 0 && Section(p) == "1,6,1,1,0", "serach-trade-pendant-then-oil");
        return RoundTrip(check, w, "serach-trade-pendant-and-oil-saved");
    }

    /// <summary>The lantern core: owned once; the Core only records it, the runtime brightens the hero's light.</summary>
    private static string LanternCoreIsOwnedOnce(Action<bool, string> check, string six)
    {
        var w = AtSerach(six);
        var p = w.Progression;
        int protection = p.WornProtectionBp;
        string crafting = p.Crafting.Token();
        check(w.SerachWareOffer(Core) == SerachOffer.Buyable && w.TryBuyFromSerach(Core) && p.SerachLanternCoreOwned &&
            p.SerachWarmthLeft == 1 && p.SerachWareCount(Core) == 1 && Section(p) == "1,5,0,0,1" &&
            p.WornProtectionBp == protection && p.Crafting.Token() == crafting && !p.Equipment.OwnsRegionalRelic(SerachTrade.Pendant),
            "serach-trade-core-bought-changes-no-rule");
        string bought = RoundTrip(check, w, "serach-trade-core-saved");
        check(w.SerachWareOffer(Core) == SerachOffer.AlreadyOwned && !w.TryBuyFromSerach(Core) &&
            w.SerachWareOffer(Oil) == SerachOffer.TooExpensive && !w.TryBuyFromSerach(Oil) && p.SaveString() == bought,
            "serach-trade-core-once");
        check(CharacterProgression.TryLoad(bought, out var back) && back.SerachLanternCoreOwned && back.SerachWarmthLeft == 1,
            "serach-trade-core-read-back");
        return bought;
    }

    private static void NoTradeOutOfReachOrDefeated(Action<bool, string> check, string six)
    {
        var w = SerachEmberTests.World(six);
        string before = w.Progression.SaveString();
        check(SerachEmberTests.Walk(w, SerachEmberTests.Spot(SerachSite.OpenGrave)) && !w.CanTradeWithSerach &&
            !w.TryBuyFromSerach(Oil) && w.SerachWareOffer(Oil) == SerachOffer.Unavailable &&
            !w.Progression.TryGetSection(SerachTrade.Section, out _), "serach-trade-only-within-reach");
        w = AtSerach(six);
        w.ReceiveBlowFrom(9999, w.PlayerXmm, w.PlayerZmm - 1000);
        check(w.GameOver && !w.CanTradeWithSerach && !w.TryBuyFromSerach(Oil) && !w.Progression.TryGetSection(SerachTrade.Section, out _),
            "serach-trade-not-while-defeated");
    }

    private static void ForgedSectionsAreRefused(Action<bool, string> check, string[] legacy, string[] earned, string oil,
        string pendant, string core)
    {
        string one = earned[0], two = earned[1], six = earned[2];
        // Real purchases and forged records the game could reach load (a potion drunk is not traced back).
        check(Loads(oil, "1,6,3,0,0") && Loads(pendant, "1,6,1,1,0") && Loads(core, "1,5,0,0,1") && Loads(six, "1,2,1,0,0") &&
            Loads(six, "1,5,0,0,1") && Loads(two, "1,2,1,0,0"), "serach-trade-forged-baselines-load");
        // Non-canonical tokens, unknown versions or fields, counts out of range, sums that do not match the price list.
        foreach (string token in new[] { "", "1", "1,0,0,0,0", "2,2,1,0,0", "0,2,1,0,0", "1,02,1,0,0", "1,2,01,0,0", "1,2,1,0,0 ",
            " 1,2,1,0,0", "1,2,1,0", "1,2,1,0,0,0", "1,2,1,2,0", "1,2,1,0,2", "1,-2,1,0,0", "1,2,-1,0,0", "1,+2,1,0,0", "1,3,1,0,0",
            "1,1,1,0,0", "1,4,1,0,0", "1,8,4,0,0", "1,99999999999999999999,0,0,0", "1,4294967298,2147483649,0,0", "1,a,1,0,0",
            "1,2,1,0,0\n", "1;2;1;0;0", "1,2,1,0,1", "1,7,1,0,1", "1,9,0,1,1", "1,11,1,1,1" })
            check(!Loads(six, token), "serach-trade-refuses-token-" + Printable(token));
        // Spent never exceeds what the deeds earned at load time.
        check(!Loads(one, "1,2,1,0,0") && !Loads(two, "1,4,2,0,0") && !Loads(two, "1,5,0,0,1") && !Loads(legacy[5], "1,2,1,0,0"),
            "serach-trade-refuses-spent-beyond-earned");
        // No purchase before the first meeting or without the quest.
        check(!Loads(legacy[0], "1,2,1,0,0") && !Loads(legacy[4], "1,2,1,0,0"), "serach-trade-refuses-purchase-without-deeds");
        // The pendant exists exactly when it was bought: no record without the piece, no piece without the record.
        check(!Loads(six, "1,4,0,1,0") && !Loads(pendant, "1,2,1,0,0") && !Loads(pendant, "1,5,0,0,1"), "serach-trade-pendant-record-and-piece-agree");
        var claimed = SerachEmberTests.World(six).Progression;
        claimed.Equipment.ClaimRegionalRelic(claimed, SerachTrade.Pendant);
        check(claimed.Equipment.OwnsRegionalRelic(SerachTrade.Pendant) && !CharacterProgression.TryLoad(claimed.SaveString(), out _),
            "serach-trade-refuses-pendant-without-purchase");
        // Also in a save without any section (the legacy chain): a loot piece loads, the pendant does not.
        var helm = CharacterProgression.CreateEntryProfile();
        var forged = CharacterProgression.CreateEntryProfile();
        check(helm.Equipment.ClaimRegionalRelic(helm, RegionalRelic.A_Visierhelm) && forged.Equipment.ClaimRegionalRelic(forged, SerachTrade.Pendant) &&
            !helm.HasSections && !forged.HasSections && CharacterProgression.TryLoad(helm.SaveString(), out var helmBack) &&
            helmBack.SaveString() == helm.SaveString() && !CharacterProgression.TryLoad(forged.SaveString(), out _),
            "serach-trade-refuses-pendant-in-a-save-without-sections");
        // The section joins the world hash only when present; old saves keep theirs (checked above).
        check(CharacterProgression.TryLoad(six, out var plain) && CharacterProgression.TryLoad(six, out var traded) &&
            SetAndReload(traded, "1,2,1,0,0", out var reloaded) &&
            new ArenaSimulation(91, plain, BigInteger.One, LootCatalog.Version1).ComputeWorldHash() !=
            new ArenaSimulation(91, reloaded, BigInteger.One, LootCatalog.Version1).ComputeWorldHash(), "serach-trade-section-joins-the-world-hash");
    }

    // -- helpers --

    private static bool Nothing(CharacterProgression p) => p.SerachWarmthSpent == 0 && !p.SerachLanternCoreOwned &&
        !p.Equipment.OwnsRegionalRelic(SerachTrade.Pendant) && Wares.All(x => p.SerachWareCount(x) == 0) &&
        !p.TryGetSection(SerachTrade.Section, out _);

    private static ArenaSimulation AtSerach(string save)
    {
        var w = SerachEmberTests.World(save);
        if (!SerachEmberTests.Walk(w, SerachEmberTests.SerachSpot) || !w.CanTradeWithSerach) throw new Exception("serach trade: not at Serach");
        return w;
    }

    private static string Section(CharacterProgression p) => p.TryGetSection(SerachTrade.Section, out string value) ? value : null;

    /// <summary>Save, read back byte-identically with the same trade state, and continue on the read-back world.</summary>
    private static string RoundTrip(Action<bool, string> check, ArenaSimulation w, string label)
    {
        var p = w.Progression;
        string save = p.SaveString();
        check(CharacterProgression.TryLoad(save, out var back) && back.SaveString() == save && Section(back) == Section(p) &&
            back.SerachWarmthSpent == p.SerachWarmthSpent && back.SerachWarmthLeft == p.SerachWarmthLeft &&
            back.SerachLanternCoreOwned == p.SerachLanternCoreOwned && Wares.All(x => back.SerachWareCount(x) == p.SerachWareCount(x)) &&
            back.Equipment.OwnsRegionalRelic(SerachTrade.Pendant) == p.Equipment.OwnsRegionalRelic(SerachTrade.Pendant) &&
            back.Crafting.Token() == p.Crafting.Token(), label);
        return save;
    }

    private static bool SetAndReload(CharacterProgression p, string token, out CharacterProgression back)
    {
        p.SetSection(SerachTrade.Section, token);
        string forged = p.SaveString();
        return CharacterProgression.TryLoad(forged, out back) && back.SaveString() == forged;
    }

    private static bool Loads(string save, string token) =>
        CharacterProgression.TryLoad(save, out var p) && SetAndReload(p, token, out _);

    private static string Printable(string token) => token.Length == 0 ? "empty" : token.Replace(' ', '_').Replace("\n", "NL");
}
