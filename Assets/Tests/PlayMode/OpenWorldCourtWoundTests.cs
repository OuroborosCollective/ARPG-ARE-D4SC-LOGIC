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
        // Damage setup only. Walk the existing court save to the first Revenant using
        // ordinary 100 ms Core steps. Stop on the first actual hit, with no attack hook,
        // stat edits, simulated passage, rendered-frame requirement or temporary save.
        static string TakeRevenantHit878(ArenaSimulation game)
        {
            var enemy = game.TotenhainWatch[0];
            long x = enemy.HomeXmm, z = enemy.HomeZmm;
            int health = game.PlayerHealth;
            ulong start = game.CurrentTick;
            long[] route = null;
            int point = 0, stuck = 0;
            long D2(long dx, long dz) => dx * dx + dz * dz;
            for (int i = 0; i < 600 && game.PlayerHealth == health; i++)
            {
                long sx = game.PlayerXmm, sz = game.PlayerZmm;
                if (D2(x - sx, z - sz) < 450L * 450) game.SetMoveInput(0, 0);
                else
                {
                    if (route == null || i % 8 == 0)
                    {
                        var guard = game.Aschbeter;
                        route = guard == null || guard.Down ? CourtLayout.Route(sx, sz, x, z) :
                            CourtLayout.Route(sx, sz, x, z, guard.Xmm, guard.Zmm, 2400);
                        Assert.IsNotEmpty(route, "No ordinary route to Totenhain");
                        point = 0;
                    }
                    int end = route.Length - 2;
                    while (point < end && D2(route[point] - sx, route[point + 1] - sz) < 700L * 700) point += 2;
                    int target = System.Math.Min(end, stuck > 2 ? point : point + 4);
                    long dx = route[target] - sx, dz = route[target + 1] - sz;
                    long size = System.Math.Max(1L, System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)));
                    game.SetMoveInput(dx * 10000 / size, dz * 10000 / size);
                }
                game.Step();
                Assert.AreEqual(start + (ulong)i + 1, game.CurrentTick);
                Assert.IsFalse(game.AtAnyPassage || game.GameOver || game.LootOnGround);
                stuck = sx == game.PlayerXmm && sz == game.PlayerZmm ? stuck + 1 : 0;
            }
            game.SetMoveInput(0, 0);
            Assert.IsTrue(enemy.Engaged && !enemy.IsDead && game.InCourt);
            Assert.That(game.PlayerHealth, Is.InRange(1, health - 1), "An actual wound is required");
            return $"Totenhain ticks={game.CurrentTick - start} hp={health}->{game.PlayerHealth} " +
                $"location=({game.PlayerXmm},{game.PlayerZmm})";
        }

        // Test the destination's own commit before pause, movement or another save can
        // overwrite it. All three live area crossings use the normal phone input loop.
        [UnityTest, Timeout(600000), Category("PlayerRun")]
        public IEnumerator Issue878CourtPassageKeepsRevenantDamageOnTheFirstColdRead()
        {
            Assert.AreEqual(100, ArenaSimulation.TickMs);
            Assert.AreEqual(.1f, Time.captureDeltaTime, .0001f);
            VillageOnly();
            Assert.IsTrue(Game.CombatV2 && !Game.ArrivalScenePending);
            int full = Game.MaxPlayerHealth;
            Assert.AreEqual(full, Game.PlayerHealth);
            int hunger = Game.Progression.HungerStage;
            var supply = Game.Progression.SupplyChoice;
            var serach = Game.Progression.SerachQuestStatus;
            var prior = PlayerDevice.Scripted;
            var player = new JourneyPlayer(() => runtime, 280);

            IEnumerator CheckPrimary(string phase, bool court, int expected)
            {
                Assert.IsFalse(Read<bool>("_storageFault") || Busy || Game.GameOver || runtime.SceneOpen, phase);
                Assert.AreEqual(court, Game.InCourt, phase);
                Assert.AreEqual(expected, Game.PlayerHealth, phase + " before closing");
                string primary = PlayerPrefs.GetString(Key);
                Assert.IsTrue(CharacterProgression.TryLoad(primary, out var saved), phase + " invalid primary");
                Assert.AreEqual(court, saved.InCourt, phase + " wrong checkpoint");
                Assert.AreEqual(2, saved.EntryAct);
                var day = Game.SkyDay;
                player.Phone.LiftAll();
                player.Phone.Commit();
                yield return Reopen();
                Assert.IsFalse(Read<bool>("_storageFault") || Game.GameOver || Game.ArrivalScenePending);
                Assert.IsTrue(court ? Game.InCourt : Game.IsVillage);
                Assert.AreEqual(hunger, Game.Progression.HungerStage);
                Assert.AreEqual(supply, Game.Progression.SupplyChoice);
                Assert.AreEqual(serach, Game.Progression.SerachQuestStatus);
                Assert.AreEqual(day, Game.SkyDay);
                TestContext.WriteLine($"{phase} before={expected} cold={Game.PlayerHealth}/{Game.MaxPlayerHealth} " +
                    $"primaryBytes={System.Text.Encoding.UTF8.GetByteCount(primary)} day={day}");
                Assert.AreEqual(expected, Game.PlayerHealth, phase + " the first cold read changed committed HP");
            }

            try
            {
                PlayerDevice.Scripted = player.Phone;
                yield return player.Travel("healthy court", 0, ArenaSimulation.ReturnPassageZmm, 2);
                yield return CheckPrimary("healthy court", true, full);
                Assert.IsFalse(Game.CheckpointLanternLit);
                TestContext.WriteLine(TakeRevenantHit878(Game));
                int wounded = Game.PlayerHealth;
                runtime.SendMessage("OnApplicationPause", true);
                yield return CheckPrimary("paused in the court", true, wounded);
                yield return player.Travel("back to village", CourtLayout.ExitXmm, CourtLayout.ExitZmm, 2);
                yield return CheckPrimary("wounded village", false, wounded);
                yield return player.Travel("return to court", 0, ArenaSimulation.ReturnPassageZmm, 2);
                Assert.AreEqual(0, player.Deaths);
                Assert.AreEqual(0, player.Phone.TapCount);
                yield return CheckPrimary("wounded court", true, wounded);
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
