using System;
using System.Globalization;

namespace AreArpg.Core
{
    /// <summary>Isolated route through the actual existing city gate opening. The exterior approach
    /// is new pilot authority, not a rewrite of the purchased city's published walk map.
    /// The original Journey passage and gate remain the sole story/destination authority.</summary>
    public readonly struct OpenWorldPilotCityTransit
    {
        public const string Id="openworld-road-city.v1";
        // Actual native gate-probe bend at source-local x39.75; 7 tested clear alternatives.
        private static readonly (long X,long Z)[] Out={
            (482400,1074250),(482400,1125000),(479900,1132000),(479900,1141000),(482400,1142750),(482400,1144750)};
        private static readonly (long X,long Z)[] Back={
            (482400,1142750),(479900,1141000),(479900,1132000),(482400,1125000),(482400,1074250),(482400,965000)};
        public readonly bool Returning;
        public readonly int SourceXmm,SourceZmm;
        public readonly ulong ParkedTick;
        public readonly long DistanceMm;
        internal OpenWorldPilotCityTransit(bool returning,int x,int z,ulong tick,long distance)
        {Returning=returning;SourceXmm=x;SourceZmm=z;ParkedTick=tick;DistanceMm=distance;}
        public long StartXmm=>Returning?519650-SourceXmm:482400+SourceXmm;
        public long StartZmm=>Returning?1330000-SourceZmm:850000+SourceZmm;
        public long TargetXmm=>482400;
        public long TargetZmm=>Returning?965000:1144750;
        private (long X,long Z)[] Points=>Returning?Back:Out;
        private static long SegmentLength(long x,long z,long tx,long tz)=>FixedMath.IntegerSqrt((tx-x)*(tx-x)+(tz-z)*(tz-z));
        public long LengthMm
        {
            get
            {
                long x=StartXmm,z=StartZmm,d=0;
                foreach(var q in Points){d+=SegmentLength(x,z,q.X,q.Z);x=q.X;z=q.Z;}return d;
            }
        }
        private (long X,long Z) Position
        {
            get
            {
                long x=StartXmm,z=StartZmm,d=DistanceMm;
                foreach(var q in Points)
                {
                    long length=SegmentLength(x,z,q.X,q.Z);
                    if(length>0&&d<=length)return(x+(q.X-x)*d/length,z+(q.Z-z)*d/length);
                    d-=length;x=q.X;z=q.Z;
                }
                return(TargetXmm,TargetZmm);
            }
        }
        public long WorldXmm=>Position.X;
        public long WorldZmm=>Position.Z;
        public (long X, long Z, bool Reversing) ReadInput(long x, long z, bool hut)
        {
            long worldX = Returning ? -x : x, worldZ = Returning ? -z : z;
            // Preserve both axes until the simulation applies the radial dead zone.
            // The city route follows the camera, the hut doorway faces world east.
            bool reversing = hut ? OpenWorldPilotBridge.WantsRetreat(-worldX, worldZ)
                                 : OpenWorldPilotBridge.WantsRetreat(z, x);
            return (worldX, worldZ, reversing);
        }

        internal bool ValidSource
        {
            get
            {
                long x=(long)SourceXmm-(Returning?37250:0),z=(long)SourceZmm-(Returning?182250:112000);
                return Math.Abs(x)<=1800&&Math.Abs(z)<=1800&&x*x+z*z<=1800L*1800;
            }
        }
        // A rounded route parameter can move the two world axes farther than the stick requested.
        internal OpenWorldPilotCityTransit WithDistance(long requestedDistance)
        {
            long step = requestedDistance - DistanceMm;
            long target = Math.Max(0, Math.Min(LengthMm, requestedDistance));
            var origin = Position;
            for (; target != DistanceMm; target -= Math.Sign(step))
            {
                var next = new OpenWorldPilotCityTransit(Returning, SourceXmm, SourceZmm, ParkedTick, target);
                var point = next.Position;
                long dx = point.X - origin.X, dz = point.Z - origin.Z;
                if (dx * dx + dz * dz <= step * step) return next;
            }
            return this;
        }
        internal string Token()
        {
            var c=CultureInfo.InvariantCulture;
            return Id+"|"+(Returning?"back":"out")+"|"+SourceXmm.ToString(c)+"|"+SourceZmm.ToString(c)+"|"+ParkedTick.ToString(c)+"|"+DistanceMm.ToString(c)+"|"+ImmergruenLayout.PublishedMapHash.ToString("X16",c);
        }
        internal static bool TryRead(string raw,out OpenWorldPilotCityTransit state)
        {
            state=default;if(string.IsNullOrEmpty(raw)||raw.Length>180)return false;
            var c=CultureInfo.InvariantCulture;var f=raw.Split('|');
            if(f.Length!=7||f[0]!=Id||(f[1]!="out"&&f[1]!="back")||
               !int.TryParse(f[2],NumberStyles.AllowLeadingSign,c,out int x)||!int.TryParse(f[3],NumberStyles.AllowLeadingSign,c,out int z)||
               !ulong.TryParse(f[4],NumberStyles.None,c,out ulong tick)||!long.TryParse(f[5],NumberStyles.None,c,out long d)||
               f[6]!=ImmergruenLayout.PublishedMapHash.ToString("X16",c))return false;
            var s=new OpenWorldPilotCityTransit(f[1]=="back",x,z,tick,d);
            if(!s.ValidSource||d<0||d>s.LengthMm||s.Token()!=raw)return false;state=s;return true;
        }
    }

