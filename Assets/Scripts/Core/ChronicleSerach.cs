using System;
using AshenCrypt.MemoryForge;

namespace AreArpg.Core
{
    // Stable identifiers in the existing event archive. The order also determines presentation order.
    public enum SerachLead
    {
        Chronicle, Ledger, Nights, Tablets, Schlot, Voice, Throne,
        Clapper, Cast, Ring, Silence, Shatter, Oath, ReleaseGuard, RenewGuard,
        Family, Confess, Forgive, Doubt, Condemn, Preserve, Extinguish, Carry,
        Stay, Free, Spare, Slay, Office, RedOffer, RedAccept
    }

    internal sealed class SerachHistory
    {
        internal const string Prefix = "ashen.vey.";
        internal static readonly SerachLead[] Leads = (SerachLead[])Enum.GetValues(typeof(SerachLead));
        private ulong _seen;
        internal bool Has(SerachLead lead) => (_seen & (1UL << (int)lead)) != 0;
        internal bool Answered => Has(SerachLead.Forgive) || Has(SerachLead.Doubt) || Has(SerachLead.Condemn);
        internal bool Chosen => Has(SerachLead.Preserve) || Has(SerachLead.Extinguish) || Has(SerachLead.Carry);
        internal bool BellDecided => Has(SerachLead.Ring) || Has(SerachLead.Shatter) || Has(SerachLead.Silence);
        internal static bool Spoken(SerachLead a) => a >= SerachLead.Family && a <= SerachLead.Office && a != SerachLead.Slay;
        internal static int Trust(SerachLead a, int names) => a == SerachLead.Family ? names * 500 : 0;
        internal static string Key(SerachLead a) => Prefix + a.ToString().ToLowerInvariant();
        internal static SerachFlameChoice Flame(SerachLead a) =>
            a == SerachLead.Preserve ? SerachFlameChoice.Preserve :
            a == SerachLead.Extinguish ? SerachFlameChoice.Extinguish :
            a == SerachLead.Carry ? SerachFlameChoice.Carry : SerachFlameChoice.None;

        internal bool Allowed(SerachLead a, bool warned, bool completed, bool guard, bool tower)
        {
            if (a < SerachLead.Chronicle || a > SerachLead.RedAccept || Has(a)) return false;
            switch (a)
            {
                case SerachLead.Chronicle: case SerachLead.Ledger: case SerachLead.Nights: return true;
                case SerachLead.Tablets: return Has(SerachLead.Ledger) && Has(SerachLead.Nights);
                case SerachLead.Schlot: return Has(SerachLead.Chronicle);
                case SerachLead.Voice: return Has(SerachLead.Schlot);
                case SerachLead.Throne: return Has(SerachLead.Voice);
                case SerachLead.Clapper: return tower && Has(SerachLead.Nights);
                case SerachLead.Cast: return Has(SerachLead.Clapper);
                case SerachLead.Ring: case SerachLead.Shatter: case SerachLead.Silence:
                    return Has(SerachLead.Cast) && !BellDecided;
                case SerachLead.Oath: return guard;
                case SerachLead.ReleaseGuard: case SerachLead.RenewGuard:
                    return Has(SerachLead.Oath) && !Has(SerachLead.ReleaseGuard) && !Has(SerachLead.RenewGuard);
                case SerachLead.Family: return warned && completed && Has(SerachLead.Ledger) && Has(SerachLead.Nights);
                case SerachLead.Confess: return Has(SerachLead.Family) && Has(SerachLead.Tablets);
                case SerachLead.Forgive: case SerachLead.Doubt: case SerachLead.Condemn:
                    return Has(SerachLead.Confess) && !Answered;
                case SerachLead.Preserve: case SerachLead.Extinguish: case SerachLead.Carry: return Answered && !Chosen;
                case SerachLead.Stay: case SerachLead.Free: return Chosen && !Has(SerachLead.Stay) && !Has(SerachLead.Free);
                case SerachLead.Spare: case SerachLead.Slay: return Has(SerachLead.Free) && !Has(SerachLead.Spare) && !Has(SerachLead.Slay);
                case SerachLead.Office: return Has(SerachLead.Spare);
                case SerachLead.RedOffer: return Has(SerachLead.Slay);
                case SerachLead.RedAccept: return Has(SerachLead.RedOffer);
                default: return false;
            }
        }

