using System;

namespace AreArpg.Core
{
    /// <summary>Physical pilot approach recognition, not a second story/gate authority.
    /// A positive original unlock is not permission to teleport; the original travel/quest handoff must be attached first.</summary>
    public static class OpenWorldPilotGates
    {
        public enum Gate : byte { None, Village, AschenzollNorth, RotwellenFjordSouth, BlackCityEast }
        public enum Status : byte { NotAtGate, Busy, ExistingBridgeReady, OriginalStoryLocked, OriginalMapUnavailable, ExistingHandoffRequired, ReservedNoCoreGate, BlackCityLunarGateClosed, CliffApproachReady, CliffApproachNeedsCloser, BlackCityEntryReady }

        private const long ReachMm=2600;
        private static bool Near(long x,long z,long tx,long tz)
        {long dx=x-tx,dz=z-tz;return dx*dx+dz*dz<=ReachMm*ReachMm;}
        public static Gate Nearby(ArenaSimulation game)
        {
            var land=game?.ActiveResourceLand;
            if(land==null||land.InMansion)return Gate.None;
            if(land.AtReturn)return Gate.Village;
            if(Near(land.Xmm,land.Zmm,264000,599000))return Gate.AschenzollNorth;
            if(Near(land.Xmm,land.Zmm,362453,1574))return Gate.RotwellenFjordSouth;
            if(Near(land.Xmm,land.Zmm,649100,299880))return Gate.BlackCityEast;
            return Gate.None;
        }
        public static Status Check(ArenaSimulation game,Gate gate)
        {
            if(game==null||gate==Gate.None||Nearby(game)!=gate)return Status.NotAtGate;
            var land=game.ActiveResourceLand;
            if(game.GameOver||game.LootOnGround||land.ActiveEncounterIndex>=0||(game.Progression.OpenWorldPilotTransit.HasValue||game.Progression.PilotNorthTransit.HasValue||game.Progression.PilotCliffVisit.HasValue))return Status.Busy;
            if(gate==Gate.Village)return Status.ExistingBridgeReady;
            if(gate==Gate.BlackCityEast)
            {
                if(!OpenWorldPilotCliffPath.ValidAnchor(land.Xmm,land.Zmm))return Status.CliffApproachNeedsCloser;
                return game.CanBeginPilotCliffVisit?Status.CliffApproachReady:Status.Busy;
            }
            // Do not bypass the original first transport/woodland journey or activate story flags.
            // ReachedAschenzoll is set only by original TraverseWoodland when that city is actually entered.
            if(!game.Progression.Woodland.ReachedAschenzoll||!game.Progression.Regions.IsUnlocked(RegionNetwork.Aschenzoll,game.Progression.EntryAct))
                return Status.OriginalStoryLocked;
            if(gate==Gate.RotwellenFjordSouth&&!game.PilotHasOriginalFjordMap)return Status.OriginalMapUnavailable;
            // Even an existing unlocked destination remains non-committing until its actual transition and save scope are bound.
            return Status.ExistingHandoffRequired;
        }
        /// <summary>Owner decision 2026-12-25: every inward crossing is gated, never an outward crossing.
        /// This is a time predicate only, not a destination, story unlock or crossing authority.
        /// Near-half is a 45–55% illuminated disc in the existing moon presentation curve.
        /// The exact integer boundaries were enumerated against that curve over all 57,600 ticks;
        /// no floating point, wall-clock, separate time, persistent first-visit bypass or random draw.
        /// Check at the city-side inward boundary, not the start of the long cliff approach.</summary>
        public static bool BlackCityTimeAllowsTravel(ulong sourceLunarTick,bool returning)
        {
            if(returning)return true;
            ulong tick=WorldSkyClock.LunarTicks(sourceLunarTick);
            return VillageEconomyRules.IsNight(tick) &&
                ((tick>=19200UL&&tick<=19734UL)||(tick>=37866UL&&tick<=38399UL));
        }
        public static bool OriginalImmergruenRouteEligible(ArenaSimulation game) =>
            game!=null && game.Progression.Freight.Reported &&
            game.Progression.Regions.IsUnlocked(RegionNetwork.Reise,game.Progression.EntryAct) && game.PilotHasOriginalCityMap;
    }
    public sealed partial class ArenaSimulation
    {
        internal bool PilotHasOriginalFjordMap => _journeyMaps?.Borderland?.Fjord!=null;
        internal bool PilotHasOriginalCityMap => _journeyMaps?.City!=null;
    }
}