    public sealed partial class CharacterProgression
    {
        public OpenWorldPilotCityTransit? PilotCityTransit{get;private set;}
        internal void SetPilotCityTransit(OpenWorldPilotCityTransit? s)
        {PilotCityTransit=s;if(s.HasValue)SetSection(OpenWorldPilotCityTransit.Id,s.Value.Token());else _sections.Remove(OpenWorldPilotCityTransit.Id);}
        private bool RestorePilotCityTransit()
        {
            PilotCityTransit=null;if(!_sections.TryGetValue(OpenWorldPilotCityTransit.Id,out var raw))return true;
            if(EntryAct!=10||ResourceLandRoute.HasValue||PilotNorthTransit.HasValue||OpenWorldPilotTransit.HasValue||PilotRoadTransit.HasValue||
               !PilotNorthVisit.HasValue||PilotNorthVisit.Value.Returning||PilotNorthVisit.Value.Spoke!=OpenWorldPilotSpoke.North||
               !Freight.Reported||!Journey.Active||Journey.Location!=1||Journey.MapHash!=OpenWorldPilotRoadTransit.AuthoredRoadHash||Journey.InCastle||
               !OpenWorldPilotCityTransit.TryRead(raw,out var s)||Journey.InCity!=s.Returning)return false;
            if(s.Returning&&Journey.CityMapHash!=ImmergruenLayout.PublishedMapHash)return false;
            var floor=Journey.Current;
            if(floor==null||floor.X!=s.SourceXmm||floor.Z!=s.SourceZmm||floor.Tick!=s.ParkedTick)return false;
            PilotCityTransit=s;return true;
        }
    }

