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

        void InspectSlate(SlateStage step)
        {
            Assert.AreEqual(step, Game.SlateAction);
            Assert.IsTrue(Read<RectTransform>("_slateRadar").gameObject.activeSelf);
            typeof(ArenaRuntime).GetMethod("PerformSlateAction", Hidden).Invoke(runtime, new object[]{step});
            Assert.AreEqual(step, Game.Progression.SlateTrail);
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
                yield return WalkEastCliffWaypoints878(path);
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
                    InspectSlate(step);
                }
                runtime.ScriptMove((0,0));
                // Traverse the long middle section in batches of real Core movement ticks.
                // Keep both seams and the complete city street on rendered frames.
                for (int i=0; i<2600 && !Game.Progression.PilotCliffVisit.Value.AtWaitingPad; i++)
                {
                    var v = Game.Progression.PilotCliffVisit.Value;
                    Game.SetMoveInput(v.Tangent.X,v.Tangent.Z);
                    Game.Step();
                    if (i%120==0) yield return null;
                }
                Assert.IsTrue(Game.Progression.PilotCliffVisit.Value.AtWaitingPad);
                WaitForSlateWindow(false);
                yield return null;
                SlateFrame("Ledge", Space.CliffApproach);
                Assert.IsTrue(Game.CanWaitForSlateWindow);
                typeof(ArenaRuntime).GetMethod("WaitForSlateWindow", Hidden).Invoke(runtime, null);
                Assert.IsTrue(Game.PilotCliffCityTimeReady);
                runtime.ScriptMove((10000,0));
                yield return null;
                Assert.AreEqual(SlateStage.Revealed, Game.Progression.SlateTrail);
                SlateFrame("Reveal", Space.UpperCliffApproach);
                runtime.ScriptMove((0,0));
                for (int i=0; i<1500 && !Game.Progression.PilotUpperCliffVisit.Value.AtCityThreshold; i++)
                {
                    var v = Game.Progression.PilotUpperCliffVisit.Value;
                    Game.SetMoveInput(v.Tangent.X,v.Tangent.Z);
                    Game.Step();
                    if (i%100==0) yield return null;
                }
                Assert.IsTrue(Game.Progression.PilotUpperCliffVisit.Value.AtCityThreshold);
                WaitForSlateWindow(false);
                runtime.ScriptMove((10000,0));
                yield return null;
                Assert.IsFalse(Game.Progression.PilotBlackCityTechnicalVisit.HasValue);
                SlateFrame("Closed", Space.UpperCliffApproach);
                Assert.IsTrue(Game.CanWaitForSlateWindow);
                typeof(ArenaRuntime).GetMethod("WaitForSlateWindow", Hidden).Invoke(runtime, null);
                Assert.IsTrue(Game.PilotCliffCityTimeReady);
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
