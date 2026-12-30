using System;
using System.Globalization;

namespace AreArpg.Core
{
    /// <summary>Technical-only branch from the actual original station. Does not grant story entry,
    /// mark escape/protection complete, create a second clock or expose external travel.</summary>
    public readonly struct OpenWorldPilotHiddenFjordTechnicalVisit
    {
        public const string Id="openworld-hidden-fjord-technical.v1";
        public readonly int SourceXmm,SourceZmm;
        public readonly ulong ParkedTick;
        public long WorldXmm{get;}
        public long WorldZmm{get;}
        public long AnchorXmm=>456000L+SourceXmm;
        public long AnchorZmm=>530000L+SourceZmm;
        public long WorldYmm=>WorldXmm>OpenWorldPilotHiddenFjordLayout.EntryX?14804:
            OpenWorldPilotHiddenFjordLayout.GroundMm(WorldXmm,WorldZmm);
        internal OpenWorldPilotHiddenFjordTechnicalVisit(int x,int z,ulong tick,long wx,long wz)
        {SourceXmm=x;SourceZmm=z;ParkedTick=tick;WorldXmm=wx;WorldZmm=wz;}
        internal bool ValidAnchor=>SourceXmm>=-14000&&SourceXmm<=-13000&&Math.Abs((long)SourceZmm-18000)<=350;
        internal bool Allows(long x,long z)
        {
            if(x<=OpenWorldPilotHiddenFjordLayout.EntryX)return OpenWorldPilotHiddenFjordLayout.CanStand(x,z);
            // The one short seam exactly matches the parked original station anchor, never an escape route.
            return x<=AnchorXmm&&Math.Abs(z-AnchorZmm)<=350;
        }
        internal bool Valid=>ValidAnchor&&Allows(WorldXmm,WorldZmm);
        public static bool WantsReturn(long x, long z) => OpenWorldPilotBridge.WantsRetreat(-x, z);

        internal bool AtAnchor=>Math.Abs(WorldXmm-AnchorXmm)<=100&&Math.Abs(WorldZmm-AnchorZmm)<=100;
        internal OpenWorldPilotHiddenFjordTechnicalVisit WithPose(long x,long z)=>new OpenWorldPilotHiddenFjordTechnicalVisit(SourceXmm,SourceZmm,ParkedTick,x,z);
        internal string Token()
        {
            var c=CultureInfo.InvariantCulture;
            return Id+"|"+SourceXmm.ToString(c)+"|"+SourceZmm.ToString(c)+"|"+ParkedTick.ToString(c)+"|"+WorldXmm.ToString(c)+"|"+WorldZmm.ToString(c)+"|"+OpenWorldPilotHiddenFjordLayout.GeometrySha;
        }
        internal static bool TryRead(string raw,out OpenWorldPilotHiddenFjordTechnicalVisit s)
        {
            s=default;if(string.IsNullOrEmpty(raw)||raw.Length>220)return false;
            var f=raw.Split('|');var c=CultureInfo.InvariantCulture;
            if(f.Length!=7||f[0]!=Id||f[6]!=OpenWorldPilotHiddenFjordLayout.GeometrySha||
                !int.TryParse(f[1],NumberStyles.AllowLeadingSign,c,out int x)||!int.TryParse(f[2],NumberStyles.AllowLeadingSign,c,out int z)||
                !ulong.TryParse(f[3],NumberStyles.None,c,out ulong tick)||!long.TryParse(f[4],NumberStyles.None,c,out long wx)||
                !long.TryParse(f[5],NumberStyles.None,c,out long wz))return false;
            var candidate=new OpenWorldPilotHiddenFjordTechnicalVisit(x,z,tick,wx,wz);
            if(!candidate.Valid||candidate.Token()!=raw)return false;s=candidate;return true;
        }
    }

    public sealed partial class CharacterProgression
    {
        public OpenWorldPilotHiddenFjordTechnicalVisit? PilotHiddenFjordVisit{get;private set;}
        internal void SetPilotHiddenFjordVisit(OpenWorldPilotHiddenFjordTechnicalVisit? s)
        {
            PilotHiddenFjordVisit=s;
            if(s.HasValue)SetSection(OpenWorldPilotHiddenFjordTechnicalVisit.Id,s.Value.Token());else _sections.Remove(OpenWorldPilotHiddenFjordTechnicalVisit.Id);
        }
        private bool RestorePilotHiddenFjordVisit()
        {
            PilotHiddenFjordVisit=null;
            if(!_sections.TryGetValue(OpenWorldPilotHiddenFjordTechnicalVisit.Id,out var raw))return true;
            if(EntryAct!=10||ResourceLandRoute.HasValue||PilotNorthTransit.HasValue||OpenWorldPilotTransit.HasValue||
                PilotRoadTransit.HasValue||PilotCityTransit.HasValue||PilotCliffVisit.HasValue||
                !PilotNorthVisit.HasValue||PilotNorthVisit.Value.Returning||PilotNorthVisit.Value.Spoke!=OpenWorldPilotSpoke.North||
                !Freight.Reported||!HeardAlchemistCurfewHint||
                (Journey.Active&&Journey.Location!=0)||!OpenWorldPilotHiddenFjordTechnicalVisit.TryRead(raw,out var s)||
                Woodland.SavedAct!=10||Woodland.SavedX!=s.SourceXmm||Woodland.SavedZ!=s.SourceZmm||Woodland.Tick!=s.ParkedTick)return false;
            PilotHiddenFjordVisit=s;return true;
        }
    }