    public sealed partial class ArenaSimulation
    {
        private bool _pilotCityPreparing;
        public bool IsPilotRoadCityPassage
        {
            get
            {
                if(Progression.EntryAct!=10||!Progression.PilotNorthVisit.HasValue||
                   Progression.PilotNorthVisit.Value.Spoke!=OpenWorldPilotSpoke.North||Progression.PilotNorthVisit.Value.Returning||
                   Progression.PilotCityTransit.HasValue||Progression.PilotRoadTransit.HasValue||!InJourney||InJourneyCave||InImmergruenCastle||
                   _journeyMaps?.City?.ContentHash!=ImmergruenLayout.PublishedMapHash||Progression.Journey.MapHash!=OpenWorldPilotRoadTransit.AuthoredRoadHash)return false;
                return InImmergruen?JourneyPassage==-1:JourneyPassage==4;
            }
        }
        private bool PilotCityAnchor(OpenWorldPilotCityTransit s)
        {
            return !GameOver&&!LootOnGround&&CurrentTick==s.ParkedTick&&PlayerXmm==s.SourceXmm&&PlayerZmm==s.SourceZmm&&
                CanStand(PlayerXmm,PlayerZmm)&&Progression.EntryAct==10&&Progression.PilotNorthVisit.HasValue&&
                !Progression.PilotNorthVisit.Value.Returning&&Progression.PilotNorthVisit.Value.Spoke==OpenWorldPilotSpoke.North&&
                InJourney&&!InJourneyCave&&!InImmergruenCastle&&(s.Returning?InImmergruen&&JourneyPassage==-1:!InImmergruen&&JourneyPassage==4);
        }
        private bool PilotCityInnerLine(OpenWorldPilotCityTransit s)
        {
            if(!s.Returning)return true;
            long dx=37250L-s.SourceXmm,dz=187250L-s.SourceZmm,steps=Math.Max(Math.Abs(dx),Math.Abs(dz))/100+1;
            for(long i=0;i<=steps;i++)if(!JourneyGeometry.CanStand(s.SourceXmm+dx*i/steps,s.SourceZmm+dz*i/steps))return false;
            return true;
        }
        private bool PilotCityDestination(ArenaSimulation next,bool returning)
        {
            return next!=null&&next.InJourney&&!next.InJourneyCave&&!next.InImmergruenCastle&&next.CanStand(next.PlayerXmm,next.PlayerZmm)&&
                (returning?!next.InImmergruen&&next.PlayerXmm==0&&next.PlayerZmm==115000:
                 next.InImmergruen&&next.Progression.Journey.CityMapHash==ImmergruenLayout.PublishedMapHash&&next.PlayerXmm==37250&&next.PlayerZmm==185250);
        }
        public bool TryBeginPilotCityTransit()
        {
            if(!IsPilotRoadCityPassage||GameOver||LootOnGround)return false;
            var s=new OpenWorldPilotCityTransit(InImmergruen,(int)PlayerXmm,(int)PlayerZmm,CurrentTick,0);
            if(!s.ValidSource||!PilotCityAnchor(s)||!PilotCityInnerLine(s))return false;
            if(!PilotCityDestination(TryTraversePassage(),s.Returning))return false;
            SaveJourneyPlayer();Progression.SetPilotCityTransit(s);return true;
        }
        private void StepPilotCityTransit(long worldZInput)
        {
            if(!Progression.PilotCityTransit.HasValue)return;
            var s=Progression.PilotCityTransit.Value;if(!PilotCityAnchor(s))return;
            long input=FixedMath.Clamp(s.Returning?-worldZInput:worldZInput,-10000,10000);
            if(Math.Abs(input)<200)return;
            var next = s.WithDistance(s.DistanceMm + WalkingStepMm * input / 10000);
            if (next.DistanceMm != s.DistanceMm) Progression.SetPilotCityTransit(next);
        }
        public bool TryCancelPilotCityTransit()
        {
            if(Progression.PilotAlchemistHutVisit.HasValue||!Progression.PilotCityTransit.HasValue||Progression.PilotCityTransit.Value.DistanceMm!=0||!PilotCityAnchor(Progression.PilotCityTransit.Value))return false;
            Progression.SetPilotCityTransit(null);return true;
        }
        public ArenaSimulation TryPreparePilotCityArrival()
        {
            if(Progression.PilotAlchemistHutVisit.HasValue||!Progression.PilotCityTransit.HasValue)return null;
            var s=Progression.PilotCityTransit.Value;if(!PilotCityAnchor(s)||s.DistanceMm!=s.LengthMm)return null;
            ArenaSimulation next;_pilotCityPreparing=true;
            try{next=TryTraversePassage();}finally{_pilotCityPreparing=false;}
            if(!PilotCityDestination(next,s.Returning))return null;
            next.Progression.SetPilotCityTransit(null);return next;
        }
    }
}
