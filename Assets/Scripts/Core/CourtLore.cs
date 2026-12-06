using System;
using System.Linq;
using AshenCrypt.MemoryForge;

namespace AreArpg.Core
{
    /// <summary>One place at Aschenwacht that tells a piece of the wanderer's past when he looks at it.</summary>
    public readonly struct CourtTrace
    {
        public readonly int Id;
        public readonly long Xmm, Zmm, RadiusMm;
        public readonly string Title, Text;
        public CourtTrace(int id, long xmm, long zmm, long radiusMm, string title, string text)
        {
            Id = id; Xmm = xmm; Zmm = zmm; RadiusMm = radiusMm; Title = title; Text = text;
        }
    }

    /// <summary>
    /// The beginning of the story (owner decision 2026-11-25: the game grew out of a tech demo and had no beginning; the place
    /// between the crypt and the village is free to tell it). The bell of Aschenwacht kept the ash rain beyond the ridge while
    /// it rang. The bell order died out, the Aschbeter desecrated the forecourt and bolted the crypt. The order had laid its
    /// last ringer not in a grave but into the ash sleep, to wake when the bell falls silent. It has fallen silent: the
    /// wanderer wakes in the crypt, fights his way out and finds out here who he was. The pilgrim path leads down to the
    /// village the order once protected. Eight traces tell it; none of them changes a rule.
    /// </summary>
    public static class CourtLore
    {
        public const string Contract = "AshenCrypt.Lore.Aschenwacht.v1";
        public const long TraceRadiusMm = 2400L;
        // The Dochtpilger's authored spot in the bell court, east of the route to the village.
        public const long SerachXmm = 1490, SerachZmm = 57020;
        public const string SerachName = "Serach Vey";
        public const string SerachGreeting = "Halt. Nicht wegen des Zauns. Nicht wegen der Gräber. Wegen der Flamme.";

        public const string Prologue = "AKT I: Du erwachst in der alten Krypta unter Aschenwacht. Über dir schweigt die Glocke, und die Toten " +
            "haben sich erhoben. Besiege ihre Wächter und sichere die Beute.";

        public const string Arrival = "Du trittst durch das Kryptenportal in den entweihten Vorhof von Aschenwacht. Sieh dich um: Der Pilgerweg " +
            "führt durch das Tor zum Glockenhof und von dort hinab zum Dorf.";

        public const string Objective = "Erkunde Aschenwacht und folge dem Pilgerweg durch das Tor und den Glockenhof hinab zum Dorf.";

        public static readonly CourtTrace[] Traces =
        {
            new CourtTrace(0, 0L, -38600L, TraceRadiusMm, "Das Kryptenportal",
                "Das Portal, durch das du gekommen bist. Außen hängt ein zerbrochener Eisenriegel: Jemand hat die Krypta von außen verschlossen. " +
                "Die Toten sollten drinnen bleiben, und du mit ihnen."),
            new CourtTrace(1, -8100L, -38700L, TraceRadiusMm, "Das Banner des Ordens",
                "Eine Glocke unter einem Spitzbogen, Rot auf Grau: das Zeichen des Glockenordens von Aschenwacht. Du erkennst es, bevor du " +
                "weißt, woher."),
            new CourtTrace(2, 19200L, 1000L, 3500L, "Die entweihte Taufschale", // read from outside its ring of votive candles
                "Hier weihte der Orden seine Läuter mit Wasser aus der Glockenschale. Die Schale ist geborsten und voller Asche, ringsum stehen " +
                "Kerzen. Jemand hat hier zur Asche gebetet statt zur Glocke."),
            new CourtTrace(3, -11520L, 9780L, TraceRadiusMm, "Das leere Grab",
                "Eine Grabplatte ohne Namen, nur eine Glocke ist eingemeißelt, und darunter liegt niemand. Der Orden legte seinen letzten Läuter " +
                "nicht ins Grab, sondern in den Aschenschlaf: Er sollte erwachen, wenn die Glocke verstummt. Die Glocke ist verstummt. Du bist erwacht."),
            // Read from a few steps away: since 2026-11-26 the Aschbeter is an enemy whose claw strikes from 2.12 m.
            new CourtTrace(4, 0L, 8000L, 4000L, "Der Aschbeter",
                "Eine verhüllte Gestalt in schwarzer Kutte, das Gesicht zur Krypta gewandt. Sie murmelt immer dieselben Worte: „Lass die Glocke " +
                "schweigen, lass die Asche kommen.“ Die Aschbeter haben den Vorhof entweiht und das Portal verriegelt. Komm ihr nicht zu nahe: " +
                "Von vorn tötet ihre Klaue. Nur wenn sie sich dreht, ist ihre Flanke offen."),
            new CourtTrace(5, -5650L, 34500L, TraceRadiusMm, "Die Steinwächter am Tor",
                "Zwei steinerne Wächter bewachen die Treppe zum Tor. Sie sollten Pilger hereinlassen und die Asche draußen halten. In ihren Augen " +
                "glimmt nur noch ein Rest der alten Glut."),
            new CourtTrace(6, -400L, 58000L, TraceRadiusMm, "Die letzte Wache",
                "Ein Glockenwächter in voller Rüstung steht reglos am Pilgerweg. Neben ihm trägt Serach Vey eine Laterne. Beide " +
                "stehen noch dort, wo sie standen, als die Glocke verstummte."),
            new CourtTrace(7, -1600L, 59200L, TraceRadiusMm, "Die schweigende Glocke",
                "Oben im Turm hängt die Glocke von Aschenwacht. Ihr Klöppel ist herausgebrochen. Solange sie läutete, blieb der Ascheregen " +
                "jenseits des Grats. Durch die Turmtür führt der Pilgerweg hinab nach Aschengrenze, in das Dorf, das der Orden einst schützte.")
        };

