#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Globalization;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Geometry = AreArpg.Core.OpenWorldPilotSpokeGeometry;
using Spoke = AreArpg.Core.OpenWorldPilotSpoke;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        // Cold-start fixture for a short landing test. Walk the published route
        // in Core, with encounters and the real eligibility checks at both ends.
        // The separate full-length touch journeys still own end-to-end coverage.
        static void WalkToSpoke878(ArenaSimulation game, Spoke spoke, byte[] data, string route)
        {
            void Walk(long x, long z) { game.SetMoveInput(x, z); game.Step(); }
            Assert.IsTrue(game.IsVillage && game.Progression.Woodland.ReachedAschenzoll);
            for (int i = 0; i < 100 && !ResourceLandExpedition.CanDepart(game); i++)
            {
                long dx = ResourceLandExpedition.EntranceXmm - game.PlayerXmm;
                long dz = ResourceLandExpedition.EntranceZmm - game.PlayerZmm;
                if (Math.Abs(dx) > 500) Walk(Math.Sign(dx) * 10000, 0);
                else Walk(0, Math.Sign(dz) * 10000);
            }
            Assert.IsTrue(OpenWorldPilotBridge.TryBeginDeparture(game));
            for (int i = 0; i < 410; i++)
            {
                var bridge = game.Progression.OpenWorldPilotTransit.Value;
                if (bridge.DistanceMm == bridge.LengthMm) break;
                Walk(10000, 0);
            }
            var land = new ResourceLandExpedition(data, true);
            Assert.IsTrue(OpenWorldPilotBridge.TryCompleteDeparture(game, land) && land.AtReturn);
            var rows = route.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            long radius = ArenaSimulation.PlayerSpeedMmPerTick * game.Progression.MoveSpeedBp / 20000 + 20;
            bool north = spoke == Spoke.North;
            for (int i = 1; i < rows.Length; i++)
            {
                var pair = rows[i].Split('\t');
                int tx = int.Parse(pair[0], CultureInfo.InvariantCulture), tz = int.Parse(pair[1], CultureInfo.InvariantCulture);
                int stale = 0;
                long best = long.MaxValue;
                for (int step = 0; ; step++)
                {
                    long dx = tx - land.Xmm, dz = tz - land.Zmm, d2 = dx * dx + dz * dz;
                    if (d2 <= radius * radius && i < rows.Length - 1) break;
                    if (d2 < best) { best = d2; stale = 0; } else stale++;
                    Assert.IsTrue(step <= 160 && stale <= 30, $"Blocked on {spoke} route at {i}");
                    float len = Math.Max(1f, MathF.Sqrt(d2)), x = dx / len, z = dz / len;
                    if (stale > 0)
                    {
                        float angle = (stale % 2 == 0 ? -1 : 1) * ((stale + 1) / 2) * 8f * (MathF.PI / 180f);
                        float c = MathF.Cos(angle), s = MathF.Sin(angle);
                        (x, z) = (x * c - z * s, x * s + z * c);
                    }
                    if (i == rows.Length - 1 && d2 < 350L * 350L) { x = 0; z = north ? 1 : -1; }
                    bool free = land.ActiveEncounterIndex < 0;
                    long ix = (long)MathF.Round(x * 10000), iz = (long)MathF.Round(z * 10000), oldZ = land.Zmm;
                    land.AdvanceSkyTick();
                    land.Step(ix, iz, game.Progression.MoveSpeedBp);
                    bool outward = north ? iz > Math.Abs(ix) && land.Zmm > oldZ : -iz > Math.Abs(ix) && land.Zmm < oldZ;
                    if (!free || !outward || !Geometry.ValidGate(spoke, land.Xmm, land.Zmm)) continue;
                    Assert.AreEqual(OpenWorldPilotGates.Status.ExistingHandoffRequired,
                        OpenWorldPilotGates.Check(game, Geometry.Gate(spoke)));
                    Assert.IsTrue(north ? game.TryBeginPilotNorthTransit() : game.TryBeginPilotSouthTransit());
                    return;
                }
            }
            Assert.Fail("Did not reach the unlocked " + spoke + " gate");
        }

        static string ApproachLanding878(ArenaSimulation game, Spoke spoke, int remainingSteps)
        {
            for (int i = 0; i < 800; i++)
            {
                var trip = game.Progression.PilotNorthTransit.Value;
                long left = trip.LengthMm - trip.DistanceMm;
                if (left <= remainingSteps * ArenaSimulation.PlayerSpeedMmPerTick)
                {
                    Assert.Greater(left, 0);
                    game.SetMoveInput(0, 0);
                    return game.SaveHealthCheckpoint();
                }
                game.SetMoveInput(0, spoke == Spoke.North ? 10000 : -10000);
                game.Step();
            }
            throw new InvalidOperationException("Connector blocked");
        }

        [UnityTest, Timeout(420000)]
        public IEnumerator Issue878HeldTouchReachesRotwellenAnchorBeforeItsNextOrdinaryStep() =>
            HoldAcrossLanding878(Spoke.South);

        [UnityTest, Timeout(420000)]
        public IEnumerator Issue878HeldTouchReachesAschenzollAnchorBeforeItsNextOrdinaryStep() =>
            HoldAcrossLanding878(Spoke.North);

        [UnityTest, Timeout(420000)]
        public IEnumerator Issue878EveryHeldStepOntoTheHarbourRespectsWorldDistance() =>
            HoldAcrossLanding878(Spoke.South, true);

        [UnityTest, Timeout(420000)]
        public IEnumerator Issue878EveryHeldStepOntoTheStationRespectsWorldDistance() =>
            HoldAcrossLanding878(Spoke.North, true);

        [UnityTest, Timeout(480000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878AschenzollLandingKeepsTheRenderedWorldOrigin() =>
            ObserveSpokeLanding878(Spoke.North);

        [UnityTest, Timeout(480000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878RotwellenLandingKeepsTheRenderedWorldOrigin() =>
            ObserveSpokeLanding878(Spoke.South);

        IEnumerator ObserveSpokeLanding878(Spoke spoke)
        {
            // Reuse the ordinary held-stick and checkpoint checks. Start watching
            // only after the fixture's cold reopen has reached the actual path.
            var destination = spoke == Spoke.North ? OpenWorldPilotProjection.Space.AschenzollStation :
                OpenWorldPilotProjection.Space.RotwellenHarbour;
            Camera firstCamera = null;
            Camera reopened = null;
            RenderTexture screen = null, previous = null;
            Rect viewport = default;
            float aspect = 0f;
            void BindView(Camera live)
            {
                Assert.IsTrue(live != null && live.isActiveAndEnabled, "No gameplay camera after cold reopen");
                reopened = live;
                // A graphical batch player has no Game view. Route the actual
                // newly opened camera before its first normal render submission.
                if (!Application.isBatchMode) return;
                previous = live.targetTexture;
                viewport = live.rect;
                aspect = live.aspect;
                screen = RenderTexture.GetTemporary(1280, 800, 24);
                live.targetTexture = screen;
                live.rect = new Rect(0, 0, 1, 1);
                live.aspect = 1280f / 800f;
            }
            Transform firstHero = null;
            UnityEngine.SceneManagement.Scene firstScene = default;
            int events = 0, changed = 0, gaps = 0, frames = 0, arrivals = 0, last = -1;
            Vector3 prior = default;
            double peak = 0, error = 0, initialError = double.PositiveInfinity;
            int firstFrame = -1, worstFrame = -1;
            bool observing = false;
            // Check the actual roadside objects before the hand-off, on the last
            // connector frames and at the station. A new copy at the same position
            // still produces a pop when a player turns back at the entrance.
            bool harbour = spoke == Spoke.South;
            var names = harbour ? new[] { "Felsmassiv", "Felsmassiv" }
                : new[] { "Aschenzoll_NoticeBoard", "Aschenzoll_FreightShelter" };
            var anchors = harbour ? new[] { new Vector2(571.5f, -452.25f), new Vector2(551f, -452.25f) }
                : new[] { new Vector2(451f, 518f), new Vector2(448f, 536f) };
            var props = new Transform[2];
            var surfaces = new MeshRenderer[2];
            var positions = new Vector3[2];
            int approachSamples = 0, missing = 0, replaced = 0, duplicates = 0;
            bool committed = false;
            // The harbour bake batches the pier by material. It is not named
            // after its Core zone. Use the real baked mesh as the reference.
            var pier = harbour ? Resources.Load<GameObject>("ARE/Visuals/FjordCastleRoute")
                ?.transform.Find("Fjord und Außenburg/Hafenweg-Wing10") : null;
            Mesh pierMesh = null;
            if (harbour)
            {
                Assert.IsNotNull(pier, "The authored harbour floor is required");
                pierMesh = pier.GetComponent<MeshFilter>().sharedMesh;
                Assert.IsNotNull(pierMesh);
            }
            long arrivalX = Geometry.LocalArrivalX(spoke), arrivalZ = Geometry.LocalArrivalZ(spoke);
            var atGate = new Vector3(Geometry.WorldX(spoke, arrivalX, arrivalZ) * .001f,
                harbour ? 27.769f : 14.804f, Geometry.WorldZ(spoke, arrivalX, arrivalZ) * .001f);
            MeshRenderer deck = null;
            Mesh deckMesh = null;
            Vector3 deckCenter = default;
            int floors = 0, floorGaps = 0, strayPads = 0, lostMarker = 0;
            void CheckDeck(Camera camera, Transform[] candidates, bool arrival)
            {
                int count = 0;
                foreach (var part in candidates)
                {
                    if (part.gameObject.scene != village) continue;
                    if (!part.TryGetComponent(out MeshRenderer face) || !face.enabled || face.forceRenderingOff ||
                        (camera.cullingMask & (1 << part.gameObject.layer)) == 0) continue;
                    if (part.name == "Woodland_Passage_Ressourcenland") strayPads++;
                    if (face.sharedMaterial == null || !part.TryGetComponent(out MeshFilter filter) ||
                        filter.sharedMesh == null) continue;
                    if (harbour ? filter.sharedMesh != pierMesh : part.name != "Aschenzoll_Arrival_Ground") continue;
                    count++;
                    var bounds = face.bounds;
                    // The baked pier sits 9 cm below the Core centre line.
                    if (Mathf.Abs(bounds.max.y - atGate.y) > .11f ||
                        Mathf.Abs(bounds.center.x - atGate.x) > bounds.extents.x + .002f ||
                        Mathf.Abs(bounds.center.z - atGate.z) > bounds.extents.z + .002f) floorGaps++;
                    if (floors++ == 0)
                    {
                        deck = face;
                        deckMesh = filter.sharedMesh;
                        deckCenter = bounds.center;
                    }
                    else if (deck != face || deckMesh != filter.sharedMesh ||
                        Vector3.Distance(deckCenter, bounds.center) > .002f) floorGaps++;
                }
                if (count != 1) floorGaps++;
                if (!arrival) return;
                int markers = 0;
                foreach (var t in Read<System.Collections.Generic.List<Transform>>("_woodlandPortals"))
                    if (t != null && t.gameObject.activeInHierarchy &&
                        Mathf.Abs(t.position.x - atGate.x) < .002f && Mathf.Abs(t.position.z - atGate.z) < .002f)
                        markers++;
                if (markers != 1) lostMarker++;
            }
            void CheckApproach(Camera view, OpenWorldPilotProjection.Pose pose)
            {
                bool arrival = pose.Location == destination;
                long left = Math.Abs(pose.WorldZmm - (harbour ? -448000L : 515000L));
                if (arrival)
                {
                    if (committed) return;
                    committed = true;
                }
                else
                {
                    if (pose.Location != OpenWorldPilotProjection.Space.NorthTransit ||
                        approachSamples >= 2 || left > (approachSamples == 0 ? 11000 : 1400)) return;
                    approachSamples++;
                }

                var candidates = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);
                CheckDeck(view, candidates, arrival);
                for (int i = 0; i < names.Length; i++)
                {
                    Transform match = null;
                    foreach (var candidate in candidates)
                    {
                        if (candidate.gameObject.scene != village) continue;
                        Vector3 p = candidate.position;
                        if (Mathf.Abs(p.x - anchors[i].x) > .002f || Mathf.Abs(p.z - anchors[i].y) > .002f ||
                            candidate.name != names[i]) continue;
                        if (match != null) duplicates++;
                        match = candidate;
                    }
                    if (match == null) { missing++; continue; }
                    MeshRenderer face = null;
                    foreach (var renderer in match.GetComponentsInChildren<MeshRenderer>())
                    {
                        if (!renderer.enabled || renderer.forceRenderingOff || renderer.sharedMaterial == null ||
                            (view.cullingMask & (1 << renderer.gameObject.layer)) == 0 ||
                            !renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null) continue;
                        face = renderer;
                        break;
                    }
                    if (face == null) { missing++; continue; }
                    if (!arrival && approachSamples == 1)
                    {
                        props[i] = match;
                        surfaces[i] = face;
                        positions[i] = match.position;
                    }
                    else if (props[i] == null || props[i] != match || surfaces[i] != face ||
                        Vector3.Distance(positions[i], match.position) > .002f) replaced++;
                }
            }
            void Loaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m)
            { if (observing) events++; }
            void Unloaded(UnityEngine.SceneManagement.Scene s) { if (observing) events++; }
            void Active(UnityEngine.SceneManagement.Scene a, UnityEngine.SceneManagement.Scene b)
            { if (observing) events++; }
            void Observe(Camera camera)
            {
                if (runtime == null || Game == null || camera != Read<Camera>("_camera") || last == Time.frameCount) return;
                var pose = OpenWorldPilotProjection.Capture(Game);
                var hero = Read<Transform>("_hero");
                if (!observing)
                {
                    if (Busy || !pose.HasWorldPose || pose.Location != OpenWorldPilotProjection.Space.NorthTransit) return;
                    firstHero = hero;
                    firstCamera = camera;
                    firstScene = camera.gameObject.scene;
                    observing = true;
                }
                if (camera != reopened || !camera.isActiveAndEnabled || camera.cullingMask == 0 ||
                    (Application.isBatchMode && (screen == null || camera.targetTexture != screen ||
                        camera.pixelWidth != 1280 || camera.pixelHeight != 800))) changed++;
                if (!pose.HasWorldPose || hero == null || hero != firstHero || camera != firstCamera ||
                    camera.gameObject.scene != firstScene || hero.gameObject.scene != village ||
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene() != village) changed++;
                if (hero == null) return;
                if (pose.Location == destination) arrivals++;
                CheckApproach(camera, pose);
                // Raw Transform coordinates at render submission. Never remap the
                // hero here. A local-origin reset can otherwise look like a walk.
                var at = hero.position;
                if (last >= 0)
                {
                    if (Time.frameCount != last + 1) gaps++;
                    double dx = (double)at.x - prior.x, dz = (double)at.z - prior.z;
                    peak = Math.Max(peak, Math.Sqrt(dx * dx + dz * dz) * 1000);
                }
                double x = at.x * 1000.0 - pose.WorldXmm, z = at.z * 1000.0 - pose.WorldZmm;
                double offset = Math.Sqrt(x * x + z * z);
                if (frames == 0) { initialError = offset; firstFrame = Time.frameCount; }
                if (offset > error) worstFrame = Time.frameCount;
                error = Math.Max(error, offset);
                prior = at;
                last = Time.frameCount;
                frames++;
            }
            void Submitted(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera) => Observe(camera);
            try
            {
                UnityEngine.SceneManagement.SceneManager.sceneLoaded += Loaded;
                UnityEngine.SceneManagement.SceneManager.sceneUnloaded += Unloaded;
                UnityEngine.SceneManagement.SceneManager.activeSceneChanged += Active;
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += Submitted;
                Camera.onPostRender += Observe;
                yield return HoldAcrossLanding878(spoke, true, BindView);
                TestContext.WriteLine($"ORIGIN878 {spoke} frames={frames} landed={arrivals} events={events} " +
                    $"changed={changed} gaps={gaps} peakMm={peak:F3} offsetMm={error:F3} " +
                    $"firstMm={initialError:F3} firstFrame={firstFrame} worstFrame={worstFrame}");
                // Hit effects must occupy the same space as the arriving actor.
                // Exercise the origin and a point off the travel axis on both spokes.
                foreach (int dx in new[] { 0, 1100 })
                {
                    long x = Game.PlayerXmm + dx, z = Game.PlayerZmm - dx;
                    var project = typeof(ArenaRuntime).GetMethod("DisplayExteriorImpactPoint",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                    Assert.IsNotNull(project);
                    var hit = (Vector3)project.Invoke(null, new object[] { Game, new Vector3(x * .001f, 1.05f, z * .001f) });
                    Assert.AreEqual(Geometry.WorldX(spoke, x, z) * .001f, hit.x, .00025f, "Impact X");
                    Assert.AreEqual(Geometry.WorldZ(spoke, x, z) * .001f, hit.z, .00025f, "Impact Z");
                }
                Assert.GreaterOrEqual(frames, 20);
                Assert.LessOrEqual(initialError, .25, "First ready camera frame must show the saved connector");
                Assert.GreaterOrEqual(arrivals, 1);
                Assert.Zero(events);
                Assert.Zero(changed);
                Assert.Zero(gaps);
                // Four float ULPs near 562 m. The visible hero may trail the Core
                // by one ordinary step for interpolation, never by a regional offset.
                Assert.LessOrEqual(peak, ArenaSimulation.PlayerSpeedMmPerTick + .25);
                Assert.LessOrEqual(error, ArenaSimulation.PlayerSpeedMmPerTick + .25);
                TestContext.WriteLine($"APPROACH878 {spoke} sampled={approachSamples} arrived={committed} " +
                    $"missing={missing} replaced={replaced} duplicates={duplicates}");
                Assert.AreEqual(2, approachSamples, "Need both the approach and the last stride");
                Assert.IsTrue(committed);
                Assert.Zero(missing, "The destination landmarks must be rendered on both sides");
                Assert.Zero(duplicates, "A second copy of the landing is visible");
                Assert.Zero(replaced, "The landmark or its renderer changed at the hand-off");
                TestContext.WriteLine($"DECK878 {spoke} floors={floors} gaps={floorGaps} pads={strayPads} " +
                    $"mapErrors={lostMarker} at={atGate:F3} centre={deckCenter:F3}");
                Assert.AreEqual(3, floors, "The original floor must be present on approach and at the station");
                Assert.Zero(floorGaps, "The original dock or station floor moved, disappeared or changed");
                Assert.Zero(strayPads, "A walkable exterior path must not look like a teleport");
                Assert.Zero(lostMarker, "Retain the route on the minimap at its real position");
            }
            finally
            {
                Camera.onPostRender -= Observe;
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= Submitted;
                UnityEngine.SceneManagement.SceneManager.activeSceneChanged -= Active;
                UnityEngine.SceneManagement.SceneManager.sceneUnloaded -= Unloaded;
                UnityEngine.SceneManagement.SceneManager.sceneLoaded -= Loaded;
                if (screen != null)
                {
                    if (reopened != null)
                    {
                        reopened.targetTexture = previous;
                        reopened.rect = viewport;
                        reopened.aspect = aspect;
                    }
                    RenderTexture.ReleaseTemporary(screen);
                }
            }
        }

        IEnumerator HoldAcrossLanding878(Spoke spoke, bool measureStride = false, Action<Camera> onOpen = null)
        {
            Assert.AreEqual(100, ArenaSimulation.TickMs);
            Assert.AreEqual(.1f, Time.captureDeltaTime, .0001f);
            var maps = Read<JourneyMapCatalog>("_journeyMaps");
            var seed = (ulong)typeof(ArenaSimulation).GetField("_runSeed", Hidden).GetValue(Game);
            var catalog = (LootCatalog)typeof(ArenaSimulation).GetField("_lootCatalog", Hidden).GetValue(Game);
            ArenaSimulation Load(string raw)
            {
                Assert.IsTrue(CharacterProgression.TryLoad(raw, maps, out var saved));
                saved.Social.EnableForge();
                saved.UseCombatV2();
                var checkpoint = new ArenaSimulation(saved.HealthCheckpointSeedOr(seed), saved,
                    saved.UnlockedCryptDepth, catalog, maps);
                Assert.IsTrue(checkpoint.ResumeHealthCheckpoint());
                return checkpoint;
            }
            var source = Load(HubFixture878(spoke, "actual-unlocked-village").text);
            WalkToSpoke878(source, spoke, Resources.Load<TextAsset>("ARE/ResourceLand/Wildwood").bytes,
                HubFixture878(spoke, spoke == Spoke.North ? "north-route" : "south-route").text);
            string near = ApproachLanding878(source, spoke, measureStride ? 24 : 6);
            PlayerPrefs.SetString(Key, near);
            PlayerPrefs.Save();
            yield return ReopenWithView(onOpen);
            yield return Until(() => !Busy && Land != null, "Reopen the original connector", 180);
            Assert.AreEqual(source.Progression.PilotNorthTransit, Game.Progression.PilotNorthTransit);
            Assert.IsTrue(ResidentForest);
            var axis = spoke == Spoke.North ? Vector2.up : Vector2.down;
            // The original Wildwood outing owns the light at both ends of this path.
            // Compare the last crossing frame with the committed station, not elapsed wall time.
            ulong connectorSky = WorldSkyClock.CurrentLunarTicks(Game);
            Assert.Greater(Land.SkyTicks, 0UL, "A fresh sky would conceal a missing outing offset");
            HubTouch878(axis);
            int finger = phone.GetTouch(0).fingerId;
            int walked = 0;
            for (int frame = 0; frame < 300; frame++)
            {
                var before = OpenWorldPilotProjection.Capture(Game);
                if (before.Location == OpenWorldPilotProjection.Space.NorthTransit && !Busy)
                    connectorSky = WorldSkyClock.CurrentLunarTicks(Game);
                yield return null;
                HubFrame878(spoke);
                if (measureStride && before.Location == OpenWorldPilotProjection.Space.NorthTransit)
                {
                    var after = OpenWorldPilotProjection.Capture(Game);
                    long mx = after.WorldXmm - before.WorldXmm, mz = after.WorldZmm - before.WorldZmm;
                    long limit = ArenaSimulation.PlayerSpeedMmPerTick;
                    Assert.IsTrue(after.HasWorldPose);
                    Assert.LessOrEqual(mx * mx + mz * mz, limit * limit,
                        $"{spoke} held displacement ({mx},{mz}) mm in one 100 ms tick");
                    if (mx != 0 || mz != 0) walked++;
                }
                if (!Busy && Game.Progression.EntryAct == 10) break;
                phone.Commit();
                Assert.AreEqual(finger, phone.GetTouch(0).fingerId);
                Assert.AreEqual(TouchPhase.Moved, phone.GetTouch(0).phase);
            }
            if (measureStride) Assert.GreaterOrEqual(walked, 20);
            Assert.IsFalse(Busy);
            Assert.AreEqual(10, Game.Progression.EntryAct);
            Assert.AreEqual(spoke, Game.Progression.PilotNorthVisit.Value.Spoke);
            Assert.AreEqual(finger, Read<ArenaHudTouchCapture>("_movementTouch").FingerId);
            var cold = Load(PlayerPrefs.GetString(Key));
            Assert.AreEqual(10, cold.Progression.EntryAct);
            Assert.AreEqual(Geometry.LocalArrivalX(spoke), cold.PlayerXmm);
            Assert.AreEqual(Geometry.LocalArrivalZ(spoke), cold.PlayerZmm);
            long x = Game.PlayerXmm, z = Game.PlayerZmm;
            ulong tick = Game.CurrentTick;
            ulong landingSky = WorldSkyClock.CurrentLunarTicks(Game);
            ulong savedSky = WorldSkyClock.CurrentLunarTicks(cold);
            var sky = RenderSettings.skybox;
            float cloud = sky != null && sky.HasProperty("_CloudPhase") ? sky.GetFloat("_CloudPhase") : float.NaN;
            // Keep the original contact at its physical screen location through the rebase.
            phone.Commit();
            Assert.AreEqual(TouchPhase.Moved, phone.GetTouch(0).phase);
            Assert.AreEqual(finger, phone.GetTouch(0).fingerId);
            yield return null;
            HubFrame878(spoke);
            long dx = Game.PlayerXmm - x, dz = Game.PlayerZmm - z;
            TestContext.WriteLine($"{spoke} saved=({cold.PlayerXmm},{cold.PlayerZmm}) arrival=({x},{z}) " +
                $"next=({dx},{dz}) ticks={cold.CurrentTick}/{tick}/{Game.CurrentTick}");
            Assert.AreEqual(tick + 1, Game.CurrentTick, "First ordinary 100 ms tick");
            Assert.Greater(spoke == Spoke.North ? dz : -dx, 0, "Held movement must continue immediately");
            Assert.LessOrEqual(dx * dx + dz * dz, ArenaSimulation.PlayerSpeedMmPerTick * ArenaSimulation.PlayerSpeedMmPerTick);
            Assert.AreEqual(cold.PlayerXmm, x, "The landing frame must show the committed X");
            Assert.AreEqual(cold.PlayerZmm, z, "The landing frame must show the committed Z");
            Assert.AreEqual(cold.CurrentTick, tick, "The landing already advanced its new world");
            TestContext.WriteLine($"SKY878 {spoke} connector={connectorSky} landing={landingSky} saved={savedSky} cloud={cloud} next={WorldSkyClock.CurrentLunarTicks(Game)}");
            Assert.AreEqual(connectorSky, landingSky, "Light jumped while committing the destination");
            Assert.AreEqual(landingSky, savedSky, "The first cold station frame lost the outing");
            Assert.AreEqual(WorldSkyClock.LunarTicks(landingSky + 1), WorldSkyClock.CurrentLunarTicks(Game));
            Assert.AreEqual(2f * Mathf.PI * WorldSkyClock.PhaseTicks(landingSky) / (float)WorldSkyClock.TicksPerDay,
                cloud, .001f, "The sky material did not follow the original outing");
        }
    }
}
#endif
