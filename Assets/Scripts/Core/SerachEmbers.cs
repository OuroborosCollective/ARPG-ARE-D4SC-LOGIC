using System;
using System.Collections.Generic;
using System.Linq;
using AshenCrypt.MemoryForge;

namespace AreArpg.Core
{
    /// <summary>
    /// The four places of Serach's lantern quest "Der Docht, der nicht erlischt" (owner template ASCHENWACHT, chapter 5) in the
    /// order the template numbers them: read the name at the broken north grave, take the first ember from the Glockenwacht,
    /// the second from the sealed child chapel and the third from an open grave. The template's own lines hold only in this
    /// order ("Du hast den ersten gefunden", "Der dritte Funke lag in einem offenen Grab"), so the order is a rule.
    /// </summary>
    public enum SerachSite { NorthGrave, BellGuard, ChildChapel, OpenGrave }

    /// <summary>What the wanderer does at an ember (owner decision 2026-12-07).</summary>
    public enum SerachEmberChoice { SpeakAndTake, Take, Extinguish }

    /// <summary>One ember as the save keeps it: untouched, taken after its name was spoken, taken in silence, or its name
    /// extinguished, which loses the ember.</summary>
    public enum SerachEmberState { Untouched, Spoken, Silent, Extinguished }

    /// <summary>Internal IDs of the template's three completion variants (chapter 7); they judge neither Serach nor anyone else.</summary>
    public enum SerachQuestEnding { None, Good, Neutral, Dark }

    /// <summary>Where the places lie, in court millimetres, derived from the court's existing art and walk grid.</summary>
    public static class SerachQuestSites
    {
        /// <summary>As at the child chapel's seal: each place is reached from the walkable cells beside it.</summary>
        public const long InteractionRadiusMm = 2200;
        /// <summary>The broken stone (Grabmal_Bruch) on the burial bed of the Totenhain's northernmost row: bed column 1, row 5
        /// of OssuaryAuthoring, blocked by ossuary_grid.py; its east and west sides are walkable.</summary>
        public const long NorthGraveXmm = -104000, NorthGraveZmm = 37000;
        /// <summary>The armoured Glockenwacht at the pilgrim path (station placement Glockenhof/Glockenwacht, trace 6).</summary>
        public const long BellGuardXmm = -410, BellGuardZmm = 58260;
        /// <summary>The apse of the sealed child chapel, taken only from inside the opened room.</summary>
        public const long ChildChapelXmm = 0, ChildChapelZmm = 65400;
        /// <summary>A low chest tomb (Grabmal_Grabplatte) in the Totenhain, bed column 3, row 2, south of the garden gate.</summary>
        public const long OpenGraveXmm = -54000, OpenGraveZmm = -11000;

        public static long Xmm(SerachSite site) => site == SerachSite.NorthGrave ? NorthGraveXmm : site == SerachSite.BellGuard ? BellGuardXmm :
            site == SerachSite.ChildChapel ? ChildChapelXmm : OpenGraveXmm;
        public static long Zmm(SerachSite site) => site == SerachSite.NorthGrave ? NorthGraveZmm : site == SerachSite.BellGuard ? BellGuardZmm :
            site == SerachSite.ChildChapel ? ChildChapelZmm : OpenGraveZmm;

        /// <summary>The stable ID shared with the Fadenwerk objective ashen.serach.ID and with Serach's memory.</summary>
        public static string Id(SerachSite site) => AuthoredSerachBinding.ObjectiveIds[(int)site];

        // Serach's memory of the quest (owner list: name spoken or extinguished, ember returned, completion).
        public static string NameContext(SerachSite site, bool spoken) => (spoken ? "serach.name.spoken." : "serach.name.extinguished.") + Id(site);
        public static string ReturnedContext(SerachSite site) => "serach.ember.returned." + Id(site);
        public static string CompletedContext(SerachQuestEnding ending) =>
            "serach.quest.completed." + (ending == SerachQuestEnding.Good ? "good" : ending == SerachQuestEnding.Neutral ? "neutral" : "dark");
    }

