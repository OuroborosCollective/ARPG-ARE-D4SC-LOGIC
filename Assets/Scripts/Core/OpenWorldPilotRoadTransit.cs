using System;
using System.Globalization;

namespace AreArpg.Core
{
    /// <summary>Experimental, pinned Aschenzoll–Reisewald connector. Original Journey passage
    /// remains the sole story and destination owner. The originating area is parked while walking.</summary>
    public readonly struct OpenWorldPilotRoadTransit
    {
        public const string Id="openworld-station-road.v1";
        public const ulong AuthoredRoadHash=0x7A2D88930B55FC31UL;
        public readonly bool Returning;
        public readonly int SourceXmm,SourceZmm;
        public readonly ulong ParkedTick;
        public readonly long DistanceMm;
        internal OpenWorldPilotRoadTransit(bool returning,int x,int z,ulong tick,long distance)
        {Returning=returning;SourceXmm=x;SourceZmm=z;ParkedTick=tick;DistanceMm=distance;}
        public long StartXmm=>(Returning?482400:456000)+SourceXmm;
        public long StartZmm=>(Returning?850000:530000)+SourceZmm;
        public long TargetXmm=>Returning?456000:482400;
        public long TargetZmm=>Returning?545000:741000;
        public long LengthMm=>FixedMath.IntegerSqrt((TargetXmm-StartXmm)*(TargetXmm-StartXmm)+(TargetZmm-StartZmm)*(TargetZmm-StartZmm));
        public long WorldXmm=>StartXmm+(TargetXmm-StartXmm)*DistanceMm/LengthMm;
        public long WorldZmm=>StartZmm+(TargetZmm-StartZmm)*DistanceMm/LengthMm;
        public (long X, long Z, bool Reversing) ReadInput(long x, long z) =>
            (x, z, OpenWorldPilotBridge.WantsRetreat(Returning ? -z : z, x));

        internal bool ValidSource
        {
            get{long dx=SourceXmm,dz=(long)SourceZmm-(Returning?-112000:18000);return Math.Abs(dx)<=1800&&Math.Abs(dz)<=1800&&dx*dx+dz*dz<=1800L*1800;}
        }
        // A rounded route parameter can move the two world axes farther than the stick requested.
        internal OpenWorldPilotRoadTransit WithDistance(long requestedDistance)
        {
            long step = requestedDistance - DistanceMm;
            long target = Math.Max(0, Math.Min(LengthMm, requestedDistance));
            var origin = (X: WorldXmm, Z: WorldZmm);
            for (; target != DistanceMm; target -= Math.Sign(step))
            {
                var next = new OpenWorldPilotRoadTransit(Returning, SourceXmm, SourceZmm, ParkedTick, target);
                var point = (X: next.WorldXmm, Z: next.WorldZmm);
                long dx = point.X - origin.X, dz = point.Z - origin.Z;
                if (dx * dx + dz * dz <= step * step) return next;
            }
            return this;
        }
        internal string Token()
        {
            var c=CultureInfo.InvariantCulture;
            return Id+"|"+(Returning?"back":"out")+"|"+SourceXmm.ToString(c)+"|"+SourceZmm.ToString(c)+"|"+ParkedTick.ToString(c)+"|"+DistanceMm.ToString(c)+"|"+AuthoredRoadHash.ToString("X16",c);
        }
        internal static bool TryRead(string raw,out OpenWorldPilotRoadTransit state)
        {
            state=default;if(string.IsNullOrEmpty(raw)||raw.Length>180)return false;
            var c=CultureInfo.InvariantCulture;var f=raw.Split('|');
            if(f.Length!=7||f[0]!=Id||(f[1]!="out"&&f[1]!="back")||
               !int.TryParse(f[2],NumberStyles.AllowLeadingSign,c,out int x)||!int.TryParse(f[3],NumberStyles.AllowLeadingSign,c,out int z)||
               !ulong.TryParse(f[4],NumberStyles.None,c,out ulong tick)||!long.TryParse(f[5],NumberStyles.None,c,out long d)||
               f[6]!=AuthoredRoadHash.ToString("X16",c))return false;
            var s=new OpenWorldPilotRoadTransit(f[1]=="back",x,z,tick,d);
            if(!s.ValidSource||d<0||d>s.LengthMm||s.Token()!=raw)return false;state=s;return true;
        }
    }

    public sealed partial class CharacterProgression
    {
        public OpenWorldPilotRoadTransit? PilotRoadTransit{get;private set;}
        internal void SetPilotRoadTransit(OpenWorldPilotRoadTransit? s)
        {PilotRoadTransit=s;if(s.HasValue)SetSection(OpenWorldPilotRoadTransit.Id,s.Value.Token());else _sections.Remove(OpenWorldPilotRoadTransit.Id);}
        private bool RestorePilotRoadTransit()
        {
            PilotRoadTransit=null;if(!_sections.TryGetValue(OpenWorldPilotRoadTransit.Id,out var raw))return true;
            if(EntryAct!=10||ResourceLandRoute.HasValue||PilotNorthTransit.HasValue||OpenWorldPilotTransit.HasValue||
               !PilotNorthVisit.HasValue||PilotNorthVisit.Value.Returning||PilotNorthVisit.Value.Spoke!=OpenWorldPilotSpoke.North||
               !Freight.Reported||!OpenWorldPilotRoadTransit.TryRead(raw,out var s))return false;
            if(s.Returning)
            {
                if(!Journey.Active||Journey.Location!=1||Journey.MapHash!=OpenWorldPilotRoadTransit.AuthoredRoadHash||
                   Journey.Route.X!=s.SourceXmm||Journey.Route.Z!=s.SourceZmm||Journey.Route.Tick!=s.ParkedTick)return false;
            }
            else if((Journey.Active&&(Journey.Location!=0||Journey.MapHash!=OpenWorldPilotRoadTransit.AuthoredRoadHash))||
                Woodland.SavedAct!=10||Woodland.SavedX!=s.SourceXmm||Woodland.SavedZ!=s.SourceZmm||Woodland.Tick!=s.ParkedTick)return false;
            PilotRoadTransit=s;return true;
        }
    }

