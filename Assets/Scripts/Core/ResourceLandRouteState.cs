using System.Globalization;

namespace AreArpg.Core
{
    /// <summary>A point on the fixed Wildwood layout and the village checkpoint from which it was reached.</summary>
    public readonly struct ResourceLandRouteState
    {
        public const string RouteId = "wildwood.haunted-mansion";
        public const string LayoutHash = "89bc34e0d93826747bf5df91f2cd248a7f97df3e7cedb21941e3d7666a06e43d";
        public readonly bool InMansion;
        public readonly int Xmm, Zmm, VillageXmm, VillageZmm;
        public readonly ulong VillageSeed, ParkedTick;

        internal ResourceLandRouteState(bool inMansion, int x, int z, ulong seed, ulong tick, int villageX, int villageZ)
        {
            InMansion = inMansion; Xmm = x; Zmm = z;
            VillageSeed = seed; ParkedTick = tick; VillageXmm = villageX; VillageZmm = villageZ;
        }

        public string Token()
        {
            var c = CultureInfo.InvariantCulture;
            return RouteId + "|" + LayoutHash + "|" + VillageSeed.ToString("X16", c) + "|" + ParkedTick.ToString(c) +
                "|" + VillageXmm.ToString(c) + "|" + VillageZmm.ToString(c) + "|" + (InMansion ? "mansion" : "wildwood") +
                "|" + Xmm.ToString(c) + "|" + Zmm.ToString(c);
        }

        internal static bool TryRead(string token, out ResourceLandRouteState result)
        {
            result = default;
            if (string.IsNullOrEmpty(token) || token.Length > 172) return false;
            var c = CultureInfo.InvariantCulture;
            string[] f = token.Split('|');
            if (f.Length != 9 || f[0] != RouteId || f[1] != LayoutHash ||
                !ulong.TryParse(f[2], NumberStyles.AllowHexSpecifier, c, out ulong seed) ||
                !ulong.TryParse(f[3], NumberStyles.None, c, out ulong tick) ||
                !int.TryParse(f[4], NumberStyles.AllowLeadingSign, c, out int villageX) ||
                !int.TryParse(f[5], NumberStyles.AllowLeadingSign, c, out int villageZ) ||
                !ResourceLandExpedition.ValidVillageAnchor(villageX, villageZ) ||
                (f[6] != "wildwood" && f[6] != "mansion") ||
                !int.TryParse(f[7], NumberStyles.None, c, out int x) || !int.TryParse(f[8], NumberStyles.None, c, out int z)) return false;
            bool mansion = f[6] == "mansion";
            // The token as written: a valid point, or an old Wildwood point inside the now solid house (see Resumed).
            if (!ResourceLandExpedition.TryRestorePosition(x, z, mansion, out _, out _)) return false;
            var parsed = new ResourceLandRouteState(mansion, x, z, seed, tick, villageX, villageZ);
            if (parsed.Token() != token) return false;
            result = parsed;
            return true;
        }

        /// <summary>Where this read route resumes: as saved, or at the Mansion approach for a Wildwood point that the solid
        /// house now covers (written before the house became solid). Every other field is kept.</summary>
        internal ResourceLandRouteState Resumed()
        {
            ResourceLandExpedition.TryRestorePosition(Xmm, Zmm, InMansion, out int x, out int z);
            return new ResourceLandRouteState(InMansion, x, z, VillageSeed, ParkedTick, VillageXmm, VillageZmm);
        }

        internal bool Matches(ForgeVillageCheckpoint village) =>
            village.Seed == VillageSeed && village.Tick == ParkedTick && village.X == VillageXmm && village.Z == VillageZmm;
    }

    public sealed partial class CharacterProgression
    {
        private const string ResourceLandSection = "resource-land.v1";
        public ResourceLandRouteState? ResourceLandRoute { get; internal set; }
        private const string MansionCandleSection = "mansion-candle.v1";
        public bool MansionCandleReceived => _sections.TryGetValue(MansionCandleSection, out var value) &&
            (value == "received" || value == "placed");
        public bool MansionCandlePlaced => _sections.TryGetValue(MansionCandleSection, out var value) && value == "placed";
        internal void MarkMansionCandleReceived() => SetSection(MansionCandleSection, "received");
        internal void MarkMansionCandlePlaced() => SetSection(MansionCandleSection, "placed");

        private const string MansionTravelerSection = "mansion-traveler.v1";
        public bool MansionTravelerHeard => _sections.TryGetValue(MansionTravelerSection, out var value) &&
            (value == "heard" || value == "taken");
        public bool MansionBowlTaken => _sections.TryGetValue(MansionTravelerSection, out var value) && value == "taken";
        internal void MarkMansionTravelerHeard() => SetSection(MansionTravelerSection, "heard");
        internal void MarkMansionBowlTaken() => SetSection(MansionTravelerSection, "taken");

        private void SyncResourceLandSection()
        {
            if (ResourceLandRoute.HasValue) SetSection(ResourceLandSection, ResourceLandRoute.Value.Token());
            else _sections.Remove(ResourceLandSection);
        }

        // Runs once the save passed every byte-identity check as written; the next save then writes the resumed point.
        private void ResumeResourceLandRoute()
        {
            if (!ResourceLandRoute.HasValue) return;
            ResourceLandRoute = ResourceLandRoute.Value.Resumed();
            SyncResourceLandSection();
        }

        private bool RestoreResourceLandSection()
        {
            if (_sections.TryGetValue(MansionCandleSection, out var candle) && candle != "received" && candle != "placed") return false;
            if (_sections.TryGetValue(MansionTravelerSection, out var traveler) &&
                (!MansionCandlePlaced || (traveler != "heard" && traveler != "taken"))) return false;
            if (!_sections.TryGetValue(ResourceLandSection, out var token)) return true;
            if (EntryAct != 2 || Journey.Active || !ResourceLandRouteState.TryRead(token, out var route)) return false;
            var forge = Social.Forge;
            if (forge != null && (!ForgeVillageCheckpoint.TryRead(forge.Checkpoint, out var village) ||
                (village != null && !route.Matches(village)))) return false;
            ResourceLandRoute = route;
            return true;
        }
    }

    public sealed partial class ArenaSimulation
    {
        public ResourceLandExpedition ActiveResourceLand { get; internal set; }
        internal ulong ResourceLandWorldSeed => _runSeed;

        internal bool RestoreResourceLandAnchor(ResourceLandRouteState route)
        {
            if (route.VillageSeed != _runSeed || !CanStand(route.VillageXmm, route.VillageZmm)) return false;
            var forge = Progression.Social.Forge;
            if (forge != null)
            {
                if (!ForgeVillageCheckpoint.TryRead(forge.Checkpoint, out var village)) return false;
                // BindForge already restored the people, direction, previous position, RNG and combat state.
                if (village != null)
                    return route.Matches(village) && CurrentTick == route.ParkedTick &&
                        PlayerXmm == route.VillageXmm && PlayerZmm == route.VillageZmm;
            }
            // Legacy progressions without a village checkpoint still resume at their actual departure point.
            CurrentTick = route.ParkedTick;
            PlayerXmm = PrevPlayerXmm = route.VillageXmm;
            PlayerZmm = PrevPlayerZmm = route.VillageZmm;
            return true;
        }
    }
}
