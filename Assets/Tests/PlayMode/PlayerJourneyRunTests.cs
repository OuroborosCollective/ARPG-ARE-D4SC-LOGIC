using System.Collections;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// The first chapter played end to end with nothing but a phone's stick and taps (owner request 2026-11-23): crypt,
    /// Aschengrenze, Aschestraße, the mill, back to the village for the supply decision and up to the mill again.
    /// Nothing is moved, healed or called behind the game's back. After every passage the app is closed and reopened,
    /// so each area has to come back from its save alone.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        /// <summary>
        /// One Core tick per frame. Keep input sampling at the same cadence as the 100 ms simulation tick; render
        /// throttling below reduces graphics work without skipping a new input decision between simulation steps.
        /// </summary>
        private const float PlayerRunFrame = .1f;
        /// <summary>Draw the stamp view on every fifth frame; the run checks state and HUD hit tests, not pixels.</summary>
        private const int PlayerRunRenderEvery = 5;
        private RenderTexture _stampView;
        private StampViewThrottle _stampThrottle;

        /// <summary>
        /// Draw the 3D view into a stamp-sized picture. The server has no graphics card, and a full-size picture per frame
        /// would stretch the run to an hour; play, HUD hit tests, saves and every Update still run unchanged, and the
        /// camera itself renders only every <see cref="PlayerRunRenderEvery"/> frames.
        /// </summary>
        private void DrawStampSized()
        {
            var camera = CurrentCamera();
            if (camera == null) return;
            if (_stampView == null) _stampView = new RenderTexture(192, 108, 16) { name = "PlayerRun_StampView" };
            camera.targetTexture = _stampView;
            // The shadow map is drawn at full resolution whatever the picture size; the stamp view needs none.
            var urp = camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (urp != null) urp.renderShadows = false;
            if (_stampThrottle == null)
            {
                _stampThrottle = new GameObject("PlayerRun_StampThrottle").AddComponent<StampViewThrottle>();
                _stampThrottle.Every = PlayerRunRenderEvery;
                _stampThrottle.CameraOf = CurrentCamera;
            }
        }

        private Camera CurrentCamera() =>
            _runtime != null ? (Camera)typeof(ArenaRuntime).GetField("_camera", Flags).GetValue(_runtime) : null;

        /// <summary>Switches the runtime's camera on only on every n-th frame; a reopened app builds a new camera.</summary>
        private sealed class StampViewThrottle : MonoBehaviour
        {
            public int Every = 1;
            public System.Func<Camera> CameraOf;

            private void Update()
            {
                var camera = CameraOf?.Invoke();
                if (camera != null) camera.enabled = Every <= 1 || Time.frameCount % Every == 0;
            }
        }

        [UnityTest, Category("PlayerRun"), Timeout(3600000)]
        public IEnumerator APlayerFinishesTheMillChapterWithStickAndTapsAlone()
        {
            Vector2? hud = ArenaRuntime.HudScreenOverride;
            var player = new JourneyPlayer(() => _runtime, 12000);
            ArenaRuntime.HudScreenOverride = new Vector2(1920f, 1080f);
            PlayerDevice.Scripted = player.Phone;
            Time.captureDeltaTime = PlayerRunFrame;
            DrawStampSized();
            try
            {
                Assert.AreEqual(1, player.Game.Progression.EntryAct, "a new game starts in the crypt");
                player.Note("new game");

                // Act I: clear the crypt, pick up what falls, leave through the north passage.
                yield return player.Settle();
                yield return player.FightAll("crypt");
                yield return player.PickUpAll();
                yield return player.Travel("crypt passage", ArenaSimulation.PassageZmm, 1);
                Assert.IsTrue(player.Game.InCourt, "the cleared crypt opens into Aschenwacht");
                yield return ReopenApp(player, "crypt to Aschenwacht");

                // Aschenwacht: walk the forecourt and the bell court on foot and leave through the bell tower's door.
                yield return player.Travel("bell tower door", CourtLayout.ExitXmm, CourtLayout.ExitZmm, 2);
                yield return ReopenApp(player, "Aschenwacht to village");

                // Act II: listen to the arrival, then ask Ilyan about his secret.
                yield return player.Settle();
                yield return player.Story(HungerAction.HearIlyan, () => NpcSpot(player, 0), 1800,
                    () => player.Game.Progression.HungerStage >= 1);
                yield return player.Travel("village north gate", ArenaSimulation.PassageZmm, 3);
                yield return ReopenApp(player, "village to ash road");

                // Act III: read the waymark, save the hunter from the bear, walk on to the mill.
                yield return player.Settle();
                yield return player.Story(HungerAction.InspectTrail, () => new Vector2Int(0, -2000), 1500,
                    () => player.Game.Progression.HungerStage >= 2);
                yield return player.RescueHunter();
                yield return player.Travel("road to the mill", ArenaSimulation.PassageZmm, 4);
                yield return ReopenApp(player, "ash road to mill");

                // Act IV: search the shelter, then go back to the village with what was found.
                yield return player.Settle();
                yield return player.Story(HungerAction.InspectShelter, () => new Vector2Int(-4000, -2000), 1500,
                    () => player.Game.Progression.HungerStage >= 3);
                yield return player.Travel("mill south path", ArenaSimulation.ReturnPassageZmm, 3);
                yield return ReopenApp(player, "mill to ash road");
                yield return player.Travel("ash road south", ArenaSimulation.ReturnPassageZmm, 2);
                yield return ReopenApp(player, "ash road to village");

                // Act II again: keep Ilyan's secret and refill Mara's store, or keep silent if the rations are short.
                yield return player.Settle();
                var social = player.Game.Progression.Social;
                bool refill = social.Provisions >= SocialLedger.CampCapacity - social.CampProvisions;
                yield return player.Story(refill ? HungerAction.Replace : HungerAction.Protect,
                    () => NpcSpot(player, refill ? SocialLedger.MaraNpcId : 0), 1800,
                    () => player.Game.Progression.SupplyChoice != HungerChoice.Undecided);
                yield return player.Travel("village north gate", ArenaSimulation.PassageZmm, 3);
                yield return ReopenApp(player, "village to ash road (second time)");
                yield return player.Travel("road to the mill", ArenaSimulation.PassageZmm, 4);
                yield return ReopenApp(player, "ash road to mill (second time)");

                // Act IV again: one bed is empty. The chapter ends and Orsel trusts the player.
                yield return player.Settle();
                yield return player.Story(HungerAction.InspectBeds, () => new Vector2Int(-4000, 5000), 1500,
                    () => player.Game.Progression.HungerStage >= 4);
                var p = player.Game.Progression;
                Assert.AreEqual(4, p.EntryAct);
                Assert.AreEqual(4, p.HungerStage, "the mill chapter is complete");
                Assert.AreEqual(refill ? HungerChoice.Replace : HungerChoice.Protect, p.SupplyChoice);
                Assert.IsTrue(p.Road.Rescued && p.Road.FavorClaimed, "the hunter lives and was thanked");
                Assert.IsTrue(p.Village.OrselTeachesUnlocked, "after the mill Orsel offers her teachings");
                yield return ReopenApp(player, "chapter end", atPassage: false);
                Assert.AreEqual(4, player.Game.Progression.HungerStage, "the finished chapter survives a restart of the app");
                player.Note("chapter complete · deaths " + player.Deaths + " · story taps " + player.StoryTaps + " · taps " + player.Phone.TapCount);
            }
            finally
            {
                PlayerDevice.Scripted = null;
                ArenaRuntime.HudScreenOverride = hud;
                Time.captureDeltaTime = 0f;
                if (_stampThrottle != null) { Object.Destroy(_stampThrottle.gameObject); _stampThrottle = null; }
                var camera = CurrentCamera();
                if (camera != null) camera.enabled = true;
                if (camera != null && camera.targetTexture == _stampView) camera.targetTexture = null;
                if (_stampView != null) { _stampView.Release(); Object.Destroy(_stampView); _stampView = null; }
                TestContext.WriteLine(string.Join("\n", player.Trail));
            }
        }

        /// <summary>Where a village figure stands right now.</summary>
        private static Vector2Int NpcSpot(JourneyPlayer player, int id)
        {
            var npc = player.Game.Npcs.Find(n => n.Id == id);
            Assert.IsNotNull(npc, "figure " + id + " is not in the village: " + player.Describe());
            return new Vector2Int((int)npc.Xmm, (int)npc.Zmm);
        }

        /// <summary>
        /// Close the app and open it again: the save alone must bring the player back. Right after a passage the player
        /// stands at the passage. At the beds the regional combat-v2 run has a
        /// movement checkpoint. Older non-regional runs resume at the entrance.
        /// </summary>
        private IEnumerator ReopenApp(JourneyPlayer player, string passage, bool atPassage = true)
        {
            player.Phone.LiftAll();
            yield return player.Frame();
            var before = player.Game;
            var p = before.Progression;
            int act = p.EntryAct, stage = p.HungerStage;
            var items = new ulong[p.Items.Count];
            for (int i = 0; i < items.Length; i++) items[i] = p.Items[i].StableHash;
            var provisions = p.Social.Provisions;
            var choice = p.SupplyChoice;
            bool rescued = p.Road.Rescued, thanked = p.Road.FavorClaimed;
            long x = before.PlayerXmm, z = before.PlayerZmm;
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), NativeJourneyMaps, out var saved),
                passage + ": the checkpoint written at the passage reads back");
            Assert.AreEqual(act, saved.EntryAct, passage + ": the save holds the new area");
            // Determine the contract from the live route, never from whether
            // the writer happened to emit the expected section.
            bool millStep = !atPassage && before.CombatV2 && before.RegionalMap != null;
            if (millStep)
            {
                Assert.AreEqual(4, act);
                Assert.AreEqual(4, stage);
                Assert.IsTrue(x != player.ArrivalX || z != player.ArrivalZ, "The beds are not the arrival point");
                Assert.IsTrue(saved.TryGetSection("street.step", out _), "Missing mill movement checkpoint");
                var catalog = (LootCatalog)typeof(ArenaSimulation).GetField("_lootCatalog", Flags).GetValue(before);
                var cold = new ArenaSimulation(saved.HealthCheckpointSeedOr(0), saved,
                    saved.UnlockedCryptDepth, catalog, NativeJourneyMaps);
                Assert.IsTrue(cold.ResumeHealthCheckpoint(), "Invalid mill health checkpoint");
                Assert.AreEqual(x, cold.PlayerXmm, "Primary did not record the last step (x)");
                Assert.AreEqual(z, cold.PlayerZmm, "Primary did not record the last step (z)");
                Assert.AreEqual(before.PlayerHealth, cold.PlayerHealth, "Health changed in the primary");
                TestContext.WriteLine($"MILL878 arrival=({player.ArrivalX},{player.ArrivalZ}) live=({x},{z}) " +
                    $"primary=({cold.PlayerXmm},{cold.PlayerZmm})");
            }
            foreach (var root in _scene.GetRootGameObjects()) Object.Destroy(root);
            yield return null;
            _runtime = new GameObject("Player_Run_Runtime").AddComponent<ArenaRuntime>();
            DrawStampSized();
            yield return null;
            var after = player.Game;
            var q = after.Progression;
            Assert.AreEqual(act, q.EntryAct, passage + ": reopened in the same area");
            Assert.AreEqual(stage, q.HungerStage, passage + ": the story stage survives");
            Assert.AreEqual(choice, q.SupplyChoice, passage + ": the supply decision survives");
            var carried = new ulong[q.Items.Count];
            for (int i = 0; i < carried.Length; i++) carried[i] = q.Items[i].StableHash;
            CollectionAssert.AreEqual(items, carried, passage + ": the same carried items survive, in the same order");
            Assert.AreEqual(provisions, q.Social.Provisions, passage + ": the rations survive");
            Assert.AreEqual(rescued, q.Road.Rescued, passage + ": the hunter's fate survives");
            Assert.AreEqual(thanked, q.Road.FavorClaimed, passage + ": the hunter's thanks survive");
            if (millStep)
            {
                Assert.AreEqual(before.PlayerHealth, after.PlayerHealth, "Health changed after reopening at the beds");
                Assert.IsTrue(q.Village.OrselTeachesUnlocked, "Orsel's lesson survives reopening");
                TestContext.WriteLine($"MILL878 reopened=({after.PlayerXmm},{after.PlayerZmm})");
            }
            else if (!atPassage) { x = player.ArrivalX; z = player.ArrivalZ; }
            string where = atPassage ? "where the passage left them" : millStep ?
                "at the last step by the beds" : "at the area's checkpoint, where its passage put them";
            Assert.AreEqual(x, after.PlayerXmm, passage + ": the player stands " + where + " (x)");
            Assert.AreEqual(z, after.PlayerZmm, passage + ": the player stands " + where + " (z)");
            player.Note("app closed and reopened after " + passage);
        }
    }
}
