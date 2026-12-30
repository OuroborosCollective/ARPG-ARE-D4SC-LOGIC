using System;
using System.Globalization;

namespace AreArpg.Core
{
    /// <summary>A bounded, source-grounded side visit. The original city return connector stays
    /// parked and remains the travel owner. There is only one entry and one return.</summary>
    public readonly struct OpenWorldPilotAlchemistHutVisit
    {
        public const string Id="openworld-alchemist-hut-visit.v1";
        public readonly long ConnectorDistanceMm,AnchorXmm,AnchorZmm,DistanceMm;
        public readonly ulong ParkedTick;
        internal OpenWorldPilotAlchemistHutVisit(long connector,long x,long z,ulong tick,long distance)
        {ConnectorDistanceMm=connector;AnchorXmm=x;AnchorZmm=z;ParkedTick=tick;DistanceMm=distance;}
        public long WorldXmm=>AnchorXmm-DistanceMm;
        // A genuine short movement converges to the sampled path centerline; no pose assignment on entry.
        public long WorldZmm=>AnchorZmm+(OpenWorldPilotAlchemistHutPath.EntryZ-AnchorZmm)*Math.Min(1000,DistanceMm)/1000;
        public long WorldYmm=>OpenWorldPilotAlchemistHutPath.GroundMm(DistanceMm);
        public bool AtHut=>DistanceMm>=OpenWorldPilotAlchemistHutPath.LengthMm-600;
        internal bool Valid=>AnchorXmm==OpenWorldPilotAlchemistHutPath.EntryX&&Math.Abs(AnchorZmm-OpenWorldPilotAlchemistHutPath.EntryZ)<=450&&ConnectorDistanceMm>=0&&DistanceMm>=0&&DistanceMm<=OpenWorldPilotAlchemistHutPath.LengthMm;
        internal bool Matches(OpenWorldPilotCityTransit s)=>Valid&&s.Returning&&s.DistanceMm==ConnectorDistanceMm&&s.WorldXmm==AnchorXmm&&s.WorldZmm==AnchorZmm&&s.ParkedTick==ParkedTick;
        // The first metre converges monotonically from the entry's lateral
        // offset. Spend one horizontal budget across both world axes.
        internal OpenWorldPilotAlchemistHutVisit WithDistance(long requested)
        {
            long delta = requested - DistanceMm;
            long limit = delta * delta;
            long low = 0, high = Math.Abs(FixedMath.Clamp(requested, 0, OpenWorldPilotAlchemistHutPath.LengthMm) - DistanceMm);
            int sign = Math.Sign(delta);
            var best = this;
            while (low < high)
            {
                long step = (low + high + 1) / 2;
                var next = new OpenWorldPilotAlchemistHutVisit(ConnectorDistanceMm, AnchorXmm, AnchorZmm,
                    ParkedTick, DistanceMm + sign * step);
                long dz = next.WorldZmm - WorldZmm;
                if (step * step + dz * dz <= limit) { best = next; low = step; }
                else high = step - 1;
            }
            return best;
        }
        internal string Token()
        {
            var c=CultureInfo.InvariantCulture;return Id+"|"+ConnectorDistanceMm.ToString(c)+"|"+AnchorXmm.ToString(c)+"|"+AnchorZmm.ToString(c)+"|"+ParkedTick.ToString(c)+"|"+DistanceMm.ToString(c)+"|"+OpenWorldPilotAlchemistHutPath.SourceSha;
        }
        internal static bool TryRead(string raw,out OpenWorldPilotAlchemistHutVisit visit)
        {
            visit=default;if(string.IsNullOrEmpty(raw)||raw.Length>240)return false;
            var f=raw.Split('|');var c=CultureInfo.InvariantCulture;
            if(f.Length!=7||f[0]!=Id||f[6]!=OpenWorldPilotAlchemistHutPath.SourceSha||
                !long.TryParse(f[1],NumberStyles.None,c,out long d)||!long.TryParse(f[2],NumberStyles.None,c,out long x)||
                !long.TryParse(f[3],NumberStyles.None,c,out long z)||!ulong.TryParse(f[4],NumberStyles.None,c,out ulong tick)||
                !long.TryParse(f[5],NumberStyles.None,c,out long side))return false;
            var v=new OpenWorldPilotAlchemistHutVisit(d,x,z,tick,side);if(!v.Valid||v.Token()!=raw)return false;visit=v;return true;
        }
    }

