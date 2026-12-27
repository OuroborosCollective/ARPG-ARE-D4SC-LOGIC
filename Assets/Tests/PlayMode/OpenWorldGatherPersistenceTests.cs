#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System.Collections;
using System.Collections.Generic;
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
        const string GatherSection878 = "wildwood-gathering.v1";

        static ulong RouteSeed878(ResourceLandRouteState route) =>
            unchecked(route.VillageSeed ^ route.ParkedTick * 0x9E3779B97F4A7C15UL);

        ulong LiveGatherSeed878 => (ulong)typeof(ResourceLandExpedition).GetField("_gatherSeed", Hidden).GetValue(Land);

        static int[] Stock878(CharacterProgression p) =>
            Enumerable.Range(0, CraftingRules.MaterialCount).Select(n => p.Crafting.MaterialCount((MaterialKind)n)).ToArray();

        static string GatherToken878(CharacterProgression p) =>
            p.TryGetSection(GatherSection878, out var saved) ? saved : "(absent)";

        // The shipping E binding and the on-screen action share the gathering
        // request. Supply only the actual keyboard edge through PlayerDevice.
        sealed class HarvestKey878 : IPlayerDevice
        {
            readonly KeyCode action;
            public HarvestKey878(KeyCode action = KeyCode.E) { this.action = action; }
            public bool GetKey(KeyCode key) => key == action;
            public bool GetKeyDown(KeyCode key) => key == action;
            public bool GetMouseButton(int button) => false;
            public bool GetMouseButtonDown(int button) => false;
            public Vector3 MousePosition => Vector3.zero;
            public Vector2 MouseScrollDelta => Vector2.zero;
            public int TouchCount => 0;
            public Touch GetTouch(int index) => throw new System.ArgumentOutOfRangeException(nameof(index));
        }

        IEnumerator Harvest878()
        {
            PlayerDevice.Scripted = new HarvestKey878();
            try { yield return null; }
            finally { PlayerDevice.Scripted = phone; }
            yield return null;
            Assert.IsFalse(Read<bool>("_storageFault"));
        }

        IEnumerator WalkToGathering878()
        {
            runtime.ScriptMove(null);
            long Distance(int i)
            {
                long dx = Land.GatherSpotX(i) - Land.Xmm, dz = Land.GatherSpotZ(i) - Land.Zmm;
                return dx * dx + dz * dz;
            }
            int target = Enumerable.Range(0, Land.GatherSpotCount).OrderBy(Distance).First();
            for (int frame = 0; frame < 180 && Land.NearGatherSpot < 0; frame++)
            {
                var world = new Vector2(Land.GatherSpotX(target) - Land.Xmm, Land.GatherSpotZ(target) - Land.Zmm).normalized;
                float yaw = Read<ArenaCameraRig>("_cameraRig").ViewYaw * Mathf.Deg2Rad;
                float c = Mathf.Cos(yaw), s = Mathf.Sin(yaw);
                phone.Stick(Layout, new Vector2(world.x * c - world.y * s, world.x * s + world.y * c));
                phone.Commit();
                yield return null;
                Assert.IsTrue(phone.StickDown && Land != null && !Busy);
            }
            phone.LiftAll();
            phone.Commit();
            yield return null;
            phone.Commit();
            yield return null;
            // The nearest bush can be inside an encounter in an older map.
            // Use the ordinary Space binding while still at that spot. Never
            // bypass the encounter lock or alter the saved harvest counts.
            int encounter = Land.ActiveEncounterIndex;
            int attempts = 0;
            while (Land.ActiveEncounterIndex >= 0 && attempts < 110)
            {
                Assert.AreEqual(target, Land.NearGatherSpot);
                PlayerDevice.Scripted = new HarvestKey878(KeyCode.Space);
                try { yield return null; }
                finally { PlayerDevice.Scripted = phone; }
                yield return null;
                attempts++;
                Assert.IsTrue(Land != null && !Busy && !Game.GameOver && !Read<bool>("_storageFault"));
                Assert.AreEqual(0, Land.GatherSpotUses(target));
            }
            TestContext.WriteLine($"Before harvest encounter={encounter} attack inputs={attempts} spot={target}");
            Assert.AreEqual(target, Land.NearGatherSpot);
            Assert.AreEqual(-1, Land.ActiveEncounterIndex);
            Assert.IsTrue(Land.GatherSpotAvailable(target));
        }

        IEnumerator ReopenGathering878()
        {
            var previousLand = Land;
            yield return Reopen();
            yield return Until(() => Land != null && !Busy, "Reload the actual Wildwood", 180);
            yield return null;
            Assert.AreNotSame(previousLand, Land);
            Assert.IsTrue(Forest.isLoaded && !Read<bool>("_storageFault"));
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Issue878ExhaustedWildwoodSpotCannotBeHarvestedAgainByReopeningTheGame()
        {
            yield return ReachLandingByLegacyInput();
            Assert.AreEqual(9, Land.GatherSpotCount);
            var route = Game.Progression.ResourceLandRoute.Value;
            ulong seed = RouteSeed878(route);
            Assert.AreEqual(seed, LiveGatherSeed878);
            yield return WalkToGathering878();
            int spot = Land.NearGatherSpot;
            long x = Land.Xmm, z = Land.Zmm;
            var kind = Land.GatherSpotKind(spot);
            var skill = ResourceLandExpedition.GatherSkill(kind);
            int spotX = Land.GatherSpotX(spot), spotZ = Land.GatherSpotZ(spot);
            var stock = Stock878(Game.Progression);
            var mismatches = new List<string>();
            for (int i = 1; i <= 3; i++)
            {
                yield return Harvest878();
                Assert.AreEqual(i, Land.GatherSpotUses(spot));
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Key), out var saved));
                Assert.AreEqual(x, saved.ResourceLandRoute.Value.Xmm);
                Assert.AreEqual(z, saved.ResourceLandRoute.Value.Zmm);
                CollectionAssert.AreEqual(Stock878(Game.Progression), Stock878(saved));
                string expected = System.FormattableString.Invariant($"2,{seed:X16},{i},{i << (spot * 2)}");
                if (GatherToken878(saved) != expected)
                    mismatches.Add($"use {i}: expected {expected}, saved {GatherToken878(saved)}");
            }
            var earned = Stock878(Game.Progression);
            long experience = Game.Progression.Crafting.Experience(skill);
            Assert.Greater(earned.Sum(), stock.Sum());
            Assert.IsFalse(Land.GatherSpotAvailable(spot));
            string spent = GatherToken878(Game.Progression);

            yield return ReopenGathering878();
            Assert.AreEqual(route.ParkedTick, Game.CurrentTick);
            Assert.AreEqual(route.VillageSeed, Game.Progression.ResourceLandRoute.Value.VillageSeed);
            Assert.AreEqual(seed, LiveGatherSeed878);
            Assert.AreEqual(x, Land.Xmm);
            Assert.AreEqual(z, Land.Zmm);
            Assert.AreEqual(spot, Land.NearGatherSpot);
            Assert.AreEqual(kind, Land.GatherSpotKind(spot));
            Assert.AreEqual(spotX, Land.GatherSpotX(spot));
            Assert.AreEqual(spotZ, Land.GatherSpotZ(spot));
            CollectionAssert.AreEqual(earned, Stock878(Game.Progression));
            TestContext.WriteLine($"seed={seed:X16} spot={spot} position=({x},{z}) uses=3 -> {Land.GatherSpotUses(spot)}");
            if (Land.GatherSpotUses(spot) != 3 || Land.GatherSpotAvailable(spot)) mismatches.Add("The spot reopened without resting");
            yield return Harvest878();
            if (!earned.SequenceEqual(Stock878(Game.Progression))) mismatches.Add("A fourth action granted more materials");
            if (experience != Game.Progression.Crafting.Experience(skill)) mismatches.Add("A fourth action granted experience");
            Assert.AreEqual(spent, GatherToken878(Game.Progression));
            Assert.IsEmpty(mismatches, string.Join("\n", mismatches));
        }

        // Compatibility fixtures change only the published gathering section
        // of a genuine landing. Both use the normal cold-start save reader.
        [UnityTest, Timeout(900000)]
        public IEnumerator Issue878OldMaskMigratesOnceAndPublishedSeedWinsOverRouteDefault()
        {
            yield return ReachLandingByLegacyInput();
            string landing = PlayerPrefs.GetString(Key);
            var route = Game.Progression.ResourceLandRoute.Value;
            ulong fallback = RouteSeed878(route);
            var faults = new List<string>();
            foreach (string token in new[] { "1,9", "2,FEDEC001FF001122,17,131081" })
            {
                Assert.IsTrue(CharacterProgression.TryLoad(landing, out var profile));
                profile.SetSection(GatherSection878, token);
                PlayerPrefs.SetString(Key, profile.SaveString());
                PlayerPrefs.Save();
                yield return ReopenGathering878();
                bool legacy = token[0] == '1';
                ulong seed = legacy ? fallback : 0xFEDEC001FF001122UL;
                string expected = legacy ? $"2,{fallback:X16},0,9" : token;
                Assert.AreEqual(route.Xmm, Land.Xmm);
                Assert.AreEqual(route.Zmm, Land.Zmm);
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Key), out var persisted));
                if (LiveGatherSeed878 != seed || GatherToken878(Game.Progression) != expected || GatherToken878(persisted) != expected)
                    faults.Add($"input={token} live={GatherToken878(Game.Progression)} save={GatherToken878(persisted)} seed={LiveGatherSeed878:X16}");
                for (int i = 0; i < 9; i++)
                {
                    int count = i == 0 ? 1 : i == 1 || (i == 8 && !legacy) ? 2 : 0;
                    if (Land.GatherSpotUses(i) != count) faults.Add($"input={token} spot={i} lost {count} uses");
                }
            }
            Assert.IsEmpty(faults, string.Join("\n", faults));
        }
    }
}
#endif