    /// <summary>The lantern quest's progress as the save token holds it; a value read from that token, never a second owner.</summary>
    public readonly struct SerachQuestProgress
    {
        public readonly bool NorthGraveRead, Completed;
        public readonly SerachEmberState Bell, Chapel, Grave;
        /// <summary>Bits 1, 2 and 4: the report about that ember (template chapter 6) was heard.</summary>
        public readonly int Heard;
        public readonly SerachQuestEnding Ending;

        internal SerachQuestProgress(bool northGraveRead, bool completed, SerachEmberState bell, SerachEmberState chapel,
            SerachEmberState grave, int heard, SerachQuestEnding ending)
        {
            NorthGraveRead = northGraveRead; Completed = completed; Bell = bell; Chapel = chapel; Grave = grave; Heard = heard; Ending = ending;
        }

        /// <summary>Accepted, nothing done yet (version 1 token "1,a").</summary>
        internal static readonly SerachQuestProgress Accepted = new SerachQuestProgress(false, false,
            SerachEmberState.Untouched, SerachEmberState.Untouched, SerachEmberState.Untouched, 0, SerachQuestEnding.None);

        public SerachEmberState Ember(SerachSite site) => site == SerachSite.BellGuard ? Bell : site == SerachSite.ChildChapel ? Chapel :
            site == SerachSite.OpenGrave ? Grave : SerachEmberState.Untouched;
        public static bool IsTaken(SerachEmberState ember) => ember == SerachEmberState.Spoken || ember == SerachEmberState.Silent;
        public static int ReportBit(SerachSite site) => site == SerachSite.BellGuard ? 1 : site == SerachSite.ChildChapel ? 2 : site == SerachSite.OpenGrave ? 4 : 0;
        public bool AllHandled => Bell != SerachEmberState.Untouched && Chapel != SerachEmberState.Untouched && Grave != SerachEmberState.Untouched;

        /// <summary>names_preserved (template chapter 16): names spoken before the ember was touched, 0 to 3.</summary>
        public int NamesPreserved => (Bell == SerachEmberState.Spoken ? 1 : 0) + (Chapel == SerachEmberState.Spoken ? 1 : 0) + (Grave == SerachEmberState.Spoken ? 1 : 0);
        /// <summary>Embers the wanderer took; Serach has them back only after the return (embers_returned).</summary>
        public int EmbersTaken => (IsTaken(Bell) ? 1 : 0) + (IsTaken(Chapel) ? 1 : 0) + (IsTaken(Grave) ? 1 : 0);

        /// <summary>Each report once, only about an ember the wanderer took and before the return.</summary>
        public bool ReportPending(SerachSite site) => !Completed && IsTaken(Ember(site)) && (Heard & ReportBit(site)) == 0;
        /// <summary>Every place handled and every report heard: Serach takes the embers back.</summary>
        public bool ReturnDue => !Completed && AllHandled &&
            !ReportPending(SerachSite.BellGuard) && !ReportPending(SerachSite.ChildChapel) && !ReportPending(SerachSite.OpenGrave);

        /// <summary>Owner decision 2026-12-07: an extinguished name loses its ember (dark); all three names spoken (good);
        /// all three embers back with a name passed over (neutral).</summary>
        public SerachQuestEnding ProjectedEnding => !AllHandled ? SerachQuestEnding.None :
            Bell == SerachEmberState.Extinguished || Chapel == SerachEmberState.Extinguished || Grave == SerachEmberState.Extinguished ? SerachQuestEnding.Dark :
            NamesPreserved == 3 ? SerachQuestEnding.Good : SerachQuestEnding.Neutral;

        /// <summary>The current Fadenwerk objective: 0 north grave, 1 Glockenwacht, 2 child chapel, 3 open grave, 4 return; -1 done.</summary>
        public int Objective => Completed ? -1 : !NorthGraveRead ? 0 : Bell == SerachEmberState.Untouched ? 1 :
            Chapel == SerachEmberState.Untouched ? 2 : Grave == SerachEmberState.Untouched ? 3 : 4;

        internal SerachQuestProgress WithNorthGraveRead() =>
            new SerachQuestProgress(true, false, Bell, Chapel, Grave, Heard, SerachQuestEnding.None);
        internal SerachQuestProgress With(SerachSite site, SerachEmberState ember) => new SerachQuestProgress(NorthGraveRead, false,
            site == SerachSite.BellGuard ? ember : Bell, site == SerachSite.ChildChapel ? ember : Chapel, site == SerachSite.OpenGrave ? ember : Grave,
            Heard, SerachQuestEnding.None);
        internal SerachQuestProgress Hearing(SerachSite site) =>
            new SerachQuestProgress(NorthGraveRead, false, Bell, Chapel, Grave, Heard | ReportBit(site), SerachQuestEnding.None);
        internal SerachQuestProgress Complete() => new SerachQuestProgress(true, true, Bell, Chapel, Grave, Heard, ProjectedEnding);

        private const string EmberCodes = "-stx", EndingCodes = "-gnd";

        /// <summary>
        /// serach.quest version 2, written from the first step after the acceptance (version 1 tokens stay byte-identical):
        /// "2,a,BCG,H" while the quest runs, "2,c,BCG,H,E" once Serach has the embers back. A version 2 token means the name at
        /// the north grave was read. B, C and G are the embers of the Glockenwacht, the child chapel and the open grave: '-'
        /// untouched, 's' taken after speaking the name, 't' taken without speaking it, 'x' name extinguished (ember lost).
        /// H is 0 to 7, the heard reports (bits 1, 2, 4); E is the completion variant 'g', 'n' or 'd'.
        /// </summary>
        internal string Token => !NorthGraveRead ? "1,a" : "2," + (Completed ? "c" : "a") + "," +
            EmberCodes[(int)Bell] + EmberCodes[(int)Chapel] + EmberCodes[(int)Grave] + "," + (char)('0' + Heard) +
            (Completed ? "," + EndingCodes[(int)Ending] : "");

        /// <summary>Read a token strictly; every combination the quest cannot reach is refused.</summary>
        internal static bool TryRead(string token, out SerachQuestProgress progress)
        {
            progress = default(SerachQuestProgress);
            if (token == "1,a") { progress = Accepted; return true; }
            if (token == null || token.Length != 9 && token.Length != 11 || token[0] != '2' || token[1] != ',' || token[3] != ',' || token[7] != ',')
                return false;
            bool completed = token[2] == 'c';
            if (!completed && token[2] != 'a' || completed != (token.Length == 11) || completed && token[9] != ',') return false;
            int bell = EmberCodes.IndexOf(token[4]), chapel = EmberCodes.IndexOf(token[5]), grave = EmberCodes.IndexOf(token[6]);
            int heard = token[8] - '0';
            if (bell < 0 || chapel < 0 || grave < 0 || heard < 0 || heard > 7) return false;
            // The embers are handled in the template's order: an untouched one is never followed by a handled one.
            if (bell == 0 && chapel != 0 || chapel == 0 && grave != 0) return false;
            var read = new SerachQuestProgress(true, false, (SerachEmberState)bell, (SerachEmberState)chapel, (SerachEmberState)grave,
                heard, SerachQuestEnding.None);
            // A report exists only about an ember the wanderer took (never about a lost or untouched one).
            for (var site = SerachSite.BellGuard; site <= SerachSite.OpenGrave; site++)
                if ((heard & ReportBit(site)) != 0 && !IsTaken(read.Ember(site))) return false;
            if (completed)
            {
                // The return needs every place handled and every report heard; the stored variant is the owner's rule.
                if (!read.ReturnDue || token[10] != EndingCodes[(int)read.ProjectedEnding]) return false;
                read = read.Complete();
            }
            // Every position was checked, so the token is canonical; reading allocates nothing (the projection asks every frame).
            progress = read;
            return true;
        }
    }

