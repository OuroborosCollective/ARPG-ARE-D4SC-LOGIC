#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System.Collections;
using AreArpg.Core;
using AreArpg.UnityClient;
using AshenCrypt.MemoryForge;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        const string ParkedSection878 = "openworld-parked-journey.v1";

        // Same prior-story arrangement as SerachCourtReturnTests.VillageAfterJourney.
        // The station and Serach offer are fixtures. The authored Journey is actually
        // entered and left, and the checkpoint has no prior pilot travel section.
        string LegacyVillage878()
        {
            InstallJourneyStationFixture();
            MoveStory(0, 18000);
            var road = Game.TryTraversePassage();
            Assert.IsNotNull(road);
            Assert.IsTrue(road.InJourney);
            Assert.AreEqual(NativeJourneyMaps.Primary.ContentHash, road.Progression.Journey.MapHash);
            typeof(ArenaRuntime).GetMethod("InstallNewRun", Flags).Invoke(_runtime, new object[] { road, "Reise" });
            JourneyNativeWalk(Game.JourneyGeometry.ReturnX, Game.JourneyGeometry.ReturnZ, false);
            var station = Game.TryTraversePassage();
            Assert.IsTrue(station != null && station.InAschenzoll);
            Assert.IsTrue(CharacterProgression.TryLoad(station.Progression.SaveString(), NativeJourneyMaps, out var p));
            typeof(CharacterProgression).GetMethod("TravelHunger", Flags).Invoke(p, new object[] { 2, true });
            p.Social.EnableForge();
            var forge = p.Social.Forge;
            forge.BindResident("serach", "traveler");
            var meeting = forge.Archive.Append(MemoryKind.Greeting, "player", "resident.serach", forge.ProcessedTicks,
                5000, true, "serach.first_meeting", new RelationshipChange());
            forge.Archive.Perceive("resident.serach", meeting.Id, KnowledgeOrigin.Self, forge.ProcessedTicks, null);
            p.SetSection(CharacterProgression.SerachQuestSection, "1,a");
            var village = new ArenaSimulation(71, p, 1, LootCatalog.Version1, NativeJourneyMaps);
            if (village.ArrivalScenePending) Assert.IsTrue(village.CompleteArrivalScene());
            string original = p.SaveString();
            Assert.IsTrue(CharacterProgression.TryLoad(original, NativeJourneyMaps, out var before));
            Assert.AreEqual(original, before.SaveString());
            Assert.IsFalse(before.TryGetSection(ParkedSection878, out _));
            Assert.IsTrue(village.IsVillage && p.Journey.Active && p.Journey.Location == 0 && p.Journey.RouteNeedsNewRun);
            return original;
        }

        // #878. Exercise the existing keyboard path independently of automatic
        // entry, with a real PlayerPrefs write/readback and a cold scene load.
        sealed class LegacyDepartureKey878 : IPlayerDevice
        {
            public bool GetKey(KeyCode key) => key == KeyCode.J;
            public bool GetKeyDown(KeyCode key) => key == KeyCode.J;
            public bool GetMouseButton(int button) => false;
            public bool GetMouseButtonDown(int button) => false;
            public Vector3 MousePosition => Vector3.zero;
            public Vector2 MouseScrollDelta => Vector2.zero;
            public int TouchCount => 0;
            public Touch GetTouch(int index) => throw new System.ArgumentOutOfRangeException(nameof(index));
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Issue878LegacyVillagePreservesJourneyAndSerachAcrossBridgeReload()
        {
            var device = PlayerDevice.Scripted;
            var size = ArenaRuntime.HudScreenOverride;
            try
            {
                var player = new JourneyPlayer(() => _runtime, 400);
                PlayerDevice.Scripted = player.Phone;
                ArenaRuntime.HudScreenOverride = new Vector2(1280, 800);
                UseFrameClock(ArenaSimulation.TickMs * .001f);
                string original = LegacyVillage878();
                foreach (string key in _keys) PlayerPrefs.DeleteKey(key);
                PlayerPrefs.SetString(_keys[0], original);
                PlayerPrefs.Save();
                yield return ReloadEntryCheckpoint();
                Assert.IsFalse((bool)WorldRuntimeField("_storageFault"));
                Assert.IsTrue(Game.IsVillage && !Game.ArrivalScenePending && !Game.InJourney);
                Assert.IsTrue(CharacterProgression.TryLoad(original, NativeJourneyMaps, out var before));
                var token = typeof(JourneyState).GetMethod("Token", Flags);
                string journey = (string)token.Invoke(before.Journey, null);
                void Kept(CharacterProgression p)
                {
                    Assert.AreEqual(2, p.EntryAct);
                    Assert.IsTrue(p.Freight.Reported && p.Woodland.ReachedAschenzoll);
                    Assert.IsTrue(p.Journey.Active && p.Journey.Location == 0 && p.Journey.RouteNeedsNewRun);
                    Assert.IsNotNull(NativeJourneyMaps.Resolve(p.Journey.MapHash));
                    Assert.AreEqual(journey, token.Invoke(p.Journey, null));
                    Assert.IsTrue(p.SerachFirstMeeting);
                    Assert.AreEqual("active", p.SerachQuestStatus);
                    Assert.IsTrue(p.TryGetSection(CharacterProgression.SerachQuestSection, out var quest));
                    Assert.AreEqual("1,a", quest);
                }
                Kept(Game.Progression);
                _runtime.enabled = true;
                // Approach perpendicular to the route, without a prior eastbound
                // crossing. Stop before asking the legacy key to start travel.
                yield return player.WalkTo("village gate approach", () => new Vector2Int(20000, 4800), 550);
                yield return player.WalkTo("village gate", () => new Vector2Int(20000, 0), 550);
                yield return player.Frame();
                Assert.IsTrue(ResourceLandExpedition.CanDepart(Game));
                Assert.IsFalse(Game.Progression.OpenWorldPilotTransit.HasValue);
                Assert.IsTrue(CharacterProgression.TryLoad(Game.Progression.SaveString(), NativeJourneyMaps, out _));
                PlayerDevice.Scripted = new LegacyDepartureKey878();
                yield return null;
                PlayerDevice.Scripted = player.Phone;
                Assert.IsTrue(Game.Progression.OpenWorldPilotTransit.HasValue, "Supported legacy departure was refused");
                Assert.IsFalse((bool)WorldRuntimeField("_storageFault"), "Bridge readback rejected the legacy journey");
                _runtime.ScriptMove((10000, 0));
                for (int i = 0; i < 10; i++) yield return null;
                _runtime.ScriptMove((0, 0));
                yield return null;
                var state = Game.Progression.OpenWorldPilotTransit.Value;
                Assert.Greater(state.DistanceMm, 0L);
                Assert.IsFalse((bool)WorldRuntimeField("_storageFault"));
                var slot = (string)typeof(ArenaRuntime).GetProperty("CharacterSaveKey", Flags).GetValue(_runtime);
                CollectionAssert.Contains(_keys, slot);
                string saved = PlayerPrefs.GetString(slot);
                Assert.IsFalse(CharacterProgression.TryLoad(saved, out _), "The authored map is still mandatory");
                Assert.IsTrue(CharacterProgression.TryLoad(saved, NativeJourneyMaps, out var persisted));
                Assert.AreEqual(saved, persisted.SaveString());
                Assert.AreEqual(state, persisted.OpenWorldPilotTransit);
                Assert.IsTrue(persisted.TryGetSection(ParkedSection878, out var mark));
                Assert.AreEqual("parked", mark);
                Kept(persisted);

                yield return ReloadEntryCheckpoint();
                Assert.IsFalse((bool)WorldRuntimeField("_storageFault"));
                Assert.AreEqual(state, Game.Progression.OpenWorldPilotTransit);
                Assert.IsTrue(OpenWorldPilotBridge.AnchorMatches(Game, state));
                Kept(Game.Progression);
                _runtime.enabled = true;
                yield return null;
                var pose = OpenWorldPilotProjection.Capture(Game);
                Assert.IsTrue(pose.HasWorldPose && pose.Location == OpenWorldPilotProjection.Space.BridgeTransit);
                Assert.AreEqual(state.Xmm, pose.WorldXmm);
                Assert.AreEqual(state.Zmm, pose.WorldZmm);
            }
            finally
            {
                PlayerDevice.Scripted = device;
                ArenaRuntime.HudScreenOverride = size;
            }
        }
    }
}
#endif
