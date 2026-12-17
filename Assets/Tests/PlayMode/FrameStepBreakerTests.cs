using System.Collections;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public partial class EntryJourneyRuntimeTests
    {
        /// <summary>
        /// Open beta, 2026-12-16 (circuit breaker): one presentation step that throws every frame must not freeze the rest
        /// of the frame. Here the road encounter loses a visual piece (the bear's swipe marker), as a partial clear or a
        /// missing part could leave it, so its step throws each frame. Before the breaker that stopped every later step:
        /// the hero, the camera, the HUD and the menu stood still while the Core went on. Now the hero and the camera follow
        /// the Core, the failure is logged once per streak instead of every frame, and the step's breaker opens.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator ABrokenPresenterDoesNotFreezeTheHeroOrTheCamera()
        {
            UseDeviceFrameClock();
            _runtime.enabled = false;
            ArrangeCryptKill(); CollectCryptLoot();
            MoveStory(0, 24000); TravelStory();
            var ilyan = Game.Npcs.Find(n => n.Id == 0); ilyan.Xmm = Game.PlayerXmm + 1000; ilyan.Zmm = Game.PlayerZmm;
            yield return StoryAction(HungerAction.HearIlyan);
            MoveStory(0, 24000); TravelStory(); MoveStory(0, 3000);
            Assert.IsTrue(Game.Progression.Road.Started, "The road encounter must be running");
            // The bear stays far off: this test is about the frame, not the fight.
            var bear = Game.Progression.Road.Bear;
            bear.Xmm = bear.PreviousXmm = Game.PlayerXmm - 30000; bear.Zmm = bear.PreviousZmm = Game.PlayerZmm - 30000;
            _runtime.enabled = true;
            yield return null; yield return null;
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            yield return null;
            var warningField = typeof(ArenaRuntime).GetField("_roadWarning", Flags);
            object warning = warningField.GetValue(_runtime);
            Assert.IsNotNull(warning, "The road encounter built its swipe marker");
            var hero = Find("Wanderer").transform;
            var camera = Camera.main.transform;
            Vector3 heroStart = hero.position, cameraStart = camera.position;
            int logged = 0;
            void Count(string text, string stack, LogType type)
            { if (type == LogType.Exception && text.Contains("NullReference")) logged++; }
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += Count;
            try
            {
                warningField.SetValue(_runtime, null);
                _runtime.ScriptMove((10000L, 0L));
                float until = Time.time + 1.5f;
                int frames = 0;
                while (Time.time < until) { yield return null; frames++; }
                _runtime.ScriptMove((0L, 0L));
                yield return null; yield return null;
                float coreX = Game.PlayerXmm / 1000f;
                Assert.Greater(coreX - heroStart.x, 1f, "The Core moved the hero east");
                Assert.Less(Mathf.Abs(hero.position.x - coreX), .6f,
                    "The hero follows the Core although the road step throws (was " + hero.position.x + ", Core " + coreX + ")");
                Assert.Greater(camera.position.x - cameraStart.x, 1f, "The camera follows the hero although the road step throws");
                var trips = typeof(ArenaRuntime).GetMethod("FrameStepTrips", Flags);
                Assert.IsNotNull(trips, "The frame has a circuit breaker per step");
                object road = System.Enum.Parse(trips.GetParameters()[0].ParameterType, "Road");
                int opened = (int)trips.Invoke(_runtime, new[] { road });
                Assert.GreaterOrEqual(opened, 1, "The road step's breaker opened");
                Assert.GreaterOrEqual(logged, 1, "The first failure of a streak is logged, so it reaches the in-game error report");
                // One log per streak: a streak ends when the breaker opens; its rest is real time, so on a slow machine a few
                // streaks fit into the window (the native VPS logged 10 in 1.5 s of game time). Never one log per frame.
                Assert.LessOrEqual(logged, opened + 1, "A step failing every frame is logged once per streak (" + logged + " logs, " +
                    opened + " openings, " + frames + " frames)");
                Assert.Less(logged, frames, "Not every failing frame is logged (" + logged + " logs in " + frames + " frames)");
            }
            finally
            {
                warningField.SetValue(_runtime, warning);
                Application.logMessageReceived -= Count;
                _runtime.ScriptMove(null);
            }
            // Repaired, the step comes back after its rest and the encounter is shown again.
            float back = Time.realtimeSinceStartup + ArenaRuntimeRestSeconds() + 1f;
            while (Time.realtimeSinceStartup < back) yield return null;
            LogAssert.ignoreFailingMessages = false;
        }

        private static float ArenaRuntimeRestSeconds()
        {
            var field = typeof(ArenaRuntime).GetField("StepRestSeconds", Flags | System.Reflection.BindingFlags.Static);
            return field != null ? (float)field.GetValue(null) : 2f;
        }


        /// <summary>
        /// Review of #432 (Codex): a failing or resting input step must not leave the last direction steering the hero.
        /// Here the movement-touch capture is lost, so the input step throws each frame before it can set a new direction.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator ABrokenInputStepStopsTheHero()
        {
            UseDeviceFrameClock();
            _runtime.enabled = true;
            yield return null;
            var touchField = typeof(ArenaRuntime).GetField("_movementTouch", Flags);
            var direction = typeof(ArenaSimulation).GetField("_directionXbp", Flags);
            object touch = touchField.GetValue(_runtime);
            LogAssert.ignoreFailingMessages = true;
            try
            {
                _runtime.ScriptMove((10000L, 0L));
                yield return null; yield return null;
                Assert.AreNotEqual(0L, (long)direction.GetValue(Game), "The scripted stick steers the hero east");
                touchField.SetValue(_runtime, null);
                for (int frame = 0; frame < 6; frame++) yield return null;
                Assert.AreEqual(0L, (long)direction.GetValue(Game), "A failing input step leaves no direction steering the hero");
            }
            finally
            {
                touchField.SetValue(_runtime, touch);
                _runtime.ScriptMove(null);
            }
            yield return null; yield return null;
            LogAssert.ignoreFailingMessages = false;
        }
    }
}
