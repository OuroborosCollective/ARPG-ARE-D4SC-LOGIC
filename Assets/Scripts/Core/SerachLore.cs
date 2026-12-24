using System;
using System.Linq;
using AshenCrypt.MemoryForge;

namespace AreArpg.Core
{
    /// <summary>
    /// hero_memory_state of the owner template ASCHENWACHT (#180): what the awakened figure itself recalls of its past in
    /// this run. It is the figure's memory, kept apart from player knowledge and from what Serach remembers.
    /// </summary>
    public enum HeroMemoryState { Empty, Fragmented, Awakening }

    /// <summary>bell_state of the owner template: the bell of Aschenwacht.</summary>
    public enum BellState { Silent, Ringing, Broken }

    /// <summary>The kinds of NPC dialogue the priority rule orders (owner template chapter 16, #180).</summary>
    public enum DialogueKind { None, Ambient, Conversation, Trade, Quest, Confrontation, FinalDecision }

    /// <summary>
    /// One priority rule for every speaker: final decision, confrontation and quest come before trade and ordinary
    /// conversation, and those before ambient barks. An important dialogue (quest and above) is never interrupted, an ambient
    /// line never interrupts anything. Trade and ordinary conversation share a rank: the template orders neither before the other.
    /// </summary>
    public static class DialoguePriority
    {
        public static int Rank(DialogueKind kind)
        {
            switch (kind)
            {
                case DialogueKind.FinalDecision: return 5;
                case DialogueKind.Confrontation: return 4;
                case DialogueKind.Quest: return 3;
                case DialogueKind.Trade: case DialogueKind.Conversation: return 2;
                case DialogueKind.Ambient: return 1;
                default: return 0;
            }
        }

        public static bool IsImportant(DialogueKind kind) => Rank(kind) >= Rank(DialogueKind.Quest);

        /// <summary>May <paramref name="candidate"/> begin while <paramref name="active"/> runs?</summary>
        public static bool MayStart(DialogueKind candidate, DialogueKind active) =>
            candidate != DialogueKind.None && (active == DialogueKind.None ||
                candidate != DialogueKind.Ambient && !IsImportant(active) && Rank(candidate) > Rank(active));

        /// <summary>The pending dialogue to present first: the highest rank; among equals the one listed first.</summary>
        public static DialogueKind First(params DialogueKind[] pending)
        {
            var best = DialogueKind.None;
            if (pending == null) return best;
            foreach (var kind in pending) if (Rank(kind) > Rank(best)) best = kind;
            return best;
        }
    }

    public enum SerachLoreLine { None, Topics, WarningKnow, WarningMemory, Past, Hero, QueenWho, QueenCrypt, GuardWhy, GuardRelease, GuardProclaimed }
    public enum SerachLoreAnswer { OpenTopics, AskKnow, SayNoMemory, AskPast, ClaimHero, AskQueen, AskQueenCrypt, AskGuard, AskRelease, AskProclaimed }

    /// <summary>Everything Serach's lore dialogue and barks may depend on, read from the existing owners only.</summary>
    public readonly struct SerachLoreContext
    {
        /// <summary>Within talking reach in Aschenwacht, alive.</summary>
        public readonly bool InReach;
        /// <summary>Close enough to hear him speak to himself.</summary>
        public readonly bool InEarshot;
        /// <summary>Serach's own memory of the first meeting (never hearsay or another resident's memory).</summary>
        public readonly bool Met;
        /// <summary>Serach's own memory of having given the first warning.</summary>
        public readonly bool Warned;
        /// <summary>Serach's own memory of the wanderer asking about his past.</summary>
        public readonly bool PastTold;
        public readonly HeroMemoryState Memory;
        /// <summary>The wanderer has heard the name of the Ash Queen from a source of this world.</summary>
        public readonly bool KnowsQueenName;
        /// <summary>The wanderer has looked at the bell guard (trace "Die letzte Wache").</summary>
        public readonly bool KnowsBellGuard;
        public readonly BellState Bell;
        /// <summary>Serach's current form; the human and the wickwarden share every page and bark.</summary>
        public readonly SerachRole Role;
        /// <summary>A dead Serach keeps the archive but offers no page and no bark.</summary>
        public readonly SerachLife Life;

        public SerachLoreContext(bool inReach, bool inEarshot, bool met, bool warned, bool pastTold, HeroMemoryState memory,
            bool knowsQueenName, bool knowsBellGuard, BellState bell, SerachRole role = SerachRole.Wickwarden,
            SerachLife life = SerachLife.Alive)
        {
            InReach = inReach; InEarshot = inEarshot; Met = met; Warned = warned; PastTold = pastTold; Memory = memory;
            KnowsQueenName = knowsQueenName; KnowsBellGuard = knowsBellGuard; Bell = bell; Role = role; Life = life;
        }
    }

