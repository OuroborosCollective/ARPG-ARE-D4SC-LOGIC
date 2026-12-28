#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System.Collections;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        // Stop beyond the wall, reopen the normal save, and return on foot.
        [UnityTest, Timeout(420000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878SouthWalkCanStopBehindThePalisadeReloadAndRetreat()
        {
            VillageOnly();
            var origin = Game;
            string slot = Key;
            int health = Game.PlayerHealth;
            var stage = Game.Progression.HungerStage;
            var quest = Game.Progression.SerachQuestStatus;
            var story = Game.Progression.SupplyChoice;
            Assert.AreEqual(.1f, Time.captureDeltaTime, .0001f);
            OpenWorldPilotProjection.Pose Pose() => OpenWorldPilotProjection.Capture(Game);
            void Check()
            {
                var point = Pose();
                Assert.IsTrue(point.HasWorldPose && Game.IsVillage);
                Assert.IsFalse(Game.GameOver || Busy || Bridge.HasValue || Forest.isLoaded ||
                    runtime.SceneOpen || Read<bool>("_storageFault"));
                Assert.AreEqual(stage, Game.Progression.HungerStage);
                Assert.AreEqual(quest, Game.Progression.SerachQuestStatus);
                Assert.AreEqual(story, Game.Progression.SupplyChoice);
                Assert.AreEqual(health, Game.PlayerHealth);
                Assert.AreEqual(slot, Key);
                Assert.LessOrEqual(Read<UnityEngine.UI.Image>("_hudFade").color.a, .001f);
                Assert.IsTrue(Read<Camera>("_camera").isActiveAndEnabled);
            }
            IEnumerator Release()
            {
                phone.LiftAll();
                for(int i=0;i<3;i++){phone.Commit(); yield return null;}
            }

            yield return StickUntil(Vector2.down, () => Game != origin || Pose().WorldZmm <= -32000,
                "Hold south past the rim", 35);
            Assert.AreSame(origin, Game, "The village was exchanged before the far face of its wall");
            yield return Release();
            Check();
            int ReadDrift(string phase)
            {
                var watcher = Read<NeuroWaechter>("_neuro");
                Assert.IsNotNull(watcher);
                var view = watcher.Node(NeuroWaechter.Anzeige);
                var hero = Read<Transform>("_hero").position;
                var point = Pose();
                var gap = Vector2.Distance(new Vector2(hero.x, hero.z),
                    new Vector2(point.WorldXmm, point.WorldZmm) * .001f);
                var offset = Vector2.Distance(new Vector2(hero.x, hero.z),
                    new Vector2(Game.PlayerXmm, Game.PlayerZmm) * .001f);
                TestContext.WriteLine($"WALK878 {phase} local={offset:F3} world={gap:F3} score={view.Evidenz} state={view.Zustand} last={view.Nachricht}");
                Assert.Greater(offset, NeuroWaechter.PresentationToleranceMetres, phase + " moved far enough to distinguish origins");
                Assert.Less(gap, .12f, phase);
                return view.Evidenz;
            }
            int beforeLoad = ReadDrift("parked");
            var parked = Pose();
            Assert.LessOrEqual(parked.WorldZmm, -32000);
            Assert.LessOrEqual(System.Math.Abs(parked.WorldXmm), 450L);
            CheckPose(OpenWorldPilotProjection.Space.Village);
            runtime.SendMessage("OnApplicationPause", true);
            Check();
            string raw = PlayerPrefs.GetString(slot, "");
            Assert.IsTrue(CharacterProgression.TryLoad(raw, out var saved));
            Assert.AreEqual(raw, saved.SaveString());
            var hash = Game.ComputeWorldHash();
            yield return Reopen();
            for(int i=0;i<4;i++){phone.Commit(); yield return null; Check();}
            for (int i = 0; i < NeuroWaechter.FailEvidence + 3; i++)
            {
                phone.Commit();
                yield return null;
                Check();
                CheckPose(OpenWorldPilotProjection.Space.Village);
            }
            int afterLoad = ReadDrift("resumed");
            var cold = Pose();
            TestContext.WriteLine($"Parked {parked.WorldXmm},{parked.WorldZmm}, resumed {cold.WorldXmm},{cold.WorldZmm}");
            Assert.AreEqual(parked.WorldXmm, cold.WorldXmm);
            Assert.AreEqual(parked.WorldYmm, cold.WorldYmm);
            Assert.AreEqual(parked.WorldZmm, cold.WorldZmm);
            Assert.AreEqual(hash, Game.ComputeWorldHash(), "A cold wait changed the parked traveller");
            CheckPose(OpenWorldPilotProjection.Space.Village);
            var traveller = Game;
            yield return StickUntil(Vector2.up, () => Game != traveller || Pose().WorldZmm >= -21500,
                "Reverse into the original street", 35);
            Assert.AreSame(traveller, Game);
            yield return Release();
            Check();
            VillageOnly();
            Assert.GreaterOrEqual(Game.PlayerZmm, -21500);
            Assert.IsFalse(Game.AtAnyPassage);
            Assert.AreEqual(0, phone.TapCount);
            Assert.AreEqual(0, beforeLoad + afterLoad, "A world-aligned pilgrim was compared with the parked local actor.");
        }
    }
}
#endif
