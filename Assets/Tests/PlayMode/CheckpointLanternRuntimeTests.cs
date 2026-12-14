using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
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
            var progress = CharacterProgression.CreateEntryProfile();
            Assert.IsTrue(progress.EnterVillage());
            progress.UseCombatV2();
            progress.Houses.Complete(VillagePlace.Smithy);
            Assert.IsTrue(CharacterProgression.TryLoad(progress.SaveString(), out var villageProgress));
            var village = new ArenaSimulation(33, villageProgress, System.Numerics.BigInteger.One, LootCatalog.Version2);
            village.SetMoveInput(0, -10000);
            for (int tick = 0; tick < 80 && !village.AtAnyPassage; tick++) village.Step();
            village.SetMoveInput(0, 0);
            Assert.IsTrue(village.AtAnyPassage, "The returning hero reaches the actual village passage");
            var court = village.TryTraversePassage();
            Assert.IsNotNull(court);
            Assert.IsTrue(court.InCourt && court.Progression.EntryAct == 2);
            typeof(ArenaRuntime).GetMethod("InstallNewRun", Flags).Invoke(_runtime, new object[] { court, "Act II court return" });

            Assert.IsTrue(WalkToBellCourtAnchor(Game, CourtLore.BellCourtRestXmm, CourtLore.BellCourtRestZmm),
                "The hero walks to the authored Act II lantern anchor");
            Assert.IsTrue(Game.NearCheckpointLantern);
            typeof(ArenaRuntime).GetField("_pendingLantern", Flags).SetValue(_runtime, true);
            TickOnce();
            Assert.IsTrue(Game.CheckpointLanternLit, "The real runtime action lights the court lantern");
            typeof(ArenaRuntime).GetField("_pendingLantern", Flags).SetValue(_runtime, true);
            TickOnce();
            Assert.AreEqual(CourtLore.BellCourtRestXmm, Game.PlayerXmm, "Resting snaps to the authored checkpoint X");
            Assert.AreEqual(CourtLore.BellCourtRestZmm, Game.PlayerZmm, "Resting snaps to the authored checkpoint Z");
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), out var persisted));
            Assert.IsTrue(persisted.InCourt && persisted.EntryAct == 2 && persisted.CheckpointLanternLit,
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
            Assert.IsTrue(restarted.InCourt && restarted.EntryAct == 2 && restarted.CheckpointLanternLit,
                "The death restart writes the same lit court checkpoint");
            yield return null;
        }

        private static bool WalkToBellCourtAnchor(ArenaSimulation game, long x, long z)
        {
            for (int tick = 0; tick < 200; tick++)
            {
                long dx = x - game.PlayerXmm, dz = z - game.PlayerZmm;
                if (System.Math.Abs(dx) < 600 && System.Math.Abs(dz) < 600)
                {
                    game.SetMoveInput(0, 0);
                    return true;
                }
                game.SetMoveInput(System.Math.Abs(dx) < 500 ? 0 : System.Math.Sign(dx) * 10000,
                    System.Math.Abs(dz) < 500 ? 0 : System.Math.Sign(dz) * 10000);
                game.Step();
            }
            game.SetMoveInput(0, 0);
            return false;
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