    public sealed partial class CharacterProgression
    {
        const string AlchemistWitnessSection="transport-alchemist-witness.v1";
        const string MetToken="met-at-gate-hut",EscapeToken="escape-accepted";
        const string AlchemistEscortSection="transport-alchemist-escort.v1";
        const string AdmittedToken="fissure-admitted",EnteredToken="fissure-entered";
        public bool AdmittedAlchemistFjordFissure=>TryGetSection(AlchemistEscortSection,out var raw)&&(raw==AdmittedToken||raw==EnteredToken);
        public bool EnteredAlchemistFjordFissure=>TryGetSection(AlchemistEscortSection,out var raw)&&raw==EnteredToken;
        internal void RememberAlchemistFjordAdmission(){if(AcceptedAlchemistEscape&&!AdmittedAlchemistFjordFissure)SetSection(AlchemistEscortSection,AdmittedToken);}
        internal void RememberAlchemistFjordCrossing(){if(AcceptedAlchemistEscape&&AdmittedAlchemistFjordFissure&&!EnteredAlchemistFjordFissure)SetSection(AlchemistEscortSection,EnteredToken);}
        public bool MetMasterAlchemist=>TryGetSection(AlchemistWitnessSection,out var raw)&&(raw==MetToken||raw==EscapeToken);
        public bool AcceptedAlchemistEscape=>TryGetSection(AlchemistWitnessSection,out var raw)&&raw==EscapeToken;
        public OpenWorldPilotAlchemistHutVisit? PilotAlchemistHutVisit{get;private set;}
        internal void RememberMetMasterAlchemist(){if(!MetMasterAlchemist&&HeardAlchemistCurfewHint)SetSection(AlchemistWitnessSection,MetToken);}
        internal void RememberAcceptedAlchemistEscape(){if(MetMasterAlchemist&&!AcceptedAlchemistEscape)SetSection(AlchemistWitnessSection,EscapeToken);}
        internal void SetPilotAlchemistHutVisit(OpenWorldPilotAlchemistHutVisit? v)
        {
            PilotAlchemistHutVisit=v;if(v.HasValue)SetSection(OpenWorldPilotAlchemistHutVisit.Id,v.Value.Token());else _sections.Remove(OpenWorldPilotAlchemistHutVisit.Id);
        }
        private bool RestorePilotAlchemistHutVisit()
        {
            PilotAlchemistHutVisit=null;
            if(TryGetSection(AlchemistWitnessSection,out var witness)&&(!HeardAlchemistCurfewHint||!Freight.Reported||(witness!=MetToken&&witness!=EscapeToken)))return false;
            if(TryGetSection(AlchemistEscortSection,out var escort)&&(!AcceptedAlchemistEscape||(escort!=AdmittedToken&&escort!=EnteredToken)))return false;
            if(!RestorePilotFjordGuestRight())return false;
            if(!_sections.TryGetValue(OpenWorldPilotAlchemistHutVisit.Id,out var raw))return true;
            if(!HeardAlchemistCurfewHint||!Freight.Reported||!PilotCityTransit.HasValue||PilotHiddenFjordVisit.HasValue||
                !OpenWorldPilotAlchemistHutVisit.TryRead(raw,out var s)||!s.Matches(PilotCityTransit.Value))return false;
            PilotAlchemistHutVisit=s;return true;
        }
    }

