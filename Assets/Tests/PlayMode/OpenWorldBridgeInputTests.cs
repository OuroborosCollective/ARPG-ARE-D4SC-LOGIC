#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System.Collections;
using AreArpg.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        [UnityTest, Timeout(240000)]
        public IEnumerator Issue878LightStickCrossesAndReversesAtTheEastGate()
        {
            var villageGame = Game;
            var hero = Read<Transform>("_hero");
            yield return StickUntil(Vector2.right, () => Game.PlayerXmm >= 19500, "East via floating stick");
            yield return StickUntil(Vector2.up, () => Game.PlayerZmm >= -350 || Bridge.HasValue, "Approach from the side");
            Assert.IsTrue(ResourceLandExpedition.CanDepart(Game));
            // Above the radial dead zone, below 200 bp on the east axis alone.
            var light = new Vector2(.019f, .0095f);
            yield return StickUntil(light, () => Bridge.HasValue || Game.PlayerXmm > 22600, "Light east crossing", 15);
            Assert.IsTrue(Bridge.HasValue);
            var anchor = Bridge.Value;
            Assert.IsFalse(anchor.Returning);
            yield return StickUntil(light, () => Bridge?.DistanceMm >= 2600, "Continue on the deck", 15);
            yield return StickUntil(-light, () => !Bridge.HasValue, "Reverse without releasing", 25);
            Assert.AreSame(villageGame, Game);
            Assert.AreSame(hero, Read<Transform>("_hero"));
            Assert.AreEqual(anchor.ParkedTick, Game.CurrentTick);
            Assert.AreEqual(anchor.AnchorXmm, Game.PlayerXmm);
            Assert.AreEqual(anchor.AnchorZmm, Game.PlayerZmm);
            Assert.IsFalse(Read<bool>("_storageFault"));
            phone.LiftAll();
            phone.Commit();
            yield return null;
            VillageOnly();
            Assert.AreEqual(0, phone.TapCount);
        }
    }
}
#endif