    /// <summary>
    /// Serach's authored lore (owner template ASCHENWACHT chapters 8, 9 and 11; #180). The rules only open and order texts:
    /// nothing here reveals the wanderer's origin, grants knowledge to anyone or changes a reward, trust or passage. What he has
    /// told is kept as his own memory in the existing NPC memory archive.
    /// </summary>
    public static class SerachLore
    {
        public const string Speaker = "resident.serach";
        public const string MeetingContext = "serach.first_meeting";
        public const string TopicPrefix = "serach.lore.";
        public const string WarningContext = "serach.lore.warning", PastContext = "serach.lore.past", HeroContext = "serach.lore.hero",
            QueenContext = "serach.lore.queen", GuardContext = "serach.lore.bellguard";
        internal static readonly string[] TopicContexts = { WarningContext, PastContext, HeroContext, QueenContext, GuardContext };
        internal const int TopicImportance = 4000;

        /// <summary>Trace "Das Banner des Ordens": "Du erkennst es, bevor du weißt, woher." – the only recognition the figure has.</summary>
        public const int RecognitionTraceId = 1;
        /// <summary>Trace "Die letzte Wache": the bell guard in full armour beside Serach.</summary>
        public const int BellGuardTraceId = 6;

        /// <summary>He speaks low; ambient lines are heard within six metres of him.</summary>
        public const long EarshotMm = 6000;
        public const int BarkCount = 10;
        /// <summary>Bark slots lie 600 ticks apart, each shifted by up to 150 ticks: gaps of 300..900 ticks (30..90 s).</summary>
        public const ulong BarkSpacingTicks = 600, BarkJitterTicks = 150;
        public const ulong BarkMinGapTicks = BarkSpacingTicks - 2 * BarkJitterTicks, BarkMaxGapTicks = BarkSpacingTicks + 2 * BarkJitterTicks;
        /// <summary>Bark 2 "Die Glocke ist still ..." holds only while the bell is silent.</summary>
        public const int SilentBellBark = 1;
        /// <summary>Bark 7 "Du hast wieder diesen Blick ..." needs a look he has seen before: the question about the past.</summary>
        public const int LookAgainBark = 6;
        private const ulong OrderSalt = 0x5E7AC4B0UL;

