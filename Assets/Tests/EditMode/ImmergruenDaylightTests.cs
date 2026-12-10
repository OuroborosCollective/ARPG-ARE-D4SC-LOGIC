using System.Reflection;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;

namespace AreArpg.EditMode.Tests
{
    /// <summary>
    /// Immergrün is the only place in the world with a day and a change of day and night (owner 2026-12-10); everywhere
    /// else lies the Dauernacht under a moon that never sets. The sun stands highest at noon (phase 0), sets exactly when
    /// the bells ring for the Torschluss (night start, a third of the day) and rises when the night ends. Wolfram, 2026-12-10:
    /// elevation 60 (cos 2πt + ½) / 1.5 degrees, so noon 60°, midnight -20°, and the last 12° of dusk last about 74 s real time.
    /// </summary>
    public sealed class ImmergruenDaylightTests
    {
        private const BindingFlags Statics = BindingFlags.Static | BindingFlags.NonPublic;
        private static float Elevation(ulong phase) => (float)typeof(ArenaRuntime).GetMethod("ImmergruenSunElevationDegrees", Statics).Invoke(null, new object[] { phase });
        private static float Daylight(ulong phase) => (float)typeof(ArenaRuntime).GetMethod("ImmergruenDaylight", Statics).Invoke(null, new object[] { phase });

        [Test]
        public void TheSunRidesHighAtNoonAndSetsWithTheBells()
        {
            ulong day = WorldSkyClock.TicksPerDay;
            Assert.AreEqual(60f, Elevation(0), .01f, "noon");
            Assert.AreEqual(0f, Elevation(VillageEconomyRules.NightStart), .01f, "the sun touches the horizon when the night starts");
            Assert.AreEqual(0f, Elevation(VillageEconomyRules.NightEnd), .01f, "and rises when the night ends");
            Assert.AreEqual(-20f, Elevation(day / 2), .01f, "midnight");
            Assert.AreEqual(1f, Daylight(0), 1e-4f, "full day at noon");
            Assert.AreEqual(1f, Daylight(day / 4), 1e-4f, "still full day in the afternoon");
            Assert.AreEqual(0f, Daylight(VillageEconomyRules.NightStart), 1e-4f, "dark at the Torschluss");
            Assert.AreEqual(0f, Daylight(day / 2), 1e-4f, "dark at midnight");
            float before = 1f;
            for (ulong t = day / 4; t <= VillageEconomyRules.NightStart; t += 20)
            {
                float d = Daylight(t);
                Assert.LessOrEqual(d, before + 1e-5f, "dusk only darkens");
                before = d;
            }
            Assert.Greater(Daylight(VillageEconomyRules.NightStart - 300), 0f, "dusk takes its time (about a minute)");
            Assert.Less(Daylight(VillageEconomyRules.NightStart - 300), 1f);
        }

        /// <summary>The world sky draws Immergrün's day: the whole sky in the city; seen from outside, the sun in a tear torn into
        /// the starry Dauernacht sky (owner 2026-12-10), and the horizon city and its sunbeam have shaders of their own.</summary>
        [Test]
        public void TheWorldSkyCanDrawTheDayAndTheTearAroundTheSun()
        {
            var sky = UnityEngine.Resources.Load<UnityEngine.Shader>("AshenWorldSky");
            Assert.IsNotNull(sky);
            foreach (var p in new[] { "_Daylight", "_SunDirection", "_SunTear", "_SunTearDirection", "_SunBeam", "_CityDirection" })
                Assert.GreaterOrEqual(sky.FindPropertyIndex(p), 0, p);
            Assert.Less(sky.FindPropertyIndex("_DayPatch"), 0, "The soft patch was rejected by the owner");
            Assert.IsNotNull(UnityEngine.Resources.Load<UnityEngine.Shader>("ImmergruenSunShaft"), "Sunbeam: additive, no fog");
        }

        /// <summary>Owner 2026-12-10: the sun stands as high as the moon, on the opposite side of the sky, never beside it.</summary>
        [Test]
        public void TheSunStandsOppositeTheMoonAtTheMoonsHeight()
        {
            var method = typeof(ArenaRuntime).GetMethod("ImmergruenSunFromMoon", Statics);
            foreach (var moon in new[] { new UnityEngine.Vector3(.3f, .5f, .81f), new UnityEngine.Vector3(-.9f, .17f, .4f), new UnityEngine.Vector3(0f, .9f, -.44f) })
            {
                var m = moon.normalized;
                var sun = (UnityEngine.Vector3)method.Invoke(null, new object[] { m });
                Assert.AreEqual(m.y, sun.y, 1e-5f, "as high as the moon");
                var mh = new UnityEngine.Vector2(m.x, m.z).normalized; var sh = new UnityEngine.Vector2(sun.x, sun.z).normalized;
                Assert.AreEqual(-1f, UnityEngine.Vector2.Dot(mh, sh), 1e-4f, "on the opposite side of the sky");
                Assert.AreEqual(1f, sun.magnitude, 1e-4f);
            }
        }
    }
}
