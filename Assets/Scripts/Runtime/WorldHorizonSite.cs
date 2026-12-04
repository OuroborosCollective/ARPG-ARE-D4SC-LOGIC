using AreArpg.Core;

namespace AreArpg.UnityClient
{
    /// <summary>Project the current playable location into sky visibility and world-relative scenery.</summary>
    public static class WorldHorizonSite
    {
        public static bool IsOutdoors(ArenaSimulation game)
        {
            if (game == null) return false;
            if (game.ActiveResourceLand != null) return !game.ActiveResourceLand.UnderMansionRoof;
            // Wildwood has true terrain and Ember Rift has its own landscape; neither takes an Entry horizon plate.
            return For(game) != null || (game.Progression.EntryAct == 0 && game.ChapterId == 2);
        }

        public static string For(ArenaSimulation game)
        {
            if (game == null || game.ActiveResourceLand != null || game.InsidePlace != VillagePlace.None || game.InDungeon || game.InJourneyCave) return null;
            if (game.InKilnYard) return "kiln";
            if (game.InCourt) return game.PlayerZmm >= CourtLayout.BellCourtZmm ? "bellcourt" : "forecourt";
            switch (game.CurrentAreaId)
            {
                case 2: return "village";
                case 3: return "ash_road";
                case 4: return "mill";
                case 8: return "west_forest";
                case 10:
                    switch (game.FjordPlace)
                    {
                        case FjordPlace.HarbourRoad: return "fjord_harbour";
                        case FjordPlace.Village: return "fjord_village";
                        case FjordPlace.CastleRoad: return "fjord_road";
                        case FjordPlace.Bailey: return "fjord_bailey";
                        case FjordPlace.Hall: return null;
                        default: return "freight";
                    }
                case 11: return "forest_road";
                default: return null;
            }
        }
    }
}