    public sealed partial class ArenaSimulation
    {
        private bool HiddenFjordAnchor(OpenWorldPilotHiddenFjordTechnicalVisit s)
            =>s.Valid&&InAschenzoll&&!InJourney&&!GameOver&&!LootOnGround&&CurrentTick==s.ParkedTick&&
              PlayerXmm==s.SourceXmm&&PlayerZmm==s.SourceZmm&&CanStand(PlayerXmm,PlayerZmm)&&
              Progression.PilotNorthVisit.HasValue&&!Progression.PilotNorthVisit.Value.Returning&&
              Progression.PilotNorthVisit.Value.Spoke==OpenWorldPilotSpoke.North&&Progression.Freight.Reported&&Progression.HeardAlchemistCurfewHint;
        private bool TryGetHiddenFjordEntry(out OpenWorldPilotHiddenFjordTechnicalVisit s)
        {
            s=default;
            if(Progression.PilotHiddenFjordVisit.HasValue||Progression.ResourceLandRoute.HasValue||
                Progression.OpenWorldPilotTransit.HasValue||Progression.PilotNorthTransit.HasValue||
                Progression.PilotRoadTransit.HasValue||Progression.PilotCityTransit.HasValue||Progression.PilotCliffVisit.HasValue)return false;
            s=new OpenWorldPilotHiddenFjordTechnicalVisit((int)PlayerXmm,(int)PlayerZmm,CurrentTick,456000+PlayerXmm,530000+PlayerZmm);
            return HiddenFjordAnchor(s);
        }
        // Internal technical harness entry only. Normal player input needs the explicit accepted witness.
        internal bool TryBeginPilotHiddenFjordTechnicalVisit()
        {
            if(!TryGetHiddenFjordEntry(out var s))return false;
            SaveWoodlandPlayer();Progression.SetPilotHiddenFjordVisit(s);return true;
        }
        public bool CanBeginPilotHiddenFjordEscortVisit=>Progression.AcceptedAlchemistEscape&&TryGetHiddenFjordEntry(out _);
        public bool TryBeginPilotHiddenFjordEscortVisit()
        {
            if(!CanBeginPilotHiddenFjordEscortVisit||!TryBeginPilotHiddenFjordTechnicalVisit())return false;
            Progression.RememberAlchemistFjordAdmission();return true;
        }
        public bool TryCancelPilotHiddenFjordTechnicalVisit()
        {
            var s=Progression.PilotHiddenFjordVisit;
            if(!s.HasValue||!HiddenFjordAnchor(s.Value)||!s.Value.AtAnchor)return false;
            Progression.SetPilotHiddenFjordVisit(null);return true;
        }
        private bool ClearHiddenFjordSegment(OpenWorldPilotHiddenFjordTechnicalVisit s,long dx,long dz)
        {
            long length=Math.Max(Math.Abs(dx),Math.Abs(dz));int steps=(int)Math.Max(1,(length+99)/100);
            for(int i=1;i<=steps;i++)
            {
                long x=s.WorldXmm+dx*i/steps,z=s.WorldZmm+dz*i/steps;
                if(!s.Allows(x,z))return false;
                if(Progression.AdmittedAlchemistFjordFissure&&x<=OpenWorldPilotHiddenFjordLayout.EntryX&&
                    !OpenWorldPilotFjordGuestLayout.CanStand(x,z,Progression.AlchemistLodgingFurnished))return false;
            }
            return true;
        }
        private void StepPilotHiddenFjordTechnicalVisit(long dxBp,long dzBp)
        {
            var visit=Progression.PilotHiddenFjordVisit;if(!visit.HasValue||!HiddenFjordAnchor(visit.Value))return;
            var s=visit.Value;
            long pace = WalkingStepMm;
            long dx = pace * dxBp / 10000, dz = pace * dzBp / 10000;
            if (dx * dx + dz * dz > pace * pace)
                TrimWalkingDiagonal(ref dx, ref dz, pace * pace);
            if(dx==0&&dz==0)return;
            // A lateral correction at the narrow exit is itself a walk. Align
            // on the real floor before crossing, then meet the parked anchor
            // exactly. Idle and westbound input never pull the hero home.
            if (dx > 0 && s.WorldXmm + dx > OpenWorldPilotHiddenFjordLayout.EntryX &&
                (Math.Abs(s.WorldZmm - s.AnchorZmm) > 350 || s.WorldXmm + dx >= s.AnchorXmm) &&
                s.WorldZmm != s.AnchorZmm)
            {
                dz = FixedMath.Clamp(s.AnchorZmm - s.WorldZmm, -pace, pace);
                // A diagonal retrace can already reach the anchor in one tick.
                if (dx * dx + dz * dz > pace * pace) dx = 0;
            }
            // Clamp only toward the exact original station boundary; the only branch exit returns to its parked source.
            if(dx>0&&s.WorldXmm+dx>s.AnchorXmm)dx=Math.Max(0,s.AnchorXmm-s.WorldXmm);
            if(s.WorldXmm+dx>OpenWorldPilotHiddenFjordLayout.EntryX)
                dz=FixedMath.Clamp(s.WorldZmm+dz,s.AnchorZmm-350,s.AnchorZmm+350)-s.WorldZmm;
            if(!ClearHiddenFjordSegment(s,dx,dz))
            {
                if(ClearHiddenFjordSegment(s,dx,0))dz=0;
                else if(ClearHiddenFjordSegment(s,0,dz))dx=0;
                else return;
            }
            var next=s.WithPose(s.WorldXmm+dx,s.WorldZmm+dz);
            if(next.Valid)
            {
                Progression.SetPilotHiddenFjordVisit(next);
                if(next.WorldXmm<=OpenWorldPilotHiddenFjordLayout.EntryX)Progression.RememberAlchemistFjordCrossing();
            }
        }
    }
}
