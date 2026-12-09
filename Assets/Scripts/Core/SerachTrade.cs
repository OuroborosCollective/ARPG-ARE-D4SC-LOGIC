using System;
using System.Globalization;

namespace AreArpg.Core
{
    /// <summary>Serach's wares (owner template ASCHENWACHT chapters 10 and 14; owner decisions 2026-12-08, #181).</summary>
    public enum SerachWare { LanternOil, BrassPendant, LanternCore }

    /// <summary>What a ware is to the wanderer right now. FlaskFull: the oil while the healing flask has no empty slot (#277).</summary>
    public enum SerachOffer { Unavailable, Buyable, TooExpensive, AlreadyOwned, FlaskFull }

    /// <summary>
    /// The deeds that earn Wärme. Each source is read from a value the save already holds; no "earned" number is stored. A
    /// later source is one more member here and one more case in <see cref="SerachWarmth.From"/>; quest code stays untouched.
    /// </summary>
    public enum SerachWarmthSource { NamesSpoken, EmbersReturned }

    /// <summary>
    /// Wärme, Serach's price (template chapter 10: "erledigte Aufgaben, zurückgebrachte Namen"): earned only by deeds, namely
    /// the names spoken aloud (names_preserved, 0 to 3) and the memory sparks returned at the quest's completion
    /// (embers_returned, 0 to 3), so at most 6 today.
    /// </summary>
    public static class SerachWarmth
    {
        private static readonly SerachWarmthSource[] Sources = (SerachWarmthSource[])Enum.GetValues(typeof(SerachWarmthSource));

        public static int From(SerachWarmthSource source, CharacterProgression p)
        {
            if (p == null) return 0;
            switch (source)
            {
                case SerachWarmthSource.NamesSpoken: return p.SerachNamesPreserved;
                case SerachWarmthSource.EmbersReturned: return p.SerachEmbersReturned;
                default: return 0;
            }
        }

        /// <summary>The sum of every source, derived on each call.</summary>
        public static int Earned(CharacterProgression p)
        {
            int sum = 0;
            foreach (var source in Sources) sum += From(source, p);
            return sum;
        }
    }

    /// <summary>
    /// Serach's trade (#181). Prices are "knapp, sehr knapp" (owner): even the best outcome, 6 Wärme, buys only a small part.
    /// The effects use existing systems only: the oil is one small heal potion in the existing pack, used through the existing
    /// flask; the pendant is a fixed regional belt piece with a little physical protection; the lantern core is recorded here
    /// and only brightens the hero's lantern light in the runtime. Serach's lines are the template's chapter 10 word for word;
    /// the remaining labels are short neutral UI words.
    /// </summary>
    public static class SerachTrade
    {
        public const string Contract = "AshenCrypt.Lore.Aschenwacht.SerachHandel.v1";
        /// <summary>The spending side only, absent until the first purchase (existing saves stay byte-identical).</summary>
        public const string Section = "serach.warmth";

        /// <summary>
        /// The price list of token version 1. A later rebalance writes a new token version with its own list; version 1 tokens
        /// keep these prices and their explicit spent value, so an old save never fails "spent ≤ earned" after a price change.
        /// </summary>
        private const int OilPrice = 2, PendantPrice = 4, CorePrice = 5;
        public static int Price(SerachWare ware) =>
            ware == SerachWare.LanternOil ? OilPrice : ware == SerachWare.BrassPendant ? PendantPrice : CorePrice;
        /// <summary>The oil can be bought again while Wärme lasts; pendant and core once.</summary>
        public static bool OneTime(SerachWare ware) => ware != SerachWare.LanternOil;
        public static string Name(SerachWare ware) =>
            ware == SerachWare.LanternOil ? "Laternenöl" : ware == SerachWare.BrassPendant ? RegionalRelics.Name(Pendant) : "Laternenkern";

        /// <summary>The authored regional piece Serach hands over (granted only, never found in the world).</summary>
        public const RegionalRelic Pendant = RegionalRelic.S_Messinganhaenger;
        /// <summary>
        /// Physical protection while worn, in basis points: the smallest step any worn piece gives today, leather (1500) in a
        /// 10 % slot (hands or feet, ArmorRules weight 1000).
        /// </summary>
        public const int PendantProtectionBp = 150;
        /// <summary>The oil heals like the small heal potion: 200 health, as the crypt shrine (CraftingRules.HealAmount).</summary>
        public const PotionTier OilTier = PotionTier.Small;