        /// <summary>Whether the answer is offered on the shown page. Every topic needs the first meeting and talking reach.</summary>
        public static bool Offers(in SerachLoreContext c, SerachLoreLine line, SerachLoreAnswer answer)
        {
            if (!c.InReach || !c.Met || c.Life != SerachLife.Alive) return false;
            switch (answer)
            {
                case SerachLoreAnswer.OpenTopics: return line == SerachLoreLine.None;
                case SerachLoreAnswer.AskKnow: return line == SerachLoreLine.Topics;
                case SerachLoreAnswer.SayNoMemory: return line == SerachLoreLine.WarningKnow && c.Warned;
                // The first warning comes first; the past only once the figure itself recognised something.
                case SerachLoreAnswer.AskPast: return line == SerachLoreLine.Topics && c.Warned && c.Memory >= HeroMemoryState.Fragmented;
                case SerachLoreAnswer.ClaimHero: return line == SerachLoreLine.Topics && c.Warned;
                // A name nobody spoke cannot be asked about.
                case SerachLoreAnswer.AskQueen: return line == SerachLoreLine.Topics && c.Warned && c.KnowsQueenName;
                case SerachLoreAnswer.AskQueenCrypt: return line == SerachLoreLine.QueenWho && c.Warned && c.KnowsQueenName;
                case SerachLoreAnswer.AskGuard: return line == SerachLoreLine.Topics && c.KnowsBellGuard;
                case SerachLoreAnswer.AskRelease: return line == SerachLoreLine.GuardWhy && c.KnowsBellGuard;
                case SerachLoreAnswer.AskProclaimed: return line == SerachLoreLine.GuardRelease && c.KnowsBellGuard;
                default: return false;
            }
        }

        public static SerachLoreLine Reply(SerachLoreAnswer answer)
        {
            switch (answer)
            {
                case SerachLoreAnswer.OpenTopics: return SerachLoreLine.Topics;
                case SerachLoreAnswer.AskKnow: return SerachLoreLine.WarningKnow;
                case SerachLoreAnswer.SayNoMemory: return SerachLoreLine.WarningMemory;
                case SerachLoreAnswer.AskPast: return SerachLoreLine.Past;
                case SerachLoreAnswer.ClaimHero: return SerachLoreLine.Hero;
                case SerachLoreAnswer.AskQueen: return SerachLoreLine.QueenWho;
                case SerachLoreAnswer.AskQueenCrypt: return SerachLoreLine.QueenCrypt;
                case SerachLoreAnswer.AskGuard: return SerachLoreLine.GuardWhy;
                case SerachLoreAnswer.AskRelease: return SerachLoreLine.GuardRelease;
                case SerachLoreAnswer.AskProclaimed: return SerachLoreLine.GuardProclaimed;
                default: return SerachLoreLine.None;
            }
        }

        /// <summary>The published reply of the completed lantern quest, by its ending; null before an ending exists.</summary>
        public static string CompletedLineKey(SerachQuestEnding ending)
        {
            switch (ending)
            {
                case SerachQuestEnding.Good: return "return.good.reply";
                case SerachQuestEnding.Neutral: return "return.neutral.reply";
                case SerachQuestEnding.Dark: return "return.dark.reply";
                default: return null;
            }
        }

        /// <summary>The memory a topic's opening question leaves with Serach; later pages leave none.</summary>
        public static string MemoryContext(SerachLoreAnswer answer)
        {
            switch (answer)
            {
                case SerachLoreAnswer.AskKnow: return WarningContext;
                case SerachLoreAnswer.AskPast: return PastContext;
                case SerachLoreAnswer.ClaimHero: return HeroContext;
                case SerachLoreAnswer.AskQueen: return QueenContext;
                case SerachLoreAnswer.AskGuard: return GuardContext;
                default: return null;
            }
        }

        /// <summary>Ambient lines follow the first meeting; two of them depend on the bell and on Serach's memory.</summary>
        public static bool BarkEligible(int bark, in SerachLoreContext c) =>
            bark >= 0 && bark < BarkCount && c.Met && c.Life == SerachLife.Alive &&
            (bark != SilentBellBark || c.Bell == BellState.Silent) &&
            (bark != LookAgainBark || c.PastTold);

        /// <summary>The bark slot that starts exactly on <paramref name="tick"/>, or 0.</summary>
        public static ulong BarkSlot(ulong seed, ulong tick)
        {
            ulong slot = (tick + BarkJitterTicks) / BarkSpacingTicks;
            return slot != 0 && BarkTick(seed, slot) == tick ? slot : 0;
        }

        /// <summary>The tick of a bark slot (from 1): its 600-tick mark shifted by -150..+150 ticks from the seed.</summary>
        public static ulong BarkTick(ulong seed, ulong slot)
        {
            if (slot == 0) throw new ArgumentOutOfRangeException(nameof(slot));
            return slot * BarkSpacingTicks - BarkJitterTicks + Mix(seed, slot) % (2 * BarkJitterTicks + 1);
        }

