using System;
using System.Collections;
using System.IO;
using System.Reflection;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// Google Play screenshots from the real chapter journey (owner request 2026-11-23): per area the gameplay camera and
    /// one staged view, 1920×1080. Runs only with ASHEN_STORE_OUTPUT set and the licensed art of the live workspace.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        private static void StoreRender(Camera camera, string path)
        {
            const int width = 1920, height = 1080;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            var old = RenderTexture.active; var previous = camera.targetTexture;
            Texture2D tex = null;
            try
            {
                camera.targetTexture = target; camera.aspect = (float)width / height; camera.Render(); RenderTexture.active = target;
                tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0); tex.Apply();
                System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previous; camera.ResetAspect(); RenderTexture.active = old; RenderTexture.ReleaseTemporary(target);
                if (tex) UnityEngine.Object.Destroy(tex);
            }
        }

        private IEnumerator StoreFrame(string output, string area, string key, Vector3 eyeOffset, float height)
        {
            yield return null;
            var camera = Camera.main; Assert.IsNotNull(camera);
            camera.GetComponent<ArenaCameraRig>().SnapToTarget();
            yield return null;
            var position = camera.transform.position; var rotation = camera.transform.rotation; float fov = camera.fieldOfView;
            try
            {
                StoreRender(camera, System.IO.Path.Combine(output, area + "-spiel.png"));
                // A missing anchor fails the capture instead of silently leaving out the staged view.
                var layer = Find("ARE_BuildLayer_" + area);
                Assert.IsNotNull(layer, area + " build layer");
                var anchor = layer.transform.Find(key);
                Assert.IsNotNull(anchor, area + " anchor " + key);
                Vector3 focus = anchor.position + Vector3.up * height;
                camera.transform.position = focus + eyeOffset; camera.transform.LookAt(focus); camera.fieldOfView = 53f;
                StoreRender(camera, System.IO.Path.Combine(output, area + "-szene.png"));
            }
            finally { camera.fieldOfView = fov; camera.transform.SetPositionAndRotation(position, rotation); }
        }

        private static string StoreOutput()
        {
            string output = Environment.GetEnvironmentVariable("ASHEN_STORE_OUTPUT");
            if (string.IsNullOrEmpty(output)) Assert.Ignore("Set ASHEN_STORE_OUTPUT to capture the Google Play screenshots.");
            System.IO.Directory.CreateDirectory(output);
            return output;
        }

        [UnityTest, Category("PrivateArt"), Timeout(1200000)]
        public IEnumerator StoreScreenshotsOfTheCryptVillageRoadAndMill()
        {
            string output = StoreOutput();
            _runtime.enabled = false;
            Assert.AreEqual(1, Game.Progression.EntryAct);
            yield return StoreFrame(output, "krypta", "Bau_b0202_Brazier", new Vector3(2.35f, 1.4f, -3.3f), .42f);
            ArrangeCryptKill();
            CollectCryptLoot();
            MoveStory(0, 24000); TravelStory();
            yield return StoreFrame(output, "aschengrenze", "Bau_b0202_BloodcapBank", new Vector3(-2.02f, 1.12f, -3.15f), .40f);
            var ilyan = Game.Npcs.Find(n => n.Id == 0); ilyan.Xmm = Game.PlayerXmm + 1000; ilyan.Zmm = Game.PlayerZmm;
            yield return StoryAction(HungerAction.HearIlyan);
            MoveStory(0, 24000); TravelStory();
            yield return StoreFrame(output, "aschestrasse", "Bau_b0002_BloodcapBank", new Vector3(2.95f, 1.35f, -3.95f), .6f);
            MoveStory(0, -2000); yield return StoryAction(HungerAction.InspectTrail);
            MoveStory(0, 24000); TravelStory();
            yield return StoreFrame(output, "muehle", "Bau_b0201_StoneOutcrop", new Vector3(-3.5f, 1.65f, -3.1f), .74f);
        }

        [UnityTest, Category("PrivateArt"), Timeout(1200000)]
        public IEnumerator StoreScreenshotsOfTheStoreAndTheHiddenCrypt()
        {
            string output = StoreOutput();
            yield return CompleteSupplyJourney();
            MoveStory(0, 24000); TravelStory();
            yield return StoreFrame(output, "speicher", "Bau_b0004_Brazier", new Vector3(-3.65f, 1.65f, -3.1f), .65f);
            MoveStory(0, 0); MoveStory(-6500, 0); yield return StoryAction(HungerAction.StoreBandage);
            MoveStory(0, 0); MoveStory(0, -3000); MoveStory(6500, -3000); yield return StoryAction(HungerAction.StoreTracks);
            MoveStory(0, -3000); MoveStory(0, 18000); yield return StoryAction(HungerAction.InspectSeal);
            yield return StoryAction(HungerAction.OpenSeal); MoveStory(0, 24000); TravelStory();
            yield return StoreFrame(output, "verborgene-krypta", "Bau_b0003_CryptArch", new Vector3(1.9f, 1.15f, -6.9f), 1.8f);
        }

        /// <summary>The game's own chase camera at the place the wanderer stands, without a staged view.</summary>
        private IEnumerator StoreGameView(string output, string name)
        {
            typeof(ArenaRuntime).GetMethod("UpdatePresentation", Flags).Invoke(_runtime, new object[] { 1f });
            yield return null;
            var camera = Camera.main; Assert.IsNotNull(camera);
            camera.GetComponent<ArenaCameraRig>().SnapToTarget();
            yield return null;
            StoreRender(camera, System.IO.Path.Combine(output, name + "-spiel.png"));
        }

        /// <summary>Rotwellen (owner request 2026-12-08): the harbour of the red clan and the road up to the Klippenburg.</summary>
        [UnityTest, Category("PrivateArt"), Timeout(1200000)]
        public IEnumerator StoreScreenshotsOfRotwellen()
        {
            string output = StoreOutput();
            InstallJourneyStationFixture(); yield return null; DungeonProject();
            FjordMove(-10, -4); FjordMove(-18, -4); FjordMove(-42, -4);
            Assert.AreEqual(FjordPlace.Village, Game.FjordPlace);
            yield return null; DungeonProject();
            yield return StoreGameView(output, "rotwellen-hafen");
            FjordMove(-42, 14); FjordMove(-42, 55);
            Assert.AreEqual(FjordPlace.CastleRoad, Game.FjordPlace);
            yield return null; DungeonProject();
            yield return StoreGameView(output, "rotwellen-klippenweg");
        }

        /// <summary>Aschenwacht at night (owner request 2026-12-08): the Totenhain from its central lane.</summary>
        [UnityTest, Category("PrivateArt"), Timeout(1200000)]
        public IEnumerator StoreScreenshotsOfAschenwacht()
        {
            string output = StoreOutput();
            yield return SceneManager.LoadSceneAsync("AshenEntry", LoadSceneMode.Additive);
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/AshenEntry.unity");
            Assert.IsTrue(scene.IsValid() && scene.isLoaded);
            Assert.IsTrue(SceneManager.SetActiveScene(scene));
            yield return SceneManager.UnloadSceneAsync(_scene);
            _scene = scene;
            _runtime = new GameObject("Store_Aschenwacht_Runtime").AddComponent<ArenaRuntime>();
            _runtime.enabled = false;
            Assert.AreEqual(3, ArrangeCryptKill().Kills);
            CollectCryptLoot();
            MoveStory(0, 24000);
            CallWorldInteraction("AdvanceCrypt");
            Assert.IsTrue(Game.InCourt);
            Assert.IsTrue(WalkCourt(-60000, 2500, 500, 2600), "The Totenhain is reached on foot");
            yield return StoreGameView(output, "aschenwacht-totenhain");
        }
            /// <summary>Immergrün (owner request 2026-12-10, two new pictures for the Play release): the king on his throne, and
        /// the city watch at Torschluss around the hero who stays. The king is in the castle, the watch in the streets.</summary>
        [UnityTest, Category("PrivateArt"), Timeout(1200000)]
        public IEnumerator StoreScreenshotsOfImmergruen()
        {
            string output = StoreOutput();
            InstallJourneyStationFixture(); MoveStory(0, 18000); TravelStory(); yield return null;
            Assert.IsNotNull(NativeJourneyMaps.City, "Immergrün's private map and art");
            Assert.IsNotNull(NativeJourneyMaps.Castle, "Immergrün's separate private castle map and art");
            SetSkyTicks(WorldSkyClock.TicksPerDay / 6);   // day
            var route = Game.JourneyGeometry;
            PlaceHero(route.ForwardX, route.ForwardZ); TravelStory(); yield return null;
            Assert.IsTrue(Game.InImmergruen);
            var streets = (ImmergruenLayout)Game.JourneyGeometry;
            Assert.IsTrue(streets.HasGate && Game.CityGateOpen && !Game.CityGuardsCalled);
            Assert.IsTrue(TryReachTownGate(streets, Game.PlayerXmm, Game.PlayerZmm, out long gateX, out long gateZ));
            PlaceHero(gateX, gateZ);
            for (int i = 0; i < 4 && !Game.InImmergruenCastle; i++) { TickOnce(); yield return null; }
            Assert.IsTrue(Game.InImmergruenCastle, "The throne belongs to the separate castle");
            var hall = (ImmergruenLayout)Game.JourneyGeometry;
            var at = hall.Map.FindPoi("throne");
            Assert.IsNotNull(at, "The private castle bake names the throne");
            long x = at.Xmm, z = at.Zmm;
            // Before the throne, down the hall: the king faces ImmergruenThroneYaw.
            float yaw = (float)typeof(ArenaRuntime).GetField("ImmergruenThroneYaw", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null) * Mathf.Deg2Rad;
            for (long d = 7000; d >= 2000; d -= 500)
            {
                long cx = at.Xmm + (long)(Mathf.Sin(yaw) * d), cz = at.Zmm + (long)(Mathf.Cos(yaw) * d);
                if (Game.CanStand(cx, cz)) { x = cx; z = cz; break; }
            }
            Assert.IsTrue(x != at.Xmm || z != at.Zmm, "A place to stand before the throne");
            PlaceHero(x, z); TickOnce();
            yield return null; yield return null;
            var seat = GameObject.Find("Immergruen_KingOnThrone"); Assert.IsNotNull(seat);
            Vector3 forward = seat.transform.forward, right = seat.transform.right, focus = seat.transform.position + Vector3.up * 1.15f;
            yield return StoreStaged(output, "immergruen-thronsaal", focus + forward * 4.6f - right * 1.5f + Vector3.up * .45f, focus + right * .3f, 46f);

            // The Torschluss and the city watch apply in the streets, not in the hall.
            PlaceHero(hall.ReturnX, hall.ReturnZ);
            for (int i = 0; i < 4 && Game.InImmergruenCastle; i++) { TickOnce(); yield return null; }
            Assert.IsTrue(Game.InImmergruen && !Game.InImmergruenCastle, "Back at the city gate");
            SetSkyTicks(VillageEconomyRules.NightStart); TickOnce();
            yield return StoryAction(HungerAction.DefyImmergruenCurfew);
            TickOnce(); yield return null;
            Assert.IsTrue(Game.CityGuardsCalled);
            var actor = (Transform)typeof(ArenaRuntime).GetField("_hero", Flags).GetValue(_runtime);
            var watch = GameObject.Find("Enemy_" + ArenaSimulation.CityGuardFirstId);
            Assert.IsNotNull(actor); Assert.IsNotNull(watch, "The city watch has an actual figure");
            Vector3 hero = actor.position, guard = watch.transform.position;
            forward = Vector3.ProjectOnPlane(guard - hero, Vector3.up).normalized;
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            right = Vector3.Cross(Vector3.up, forward);
            yield return StoreStaged(output, "immergruen-stadtwache", hero + forward * 3.2f + right * 2.8f + Vector3.up * 2.3f, Vector3.Lerp(hero, guard, .45f) + Vector3.up * 1f, 58f);
        }

        /// <summary>One staged picture: the camera set by hand for the frame, then put back.</summary>
        private IEnumerator StoreStaged(string output, string name, Vector3 eye, Vector3 focus, float fov)
        {
            typeof(ArenaRuntime).GetMethod("UpdatePresentation", Flags).Invoke(_runtime, new object[] { 1f });
            yield return null;
            var camera = Camera.main; var keptPosition = camera.transform.position; var keptRotation = camera.transform.rotation; float keptFov = camera.fieldOfView;
            var rig = camera.GetComponent<ArenaCameraRig>(); bool rigOn = rig.enabled;
            try
            {
                rig.enabled = false;
                camera.transform.position = eye; camera.transform.LookAt(focus); camera.fieldOfView = fov;
                StoreRender(camera, System.IO.Path.Combine(output, name + "-spiel.png"));
            }
            finally { rig.enabled = rigOn; camera.fieldOfView = keptFov; camera.transform.SetPositionAndRotation(keptPosition, keptRotation); }
        }
    }
}
