using System;
using System.Globalization;

namespace AreArpg.Core
{
    /// <summary>Pilot-only, deterministic exterior connector authority. Only the village/Wildwood bridge is admitted.
    /// Existing village and expedition authorities remain parked while this optional connector state owns movement.</summary>
    public readonly struct OpenWorldPilotTransitState
    {
        public const string Id = "openworld-pilot-bridge.v1";
        public const long EndXmm = 196723, EndZmm = 0;
        public readonly bool Returning;
        public readonly ulong Seed, ParkedTick;
        public readonly int AnchorXmm, AnchorZmm;
        public readonly long DistanceMm;
        public long LengthMm => FixedMath.IntegerSqrt((EndXmm-AnchorXmm)*(EndXmm-AnchorXmm)+(EndZmm-AnchorZmm)*(EndZmm-AnchorZmm));
        public long Xmm => AnchorXmm+(EndXmm-AnchorXmm)*DistanceMm/LengthMm;
        public long Zmm => AnchorZmm+(EndZmm-AnchorZmm)*DistanceMm/LengthMm;
        internal OpenWorldPilotTransitState(bool returning,ulong seed,ulong tick,int x,int z,long distance)
        { Returning=returning;Seed=seed;ParkedTick=tick;AnchorXmm=x;AnchorZmm=z;DistanceMm=distance; }
        internal OpenWorldPilotTransitState WithDistance(long distance) =>
            new OpenWorldPilotTransitState(Returning,Seed,ParkedTick,AnchorXmm,AnchorZmm,distance);
        internal ResourceLandRouteState Anchor => new ResourceLandRouteState(false,4723,299880,Seed,ParkedTick,AnchorXmm,AnchorZmm);
        internal string Token()
        {
            var c=CultureInfo.InvariantCulture;
            return Id+"|"+ResourceLandRouteState.LayoutHash+"|"+(Returning?"return":"depart")+"|"+Seed.ToString("X16",c)+"|"+ParkedTick.ToString(c)+"|"+AnchorXmm.ToString(c)+"|"+AnchorZmm.ToString(c)+"|"+DistanceMm.ToString(c);
        }
        internal static bool TryRead(string token,out OpenWorldPilotTransitState state)
        {
            state=default;
            if(string.IsNullOrEmpty(token)||token.Length>220)return false;
            var c=CultureInfo.InvariantCulture;var f=token.Split('|');
            if(f.Length!=8||f[0]!=Id||f[1]!=ResourceLandRouteState.LayoutHash||(f[2]!="return"&&f[2]!="depart")||
               !ulong.TryParse(f[3],NumberStyles.AllowHexSpecifier,c,out ulong seed)||
               !ulong.TryParse(f[4],NumberStyles.None,c,out ulong tick)||
               !int.TryParse(f[5],NumberStyles.AllowLeadingSign,c,out int x)||
               !int.TryParse(f[6],NumberStyles.AllowLeadingSign,c,out int z)||
               !long.TryParse(f[7],NumberStyles.None,c,out long distance)||
               !ResourceLandExpedition.ValidVillageAnchor(x,z))return false;
            var q=new OpenWorldPilotTransitState(f[2]=="return",seed,tick,x,z,distance);
            if(distance<0||distance>q.LengthMm||q.Token()!=token)return false;
            state=q;return true;
        }
    }

    public sealed partial class CharacterProgression
    {
        public OpenWorldPilotTransitState? OpenWorldPilotTransit { get; private set; }

        // Receipts of completed visits remain portable. Active projection and pack ownership require the pilot.
        public bool RequiresOpenWorldRuntime => PilgrimWalk.HasValue || OpenWorldPilotTransit.HasValue || PilotNorthTransit.HasValue ||
            PilotNorthVisit.HasValue || PilotRoadTransit.HasValue || PilotCityTransit.HasValue ||
            PilotCliffVisit.HasValue || PilotHiddenFjordVisit.HasValue || PilotAlchemistHutVisit.HasValue ||
            PilotPacks?.ActiveSite >= 0;
        internal void SetOpenWorldPilotTransit(OpenWorldPilotTransitState? state)
        {
            OpenWorldPilotTransit=state;
            if(state.HasValue)SetSection(OpenWorldPilotTransitState.Id,state.Value.Token());
            else _sections.Remove(OpenWorldPilotTransitState.Id);
        }
        // The Forge stays parked during an outing. Carry just its completed
        // lunar displacement, never a second ticking clock. Absent means zero.
        private const string PilotMoonSection = "openworld-pilot-moon.v1";
        internal ulong PilotMoonOffset { get; private set; }

