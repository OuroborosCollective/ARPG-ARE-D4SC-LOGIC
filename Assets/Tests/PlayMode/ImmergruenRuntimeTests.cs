using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        /// <summary>
        /// Immergrün natively (owner order of 9 December 2026): the long road from the route's end leads into the city; its
        /// private art tiles stream around the hero, the king sits on his throne, the camera has occluders, the checkpoint keeps
        /// the city, the Neuro-Wächter reports area and art. At nightfall the bells ring (Torschluss): the city watch comes when
        /// the hero stays, and leaving takes him out to the road, where the sign says the gate is shut until morning.
        /// The city map and art are private: without them the long road stays closed and the test is ignored.
        /// </summary>
        [UnityTest, Timeout(900000), Category("PrivateArt")]
        public IEnumerator ImmergruenCityStreamsItsArtKeepsTheSaveAndRingsTheBellsAtNight()
        {
            InstallJourneyStationFixture(); MoveStory(0, 18000); TravelStory(); yield return null;
            Assert.IsTrue(Game.InJourney);
            if (NativeJourneyMaps.City == null)
            {
                Assert.IsFalse(Game.LongRoadToImmergruen, "Without the city's map and art the road's end stays closed");
                Assert.Ignore("Requires Immergrün's private map and art (Resources/ARE/JourneyMaps/Immergruen, ARE/Visuals/Immergruen)");
            }
            Assert.IsTrue(Game.LongRoadToImmergruen);
            SetSkyTicks(0);
            Color keptBackground = Camera.main.backgroundColor;
            var route = Game.JourneyGeometry;
            PlaceHero(route.ForwardX, route.ForwardZ);
            TravelStory(); yield return null;
            Assert.IsTrue(Game.InImmergruen, "The long road leads into Immergrün");
            Assert.AreEqual(14, Game.CurrentAreaId);
            TickOnce();
            Assert.AreEqual(RenderSettings.fogColor, Camera.main.backgroundColor, "Beyond the shown tiles lies the haze, not a black sky");
            Assert.AreEqual("Immergrün", ArenaRuntime.DisplayChapterName(Game));
            // The only daylight in the world (owner 2026-12-10): at noon the sun is up, warm and bright, the sky is day blue.
            AssertImmergruenDaylight(1f);

            var city = GameObject.Find("Immergruen_City");
            Assert.IsNotNull(city, "The city's art root");
            var tiles = Enumerable.Range(0, city.transform.childCount).Select(i => city.transform.GetChild(i)).Where(t => t.name.StartsWith("Immergruen_Tile_")).ToList();
            Assert.Greater(tiles.Count, 0, "Tiles near the hero are shown");
            Assert.Less(tiles.Count, 64, "Far tiles are not instantiated");
            Assert.IsTrue(tiles.All(t => t.GetComponentsInChildren<MeshRenderer>().Length > 0), "Every shown tile carries its baked art");
            Assert.IsTrue(city.GetComponentsInChildren<Collider>().Length == 0, "The Core owns collision");
            var king = GameObject.Find("Immergruen_KingOnThrone");
            Assert.IsNotNull(king); Assert.Greater(king.GetComponentsInChildren<Renderer>().Length, 0, "The king sits on his throne");
            var occluders = (List<Bounds>)typeof(ArenaRuntime).GetField("_occluderBoxes", Flags).GetValue(_runtime);
            Assert.Greater(occluders.Count, 0, "The camera knows the city's tall walls near the hero");
            var neuro = (NeuroWaechter)typeof(ArenaRuntime).GetProperty("Neuro", Flags).GetValue(_runtime);
            StringAssert.Contains("Gebiet 14", neuro.Node(NeuroWaechter.Region).Nachricht);
            Assert.AreEqual(NeuroZustand.Ok, neuro.Node(NeuroWaechter.Kunst).Zustand, neuro.Snapshot());

            // The checkpoint keeps the city.
            TickOnce();
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), NativeJourneyMaps, out var stored), "The city saves");
            Assert.IsTrue(stored.Journey.InCity);

            // Walking to the market brings its tiles.
            var map = (ImmergruenLayout)Game.JourneyGeometry;
            var market = map.Map.FindPoi("market");
            PlaceHero(market.Xmm, market.Zmm); TickOnce();
            typeof(ArenaRuntime).GetMethod("StreamImmergruen", Flags).Invoke(_runtime, new object[] { true });
            yield return null;
            Assert.IsNotNull(GameObject.Find(MarketTileName(market.Xmm, market.Zmm)), "The market's tile streams in");
            AssertTileLodBands(market.Xmm, market.Zmm);

            // Nightfall: the bells, the watch, the way out.
            SetSkyTicks(VillageEconomyRules.NightStart); TickOnce();
            Assert.IsTrue(Game.ImmergruenCurfew); StringAssert.Contains("Torschluss", Game.JourneyObjective);
            AssertImmergruenDaylight(0f);
            var offered = (HungerAction[])typeof(ArenaRuntime).GetMethod("HungerActions", Flags).Invoke(_runtime, null);
            CollectionAssert.Contains(offered, HungerAction.LeaveImmergruen); CollectionAssert.Contains(offered, HungerAction.DefyImmergruenCurfew);
            yield return StoryAction(HungerAction.DefyImmergruenCurfew);
            TickOnce();
            var guards = Game.Monsters.Where(m => m.Id >= ArenaSimulation.CityGuardFirstId && !m.IsDead).ToList();
            Assert.AreEqual(ArenaSimulation.CityGuardCount, guards.Count, "The city watch comes");
            yield return null;
            foreach (var g in guards)
            {
                var visual = GameObject.Find("Enemy_" + g.Id);
                Assert.IsNotNull(visual); Assert.Greater(visual.GetComponentsInChildren<SkinnedMeshRenderer>().Length, 0, "Guards wear the watch's figure");
            }
            yield return StoryAction(HungerAction.LeaveImmergruen);
            StringAssert.Contains("Meisteralchemist", (string)typeof(ArenaRuntime).GetField("_message", Flags).GetValue(_runtime));
            TickOnce(); yield return null;
            foreach (var g in guards) Assert.IsNull(GameObject.Find("Enemy_" + g.Id), "The dismissed watch leaves no figure behind");
            for (int i = 0; i < 6 && Game.InImmergruen; i++) { TickOnce(); yield return null; }
            Assert.IsFalse(Game.InImmergruen, "He walks out with the poor");
            Assert.AreEqual(keptBackground, Camera.main.backgroundColor, "The road has its own sky again");
            Assert.IsTrue(Game.InJourney);
            SetSkyTicks(0); TickOnce();
            Assert.AreEqual(0f, RenderSettings.skybox.GetFloat("_Daylight"), 1e-4f, "Outside Immergrün the Dauernacht holds even at noon");
            // From the long road (owner 2026-12-10): the sun stands opposite the moon at the moon's height in a tear torn into the
            // starry sky; its beam falls on Immergrün far ahead where the road leads, beyond the horizon.
            yield return null;
            var sky = RenderSettings.skybox;
            Assert.Greater(sky.GetFloat("_SunTear"), .9f, "The tear around the sun");
            var moon = ((Vector3)sky.GetVector("_MoonDirection")).normalized;
            var tear = ((Vector3)sky.GetVector("_SunTearDirection")).normalized;
            Assert.AreEqual(moon.y, tear.y, 1e-3f, "The sun stands as high as the moon");
            Assert.Less(Vector2.Dot(new Vector2(moon.x, moon.z).normalized, new Vector2(tear.x, tear.z).normalized), -.999f, "on the opposite side of the sky");
            // Owner 2026-12-10: the city itself is not seen from afar, it lies behind the mountains; only its light is seen.
            Assert.IsNull(GameObject.Find("Immergruen_Horizon"), "No city on the horizon: only its light");
            var ahead = new Vector3(route.ForwardX - route.ReturnX, 0f, route.ForwardZ - route.ReturnZ).normalized;
            var hero = new Vector3(Game.PlayerXmm / 1000f, 0f, Game.PlayerZmm / 1000f);
            var shaft = GameObject.Find("Immergruen_SunShaft");
            Assert.IsNotNull(shaft, "The light that falls on Immergrün beyond the horizon");
            Assert.IsTrue(shaft.GetComponent<Renderer>().enabled);
            var toLight = shaft.transform.position - hero; toLight.y = 0f;
            Assert.Greater(toLight.magnitude, 250f, "Far away");
            Assert.Less(toLight.magnitude, Camera.main.farClipPlane, "Within the camera's sight");
            Assert.Greater(Vector3.Dot(toLight.normalized, ahead), .9f, "Ahead, where the road leads");
            Assert.Greater(Vector3.Dot(shaft.transform.up, tear), .999f, "The light runs towards the sun");
            // The beam runs through the sky from the tear and comes down ahead at the horizon, behind the mountains.
            Assert.Greater(sky.GetFloat("_SunBeam"), .9f, "The beam in the sky");
            var cityDir = ((Vector3)sky.GetVector("_CityDirection")).normalized;
            Assert.Greater(Vector3.Dot(new Vector3(cityDir.x, 0f, cityDir.z).normalized, ahead), .95f, "It comes down ahead");
            Assert.Less(Mathf.Abs(Mathf.Asin(cityDir.y) * Mathf.Rad2Deg), 3f, "at the horizon");
            SetSkyTicks(VillageEconomyRules.NightStart); TickOnce(); yield return null;
            Assert.AreEqual(0f, RenderSettings.skybox.GetFloat("_SunTear"), 1e-4f, "Immergrün's night has no sun either");
            Assert.AreEqual(0f, RenderSettings.skybox.GetFloat("_SunBeam"), 1e-4f, "and no beam in the sky");
            Assert.IsFalse(shaft.GetComponent<Renderer>().enabled, "No light at night");
            yield return null;
            var sign = GameObject.Find("Journey_Onward_Sign");
            Assert.IsNotNull(sign); StringAssert.Contains("geschlossen", sign.GetComponent<TextMesh>().text, "The road's sign says the gate is shut");
        }

        /// <summary>Immergrün's day (1) or night (0): the sky shader's daylight, the sun's warmth and height, the haze's brightness.</summary>
        private static void AssertImmergruenDaylight(float day)
        {
            Assert.IsNotNull(RenderSettings.skybox, "The city has the world sky");
            Assert.AreEqual(day, RenderSettings.skybox.GetFloat("_Daylight"), 1e-3f, "Sky daylight");
            var sun = RenderSettings.sun;
            Assert.IsNotNull(sun);
            if (day > .5f)
            {
                Assert.Greater(-sun.transform.forward.y, Mathf.Sin(50f * Mathf.Deg2Rad), "The noon sun stands high");
                Assert.Greater(sun.color.r, sun.color.b, "Sunlight is warm, not moon blue");
                Assert.Greater(sun.intensity, 1.15f);
                Assert.Greater(RenderSettings.fogColor.grayscale, .55f, "Bright day haze, not grey decay");
            }
            else
            {
                Assert.Less(sun.color.r, sun.color.b, "At night the city lies in moonlight");
                Assert.Less(RenderSettings.fogColor.grayscale, .2f);
            }
        }

        private void SetSkyTicks(ulong phase)
        {
            var forge = Game.Progression.Social.Forge;
            ulong day = forge.ProcessedTicks / WorldSkyClock.TicksPerDay + 1;
            typeof(NpcForgeState).GetProperty("ProcessedTicks").SetValue(forge, day * WorldSkyClock.TicksPerDay + phase);
        }

        /// <summary>
        /// Every shown tile renders the Mesh LOD of its distance band (Wolfram budget of 2026-12-10): LOD0 with shadows within
        /// 16 m of the hero, LOD1 beyond, without shadows (coarser levels tear a whole tile); clamped to the levels a mesh has. Tiles within a metre
        /// of a band edge are skipped (the band is taken from the distance at the last stream).
        /// </summary>
        private void AssertTileLodBands(long xmm, long zmm)
        {
            const BindingFlags statics = BindingFlags.Static | BindingFlags.NonPublic;
            var offset = (Vector3)typeof(ArenaRuntime).GetField("ImmergruenArtOffset", statics).GetValue(null);
            var distanceOf = typeof(ArenaRuntime).GetMethod("ImmergruenTileDistance", statics);
            float hx = xmm / 1000f - offset.x, hz = zmm / 1000f - offset.z;
            int checkedParts = 0, near = 0, far = 0;
            foreach (Transform tile in GameObject.Find("Immergruen_City").transform)
            {
                if (!tile.name.StartsWith("Immergruen_Tile_") || !tile.gameObject.activeSelf) continue;
                var parts = tile.name.Substring("Immergruen_Tile_".Length).Split('_');
                float d = (float)distanceOf.Invoke(null, new object[] { hx, hz, int.Parse(parts[0]), int.Parse(parts[1]) });
                if (Mathf.Abs(d - 16f) < 1f) continue;
                int band = d <= 16f ? 0 : 1;
                if (band == 0) near++; else far++;
                foreach (var r in tile.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.gameObject.name == "Ground") continue;
                    var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                    Assert.AreEqual(Mathf.Min(band, Mathf.Max(0, mesh.lodCount - 1)), r.forceMeshLod, tile.name + " " + r.name + " at " + d.ToString("0") + " m");
                    Assert.AreEqual(band == 0 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode, tile.name + " shadows");
                    checkedParts++;
                }
            }
            Assert.Greater(near, 0, "The hero's own tile is in the near band");
            Assert.Greater(far, 0, "Far tiles are shown in the coarse band");
            Assert.Greater(checkedParts, 0);
        }

        /// <summary>The tile that holds a Core point, from the runtime's own tile grid (internal, read by reflection).</summary>
        private static string MarketTileName(long xmm, long zmm)
        {
            const BindingFlags statics = BindingFlags.Static | BindingFlags.NonPublic;
            T Read<T>(string name) => (T)typeof(ArenaRuntime).GetField(name, statics).GetValue(null);
            var scene = new Vector3(xmm / 1000f, 0f, zmm / 1000f) - Read<Vector3>("ImmergruenArtOffset");
            float size = Read<float>("ImmergruenTileSize");
            int tx = Mathf.FloorToInt((scene.x - Read<float>("ImmergruenTileOriginX")) / size);
            int tz = Mathf.FloorToInt((scene.z - Read<float>("ImmergruenTileOriginZ")) / size);
            return "Immergruen_Tile_" + tx + "_" + tz;
        }
    }
}
