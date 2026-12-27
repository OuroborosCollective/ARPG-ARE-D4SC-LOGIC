using System;
using System.Globalization;

namespace AreArpg.Core
{
    /// <summary>Isolated pilot-only north approach. The original source expedition remains parked.
    /// No city is entered until the original unlock, the whole physical connector and the original
    /// station arrival are validated. First-visit story flags are never manufactured here.</summary>
    public readonly struct OpenWorldPilotNorthTransit
    {
        public const string Id = "openworld-north-transit.v1";
        public const long StationWorldXmm = 456000, StationWorldZmm = 515000;
        public readonly int LocalXmm, LocalZmm;
        public readonly long DistanceMm;
        public readonly OpenWorldPilotSpoke Spoke;
        public long StartXmm => LocalXmm + OpenWorldPilotProjection.WildwoodOffsetXmm;
        public long StartZmm => LocalZmm + OpenWorldPilotProjection.WildwoodOffsetZmm;
        public long TargetXmm=>OpenWorldPilotSpokeGeometry.WorldX(Spoke,OpenWorldPilotSpokeGeometry.LocalArrivalX(Spoke),OpenWorldPilotSpokeGeometry.LocalArrivalZ(Spoke));
        public long TargetZmm=>OpenWorldPilotSpokeGeometry.WorldZ(Spoke,OpenWorldPilotSpokeGeometry.LocalArrivalX(Spoke),OpenWorldPilotSpokeGeometry.LocalArrivalZ(Spoke));
        public long LengthMm=>OpenWorldPilotSpokeGeometry.Length(Spoke,StartXmm,StartZmm,TargetXmm,TargetZmm);
        public long WorldXmm=>OpenWorldPilotSpokeGeometry.Position(Spoke,StartXmm,StartZmm,TargetXmm,TargetZmm,DistanceMm).X;
        public long WorldZmm=>OpenWorldPilotSpokeGeometry.Position(Spoke,StartXmm,StartZmm,TargetXmm,TargetZmm,DistanceMm).Z;
        internal OpenWorldPilotNorthTransit(int x,int z,long distance,OpenWorldPilotSpoke spoke=OpenWorldPilotSpoke.North){LocalXmm=x;LocalZmm=z;DistanceMm=distance;Spoke=spoke;}
        internal OpenWorldPilotNorthTransit WithDistance(long distance)=>new OpenWorldPilotNorthTransit(LocalXmm,LocalZmm,distance,Spoke);
        internal bool AnchorMatches(ResourceLandRouteState route)=>!route.InMansion && route.Xmm==LocalXmm && route.Zmm==LocalZmm;
        internal bool AtNorthGate=>OpenWorldPilotSpokeGeometry.ValidGate(Spoke,LocalXmm,LocalZmm);
        internal string Token()
        {
            var c=CultureInfo.InvariantCulture;
            return Id+"|"+ResourceLandRouteState.LayoutHash+"|"+LocalXmm.ToString(c)+"|"+LocalZmm.ToString(c)+"|"+DistanceMm.ToString(c)+(Spoke==OpenWorldPilotSpoke.South?"|south":"");
        }
        internal static bool TryRead(string token,out OpenWorldPilotNorthTransit result)
        {
            result=default;if(string.IsNullOrEmpty(token)||token.Length>180)return false;
            var c=CultureInfo.InvariantCulture;var f=token.Split('|');
            if((f.Length!=5&&(f.Length!=6||f[5]!="south"))||f[0]!=Id||f[1]!=ResourceLandRouteState.LayoutHash||
               !int.TryParse(f[2],NumberStyles.None,c,out int x)||!int.TryParse(f[3],NumberStyles.None,c,out int z)||
               !long.TryParse(f[4],NumberStyles.None,c,out long d))return false;
            var s=new OpenWorldPilotNorthTransit(x,z,d,f.Length==6?OpenWorldPilotSpoke.South:OpenWorldPilotSpoke.North);
            if(!s.AtNorthGate||!ResourceLandExpedition.ValidPosition(x,z,false)||d<0||d>s.LengthMm||s.Token()!=token)return false;
            result=s;return true;
        }
    }

    public sealed partial class CharacterProgression
    {
        public OpenWorldPilotNorthTransit? PilotNorthTransit { get; private set; }
        internal void SetPilotNorthTransit(OpenWorldPilotNorthTransit? s)
        {
            PilotNorthTransit=s;
            if(s.HasValue)SetSection(OpenWorldPilotNorthTransit.Id,s.Value.Token());else _sections.Remove(OpenWorldPilotNorthTransit.Id);
        }
        private bool RestorePilotNorthTransit()
        {
            PilotNorthTransit=null;
            if(!_sections.TryGetValue(OpenWorldPilotNorthTransit.Id,out var token))return true;
            if(EntryAct!=2||(Journey.Active&&!AllowsPilotParkedJourney)||OpenWorldPilotTransit.HasValue||!ResourceLandRoute.HasValue||
                !Woodland.ReachedAschenzoll||!Regions.IsUnlocked(RegionNetwork.Aschenzoll,EntryAct)||
                !OpenWorldPilotNorthTransit.TryRead(token,out var s)||!s.AnchorMatches(ResourceLandRoute.Value))return false;
            PilotNorthTransit=s;return true;
        }
    }

