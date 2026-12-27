using AreArpg.Core;

namespace AreArpg.TestFixtures
{
    // #874. Shared by the offline regressions and the opt-in PlayMode probe only.
    // V6 detail 662c670e97bc1bd5: X/Z bounds of both leaves rounded outwards in
    // world millimetres. Neither the frame nor the doorstep is a moving leaf.
    internal static class MansionDoorProjection874
    {
        internal const long MinX = 672993, MaxX = 675297, MinZ = 261598, MaxZ = 262215;

        internal static bool ShowClosed(bool inMansion, long x, long z, long visibleX, long visibleZ)
        {
            // The simulation may already be clear while the rendered hero is still
            // interpolating. A cold load has no previous pose to rely on.
            return !inMansion && Clear(x, z) && Clear(visibleX, visibleZ);
        }

        private static bool Clear(long x, long z)
        {
            const long r = ArenaSimulation.PlayerRadiusMm;
            long dx = x < MinX ? MinX - x : x > MaxX ? x - MaxX : 0;
            long dz = z < MinZ ? MinZ - z : z > MaxZ ? z - MaxZ : 0;
            return dx > r || dz > r || dx * dx + dz * dz > r * r;
        }
    }
}
