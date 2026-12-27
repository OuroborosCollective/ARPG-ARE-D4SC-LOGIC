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
        [UnityTest, Timeout(240000)]
        public IEnumerator Issue878VillageLanternRestKeepsSubsequentWalkOnColdResume()
        {
            VillageOnly();
            Assert.AreEqual(100, ArenaSimulation.TickMs);
            Assert.AreEqual(.1f, Time.captureDeltaTime, .0001f);
            Assert.IsTrue(Game.CombatV2 && Game.NearCheckpointLantern && !Game.CheckpointLanternLit);
            Assert.IsTrue(Game.TryGetCheckpointLanternAnchor(out long ax, out long az));

            IEnumerator Stop()
            {
                Assert.IsTrue(Read<ArenaHudTouchCapture>("_movementTouch").IsCaptured);
                phone.LiftAll();
                for (int i = 0; i < 3; i++) { phone.Commit(); yield return null; }
                Assert.IsFalse(phone.StickDown || Read<ArenaHudTouchCapture>("_movementTouch").IsCaptured);
                Assert.AreEqual(0, Read<long>("_moveWorldX"));
                Assert.AreEqual(0, Read<long>("_moveWorldZ"));
                Assert.AreEqual(Game.PlayerXmm, Game.PrevPlayerXmm);
                Assert.AreEqual(Game.PlayerZmm, Game.PrevPlayerZmm);
            }

            IEnumerator Interact()
            {
                Assert.IsTrue(Game.NearCheckpointLantern);
                // Supply one frame of the shipped E binding through the existing device.
                PlayerDevice.Scripted = new HarvestKey878(KeyCode.E);
                try { yield return null; }
                finally { PlayerDevice.Scripted = phone; }
                yield return null;
                VillageOnly();
                Assert.IsFalse(Read<bool>("_storageFault") || Game.GameOver);
                Assert.IsTrue(Game.CheckpointLanternLit);
            }

            // Light and rest are different actions. An offset proves that the second
            // key press really returned the hero to the authored rest anchor.
            yield return StickUntil(Vector2.right, () => Game.PlayerXmm >= ax + 1500, "Approach lantern", 18);
            yield return Stop();
            long beside = Game.PlayerXmm;
            yield return Interact();
            Assert.AreEqual(beside, Game.PlayerXmm, "Lighting alone must leave the hero in place");
            yield return Interact();
            Assert.AreEqual(ax, Game.PlayerXmm, "The second use must rest");
            Assert.AreEqual(az, Game.PlayerZmm);
            Assert.AreEqual(Game.MaxPlayerHealth, Game.PlayerHealth);
            ulong rested = Game.CurrentTick;

            yield return StickUntil(Vector2.right, () => Game.PlayerXmm >= ax + 11500,
                "Leave the lantern along the southern lane", 48);
            yield return Stop();
            VillageOnly();
            Assert.IsFalse(Game.NearCheckpointLantern);
            CheckPose(OpenWorldPilotProjection.Space.Village);
            long x = Game.PlayerXmm, z = Game.PlayerZmm;
            ulong tick = Game.CurrentTick;
            int hp = Game.PlayerHealth;
            Assert.Greater(tick, rested);

            runtime.SendMessage("OnApplicationPause", true);
            Assert.IsFalse(Read<bool>("_storageFault"));
            Assert.AreEqual(Slot, Key);
            string primary = PlayerPrefs.GetString(Key);
            Assert.IsTrue(CharacterProgression.TryLoad(primary, Read<JourneyMapCatalog>("_journeyMaps"), out var saved));
            Assert.AreEqual(Game.Progression.StableHash, saved.StableHash);
            Assert.IsTrue(saved.IsCheckpointLanternLit(2));
            yield return Reopen();
            VillageOnly();
            TestContext.WriteLine($"Lantern ({ax},{az}) tick {rested}, pause ({x},{z}) tick {tick}, " +
                $"reopened ({Game.PlayerXmm},{Game.PlayerZmm}) tick {Game.CurrentTick}");
            Assert.IsTrue(Game.CheckpointLanternLit);
            Assert.AreEqual(hp, Game.PlayerHealth);
            Assert.AreEqual(x, Game.PlayerXmm, "Resume at the position reached after resting");
            Assert.AreEqual(z, Game.PlayerZmm);
            Assert.GreaterOrEqual(Game.CurrentTick, tick, "A new frame must not rewind the village clock");
            CheckPose(OpenWorldPilotProjection.Space.Village);
        }
    }
}
#endif
