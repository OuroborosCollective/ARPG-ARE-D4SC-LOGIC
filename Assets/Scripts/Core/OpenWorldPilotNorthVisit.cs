using System;
using System.Globalization;
using System.Text;
namespace AreArpg.Core
{
    /// <summary>Original village departure anchor retained for a voluntary, already-unlocked
    /// pilot station revisit. Idle is -1; active reverse travel counts back to the real Wildwood gate.</summary>
    public readonly struct OpenWorldPilotNorthVisit
    {
        public const string Id="openworld-north-visit.v1";
        public readonly ResourceLandRouteState Source;
        public readonly long DistanceMm;
        public readonly int StationXmm,StationZmm;
        public readonly OpenWorldPilotSpoke Spoke;
        public bool Returning=>DistanceMm>=0;
        public long NorthXmm=>Source.Xmm+OpenWorldPilotProjection.WildwoodOffsetXmm;
        public long NorthZmm=>Source.Zmm+OpenWorldPilotProjection.WildwoodOffsetZmm;
        public long StationWorldXmm=>OpenWorldPilotSpokeGeometry.WorldX(Spoke,StationXmm,StationZmm);
        public long StationWorldZmm=>OpenWorldPilotSpokeGeometry.WorldZ(Spoke,StationXmm,StationZmm);
        public long LengthMm=>OpenWorldPilotSpokeGeometry.Length(Spoke,NorthXmm,NorthZmm,StationWorldXmm,StationWorldZmm);
        public long WorldXmm=>OpenWorldPilotSpokeGeometry.Position(Spoke,NorthXmm,NorthZmm,StationWorldXmm,StationWorldZmm,Math.Max(0,DistanceMm)).X;
        public long WorldZmm=>OpenWorldPilotSpokeGeometry.Position(Spoke,NorthXmm,NorthZmm,StationWorldXmm,StationWorldZmm,Math.Max(0,DistanceMm)).Z;
        internal OpenWorldPilotNorthVisit(ResourceLandRouteState source,long distance,int x=0,int z=-15000,OpenWorldPilotSpoke spoke=OpenWorldPilotSpoke.North){Source=source;DistanceMm=distance;StationXmm=x;StationZmm=z;Spoke=spoke;}
        internal OpenWorldPilotNorthVisit WithDistance(long d)=>new OpenWorldPilotNorthVisit(Source,d,StationXmm,StationZmm,Spoke);
        internal bool ValidStationAnchor
        {
            get{
                if(Spoke==OpenWorldPilotSpoke.North&&!BorderlandMaps.InStation(StationXmm,StationZmm))return false;
                if(Spoke==OpenWorldPilotSpoke.South&&StationXmm>=BorderlandMaps.FjordEdgeXmm)return false;
                long dx=StationXmm-OpenWorldPilotSpokeGeometry.LocalArrivalX(Spoke),dz=StationZmm-OpenWorldPilotSpokeGeometry.LocalArrivalZ(Spoke);
                return dx*dx+dz*dz<=2600L*2600L;
            }
        }
        internal string Token()=>Id+"|"+DistanceMm.ToString(CultureInfo.InvariantCulture)+"|"+StationXmm.ToString(CultureInfo.InvariantCulture)+"|"+StationZmm.ToString(CultureInfo.InvariantCulture)+"|"+Convert.ToBase64String(Encoding.UTF8.GetBytes(Source.Token()))+(Spoke==OpenWorldPilotSpoke.South?"|south":"");
        internal static bool TryRead(string token,out OpenWorldPilotNorthVisit result)
        {
            result=default;if(string.IsNullOrEmpty(token)||token.Length>300)return false;
            var f=token.Split('|');var c=CultureInfo.InvariantCulture;
            if((f.Length!=5&&(f.Length!=6||f[5]!="south"))||f[0]!=Id||!long.TryParse(f[1],NumberStyles.AllowLeadingSign,c,out long d)||
                !int.TryParse(f[2],NumberStyles.AllowLeadingSign,c,out int x)||!int.TryParse(f[3],NumberStyles.AllowLeadingSign,c,out int z))return false;
            string source;
            try{source=Encoding.UTF8.GetString(Convert.FromBase64String(f[4]));}catch(FormatException){return false;}
            if(!ResourceLandRouteState.TryRead(source,out var route)||route.InMansion)return false;
            var s=new OpenWorldPilotNorthVisit(route,d,x,z,f.Length==6?OpenWorldPilotSpoke.South:OpenWorldPilotSpoke.North);
            if(!new OpenWorldPilotNorthTransit(route.Xmm,route.Zmm,0,s.Spoke).AtNorthGate||!s.ValidStationAnchor||d< -1||d>s.LengthMm||s.Token()!=token)return false;
            result=s;return true;
        }
    }
    public sealed partial class CharacterProgression
    {
        public OpenWorldPilotNorthVisit? PilotNorthVisit {get;private set;}
        internal void SetPilotNorthVisit(OpenWorldPilotNorthVisit? s)
        {
            PilotNorthVisit=s;if(s.HasValue)SetSection(OpenWorldPilotNorthVisit.Id,s.Value.Token());else _sections.Remove(OpenWorldPilotNorthVisit.Id);
        }
        private bool RestorePilotNorthVisit()
        {
            PilotNorthVisit=null;
            if(!_sections.TryGetValue(OpenWorldPilotNorthVisit.Id,out var token))return true;
            if(EntryAct!=10||ResourceLandRoute.HasValue||PilotNorthTransit.HasValue||OpenWorldPilotTransit.HasValue||
                !Woodland.ReachedAschenzoll||!OpenWorldPilotNorthVisit.TryRead(token,out var s)||
                (s.Returning&&((Journey.Active&&Journey.Location!=0)||Woodland.SavedAct!=10||Woodland.SavedX!=s.StationXmm||Woodland.SavedZ!=s.StationZmm)))return false;
            var forge=Social.Forge;
            if(forge!=null&&(!ForgeVillageCheckpoint.TryRead(forge.Checkpoint,out var village)||(village!=null&&!s.Source.Matches(village))))return false;
            PilotNorthVisit=s;return true;
        }
    }
    public sealed partial class ArenaSimulation
    {
        // A first story visit still reaches the local freight desk and returns through
        // the woods. Only the route walked through Wildwood grants the onward passage.
        // Old saves beyond the shore can return to the station once, without a teleport.
        public OpenWorldPilotSpoke? FjordBarrierSide => Progression.PilotNorthVisit?.Spoke ??
            (_journeyMaps?.CentralHub == true ? OpenWorldPilotSpoke.North : (OpenWorldPilotSpoke?)null);

