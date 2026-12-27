#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.IO;
using System.Globalization;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Space = AreArpg.Core.OpenWorldPilotProjection.Space;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest, Timeout(120000)]
        public IEnumerator Issue877ForestArrivalShowsOnlyAvailableExitsAfterReload()
        {
            // Load an original station checkpoint without a previously walked spoke.
            InstallJourneyStationFixture();
            typeof(ArenaRuntime).GetMethod("SaveCharacter", Flags, null, Type.EmptyTypes, null).Invoke(_runtime, null);
            yield return ReloadEntryCheckpoint();
            yield return null;
            Assert.IsTrue(Game.InAschenzoll && Game.Progression.Freight.Reported);
            Assert.IsFalse(Game.Progression.PilotNorthVisit.HasValue);
            Assert.IsFalse(Game.CanStand(-14500, -4000));
            Assert.IsNull(GameObject.Find("Fjord_Westweg"));
            Assert.IsNull(GameObject.Find("Woodland_Sign_Waldweg jenseits von Aschenzoll"));
            Assert.IsNotNull(GameObject.Find("Woodland_Sign_Zurück zum Wald"));
            var rock = GameObject.Find("OpenWorld hub rock separation");
            Assert.IsNotNull(rock, "The closed pier must have a visible natural boundary");
            var meshes = rock.GetComponentsInChildren<Renderer>();
            Assert.IsNotEmpty(meshes);
            foreach (var mesh in meshes) Assert.LessOrEqual(mesh.bounds.max.x, -13.9f);
            MoveStory(0, 18000);
            Assert.AreEqual(0, Game.JourneyPassage);
        }
    }

    public sealed partial class OpenWorldWalkThroughGateTests
    {
        void SlateFrame(string name, Space where)
        {
            Assert.IsFalse(Busy || Read<bool>("_storageFault") || Game.GameOver, name);
            Assert.AreEqual(where, OpenWorldPilotProjection.Capture(Game).Location, name);
            var camera = Read<Camera>("_camera");
            Assert.Less(Vector3.Distance(camera.transform.position, Read<Transform>("_hero").position), 85f);
            CheckHubImage878(name);
            var output = Environment.GetEnvironmentVariable("ARE_HUB_877_FRAMES");
            if (string.IsNullOrEmpty(output)) return;
            var target = camera.targetTexture;
            var previous = RenderTexture.active;
            var capture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                RenderTexture.active = target;
                capture.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                capture.Apply(false,false);
                File.WriteAllBytes(Path.Combine(output, name + ".png"), capture.EncodeToPNG());
                Debug.Log($"HUB877 {name} hp={Game.PlayerHealth} allocated={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()} sky={WorldSkyClock.CurrentLunarTicks(Game)}");
            }
            finally
            {
                RenderTexture.active = previous;
                UnityEngine.Object.Destroy(capture);
            }
        }

        // Fast-forward only idle ticks, using the same clock as normal movement.
        void WaitForSlateWindow(bool open)
        {
            Game.SetMoveInput(0,0);
            for (ulong i=0; i<=WorldSkyClock.TicksPerLunarCycle; i++)
            {
                bool allowed = OpenWorldPilotGates.BlackCityTimeAllowsTravel(WorldSkyClock.CurrentLunarTicks(Game),false);
                if (allowed == open) return;
                Game.Step();
            }
            Assert.Fail("No matching time window");
        }

        // This profile has reported the freight. The older lower-cliff fixture explicitly
        // requires the opposite state. Walk the same waypoints in batches, stopping before
        // the final join so that the live stick and runtime own the actual departure.
        IEnumerator ApproachSlate877(Vector2Int[] path)
        {
            runtime.ScriptMove((0,0));
            Assert.AreEqual(path[0].x, Land.Xmm);
            Assert.AreEqual(path[0].y, Land.Zmm);
            int steps = 0;
            long radius = ArenaSimulation.PlayerSpeedMmPerTick * Game.Progression.MoveSpeedBp / 20000 + 20;
            for (int i=1; i<path.Length-1; i++)
            {
                long best = long.MaxValue;
                int stale = 0;
                for (int n=0; ; n++)
                {
                    long dx = path[i].x-Land.Xmm, dz = path[i].y-Land.Zmm;
                    long d = dx*dx+dz*dz;
                    if (d <= radius*radius) break;
                    Assert.Less(n, 200, "Blocked on the way to the transfer site");
                    if (d < best) { best = d; stale = 0; } else stale++;
                    Assert.LessOrEqual(stale,30);
                    var dir = new Vector2(dx,dz).normalized;
                    float a = (stale%2==0 ? -1 : 1) * ((stale+1)/2) * 8f * Mathf.Deg2Rad;
                    float x = dir.x*Mathf.Cos(a) - dir.y*Mathf.Sin(a);
                    float z = dir.x*Mathf.Sin(a) + dir.y*Mathf.Cos(a);
                    Land.AdvanceSkyTick();
                    Land.Step(Mathf.RoundToInt(x*10000),Mathf.RoundToInt(z*10000),Game.Progression.MoveSpeedBp);
                    if (++steps%40==0) yield return null;
                    Assert.IsFalse(Game.GameOver || Busy || Read<bool>("_storageFault") || Game.Progression.PilotCliffVisit.HasValue);
                }
            }
            Assert.IsTrue(Game.Progression.Freight.Reported);
            Assert.AreEqual(SlateStage.Accepted, Game.Progression.SlateTrail);
            Assert.Greater(steps, 1000);
            runtime.ScriptMove(null);
            yield return null;
        }

        void CheckVessels877()
        {
            var point = OpenWorldPilotCliffPath.Pose(ArenaSimulation.SlateVesselMm, 0);
            var target = new Vector2(point.X, point.Z) * .001f;
            int vessels = 0;
            foreach (Transform host in Read<GameObject>("_slateSite").transform)
            {
                if (host.name != "Delivery vessel") continue;
                var renderers = host.GetComponentsInChildren<Renderer>();
                Assert.IsNotEmpty(renderers, "The jar needs a visible mesh");
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                var center = new Vector2(bounds.center.x, bounds.center.z);
                Assert.LessOrEqual(Vector2.Distance(center,target), 1.45f,
                    "The visible jar must be inside the inspection radius");
                Assert.Less(Mathf.Abs(bounds.min.y - host.position.y), .04f, "Jar rests on the road");
                vessels++;
            }
            Assert.AreEqual(2, vessels);
        }

        void CheckNoticeLanguage877()
        {
            bool old = UiText.English;
            try
            {
                string Notice(bool english)
                {
                    UiText.SetEnglish(english, false);
                    typeof(ArenaRuntime).GetMethod("RefreshResourceHud", Hidden).Invoke(runtime, new object[]{Layout});
                    return Read<Text>("_resourceCombatLabel").text;
                }
                var de = Notice(false);
                var en = Notice(true);
                Assert.IsNotEmpty(de);
                Assert.IsNotEmpty(en);
                Assert.AreNotEqual(de, en, "Notice must follow the selected language without replay");
                Assert.AreEqual(de, Notice(false));
            }
            finally { UiText.SetEnglish(old, false); }
        }

        void InspectSlate(SlateStage step)
        {
            Assert.AreEqual(step, Game.SlateAction);
            Assert.IsTrue(Read<RectTransform>("_slateRadar").gameObject.activeSelf);
            typeof(ArenaRuntime).GetMethod("PerformSlateAction", Hidden).Invoke(runtime, new object[]{step});
            Assert.AreEqual(step, Game.Progression.SlateTrail);
            CheckNoticeLanguage877();
            Assert.IsFalse(Read<bool>("_storageFault"));
        }

        [UnityTest, Timeout(1800000)]
        public IEnumerator Issue877AcceptedTransportReachesGuardAndReceptionAndWalksOutAfterClosure()
        {
            const string file = "Assets/Tests/PlayMode/OpenWorldImmergruenFixture/actual-unlocked-village.txt";
            var saved = AssetDatabase.LoadAssetAtPath<TextAsset>(file);
            Assert.IsNotNull(saved);
            PlayerPrefs.SetString(Key, saved.text);
            PlayerPrefs.Save();
            yield return Reopen();
            var maps = typeof(ArenaSimulation).GetField("_journeyMaps", Hidden);
            Assert.IsTrue(((JourneyMapCatalog)maps.GetValue(Game)).CentralHub, "Loaded play must enforce the hub");
            Assert.IsTrue(Game.Progression.Freight.Reported);
            // Persist only the starting quest history. All clues and both boundaries are played.
            var p = Game.Progression;
            p.SetSection("transport-alchemist-lead.v1","heard-at-curfew");
            p.SetSection("transport-alchemist-witness.v1","escape-accepted");
            p.SetSection("transport-alchemist-escort.v1","fissure-entered");
            p.SetSection("transport-alchemist-guest-right.v1","crescent");
            p.SetSection("transport-slate-trail.v1","accepted");
            var camera = Read<Camera>("_camera");
            var previous = camera.targetTexture;
            var target = RenderTexture.GetTemporary(480,300,24);
            try
            {
                camera.targetTexture = target;
                yield return ReachHubForest878();
                var rows = EastFixture878("east-route").text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
                var path = Array.ConvertAll(rows, row =>
                {
                    var v = row.Split('\t');
                    return new Vector2Int(int.Parse(v[0],CultureInfo.InvariantCulture),int.Parse(v[1],CultureInfo.InvariantCulture));
                });
                yield return ApproachSlate877(path);
                for (int i=0; i<80 && !Game.Progression.PilotCliffVisit.HasValue; i++)
                {
                    var gate = path[path.Length-1];
                    HubTouch878(new Vector2(gate.x-Land.Xmm,gate.y-Land.Zmm).normalized);
                    yield return null;
                }
                Assert.IsTrue(Game.Progression.PilotCliffVisit.HasValue);
                phone.LiftAll(); phone.Commit();
                runtime.ScriptMove((10000,0));
                foreach (var step in new[]{SlateStage.Tracks,SlateStage.Vessel,SlateStage.Letter})
                {
                    for (int i=0; i<30 && Game.SlateAction!=step; i++) yield return null;
                    Assert.IsNotNull(Read<GameObject>("_slateSite"));
                    SlateFrame(step.ToString(), Space.CliffApproach);
                    if (step == SlateStage.Vessel) CheckVessels877();
                    InspectSlate(step);
                }
                runtime.ScriptMove((0,0));
                // Traverse the long middle section in batches of real Core movement ticks.
                // Let the camera follow each approach for the final 16 m at one input per frame.
                for (int i=0; i<2600 && !Game.Progression.PilotCliffVisit.Value.AtWaitingPad; i++)
                {
                    var v = Game.Progression.PilotCliffVisit.Value;
                    if (v.LengthMm-v.DistanceMm <= 16000)
                    {
                        runtime.ScriptMove(v.Tangent);
                        yield return null;
                        continue;
                    }
                    Game.SetMoveInput(v.Tangent.X,v.Tangent.Z);
                    Game.Step();
                    if ((i+1)%24==0) yield return null;
                }
                runtime.ScriptMove((0,0));
                Assert.IsTrue(Game.Progression.PilotCliffVisit.Value.AtWaitingPad);
                WaitForSlateWindow(false);
                yield return null;
                SlateFrame("Ledge", Space.CliffApproach);
                Assert.IsTrue(Game.CanWaitForSlateWindow);
                typeof(ArenaRuntime).GetMethod("WaitForSlateWindow", Hidden).Invoke(runtime, null);
                Assert.IsTrue(Game.PilotCliffCityTimeReady);
                CheckNoticeLanguage877();
                runtime.ScriptMove((10000,0));
                yield return null;
                Assert.AreEqual(SlateStage.Revealed, Game.Progression.SlateTrail);
                CheckNoticeLanguage877();
                SlateFrame("Reveal", Space.UpperCliffApproach);
                var viewportGate = camera.WorldToViewportPoint(new Vector3(1596f,226f,-180f));
                Assert.IsTrue(viewportGate.z > 0 && viewportGate.z < camera.farClipPlane &&
                    viewportGate.x > 0 && viewportGate.x < 1 && viewportGate.y > 0 && viewportGate.y < 1, "First sight of the gate");
                runtime.ScriptMove((0,0));
                for (int i=0; i<1500 && !Game.Progression.PilotUpperCliffVisit.Value.AtCityThreshold; i++)
                {
                    var v = Game.Progression.PilotUpperCliffVisit.Value;
                    if (v.LengthMm-v.DistanceMm <= 16000)
                    {
                        runtime.ScriptMove(v.Tangent);
                        yield return null;
                        continue;
                    }
                    Game.SetMoveInput(v.Tangent.X,v.Tangent.Z);
                    Game.Step();
                    if ((i+1)%24==0) yield return null;
                }
                runtime.ScriptMove((0,0));
                Assert.IsTrue(Game.Progression.PilotUpperCliffVisit.Value.AtCityThreshold);
                WaitForSlateWindow(false);
                runtime.ScriptMove((10000,0));
                yield return null;
                Assert.IsFalse(Game.Progression.PilotBlackCityTechnicalVisit.HasValue);
                SlateFrame("Closed", Space.UpperCliffApproach);
                Assert.IsFalse(Read<ArenaCameraRig>("_cameraRig").Cinematic, "Release the first view before reaching the gate");
                Assert.IsTrue(Game.CanWaitForSlateWindow);
                typeof(ArenaRuntime).GetMethod("WaitForSlateWindow", Hidden).Invoke(runtime, null);
                Assert.IsTrue(Game.PilotCliffCityTimeReady);
                CheckNoticeLanguage877();
                for (int i=0; i<15 && Game.SlateAction!=SlateStage.Guard; i++) yield return null;
                Assert.IsNotNull(Read<Transform>("_slateGuard"));
                SlateFrame("Guard", Space.BlackCityTechnical);
                InspectSlate(SlateStage.Guard);
                for (int i=0; i<28 && Game.Progression.PilotBlackCityTechnicalVisit.Value.Xmm<ArenaSimulation.SlateReceptionX-280; i++) yield return null;
                runtime.ScriptMove((0,-10000));
                for (int i=0; i<12 && Game.SlateAction!=SlateStage.Reception; i++) yield return null;
                SlateFrame("Reception", Space.BlackCityTechnical);
                InspectSlate(SlateStage.Reception);
                WaitForSlateWindow(false);
                runtime.ScriptMove((0,10000));
                for (int i=0; i<12 && Game.Progression.PilotBlackCityTechnicalVisit.Value.Zmm<ArenaSimulation.SlateGuardZ; i++) yield return null;
                runtime.ScriptMove((-10000,0));
                for (int i=0; i<50 && Game.Progression.PilotBlackCityTechnicalVisit.HasValue; i++) yield return null;
                Assert.IsFalse(Game.Progression.PilotBlackCityTechnicalVisit.HasValue);
                SlateFrame("Exit", Space.UpperCliffApproach);
                Assert.AreEqual(SlateStage.Reception, Game.Progression.SlateTrail);
            }
            finally
            {
                runtime.ScriptMove(null);
                camera.targetTexture = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
#endif