        /// <summary>
        /// The ambient line (0..9) Serach speaks on this tick, or -1: only in a slot, within earshot, after the first meeting and
        /// while no dialogue runs. Slots follow the seed's order, with ineligible lines replaced within the same alternating
        /// group. Adjacent slots never repeat a line, even when eligibility changes.
        /// </summary>
        public static int BarkAt(ulong seed, ulong tick, in SerachLoreContext c, DialogueKind active)
        {
            ulong slot = BarkSlot(seed, tick);
            if (slot == 0 || !c.InEarshot || !c.Met || c.Life != SerachLife.Alive ||
                !DialoguePriority.MayStart(DialogueKind.Ambient, active)) return -1;
            int[] order = BarkOrder(seed);
            int pick = (int)(slot % (ulong)order.Length);
            // The ten lines split into two groups of five; at most two lines can be ineligible.
            // Keep fallback choices in the slot's group so consecutive slots cannot choose the same line.
            for (int offset = 0; offset < order.Length; offset += 2)
            {
                int bark = order[(pick + offset) % order.Length];
                if (BarkEligible(bark, c)) return bark;
            }
            return -1;
        }

        /// <summary>The seed's fixed order of the ten lines (Fisher-Yates over a SplitMix64 stream).</summary>
        public static int[] BarkOrder(ulong seed)
        {
            var order = new int[BarkCount];
            for (int i = 0; i < BarkCount; i++) order[i] = i;
            for (int i = BarkCount - 1; i > 0; i--)
            {
                int j = (int)(Mix(seed, OrderSalt + (ulong)i) % (ulong)(i + 1));
                int swap = order[i]; order[i] = order[j]; order[j] = swap;
            }
            return order;
        }

