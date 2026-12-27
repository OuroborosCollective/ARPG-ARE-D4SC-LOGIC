#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System.Collections;
using System.IO;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        // The bridge owns Update before the normal presentation runs. Start
        // measuring there so no earlier village frame can satisfy this check.
        [UnityTest, Timeout(600000)]
        public IEnumerator Issue881BridgeFramesReachTheLocalPerformanceLog()
        {
            var setting = typeof(ArenaRuntime).GetField("_performanceOn", Hidden);
            var prior = setting.GetValue(runtime);
            Assert.IsNull(runtime.PerformanceLog, "Use an isolated run with profiling initially off");
            try
            {
                yield return Approach();
                yield return PressGateKey();
                Assert.IsTrue(Bridge.HasValue, "the existing key at the real village gate");
                runtime.ScriptMove((10000, 0));
                yield return Until(() => Bridge?.DistanceMm > 1000, "walk on the bridge", 60);
                var tick = Game.CurrentTick;
                setting.SetValue(runtime, (bool?)true);
                float deadline = Time.realtimeSinceStartup + 12f;
                int frames = 0;
                do
                {
                    if (frames == 6) runtime.ScriptMove((0, 0));
                    yield return null;
                    frames++;
                    Assert.IsTrue(Bridge.HasValue && !Busy && Land == null);
                    Assert.AreEqual(tick, Game.CurrentTick, "the village clock stays parked");
                }
                while ((runtime.PerformanceLog == null || runtime.PerformanceLog.Lines == 0) &&
                    Time.realtimeSinceStartup < deadline);

                var log = runtime.PerformanceLog;
                Assert.IsNotNull(log, "Bridge Update must sample even though ordinary presentation is parked");
                Assert.Greater(log.Lines, 0, "the measured bridge interval must reach disk");
                log.enabled = false;
                var row = File.ReadAllLines(log.FilePath).Skip(2).First().Split(',');
                Assert.AreEqual(OpenWorldPilotProjection.Space.BridgeTransit.ToString(), row[1],
                    "log the visible bridge, not the parked village");
                Assert.Greater(frames, 0);
            }
            finally
            {
                setting.SetValue(runtime, prior);
                runtime.ScriptMove(null);
                var log = runtime.PerformanceLog;
                if (log != null)
                {
                    log.enabled = false;
                    if (File.Exists(log.FilePath)) File.Delete(log.FilePath);
                    Object.Destroy(log);
                }
            }
        }
    }
}
#endif
