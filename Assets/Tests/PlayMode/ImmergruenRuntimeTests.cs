using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AreArpg.Core;
using AreArpg.UnityClient;
using AshenCrypt.WorldForge.Core;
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
            if (Resources.Load<TextAsset>("ARE/JourneyMaps/Immergruen") != null &&
                Resources.Load<TextAsset>("ARE/Visuals/Immergruen/manifest") != null)
                Assert.IsNotNull(NativeJourneyMaps.City, "Installed city map and art must match the published pin");
            if (NativeJourneyMaps.City == null)
            {
                Assert.IsFalse(Game.LongRoadToImmergruen, "Without the city's map and art the road's end stays closed");
                Assert.Ignore("Requires Immergrün's private map and art (Resources/ARE/JourneyMaps/Immergruen, ARE/Visuals/Immergruen)");
            }
            Assert.IsTrue(Game.LongRoadToImmergruen);
            SetSkyTicks(0);
            Color keptBackground = Camera.main.backgroundColor;
            TickOnce(); yield return null;
            var previousShaft = GameObject.Find("Immergruen_SunShaft");
            Assert.IsNotNull(previousShaft, "Long road creates the horizon shaft");
            var previousMesh = previousShaft.GetComponent<MeshFilter>().sharedMesh;
            var previousMaterial = previousShaft.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.IsNotNull(previousMesh); Assert.IsNotNull(previousMaterial);
            var route = Game.JourneyGeometry;
            PlaceHero(route.ForwardX, route.ForwardZ);
            TravelStory(); yield return null;
            Assert.IsTrue(Game.InImmergruen, "The long road leads into Immergrün");
            Assert.AreEqual(14, Game.CurrentAreaId);
            TickOnce(); yield return null;
            Assert.IsTrue(previousMesh == null, "Leaving the road releases its generated horizon mesh");
            Assert.IsTrue(previousMaterial == null, "Leaving the road releases its generated horizon material");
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
            void AssertTownMesh(string material)
            {
                Assert.IsTrue(city.GetComponentsInChildren<MeshRenderer>().Any(r =>
                    r.enabled && r.sharedMaterial != null && r.sharedMaterial.name == material &&
                    r.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null &&
                    filter.sharedMesh.vertexCount > 0), "Missing streamed town mesh for " + material);
            }
            AssertTownMesh("M_gate_c_wall");
            AssertTownTriangleBudget(city, "city gate");
            AssertTownMesh("M_wall_m_stone");
            string townReview = System.Environment.GetEnvironmentVariable("ASHEN_REVIEW_OUTPUT");
            if (!string.IsNullOrEmpty(townReview)) yield return StoreGameView(townReview, "immergruen-stadttor");
            var king = GameObject.Find("Immergruen_KingOnThrone");
            var cityHasThrone = ((ImmergruenLayout)Game.JourneyGeometry).Map.FindPoi("throne") != null;
            if (NativeJourneyMaps.Castle == null && cityHasThrone)
            {
                Assert.IsNotNull(king);
                Assert.Greater(king.GetComponentsInChildren<Renderer>().Length, 0, "The king sits on his throne");
            }
            else Assert.IsNull(king, "Without a city throne, or with a separate castle, the king is not in the streets");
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
            AssertTownTriangleBudget(city, "market");

            foreach (string material in new[] { "M_shed_a", "M_shed_b", "M_shed_c" }) AssertTownMesh(material);
            if (!string.IsNullOrEmpty(townReview)) yield return StoreGameView(townReview, "immergruen-markt");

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

        [UnityTest, Timeout(900000), Category("PrivateArt")]
        public IEnumerator ImmergruenResidencePermitUses33000GoldAndLocalizedPrice()
        {
            InstallJourneyStationFixture(); MoveStory(0, 18000); TravelStory(); yield return null;
            bool hasMap = Resources.Load<TextAsset>("ARE/JourneyMaps/Immergruen") != null;
            bool hasArt = Resources.Load<TextAsset>("ARE/Visuals/Immergruen/manifest") != null;
            if (!hasMap && !hasArt) Assert.Ignore("Requires Immergrün's private map and art");
            Assert.IsTrue(hasMap && hasArt, "Partial private city installation is invalid");
            Assert.IsNotNull(NativeJourneyMaps.City, "The actual city map is installed and matches the pin");
            SetSkyTicks(0);
            var route = Game.JourneyGeometry;
            PlaceHero(route.ForwardX, route.ForwardZ); TravelStory(); yield return null;
            Assert.IsTrue(Game.InImmergruen);
            SetSkyTicks(VillageEconomyRules.NightStart); TickOnce();
            Assert.IsTrue(Game.ImmergruenCurfew);
            var price = ArenaSimulation.ResidenceLicenceCopper;
            Assert.AreEqual(33000L, ArenaSimulation.ResidenceLicenceGold);
            Assert.AreEqual(new System.Numerics.BigInteger(330000000), price);
            var coins = typeof(SocialLedger).GetProperty("Coins");
            coins.SetValue(Game.Progression.Social, price - 1);
            Assert.IsFalse(Game.CurfewActions().Contains(HungerAction.BuyImmergruenLicence));
            var refused = Game.ActOnHunger(HungerAction.BuyImmergruenLicence);
            Assert.IsFalse(refused.Accepted);
            Assert.AreEqual(price - 1, Game.Progression.Social.Coins);
            var label = typeof(ArenaRuntime).GetMethod("HungerActionLabel", Flags);
            var presented = typeof(ArenaRuntime).GetMethod("PresentedStoryResult", Flags);
            string unchanged = Game.Progression.SaveString();
            try
            {
                UiText.SetEnglish(false, false);
                StringAssert.Contains("33.000 Gold", (string)label.Invoke(_runtime, new object[] { HungerAction.BuyImmergruenLicence }));
                StringAssert.Contains("33.000 Gold", (string)presented.Invoke(_runtime, new object[] { HungerAction.BuyImmergruenLicence, refused }));
                UiText.SetEnglish(true, false);
                StringAssert.Contains("33,000 gold", (string)label.Invoke(_runtime, new object[] { HungerAction.BuyImmergruenLicence }));
                StringAssert.Contains("33,000 gold", (string)presented.Invoke(_runtime, new object[] { HungerAction.BuyImmergruenLicence, refused }));
                Assert.AreEqual(unchanged, Game.Progression.SaveString());
            }
            finally { UiText.SetEnglish(false, false); }
            coins.SetValue(Game.Progression.Social, price);
            Assert.IsTrue(Game.CurfewActions().Contains(HungerAction.BuyImmergruenLicence));
            Assert.IsTrue(Game.ActOnHunger(HungerAction.BuyImmergruenLicence).Accepted);
            Assert.AreEqual(System.Numerics.BigInteger.Zero, Game.Progression.Social.Coins);
            Assert.IsTrue(Game.CityGateOpen && !Game.ImmergruenCurfew);
            Assert.IsTrue(Game.Progression.Journey.CityLicence);
            Assert.IsFalse(Game.ActOnHunger(HungerAction.BuyImmergruenLicence).Accepted);
            Assert.AreEqual(System.Numerics.BigInteger.Zero, Game.Progression.Social.Coins);
            string saved = Game.Progression.SaveString();
            Assert.IsTrue(CharacterProgression.TryLoad(saved, NativeJourneyMaps, out var restored));
            Assert.IsTrue(restored.Journey.CityLicence);
            Assert.AreEqual(saved, restored.SaveString());
        }

        /// <summary>Immergrün's day (1) or night (0): the sky shader's daylight, the sun's warmth and height, the haze's brightness.</summary>