    public sealed partial class CharacterProgression
    {
        /// <summary>The running or completed lantern quest; false before the acceptance, after a refusal and for any other token.</summary>
        public bool TryGetSerachProgress(out SerachQuestProgress progress) => SerachQuestProgress.TryRead(SerachQuestToken, out progress);
        /// <summary>The current Fadenwerk objective (0 north grave to 4 return), -1 when the quest does not run.</summary>
        public int SerachQuestObjective => TryGetSerachProgress(out var p) ? p.Objective : -1;
        /// <summary>names_preserved (template chapter 16), 0 to 3: names spoken before an ember was touched.</summary>
        public int SerachNamesPreserved => TryGetSerachProgress(out var p) ? p.NamesPreserved : 0;
        /// <summary>embers_returned (template chapter 16), 0 to 3: embers Serach took back at the return; carried ones do not count.</summary>
        public int SerachEmbersReturned => TryGetSerachProgress(out var p) && p.Completed ? p.EmbersTaken : 0;
        /// <summary>The completion variant stored at the return; None before.</summary>
        public SerachQuestEnding SerachEnding => TryGetSerachProgress(out var p) ? p.Ending : SerachQuestEnding.None;
        /// <summary>Serach's dialogue state (template chapter 16); after the return he has nothing left to ask for.</summary>
        public string SerachDialogueState
        {
            get
            {
                string status = SerachQuestStatus;
                return status == "completed" ? AuthoredSerachBinding.PostRevelation :
                    status == "active" ? AuthoredSerachBinding.LanternQuest : AuthoredSerachBinding.FirstMeeting;
            }
        }