        public const int AllTraces = (1 << 8) - 1;

        /// <summary>How many traces a mask holds.</summary>
        public static int Count(int mask)
        {
            int count = 0;
            for (int bits = mask & AllTraces; bits != 0; bits &= bits - 1) count++;
            return count;
        }
    }

    public sealed partial class CharacterProgression
    {
        /// <summary>A witnessed first meeting, owned by the existing NPC memory archive.</summary>
        public bool SerachFirstMeeting => Social.Forge?.Archive.Get("resident.serach")?.Known.Any(k =>
            k.Origin == KnowledgeOrigin.Self && k.Event.Kind == MemoryKind.Greeting &&
            k.Event.Actor == "player" && k.Event.Target == "resident.serach" &&
            k.Event.Context == "serach.first_meeting") == true;
        /// <summary>The traces of Aschenwacht the wanderer has read (bit = trace id); kept while he is there.</summary>
        public int CourtTraces { get; private set; }

        private const string CourtVisitSection = "court.visit";

        internal ulong? CourtVisitHash => EntryAct == 2 && InCourt ? HashText("1" + CourtToken()) :
            TryGetSection(CourtVisitSection, out string token) ? HashText(token) : (ulong?)null;

        private void ArchiveCourtVisit()
        {
            if (CourtTraces != 0 || KilnState != 0 || AschbeterFallen)
                SetSection(CourtVisitSection, "0" + CourtToken());
            else _sections.Remove(CourtVisitSection);
        }

        private void SyncCourtVisit()
        {
            if (EntryAct == 2 && InCourt) SetSection(CourtVisitSection, "1" + CourtToken());
        }

        private bool RestoreCourtVisit()
        {
            if (!TryGetSection(CourtVisitSection, out string token)) return true;
            if (EntryAct < 2 || token.Length < 3 || token[1] != ',' || token[2] != 'c' ||
                !ReadCourtToken(token.Substring(3), out int traces, out int kiln, out bool fallen)) return false;
            if (token[0] == '0')
                return (kiln & KilnYard.InsideBit) == 0 && (traces != 0 || kiln != 0 || fallen);
            if (token[0] != '1' || EntryAct != 2 || Journey.Active || _sections.ContainsKey(ResourceLandSection)) return false;
            InCourt = true;
            CourtTraces = traces; KilnState = kiln; AschbeterFallen = fallen;
            return true;
        }

        internal bool RevisitCourt()
        {
            if (EntryAct != 2 || InCourt || Journey.Active || ResourceLandRoute.HasValue) return false;
            if (TryGetSection(CourtVisitSection, out string token))
            {
                if (!ReadCourtToken(token.Substring(3), out int traces, out int kiln, out bool fallen)) return false;
                CourtTraces = traces; KilnState = kiln; AschbeterFallen = fallen;
            }
            InCourt = true;
            return true;
        }

        internal void LeaveCourtVisit()
        {
            ArchiveCourtVisit();
            InCourt = false;
            CourtTraces = KilnState = 0;
            AschbeterFallen = false;
        }

        internal bool ReadCourtTrace(int id)
        {
            if (!InCourt || id < 0 || id >= CourtLore.Traces.Length) return false;
            CourtTraces |= 1 << id;
            return true;
        }
    }