    public sealed partial class ArenaSimulation
    {
        private bool NorthTransitAnchor()
        {
            if(!Progression.PilotNorthTransit.HasValue||!Progression.ResourceLandRoute.HasValue||ActiveResourceLand==null||
                !IsVillage||CurrentTick!=Progression.ResourceLandRoute.Value.ParkedTick||GameOver||LootOnGround||
                ActiveResourceLand.ActiveEncounterIndex>=0||!Progression.Woodland.ReachedAschenzoll||
                !Progression.Regions.IsUnlocked(RegionNetwork.Aschenzoll,Progression.EntryAct))return false;
            var s=Progression.PilotNorthTransit.Value;
            return s.AnchorMatches(Progression.ResourceLandRoute.Value)&&!ActiveResourceLand.InMansion&&
                ActiveResourceLand.Xmm==s.LocalXmm&&ActiveResourceLand.Zmm==s.LocalZmm;
        }
        public bool TryBeginPilotNorthTransit()=>TryBeginPilotHubTransit(OpenWorldPilotSpoke.North);
        public bool TryBeginPilotSouthTransit()=>TryBeginPilotHubTransit(OpenWorldPilotSpoke.South);
        private bool TryBeginPilotHubTransit(OpenWorldPilotSpoke spoke)
        {
            if(Progression.PilotNorthTransit.HasValue||!Progression.ResourceLandRoute.HasValue||
                OpenWorldPilotGates.Check(this,OpenWorldPilotSpokeGeometry.Gate(spoke))!=OpenWorldPilotGates.Status.ExistingHandoffRequired)return false;
            var s=new OpenWorldPilotNorthTransit((int)ActiveResourceLand.Xmm,(int)ActiveResourceLand.Zmm,0,spoke);
            if(!s.AnchorMatches(Progression.ResourceLandRoute.Value)||!s.AtNorthGate||!CanStand(PlayerXmm,PlayerZmm))return false;
            Progression.SetPilotNorthTransit(s);return true;
        }
        // Only the simulation's normal fixed tick advances this section; the expedition remains bound at the source gate.
        private void StepPilotNorthTransit(long worldZInput)
        {
            if(!NorthTransitAnchor())return;
            var s=Progression.PilotNorthTransit.Value;
            long input=FixedMath.Clamp(s.Spoke==OpenWorldPilotSpoke.South?-worldZInput:worldZInput,-10000,10000);
            if(Math.Abs(input)<200)return;
            long d=OpenWorldPilotSpokeGeometry.Advance(s.Spoke,s.StartXmm,s.StartZmm,s.TargetXmm,s.TargetZmm,
                s.DistanceMm,PlayerSpeedMmPerTick*input/10000);
            if(d!=s.DistanceMm)Progression.SetPilotNorthTransit(s.WithDistance(d));
        }
        public bool TryCancelPilotNorthTransit()
        {
            if(!NorthTransitAnchor()||Progression.PilotNorthTransit.Value.DistanceMm!=0)return false;
            Progression.SetPilotNorthTransit(null);return true;
        }
        /// <summary>Prepare original Act10 station arrival on a copied canonical checkpoint.
        /// Not a commit: old expedition and save remain valid until existing runtime readback succeeds.</summary>
        public ArenaSimulation TryPreparePilotNorthStation()
        {
            if(!NorthTransitAnchor())return null;
            var s=Progression.PilotNorthTransit.Value;
            if(s.DistanceMm!=s.LengthMm||!TryCopyProgressionForTravel(out var p))return null;
            int remainingHealth=ActiveResourceLand.ExpeditionHealth;
            p.SetPilotNorthVisit(new OpenWorldPilotNorthVisit(Progression.ResourceLandRoute.Value,-1,(int)OpenWorldPilotSpokeGeometry.LocalArrivalX(s.Spoke),(int)OpenWorldPilotSpokeGeometry.LocalArrivalZ(s.Spoke),s.Spoke));
            p.SetPilotNorthTransit(null);p.ResourceLandRoute=null;p.WildwoodFight=null;
            // Reuse the original woodland transition's actual station arrival, without setting ReachedAschenzoll:
            // the prior genuine station visit is a prerequisite of this revisitation path.
            p.TravelHunger(10,false);
            var next=new ArenaSimulation(_runSeed,p,CryptDepth,_lootCatalog,_journeyMaps);
            long localX=OpenWorldPilotSpokeGeometry.LocalArrivalX(s.Spoke),localZ=OpenWorldPilotSpokeGeometry.LocalArrivalZ(s.Spoke);
            if(!next.CanStand(localX,localZ)||(s.Spoke==OpenWorldPilotSpoke.South&&next.FjordMap==null))return null;
            next.PlayerXmm=next.PrevPlayerXmm=localX;next.PlayerZmm=next.PrevPlayerZmm=localZ;
            next.BindCompanion(true);next.PlayerHealth=Math.Min(remainingHealth,next.MaxPlayerHealth);next.Resource=Resource;
            for(int i=0;i<4;i++)next.Cooldowns[i]=Cooldowns[i];
            next.SaveWoodlandPlayer();next.SaveRoadPlayer();next.SaveInvestigationPlayer();
            return next;
        }
    }
}