        private static ulong Mix(ulong seed, ulong salt)
        {
            unchecked
            {
                ulong z = seed ^ (salt * 0x9E3779B97F4A7C15UL) ^ 0xA5E1C0DE5E7AC4B1UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        internal static bool IsTopicEvent(MemoryEvent ev)
        {
            if (ev.Kind != MemoryKind.SemanticClaim || ev.Actor != "player" || ev.Target != Speaker || !ev.Essential ||
                ev.Importance != TopicImportance || ev.CauseEventId.HasValue) return false;
            for (int axis = 0; axis < 8; axis++) if (ev.Impact[(RelationshipAxis)axis] != 0) return false;
            return true;
        }
    }

    /// <summary>Stable authoring IDs of Serach's lore and barks; separate from the lantern quest's binding.</summary>
    public static class AuthoredSerachLoreBinding
    {
        public const string Contract = "AshenCrypt.Fadenwerk.SerachLore.v1";
        public const string DialogueId = "ashen.serach.lore";
        public const string BarksDialogueId = "ashen.serach.barks";
        public static readonly string[] Keys =
        {
            "topics.ask", "topics.line",
            "warning.ask", "warning.line", "warning.memory.ask", "warning.memory.line",
            "past.ask", "past.line", "hero.ask", "hero.line",
            "queen.ask", "queen.line", "queen.crypt.ask", "queen.crypt.line",
            "guard.ask", "guard.line", "guard.release.ask", "guard.release.line", "guard.proclaimed.ask", "guard.proclaimed.line"
        };
        public static readonly string[] BarkKeys =
            { "bark.01", "bark.02", "bark.03", "bark.04", "bark.05", "bark.06", "bark.07", "bark.08", "bark.09", "bark.10" };

        /// <summary>The published key list: lore keys, then the ten barks.</summary>
        public static string[] PublishedKeys() => Keys.Concat(BarkKeys).ToArray();

        public static string LineKey(SerachLoreLine line)
        {
            switch (line)
            {
                case SerachLoreLine.Topics: return "topics.line";
                case SerachLoreLine.WarningKnow: return "warning.line";
                case SerachLoreLine.WarningMemory: return "warning.memory.line";
                case SerachLoreLine.Past: return "past.line";
                case SerachLoreLine.Hero: return "hero.line";
                case SerachLoreLine.QueenWho: return "queen.line";
                case SerachLoreLine.QueenCrypt: return "queen.crypt.line";
                case SerachLoreLine.GuardWhy: return "guard.line";
                case SerachLoreLine.GuardRelease: return "guard.release.line";
                case SerachLoreLine.GuardProclaimed: return "guard.proclaimed.line";
                default: return null;
            }
        }

        public static string AnswerKey(SerachLoreAnswer answer)
        {
            switch (answer)
            {
                case SerachLoreAnswer.OpenTopics: return "topics.ask";
                case SerachLoreAnswer.AskKnow: return "warning.ask";
                case SerachLoreAnswer.SayNoMemory: return "warning.memory.ask";
                case SerachLoreAnswer.AskPast: return "past.ask";
                case SerachLoreAnswer.ClaimHero: return "hero.ask";
                case SerachLoreAnswer.AskQueen: return "queen.ask";
                case SerachLoreAnswer.AskQueenCrypt: return "queen.crypt.ask";
                case SerachLoreAnswer.AskGuard: return "guard.ask";
                case SerachLoreAnswer.AskRelease: return "guard.release.ask";
                case SerachLoreAnswer.AskProclaimed: return "guard.proclaimed.ask";
                default: return null;
            }
        }

        public static string BarkKey(int bark) => bark >= 0 && bark < BarkKeys.Length ? BarkKeys[bark] : null;
    }

    public sealed partial class CharacterProgression
    {
        /// <summary>A topic Serach remembers himself: his own acquisition of the recorded event, no hearsay, no other mind.</summary>
        public bool SerachRemembers(string context) => Social.Forge?.Archive.Get(SerachLore.Speaker)?.Known.Any(k =>
            k.Origin == KnowledgeOrigin.Self && k.Event.Context == context && SerachLore.IsTopicEvent(k.Event)) == true;

        /// <summary>
        /// serach_trust 0..100: the trust axis of Serach's existing relationship to the wanderer (#155). Only events in the archive
        /// that Serach actually knows move it, weighted by how he learned them; nothing is stored or rolled here.
        /// </summary>
        public int SerachTrust
        {
            get
            {
                var serach = Social.Forge?.Archive.Get(SerachLore.Speaker);
                int trust = serach == null ? 0 : serach.RelationshipTo("player").Trust;
                return trust <= 0 ? 0 : Math.Min(100, trust / 100);
            }
        }

        /// <summary>
        /// hero_memory_state: the figure's own memory from what it met in this run. The banner of the order is the one recognition
        /// it has had ("Du erkennst es, bevor du weißt, woher."). Only the ordered memories end in recognition.
        /// </summary>
        public HeroMemoryState HeroMemory =>
            Vey.Has(SerachLead.Throne) ? HeroMemoryState.Awakening :
            Vey.Has(SerachLead.Schlot) || (CourtTracesRead & (1 << SerachLore.RecognitionTraceId)) != 0 ? HeroMemoryState.Fragmented : HeroMemoryState.Empty;

        /// <summary>The wanderer looked at the bell guard standing beside Serach.</summary>
        public bool HeroHasSeenBellGuard => (CourtTracesRead & (1 << SerachLore.BellGuardTraceId)) != 0;

        public bool HeroKnowsAshQueenName => Vey.Has(SerachLead.Chronicle);
        public BellState Bell => Vey.Has(SerachLead.Ring) ? BellState.Ringing :
            Vey.Has(SerachLead.Shatter) ? BellState.Broken : BellState.Silent;

        /// <summary>Traces read in this run: live while in Aschenwacht, otherwise the archived visit.</summary>
        internal int CourtTracesRead =>
            InCourt ? CourtTraces :
            TryGetSection(CourtVisitSection, out string token) && token.Length >= 3 &&
                ReadCourtToken(token.Substring(3), out int traces, out _, out _) ? traces : 0;

        /// <summary>
        /// Serach's topic memories must be his own, unique, follow his first meeting and, past the warning, the warning itself.
        /// Runs on every load of an archive.
        /// </summary>
        internal bool RestoreSerachLore()
        {
            var archive = Social.Forge?.Archive;
            if (archive == null) return true;
            if (!new SerachHistory().Replay(this, archive, false)) return false;
            var serach = archive.Get(SerachLore.Speaker);
            bool met = false, warned = false;
            int seen = 0;
            foreach (var ev in archive.Events)
            {
                if (!met && ev.Kind == MemoryKind.Greeting && ev.Actor == "player" && ev.Target == SerachLore.Speaker &&
                    ev.Context == SerachLore.MeetingContext && serach?.Knowledge(ev.Id)?.Origin == KnowledgeOrigin.Self) met = true;
                if (!ev.Context.StartsWith(SerachLore.TopicPrefix, StringComparison.Ordinal)) continue;
                int topic = Array.IndexOf(SerachLore.TopicContexts, ev.Context);
                bool needsWarning = ev.Context != SerachLore.WarningContext && ev.Context != SerachLore.GuardContext;
                if (topic < 0 || (seen & (1 << topic)) != 0 || !SerachLore.IsTopicEvent(ev) ||
                    serach?.Knowledge(ev.Id)?.Origin != KnowledgeOrigin.Self || !met || needsWarning && !warned) return false;
                seen |= 1 << topic;
                if (ev.Context == SerachLore.WarningContext) warned = true;
            }
            return true;
        }
    }

    public sealed partial class ArenaSimulation
    {
        public SerachLoreContext SerachLoreContext => new SerachLoreContext(
            CanSpeakToSerach,
            InCourt && !GameOver && Near(CourtLore.SerachXmm, CourtLore.SerachZmm, SerachLore.EarshotMm),
            Progression.SerachFirstMeeting,
            Progression.SerachRemembers(SerachLore.WarningContext),
            Progression.SerachRemembers(SerachLore.PastContext),
            Progression.HeroMemory,
            Progression.HeroKnowsAshQueenName,
            Progression.HeroHasSeenBellGuard,
            Progression.Bell,
            Progression.SerachPerson.Role,
            Progression.SerachPerson.Life);

        public bool CanAnswerSerachLore(SerachLoreLine line, SerachLoreAnswer answer) =>
            SerachLore.Offers(SerachLoreContext, line, answer);

        /// <summary>
        /// One lore answer on the shown page. A topic's opening question is remembered by Serach once; asking again, reading on or a
        /// refused answer changes nothing.
        /// </summary>
        public bool TryAnswerSerachLore(SerachLoreLine line, SerachLoreAnswer answer, out SerachLoreLine reply)
        {
            reply = line;
            if (!CanAnswerSerachLore(line, answer)) return false;
            string context = SerachLore.MemoryContext(answer);
            if (context != null && !Progression.SerachRemembers(context))
            {
                var forge = Progression.Social.Forge;
                var told = forge.Archive.Append(MemoryKind.SemanticClaim, "player", SerachLore.Speaker, forge.ProcessedTicks,
                    SerachLore.TopicImportance, true, context, new RelationshipChange());
                forge.Archive.Perceive(SerachLore.Speaker, told.Id, KnowledgeOrigin.Self, forge.ProcessedTicks, null);
            }
            reply = SerachLore.Reply(answer);
            return true;
        }

        /// <summary>The ambient line Serach speaks on the current tick (0..9), or -1. Changes nothing.</summary>
        public int SerachBark(DialogueKind active) =>
            SerachLore.BarkSlot(_runSeed, CurrentTick) == 0 ? -1 : SerachLore.BarkAt(_runSeed, CurrentTick, SerachLoreContext, active);
    }
}