/// <summary>A hall of 16 m that stands in for the castle while its bake is not published: arrival south, throne north.</summary>
        private static ForgedWorldMap FixtureCastleHall()
        {
            const int nodes = 33, cells = 32;
            var heights = new int[nodes * nodes];
            var walk = new bool[cells * cells];
            for (int z = 0; z < cells; z++) for (int x = 0; x < cells; x++) walk[z * cells + x] = x >= 1 && z >= 1 && x < cells - 1 && z < cells - 1;
            return new ForgedWorldMap(-8000, -8000, 500, nodes, nodes, heights, walk, null, new[]
            {
                new ForgedPoiRecord("arrival", ForgedPoiKind.Waypoint, 0, -5000, 3000, "exit"),
                new ForgedPoiRecord("throne", ForgedPoiKind.Landmark, 0, 5000, 2000, "throne")
            });
        }

        /// <summary>
        /// "Burg innen" (owner 2026-12-10): the castle gate in the city leads into a scene of its own. Inside, the city's tiles
        /// are gone and the castle's own scenery stands; the checkpoint keeps the castle; its arrival leads back to the gate.
        /// </summary>
        [UnityTest, Timeout(900000), Category("PrivateArt")]
        public IEnumerator ImmergruenCastleGateLeadsIntoItsOwnSceneAndBack()
        {
            InstallJourneyStationFixture();
            if (NativeJourneyMaps.City == null) Assert.Ignore("Requires Immergrün's private map and art (Resources/ARE/JourneyMaps/Immergruen, ARE/Visuals/Immergruen)");
            // The castle joins the catalog only as a published bake whose art manifest names the same map.
            var fixture = FixtureCastleHall();
            string named = "map " + fixture.ContentHash.ToString("X16") + "\n";
            Assert.IsTrue(ArenaRuntime.ImmergruenCastleManifestMatches(named, fixture.ContentHash));
            Assert.IsFalse(ArenaRuntime.ImmergruenCastleManifestMatches(named, fixture.ContentHash + 1), "Art of another bake does not bind");
            Assert.IsFalse(ArenaRuntime.ImmergruenCastleManifestMatches(null, fixture.ContentHash));
            if (NativeJourneyMaps.Castle == null)
            {
                // Until the hall's bake is published (step 3) the fixture hall stands in for it.
                Assert.IsNull(ArenaRuntime.WithImmergruenCastle(NativeJourneyMaps, fixture, named).Castle, "A bake that is not the published one stays out");
                var withHall = NativeJourneyMaps.WithCastle(fixture);
                typeof(ArenaRuntime).GetField("_journeyMaps", Flags).SetValue(_runtime, withHall);
                typeof(ArenaSimulation).GetField("_journeyMaps", Flags).SetValue(Game, withHall);
            }
            MoveStory(0, 18000); TravelStory(); yield return null;
            Assert.IsTrue(Game.InJourney);
            SetSkyTicks(0);
            var route = Game.JourneyGeometry;
            PlaceHero(route.ForwardX, route.ForwardZ);
            TravelStory(); yield return null;
            Assert.IsTrue(Game.InImmergruen, "The long road leads into Immergrün");
            Assert.AreSame(NativeJourneyMaps, ArenaRuntime.WithImmergruenCastleBytes(NativeJourneyMaps, new byte[] { 1, 2 }, "map invalid"), "A corrupt optional castle cannot discard the valid journey catalog");
            var streets = (ImmergruenLayout)Game.JourneyGeometry;
            Assert.IsTrue(streets.HasGate, "The city's bake names the castle gate");
            Assert.IsNotNull(GameObject.Find("Woodland_Passage_Burgtor"), "The castle gate is marked as a way in");
            // Search the actual walked map from the arrival; a point behind a wall is not sufficient.
            Assert.IsTrue(TryReachTownGate(streets, Game.PlayerXmm, Game.PlayerZmm, out long standX, out long standZ),
                "A connected walkable route leads from the city arrival to within the castle gate's passage radius");
            // Stepping to the gate by day takes him in, as every passage of the journey does.
            PlaceHero(standX, standZ);
            typeof(ArenaRuntime).GetMethod("StreamImmergruen", Flags).Invoke(_runtime, new object[] { true });
            AssertTownTriangleBudget(GameObject.Find("Immergruen_City"), "castle gate");
            for (int i = 0; i < 4 && !Game.InImmergruenCastle; i++) { TickOnce(); yield return null; }
            Assert.IsTrue(Game.InImmergruenCastle, "The gate leads into the castle (hero " + Game.PlayerXmm + "/" + Game.PlayerZmm + ", gate " + streets.GateX + "/" + streets.GateZ +
                ", stand " + standX + "/" + standZ + ", open " + Game.CityGateOpen + ", watch " + Game.CityGuardsCalled + ")");
            Assert.AreEqual(15, Game.CurrentAreaId);
            Assert.AreEqual("Immergrün – Die Burg", ArenaRuntime.DisplayChapterName(Game));
            TickOnce(); yield return null;
            Assert.IsNull(GameObject.Find("Immergruen_City"), "Inside the castle the city's tiles are not shown");
            Assert.IsFalse(Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Any(t => t.name.StartsWith("Immergruen_Tile_")), "No city tile streams in inside the castle");
            var burg = GameObject.Find("Immergruen_Burg");
            Assert.IsNotNull(burg, "The castle's own scene root");
            Assert.That(RenderSettings.fogDensity, Is.EqualTo(.004f).Within(1e-5f), "The castle keeps its own stone haze");
            Assert.AreEqual(FogMode.ExponentialSquared, RenderSettings.fogMode);
            Assert.IsNotNull(RenderSettings.skybox, "The roofless hall retains Immergrün daylight");
            Assert.AreEqual(0, burg.GetComponentsInChildren<Collider>().Length, "The Core owns collision");
            Assert.IsNotNull(GameObject.Find("Woodland_Passage_Zur Stadt"), "The way back to the city is marked");
            bool publishedHall = ImmergruenCastle.IsPublished(NativeJourneyMaps.Castle);
            if (publishedHall)
            {
                // The throne hall built from the Duskbane kit (step 3): its art stands, with the kit's authored levels of detail.
                Assert.Greater(burg.GetComponentsInChildren<MeshRenderer>().Length, 50, "The hall's walls, pillars and floor are bound");
                Assert.Greater(burg.GetComponentsInChildren<LODGroup>().Length, 30, "The kit's authored levels of detail are kept");
            }
            var hall = (ImmergruenLayout)Game.JourneyGeometry;
            var throne = hall.Map.FindPoi("throne");
            var king = GameObject.Find("Immergruen_KingOnThrone");
            Assert.IsNotNull(king, "The king's seat stands in the hall");
            Assert.AreEqual(throne.Xmm / 1000f, king.transform.position.x, .01f); Assert.AreEqual(throne.Zmm / 1000f, king.transform.position.z, .01f);
            var cityWalls = new List<Bounds>();
            typeof(ArenaRuntime).GetMethod("AddImmergruenOccluders", Flags).Invoke(_runtime, new object[] { cityWalls });
            Assert.AreEqual(0, cityWalls.Count, "The camera does not get the city's walls inside the castle");
            var neuro = (NeuroWaechter)typeof(ArenaRuntime).GetProperty("Neuro", Flags).GetValue(_runtime);
            StringAssert.Contains("Gebiet 15", neuro.Node(NeuroWaechter.Region).Nachricht);
            if (publishedHall)
            {
                Assert.AreEqual(NeuroZustand.Ok, neuro.Node(NeuroWaechter.Kunst).Zustand, neuro.Snapshot());
                Assert.Greater(king.GetComponentsInChildren<Renderer>().Length, 0, "The king sits on his throne in the hall");
                // Internal check pictures from the game camera (only with ASHEN_REVIEW_OUTPUT set).
                string review = System.Environment.GetEnvironmentVariable("ASHEN_REVIEW_OUTPUT");
                if (!string.IsNullOrEmpty(review))
                {
                    yield return StoreGameView(review, "burg-ankunft");
                    PlaceHero(throne.Xmm, throne.Zmm - 5000); TickOnce(); yield return null;
                    yield return StoreGameView(review, "burg-thron");
                }
            }

            // The checkpoint keeps the castle.
            TickOnce();
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), NativeJourneyMaps, out var stored), "The castle saves");
            Assert.IsTrue(stored.Journey.InCity && stored.Journey.InCastle);

            // Its arrival leads back to the gate in the city.
            PlaceHero(hall.ReturnX, hall.ReturnZ);
            for (int i = 0; i < 4 && Game.InImmergruenCastle; i++) { TickOnce(); yield return null; }
            Assert.IsTrue(Game.InImmergruen); Assert.IsFalse(Game.InImmergruenCastle, "Back in the streets");
            TickOnce(); yield return null;
            long outX = Game.PlayerXmm - streets.GateX, outZ = Game.PlayerZmm - streets.GateZ;
            // He comes out a few steps before the gate (outside the passage's reach, so he does not walk straight back in).
            Assert.IsTrue(outX * outX + outZ * outZ <= 3500L * 3500L && streets.CanStand(Game.PlayerXmm, Game.PlayerZmm) && Game.JourneyPassage == 0,
                "He stands before the castle gate, also after the next tick (hero " + Game.PlayerXmm + "/" + Game.PlayerZmm + ", stand " + standX + "/" + standZ + ")");
            Assert.IsNull(GameObject.Find("Immergruen_Burg"), "The castle's scene is gone");
            var city = GameObject.Find("Immergruen_City");
            Assert.IsNotNull(city, "The city's art is back");
            Assert.Greater(city.transform.childCount, 0);
        }

        private static bool TryReachTownGate(ImmergruenLayout streets, long startX, long startZ, out long standX, out long standZ)
        {
            standX = standZ = 0;
            int Cell(long v) => (int)((v - streets.OriginMm + streets.CellMm / 2) / streets.CellMm);
            int sx = Cell(startX), sz = Cell(startZ), size = streets.Size;
            if (!streets.IsFloor(sx, sz)) return false;
            var seen = new bool[size * size];
            var queue = new Queue<(int x, int z)>();
            queue.Enqueue((sx, sz)); seen[sz * size + sx] = true;
            long reachSquared = ArenaSimulation.PassageRadiusMm * ArenaSimulation.PassageRadiusMm;
            int[] dx = { 1, -1, 0, 0 }, dz = { 0, 0, 1, -1 };
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                long x = streets.Centre(cell.x), z = streets.Centre(cell.z);
                long gx = x - streets.GateX, gz = z - streets.GateZ;
                if (gx * gx + gz * gz <= reachSquared && streets.CanStand(x, z))
                {
                    standX = x; standZ = z; return true;
                }
                for (int i = 0; i < 4; i++)
                {
                    int nx = cell.x + dx[i], nz = cell.z + dz[i];
                    if (!streets.IsFloor(nx, nz) || seen[nz * size + nx]) continue;
                    long nextX = streets.Centre(nx), nextZ = streets.Centre(nz);
                    if (!streets.CanStand(nextX, nextZ) || !streets.HasSight(x, z, nextX, nextZ)) continue;
                    seen[nz * size + nx] = true; queue.Enqueue((nx, nz));
                }
            }
            return false;
        }

        private static void AssertImmergruenDaylight(float day)
        {
            Assert.IsNotNull(RenderSettings.skybox, "The city has the world sky");
            Assert.AreEqual(FogMode.ExponentialSquared, RenderSettings.fogMode, "Night must retain the city tile concealment");
            Assert.That(RenderSettings.fogDensity, Is.EqualTo(.016f).Within(1e-5f));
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

        // Count active tiles including terrain before frustum culling, at their actual forced mesh LOD.
        private static void AssertTownTriangleBudget(GameObject city, string location)
        {
            const long budget = 2_536_000;
            Assert.IsNotNull(city);
            long triangles = 0;
            foreach (Transform tile in city.transform)
            {
                if (!tile.name.StartsWith("Immergruen_Tile_") || !tile.gameObject.activeInHierarchy) continue;
                foreach (var renderer in tile.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!renderer.enabled) continue;
                    var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                    Assert.IsNotNull(mesh, renderer.name);
                    int level = Mathf.Clamp((int)renderer.forceMeshLod, 0, Mathf.Max(0, mesh.lodCount - 1));
                    for (int sub = 0; sub < mesh.subMeshCount; sub++)
                        triangles += mesh.lodCount > 0 ? (long)mesh.GetLod(sub, level).indexCount / 3 : mesh.GetIndexCount(sub) / 3;
                }
            }
            Assert.Greater(triangles, 0, location);
            Assert.LessOrEqual(triangles, budget, "Active Immergrün tiles at " + location);
            UnityEngine.Debug.Log("Immergrün " + location + " triangles " + triangles);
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
