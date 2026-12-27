using System;

namespace AreArpg.Core
{
    // Experimental presentation mapping, present only in the isolated open-world workspace.
    // Positions, route gates, quest flags and save ownership remain with the existing Core.
    public static class OpenWorldPilotProjection
    {
        public const int WildwoodOffsetXmm = 192000;
        public const int WildwoodOffsetYmm = -43431; // native layout placement, rounded to integer millimetres
        public const int WildwoodOffsetZmm = -299880;

        public enum Space : byte { Unsupported, Village, BridgeTransit, WildwoodExterior, MansionInteriorInstance, AwaitingCoreRestore, NorthTransit, AschenzollStation, RotwellenHarbour, RoadTransit, Reisewald, CityTransit, ImmergruenTown, CliffApproach, UpperCliffApproach, BlackCityTechnical, HiddenFjordTechnical, AlchemistHut, BellCourt, AshRoad, OldMill }

        public readonly struct Pose
        {
            public readonly Space Location;
            public readonly long LocalXmm, LocalYmm, LocalZmm;
            public readonly long WorldXmm, WorldYmm, WorldZmm;
            public readonly bool HasWorldPose;
            internal Pose(Space space,long x,long y,long z,long wx,long wy,long wz,bool world)
            { Location=space; LocalXmm=x;LocalYmm=y;LocalZmm=z;WorldXmm=wx;WorldYmm=wy;WorldZmm=wz;HasWorldPose=world; }
        }