        // Rebuild in event order. A later source cannot retroactively legalise an earlier disclosure.
        internal bool Replay(CharacterProgression p, MemoryArchive archive, bool validate)
        {
            bool warned = false, completed = false;
            int names = 0;
            var mind = archive.Get(SerachLore.Speaker);
            foreach (var ev in archive.Events)
            {
                if (ev.Kind == MemoryKind.Quest && ev.Target == SerachLore.Speaker &&
                    ev.Context.StartsWith("serach.name.spoken.", StringComparison.Ordinal)) ++names;
                if (ev.Context == SerachLore.WarningContext) warned = true;
                if (ev.Kind == MemoryKind.Quest && ev.Target == SerachLore.Speaker &&
                    ev.Context.StartsWith("serach.quest.completed.", StringComparison.Ordinal)) completed = true;
                if (ev.Context == SerachLore.QueenContext && !Has(SerachLead.Chronicle)) return false;
                if (!ev.Context.StartsWith(Prefix, StringComparison.Ordinal)) continue;
                if (!Enum.TryParse(ev.Context.Substring(Prefix.Length), true, out SerachLead a) ||
                    !Allowed(a, warned, completed, !validate || p.HeroHasSeenBellGuard, !validate || p.SawBellTower) || Key(a) != ev.Context) return false;
                bool spoken = Spoken(a);
                if (ev.Actor != "player" || !ev.Essential || ev.Importance != SerachLore.TopicImportance ||
                    ev.CauseEventId.HasValue || ev.Target != (spoken ? SerachLore.Speaker : "player") ||
                    ev.Kind != (spoken ? MemoryKind.SemanticClaim : MemoryKind.Visit)) return false;
                if (spoken ? mind?.Knowledge(ev.Id)?.Origin != KnowledgeOrigin.Self : mind?.Knowledge(ev.Id) != null) return false;
                for (int i = 0; i < 8; ++i)
                    if (ev.Impact[(RelationshipAxis)i] != ((RelationshipAxis)i == RelationshipAxis.Trust ? Trust(a, names) : 0)) return false;
                if (validate && Flame(a) != SerachFlameChoice.None && p.SerachFlame.Choice != Flame(a)) return false;
                _seen |= 1UL << (int)a;
            }
            if (!validate) return true;
            if (Has(SerachLead.Family) && (p.SerachEnding == SerachQuestEnding.None || names != p.SerachNamesPreserved)) return false;
            if (Has(SerachLead.Free)) return p.SerachPerson.Role == SerachRole.Human &&
                (p.SerachPerson.Life == SerachLife.Dead) == Has(SerachLead.Slay);
            return !Chosen || p.SerachPerson.IsDefault;
        }
    }

    public sealed partial class CharacterProgression
    {
        // Derived only. The canonical archive and the existing person/flame sections own all writes.
        private SerachHistory _vey;
        private MemoryArchive _veySource;
        private int _veyCount;
        internal bool SawBellTower => (CourtTracesRead & (1 << 7)) != 0;
        internal SerachHistory Vey
        {
            get
            {
                var source = Social.Forge?.Archive;
                int count = source?.Events.Count ?? 0;
                if (_vey == null || _veySource != source || count != _veyCount)
                {
                    _vey = new SerachHistory();
                    if (source != null) _vey.Replay(this, source, false);
                    _veySource = source;
                    _veyCount = count;
                }
                return _vey;
            }
        }
        public bool IsSerachFriend => Vey.Has(SerachLead.Forgive);
        public bool HoldsWickwardenOffice => Vey.Has(SerachLead.Office);
        public bool AcceptedRedInvitation => Vey.Has(SerachLead.RedAccept);
        public bool HasSerachLead(SerachLead a) => Vey.Has(a);
    }

    public sealed partial class ArenaSimulation
    {
        public bool BellSheltersHero => InCourt && PlayerZmm >= CourtLayout.BellCourtZmm &&
            Progression.Bell == BellState.Ringing;
        public const long ChronicleX = 0, ChronicleZ = 47000;
        public bool CanReadBurntChronicle => InCourt && !GameOver && Near(ChronicleX, ChronicleZ, NpcInteractionRadiusMm);