    public sealed partial class ArenaSimulation
    {
        private bool _pilotRoadPreparing;
        public bool IsPilotStationRoadPassage
        {
            get
            {
                if(Progression.EntryAct!=10||!Progression.PilotNorthVisit.HasValue||
                   Progression.PilotNorthVisit.Value.Spoke!=OpenWorldPilotSpoke.North||Progression.PilotNorthVisit.Value.Returning||
                   Progression.PilotRoadTransit.HasValue||_journeyMaps?.Primary==null)return false;
                if((Progression.Journey.Active?Progression.Journey.MapHash:_journeyMaps.Primary.ContentHash)!=OpenWorldPilotRoadTransit.AuthoredRoadHash)return false;
                return !InJourney&&JourneyPassage==1||InJourney&&!InJourneyCave&&!InImmergruen&&JourneyPassage==-1;
            }
        }
        private bool PilotRoadAnchor(OpenWorldPilotRoadTransit s)
        {
            return !GameOver&&!LootOnGround&&CurrentTick==s.ParkedTick&&PlayerXmm==s.SourceXmm&&PlayerZmm==s.SourceZmm&&
                CanStand(PlayerXmm,PlayerZmm)&&Progression.EntryAct==10&&Progression.PilotNorthVisit.HasValue&&
                !Progression.PilotNorthVisit.Value.Returning&&Progression.PilotNorthVisit.Value.Spoke==OpenWorldPilotSpoke.North&&
                (s.Returning?InJourney&&!InJourneyCave&&!InImmergruen&&JourneyPassage==-1:!InJourney&&JourneyPassage==1);
        }
        private bool PilotRoadDestination(ArenaSimulation next,bool returning)
        {
            return next!=null&&next.Progression.EntryAct==10&&next.CanStand(next.PlayerXmm,next.PlayerZmm)&&
                (returning?!next.InJourney&&next.PlayerXmm==0&&next.PlayerZmm==15000:
                 next.InJourney&&!next.InJourneyCave&&!next.InImmergruen&&next.Progression.Journey.MapHash==OpenWorldPilotRoadTransit.AuthoredRoadHash&&next.PlayerXmm==0&&next.PlayerZmm==-109000);
        }
        public bool TryBeginPilotRoadTransit()
        {
            if(!IsPilotStationRoadPassage||GameOver||LootOnGround)return false;
            var s=new OpenWorldPilotRoadTransit(InJourney,(int)PlayerXmm,(int)PlayerZmm,CurrentTick,0);
            if(!s.ValidSource||!PilotRoadAnchor(s))return false;
            // Prepare without installing. A different original map/arrival must not be silently placed
            // against a corridor authored for this exact map and anchor.
            if(!PilotRoadDestination(TryTraversePassage(),s.Returning))return false;
            SaveWoodlandPlayer();Progression.SetPilotRoadTransit(s);return true;
        }
        private void StepPilotRoadTransit(long worldZInput)
        {
            if(!Progression.PilotRoadTransit.HasValue)return;
            var s=Progression.PilotRoadTransit.Value;if(!PilotRoadAnchor(s))return;
            long input=FixedMath.Clamp(s.Returning?-worldZInput:worldZInput,-10000,10000);
            if(Math.Abs(input)<200)return;
            var next = s.WithDistance(s.DistanceMm + WalkingStepMm * input / 10000);
            if (next.DistanceMm != s.DistanceMm) Progression.SetPilotRoadTransit(next);
        }
        public bool TryCancelPilotRoadTransit()
        {
            if(!Progression.PilotRoadTransit.HasValue||Progression.PilotRoadTransit.Value.DistanceMm!=0||!PilotRoadAnchor(Progression.PilotRoadTransit.Value))return false;
            Progression.SetPilotRoadTransit(null);return true;
        }
        public ArenaSimulation TryPreparePilotRoadArrival()
        {
            if(!Progression.PilotRoadTransit.HasValue)return null;
            var s=Progression.PilotRoadTransit.Value;if(!PilotRoadAnchor(s)||s.DistanceMm!=s.LengthMm)return null;
            ArenaSimulation next;
            _pilotRoadPreparing=true;
            try{next=TryTraversePassage();}finally{_pilotRoadPreparing=false;}
            if(!PilotRoadDestination(next,s.Returning))return null;
            next.Progression.SetPilotRoadTransit(null);return next;
        }
    }
}