        internal void CompletePilotSky(ulong outing)
        {
            PilotMoonOffset = WorldSkyClock.LunarTicks(PilotMoonOffset + WorldSkyClock.LunarTicks(outing));
            if (PilotMoonOffset == 0) _sections.Remove(PilotMoonSection);
            else SetSection(PilotMoonSection, PilotMoonOffset.ToString(CultureInfo.InvariantCulture));
        }

        private bool RestoreOpenWorldPilotTransit()
        {
            PilotMoonOffset = 0;
            if (_sections.TryGetValue(PilotMoonSection, out var moon))
            {
                if (!ulong.TryParse(moon, NumberStyles.None, CultureInfo.InvariantCulture, out ulong offset) ||
                    offset == 0 || offset >= WorldSkyClock.TicksPerLunarCycle ||
                    moon != offset.ToString(CultureInfo.InvariantCulture)) return false;
                PilotMoonOffset = offset;
            }
            OpenWorldPilotTransit=null;
            if(!_sections.TryGetValue(OpenWorldPilotTransitState.Id,out var token))return true;
            if(EntryAct!=2||(Journey.Active&&!AllowsPilotParkedJourney)||ResourceLandRoute.HasValue||!OpenWorldPilotTransitState.TryRead(token,out var s))return false;
            var forge=Social.Forge;
            if(forge!=null&&(!ForgeVillageCheckpoint.TryRead(forge.Checkpoint,out var village)||(village!=null&&!s.Anchor.Matches(village))))return false;
            OpenWorldPilotTransit=s;return true;
        }
    }

    public sealed partial class ArenaSimulation
    {
        // Returning records which side closed the last outing. Reaching the same
        // shore again needs live forward input, never an idle return checkpoint.
        public bool AtWildwoodBridgeEntry
        {
            get
            {
                if (!Progression.OpenWorldPilotTransit.HasValue) return false;
                var bridge = Progression.OpenWorldPilotTransit.Value;
                return bridge.DistanceMm == bridge.LengthMm && (!bridge.Returning || _directionXbp >= OpenWorldPilotBridge.AxisThresholdBp);
            }
        }
    }

    public static class OpenWorldPilotBridge
    {
        internal const long AxisThresholdBp = 200;

        // Preserve the strict east-facing cone on the original sample, but let
        // the same radial dead zone as SetMoveInput decide if it is live.
        public static bool WantsDeparture(long x, long z) =>
            x > 0 && -x < z && z < x && ArenaSimulation.NormalizeMoveInput(x, z).X > 0;

        public static bool WantsWildwoodReturn(long x, long z) =>
            x != long.MinValue && WantsDeparture(-x, z);

        public static bool WantsRetreat(long x, long z) =>
            ArenaSimulation.NormalizeMoveInput(x, z).X <= -AxisThresholdBp;