    public sealed partial class ArenaSimulation
    {
        public bool CanBeginPilotAlchemistHutVisit
        {
            get
            {
                if(Progression.PilotAlchemistHutVisit.HasValue||!Progression.HeardAlchemistCurfewHint||!Progression.Freight.Reported||
                    !Progression.PilotCityTransit.HasValue||Progression.PilotHiddenFjordVisit.HasValue)return false;
                var s=Progression.PilotCityTransit.Value;
                return s.Returning&&PilotCityAnchor(s)&&s.WorldXmm==OpenWorldPilotAlchemistHutPath.EntryX&&
                    Math.Abs(s.WorldZmm-OpenWorldPilotAlchemistHutPath.EntryZ)<=450;
            }
        }
        public bool TryBeginPilotAlchemistHutVisit()
        {
            if(!CanBeginPilotAlchemistHutVisit)return false;var s=Progression.PilotCityTransit.Value;
            Progression.SetPilotAlchemistHutVisit(new OpenWorldPilotAlchemistHutVisit(s.DistanceMm,s.WorldXmm,s.WorldZmm,s.ParkedTick,0));return true;
        }
        private bool AlchemistVisitAnchor(OpenWorldPilotAlchemistHutVisit v)
            =>Progression.HeardAlchemistCurfewHint&&Progression.Freight.Reported&&Progression.PilotCityTransit.HasValue&&
                v.Matches(Progression.PilotCityTransit.Value)&&PilotCityAnchor(Progression.PilotCityTransit.Value);
        private void StepPilotAlchemistHutVisit(long xInput)
        {
            var v=Progression.PilotAlchemistHutVisit;if(!v.HasValue||!AlchemistVisitAnchor(v.Value))return;
            long input=FixedMath.Clamp(-xInput,-10000,10000);
            if(Math.Abs(input)<200)return;
            var next = v.Value.WithDistance(v.Value.DistanceMm + WalkingStepMm * input / 10000);
            if (next.DistanceMm != v.Value.DistanceMm) Progression.SetPilotAlchemistHutVisit(next);
        }
        public bool TryCancelPilotAlchemistHutVisit()
        {
            var v=Progression.PilotAlchemistHutVisit;
            if(!v.HasValue||!AlchemistVisitAnchor(v.Value)||v.Value.DistanceMm!=0)return false;
            Progression.SetPilotAlchemistHutVisit(null);return true;
        }
        public bool AtPilotMasterAlchemist=>Progression.PilotAlchemistHutVisit.HasValue&&Progression.PilotAlchemistHutVisit.Value.AtHut&&AlchemistVisitAnchor(Progression.PilotAlchemistHutVisit.Value);
        public SocialResult TalkToPilotMasterAlchemist()
        {
            if(!AtPilotMasterAlchemist)return new SocialResult{Text="Gehe direkt zum Meisteralchemisten."};
            if(Progression.MetMasterAlchemist)return new SocialResult{Text="Du hast bereits mit dem Meisteralchemisten gesprochen."};
            Progression.RememberMetMasterAlchemist();
            // The owner-approved facts, without new identity, motives, opponents or unverified transport claims.
            return new SocialResult{Accepted=true,Text="Meisteralchemist: Ich wurde gezwungen, ein Betäubungsmittel für einen übergroßen Rattler herzustellen. Hilf mir bei der Flucht zurück Richtung Glutklamm."};
        }
        public SocialResult AcceptPilotAlchemistEscape()
        {
            if(!AtPilotMasterAlchemist||!Progression.MetMasterAlchemist)return new SocialResult{Text="Sprich zuerst mit dem Meisteralchemisten."};
            if(Progression.AcceptedAlchemistEscape)return new SocialResult{Text="Du hast deine Hilfe bereits zugesagt."};
            Progression.RememberAcceptedAlchemistEscape();
            return new SocialResult{Accepted=true,Text="Du sagst dem Meisteralchemisten deine Hilfe bei der Flucht Richtung Glutklamm zu."};
        }
    }
}