        public bool FjordBarrierActive => FjordActive && FjordBarrierSide.HasValue &&
            InFjord == (FjordBarrierSide == OpenWorldPilotSpoke.South);

        private bool PilotHubSpokeAllows(long x) =>
            !FjordBarrierActive || (x < BorderlandMaps.FjordEdgeXmm) == InFjord;

        private bool AtPilotStationReturn
        {
            get{
                if(!Progression.PilotNorthVisit.HasValue||Progression.EntryAct!=10||InJourney)return false;
                var spoke=Progression.PilotNorthVisit.Value.Spoke;
                if(spoke==OpenWorldPilotSpoke.North&&!BorderlandMaps.InStation(PlayerXmm,PlayerZmm))return false;
                if(spoke==OpenWorldPilotSpoke.South&&(FjordMap==null||FjordPlace!=FjordPlace.HarbourRoad))return false;
                return CanStand(PlayerXmm,PlayerZmm)&&DistanceSquared(PlayerXmm,PlayerZmm,OpenWorldPilotSpokeGeometry.LocalArrivalX(spoke),OpenWorldPilotSpokeGeometry.LocalArrivalZ(spoke))<=FixedMath.Square(2600);
            }
        }
        public bool CanBeginPilotNorthReturn => Progression.PilotNorthVisit.HasValue&&!Progression.PilotNorthVisit.Value.Returning&&AtPilotStationReturn&&!GameOver&&!LootOnGround;
        public bool TryBeginPilotNorthReturn()
        {
            if(!Progression.PilotNorthVisit.HasValue||Progression.PilotNorthVisit.Value.Returning||!AtPilotStationReturn||GameOver||LootOnGround)return false;
            var s=new OpenWorldPilotNorthVisit(Progression.PilotNorthVisit.Value.Source,-1,(int)PlayerXmm,(int)PlayerZmm,Progression.PilotNorthVisit.Value.Spoke);
            if(!s.ValidStationAnchor)return false;
            SaveWoodlandPlayer();
            Progression.SetPilotNorthVisit(s.WithDistance(s.LengthMm));return true;
        }
        private void StepPilotNorthReturn(long worldZInput)
        {
            if(!Progression.PilotNorthVisit.HasValue||!Progression.PilotNorthVisit.Value.Returning||!AtPilotStationReturn||GameOver||LootOnGround)return;
            var s=Progression.PilotNorthVisit.Value;if(PlayerXmm!=s.StationXmm||PlayerZmm!=s.StationZmm)return;long input=FixedMath.Clamp(s.Spoke==OpenWorldPilotSpoke.South?-worldZInput:worldZInput,-10000,10000);
            if(Math.Abs(input)<200)return;
            long d=OpenWorldPilotSpokeGeometry.Advance(s.Spoke,s.NorthXmm,s.NorthZmm,s.StationWorldXmm,s.StationWorldZmm,
                s.DistanceMm,PlayerSpeedMmPerTick*input/10000);
            if(d!=s.DistanceMm)Progression.SetPilotNorthVisit(s.WithDistance(d));
        }
        public bool TryCancelPilotNorthReturn()
        {
            if(!Progression.PilotNorthVisit.HasValue||!AtPilotStationReturn)return false;
            var s=Progression.PilotNorthVisit.Value;
            if(!s.Returning||s.DistanceMm!=s.LengthMm||PlayerXmm!=s.StationXmm||PlayerZmm!=s.StationZmm)return false;
            Progression.SetPilotNorthVisit(s.WithDistance(-1));return true;
        }
        /// <summary>After physical reverse crossing prepare the original bound Wildwood using the
        /// existing route anchor validator and genuine original source layout. Source station stays unchanged.</summary>
        public ArenaSimulation TryPreparePilotNorthWildwood(ResourceLandExpedition destination)
        {
            if(destination==null||!Progression.PilotNorthVisit.HasValue||!AtPilotStationReturn||GameOver||LootOnGround)return null;
            var s=Progression.PilotNorthVisit.Value;
            if(!s.Returning||s.DistanceMm!=0||PlayerXmm!=s.StationXmm||PlayerZmm!=s.StationZmm||!TryCopyProgressionForTravel(out var p))return null;
            p.TravelHunger(2,true);p.SetPilotNorthVisit(null);p.SetPilotParkedJourney(p.Journey.Active&&p.Journey.Location==0);p.ResourceLandRoute=s.Source;
            // The station session can have a different seed on old saves. Rebind
            // the actual parked village and retain the normal anchor validation.
            var next = new ArenaSimulation(s.Source.VillageSeed, p, CryptDepth, _lootCatalog, _journeyMaps);
            if(!destination.TryBind(next))return null;
            next.PlayerHealth=Math.Min(PlayerHealth,next.MaxPlayerHealth);next.Resource=Resource;
            for(int i=0;i<4;i++)next.Cooldowns[i]=Cooldowns[i];
            return next;
        }
    }
}