    public sealed partial class ArenaSimulation
    {
        public const long VillageCourtGateRadiusMm = 850;
        private const long CourtRevisitXmm = 1000, CourtRevisitZmm = 55500;
        public bool AtVillageCourtGate => IsVillage && Progression.EntryAct == 2 &&
            !ArrivalScenePending && InsidePlace == VillagePlace.None && !Progression.Journey.Active &&
            !Progression.ResourceLandRoute.HasValue &&
            Near(0, ReturnPassageZmm, VillageCourtGateRadiusMm);

        private ArenaSimulation TraverseCourtVisit()
        {
            if (LootOnGround || !TryCopyProgressionForTravel(out var next)) return null;
            if (InCourt) next.LeaveCourtVisit();
            else if (!next.RevisitCourt()) return null;
            return new ArenaSimulation(_runSeed, next, CryptDepth, _lootCatalog, _journeyMaps);
        }

        /// <summary>Record only a deliberate response in reach. Repeated conversations reuse the same memory.</summary>
        public bool RecordSerachMeeting()
        {
            if (!CanSpeakToSerach || Progression.SerachFirstMeeting) return false;
            Progression.Social.EnableForge();
            var forge = Progression.Social.Forge;
            forge.Ensure("resident.serach", "traveler");
            var meeting = forge.Archive.Append(MemoryKind.Greeting, "player", "resident.serach",
                forge.ProcessedTicks, 5000, true, "serach.first_meeting", new RelationshipChange());
            forge.Archive.Perceive("resident.serach", meeting.Id, KnowledgeOrigin.Self, forge.ProcessedTicks, null);
            return true;
        }
        public bool CanSpeakToSerach => InCourt && !GameOver && Near(CourtLore.SerachXmm, CourtLore.SerachZmm, NpcInteractionRadiusMm);

        /// <summary>The first meeting is optional. Reading a reply changes no quest, save or passage state.</summary>
        public bool TryAnswerSerach(SerachLine line, SerachAnswer answer, out SerachLine reply)
        {
            reply = line;
            if (!CanSpeakToSerach) return false;
            if (line == SerachLine.Greeting)
            {
                switch (answer)
                {
                    case SerachAnswer.Ask: reply = SerachLine.Flame; return true;
                    case SerachAnswer.Silence: reply = SerachLine.Silence; return true;
                    case SerachAnswer.Distrust: reply = SerachLine.Distrust; return true;
                    case SerachAnswer.AskCrypt: reply = SerachLine.Crypt; return true;
                }
            }
            if (line == SerachLine.Flame && answer == SerachAnswer.Deny)
            {
                reply = SerachLine.NotYet;
                return true;
            }
            if (answer == SerachAnswer.Continue)
            {
                switch (line)
                {
                    case SerachLine.Silence: reply = SerachLine.SilenceOthers; return true;
                    case SerachLine.SilenceOthers: reply = SerachLine.SilenceEmpty; return true;
                    case SerachLine.Distrust: reply = SerachLine.DistrustYesterday; return true;
                    case SerachLine.DistrustYesterday: reply = SerachLine.DistrustTomorrow; return true;
                    case SerachLine.Crypt: reply = SerachLine.CryptName; return true;
                }
            }
            if (line == SerachLine.DistrustTomorrow && answer == SerachAnswer.AskDeath)
            {
                reply = SerachLine.Death;
                return true;
            }
            return false;
        }

        /// <summary>The trace within reach, the nearest first; null when none is.</summary>
        public CourtTrace? NearCourtTrace
        {
            get
            {
                if (!InCourt || GameOver) return null;
                CourtTrace? best = null; long bestDistance = long.MaxValue;
                foreach (CourtTrace trace in CourtLore.Traces)
                {
                    long distance = DistanceSquared(PlayerXmm, PlayerZmm, trace.Xmm, trace.Zmm);
                    if (distance <= FixedMath.Square(trace.RadiusMm) && distance < bestDistance) { best = trace; bestDistance = distance; }
                }
                return best;
            }
        }

        private SocialResult ReadCourtTrace()
        {
            CourtTrace? trace = NearCourtTrace;
            if (trace == null) return new SocialResult { Text = "Hier gibt es nichts zu lesen." };
            Progression.ReadCourtTrace(trace.Value.Id);
            return new SocialResult { Accepted = true, Text = trace.Value.Title + ": " + trace.Value.Text };
        }
    }

    public enum SerachLine { Greeting, Flame, NotYet, Silence, Distrust, SilenceOthers, SilenceEmpty,
        DistrustYesterday, DistrustTomorrow, Death, Crypt, CryptName }
    public enum SerachAnswer { Ask, Deny, Silence, Distrust, Continue, AskDeath, AskCrypt }
}