        public bool TryLocateSerachLead(SerachLead a, out long x, out long z)
        {
            x = z = 0;
            if (GameOver || a < SerachLead.Chronicle || a > SerachLead.RedAccept) return false;
            switch (a)
            {
                case SerachLead.Schlot:
                    if (!InJourney || InJourneyCave || InImmergruen) return false;
                    x = JourneyGeometry.ForwardX; z = JourneyGeometry.ForwardZ; break;
                case SerachLead.Voice:
                    if (!InImmergruen || InImmergruenCastle || !(JourneyGeometry is ImmergruenLayout city) || !city.HasGate) return false;
                    x = city.GateX; z = city.GateZ; break;
                case SerachLead.Throne:
                    if (!InImmergruenCastle) return false;
                    var throne = (JourneyGeometry as ImmergruenLayout)?.Map.FindPoi("throne");
                    if (throne == null) return false;
                    x = throne.Xmm; z = throne.Zmm - 2500; break;
                case SerachLead.Cast:
                    if (!IsVillage || InsidePlace != VillagePlace.Smithy) return false;
                    x = VillageEconomyLayout.StandXmm(VillageSpot.Smithy);
                    z = VillageEconomyLayout.StandZmm(VillageSpot.Smithy); break;
                default:
                    if (!InCourt) return false;
                    switch (a)
                    {
                        case SerachLead.Chronicle: x = ChronicleX; z = ChronicleZ; break;
                        case SerachLead.Ledger: z = 30000; break;
                        case SerachLead.Nights: z = 40000; break;
                        case SerachLead.Tablets: z = 24000; break;
                        case SerachLead.Clapper: z = 49000; break;
                        case SerachLead.Ring: case SerachLead.Shatter: case SerachLead.Silence:
                            x = CourtLore.Traces[7].Xmm; z = CourtLore.Traces[7].Zmm; break;
                        case SerachLead.Oath: case SerachLead.ReleaseGuard: case SerachLead.RenewGuard:
                            x = CourtLore.Traces[6].Xmm; z = CourtLore.Traces[6].Zmm; break;
                        default: x = CourtLore.SerachXmm; z = CourtLore.SerachZmm; break;
                    }
                    break;
            }
            if (!Near(x, z, NpcInteractionRadiusMm)) return false;
            bool dialogue = a >= SerachLead.Family && a <= SerachLead.Office;
            if (dialogue && (!CanSpeakToSerach || SerachQuestOpening != SerachQuestLine.None)) return false;
            if (a >= SerachLead.Family && a <= SerachLead.Free && !Progression.SerachPerson.IsDefault) return false;
            if (a == SerachLead.RedOffer && Progression.SerachPerson.Life != SerachLife.Dead) return false;
            if (SerachHistory.Flame(a) != SerachFlameChoice.None && !Progression.SerachFlame.IsDefault) return false;
            return Progression.Vey.Allowed(a, dialogue && Progression.SerachRemembers(SerachLore.WarningContext),
                dialogue && Progression.SerachEnding != SerachQuestEnding.None, Progression.HeroHasSeenBellGuard, Progression.SawBellTower);
        }

        public bool TryFollowSerachLead(SerachLead a)
        {
            if (!TryLocateSerachLead(a, out _, out _)) return false;
            var p = Progression;
            var flame = SerachHistory.Flame(a);
            if (flame != SerachFlameChoice.None && !p.SetSerachFlame(new SerachFlameState(flame))) return false;
            if ((a == SerachLead.Free || a == SerachLead.Slay) && !p.SetSerachPerson(new SerachPersonState(SerachRole.Human,
                    a == SerachLead.Free ? SerachLife.Alive : SerachLife.Dead))) return false;
            p.Social.EnableForge();
            var forge = p.Social.Forge;
            bool spoken = SerachHistory.Spoken(a);
            var ev = forge.Archive.Append(spoken ? MemoryKind.SemanticClaim : MemoryKind.Visit, "player",
                spoken ? SerachLore.Speaker : "player", forge.ProcessedTicks, SerachLore.TopicImportance, true,
                SerachHistory.Key(a), new RelationshipChange(trust: SerachHistory.Trust(a, p.SerachNamesPreserved)));
            if (spoken && !forge.Archive.Perceive(SerachLore.Speaker, ev.Id, KnowledgeOrigin.Self, forge.ProcessedTicks, null))
                throw new InvalidOperationException("Serach must hear his own conversation.");
            return true;
        }
    }
}
