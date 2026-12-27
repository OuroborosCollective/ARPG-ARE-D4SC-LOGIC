using AreArpg.Core;

namespace AreArpg.UnityClient
{
    /// <summary>Project the current playable location into sky visibility and world-relative scenery.</summary>
    public static class WorldHorizonSite
    {
        public static bool IsOutdoors(ArenaSimulation game)
        {
            if (game == null || game.InRavenRefuge) return false;
            if(game.Progression.PilotHiddenFjordVisit.HasValue)return true;
            if ((game.Progression.OpenWorldPilotTransit.HasValue||game.Progression.PilotNorthTransit.HasValue||game.Progression.PilotNorthVisit?.Returning==true)) return true;
            // The Wildwood and its mansion forecourt lie under the open sky; the mansion rooms do not.
            if (game.ActiveResourceLand != null) return !game.ActiveResourceLand.UnderMansionRoof;
            // The Nordwechsel/Glutklamm rift and the legacy arena (its open camp and the Ember Rift) have their own
            // landscape; none of them takes an Entry horizon plate, all lie under the open sky.
            bool legacyArena = game.Progression.EntryAct == 0 && game.InsidePlace == VillagePlace.None && !game.InDungeon && !game.InJourneyCave;
            // Immergrün (owner 2026-12-10) lies under the open sky: the only place with a day; it brings its own city, no plate.
            return For(game) != null || game.InNordwechselRift || legacyArena || game.InImmergruen;
        }

        /// <summary>
        /// Generic rings start at radius 57 m; this edge crosses the walked north-arch path in Aschenwacht.
        /// Aschenwacht owns horizon plates; its north arch is at radius 59.23 m, where the act-I near ridge
        /// would rise into the 0.2–3 m corridor. Keep the ring hidden in both courts and the kiln yard,
        /// including while a plate is missing or streaming; ordinary outdoor fallbacks remain unchanged.
        /// </summary>
        public static bool CanShowGenericRidges(ArenaSimulation game)
        {
            if (game == null || game.Progression.PilotHiddenFjordVisit.HasValue || game.InCourt || game.InKilnYard || (game.Progression.OpenWorldPilotTransit.HasValue||game.Progression.PilotNorthTransit.HasValue||game.Progression.PilotNorthVisit?.Returning==true)) return false;
            return IsOutdoors(game);
        }

        public static string For(ArenaSimulation game)
        {
            if (game == null || game.Progression.PilotHiddenFjordVisit.HasValue || game.InRavenRefuge || game.ActiveResourceLand != null || (game.Progression.OpenWorldPilotTransit.HasValue||game.Progression.PilotNorthTransit.HasValue||game.Progression.PilotNorthVisit?.Returning==true) || game.InsidePlace != VillagePlace.None || game.InDungeon || game.InJourneyCave) return null;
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
                        case FjordPlace.Hall: return null; // the knights' hall is an interior
                        default: return "freight";
                    }
                case 11: return "forest_road";
                default: return null;
            }
        }
    }
}
