#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Place878 = AreArpg.Core.OpenWorldPilotProjection.Space;
using Object = UnityEngine.Object;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        // The coroutine resumes after Update but before the gameplay render.
        // Open after the last warmup render so the first recorded view has a Core
        // sample. Close after the recorder sees the final view of the return leg.
        // Extra checkpoint cameras on another target cannot delimit the walk.
        static IEnumerator AtGameplaySubmission878(Camera camera, RenderTexture target, Action boundary)
        {
            int frame = Time.frameCount, submitted = 0;
            Exception failure = null;
            void Observe(Camera actual)
            {
                if (actual != camera || actual.targetTexture != target) return;
                if (++submitted != 1 || Time.frameCount != frame) return;
                try { boundary(); }
                catch (Exception ex) { failure = ex; }
            }
            void Submitted(UnityEngine.Rendering.ScriptableRenderContext _, Camera actual) => Observe(actual);
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += Submitted;
            Camera.onPostRender += Observe;
            try { yield return null; }
            finally
            {
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= Submitted;
                Camera.onPostRender -= Observe;
            }
            if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
            Assert.AreEqual(1, submitted, $"Expected one gameplay submission at trace boundary {frame}");
            Assert.AreEqual(frame + 1, Time.frameCount, "A trace boundary skipped a frame");
        }

        System.IO.BinaryWriter BeginWalkTrace878(string directory)
        {
            CallWorldInteraction("OpenExteriorTrace", directory);
            return (System.IO.BinaryWriter)WorldRuntimeField("_exteriorTrace");
        }

        void EndWalkTrace878(System.IO.BinaryWriter trace)
        {
            Assert.AreSame(trace, WorldRuntimeField("_exteriorTrace"), "The recorder must span the whole journey");
            CallWorldInteraction("CloseExteriorTrace", (byte)7);
        }

        // #878. No replacement world, direct passage calls, route flags or pose writes
        // during the outdoor journey. The real runtime receives stick and UI touches.
        [UnityTest, Timeout(3600000), Category("PlayerRun")]
        public IEnumerator Issue878OutdoorJoinsStayVisibleAndGroundedThroughSevenCrossings()
        {
            yield return OutdoorJourney878(false);
        }

        // Keep one actual game alive from the opening fight through all seven
        // district crossings. At the eastern sign hand the same finger to the
        // bridge, the loaded Wildwood and both return projections.
        [UnityTest, Timeout(7200000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878NewJourneyWalksPastTheMillToWildwoodAndBack()
        {
            yield return OutdoorJourney878(true);
        }

        [UnityTest, Timeout(1800000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878CourtVillageWildwoodRoundTripStaysInOneExterior()
        {
            _runtime.enabled = false;
            yield return ArriveAtCourt(); // Fixture ends here. The whole exterior trip uses the same slot and touches.
            var camera = (Camera)WorldRuntimeField("_camera");
            var hero = (Transform)WorldRuntimeField("_hero");
            var screen = ArenaRuntime.HudScreenOverride;
            var input = PlayerDevice.Scripted;
            var bones = HeroSkeleton();
            Assert.AreSame(hero, bones.Root);
            Assert.IsNotNull(bones.Head);
            var previousTarget = camera.targetTexture;
            var target = RenderTexture.GetTemporary(320, 200, 24);
            var faults = new List<string>();
            var player = new JourneyPlayer(() => _runtime, 8000);
            string evidence = Environment.GetEnvironmentVariable("ARE_878_EVIDENCE_DIR");
            string marker = null;
            System.IO.BinaryWriter trace = null;
            // Check the final camera submission, after the exterior transform. Do
            // not rely on a recorder being present on a particular test machine.
            int lastGroundFrame = -1, groundFrames = 0, missingGround = 0, highGround = 0;
            float worstGround = 0f;
            int submissions = 0, supported = 0, unseen = 0, firstGroundFrame = -1;
            var proof = new ExteriorGround878();
            var followLens = (ArenaCameraRig)WorldRuntimeField("_cameraRig");
            Assert.IsNotNull(followLens);
            System.IO.StreamWriter views = null;
            var timer = System.Diagnostics.Stopwatch.StartNew();
            int submittedStory = 0, submittedWalking = 0, otherView = 0;
            int offStory = 0, offWalking = 0;
            var arrival = new ArrivalCoverage878();
            int pendingFrame = -1, started = 0;
            RenderTexture pendingTarget = null;
            void BeginSample(Camera actual)
            {
                if (actual != camera) return;
                if (pendingFrame >= 0) faults.Add($"Unfinished camera frame {pendingFrame}");
                pendingFrame = Time.frameCount;
                pendingTarget = actual.targetTexture;
                started++;
                if (views != null)
                    views.WriteLine($"{Time.frameCount},{timer.ElapsedMilliseconds},start,{(camera.targetTexture == target ? 1 : 0)}");
            }
            void BeginScriptable(UnityEngine.Rendering.ScriptableRenderContext context, Camera actual) => BeginSample(actual);
            var stride = new ExteriorStride878();
            void ObserveGround(Camera actual)
            {
                if (actual != camera) return;
                submissions++;
                // InspectJoin renders extra views into another target. Observe
                // those too, but only the gameplay view advances the stride.
                int frame = Time.frameCount;
                if (pendingFrame != frame || pendingTarget != actual.targetTexture)
                    faults.Add($"Unpaired camera submission at {frame} after {pendingFrame}");
                pendingFrame = -1;
                pendingTarget = null;
                if (actual.targetTexture == target)
                {
                    if (frame == lastGroundFrame) faults.Add($"Duplicate gameplay submission at frame {frame}");
                    else
                    {
                        lastGroundFrame = frame;
                        groundFrames++;
                        if (hero != null)
                            stride.Observe(frame, hero.position.x, hero.position.z,
                                ArenaSimulation.PlayerSpeedMmPerTick * Game.Progression.MoveSpeedBp / 10000L);
                    }
                }
                if (hero == null || !Physics.Raycast(hero.position + Vector3.up * .5f, Vector3.down,
                        out var hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (missingGround++ == 0) faults.Add($"Missing ground at frame {frame}");
                    return;
                }
                float error = Mathf.Abs(hero.position.y - 1.05f - hit.point.y);
                worstGround = Mathf.Max(worstGround, error);
                if (!(error <= .075f) && highGround++ == 0)
                    faults.Add($"Foot gap {error} m at frame {frame}, {hit.collider.name}");
                try
                {
                    var feet = hero.position - Vector3.up * 1.05f;
                    Vector3 vp = actual.WorldToViewportPoint(feet);
                    Vector3 head = actual.WorldToViewportPoint(hero.position + Vector3.up * ArenaCameraRig.HeadHeight);
                    bool inside = ExteriorBodyFrame878.Contains(actual, vp);
                    bool story = _runtime.SceneOpen && followLens.Cinematic;
                    if (actual.targetTexture != target) otherView++;
                    else if (story) { submittedStory++; if (!inside) offStory++; }
                    else
                    {
                        // Dialogue has its own speaker checks. In normal play use the
                        // moving rig itself, including both feet, on every submission.
                        submittedWalking++;
                        if (bones.Rig == null || !bones.Rig.gameObject.activeInHierarchy ||
                            !bones.Rig.transform.IsChildOf(hero) || bones.Head == null ||
                            bones.LeftFoot == null || bones.RightFoot == null)
                        {
                            if (offWalking++ == 0) faults.Add($"Missing walking rig at frame {frame}");
                        }
                        else if (!ExteriorBodyFrame878.Fits(actual, feet, hero.position, bones.Head.position,
                            bones.LeftFoot.position, bones.RightFoot.position))
                        {
                            if (offWalking++ == 0)
                                faults.Add($"Clipped walker at {frame}: ground {vp:F4}, " +
                                    $"pivot {actual.WorldToViewportPoint(hero.position):F4}, " +
                                    $"head {actual.WorldToViewportPoint(bones.Head.position):F4}, " +
                                    $"left {actual.WorldToViewportPoint(bones.LeftFoot.position):F4}, " +
                                    $"right {actual.WorldToViewportPoint(bones.RightFoot.position):F4}");
                        }
                    }
                    bool matches = proof.Supports(actual, hit, feet, out var face);
                    if (actual.targetTexture == target && (story || arrival.AwaitingReturn))
                    {
                        // A cut to the speaker must never masquerade as drawn ground.
                        // Require actual geometry at the paused hero on every submission
                        // and the same surface in the first returning gameplay image.
                        bool anchored = matches || (story && vp.z < 0f &&
                            proof.HasSurface(actual, hit, feet, out face));
                        if (!anchored || !arrival.Observe(this, actual, story, hit.collider, face, feet))
                            faults.Add($"Unverified arrival pose at frame {frame} line {_runtime.SceneLineIndex}");
                        if (anchored && story && !matches) arrival.BehindCamera++;
                    }
                    if (views != null)
                    {
                        int line = _runtime.SceneLineIndex;
                        var sceneId = SceneManager.GetActiveScene().handle;
                        views.WriteLine(FormattableString.Invariant($"{frame},{timer.ElapsedMilliseconds},end,{(actual.targetTexture == target ? 1 : 0)},{sceneId},{_runtime.SceneOpen},{followLens.Cinematic},{line},{followLens.Framing},{feet.x:F5},{feet.y:F5},{feet.z:F5},{vp.x:F6},{vp.y:F6},{vp.z:F6},{head.x:F6},{head.y:F6},{head.z:F6},{inside},{matches},{error:F6},{hit.collider.GetType().Name},{actual.fieldOfView:F4},{actual.cullingMask}"));
                    }
                    if (matches) supported++;
                    else if (!(actual.targetTexture == target && story && vp.z < 0f) && unseen++ < 8)
                        faults.Add($"No matching drawn triangle at frame {frame}, {hit.collider.name} at {hit.point:F4}");
                }
                catch (Exception ex)
                {
                    if (unseen++ == 0) faults.Add($"Ground observation {frame}: {ex}");
                }
            }
            void SubmittedGround(UnityEngine.Rendering.ScriptableRenderContext context, Camera actual) => ObserveGround(actual);
            var bell = Resources.Load<CourtBellArt>(CourtBellArt.ResourceKey);
            Assert.IsNotNull(bell);
            Assert.IsNotNull(bell.TowerWithoutBell);
            Bounds Tower()
            {
                var pieces = _scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<MeshFilter>())
                    .Where(f => f.sharedMesh == bell.TowerWithoutBell && f.TryGetComponent(out MeshRenderer r) &&
                        r.enabled && !r.forceRenderingOff && r.sharedMaterial != null &&
                        (camera.cullingMask & (1 << r.gameObject.layer)) != 0).ToArray();
                Assert.AreEqual(1, pieces.Length, "One authored bell tower at the court");
                return pieces[0].GetComponent<MeshRenderer>().bounds;
            }
            // Compare the full starting inventory against the recorder independently,
            // including the suspended runner scene and its exact handle.
            int initialSceneCount = SceneManager.sceneCount;
            for (int i = 0; i < initialSceneCount; i++)
            {
                var loaded = SceneManager.GetSceneAt(i);
                if (!loaded.isLoaded || (loaded != _scene && loaded != _previous))
                    faults.Add($"Unexpected initial scene {loaded.handle} {loaded.path} {loaded.name}");
                TestContext.WriteLine($"EXTERIOR_START index={i} count={initialSceneCount} " +
                    $"handle={loaded.handle} loaded={loaded.isLoaded} path={loaded.path} name={loaded.name}");
            }
            void ActiveChanged(Scene prior, Scene next) => faults.Add("Exterior scene changed to " + next.path);
            void Loaded(Scene scene, LoadSceneMode mode) => faults.Add("Exterior loaded " + scene.path);
            void Unloaded(Scene scene) => faults.Add("Exterior unloaded " + scene.path);
            SceneManager.activeSceneChanged += ActiveChanged;
            SceneManager.sceneLoaded += Loaded;
            SceneManager.sceneUnloaded += Unloaded;
            try
            {
                Assert.AreEqual(_scene, SceneManager.GetActiveScene());
                Assert.IsTrue(_previous.isLoaded && _previous != _scene && _scene.isLoaded);
                Assert.AreEqual(2, initialSceneCount, "Expected the suspended runner scene and the playable exterior");
                Assert.IsEmpty(faults, string.Join("\n", faults));
                PlayerDevice.Scripted = player.Phone;
                ArenaRuntime.HudScreenOverride = new Vector2(1280, 800);
                UseFrameClock(PlayerRunFrame);
                camera.targetTexture = target;
                _runtime.enabled = true;
                yield return player.Frame();
                // The preceding crypt exit is an allowed instance arrival. Start the
                // exterior trace at rest, before any input on the accepted outdoor route.
                for (int i = 0; i < 20 && (float)WorldRuntimeField("_regionFade") > 0f; i++)
                    yield return player.Frame();
                Assert.AreEqual(0f, (float)WorldRuntimeField("_regionFade"));
                if (!string.IsNullOrEmpty(evidence))
                {
                    Assert.IsNull(WorldRuntimeField("_exteriorTrace"), "Route capture requires an isolated QA profile");
                    string directory = System.IO.Path.Combine(evidence, "roundtrip-" + Guid.NewGuid().ToString("N"));
                    System.IO.Directory.CreateDirectory(directory);
                    views = new System.IO.StreamWriter(System.IO.File.Open(System.IO.Path.Combine(directory, "live-views.csv"), System.IO.FileMode.CreateNew));
                    views.AutoFlush = true;
                    marker = System.IO.Path.Combine(directory, "exterior-trace.on");
                    using (System.IO.File.Open(marker, System.IO.FileMode.CreateNew)) { }
                    TestContext.WriteLine($"TRACE878 runner={(ulong)_previous.handle.GetRawData()} active={(ulong)_scene.handle.GetRawData()}");
                    yield return AtGameplaySubmission878(camera, target,
                        () => trace = BeginWalkTrace878(directory));
                    Assert.IsNotNull(trace, "The real runtime recorder must be open before the first crossing");
                    TestContext.WriteLine("EXTERIOR_TRACE " + ((System.IO.FileStream)trace.BaseStream).Name);
                }
                firstGroundFrame = Time.frameCount;
                UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += BeginScriptable;
                Camera.onPreRender += BeginSample;
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += SubmittedGround;
                Camera.onPostRender += ObserveGround;
                var start = Tower();
                yield return Cross878(player, faults, "out-court-village", CourtLayout.ExitXmm, CourtLayout.ExitZmm, 2);
                yield return player.Settle();
                yield return ContinueToWildwood878(player, faults);
                yield return Cross878(player, faults, "return-village-court", 0, ArenaSimulation.ReturnPassageZmm, 2);
                yield return player.Settle();
                yield return player.Frame();
                if (marker != null)
                {
                    yield return AtGameplaySubmission878(camera, target, () => EndWalkTrace878(trace));
                    Assert.IsNull(WorldRuntimeField("_exteriorTrace"));
                }
                var end = Tower();
                Assert.LessOrEqual(Vector3.Distance(start.center, end.center), .02f, "Returned bell tower moved");
                Assert.LessOrEqual(Vector3.Distance(start.size, end.size), .02f, "Returned bell tower changed scale");
                Assert.AreSame(hero, WorldRuntimeField("_hero"));
                Assert.AreSame(camera, WorldRuntimeField("_camera"));
                Assert.AreEqual(_scene, SceneManager.GetActiveScene());
                Assert.IsTrue(Game.InCourt);
                Assert.IsTrue(_previous.isLoaded && _scene.isLoaded);
                Assert.AreEqual(initialSceneCount, SceneManager.sceneCount, "Loaded scene inventory changed");
                Assert.AreEqual(-1, pendingFrame, "Final camera render did not finish");
                Assert.AreEqual(started, submissions, "Camera begin/end count");
                Assert.AreEqual(0, player.Deaths);
                TestContext.WriteLine($"ROUNDTRIP_GROUND frames={groundFrames} missing={missingGround} above75mm={highGround} maxMetres={worstGround}");
                TestContext.WriteLine($"VIEW878 walking={submittedWalking} story={submittedStory} additional={otherView} walkingOff={offWalking} storyOff={offStory}");
                Assert.AreEqual(submissions, submittedWalking + submittedStory + otherView);
                Assert.Greater(groundFrames, 0, "No submitted frames on the exterior round trip");
                TestContext.WriteLine($"ROUNDTRIP_VISIBLE total={submissions} gameplay={groundFrames} supported={supported} absent={unseen}");
                Assert.AreEqual(Time.frameCount - firstGroundFrame, groundFrames, "One regular surface observation per frame");
                Assert.Greater(submissions, groundFrames, "The additional camera inspections were not observed");
                TestContext.WriteLine($"ROUNDTRIP_ARRIVAL anchoredBehindCamera={arrival.BehindCamera} " +
                    $"lines={arrival.Lines} returned={arrival.Returned}");
                Assert.IsTrue(arrival.Returned && !arrival.AwaitingReturn, "Missing first visible frame after arrival");
                Assert.AreEqual(ArrivalScene.Lines.Length, arrival.Lines, "Every arrival line must be visible");
                Assert.AreEqual(offStory, arrival.BehindCamera, "Only the paused, off-camera arrival anchor may be unseen");
                Assert.Zero(offWalking, "The walking hero must remain visible. " + string.Join("\n", faults.Take(5)));
                Assert.Greater(supported, 0);
                if (supported + arrival.BehindCamera != submissions)
                    faults.Add($"Drawn {supported}, paused anchor {arrival.BehindCamera}, total {submissions}");
                TestContext.WriteLine($"ROUNDTRIP_STRIDE {stride}");
                Assert.AreEqual(groundFrames, stride.Samples, "Missing player on the submitted exterior frame");
                Assert.Zero(stride.Gaps, "Missing submitted frame on the exterior round trip");
                if (stride.Overshoots > 0) faults.Add("Exterior movement skipped a step. " + stride);
                Assert.IsEmpty(faults, string.Join("\n", faults));
            }
            finally
            {
                UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= BeginScriptable;
                Camera.onPreRender -= BeginSample;
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= SubmittedGround;
                Camera.onPostRender -= ObserveGround;
                views?.Dispose();
                if (trace != null && ReferenceEquals(trace, WorldRuntimeField("_exteriorTrace")))
                    CallWorldInteraction("CloseExteriorTrace", (byte)7);
                if (marker != null) System.IO.File.Delete(marker);
                SceneManager.activeSceneChanged -= ActiveChanged;
                SceneManager.sceneLoaded -= Loaded;
                SceneManager.sceneUnloaded -= Unloaded;
                player.Phone.LiftAll();
                _runtime.enabled = false;
                camera.targetTexture = previousTarget;
                RenderTexture.ReleaseTemporary(target);
                PlayerDevice.Scripted = input;
                ArenaRuntime.HudScreenOverride = screen;
            }
        }

        // The coroutine resumes after Update but before the rig's LateUpdate.
        // Render the checkpoint in that same frame, after the normal camera
        // solution. Do not add a tick, move the camera or let the finger go.
        sealed class CrossingCapture878 : IDisposable
        {
            readonly ChapelCameraWitness878 witness;
            readonly EntryJourneyRuntimeTests owner;
            readonly List<string> faults;
            int pending = -1;
            public int Observed { get; private set; }

            public CrossingCapture878(EntryJourneyRuntimeTests owner, List<string> faults)
            {
                this.owner = owner;
                this.faults = faults;
                witness = owner._runtime.gameObject.AddComponent<ChapelCameraWitness878>();
            }

            public void Schedule(string label)
            {
                Assert.AreEqual(-1, pending, "A crossing inspection was still pending");
                var hero = (Transform)owner.WorldRuntimeField("_hero");
                var position = hero.position;
                var tick = owner.Game.CurrentTick;
                pending = Time.frameCount;
                witness.Observe = () =>
                {
                    witness.Observe = null;
                    Assert.AreEqual(pending, Time.frameCount, label + " delayed capture");
                    Assert.AreEqual(tick, owner.Game.CurrentTick, label + " extra tick");
                    Assert.AreSame(hero, owner.WorldRuntimeField("_hero"));
                    Assert.LessOrEqual(Vector3.Distance(position, hero.position), .001f, label + " moved before capture");
                    owner.InspectJoin878(label, faults);
                    Observed++;
                    pending = -1;
                };
            }

            public void Verify()
            {
                Assert.IsTrue(witness != null, "Lost the checkpoint observer");
                if (witness.Failure != null) throw new InvalidOperationException("Crossing capture failed", witness.Failure);
                Assert.AreEqual(-1, pending, "No camera inspection in the crossing frame");
            }

            public void Dispose()
            {
                if (witness == null) return;
                witness.Observe = null;
                Object.Destroy(witness);
            }
        }

        IEnumerator ContinueToWildwood878(JourneyPlayer player, List<string> faults)
        {
            const string zone = "Assets/PrivateArt/Ressourcenland/Ressourcenland_Wildwood.unity";
            Assert.IsFalse(SceneManager.GetSceneByPath(zone).isLoaded, "Existing Wildwood session");
            Assert.IsTrue(Game.IsVillage && !Game.GameOver);
            Assert.IsNull(WorldRuntimeField("_scriptedMove"));
            yield return player.Settle();
            // The first village arrival deliberately opens the story journal.
            // Close it with the same visible HUD button a player uses, without
            // bypassing the narrative or permitting movement through a modal.
            int beforeHunger = Game.Progression.HungerStage;
            var beforeSupply = Game.Progression.SupplyChoice;
            if ((bool)WorldRuntimeField("_hungerJournalOpen"))
            {
                player.Phone.Tap(player.Layout, ArenaRuntime.HungerToggleRect(player.Layout).center);
                yield return player.Frame();
                yield return player.Frame();
            }
            Assert.IsFalse(Game.ArrivalScenePending || _runtime.SceneOpen ||
                (bool)WorldRuntimeField("_hungerJournalOpen"), "The player must dismiss the village arrival journal before walking");
            Assert.AreEqual(beforeHunger, Game.Progression.HungerStage, "Closing the journal must not advance the quest");
            Assert.AreEqual(beforeSupply, Game.Progression.SupplyChoice, "Closing the journal must not make a quest decision");
            yield return player.PickUpAll();
            Assert.IsFalse(Game.LootOnGround);
            // The centre of the old approach (15000, 0) is inside the east house.
            // Keep the entire 750 mm arrival area on its north side and inside
            // the gate's lateral opening. The last stretch still requires a held stick.
            var approach = new Vector2Int(15000, 1600);
            Assert.IsTrue(Game.CanStand(approach.x, approach.y), "East approach must be on the street");
            yield return player.WalkTo("village east road", () => approach, 750);
            yield return player.Settle();
            long ax = Game.PlayerXmm - approach.x, az = Game.PlayerZmm - approach.y;
            Assert.LessOrEqual(ax * ax + az * az, 750L * 750L, "Stopped before reaching the east road");
            Assert.IsFalse(ResourceLandExpedition.IsVillageGate(Game.PlayerXmm, Game.PlayerZmm));
            Assert.IsTrue(ResourceLandExpedition.IsVillageGate(ResourceLandExpedition.EntranceXmm, Game.PlayerZmm),
                "A straight eastward walk must intersect the gate");
            Assert.IsFalse(Game.Progression.OpenWorldPilotTransit.HasValue);
            Assert.IsFalse(Game.Progression.ResourceLandRoute.HasValue);
            var sameVillage = Game;
            bool hunterFavor = Game.Progression.Road.FavorClaimed;
            int hunger = Game.Progression.HungerStage;
            var supply = Game.Progression.SupplyChoice;
            var phone = player.Phone;
            Assert.IsFalse(phone.StickDown || phone.Busy);
            int taps = phone.TapCount, finger = -1;
            var camera = (Camera)WorldRuntimeField("_camera");
            var rig = (ArenaCameraRig)WorldRuntimeField("_cameraRig");
            var hero = (Transform)WorldRuntimeField("_hero");
            var fade = (Image)WorldRuntimeField("_hudFade");
            var before = OpenWorldPilotProjection.Capture(Game);
            Assert.AreEqual(Place878.Village, before.Location);
            long limit = ArenaSimulation.PlayerSpeedMmPerTick * Game.Progression.MoveSpeedBp / 10000L;
            var order = new[] { Place878.Village, Place878.BridgeTransit, Place878.WildwoodExterior,
                Place878.BridgeTransit, Place878.Village };
            int index = 0, east = 1, eastSteps = 0;
            OpenWorldPilotTransitState? departure = null;
            using var crossing = new CrossingCapture878(this, faults);
            crossing.Schedule("08-east-road");
            for (int i = 0; i < 1400 && index < order.Length - 1; i++)
            {
                float yaw = rig.ViewYaw * Mathf.Deg2Rad;
                phone.Stick(player.Layout, new Vector2(east * Mathf.Cos(yaw), east * Mathf.Sin(yaw)));
                phone.Commit();
                Assert.AreEqual(1, phone.TouchCount);
                var touch = phone.GetTouch(0);
                if (i == 0) finger = touch.fingerId;
                Assert.AreEqual(finger, touch.fingerId);
                Assert.AreEqual(i == 0 ? TouchPhase.Began : TouchPhase.Moved, touch.phase);
                Assert.AreEqual(taps, phone.TapCount);
                yield return null;
                crossing.Verify();
                Assert.AreSame(sameVillage, Game);
                Assert.IsFalse(Game.GameOver || (bool)WorldRuntimeField("_storageFault"));
                var now = OpenWorldPilotProjection.Capture(Game);
                Assert.IsTrue(before.HasWorldPose && now.HasWorldPose, "Frame " + i + " " + now.Location);
                long dx = now.WorldXmm - before.WorldXmm, dz = now.WorldZmm - before.WorldZmm;
                Assert.LessOrEqual(checked(dx * dx + dz * dz), limit * limit,
                    $"Frame {i}: {before.Location} to {now.Location} ({dx},{dz}) at {limit} mm");
                Assert.IsTrue(camera.isActiveAndEnabled && camera.cullingMask != 0, "Camera lost on frame " + i);
                Assert.IsFalse(fade.isActiveAndEnabled && fade.color.a > .001f, "Fade on frame " + i);
                Assert.AreEqual(now.WorldXmm * .001f, hero.position.x, .95f, "Visual X on frame " + i);
                Assert.AreEqual(now.WorldZmm * .001f, hero.position.z, .95f, "Visual Z on frame " + i);
                if (now.Location == Place878.BridgeTransit)
                {
                    var path = (OpenWorldPilotBridgeSurface)WorldRuntimeField("_pilotBridgeSurface");
                    Assert.IsNotNull(path);
                    Assert.IsTrue(path.TryGround(hero.position.x, hero.position.z, out float ground));
                    Assert.AreEqual(ground + 1.05f, hero.position.y, .025f);
                }
                if (now.Location != before.Location)
                {
                    index++;
                    Assert.AreEqual(order[index], now.Location);
                    var bridge = Game.Progression.OpenWorldPilotTransit;
                    Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), NativeJourneyMaps, out var saved));
                    Assert.AreEqual(hunger, saved.HungerStage);
                    Assert.AreEqual(supply, saved.SupplyChoice);
                    Assert.AreEqual(hunterFavor, saved.Road.FavorClaimed);
                    if (index == 1)
                    {
                        Assert.IsTrue(bridge.HasValue && !bridge.Value.Returning);
                        departure = bridge;
                        Assert.AreEqual(bridge, saved.OpenWorldPilotTransit);
                    }
                    if (index == 2)
                    {
                        Assert.IsFalse(bridge.HasValue || saved.OpenWorldPilotTransit.HasValue);
                        Assert.IsTrue(Game.ActiveResourceLand != null && Game.ActiveResourceLand.AtReturn);
                        Assert.AreEqual(_scene, SceneManager.GetActiveScene());
                        Assert.IsFalse(SceneManager.GetSceneByPath(zone).isLoaded);
                        Assert.IsTrue(saved.ResourceLandRoute.HasValue);
                        Assert.AreEqual(departure.Value.ParkedTick, saved.ResourceLandRoute.Value.ParkedTick);
                        Assert.AreEqual(departure.Value.Seed, saved.ResourceLandRoute.Value.VillageSeed);
                    }
                    if (index == 3)
                    {
                        Assert.IsTrue(bridge.HasValue && bridge.Value.Returning);
                        Assert.AreEqual(departure.Value.AnchorXmm, bridge.Value.AnchorXmm);
                        Assert.AreEqual(departure.Value.AnchorZmm, bridge.Value.AnchorZmm);
                        Assert.IsFalse(SceneManager.GetSceneByPath(zone).isLoaded || saved.ResourceLandRoute.HasValue);
                        OpenWorldWalkThroughGateTests.AssertReturnLanding(bridge.Value, saved);
                        Assert.AreEqual(bridge, saved.OpenWorldPilotTransit);
                    }
                    if (index == 4)
                    {
                        Assert.AreEqual(_scene, SceneManager.GetActiveScene());
                        Assert.IsFalse(bridge.HasValue || saved.OpenWorldPilotTransit.HasValue ||
                            saved.ResourceLandRoute.HasValue || Game.ActiveResourceLand != null);
                        Assert.AreEqual(departure.Value.AnchorXmm, Game.PlayerXmm);
                        Assert.AreEqual(departure.Value.AnchorZmm, Game.PlayerZmm);
                    }
                    crossing.Schedule((7 + index).ToString("00") + "-" + now.Location);
                }
                if (index == 2 && east > 0 && !((bool)WorldRuntimeField("_resourceBusy")))
                {
                    var land = Game.ActiveResourceLand;
                    if (++eastSteps > 30) Assert.Fail("Held touch stalled on the Wildwood landing");
                    if (!land.AtReturn && land.Xmm - land.ReturnXmm >= 7 * limit)
                    {
                        crossing.Schedule("09-wildwood-interior-path");
                        east = -1;
                    }
                }
                before = now;
            }
            Assert.AreEqual(4, index, "Held touch stopped on " + before.Location);
            phone.Stick(player.Layout, null);
            for (int i = 0; i < 6; i++)
            {
                phone.Commit();
                yield return null;
                crossing.Verify();
                Assert.AreEqual(Place878.Village, OpenWorldPilotProjection.Capture(Game).Location, "Idle bounce");
            }
            Assert.AreEqual(taps, phone.TapCount);
            Assert.IsFalse(Game.GameOver || (bool)WorldRuntimeField("_storageFault"));
            Assert.AreEqual(6, crossing.Observed, "The road, four transitions and the forest must all be inspected");
            TestContext.WriteLine("JOIN878 Village, bridge, Wildwood, bridge, village. One gate finger.");
        }

        IEnumerator OutdoorJourney878(bool newJourney)
        {
            var device = PlayerDevice.Scripted;
            var screen = ArenaRuntime.HudScreenOverride;
            var camera = (Camera)WorldRuntimeField("_camera");
            var previous = camera.targetTexture;
            var walk = RenderTexture.GetTemporary(320, 200, 24);
            var faults = new List<string>();
            var player = new JourneyPlayer(() => _runtime, newJourney ? 12000 : 9000);
            string marker = null;
            System.IO.BinaryWriter trace = null;
            var sceneEvents = new List<string>();
            string evidenceRoot = Environment.GetEnvironmentVariable("ARE_878_EVIDENCE_DIR");
            void Loaded(Scene scene, LoadSceneMode mode) =>
                sceneEvents.Add($"loaded {mode} {(ulong)scene.handle.GetRawData()} {scene.path}");
            void Unloaded(Scene scene) =>
                sceneEvents.Add($"unloaded {(ulong)scene.handle.GetRawData()} {scene.path}");
            void Changed(Scene from, Scene to) =>
                sceneEvents.Add($"changed {(ulong)from.handle.GetRawData()} {(ulong)to.handle.GetRawData()} {to.path}");
            try
            {
                if (!newJourney)
                {
                    _runtime.enabled = false;
                    yield return ArriveAtCourt();
                    Assert.IsTrue(Game.InCourt);
                }
                Assert.AreEqual(100, ArenaSimulation.TickMs);
                PlayerDevice.Scripted = player.Phone;
                ArenaRuntime.HudScreenOverride = new Vector2(1280, 800);
                UseFrameClock(PlayerRunFrame);
                // Only transit frames use the small target. Every seam is rendered
                // separately from the same unmodified camera at the owner's aspect.
                camera.targetTexture = walk;
                _runtime.enabled = true;
                if (newJourney)
                {
                    Assert.AreEqual(1, Game.Progression.EntryAct);
                    Assert.IsFalse(Game.InCourt);
                    Assert.IsNull(WorldRuntimeField("_scriptedMove"));
                    yield return player.Settle();
                    yield return player.FightAll("crypt");
                    yield return player.PickUpAll();
                    yield return player.Travel("crypt passage", ArenaSimulation.PassageZmm, 1);
                    Assert.IsTrue(Game.InCourt);
                }
                for (int i = 0; i < 10; i++) yield return player.Frame();

                // After the legitimate instance arrival, observe every outdoor frame.
                // Keep the existing gameplay coroutines and all seven checkpoints intact.
                var initial = SceneManager.GetActiveScene();
                var hero = (Transform)WorldRuntimeField("_hero");
                Assert.AreEqual(_scene, initial);
                Assert.IsTrue(Game.InCourt);
                Assert.IsNotNull(hero);
                Assert.IsTrue(hero.gameObject.activeInHierarchy);
                Assert.AreEqual(0f, (float)WorldRuntimeField("_regionFade"), "Interior arrival must have settled");
                Assert.IsNull(WorldRuntimeField("_exteriorTrace"));
                SceneManager.sceneLoaded += Loaded;
                SceneManager.sceneUnloaded += Unloaded;
                SceneManager.activeSceneChanged += Changed;
                TestContext.WriteLine($"TRACE878 runner={(ulong)_previous.handle.GetRawData()} active={(ulong)_scene.handle.GetRawData()}");
                if (!string.IsNullOrEmpty(evidenceRoot))
                {
                    string dir878 = System.IO.Path.Combine(evidenceRoot, newJourney ? "from-crypt" : "from-court",
                        Guid.NewGuid().ToString("N"));
                    System.IO.Directory.CreateDirectory(dir878);
                    Environment.SetEnvironmentVariable("ARE_878_EVIDENCE_DIR", dir878);
                    var trigger = System.IO.Path.Combine(dir878, "exterior-trace.on");
                    using (System.IO.File.Open(trigger, System.IO.FileMode.CreateNew)) { }
                    marker = trigger;
                    yield return AtGameplaySubmission878(camera, walk,
                        () => trace = BeginWalkTrace878(dir878));
                    Assert.IsNotNull(trace);
                }
                TestContext.WriteLine($"ROUTE878 BEGIN fresh={newJourney} handle={(ulong)initial.handle.GetRawData()} " +
                    $"path='{initial.path}' name='{initial.name}' frame={Time.frameCount} tick={Game.CurrentTick}");
                yield return Cross878(player, faults, "01-court-village", CourtLayout.ExitXmm, CourtLayout.ExitZmm, 2);
                Assert.IsTrue(Game.IsVillage);
                yield return player.Settle();
                if ((bool)WorldRuntimeField("_hungerJournalOpen"))
                {
                    player.Phone.Tap(player.Layout, ArenaRuntime.HungerToggleRect(player.Layout).center);
                    yield return player.Frame();
                    yield return player.Frame();
                }
                Assert.IsFalse(Game.ArrivalScenePending || _runtime.SceneOpen);
                yield return Cross878(player, faults, "02-village-court", 0, ArenaSimulation.ReturnPassageZmm, 2);
                Assert.IsTrue(Game.InCourt);
                yield return Cross878(player, faults, "03-court-village", CourtLayout.ExitXmm, CourtLayout.ExitZmm, 2);
                Assert.IsTrue(Game.IsVillage && !Game.ArrivalScenePending);
                Assert.IsFalse(Game.HungerForwardOpen, "Ilyan is still required");
                yield return player.Story(HungerAction.HearIlyan, () => NpcSpot(player, 0), 1800,
                    () => Game.Progression.HungerStage >= 1);
                yield return Cross878(player, faults, "04-village-road", 0, ArenaSimulation.PassageZmm, 3);
                Assert.IsFalse(Game.HungerForwardOpen, "The bandage is still required");
                yield return player.Story(HungerAction.InspectTrail, () => new Vector2Int(0, -2000), 1500,
                    () => Game.Progression.HungerStage >= 2);
                yield return player.RescueHunter();
                yield return Cross878(player, faults, "05-road-mill", 0, ArenaSimulation.PassageZmm, 4);
                yield return player.Story(HungerAction.InspectShelter, () => new Vector2Int(-4000, -2000), 1500,
                    () => Game.Progression.HungerStage >= 3);
                yield return Cross878(player, faults, "06-mill-road", 0, ArenaSimulation.ReturnPassageZmm, 3);
                yield return Cross878(player, faults, "07-road-village", 0, ArenaSimulation.ReturnPassageZmm, 2);
                Assert.IsTrue(Game.IsVillage && Game.Progression.Road.FavorClaimed);
                Assert.AreEqual(3, Game.Progression.HungerStage);
                if (newJourney) yield return ContinueToWildwood878(player, faults);
                // The handoff occurs after the departing simulation's step.
                // Wait for a real village step and its camera submission before
                // ending the short take. The arrival callback alone is too early.
                else if (trace != null)
                {
                    var village = Game;
                    ulong arrived = village.CurrentTick;
                    for (int i = 0; i < 3 && village.CurrentTick == arrived; i++)
                        yield return player.Frame();
                    Assert.AreSame(village, Game);
                    Assert.IsTrue(village.IsVillage && village.CurrentTick > arrived,
                        "Missing recorded village step after returning from the road");
                }
                Assert.AreSame(trace, WorldRuntimeField("_exteriorTrace"));
                if (trace != null)
                {
                    yield return AtGameplaySubmission878(camera, walk, () => EndWalkTrace878(trace));
                    Assert.IsNull(WorldRuntimeField("_exteriorTrace"));
                }
                Assert.AreSame(hero, WorldRuntimeField("_hero"));
                Assert.AreSame(camera, WorldRuntimeField("_camera"));
                Assert.AreEqual(initial, SceneManager.GetActiveScene());
                Assert.AreEqual(initial.path, SceneManager.GetActiveScene().path);
                Assert.IsEmpty(sceneEvents, string.Join("\n", sceneEvents));
                Assert.IsFalse((bool)WorldRuntimeField("_storageFault"));
                TestContext.WriteLine($"ROUTE878 END handle={(ulong)initial.handle.GetRawData()} events={sceneEvents.Count} frame={Time.frameCount} tick={Game.CurrentTick}");
                var watcher = (NeuroWaechter)WorldRuntimeField("_neuro");
                Assert.IsNotNull(watcher);
                foreach (var e in watcher.Events)
                    if (e.Knoten == NeuroWaechter.Anzeige && e.Zustand != NeuroZustand.Ok)
                        faults.Add("Crossing diagnostic " + e.Nachricht);
                Assert.IsEmpty(faults, "Outdoor joins:\n" + string.Join("\n", faults));
            }
            finally
            {
                SceneManager.sceneLoaded -= Loaded;
                SceneManager.sceneUnloaded -= Unloaded;
                SceneManager.activeSceneChanged -= Changed;
                Environment.SetEnvironmentVariable("ARE_878_EVIDENCE_DIR", evidenceRoot);
                if (trace != null && ReferenceEquals(trace, WorldRuntimeField("_exteriorTrace")))
                    CallWorldInteraction("CloseExteriorTrace", (byte)7);
                if (marker != null) System.IO.File.Delete(marker);
                foreach (string observed in sceneEvents) TestContext.WriteLine("ROUTE878 EVENT " + observed);
                if (camera != null) camera.targetTexture = previous;
                RenderTexture.ReleaseTemporary(walk);
                PlayerDevice.Scripted = device;
                ArenaRuntime.HudScreenOverride = screen;
                TestContext.WriteLine(string.Join("\n", faults));
            }
        }

        IEnumerator Cross878(JourneyPlayer player, List<string> faults, string edge, long x, long z, int expected)
        {
            var source = Game;
            yield return player.WalkTo(edge, () => new Vector2Int((int)x, (int)z), 3200);
            Assert.AreSame(source, Game, "Unexpected passage before approach: " + edge);
            InspectJoin878(edge + "-approach", faults);

            // JourneyPlayer.Travel yields nested input coroutines. Observe each real
            // frame, including the very first frame after the authoritative handoff.
            var steps = new Stack<IEnumerator>();
            steps.Push(player.Travel(edge, x, z, expected));
            bool crossed = false, midway = false;
            bool pilgrim = Game.InCourt || Game.IsVillage && z == ArenaSimulation.ReturnPassageZmm;
            var verge = (Game.Progression.EntryAct == 3 && expected == 4 ||
                Game.Progression.EntryAct == 4 && expected == 3) ? MillVerge878() : null;
            while (steps.Count > 0)
            {
                var stage = steps.Peek();
                if (!stage.MoveNext()) { steps.Pop(); continue; }
                if (stage.Current is IEnumerator child) { steps.Push(child); continue; }
                var before = OpenWorldPilotProjection.Capture(Game);
                if (!midway && Game.Progression.PilgrimWalk is OpenWorldPilotPilgrimWalk path &&
                    path.DistanceMm * 2 >= path.LengthMm)
                {
                    InspectJoin878(edge + "-midpoint", faults);
                    midway = true;
                }
                var shot = crossed ? null : LastApproach878(x, z);
                bool toVillage = source.InCourt;
                var garden = pilgrim && shot != null ? PilgrimVerge878(toVillage, edge + "-last") : null;
                try
                {
                    yield return stage.Current;
                    if (crossed || ReferenceEquals(source, Game)) continue;
                    if (shot == null) faults.Add(edge + " missing last frame within stepping range");
                    else SaveShot878(shot, edge + "-last");
                }
                finally
                {
                    if (shot != null) Object.Destroy(shot);
                }
                crossed = true;
                if (verge != null) CheckMillVerge878(edge, verge, faults);
                if (garden != null) CheckPilgrimVerge878(edge, toVillage, garden, faults);
                var after = OpenWorldPilotProjection.Capture(Game);
                if (!before.HasWorldPose || !after.HasWorldPose)
                    faults.Add(edge + " missing world endpoint " + before.Location + " -> " + after.Location);
                else
                {
                    double dx = after.WorldXmm - before.WorldXmm, dz = after.WorldZmm - before.WorldZmm;
                    double jump = Math.Sqrt(dx * dx + dz * dz);
                    if (jump > NeuroWaechter.PresentationToleranceMetres * 1000)
                        faults.Add(edge + " unwalked world displacement " + jump.ToString("F0") + " mm in one frame");
                }
                InspectJoin878(edge + "-arrival", faults);
            }
            Assert.IsTrue(crossed);
            if (pilgrim)
                Assert.IsTrue(midway, edge + " never observed the pilgrim walk");
            Assert.IsFalse((bool)WorldRuntimeField("_storageFault"));
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), NativeJourneyMaps, out var saved));
            Assert.AreEqual(expected, saved.EntryAct, edge + " persisted act");
            Assert.AreEqual(Game.InCourt, saved.InCourt, edge + " persisted location");
        }

        // Capture the last actual source frame. A still taken before the long
        // courtyard walk alone cannot tell us what changes on the handoff.
        Texture2D LastApproach878(long x, long z)
        {
            if (Game.Progression.PilgrimWalk is OpenWorldPilotPilgrimWalk walk)
            {
                if (walk.LengthMm - walk.DistanceMm > ArenaSimulation.PlayerSpeedMmPerTick) return null;
            }
            else
            {
                if (Game.InCourt || Game.IsVillage && z < 0) return null;
                long dx = Game.PlayerXmm - x, dz = Game.PlayerZmm - z;
                const long range = ArenaSimulation.PassageRadiusMm + ArenaSimulation.PlayerSpeedMmPerTick;
                if (dx * dx + dz * dz > range * range) return null;
            }
            var camera = (Camera)WorldRuntimeField("_camera");
            var previous = camera.targetTexture;
            var active = RenderTexture.active;
            var target = RenderTexture.GetTemporary(1280, 800, 24);
            var shot = new Texture2D(1280, 800, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                shot.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                shot.Apply(false, false);
                return shot;
            }
            catch
            {
                Object.Destroy(shot);
                throw;
            }
            finally
            {
                camera.targetTexture = previous;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        // Include both directions. The actors are allowed to move. The same
        // patch of flowers cannot change type or jump when the district flips.
        List<(string mesh, Vector3 centre)> MillVerge878()
        {
            var origin = (Transform)WorldRuntimeField("_exteriorOrigin");
            var result = new List<(string mesh, Vector3 centre)>();
            float seamZ = OpenWorldPilotProjection.StreetSpacingMm * .0015f;
            foreach (var root in origin.GetComponentsInChildren<RefugeScenery>())
            foreach (Transform clump in root.transform)
            {
                if (!clump.name.StartsWith("Ash_Flora_", StringComparison.Ordinal)) continue;
                foreach (var mesh in clump.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!mesh.enabled || mesh.forceRenderingOff) continue;
                    var centre = mesh.bounds.center;
                    if (Mathf.Abs(centre.z - seamZ) > 9f || Mathf.Abs(centre.x) > 22f) continue;
                    var filter = mesh.GetComponent<MeshFilter>();
                    if (filter != null && filter.sharedMesh != null) result.Add((filter.sharedMesh.name, centre));
                }
            }
            return result;
        }

        // Compare world-space renderers at the final handoff, well after the
        // long approach. A camera turn cannot create or remove static objects.
        List<(string kind, Vector3 centre)> PilgrimVerge878(bool village, string label)
        {
            var camera = (Camera)WorldRuntimeField("_camera");
            var list = new List<(string kind, Vector3 centre)>();
            var figures = new HashSet<Transform>();
            var centre = ((Transform)WorldRuntimeField("_hero")).position;
            var planes = GeometryUtility.CalculateFrustumPlanes(camera);
            foreach (var root in _scene.GetRootGameObjects())
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r.forceRenderingOff || r.sharedMaterial == null ||
                    (camera.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
                var p = r.bounds.center;
                if (Mathf.Abs(p.x - centre.x) > 16f || Mathf.Abs(p.z - centre.z) > 16f) continue;
                if (r is SkinnedMeshRenderer skin && skin.sharedMesh != null &&
                    GeometryUtility.TestPlanesAABB(planes, r.bounds))
                    TestContext.WriteLine($"ACTOR878 {label} {skin.name} {skin.sharedMesh.name} {p:F3}");
                // Skinned bounds move during idle and several clothes share one
                // rig. Match the fixed anchor of each visible model only once.
                if (!village && r is SkinnedMeshRenderer actor && actor.sharedMesh != null)
                {
                    Transform anchor = null;
                    string kind = null;
                    for (var part = actor.transform; part != null; part = part.parent)
                    {
                        string id = part.name;
                        if (id.StartsWith("Art_", StringComparison.Ordinal)) id = id.Substring(4);
                        if (id != "Glockenwacht" && id != "Dochtpilger" && id != CourtLore.SerachName) continue;
                        anchor = part;
                        kind = id;
                    }
                    if (anchor != null && figures.Add(anchor)) list.Add((kind, anchor.position));
                }
                if (!(r is MeshRenderer)) continue;
                var filter = r.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;
                for (Transform node = r.transform; node != null; node = node.parent)
                {
                    string name = node.name;
                    if (name.StartsWith("Art_", StringComparison.Ordinal)) name = name.Substring(4);
                    bool matched = village
                        ? name == "bush" || name.StartsWith("Amber window home-east-south ", StringComparison.Ordinal)
                        : name == "Glockenwacht" || name == "Dochtpilger";
                    if (!matched) continue;
                    list.Add((name + "/" + filter.sharedMesh.name, p));
                    break;
                }
            }
            return list;
        }

        void CheckPilgrimVerge878(string edge, bool village, List<(string kind, Vector3 centre)> before,
            List<string> faults)
        {
            var after = PilgrimVerge878(village, edge + "-arrival");
            int count = after.Count, lost = 0;
            foreach (var item in before)
            {
                int i = after.FindIndex(p => p.kind == item.kind &&
                    (p.centre - item.centre).sqrMagnitude <= .02f * .02f);
                if (i >= 0) after.RemoveAt(i);
                else { lost++; TestContext.WriteLine($"VERGE878 {edge} lost {item.kind} {item.centre:F3}"); }
            }
            foreach (var item in after)
                TestContext.WriteLine($"VERGE878 {edge} gained {item.kind} {item.centre:F3}");
            TestContext.WriteLine($"VERGE878 {edge} before={before.Count} after={count} lost={lost} added={after.Count}");
            if (!village)
            {
                if (before.FindAll(p => p.kind == "Glockenwacht").Count != 1)
                    faults.Add(edge + " missing or duplicate bell guard");
                if (before.Exists(p => p.kind == "Dochtpilger"))
                    faults.Add(edge + " obsolete pilgrim on the approach");
                if (before.FindAll(p => p.kind == CourtLore.SerachName).Count !=
                    (Game.Progression.SerachPerson.CanSpeak ? 1 : 0))
                    faults.Add(edge + " approach does not match Serach's saved life");
            }
            if (village && !before.Exists(p => p.kind.StartsWith("bush/", StringComparison.Ordinal)))
                faults.Add(edge + " missing south gate shrubs on approach");
            if (lost != 0 || after.Count != 0)
                faults.Add($"{edge} pilgrim verge changed, {lost} lost, {after.Count} added");
        }

        void CheckMillVerge878(string edge, List<(string mesh, Vector3 centre)> before, List<string> faults)
        {
            var after = MillVerge878();
            int oldCount = before.Count, newCount = after.Count;
            foreach (var plant in before)
            {
                int match = after.FindIndex(p => p.mesh == plant.mesh &&
                    (p.centre - plant.centre).sqrMagnitude <= .02f * .02f);
                if (match >= 0) after.RemoveAt(match);
            }
            int lost = oldCount - (newCount - after.Count);
            TestContext.WriteLine($"BANK878 {edge} from={oldCount} to={newCount} lost={lost} added={after.Count}");
            if (oldCount == 0 || lost > 0 || after.Count > 0)
                faults.Add($"{edge} mill verge changed, {oldCount} before, {lost} lost, {after.Count} added");
        }

        // One normal frame, a noise sample and the same view with only the
        // near gate marker suppressed. Never count the marker as walkable ground.
        void CheckGateInk878(string label, Camera camera, RenderTexture target, Texture2D pixels,
            bool south, List<string> faults)
        {
            var marker = (Transform)WorldRuntimeField(south ? "_returnPassage" : "_worldPassage");
            Assert.IsNotNull(marker, label + " missing gate");
            Assert.AreEqual(south ? "ARE_Return_Passage" : "ARE_World_Passage", marker.name, label);
            var mesh = marker.GetComponent<MeshRenderer>();
            Assert.IsTrue(mesh != null && mesh.enabled && mesh.gameObject.activeInHierarchy &&
                !mesh.forceRenderingOff && mesh.sharedMaterial != null, label + " missing gate signal");
            Color32[] ReadFrame()
            {
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                pixels.Apply(false, false);
                return pixels.GetPixels32();
            }
            var basis = pixels.GetPixels32();
            var shown = ReadFrame();
            Color32[] absent;
            bool prior = mesh.forceRenderingOff;
            try
            {
                mesh.forceRenderingOff = true;
                absent = ReadFrame();
                SaveShot878(pixels, label + "-control");
            }
            finally
            {
                mesh.forceRenderingOff = prior;
                camera.Render();
            }
            int ink = 0;
            for (int k = 0; k < shown.Length; k++)
            {
                int noise = ColourDelta878(basis[k], shown[k]);
                if (ColourDelta878(shown[k], absent[k]) > 24 + 3 * noise) ink++;
            }
            TestContext.WriteLine($"GATE878 {label} {marker.name} pixels={ink}/{shown.Length}");
            // An inlaid signal must leave the road readable even at the closest crossing.
            if (ink > shown.Length / 16) faults.Add(label + " passage covers " + ink + " pixels");
            if (label.EndsWith("-arrival", StringComparison.Ordinal) && ink < 64)
                faults.Add(label + " no legible gate signal " + ink);
        }

        // Measure the actual lower leg silhouette in the same camera. A valid
        // hero transform still leaves the traveller buried if the relief rises.
        void CheckBoots878(string label, Transform hero, Camera camera, RenderTexture target,
            Texture2D pixels, List<string> faults)
        {
            var body = hero.GetComponentsInChildren<SkinnedMeshRenderer>()
                .Where(r => r.enabled && !r.forceRenderingOff && r.sharedMesh != null).ToArray();
            Assert.IsNotEmpty(body, label + " no skinned actor");
            var walk = Game.Progression.PilgrimWalk.Value;
            var ground = new Vector3(walk.WorldXmm, walk.WorldYmm, walk.WorldZmm) * .001f;
            Vector3 feet = camera.WorldToScreenPoint(ground);
            Vector3 shin = camera.WorldToScreenPoint(ground + Vector3.up * .74f);
            if (feet.z <= 0f || shin.z <= 0f || shin.y - feet.y < 12f)
            {
                faults.Add(label + " pilgrim feet not in front of camera");
                return;
            }
            Color32[] Sample()
            {
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                pixels.Apply(false, false);
                return pixels.GetPixels32();
            }
            var basis = pixels.GetPixels32();
            var shown = Sample();
            Color32[] hidden;
            try
            {
                foreach (var renderer in body) renderer.forceRenderingOff = true;
                hidden = Sample();
            }
            finally
            {
                foreach (var renderer in body) if (renderer != null) renderer.forceRenderingOff = false;
                camera.Render();
            }
            int hits = 0;
            int radius = Mathf.CeilToInt(shin.y - feet.y);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(feet.x) - radius);
            int x1 = Mathf.Min(target.width, Mathf.CeilToInt(feet.x) + radius);
            for (int y = Mathf.Max(0, Mathf.CeilToInt(feet.y)); y < shin.y && y < target.height; y++)
                for (int x = x0; x < x1; x++)
                {
                    int i = y * target.width + x;
                    int noise = ColourDelta878(basis[i], shown[i]);
                    if (ColourDelta878(shown[i], hidden[i]) > 24 + 3 * noise) hits++;
                }
            TestContext.WriteLine($"BOOTS878 {label} at {ground:F3} visible lower pixels={hits}");
            if (hits < 64) faults.Add(label + " hidden legs " + hits);
        }

        void InspectJoin878(string label, List<string> faults)
        {
            var camera = (Camera)WorldRuntimeField("_camera");
            var hero = (Transform)WorldRuntimeField("_hero");
            var fade = (Image)WorldRuntimeField("_hudFade");
            if (!camera.isActiveAndEnabled || camera.cullingMask == 0 || (fade.isActiveAndEnabled && fade.color.a > .001f))
                faults.Add(label + " blank view or region fade " + fade.color.a);
            var pose = OpenWorldPilotProjection.Capture(Game);
            var watcher = (NeuroWaechter)WorldRuntimeField("_neuro");
            Assert.IsNotNull(watcher, label);
            var view = watcher.Node(NeuroWaechter.Anzeige);
            var localGap = new Vector2(hero.position.x - Game.PlayerXmm * .001f,
                hero.position.z - Game.PlayerZmm * .001f).magnitude;
            TestContext.WriteLine($"WATCH878 {label} frame={pose.Location} localGap={localGap:F3} " +
                $"score={view.Evidenz} state={view.Zustand} last={view.Nachricht}");
            if (view.Zustand != NeuroZustand.Ok || view.Evidenz >= NeuroWaechter.WarnEvidence)
                faults.Add(label + " presentation monitor " + view.Nachricht);
            if (pose.HasWorldPose)
            {
                var delta = new Vector2(hero.position.x - pose.WorldXmm * .001f, hero.position.z - pose.WorldZmm * .001f);
                if (delta.magnitude > .95f) faults.Add(label + " hero/world mismatch " + delta.magnitude.ToString("F2") + " m");
            }

            var previous = camera.targetTexture;
            var active = RenderTexture.active;
            var target = RenderTexture.GetTemporary(1280, 800, 24);
            var pixels = new Texture2D(1280, 800, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0);
                pixels.Apply(false, false);
                SaveShot878(pixels, label);
                var rgb = pixels.GetRawTextureData<byte>();
                int low = 255, high = 0;
                for (int k = 0; k < rgb.Length; k += 31)
                {
                    low = Math.Min(low, rgb[k]);
                    high = Math.Max(high, rgb[k]);
                }
                if (high - low < 3) faults.Add(label + " blank rendered frame " + low + " to " + high);
                if (pose.Location == Place878.AshRoad || pose.Location == Place878.OldMill)
                    CheckGateInk878(label, camera, target, pixels, pose.LocalZmm < 0, faults);
                if (Game.Progression.PilgrimWalk.HasValue)
                    CheckBoots878(label, hero, camera, target, pixels, faults);
                var planes = GeometryUtility.CalculateFrustumPlanes(camera);
                var floor = hero.position - Vector3.up * 1.05f;
                var roots = _scene.GetRootGameObjects();
                if (pose.Location == Place878.WildwoodExterior)
                {
                    var forest = _runtime.transform.Find("Wildwood exterior/Wildwood");
                    Assert.IsNotNull(forest, "Streamed forest terrain missing");
                    Assert.AreEqual(_scene, forest.gameObject.scene);
                    roots = new[] { forest.gameObject };
                }
                var surfaces = roots.SelectMany(root => root.GetComponentsInChildren<MeshRenderer>())
                    .Where(r => r.enabled && r.isVisible && !r.forceRenderingOff && r.sharedMaterial != null &&
                        (camera.cullingMask & (1 << r.gameObject.layer)) != 0 && !r.transform.IsChildOf(hero) &&
                        r.name != "ARE_Return_Passage" && r.name != "ARE_World_Passage" &&
                        r.bounds.size.x >= 1f && r.bounds.size.z >= 1f && r.bounds.SqrDistance(floor) <= 1f &&
                        GeometryUtility.TestPlanesAABB(planes, r.bounds) && r.TryGetComponent(out MeshFilter mesh) &&
                        mesh.sharedMesh != null && mesh.sharedMesh.vertexCount >= 3)
                    .Select(r => r.name).Take(4).ToArray();
                if (pose.Location == Place878.WildwoodExterior)
                {
                    foreach (var terrain in roots.SelectMany(root => root.GetComponentsInChildren<Terrain>()))
                    {
                        if (!terrain.isActiveAndEnabled || !terrain.drawHeightmap || terrain.terrainData == null ||
                            (camera.cullingMask & (1 << terrain.gameObject.layer)) == 0) continue;
                        var local = floor - terrain.transform.position;
                        var size = terrain.terrainData.size;
                        if (local.x < 0 || local.x > size.x || local.z < 0 || local.z > size.z) continue;
                        var at = new Vector3(floor.x, terrain.SampleHeight(floor) + terrain.transform.position.y, floor.z);
                        if (Mathf.Abs(at.y - floor.y) < 1f && GeometryUtility.TestPlanesAABB(planes, new Bounds(at, Vector3.one)))
                            surfaces = surfaces.Concat(new[] { terrain.name }).ToArray();
                    }
                }
                if (surfaces.Length == 0) faults.Add(label + " no nearby visible terrain or paving mesh");
                TestContext.WriteLine(label + " act=" + Game.Progression.EntryAct + " tick=" + Game.CurrentTick +
                    " pose=" + pose.Location + " hero=" + hero.position.ToString("F3") + " camera=" +
                    camera.transform.position.ToString("F3") + " fade=" + fade.color.a + " surfaces=" + string.Join(",", surfaces));
            }
            finally
            {
                camera.targetTexture = previous;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(pixels);
            }
        }
        // Isolate a real passive-art bind from the live courtyard. An eligible
        // sibling must not make a hidden child's geometry walkable.
        [UnityTest, Timeout(300000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878CourtBendBindsOnlyVisibleMeshSources()
        {
            _runtime.enabled = false;
            yield return ArriveAtCourt();
            _runtime.enabled = true;
            yield return null;
            _runtime.enabled = false;
            const System.Reflection.BindingFlags flags =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var field = typeof(ArenaRuntime).GetField("_gateBend", flags);
            var load = typeof(ArenaRuntime).GetMethod("LoadCourtBend", flags);
            Assert.IsNotNull(field);
            Assert.IsNotNull(load);
            var original = (Transform)field.GetValue(_runtime);
            Assert.IsNotNull(original);
            var source = original.GetComponentsInChildren<MeshRenderer>().First(r =>
                r.enabled && r.sharedMaterial != null && r.GetComponent<MeshFilter>()?.sharedMesh != null);
            var mesh = source.GetComponent<MeshFilter>().sharedMesh;
            var frame = new GameObject("Court binding check").transform;
            var lawn = new GameObject("Court sources").transform;
            try
            {
                var piece = new GameObject("Pilgerweg_Probe").transform;
                piece.SetParent(lawn, false);
                MeshRenderer Add(string label, float x)
                {
                    var item = new GameObject(label);
                    item.transform.SetParent(piece, false);
                    item.transform.localPosition = new Vector3(x, 0, 0);
                    item.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = item.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials = source.sharedMaterials;
                    return renderer;
                }
                Add("Drawn", 0f);
                Add("Inactive", 2f).gameObject.SetActive(false);
                Add("Empty", 4f).sharedMaterials = Array.Empty<Material>();
                Add("Shadows", 6f).shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                Add("Disabled", 8f).enabled = false;
                load.Invoke(_runtime, new object[] { frame, lawn });
                var surfaces = frame.GetComponentsInChildren<MeshCollider>();
                var visible = frame.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "Drawn");
                TestContext.WriteLine("BEND878 sources " + string.Join(", ", surfaces.Select(c => c.transform.position.x)));
                Assert.AreEqual(1, surfaces.Length, "Hidden or untextured art acquired independent collision");
                Assert.AreSame(mesh, surfaces[0].sharedMesh);
                Assert.AreEqual(visible.transform.localToWorldMatrix, surfaces[0].transform.localToWorldMatrix);
                Assert.AreEqual(29, surfaces[0].gameObject.layer);
            }
            finally
            {
                field.SetValue(_runtime, original);
                frame.gameObject.SetActive(false);
                lawn.gameObject.SetActive(false);
                Object.Destroy(frame.gameObject);
                Object.Destroy(lawn.gameObject);
            }
        }

        // The arrival close-ups show the speaker. Keep the contact and the
        // paused tick throughout, then recheck that exact contact in view.
        // The separate speaker pixel test also checks for wall occlusion.
        sealed class ArrivalCoverage878
        {
            Collider support;
            MeshRenderer floor;
            Vector3 position;
            ulong paused;
            int lastLine = -1;
            public int Lines => lastLine + 1;
            public int BehindCamera;
            public bool AwaitingReturn { get; private set; }
            public bool Returned { get; private set; }

            public bool Observe(EntryJourneyRuntimeTests owner, Camera camera, bool story,
                Collider collider, MeshRenderer face, Vector3 feet)
            {
                if (Returned) return false;
                if (!AwaitingReturn)
                {
                    if (!story || collider == null || face == null) return false;
                    support = collider;
                    floor = face;
                    position = feet;
                    paused = owner.Game.CurrentTick;
                    AwaitingReturn = true;
                }
                if (support == null || floor == null || support != collider || floor != face ||
                    (position - feet).sqrMagnitude > .000001f) return false;

                var runtime = owner._runtime;
                if (!story)
                {
                    if (runtime.SceneOpen || owner.Game.ArrivalScenePending ||
                        Lines != ArrivalScene.Lines.Length) return false;
                    Returned = true;
                    AwaitingReturn = false;
                    return true;
                }
                int index = runtime.SceneLineIndex;
                if (!owner.Game.IsVillage || !owner.Game.ArrivalScenePending ||
                    owner.Game.CurrentTick != paused || index < 0 || index >= ArrivalScene.Lines.Length ||
                    index < lastLine || index > lastLine + 1) return false;

                int speaker = ArrivalScene.Lines[index].SpeakerId;
                var actors = (Dictionary<int, Transform>)owner.WorldRuntimeField("_npcVisuals");
                if (!actors.TryGetValue(speaker, out var actor) || actor == null ||
                    !actor.gameObject.activeInHierarchy || actor.gameObject.scene != camera.gameObject.scene)
                    return false;
                var label = (Text)owner.WorldRuntimeField("_sceneSpeaker");
                string expected = speaker == 0 ? "Ilyan" : speaker == 1 ? "Mara" : "Dorn";
                if (label == null || !label.isActiveAndEnabled || label.text != expected) return false;
                var rig = actor.GetComponentsInChildren<Animator>()
                    .FirstOrDefault(a => a.avatar != null && a.avatar.isValid && a.isHuman);
                var head = rig != null ? rig.GetBoneTransform(HumanBodyBones.Head) : null;
                var view = camera.WorldToViewportPoint(head != null ? head.position : actor.position + Vector3.up * .55f);
                if (!(view.z > camera.nearClipPlane && view.z <= camera.farClipPlane &&
                    view.x >= .1f && view.x <= .9f && view.y >= .32f && view.y <= .83f)) return false;
                if (!actor.GetComponentsInChildren<SkinnedMeshRenderer>().Any(r => r.enabled && r.isVisible &&
                    !r.forceRenderingOff && r.sharedMesh != null && r.sharedMaterial != null &&
                    r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly &&
                    (camera.cullingMask & (1 << r.gameObject.layer)) != 0)) return false;
                lastLine = index;
                return true;
            }
        }

        // A separate collider is not proof that its source was drawn. Cache
        // the possible owners, never the result of a submission or a surface height.
        sealed class ExteriorGround878
        {
            readonly Dictionary<Collider, MeshFilter[]> owners = new Dictionary<Collider, MeshFilter[]>();

            // The pinned Editor uses these same native selectors for its LOD inspector.
            const System.Reflection.BindingFlags SelectorFlags =
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            static readonly System.Reflection.MethodInfo MeshLevel =
                typeof(UnityEditor.LODUtility).GetMethod("CalculateMeshLOD", SelectorFlags);
            static readonly System.Reflection.MethodInfo GroupLevel =
                typeof(UnityEditor.LODUtility).GetMethod("CalculateVisualizationData", SelectorFlags);
            public (MeshRenderer renderer, int lod, int submesh, int index, Vector3 normal) LastTriangle { get; private set; }

            static bool SelectedByGroup(Camera camera, MeshRenderer renderer)
            {
                var group = renderer.GetComponentInParent<LODGroup>();
                if (!group || !group.enabled) return true;
                var levels = group.GetLODs();
                if (!levels.Any(l => Array.IndexOf(l.renderers, renderer) >= 0)) return true;
                var info = GroupLevel.Invoke(null, new object[] { camera, group, -1 });
                int selected = (int)info.GetType().GetField("activeLODLevel").GetValue(info);
                return selected >= 0 && selected < levels.Length &&
                    Array.IndexOf(levels[selected].renderers, renderer) >= 0;
            }

            static bool Aligned(Transform visual, Transform collider)
            {
                var a = visual.localToWorldMatrix;
                var b = collider.localToWorldMatrix;
                for (int i = 0; i < 16; i++)
                    if (!(Mathf.Abs(a[i] - b[i]) <= .0001f)) return false;
                return true;
            }

            MeshFilter[] Sources(Collider collider)
            {
                if (owners.TryGetValue(collider, out var found) && found.Length > 0 &&
                    Array.TrueForAll(found, filter => filter != null)) return found;
                if (collider is MeshCollider mesh && mesh.sharedMesh != null)
                {
                    if (collider.TryGetComponent(out MeshFilter direct))
                        found = new[] { direct };
                    else
                        found = collider.gameObject.scene.GetRootGameObjects()
                            .SelectMany(root => root.GetComponentsInChildren<MeshFilter>())
                            .Where(f => f.sharedMesh == mesh.sharedMesh && Aligned(f.transform, collider.transform))
                            .ToArray();
                }
                else if (collider is BoxCollider && collider.name == "Pilgerweg_Unterbau" &&
                         collider.transform.parent != null && collider.transform.parent.name == "Pilgerweg_Schiefer")
                {
                    // The box supports the rough stone above it. The box's own
                    // rendered sides and the hidden foundation cannot certify the slate.
                    found = collider.transform.parent.GetComponentsInChildren<MeshFilter>()
                        .Where(f => !f.transform.IsChildOf(collider.transform)).ToArray();
                }
                else found = Array.Empty<MeshFilter>();
                owners[collider] = found;
                return found;
            }

            public bool Supports(Camera camera, RaycastHit hit, Vector3 feet, out MeshRenderer face)
            {
                face = null;
                var screen = camera.WorldToViewportPoint(feet);
                if (!(screen.z >= camera.nearClipPlane && screen.z <= camera.farClipPlane &&
                    screen.x >= 0f && screen.x <= 1f && screen.y >= 0f && screen.y <= 1f)) return false;
                return Match(camera, hit, feet, true, out face);
            }

            public bool HasSurface(Camera camera, RaycastHit hit, Vector3 feet, out MeshRenderer face)
                => Match(camera, hit, feet, false, out face);

            bool Match(Camera camera, RaycastHit hit, Vector3 feet, bool requireVisible, out MeshRenderer face)
            {
                face = null;
                LastTriangle = default;
                var collider = hit.collider;
                if (collider == null || collider.gameObject.scene != camera.gameObject.scene ||
                    !(hit.normal.y > 0f) || !(Mathf.Abs(hit.point.y - feet.y) <= .075f)) return false;
                // A sampled terrain height alone cannot identify a submitted triangle.
                // Unknown support kinds fall through to the missing-coverage counter.
                foreach (var f in Sources(collider))
                {
                    if (f == null || f.sharedMesh == null || !f.TryGetComponent(out MeshRenderer r) ||
                        !r.gameObject.activeInHierarchy || !r.enabled || r.forceRenderingOff ||
                        (requireVisible && !r.isVisible) || r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly ||
                        (camera.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
                    if (collider is MeshCollider mc && (f.sharedMesh != mc.sharedMesh ||
                        !Aligned(f.transform, mc.transform))) continue;
                    if (collider is BoxCollider && (!f.transform.IsChildOf(collider.transform.parent) ||
                        f.transform.IsChildOf(collider.transform))) continue;
                    if (!SelectedByGroup(camera, r)) continue;
                    int level = r.forceMeshLod;
                    if (level < 0)
                        level = f.sharedMesh.lodCount <= 1 ? 0 : (ushort)MeshLevel.Invoke(null, new object[] { camera, r });
                    if (level >= Math.Max(1, f.sharedMesh.lodCount)) continue;
                    float top = CourtLandingSurface878(f, feet, level, r.sharedMaterials, out var triangle);
                    if (triangle.submesh < 0 || !(triangle.normal.y > 0f) ||
                        !(Mathf.Abs(feet.y - top) <= .075f && Mathf.Abs(hit.point.y - top) <= .075f)) continue;
                    LastTriangle = (r, level, triangle.submesh, triangle.index, triangle.normal);
                    face = r;
                    return true;
                }
                return false;
            }
        }

        [UnityTest, Timeout(300000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878HiddenCourtSurfaceCannotCertifyContact()
        {
            _runtime.enabled = false;
            yield return ArriveAtCourt();
            var camera = (Camera)WorldRuntimeField("_camera");
            var hero = (Transform)WorldRuntimeField("_hero");
            var prior = camera.targetTexture;
            var target = RenderTexture.GetTemporary(320, 200, 24);
            var proof = new ExteriorGround878();
            var player = new JourneyPlayer(() => _runtime, 120);
            var input = PlayerDevice.Scripted;
            var size = ArenaRuntime.HudScreenOverride;
            try
            {
                PlayerDevice.Scripted = player.Phone;
                ArenaRuntime.HudScreenOverride = new Vector2(1280, 800);
                UseFrameClock(PlayerRunFrame);
                camera.targetTexture = target;
                _runtime.enabled = true;
                yield return player.Frame();
                for (int i = 0; i < 20 && (float)WorldRuntimeField("_regionFade") > 0f; i++)
                    yield return player.Frame();
                Assert.AreEqual(0f, (float)WorldRuntimeField("_regionFade"));
                yield return player.Frame();
                Assert.AreSame(hero, WorldRuntimeField("_hero"));
                Assert.AreEqual(CourtLayout.SpawnXmm, Game.PlayerXmm);
                Assert.AreEqual(CourtLayout.SpawnZmm, Game.PlayerZmm);
                var feet = hero.position - Vector3.up * 1.05f;
                var ray = new Ray(hero.position + Vector3.up * .5f, Vector3.down);
                camera.Render();
                Assert.IsTrue(Physics.Raycast(ray, out var hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
                TestContext.WriteLine($"CHECK878 foot={feet:F4} hit={hit.collider.name} pos={hit.point:F4} normal={hit.normal:F3}");
                Assert.IsTrue(proof.Supports(camera, hit, feet, out var face), $"No visible court surface at {feet}");
                Assert.IsNotNull(face);
                var triangle = proof.LastTriangle;
                Assert.AreSame(face, triangle.renderer);
                Assert.GreaterOrEqual(triangle.index, 0);
                Assert.Greater(triangle.normal.y, 0f);
                TestContext.WriteLine($"Visible support {face.name}, LOD {triangle.lod}, submesh {triangle.submesh}, " +
                    $"triangle {triangle.index}, world normal {triangle.normal:F4}");
                try
                {
                    face.enabled = false;
                    camera.Render();
                    Assert.IsTrue(Physics.Raycast(ray, out var hidden, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
                    Assert.AreSame(hit.collider, hidden.collider);
                    Assert.IsFalse(proof.Supports(camera, hidden, feet, out _), "A collider alone certified hidden art");
                    Assert.IsFalse(proof.HasSurface(camera, hidden, feet, out _), "A hidden renderer cannot anchor dialogue");
                }
                finally { face.enabled = true; }
                camera.Render();
                Assert.IsTrue(proof.Supports(camera, hit, feet, out var restored));
                Assert.AreSame(face, restored);
                TestContext.WriteLine($"CHECK878 verified {face.name}, hidden with collider intact, restored");

                // Rebuild the visual component on the real surface. The collider and
                // the proof instance outlive the source, as on a return to the court.
                var oldFilter = face.GetComponent<MeshFilter>();
                var drawnMesh = oldFilter.sharedMesh;
                Object.DestroyImmediate(oldFilter);
                Assert.IsFalse(proof.HasSurface(camera, hit, feet, out _));
                face.gameObject.AddComponent<MeshFilter>().sharedMesh = drawnMesh;
                camera.Render();
                Assert.IsTrue(Physics.Raycast(ray, out var rebuilt, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
                Assert.AreSame(hit.collider, rebuilt.collider);
                Assert.IsTrue(proof.Supports(camera, rebuilt, feet, out var rebuiltFace), "Rebuilt floor lost its support");
                Assert.AreSame(face, rebuiltFace);

            }
            finally
            {
                _runtime.enabled = false;
                player.Phone.LiftAll();
                PlayerDevice.Scripted = input;
                ArenaRuntime.HudScreenOverride = size;
                camera.targetTexture = prior;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        // Crypt exit, real initial input and camera. Keep the visual and physics
        // samples separate. Neither an AABB nor a collider is a rendered triangle.
        [UnityTest, Timeout(300000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878FirstCourtStepsMeetTheDrawnFloorAndCollision()
        {
            _runtime.enabled = false;
            yield return ArriveAtCourt();
            var camera = (Camera)WorldRuntimeField("_camera");
            var hero = (Transform)WorldRuntimeField("_hero");
            var player = new JourneyPlayer(() => _runtime, 8000);
            var prior = PlayerDevice.Scripted;
            var size = ArenaRuntime.HudScreenOverride;
            var oldTarget = camera.targetTexture;
            var target = RenderTexture.GetTemporary(320, 200, 24);
            var scene = SceneManager.GetActiveScene();
            var faults = new List<string>();
            int samples = 0, missing = 0, unsupported = 0, last = -1;
            var positions = new List<Vector3>();

            void Observe(Camera submitted)
            {
                if (submitted != camera || submitted.targetTexture != target || last == Time.frameCount) return;
                last = Time.frameCount;
                try
                {
                    if ((float)WorldRuntimeField("_regionFade") > 0f) return;
                    var foot = hero.position - Vector3.up * 1.05f;
                    var plane = submitted.WorldToViewportPoint(foot);
                    if (plane.z < submitted.nearClipPlane || plane.x < 0 || plane.x > 1 || plane.y < 0 || plane.y > 1)
                        faults.Add("Landing outside gameplay camera " + plane);
                    var crown = submitted.WorldToViewportPoint(hero.position + Vector3.up * 1.05f);
                    if (crown.z <= submitted.nearClipPlane || crown.x < 0 || crown.x > 1 || crown.y < 0 || crown.y > .95f || plane.y < .05f)
                        faults.Add("Landing lost head or foot margin " + crown + " / " + plane);
                    positions.Add(foot);
                    if (!Game.InCourt || SceneManager.GetActiveScene() != scene ||
                        !ReferenceEquals(hero, WorldRuntimeField("_hero")))
                        faults.Add("Court, hero or scene replaced");
                    // Identical ray origin, mask and trigger policy to TraceCamera.
                    bool hit = Physics.Raycast(hero.position + Vector3.up * .5f, Vector3.down, out var support,
                        4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    float ground = hit ? support.point.y : float.NaN;
                    if (hit && (!(support.collider is MeshCollider) || support.collider.gameObject.layer != 29))
                        faults.Add("Unexpected support " + support.collider);
                    if (!hit || Mathf.Abs(ground - foot.y) > .003f) missing++;
                    float top = float.NegativeInfinity;
                    string surface = "";
                    foreach (var root in scene.GetRootGameObjects())
                    foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
                    {
                        if (!renderer.enabled || renderer.forceRenderingOff || !renderer.isVisible ||
                            renderer.sharedMaterial == null || (submitted.cullingMask & (1 << renderer.gameObject.layer)) == 0)
                            continue;
                        var bounds = renderer.bounds;
                        if (foot.x < bounds.min.x - .0001f || foot.x > bounds.max.x + .0001f ||
                            foot.z < bounds.min.z - .0001f || foot.z > bounds.max.z + .0001f ||
                            bounds.max.y < foot.y - .5f || bounds.min.y > foot.y + .5f) continue;
                        var ancestor = renderer.transform;
                        while (ancestor != null && ancestor.name != "Art_EntryCourtWorld") ancestor = ancestor.parent;
                        if (ancestor == null || !renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null) continue;
                        float height = CourtLandingSurface878(filter, foot);
                        if (height > top) { top = height; surface = renderer.name; }
                    }
                    if (float.IsNegativeInfinity(top) || Mathf.Abs(top - foot.y) > .075f) unsupported++;
                    if (hit && Mathf.Abs(ground - top) > .003f)
                        faults.Add($"Collision disagrees with visible triangles by {ground - top} m at {foot}");
                    TestContext.WriteLine($"COURT878 frame={last} y={plane.y:F3}/{crown.y:F3} foot={foot:F4} physics={ground:F4} mesh={surface} top={top:F4}");
                    samples++;
                }
                catch (Exception ex) { faults.Add(ex.ToString()); }
            }
            void Rendered(UnityEngine.Rendering.ScriptableRenderContext context, Camera actual) => Observe(actual);
            try
            {
                PlayerDevice.Scripted = player.Phone;
                ArenaRuntime.HudScreenOverride = new Vector2(1280, 800);
                UseFrameClock(PlayerRunFrame);
                camera.targetTexture = target;
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += Rendered;
                Camera.onPostRender += Observe;
                _runtime.enabled = true;
                yield return player.Frame();
                for (int i = 0; i < 20 && (float)WorldRuntimeField("_regionFade") > 0f; i++)
                    yield return player.Frame();
                Assert.AreEqual(0f, (float)WorldRuntimeField("_regionFade"));
                yield return player.Frame();
                Assert.AreEqual(CourtLayout.SpawnXmm, Game.PlayerXmm);
                Assert.AreEqual(CourtLayout.SpawnZmm, Game.PlayerZmm);
                var rig = (ArenaCameraRig)WorldRuntimeField("_cameraRig");
                for (int i = 0; i < 7; i++)
                {
                    float yaw = rig.Yaw * Mathf.Deg2Rad;
                    player.Phone.Stick(player.Layout, new Vector2(-Mathf.Sin(yaw), Mathf.Cos(yaw)));
                    player.Phone.Commit();
                    Assert.AreEqual(1, player.Phone.TouchCount);
                    yield return null;
                }
                player.Phone.LiftAll();
                yield return player.Frame();
                Assert.IsEmpty(faults, string.Join("\n", faults));
                Assert.GreaterOrEqual(samples, 8, "Actual camera submissions");
                Assert.Greater(Vector3.Distance(positions[0], positions[positions.Count - 1]), 2f, "Held stick must move the actor");
                Assert.IsTrue(Game.InCourt);
                Assert.AreEqual(0, player.Deaths);
                Assert.IsTrue(unsupported == 0 && missing == 0,
                    $"First court steps: {unsupported}/{samples} lacking visible support, {missing}/{samples} missing collision within 3 mm");
            }
            finally
            {
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= Rendered;
                Camera.onPostRender -= Observe;
                player.Phone.LiftAll();
                _runtime.enabled = false;
                camera.targetTexture = oldTarget;
                RenderTexture.ReleaseTemporary(target);
                PlayerDevice.Scripted = prior;
                ArenaRuntime.HudScreenOverride = size;
            }
        }

        // Samples from the first failed graphics run of the through journey.
        // Query the actual art at both sides without moving any gameplay object.
        [UnityTest, Timeout(300000), Category("PrivateArt")]
        public IEnumerator Issue878CourtWalkingFacesAreReadyBeforeTheGate()
        {
            _runtime.enabled = false;
            yield return ArriveAtCourt();
            Assert.IsTrue(Game.InCourt);
            _runtime.enabled = true;
            yield return null;
            yield return null;
            CheckRouteFaces878(true);
        }

        [UnityTest, Timeout(300000), Category("PrivateArt")]
        public IEnumerator Issue878VillageWalkingFacesAreReadyOnTheEastRoad()
        {
            _runtime.enabled = false;
            ArrangeCryptKill();
            CollectCryptLoot();
            MoveStory(0, 24000);
            TravelStoryWithArrivalScene();
            Assert.IsTrue(Game.IsVillage);
            _runtime.enabled = true;
            yield return null;
            yield return null;
            CheckRouteFaces878(false);
        }

        void CheckRouteFaces878(bool court)
        {
            // Historical Y only identifies the failing ray. Compare the actual
            // current projection too, since the old Y includes the error itself.
            var project = typeof(ArenaRuntime).GetMethod("HeroFloor",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(project);
            var points = new (int frame, float x, float y, float z)[]
            {
                (177, -12.328f, 0.1832f, -48.736f),
                (178, -11.723f, 0.203f, -48.867f),
                (179, -11.125f, 0.203f, -49.028f),
                (181, -9.919f, 0.203f, -49.308f),
                (183, -8.713f, 0.203f, -49.588f),
                (184, -8.11f, 0.201f, -49.727f),
                (190, -8.09f, 0.198f, -49.671f),
                (191, -7.481f, 0.203f, -49.782f),
                (192, -6.862f, 0.0807f, -49.792f),
                (243, 0f, 0.178f, -26.4f),
                (244, 0f, 0.178f, -25.78f),
                (246, 0f, 0.178f, -24.54f),
                (248, 0f, 0.178f, -23.3f),
                (321, 0f, 0.1782f, -23f),
                (331, 0.825f, 0.1782f, -21.336f),
                (341, 2.538f, 0.1577f, -15.392f),
                (351, 3.126f, 0.1577f, -12.984f),
                (371, 4.148f, 0f, -12.142f),
                (381, 7.748f, 0f, -7.108f),
                (391, 10.143f, 0f, -1.397f),
                (401, 10.6f, 0f, -0.246f),
                (411, 10.911f, 0f, 0.876f),
                (421, 15.192f, 0f, 1.492f),
                (425, 17.672f, 0f, 1.492f),
                (1020, 18.292f, 0f, 1.492f),
                (1032, 18.37f, 0f, -0.984f),
                (1040, 18.475f, 0f, -5.936f),
                (1052, 12.829f, 0f, -10.305f),
                (1062, 10.625f, 0f, -11.436f),
                (1071, 8.843f, 0f, -11.768f),
                (1080, 4.965f, 0f, -15.644f),
                (1091, 1.332f, 0.1782f, -21.372f),
                (1101, 0f, 0.178f, -25.442f),
                (1102, 0f, 0.178f, -26.062f),
                (1103, 0f, 0.178f, -26.4f)
            };
            var camera = (Camera)WorldRuntimeField("_camera");
            var floors = new List<MeshRenderer>();
            foreach (var root in _scene.GetRootGameObjects())
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
                if (r.enabled && !r.forceRenderingOff && r.sharedMaterial != null &&
                    (camera.cullingMask & (1 << r.gameObject.layer)) != 0) floors.Add(r);
            int bad = 0, count = 0, historicalGaps = 0;
            foreach (var p in points)
            {
                if ((p.frame < 200) != court) continue;
                count++;
                var point = new Vector3(p.x, p.y, p.z);
                bool hit = Physics.Raycast(point + Vector3.up * 1.55f, Vector3.down,
                    out var ground, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                string collision = hit ? ground.collider.name : "missing";
                float surface = hit ? ground.point.y : float.NaN;
                float top = float.NegativeInfinity;
                string summary = "";
                foreach (var renderer in floors)
                {
                    var b = renderer.bounds;
                    if (p.x < b.min.x - .0001f || p.x > b.max.x + .0001f ||
                        p.z < b.min.z - .0001f || p.z > b.max.z + .0001f ||
                        b.max.y < p.y - .65f || b.min.y > p.y + .5f ||
                        !renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null) continue;
                    float height = CourtLandingSurface878(filter, point);
                    if (float.IsNegativeInfinity(height)) continue;
                    top = Mathf.Max(top, height);
                    var parent = renderer.transform.parent;
                    summary += $" {parent?.name}/{renderer.name}@{height:F4}";
                }
                float x = court ? OpenWorldPilotPilgrimWalk.CourtOriginZmm * .001f - p.z : p.x;
                float z = court ? p.x - OpenWorldPilotPilgrimWalk.CourtOriginXmm * .001f : p.z;
                float foot = (float)project.Invoke(_runtime, new object[] { x, z });
                if (court) foot += OpenWorldPilotProjection.CourtOffsetYmm * .001f;
                TestContext.WriteLine($"FLOOR878 {p.frame} y={p.y:F4} foot={foot:F4} hit={collision}@{surface:F4} top={top:F4}{summary}");
                if (!hit || float.IsNegativeInfinity(top) || Mathf.Abs(surface - top) > .075f ||
                    Mathf.Abs(surface - p.y) > .075f) historicalGaps++;
                if (!hit || !(Mathf.Abs(surface - top) <= .075f) ||
                    !(Mathf.Abs(foot - surface) <= .075f) || !(Mathf.Abs(foot - top) <= .075f)) bad++;
            }
            TestContext.WriteLine($"SAMPLES878 court={court} originalGaps={historicalGaps} currentGaps={bad}");
            Assert.AreEqual(court ? 9 : 26, count);
            Assert.Greater(count, 0);
            Assert.Zero(bad, "Missing contact, wrong height or no drawn ground along the captured route");
        }

        static float CourtLandingSurface878(MeshFilter filter, Vector3 point,
            int level = -1, Material[] materials = null)
            => CourtLandingSurface878(filter, point, level, materials, out _);

        static float CourtLandingSurface878(MeshFilter filter, Vector3 point, int level, Material[] materials,
            out (int submesh, int index, Vector3 normal) triangle)
        {
            triangle = (-1, -1, Vector3.zero);
            var mesh = filter.sharedMesh;
            using var all = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh);
            var data = all[0];
            using var vertices = new Unity.Collections.NativeArray<Vector3>(data.vertexCount, Unity.Collections.Allocator.Temp);
            data.GetVertices(vertices);
            var space = filter.transform.localToWorldMatrix;
            float top = float.NegativeInfinity;
            for (int sub = 0; sub < data.subMeshCount; sub++)
            {
                var desc = data.GetSubMesh(sub);
                if (desc.topology != MeshTopology.Triangles) continue;
                if (materials != null && (sub >= materials.Length || materials[sub] == null ||
                    materials[sub].shader == null || !materials[sub].shader.isSupported)) continue;
                bool explicitLevel = level >= 0 && mesh.lodCount > 1;
                int count = explicitLevel ? checked((int)mesh.GetIndexCount(sub, level)) : desc.indexCount;
                using var indices = new Unity.Collections.NativeArray<int>(count, Unity.Collections.Allocator.Temp);
                if (explicitLevel) data.GetIndices(indices, sub, level, true);
                else data.GetIndices(indices, sub, true);
                for (int i = 0; i + 2 < indices.Length; i += 3)
                {
                    var a = space.MultiplyPoint3x4(vertices[indices[i]]);
                    var u = space.MultiplyPoint3x4(vertices[indices[i+1]]) - a;
                    var v = space.MultiplyPoint3x4(vertices[indices[i+2]]) - a;
                    var d = point - a;
                    float det = u.x * v.z - u.z * v.x;
                    if (det >= -1e-9f) continue;
                    float x = (d.x * v.z - d.z * v.x) / det;
                    float z = (u.x * d.z - u.z * d.x) / det;
                    if (x < -1e-5f || z < -1e-5f || x + z > 1.00001f) continue;
                    float y = a.y + x * u.y + z * v.y;
                    if (y <= point.y + .5f && y > top)
                    {
                        top = y;
                        triangle = (sub, i / 3, Vector3.Cross(u, v).normalized);
                    }
                }
            }
            return top;
        }

        // Reach the door through Core movement, then follow the real held
        // stick through the trigger, turn and arrival in the same scene.
        [UnityTest, Timeout(600000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878CourtGateDoesNotSkipADisplayedStride()
        {
            _runtime.enabled = false;
            yield return ArriveAtCourt();
            Assert.IsTrue(WalkCourt(CourtLayout.ExitXmm, CourtLayout.ExitZmm, 4600));
            Assert.IsFalse(Game.Progression.PilgrimWalk.HasValue);
            var camera = (Camera)WorldRuntimeField("_camera");
            var hero = (Transform)WorldRuntimeField("_hero");
            var original = Game;
            var input = PlayerDevice.Scripted;
            var screen = ArenaRuntime.HudScreenOverride;
            var oldTarget = camera.targetTexture;
            var target = RenderTexture.GetTemporary(320, 200, 24);
            var player = new JourneyPlayer(() => _runtime, 900);
            int last = -1, before = 0, onPath = 0, after = 0, began = 0, held = 0;
            Vector2 previous = default, authority = default;
            bool walking = false;
            float peak = 0f, maxGap = 0f;
            var faults = new List<string>();

            void Render(Camera actual)
            {
                if (actual != camera || actual.targetTexture != target || last == Time.frameCount) return;
                try
                {
                    if (SceneManager.GetActiveScene() != _scene || !ReferenceEquals(hero, WorldRuntimeField("_hero")) ||
                        (float)WorldRuntimeField("_regionFade") != 0f) faults.Add("Exterior identity, hero or fade changed");
                    var pose = OpenWorldPilotProjection.Capture(Game);
                    if (!pose.HasWorldPose) faults.Add("Missing exterior pose");
                    var shown = new Vector2(hero.position.x, hero.position.z);
                    var current = new Vector2(pose.WorldXmm, pose.WorldZmm) * .001f;
                    var gap = Vector2.Distance(shown, current);
                    bool path = Game.Progression.PilgrimWalk.HasValue;
                    if (path)
                    {
                        if (!walking) began++;
                        onPath++;
                        if (player.Phone.TouchCount > 0) held++;
                    }
                    else if (ReferenceEquals(Game, original)) before++;
                    else after++;
                    if (last != -1)
                    {
                        float projected = Vector2.Distance(previous, shown);
                        float step = Vector2.Distance(authority, current);
                        float limit = ArenaSimulation.PlayerSpeedMmPerTick * Game.Progression.MoveSpeedBp / 10000 * .001f;
                        peak = Mathf.Max(peak, projected);
                        maxGap = Mathf.Max(maxGap, gap);
                        string record = $"PACE878 frame={Time.frameCount} walk={path} core={step:F4} shown={projected:F4} gap={gap:F4} limit={limit:F4}";
                        if (path != walking || onPath <= 2 || projected > limit + .001f) TestContext.WriteLine(record);
                        if (Time.frameCount != last + 1 || projected > limit + .001f ||
                            step > limit + .001f || gap > limit + .001f) faults.Add(record);
                    }
                    previous = shown; authority = current; last = Time.frameCount; walking = path;
                }
                catch (Exception ex) { faults.Add(ex.ToString()); }
            }
            void Submitted(UnityEngine.Rendering.ScriptableRenderContext context, Camera actual) => Render(actual);
            try
            {
                PlayerDevice.Scripted = player.Phone;
                ArenaRuntime.HudScreenOverride = new Vector2(1280, 800);
                UseFrameClock(PlayerRunFrame);
                camera.targetTexture = target;
                _runtime.enabled = true;
                for (int i = 0; i < 12; i++) yield return player.Frame();
                Assert.AreEqual(0f, (float)WorldRuntimeField("_regionFade"));
                Assert.AreEqual(100, ArenaSimulation.TickMs);
                Assert.AreSame(original, Game);
                Assert.IsTrue(Game.InCourt);
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += Submitted;
                Camera.onPostRender += Render;
                yield return player.Frame();
                yield return player.Travel("Glockenhof to Aschengrenze", CourtLayout.ExitXmm, CourtLayout.ExitZmm, 2);
                yield return player.Frame();
                yield return player.Frame();
                TestContext.WriteLine($"PACE878 before={before} path={onPath} after={after} held={held} peak={peak:F4} maxGap={maxGap:F4}");
                Assert.AreEqual(1, began);
                Assert.Greater(before, 2);
                Assert.Greater(onPath, 20);
                Assert.Greater(held, 20);
                Assert.Greater(after, 0);
                Assert.AreEqual(0, player.Deaths);
                Assert.IsTrue(Game.IsVillage);
                Assert.IsFalse((bool)WorldRuntimeField("_storageFault"));
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), NativeJourneyMaps, out var saved));
                Assert.AreEqual(2, saved.EntryAct);
                Assert.IsFalse(saved.PilgrimWalk.HasValue);
                Assert.IsEmpty(faults, string.Join("\n", faults));
            }
            finally
            {
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= Submitted;
                Camera.onPostRender -= Render;
                _runtime.enabled = false;
                player.Phone.LiftAll();
                camera.targetTexture = oldTarget;
                RenderTexture.ReleaseTemporary(target);
                PlayerDevice.Scripted = input;
                ArenaRuntime.HudScreenOverride = screen;
            }
        }

    }
}
#endif
