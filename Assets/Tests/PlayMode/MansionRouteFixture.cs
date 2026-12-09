namespace AreArpg.TestFixtures
{
    /// <summary>
    /// The fixed walk to and through the new Wildwood mansion (#280), shared by the PlayMode route tests and the Core test that
    /// replays it on the real rules (ResourceLandVestibuleTests.AuthoredPlayModeRoute). Every leg is (xbp, zbp, ticks) of full-speed
    /// moves; each tick is the rules' first step (no sliding), so the reversed legs retrace the way exactly. Planned with
    /// Tools/Art/mansion/mansion_walk_planner.py on the baked layout.
    /// </summary>
    internal static class MansionRouteFixture
    {
        /// <summary>A reversible sequence over the pinned 620-mm lattice from the Wildwood entry to the old approach, then two
        /// steps onto it (447723/549880, open forecourt since #280).</summary>
        internal const string WalkToOldApproach = "N161 E31 N16 E103 N38 E2 N2 E1 N63 E2 N2 E3 N1 E1 N9 E1 N1 E2 N2 E3 N5 E1 N1 E1 N7 E8 N2 E2 N68 E528 S1 E1 S7 E1 S3 E1 S1 E1 S4 E1 S1 E2 N2 E2 N5 E11 N5 E7 N5 E5 N1 E1 N2 E3 N2 E3 N1 E2 N7 E6 N1 W1 N1 W1 N1 W14 N1 W1 N1 W4 N7";
        internal const long WalkEndXmm = 448023, WalkEndZmm = 549740, OldApproachXmm = 447723, OldApproachZmm = 549880;
        internal static readonly int[][] OntoOldApproach = { new[] { -8553, -10000, 1 }, new[] { 1701, 10000, 1 } };

        /// <summary>Over the forecourt onto the porch before the south door.</summary>
        internal static readonly int[][] Forecourt = { new[] { 9931, 1169, 53 }, new[] { 2225, 9749, 11 } };
        internal const long PorchXmm = 481825, PorchZmm = 560340;
        /// <summary>Two steps west on the porch to the lantern keeper (within reach of him and of the approach).</summary>
        internal static readonly int[][] Keeper = { new[] { -9838, -1791, 2 } };
        internal const long KeeperXmm = 480605, KeeperZmm = 560118;
        /// <summary>Back to the door and through it into the hall, to the candle's place.</summary>
        internal static readonly int[][] Hall = { new[] { 9940, 1093, 2 }, new[] { 2032, 9791, 9 } };
        internal const long HallXmm = 482962, HallZmm = 565715;
        /// <summary>From the hall along the corridor to the side chamber's door, outside the Hüter's sight.</summary>
        internal static readonly int[][] SideDoor = { new[] { 4900, 8717, 16 }, new[] { 5002, 8659, 1 }, new[] { 9932, -1167, 12 }, new[] { 9726, -2325, 12 }, new[] { -379, -9993, 4 } };
        internal const long SideDoorXmm = 502644, SideDoorZmm = 569823;
        /// <summary>From the hall into the side chamber, next to the Hüter's post.</summary>
        internal static readonly int[][] SideChamber = { new[] { 4900, 8717, 16 }, new[] { 5002, 8659, 1 }, new[] { 9932, -1167, 12 }, new[] { 9726, -2325, 12 }, new[] { -620, -9981, 4 }, new[] { 3506, -9365, 8 } };
        internal const long SideChamberXmm = 504320, SideChamberZmm = 565187;
        /// <summary>From the hall into the north salon, between the traveler and the bowl's table. Re-planned with the rules' step
        /// check between a step's ends (no step through a one-cell wall).</summary>
        internal static readonly int[][] Salon = { new[] { 280, 9996, 19 }, new[] { 2104, 9776, 8 }, new[] { 2235, 9747, 1 }, new[] { -7943, 6075, 8 }, new[] { 936, 9956, 2 } };
        internal const long SalonXmm = 480643, SalonZmm = 587170;
        /// <summary>From the salon through the corridor, the kitchen, its west door and the annex to the reading table.</summary>
        internal static readonly int[][] Book = { new[] { 9691, -2467, 7 }, new[] { -1531, -9882, 8 }, new[] { -2153, -9766, 1 }, new[] { -9746, 2239, 29 },
            new[] { 271, 9996, 2 }, new[] { 319, 9995, 1 }, new[] { -7868, 6172, 4 }, new[] { 1652, 9863, 8 }, new[] { -7523, 6588, 8 },
            new[] { -7513, 6599, 1 }, new[] { -9716, 2364, 14 } };
        internal const long BookXmm = 452740, BookZmm = 598597;
        /// <summary>From the reading table to the ancestor gallery and map room.</summary>
        internal static readonly int[][] Gallery = { new[] { -3340, -9426, 5 }, new[] { -3332, -9428, 1 }, new[] { -9860, 1667, 15 } };
        internal const long GalleryXmm = 442334, GalleryZmm = 596638;
        /// <summary>Through the west chapel into the sacristy (the west wing's fixed ticks).</summary>
        internal static readonly int[][] Sacristy = { new[] { -9781, 2079, 20 }, new[] { -10000, 0, 16 } };
        internal const long SacristyXmm = 420294, SacristyZmm = 599198;

        /// <summary>The legs walked backwards: last leg first, every direction reversed.</summary>
        internal static int[][] Reversed(int[][] legs)
        {
            var back = new int[legs.Length][];
            for (int i = 0; i < legs.Length; i++) { var l = legs[legs.Length - 1 - i]; back[i] = new[] { -l[0], -l[1], l[2] }; }
            return back;
        }
    }
}