        public static bool AnchorMatches(ArenaSimulation game,OpenWorldPilotTransitState s) =>
            game!=null&&game.ActiveResourceLand==null&&!game.Progression.ResourceLandRoute.HasValue&&game.IsVillage&&game.InsidePlace==VillagePlace.None&&
            !game.GameOver&&!game.LootOnGround&&game.ResourceLandWorldSeed==s.Seed&&game.CurrentTick==s.ParkedTick&&game.PlayerXmm==s.AnchorXmm&&game.PlayerZmm==s.AnchorZmm;
        public static bool TryRestore(ArenaSimulation game)
        {
            if(game==null||!game.Progression.OpenWorldPilotTransit.HasValue)return false;
            var s=game.Progression.OpenWorldPilotTransit.Value;
            if(AnchorMatches(game,s))return true;
            return game.ActiveResourceLand==null&&!game.Progression.ResourceLandRoute.HasValue&&game.IsVillage&&game.InsidePlace==VillagePlace.None&&
                !game.GameOver&&!game.LootOnGround&&game.RestoreResourceLandAnchor(s.Anchor)&&AnchorMatches(game,s);
        }
        public static bool TryBeginDeparture(ArenaSimulation game)
        {
            if(game==null||game.ActiveResourceLand!=null||game.Progression.OpenWorldPilotTransit.HasValue||!ResourceLandExpedition.CanDepart(game))return false;
            // Older Act II saves have no pilot marker. Only park a completed Journey after all departure gates pass.
            if (game.Progression.Journey.Active) game.Progression.SetPilotParkedJourney(true);
            game.SetMoveInput(0,0);
            game.Progression.SetOpenWorldPilotTransit(new OpenWorldPilotTransitState(false,game.ResourceLandWorldSeed,game.CurrentTick,(int)game.PlayerXmm,(int)game.PlayerZmm,0));
            return true;
        }
        public static bool TryBeginReturn(ArenaSimulation game)
        {
            if(game==null||game.Progression.OpenWorldPilotTransit.HasValue||game.ActiveResourceLand==null||!game.Progression.ResourceLandRoute.HasValue)return false;
            var old=game.Progression.ResourceLandRoute.Value;var land=game.ActiveResourceLand;
            if(game.GameOver||game.LootOnGround||!land.AtReturn||!land.AtBridgeAnchor||land.InMansion||land.ActiveEncounterIndex>=0)return false;
            var s=new OpenWorldPilotTransitState(true,old.VillageSeed,old.ParkedTick,old.VillageXmm,old.VillageZmm,0);
            ulong outing = land.SkyTicks;
            if(!land.TryReturn())return false;
            // Existing return action owns health, rewards and route clear, not the bridge.
            if(!AnchorMatches(game,s))throw new InvalidOperationException("Existing village return anchor differs");
            game.SetMoveInput(0,0);
            game.Progression.CompletePilotSky(outing);
            game.Progression.SetOpenWorldPilotTransit(s.WithDistance(s.LengthMm));return true;
        }
        public static bool Advance(ArenaSimulation game,long worldXInputBp)
        {
            if(game==null||!game.Progression.OpenWorldPilotTransit.HasValue||!TryRestore(game))return false;
            var s=game.Progression.OpenWorldPilotTransit.Value;
            long input=FixedMath.Clamp(worldXInputBp,-10000,10000);
            if(Math.Abs(input)<AxisThresholdBp)return false;
            long delta=game.WalkingStepMm*input/10000;
            long next=Math.Max(0,Math.Min(s.LengthMm,s.DistanceMm+delta));
            if(next==s.DistanceMm)return false;
            var target=s.WithDistance(next);
            // Integer projection can spend the full step on X and still move on Z.
            // With the village gate's slope (< 0.015), one millimetre suffices.
            long dx=target.Xmm-s.Xmm, dz=target.Zmm-s.Zmm;
            if(dx*dx+dz*dz>delta*delta)
                target=s.WithDistance(next-Math.Sign(delta));
            game.Progression.SetOpenWorldPilotTransit(target);return true;
        }
        public static bool TryCompleteDeparture(ArenaSimulation game,ResourceLandExpedition land)
        {
            if(game==null||land==null||!game.Progression.OpenWorldPilotTransit.HasValue)return false;
            var s=game.Progression.OpenWorldPilotTransit.Value;
            if (!game.AtWildwoodBridgeEntry || !land.AtBridgeAnchor || !TryRestore(game)) return false;
            game.SetMoveInput(0,0);
            game.Progression.SetOpenWorldPilotTransit(null);
            if(land.TryBind(game))return true;
            game.Progression.SetOpenWorldPilotTransit(s);return false;
        }
        // A failed entry can only release the outbound end of a bridge whose
        // original village still owns this exact tick. Never repair a changed anchor here.
        public static bool TryAbortFailedDeparture(ArenaSimulation game)
        {
            if (game == null || !game.Progression.OpenWorldPilotTransit.HasValue) return false;
            var transit = game.Progression.OpenWorldPilotTransit.Value;
            if (transit.Returning || transit.DistanceMm != transit.LengthMm || !AnchorMatches(game, transit))
                return false;
            game.SetMoveInput(0, 0);
            game.Progression.SetOpenWorldPilotTransit(null);
            return true;
        }


        /// <summary>Emergency recovery for unavailable exterior content, never an ordinary passage.
        /// The already parked village must own the exact checkpoint at every distance.</summary>
        public static bool TryAbortUnavailableExterior(ArenaSimulation game)
        {
            if(game==null||!game.Progression.OpenWorldPilotTransit.HasValue)return false;
            var transit=game.Progression.OpenWorldPilotTransit.Value;
            if(!AnchorMatches(game,transit))return false;
            game.SetMoveInput(0,0);
            game.Progression.SetOpenWorldPilotTransit(null);
            return true;
        }

        public static bool TryFinishAtVillage(ArenaSimulation game)
        {
            if(game==null||!game.Progression.OpenWorldPilotTransit.HasValue||!TryRestore(game))return false;
            var s=game.Progression.OpenWorldPilotTransit.Value;
            if(s.DistanceMm!=0)return false;
            game.SetMoveInput(0,0);
            game.Progression.SetOpenWorldPilotTransit(null);return true;
        }
    }
}
