#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System.Collections;
using System.Collections.Generic;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        // Read the committed primary into a fresh Core. Keep the live run intact so
        // a lost wound on the first cold read cannot mask the second passage.
        static int ColdRoadHp878(string primary, ArenaSimulation live, JourneyMapCatalog maps)
        {
            Assert.IsNotNull(maps);
            Assert.IsTrue(CharacterProgression.TryLoad(primary, maps, out var saved), "Invalid passage primary");
            Assert.AreEqual(live.Progression.EntryAct, saved.EntryAct);
            Assert.AreEqual(live.Progression.HungerStage, saved.HungerStage);
            Assert.AreEqual(live.Progression.Road.Started, saved.Road.Started);
            Assert.AreEqual(live.Progression.SupplyChoice, saved.SupplyChoice);
            Assert.AreEqual(live.Progression.SerachQuestStatus, saved.SerachQuestStatus);
            var seed = (ulong)typeof(ArenaSimulation).GetField("_runSeed", Hidden).GetValue(live);
            var catalog = (LootCatalog)typeof(ArenaSimulation).GetField("_lootCatalog", Hidden).GetValue(live);
            var cold = new ArenaSimulation(saved.HealthCheckpointSeedOr(seed), saved,
                saved.UnlockedCryptDepth, catalog, maps);
            Assert.IsTrue(cold.ResumeHealthCheckpoint(), "Invalid destination health checkpoint");
            Assert.AreEqual(live.SkyDay, cold.SkyDay);
            Assert.AreEqual(live.MaxPlayerHealth, cold.MaxPlayerHealth);
            return cold.PlayerHealth;
        }

        [UnityTest, Timeout(1200000), Category("PlayerRun")]
        public IEnumerator Issue878WoundedRoadAndMillKeepHealthAtBothColdDestinations()
        {
            VillageOnly();
            Assert.IsTrue(Game.CombatV2 && !Game.ArrivalScenePending);
            Assert.AreEqual(100, ArenaSimulation.TickMs);
            Assert.AreEqual(.1f, Time.captureDeltaTime, .0001f);
            var faults = new List<string>();
            var prior = PlayerDevice.Scripted;
            var player = new JourneyPlayer(() => runtime, 1400);
            Vector2Int Ilyan()
            {
                var npc = Game.Npcs.Find(n => n.Id == 0);
                Assert.IsNotNull(npc, player.Describe());
                return new Vector2Int((int)npc.Xmm, (int)npc.Zmm);
            }

            void CheckCold(string phase, int hp)
            {
                Assert.IsFalse(Read<bool>("_storageFault") || Busy || Game.GameOver || runtime.SceneOpen, phase);
                Assert.AreEqual(0, player.Deaths, phase);
                Assert.AreEqual(hp, Game.PlayerHealth, phase + " live handoff");
                int cold = ColdRoadHp878(PlayerPrefs.GetString(Key), Game, Read<JourneyMapCatalog>("_journeyMaps"));
                string reading = $"{phase} live={hp} cold={cold} stage={Game.Progression.HungerStage} " +
                    $"hunterStarted={Game.Progression.Road.Started} frame={player.Frames}";
                TestContext.WriteLine(reading);
                if (cold != hp) faults.Add(reading);
            }

            try
            {
                PlayerDevice.Scripted = player.Phone;
                yield return player.Travel("healthy court", 0, ArenaSimulation.ReturnPassageZmm, 2);
                Assert.IsTrue(Game.InCourt && !Game.CheckpointLanternLit);
                int full = Game.MaxPlayerHealth;
                Assert.AreEqual(full, Game.PlayerHealth);
                var enemy = Game.TotenhainWatch[0];
                var post = new Vector2Int((int)enemy.HomeXmm, (int)enemy.HomeZmm);
                yield return player.WalkTo("Totenhain", () => post, 450, () => Game.PlayerHealth < full);
                for (int i = 0; i < 80 && Game.PlayerHealth == full; i++) yield return player.Frame();
                int wounded = Game.PlayerHealth;
                Assert.That(wounded, Is.InRange(1, full - 1), "Expected actual enemy damage");
                Assert.IsTrue(Game.InCourt && enemy.Engaged && !enemy.IsDead);
                player.Phone.LiftAll();
                player.Phone.Commit();
                runtime.SendMessage("OnApplicationPause", true);
                yield return Reopen();
                Assert.IsTrue(Game.InCourt && !Game.CheckpointLanternLit);
                Assert.AreEqual(wounded, Game.PlayerHealth, "Ordinary wounded court checkpoint");

                yield return player.Travel("back to village", CourtLayout.ExitXmm, CourtLayout.ExitZmm, 2);
                Assert.IsTrue(Game.IsVillage && !Game.ArrivalScenePending && !Game.HungerForwardOpen);
                Assert.AreEqual(0, Game.Progression.HungerStage);
                yield return player.Story(HungerAction.HearIlyan, Ilyan, 1800,
                    () => Game.Progression.HungerStage >= 1);
                Assert.IsTrue(Game.HungerForwardOpen);
                yield return player.Travel("village to road", ArenaSimulation.PassageZmm, 3);
                Assert.AreEqual(1, Game.Progression.HungerStage);
                Assert.IsFalse(Game.Progression.Road.Started || Game.HungerForwardOpen);
                CheckCold("unstarted road", wounded);

                var bandage = new Vector2Int((int)ArenaSimulation.AshRoadBandageXmm, (int)ArenaSimulation.AshRoadBandageZmm);
                yield return player.Story(HungerAction.InspectTrail, () => bandage, 1500,
                    () => Game.Progression.HungerStage >= 2);
                Assert.IsTrue(Game.HungerForwardOpen);
                // The source remains available after CommitPassage. Compare its final HP,
                // including any real damage taken on the way past the hunter.
                var road = Game;
                yield return player.Travel("road to mill", ArenaSimulation.PassageZmm, 4);
                Assert.AreEqual(2, Game.Progression.HungerStage);
                int mill = road.PlayerHealth;
                Assert.That(mill, Is.InRange(1, wounded), "No healing on the road");
                CheckCold("mill", mill);
                player.Phone.LiftAll();
                player.Phone.Commit();
                yield return Reopen();
                Assert.IsFalse(Read<bool>("_storageFault") || Game.GameOver);
                Assert.AreEqual(4, Game.Progression.EntryAct);
                Assert.AreEqual(2, Game.Progression.HungerStage);
                TestContext.WriteLine($"mill runtime reopened={Game.PlayerHealth}/{Game.MaxPlayerHealth}");
                if (Game.PlayerHealth != mill) faults.Add($"mill runtime live={mill} cold={Game.PlayerHealth}");
                Assert.IsEmpty(faults, string.Join("\n", faults));
            }
            finally
            {
                player.Phone.LiftAll();
                PlayerDevice.Scripted = prior;
            }
        }
    }
}
#endif