        private bool RestoreSerachProgress(string token) => SerachQuestProgress.TryRead(token, out var p) &&
            (p.Chapel == SerachEmberState.Untouched || ChildChapelOpen) && SerachQuestMemoryMatches(p);

        private static bool IsSerachQuestMemory(MemoryEvent e) => e.Kind == MemoryKind.Quest && e.Actor == "player" && e.Target == "resident.serach";

        /// <summary>
        /// Serach's memory holds exactly the quest events the token records, in the order they happen and first-hand: the
        /// spoken or extinguished names in the template's order, then the embers returned and the completion.
        /// </summary>
        private bool SerachQuestMemoryMatches(SerachQuestProgress? progress)
        {
            var expected = new List<string>();
            if (progress is SerachQuestProgress p)
            {
                for (var site = SerachSite.BellGuard; site <= SerachSite.OpenGrave; site++)
                    if (p.Ember(site) == SerachEmberState.Spoken || p.Ember(site) == SerachEmberState.Extinguished)
                        expected.Add(SerachQuestSites.NameContext(site, p.Ember(site) == SerachEmberState.Spoken));
                if (p.Completed)
                {
                    for (var site = SerachSite.BellGuard; site <= SerachSite.OpenGrave; site++)
                        if (SerachQuestProgress.IsTaken(p.Ember(site))) expected.Add(SerachQuestSites.ReturnedContext(site));
                    expected.Add(SerachQuestSites.CompletedContext(p.Ending));
                }
            }
            var archive = Social.Forge?.Archive;
            var events = archive == null ? new MemoryEvent[0] : archive.Events.Where(IsSerachQuestMemory).ToArray();
            if (events.Length != expected.Count) return false;
            var serach = archive?.Get("resident.serach");
            for (int i = 0; i < events.Length; i++)
                if (events[i].Context != expected[i] || serach?.Knowledge(events[i].Id)?.Origin != KnowledgeOrigin.Self) return false;
            return true;
        }
    }

    public sealed partial class ArenaSimulation
    {
        private bool NearSerachSite(SerachSite site) =>
            Near(SerachQuestSites.Xmm(site), SerachQuestSites.Zmm(site), SerachQuestSites.InteractionRadiusMm);

