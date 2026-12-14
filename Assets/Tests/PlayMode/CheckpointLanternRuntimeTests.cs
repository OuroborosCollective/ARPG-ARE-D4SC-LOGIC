using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// Owner 2026-12-12 (issue #320): the Glockenlaterne, the rest point instead of a campfire, was nowhere to be seen in the game;
    /// only its rules existed (PR #288). It must stand at every area's checkpoint: beside the anchor where the hero rests, as the
    /// approved model when provisioned, with a warm light and embers, dim until lit and brighter after the rest.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        private Transform RequireCheckpointLantern(string where)
        {
            var lantern = Find("ARE_Glockenlaterne");
            Assert.IsNotNull(lantern, where + ": the Glockenlaterne stands in the area");
            Assert.IsTrue(Game.TryGetCheckpointLanternAnchor(out long ax, out long az), where + ": the Core has a rest anchor");
            var p = lantern.transform.position;
            float off = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(ax * .001f, az * .001f));
            Assert.Less(off, 3.2f, where + ": it stands beside the rest anchor (" + off.ToString("F2") + " m)");
            Assert.Greater(off, 2.3f, where + ": it stands clear of the 4 m path corridor (" + off.ToString("F2") + " m)");
            Assert.Less(off * 1000f, ArenaSimulation.CheckpointLanternRadiusMm, where + ": the hero at the lantern can use it");
            var drawn = lantern.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
            Assert.IsNotEmpty(drawn, where + ": the lantern is drawn");
            if (Resources.Load<GameObject>("ARE/Visuals/" + ArenaRuntime.CheckpointLanternKey) != null)
                Assert.IsFalse(drawn.Any(r => r.name.StartsWith("Glockenlaterne_Stab")), where + ": the approved model, not the fallback staff");
            var body = drawn[0].bounds; foreach (var r in drawn) body.Encapsulate(r.bounds);
            Assert.Greater(body.size.y, 1.2f, where + ": nearly as tall as a person (" + body.size.y.ToString("F2") + " m)");
            Assert.IsNotNull(lantern.GetComponentInChildren<Light>(), where + ": it gives a warm light");
            // The embers use the kiln's private ember material; a checkout without private art shows the lantern without them.
            if (Resources.Load<Material>("ARE/Visuals/Brennerhof/Glutflug") != null)
                Assert.IsNotNull(lantern.GetComponentInChildren<ParticleSystem>(), where + ": embers rise from its ground");
            return lantern.transform;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator GlockenlaterneStandsAtEveryCheckpointAndBurnsBrighterOnceLit()
        {
            _runtime.enabled = false;
            yield return null;
            var crypt = RequireCheckpointLantern("Startkrypta");
            var light = crypt.GetComponentInChildren<Light>();
            Assert.IsFalse(Game.CheckpointLanternLit);
            Assert.AreEqual(ArenaRuntime.CheckpointLanternUnlitIntensity, light.intensity, .001f, "Dim before it is lit");

            Assert.IsTrue(Game.TryGetCheckpointLanternAnchor(out long ax, out long az));
            MoveStory(ax, az);
            Assert.IsTrue(Game.NearCheckpointLantern, "The hero reaches the rest anchor");
            typeof(ArenaRuntime).GetField("_pendingLantern", Flags).SetValue(_runtime, true);
            TickOnce(); yield return null;
            Assert.IsTrue(Game.CheckpointLanternLit, "The rest lights the lantern in the Core");
            Assert.AreEqual(ArenaRuntime.CheckpointLanternLitIntensity, light.intensity, .001f, "It burns brighter once lit");

            ArrangeCryptKill(); CollectCryptLoot();
            MoveStory(0, 24000);
            CallWorldInteraction("AdvanceCrypt");
            Assert.IsTrue(Game.InCourt);
            yield return null;
            RequireCheckpointLantern("Glockenhof");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ActTwoReturnLoadsAndRestartsAtTheLitBellCourtAnchor()
        {
            _runtime.enabled = false;
            ArrangeCryptKill();
            CollectCryptLoot();
            MoveStory(0, 24000);
            TravelStory(); // Real crypt -> Act I court -> village travel and checkpoint writes.
            Assert.IsTrue(Game.IsVillage && Game.Progression.EntryAct == 2);
            MoveStory(0, ArenaSimulation.ReturnPassageZmm);
            CallWorldInteraction("AdvanceCrypt");
            Assert.IsTrue(Game.InCourt && Game.Progression.EntryAct == 2,
                "The real village return passage opens the revisited Act II court");

            Assert.IsTrue(WalkToBellCourtAnchor(Game, CourtLore.BellCourtRestXmm, CourtLore.BellCourtRestZmm),
                "The hero walks to the authored Act II lantern anchor; position=" + Game.PlayerXmm + "," + Game.PlayerZmm);
            Assert.IsTrue(Game.NearCheckpointLantern);
            typeof(ArenaRuntime).GetField("_pendingLantern", Flags).SetValue(_runtime, true);
            TickOnce();
            Assert.IsTrue(Game.CheckpointLanternLit, "The real runtime action lights the court lantern");
            typeof(ArenaRuntime).GetField("_pendingLantern", Flags).SetValue(_runtime, true);
            TickOnce();
            Assert.AreEqual(CourtLore.BellCourtRestXmm, Game.PlayerXmm, "Resting snaps to the authored checkpoint X");
            Assert.AreEqual(CourtLore.BellCourtRestZmm, Game.PlayerZmm, "Resting snaps to the authored checkpoint Z");
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), out var persisted));
            Assert.IsTrue(persisted.InCourt && persisted.EntryAct == 2 && persisted.IsCheckpointLanternLit(Game.CheckpointLanternAreaId),
                "The runtime save adapter persisted the lit Act II court checkpoint");

            Assert.IsTrue(SceneManager.SetActiveScene(_previous));
            yield return SceneManager.UnloadSceneAsync(_scene);
            _scene = SceneManager.CreateScene("AshenEntry");
            Assert.IsTrue(SceneManager.SetActiveScene(_scene));
            _runtime = new GameObject("ActTwo_Court_Reload").AddComponent<ArenaRuntime>();
            _runtime.enabled = false;
            AssertAtBellCourtAnchor(Game, "PlayerPrefs load through ArenaRuntime.Awake");

            typeof(ArenaSimulation).GetMethod("ReceiveBlowFrom", Flags).Invoke(Game,
                new object[] { 9999, Game.PlayerXmm, Game.PlayerZmm - 1000 });
            Assert.IsTrue(Game.GameOver, "The resumed hero actually reaches the death/restart path");
            CallWorldInteraction("Restart");
            AssertAtBellCourtAnchor(Game, "ArenaRuntime.Restart after death");
            Assert.AreEqual(Game.MaxPlayerHealth, Game.PlayerHealth);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), out var restarted));
            Assert.IsTrue(restarted.InCourt && restarted.EntryAct == 2 && restarted.IsCheckpointLanternLit(Game.CheckpointLanternAreaId),
                "The death restart writes the same lit court checkpoint");
            yield return null;
        }

        private static bool WalkToBellCourtAnchor(ArenaSimulation game, long x, long z)
        {
            long[] route = BellCourtRoute(game, x, z);
            if (route.Length == 0) return false;
            int points = route.Length / 2, index = 0, stuck = 0;
            long lastX = game.PlayerXmm, lastZ = game.PlayerZmm;
            for (int tick = 0; tick < 400; tick++)
            {
                if (DistanceSquared(game.PlayerXmm, game.PlayerZmm, x, z) <= 500L * 500L)
                {
                    game.SetMoveInput(0, 0);
                    return true;
                }
                if (tick > 0 && tick % 8 == 0)
                {
                    long[] updated = BellCourtRoute(game, x, z);
                    if (updated.Length > 0) { route = updated; points = route.Length / 2; index = 0; }
                }
                while (index < points - 1 && DistanceSquared(game.PlayerXmm, game.PlayerZmm,
                    route[2 * index], route[2 * index + 1]) < 700L * 700L) index++;
                int aim = System.Math.Min(points - 1, index + (stuck > 2 ? 0 : 2));
                long dx = route[2 * aim] - game.PlayerXmm, dz = route[2 * aim + 1] - game.PlayerZmm;
                long scale = System.Math.Max(1, System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)));
                game.SetMoveInput(dx * 10000 / scale, dz * 10000 / scale);
                game.Step();
                stuck = game.PlayerXmm == lastX && game.PlayerZmm == lastZ ? stuck + 1 : 0;
                lastX = game.PlayerXmm; lastZ = game.PlayerZmm;
            }
            game.SetMoveInput(0, 0);
            return DistanceSquared(game.PlayerXmm, game.PlayerZmm, x, z) <= 500L * 500L;
        }

        private static long[] BellCourtRoute(ArenaSimulation game, long x, long z)
        {
            var penitent = game.Aschbeter;
            return penitent == null || penitent.Down
                ? CourtLayout.Route(game.PlayerXmm, game.PlayerZmm, x, z)
                : CourtLayout.Route(game.PlayerXmm, game.PlayerZmm, x, z, penitent.Xmm, penitent.Zmm, 2400);
        }

        private static long DistanceSquared(long ax, long az, long bx, long bz)
        {
            long dx = ax - bx, dz = az - bz;
            return dx * dx + dz * dz;
        }

        private static void AssertAtBellCourtAnchor(ArenaSimulation game, string phase)
        {
            Assert.IsTrue(game.InCourt && game.Progression.EntryAct == 2 && game.CheckpointLanternLit, phase + ": Act II lit court state");
            Assert.AreEqual(CourtLore.BellCourtRestXmm, game.PlayerXmm, phase + ": player X");
            Assert.AreEqual(CourtLore.BellCourtRestZmm, game.PlayerZmm, phase + ": player Z");
            Assert.AreEqual(CourtLore.BellCourtRestXmm, game.PrevPlayerXmm, phase + ": previous player X");
            Assert.AreEqual(CourtLore.BellCourtRestZmm, game.PrevPlayerZmm, phase + ": previous player Z");
        }
    }
}