        public static Pose Capture(ArenaSimulation game)
        {
            if(game==null)throw new ArgumentNullException(nameof(game));
            if (game.Progression.PilgrimWalk.HasValue)
            {
                var walk = game.Progression.PilgrimWalk.Value;
                if (!game.PilgrimAnchor(walk)) return new Pose(Space.AwaitingCoreRestore, 0, 0, 0, 0, 0, 0, false);
                long wx = walk.WorldXmm, wy = walk.WorldYmm, wz = walk.WorldZmm;
                return walk.FromCourt ?
                    new Pose(Space.BellCourt, CourtOriginZmm - wz, wy - CourtOffsetYmm, wx - CourtOriginXmm, wx, wy, wz, true) :
                    new Pose(Space.Village, wx, wy, wz, wx, wy, wz, true);
            }
            if(game.Progression.PilotHiddenFjordVisit.HasValue)
            {
                var v=game.Progression.PilotHiddenFjordVisit.Value;
                return new Pose(Space.HiddenFjordTechnical,v.SourceXmm,0,v.SourceZmm,v.WorldXmm,v.WorldYmm,v.WorldZmm,true);
            }
            if(game.Progression.PilotCliffVisit.HasValue)
            {
                var v=game.Progression.PilotCliffVisit.Value;
                if(game.Progression.PilotBlackCityTechnicalVisit.HasValue&&game.ActiveResourceLand!=null){var city=game.Progression.PilotBlackCityTechnicalVisit.Value;return new Pose(Space.BlackCityTechnical,v.LocalXmm,0,v.LocalZmm,city.Xmm,225000,city.Zmm,true);}
                if(game.Progression.PilotUpperCliffVisit.HasValue&&game.ActiveResourceLand!=null){var u=game.Progression.PilotUpperCliffVisit.Value.WorldPose;return new Pose(Space.UpperCliffApproach,v.LocalXmm,0,v.LocalZmm,u.X,u.Y,u.Z,true);}
                if(game.ActiveResourceLand==null)return new Pose(Space.AwaitingCoreRestore,0,0,0,0,0,0,false);
                var p=v.WorldPose;
                return new Pose(Space.CliffApproach,v.LocalXmm,0,v.LocalZmm,p.X,p.Y,p.Z,true);
            }
            if(game.Progression.PilotAlchemistHutVisit.HasValue)
            {
                var h=game.Progression.PilotAlchemistHutVisit.Value;
                return new Pose(Space.AlchemistHut,game.PlayerXmm,0,game.PlayerZmm,h.WorldXmm,h.WorldYmm,h.WorldZmm,true);
            }
            if(game.Progression.PilotCityTransit.HasValue)
            {
                var city=game.Progression.PilotCityTransit.Value;
                return new Pose(Space.CityTransit,city.SourceXmm,0,city.SourceZmm,city.WorldXmm,0,city.WorldZmm,true);
            }
            if(game.Progression.PilotRoadTransit.HasValue)
            {
                var road=game.Progression.PilotRoadTransit.Value;
                return new Pose(Space.RoadTransit,road.SourceXmm,0,road.SourceZmm,road.WorldXmm,0,road.WorldZmm,true);
            }
            if(game.Progression.PilotNorthTransit.HasValue)
            {
                var north=game.Progression.PilotNorthTransit.Value;
                if(game.ActiveResourceLand==null)return new Pose(Space.AwaitingCoreRestore,0,0,0,0,0,0,false);
                return new Pose(Space.NorthTransit,north.LocalXmm,0,north.LocalZmm,north.WorldXmm,0,north.WorldZmm,true);
            }
            if(game.Progression.PilotNorthVisit?.Returning==true)
            {
                var reverse=game.Progression.PilotNorthVisit.Value;
                return new Pose(Space.NorthTransit,reverse.StationXmm,0,reverse.StationZmm,reverse.WorldXmm,0,reverse.WorldZmm,true);
            }
            if(game.Progression.OpenWorldPilotTransit.HasValue)
            {
                var transit=game.Progression.OpenWorldPilotTransit.Value;
                if(!OpenWorldPilotBridge.AnchorMatches(game,transit))return new Pose(Space.AwaitingCoreRestore,0,0,0,0,0,0,false);
                return new Pose(Space.BridgeTransit,transit.Xmm,0,transit.Zmm,transit.Xmm,0,transit.Zmm,true);
            }
            var land=game.ActiveResourceLand;
            if(land!=null)
            {
                if(land.UnderMansionRoof)
                    return new Pose(Space.MansionInteriorInstance,land.Xmm,land.Ymm,land.Zmm,0,0,0,false);
                return new Pose(Space.WildwoodExterior,land.Xmm,land.Ymm,land.Zmm,
                    checked(land.Xmm+WildwoodOffsetXmm),checked(land.Ymm+WildwoodOffsetYmm),checked(land.Zmm+WildwoodOffsetZmm),true);
            }
            // Never project a parked village while a saved expedition still needs Core binding.
            if(game.Progression.ResourceLandRoute.HasValue)
                return new Pose(Space.AwaitingCoreRestore,0,0,0,0,0,0,false);
            if(game.Progression.PilotNorthVisit.HasValue&&game.Progression.EntryAct==10&&!game.InJourney)
            {
                var spoke=game.Progression.PilotNorthVisit.Value.Spoke;
                if(spoke==OpenWorldPilotSpoke.North&&BorderlandMaps.InStation(game.PlayerXmm,game.PlayerZmm))
                    return new Pose(Space.AschenzollStation,game.PlayerXmm,0,game.PlayerZmm,456000+game.PlayerXmm,14804,530000+game.PlayerZmm,true);
                if(spoke==OpenWorldPilotSpoke.South&&game.InFjord&&game.FjordPlace!=FjordPlace.Hall)
                {
                    long y=BorderlandMaps.FjordHeightMm(game.FjordMap,game.PlayerXmm,game.PlayerZmm);
                    return new Pose(Space.RotwellenHarbour,game.PlayerXmm,y,game.PlayerZmm,OpenWorldPilotSpokeGeometry.WorldX(spoke,game.PlayerXmm,game.PlayerZmm),27769+y,OpenWorldPilotSpokeGeometry.WorldZ(spoke,game.PlayerXmm,game.PlayerZmm),true);
                }
            }
            if(game.Progression.PilotNorthVisit?.Spoke==OpenWorldPilotSpoke.North&&game.InImmergruen&&!game.InImmergruenCastle&&game.Progression.Journey.CityMapHash==ImmergruenLayout.PublishedMapHash)
            {
                long y=game.JourneyGeometry.HeightMm(game.PlayerXmm,game.PlayerZmm);
                return new Pose(Space.ImmergruenTown,game.PlayerXmm,y,game.PlayerZmm,519650-game.PlayerXmm,92686+y,1330000-game.PlayerZmm,true);
            }
            if(game.Progression.PilotNorthVisit?.Spoke==OpenWorldPilotSpoke.North&&game.InJourney&&!game.InJourneyCave&&!game.InImmergruen&&game.Progression.Journey.MapHash==OpenWorldPilotRoadTransit.AuthoredRoadHash)
            {
                long y=game.JourneyGeometry.HeightMm(game.PlayerXmm,game.PlayerZmm);
                return new Pose(Space.Reisewald,game.PlayerXmm,y,game.PlayerZmm,482400+game.PlayerXmm,14804+y,850000+game.PlayerZmm,true);
            }
            if (game.ChapterId == 1 && !game.InNordwechselRift && !game.InDungeon &&
                !game.InJourney && !game.InWoodlandRegion && !game.InRavenRefuge && !game.InKilnYard)
            {
                if (game.InCourt) return CourtPose(game);
                if (game.IsVillage && game.Progression.EntryAct == 2 && game.InsidePlace == VillagePlace.None)
                    return StreetPose(game, Space.Village, 0);
                if (game.Progression.EntryAct == 3) return StreetPose(game, Space.AshRoad, StreetSpacingMm);
                if (game.Progression.EntryAct == 4) return StreetPose(game, Space.OldMill, StreetSpacingMm * 2);
            }
            if (game.IsVillage && game.InsidePlace == VillagePlace.None)
                return new Pose(Space.Village, game.PlayerXmm, 0, game.PlayerZmm, game.PlayerXmm, 0, game.PlayerZmm, true);
            return new Pose(Space.Unsupported,0,0,0,0,0,0,false);
        }