        // Owner template ASCHENWACHT, chapter 10 "Händlerdialoge", word for word.
        public static readonly string[] Opening =
        {
            "Ich besitze keine Dinge, die du brauchst.",
            "Nur Dinge, die dich länger leben lassen könnten.",
            "Das ist nicht dasselbe."
        };
        public const string OilQuestion = "Was ist das für ein Öl?";
        public static readonly string[] OilAnswer =
        {
            "Aus den Tränen einer Stadt, die niemand mehr findet.",
            "Es brennt nicht lange.",
            "Aber lange genug, um eine falsche Tür zu erkennen."
        };
        public static readonly string[] PendantWords =
        {
            "Trag es nicht am Herzen.",
            "Dort ist es zu nah an deinen eigenen Lügen."
        };
        public const string Decline = "Zu teuer.";
        public static readonly string[] DeclineReply =
        {
            "Dann bezahle mit Zeit.",
            "Zeit ist die Währung, die jeder besitzt und niemand zählen kann."
        };

        // Neutral UI labels (no lore).
        public const string TradeLabel = "Handel", BuyLabel = "Kaufen", BackLabel = "Zurück", AlreadyReceived = "Bereits erhalten";
        public static string WarmthLabel(int warmth) => "Wärme: " + warmth.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The section "serach.warmth" version 1: "1,S,O,P,C". S is the Wärme spent, stored explicitly; O the oils bought; P and
    /// C are 1 once the pendant or the lantern core was bought. Canonical decimals of at most nine digits; S is exactly what
    /// these purchases cost at version 1 prices, and a record without any purchase does not exist.
    /// </summary>
    internal readonly struct SerachTradeRecord
    {
        public readonly int Spent, Oil;
        public readonly bool Pendant, Core;

        private SerachTradeRecord(int spent, int oil, bool pendant, bool core) { Spent = spent; Oil = oil; Pendant = pendant; Core = core; }

        public int Count(SerachWare ware) => ware == SerachWare.LanternOil ? Oil : ware == SerachWare.BrassPendant ? (Pendant ? 1 : 0) : (Core ? 1 : 0);

        public SerachTradeRecord With(SerachWare ware) => new SerachTradeRecord(Spent + SerachTrade.Price(ware),
            Oil + (ware == SerachWare.LanternOil ? 1 : 0), Pendant || ware == SerachWare.BrassPendant, Core || ware == SerachWare.LanternCore);

        public string Token => "1," + Spent.ToString(CultureInfo.InvariantCulture) + "," + Oil.ToString(CultureInfo.InvariantCulture) + "," +
            (Pendant ? "1" : "0") + "," + (Core ? "1" : "0");

        public static bool TryRead(string token, out SerachTradeRecord record)
        {
            record = default(SerachTradeRecord);
            if (token == null) return false;
            string[] f = token.Split(',');
            if (f.Length != 5 || f[0] != "1" || !Decimal(f[1], out int spent) || !Decimal(f[2], out int oil) ||
                f[3] != "0" && f[3] != "1" || f[4] != "0" && f[4] != "1") return false;
            var read = new SerachTradeRecord(spent, oil, f[3] == "1", f[4] == "1");
            long cost = (long)oil * SerachTrade.Price(SerachWare.LanternOil) + (read.Pendant ? SerachTrade.Price(SerachWare.BrassPendant) : 0) +
                (read.Core ? SerachTrade.Price(SerachWare.LanternCore) : 0);
            if (spent == 0 || cost != spent || read.Token != token) return false;
            record = read;
            return true;
        }

        private static bool Decimal(string text, out int value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text) || text.Length > 9 || text.Length > 1 && text[0] == '0') return false;
            foreach (char c in text) if (c < '0' || c > '9') return false;
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }
    }

    public sealed partial class CharacterProgression
    {
        internal bool TryGetSerachTrade(out SerachTradeRecord record)
        {
            record = default(SerachTradeRecord);
            return TryGetSection(SerachTrade.Section, out string value) && SerachTradeRecord.TryRead(value, out record);
        }

        /// <summary>Wärme earned by deeds, derived from the quest's saved values on every read.</summary>
        public int SerachWarmthEarned => SerachWarmth.Earned(this);
        /// <summary>Wärme paid so far, as stored at purchase time.</summary>
        public int SerachWarmthSpent => TryGetSerachTrade(out var record) ? record.Spent : 0;
        public int SerachWarmthLeft => Math.Max(0, SerachWarmthEarned - SerachWarmthSpent);
        /// <summary>How often a ware was bought (the oil may have been drunk since; the pack owns it).</summary>
        public int SerachWareCount(SerachWare ware) => TryGetSerachTrade(out var record) ? record.Count(ware) : 0;
        /// <summary>The lantern core: recorded here, shown by the runtime as a brighter hero light; no rule reads it.</summary>
        public bool SerachLanternCoreOwned => TryGetSerachTrade(out var record) && record.Core;

        internal ulong? SerachWarmthHash => TryGetSection(SerachTrade.Section, out string value) ? HashText(value) : (ulong?)null;

        internal void RecordSerachPurchase(SerachTradeRecord record) { SetSection(SerachTrade.Section, record.Token); }

        /// <summary>The pendant is owned only beside a purchase record (checked for every format, also without sections).</summary>
        internal bool SerachPendantMatchesTrade => TryGetSection(SerachTrade.Section, out _) || !Equipment.OwnsRegionalRelic(SerachTrade.Pendant);

        /// <summary>
        /// Runs on every load after the quest is restored: a canonical record from someone Serach has met that spends no more
        /// than the deeds earned, and the pendant exists exactly when it was bought. Without the section nothing was bought.
        /// </summary>
        private bool RestoreSerachWarmth()
        {
            bool pendant = Equipment.OwnsRegionalRelic(SerachTrade.Pendant);
            if (!TryGetSection(SerachTrade.Section, out string value)) return !pendant;
            return SerachTradeRecord.TryRead(value, out var record) && SerachFirstMeeting && record.Pendant == pendant &&
                record.Spent <= SerachWarmthEarned;
        }
    }

    public sealed partial class ArenaSimulation
    {
        /// <summary>Within Serach's reach: today his place in the court. A later place for him changes only this.</summary>
        private bool InSerachReach => CanSpeakToSerach;

        /// <summary>Quest progress comes before trade (template chapter 16): Serach waits for an open report or the return.</summary>
        private static bool SerachQuestWaits(SerachQuestProgress p) => !p.Completed && (p.ReturnDue ||
            p.ReportPending(SerachSite.BellGuard) || p.ReportPending(SerachSite.ChildChapel) || p.ReportPending(SerachSite.OpenGrave));

        /// <summary>
        /// Serach trades with the wanderer he has met once the lantern quest is accepted (the only source of Wärme today) and
        /// nothing of it waits for him.
        /// </summary>
        public bool CanTradeWithSerach => InSerachReach && Progression.SerachFirstMeeting &&
            Progression.TryGetSerachProgress(out var progress) && !SerachQuestWaits(progress);

        /// <summary>
        /// The price answers first; the oil, a heal potion, then also needs an empty slot in the healing flask (#277): while
        /// the flask is full it is not for sale.
        /// </summary>
        public SerachOffer SerachWareOffer(SerachWare ware)
        {
            if (ware < SerachWare.LanternOil || ware > SerachWare.LanternCore || !CanTradeWithSerach) return SerachOffer.Unavailable;
            if (SerachTrade.OneTime(ware) && Progression.SerachWareCount(ware) != 0) return SerachOffer.AlreadyOwned;
            if (Progression.SerachWarmthLeft < SerachTrade.Price(ware)) return SerachOffer.TooExpensive;
            return ware == SerachWare.LanternOil && !Progression.Crafting.HasRoomFor(PotionType.Heal) ? SerachOffer.FlaskFull : SerachOffer.Buyable;
        }

        /// <summary>
        /// One purchase: the good goes to its existing owner (the flask, the regional pieces) or, for the core, to the record;
        /// the record stores what was paid, only once the good was accepted. Nothing enters Serach's memory or the quest.
        /// </summary>
        public bool TryBuyFromSerach(SerachWare ware)
        {
            if (SerachWareOffer(ware) != SerachOffer.Buyable) return false;
            var p = Progression;
            p.TryGetSerachTrade(out var record);
            if (ware == SerachWare.BrassPendant && !p.Equipment.ClaimRegionalRelic(p, SerachTrade.Pendant)) return false;
            if (ware == SerachWare.LanternOil && !p.Crafting.AddPotion(PotionType.Heal, SerachTrade.OilTier)) return false;
            p.RecordSerachPurchase(record.With(ware));
            return true;
        }
    }
}