        /// <summary>The first objective: read the name at the broken north grave, once, after the acceptance.</summary>
        public bool CanReadSerachNorthGrave => InCourt && !GameOver && Progression.TryGetSerachProgress(out var p) &&
            p.Objective == (int)SerachSite.NorthGrave && NearSerachSite(SerachSite.NorthGrave);

        public bool TryReadSerachNorthGrave()
        {
            if (!CanReadSerachNorthGrave || !Progression.TryGetSerachProgress(out var p)) return false;
            Progression.SetSerachQuestPage(p.WithNorthGraveRead().Token);
            return true;
        }

        /// <summary>The next ember in the template's order, within reach; the chapel's only from inside the opened room.</summary>
        public bool CanTakeSerachEmber(SerachSite site) => InCourt && !GameOver && site >= SerachSite.BellGuard && site <= SerachSite.OpenGrave &&
            Progression.TryGetSerachProgress(out var p) && p.Objective == (int)site && NearSerachSite(site) &&
            (site != SerachSite.ChildChapel || Progression.ChildChapelOpen && ChildChapel.Contains(PlayerXmm, PlayerZmm)) &&
            Progression.Social.Forge?.Archive.Get("resident.serach") != null;

        /// <summary>One choice per ember (owner decision 2026-12-07); an ember can be handled only once.</summary>
        public bool TryTakeSerachEmber(SerachSite site, SerachEmberChoice choice)
        {
            if (choice < SerachEmberChoice.SpeakAndTake || choice > SerachEmberChoice.Extinguish || !CanTakeSerachEmber(site) ||
                !Progression.TryGetSerachProgress(out var p)) return false;
            if (choice != SerachEmberChoice.Take)
                RememberSerachQuest(SerachQuestSites.NameContext(site, choice == SerachEmberChoice.SpeakAndTake),
                    choice == SerachEmberChoice.Extinguish ? 8000 : 6000);
            var ember = choice == SerachEmberChoice.SpeakAndTake ? SerachEmberState.Spoken :
                choice == SerachEmberChoice.Take ? SerachEmberState.Silent : SerachEmberState.Extinguished;
            Progression.SetSerachQuestPage(p.With(site, ember).Token);
            return true;
        }

        /// <summary>
        /// The page a conversation with Serach opens on while the quest runs: his report about the first ember (template 6.1,
        /// he speaks first), else the return once every place is handled and every report heard (chapter 7), else his greeting.
        /// </summary>
        public SerachQuestLine SerachQuestOpening
        {
            get
            {
                if (!CanSpeakToSerach || !Progression.SerachFirstMeeting || !Progression.TryGetSerachProgress(out var p) || p.Completed)
                    return SerachQuestLine.None;
                if (p.ReportPending(SerachSite.BellGuard)) return SerachQuestLine.EmberBell;
                return p.ReturnDue ? ReturnLine(p.ProjectedEnding) : SerachQuestLine.None;
            }
        }

        /// <summary>True when Serach would accept this chapter 6 or 7 answer on this page now; changes nothing.</summary>
        public bool CanAnswerSerachEmbers(SerachQuestLine line, SerachQuestAnswer answer) => AnswerSerachEmbers(line, answer, false, out _);

        private static SerachQuestLine ReturnLine(SerachQuestEnding ending) => ending == SerachQuestEnding.Good ? SerachQuestLine.ReturnGood :
            ending == SerachQuestEnding.Neutral ? SerachQuestLine.ReturnNeutral : SerachQuestLine.ReturnDark;