        // A single, fixed quarter turn relates the bell court to the village.
        public const long CourtOriginXmm = OpenWorldPilotPilgrimWalk.CourtOriginXmm;
        public const long CourtOriginZmm = OpenWorldPilotPilgrimWalk.CourtOriginZmm;
        public const long StreetSpacingMm = ArenaSimulation.NorthGateRoadOffsetMm;
        public const long FirstVillageZmm = -23000, ReturnVillageZmm = -22000;
        public const long CourtReturnXmm = ArenaSimulation.CourtRevisitXmm, CourtReturnZmm = ArenaSimulation.CourtRevisitZmm;
        public const long RoadGroundMm = 150;
        public static long CourtOffsetYmm => 178 - CourtLayout.HeightMm(CourtReturnXmm, CourtReturnZmm);
        public const long CourtGateMm = ArenaSimulation.ReturnPassageZmm + ArenaSimulation.VillageCourtGateRadiusMm;

        // The three outdoor areas share a rigid street. The Core carries
        // both ends of a stride between local frames, including off-axis walks.
        private static Pose StreetPose(ArenaSimulation game, Space space, long origin)
        {
            long x = game.PlayerXmm, z = game.PlayerZmm;
            return new Pose(space, x, 0, z, x, space == Space.Village ? 0 : RoadGroundMm, origin + z, true);
        }

        private static Pose CourtPose(ArenaSimulation game)
        {
            long x = game.PlayerXmm, z = game.PlayerZmm, y = CourtLayout.HeightMm(x, z);
            return new Pose(Space.BellCourt, x, y, z, CourtOriginXmm + z, CourtOffsetYmm + y, CourtOriginZmm - x, true);
        }

        public static (long Xmm,long Ymm,long Zmm) WildwoodLocalFromWorld(long x,long y,long z) =>
            (checked(x-WildwoodOffsetXmm),checked(y-WildwoodOffsetYmm),checked(z-WildwoodOffsetZmm));
    }
}