        /// <summary>
        /// Template chapters 6 and 7: the reports in the order of the embers, each once, then the return. Only the last answer of
        /// a report and the completion change the save; the completion stores the variant and tells Serach's memory.
        /// </summary>
        private bool AnswerSerachEmbers(SerachQuestLine line, SerachQuestAnswer answer, bool apply, out SerachQuestLine reply)
        {
            reply = line;
            if (!CanSpeakToSerach || !Progression.SerachFirstMeeting || !Progression.TryGetSerachProgress(out var p) || p.Completed) return false;
            bool reportStart = line == SerachQuestLine.None || line == SerachQuestLine.EmberBellReply || line == SerachQuestLine.EmberChapelReply;
            bool reportEnd = line == SerachQuestLine.EmberBellReply || line == SerachQuestLine.EmberChapelReply || line == SerachQuestLine.EmberGraveReply;
            SerachQuestLine next;
            SerachQuestProgress after = p;
            bool complete = false;
            switch (answer)
            {
                case SerachQuestAnswer.NameBarelyLegible:
                    if (line != SerachQuestLine.EmberBell || !p.ReportPending(SerachSite.BellGuard)) return false;
                    next = SerachQuestLine.EmberBellReply; after = p.Hearing(SerachSite.BellGuard); break;
                case SerachQuestAnswer.ChildVoices:
                    if (!reportStart || p.ReportPending(SerachSite.BellGuard) || !p.ReportPending(SerachSite.ChildChapel)) return false;
                    next = SerachQuestLine.EmberChapel; break;
                case SerachQuestAnswer.DeadStillThere:
                    if (line != SerachQuestLine.EmberChapel || !p.ReportPending(SerachSite.ChildChapel)) return false;
                    next = SerachQuestLine.EmberChapelReply; after = p.Hearing(SerachSite.ChildChapel); break;
                case SerachQuestAnswer.OpenGraveNoBody:
                    if (!reportStart || p.ReportPending(SerachSite.BellGuard) || p.ReportPending(SerachSite.ChildChapel) ||
                        !p.ReportPending(SerachSite.OpenGrave)) return false;
                    next = SerachQuestLine.EmberGrave; break;
                case SerachQuestAnswer.GraveWasEmpty:
                    if (line != SerachQuestLine.EmberGrave || !p.ReportPending(SerachSite.OpenGrave)) return false;
                    next = SerachQuestLine.EmberGraveReply; after = p.Hearing(SerachSite.OpenGrave); break;
                case SerachQuestAnswer.Continue:
                    if (!reportEnd || !p.ReturnDue) return false;
                    next = ReturnLine(p.ProjectedEnding); break;
                case SerachQuestAnswer.Complete:
                    if (!p.ReturnDue || line != ReturnLine(p.ProjectedEnding)) return false;
                    next = line + 1; complete = true; break;
                default: return false;
            }
            if (apply)
            {
                if (complete) CompleteSerachQuest(p);
                else if (after.Token != p.Token) Progression.SetSerachQuestPage(after.Token);
            }
            reply = next;
            return true;
        }

        /// <summary>The return: Serach takes back the embers the wanderer carries; the variant is stored once, for good.</summary>
        private void CompleteSerachQuest(SerachQuestProgress p)
        {
            for (var site = SerachSite.BellGuard; site <= SerachSite.OpenGrave; site++)
                if (SerachQuestProgress.IsTaken(p.Ember(site))) RememberSerachQuest(SerachQuestSites.ReturnedContext(site), 6000);
            var done = p.Complete();
            RememberSerachQuest(SerachQuestSites.CompletedContext(done.Ending), 8000);
            Progression.SetSerachQuestPage(done.Token);
        }

        /// <summary>Through the existing NPC memory: a quest event Serach knows first-hand. The forge exists since the first meeting.</summary>
        private void RememberSerachQuest(string context, int importance)
        {
            var forge = Progression.Social.Forge;
            var memory = forge.Archive.Append(MemoryKind.Quest, "player", "resident.serach", forge.ProcessedTicks, importance, true, context,
                new RelationshipChange());
            if (!forge.Archive.Perceive("resident.serach", memory.Id, KnowledgeOrigin.Self, forge.ProcessedTicks, null))
                throw new InvalidOperationException("Serach must know his quest first-hand.");
        }
    }
}
