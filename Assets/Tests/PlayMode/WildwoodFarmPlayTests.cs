#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class HauntedMansionRouteTests
    {
        private void ReadMansionGuardFrame(GameObject actor)
        {
            var camera = Field<Camera>("_camera");
            var prior = camera.transform.position; var rotation = camera.transform.rotation; float fov = camera.fieldOfView;
            const string shot = "Wildwood-Herrenhaus-Wache";
            try
            {
                // A real approach leaves the character and the guard two or three metres apart. The eye is an over-shoulder view from inside the room.
                long dx = Land.Xmm - Land.EncounterX(5), dz = Land.Zmm - Land.EncounterZ(5);
                for (int j = 0; j < 6 && (dx * dx + dz * dz < 2000L * 2000 || dx * dx + dz * dz > 3000L * 3000); j++)
                {
                    long sign = dx * dx + dz * dz < 2000L * 2000 ? 1 : -1;
                    long length = FixedMath.IntegerSqrt(dx * dx + dz * dz);
                    Assert.Greater(length, 0);
                    StepLand(sign * dx * 10000 / length, sign * dz * 10000 / length);
                    dx = Land.Xmm - Land.EncounterX(5); dz = Land.Zmm - Land.EncounterZ(5);
                }
                long spacing = FixedMath.IntegerSqrt(dx * dx + dz * dz);
                Assert.That(spacing, Is.InRange(2000L, 3000L));
                Vector3 foot = actor.transform.GetChild(0).position;
                Vector3 hero = Field<Transform>("_hero").position - Vector3.up * 1.05f;
                Vector3 toward = foot - hero; toward.y = 0f; toward.Normalize();
                Vector3 shoulder = Vector3.Cross(Vector3.up, toward);
                camera.transform.position = hero + Vector3.up * 1.64f - toward * .83f + shoulder * .84f;
                camera.transform.LookAt(foot + Vector3.up * 1.13f); camera.fieldOfView = 61f;
                var hook = GameObject.Find("Mansion · Wandleuchte der Wache");
                Assert.IsNotNull(hook, "A fixture on the physical room wall must supply the light.");
                var roomLight = hook.GetComponentInChildren<Light>(); Assert.IsNotNull(roomLight);
                Assert.IsTrue(roomLight.enabled && roomLight.type == LightType.Point && roomLight.shadows == LightShadows.None);
                Assert.AreEqual("Mansion_Hivemind", hook.transform.parent.name);
                Assert.Less(Vector3.Distance(roomLight.transform.position, foot + Vector3.up), roomLight.range);
                Assert.Less(Vector3.Distance(roomLight.transform.position, hero + Vector3.up), roomLight.range);
                Assert.IsTrue(hook.GetComponentsInChildren<Renderer>(true).Any(r => r.enabled && r is MeshRenderer &&
                    r.gameObject != roomLight.gameObject && r.gameObject.name != "Eisenarm an der Nordwand"), "The acquired lantern has a physical rendered housing.");
                TestContext.WriteLine("MANSION_WALL_LIGHT position=" + roomLight.transform.position + " guardDistance=" +
                    Vector3.Distance(roomLight.transform.position, foot + Vector3.up) + " heroDistance=" + Vector3.Distance(roomLight.transform.position, hero + Vector3.up));
                var frustum = GeometryUtility.CalculateFrustumPlanes(camera);
                var renderers = actor.GetComponentsInChildren<Renderer>(true);
                var visible = renderers.Where(r => r.enabled && r.gameObject.activeInHierarchy && !r.forceRenderingOff &&
                    (camera.cullingMask & (1 << r.gameObject.layer)) != 0 && GeometryUtility.TestPlanesAABB(frustum, r.bounds)).ToArray();
                string geometry = string.Join(", ", renderers.Select(r => r.name + "=" + r.bounds.center + "/" + r.bounds.size +
                    "/layer" + r.gameObject.layer + "/off" + r.forceRenderingOff));
                var look = (foot + Vector3.up * 1.13f) - camera.transform.position;
                string hits = string.Join(", ", Physics.RaycastAll(camera.transform.position, look.normalized, look.magnitude).OrderBy(h => h.distance)
                    .Select(h => h.collider.name + "@" + h.distance.ToString("0.00")));
                TestContext.WriteLine("MANSION_GUARD_GEOMETRY spacing=" + spacing + " hero=" + hero + " foot=" + foot + " eye=" + camera.transform.position +
                    " mask=" + camera.cullingMask + " eligible=" + visible.Length + "/" + renderers.Length + " blockers=" + hits + " meshes=" + geometry);
                Assert.Greater(visible.Length, 0, "The live actor must have an active, unmasked and uncensored renderer inside the actual camera frustum.");
                Color32[] lit = Photograph(camera, shot);
                actor.SetActive(false);
                Color32[] plate = Photograph(camera, shot + "-Messung-ohne-Figur");
                int affected = 0, readable = 0;
                for (int i = 0; i < lit.Length; i++)
                {
                    var a = lit[i]; var b = plate[i];
                    if (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) <= 12) continue;
                    affected++;
                    if (Mathf.Max(a.r, Mathf.Max(a.g, a.b)) >= 30) readable++;
                }
                TestContext.WriteLine("MANSION_GUARD_PIXELS guard=" + affected + " visible=" + readable + " total=" + lit.Length);
                string output = System.Environment.GetEnvironmentVariable("NIGHT_PROOF");
                if (!string.IsNullOrEmpty(output))
                {
                    var src = System.IO.Path.Combine(Application.temporaryCachePath, "AshenCryptMansion", shot + ".jpg");
                    System.IO.Directory.CreateDirectory(output);
                    System.IO.File.Copy(src, System.IO.Path.Combine(output, shot + ".jpg"), true);
                }
                Assert.Greater(affected, 320, "The real guard changes the native camera silhouette.");
                Assert.Greater(readable, 150, "Even the dark room must expose lit areas of the actual guard in the render.");
            }
            finally { if (actor) actor.SetActive(true); camera.transform.SetPositionAndRotation(prior, rotation); camera.fieldOfView = fov; }
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator WildwoodMansionGuardUsesThePurchasedFloorAndSurvivesSceneReload()
        {
            var fixture = CharacterProgression.CreateEntryProfile();
            Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("EnterVillage", Hidden).Invoke(fixture, null));
            fixture.Social.EnableForge();
            var village = new ArenaSimulation(0xA11CE2026UL, fixture);
            Assert.IsTrue(village.CompleteArrivalScene());
            village.SetMoveInput(10000, 0); for (int i = 0; i < 52 && village.PlayerXmm < 19500; i++) village.Step();
            village.SetMoveInput(0, 10000); for (int i = 0; i < 52 && village.PlayerZmm < -350; i++) village.Step();
            village.SetMoveInput(0, 0);
            var route = new ResourceLandExpedition(Resources.Load<TextAsset>("ARE/ResourceLand/Wildwood").bytes);
            Assert.IsTrue(route.TryBind(village));
            void Go(int dx, int dz, int count) { for (int i = 0; i < count; i++) route.Step(dx, dz, 10000); }
            foreach (var run in WalkToMansion.Split(' ')) Go(run[0] == 'E' ? 10000 : run[0] == 'W' ? -10000 : 0,
                run[0] == 'N' ? 10000 : run[0] == 'S' ? -10000 : 0, int.Parse(run.Substring(1), System.Globalization.CultureInfo.InvariantCulture));
            // The new house (#280): over the forecourt onto the porch, in at the keeper, through the hall into the side chamber.
            void Legs(int[][] legs) { foreach (var leg in legs) Go(leg[0], leg[1], leg[2]); }
            Legs(AreArpg.TestFixtures.MansionRouteFixture.OntoOldApproach); Legs(AreArpg.TestFixtures.MansionRouteFixture.Forecourt);
            Legs(AreArpg.TestFixtures.MansionRouteFixture.Keeper); Assert.IsTrue(route.TrySetMansion(true));
            Legs(AreArpg.TestFixtures.MansionRouteFixture.Hall);
            foreach (var leg in AreArpg.TestFixtures.MansionRouteFixture.SideChamber)
                for (int i = 0; i < leg[2] && route.ActiveEncounterIndex != 5; i++) route.Step(leg[0], leg[1], 10000);
            Assert.AreEqual(5, route.ActiveEncounterIndex);
            PlayerPrefs.SetString(Slot, fixture.SaveString()); PlayerPrefs.DeleteKey(Keys[1]); PlayerPrefs.Save();
            Boot(); yield return WaitForZone();
            var guard = Land.EncounterAt(5);
            var actor = GameObject.Find("Wildwood · " + guard.Name); Assert.IsNotNull(actor);
            // Owner decision 2026-12-09: the Hüter is the owner's Rustbound Sentinel with an axe in his right hand. The figure is optional
            // private art: without it the presentation falls back to Enemy<Kind> (or a capsule), and the floor checks below still run.
            if (PassiveArtVisuals.Has(guard.Art))
            {
                var figure = actor.GetComponentsInChildren<Animator>(true).SingleOrDefault(a => a.avatar != null && a.avatar.isHuman);
                Assert.IsNotNull(figure, "The Hüter is a humanoid figure.");
                Assert.AreEqual("Rustbound_Sentinel", figure.name, "The Hüter wears the owner's Rustbound Sentinel.");
                var axe = actor.GetComponentsInChildren<Transform>(true).SingleOrDefault(t => t.name == "Waffe_axe_2hl_newbie.1");
                Assert.IsNotNull(axe, "The Hüter carries his axe.");
                Assert.AreSame(figure.GetBoneTransform(HumanBodyBones.RightHand), axe.parent, "The axe is in his right hand.");
            }
            else Debug.Log("Wildwood guard art " + guard.Art + " is not provisioned; the Hüter uses the fallback figure.");
            var house = GameObject.Find("Mansion_Hivemind"); Assert.IsNotNull(house, "The new house (#280) stands in the Wildwood.");
            var offset = (Vector3)typeof(ArenaRuntime).GetField("ResourceLandOffset", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
            void CheckFeet()
            {
                var foot = actor.transform.GetChild(0).position;
                var boards = house.transform.Find("Boeden").GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled && r.gameObject.activeInHierarchy &&
                    r.bounds.min.x <= foot.x && r.bounds.max.x >= foot.x && r.bounds.min.z <= foot.z && r.bounds.max.z >= foot.z).ToArray();
                // The new house (#280) has an upper storey above the side chamber: only the boards of the guard's own storey count.
                var storey = boards.Where(b => Mathf.Abs(b.bounds.max.y - foot.y) < .3f).ToArray();
                Assert.IsNotEmpty(storey, "The side chamber's own boards lie right below the live guard at " + foot + ", not only the upper floor above him.");
                float low = storey.Min(b => b.bounds.max.y), high = storey.Max(b => b.bounds.max.y);
                Assert.That(foot.y, Is.InRange(low - .035f, high + .035f), "The actor stands on the house's boards, neither sunk into them nor floating.");
                Assert.That(Land.EncounterHeight(5) * .001f + offset.y, Is.InRange(low - .035f, high + .035f), "The rules carry the guard at the floor's height.");
                Assert.IsTrue(actor.GetComponentsInChildren<Renderer>(true).Any(r => r.enabled && r.sharedMaterials.Any(m => m && m.shader && m.shader.isSupported)),
                    "The guard's purchased material has an enabled supported shader in the actual scene.");
            }
            CheckFeet();
            ReadMansionGuardFrame(actor);
            // An artist can replace a view independently; the living character and its ledger remain owned by the expedition.
            var coins = _runtime.Simulation.Progression.Social.Coins;
            Object.Destroy(actor); yield return null; StepLand(0, 0);
            actor = GameObject.Find("Wildwood · " + guard.Name); Assert.IsNotNull(actor); CheckFeet();
            // The currently loaded body is not the lifetime of the encounter. Return no rewards and rebind after an external additive unload.
            var oldRoute = Land; var oldSeed = _runtime.Simulation.Progression.ResourceLandRoute.Value.VillageSeed;
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
            var content = _runtime.transform.Find("Wildwood exterior");
            Assert.IsNotNull(content);
            Assert.AreEqual(_village, content.gameObject.scene);
            Object.Destroy(content.gameObject);
            yield return null;
#else
            var zone = actor.scene;
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(_village);
            var unload = UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(zone); Assert.IsNotNull(unload); yield return unload;
#endif
            for (int i = 0; i < 1200 && (Land == oldRoute || Land == null || Field<bool>("_resourceBusy")); i++) yield return null;
            Assert.IsNotNull(Land); Assert.AreNotSame(oldRoute, Land); Assert.AreEqual(5, Land.ActiveEncounterIndex);
            Assert.AreEqual(oldSeed, _runtime.Simulation.Progression.ResourceLandRoute.Value.VillageSeed);
            Assert.AreEqual(coins, _runtime.Simulation.Progression.Social.Coins);
            Assert.IsTrue(ResourceLandPlayTests.ForestRoots(_runtime).Any(root => root.name == "Wildwood"));
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator WildwoodNightFarmPersistsDamageCoinsAndPhysicalReentry()
        {
            var fixture = CharacterProgression.CreateEntryProfile();
            Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("EnterVillage", Hidden).Invoke(fixture, null));
            fixture.Social.EnableForge();
            Assert.IsTrue(new ArenaSimulation(9863, fixture).CompleteArrivalScene());
            PlayerPrefs.SetString(Slot, fixture.SaveString()); PlayerPrefs.DeleteKey(Keys[1]); PlayerPrefs.Save();
            Boot();
            bool Strike() => (bool)typeof(ArenaRuntime).GetMethod("QueueWildwoodStrike", Hidden).Invoke(_runtime, null);
            bool Roll() => (bool)typeof(ArenaRuntime).GetMethod("QueueWildwoodDodge", Hidden).Invoke(_runtime, null);
            var game = _runtime.Simulation;
            game.SetMoveInput(10000, 0); for (int i = 0; i < 52 && game.PlayerXmm < 19500; i++) game.Step();
            game.SetMoveInput(0, 10000); for (int i = 0; i < 52 && game.PlayerZmm < -350; i++) game.Step();
            game.SetMoveInput(0, 0);
            Assert.IsFalse(Strike()); Assert.IsTrue(Gate()); yield return WaitForZone();
            Assert.IsFalse(Strike()); Assert.IsFalse(Roll());
            for (int i = 0; i < 27; i++) StepLand(0, 10000);
            for (int i = 0; i < 35; i++) StepLand(10000, 0);
            Assert.AreEqual(0, Land.ActiveEncounterIndex); Assert.IsFalse(Gate());
            var guard = Land.EncounterAt(0);
            GameObject actor = GameObject.Find("Wildwood · " + guard.Name);
            Assert.IsNotNull(actor, "The guard on the actual terrain must be a live scene object.");
            Assert.AreEqual(Zone, actor.scene.path);
            Assert.IsTrue(actor.GetComponentsInChildren<Renderer>(true).Any(r => r.enabled && r.transform != actor.transform),
                "A sourced character mesh must render below the projection host.");
            Assert.IsTrue(actor.GetComponentsInChildren<Animator>(true).Any(rig => rig.runtimeAnimatorController != null), "The authored combatant has a rig.");
            var xp = game.Progression.TotalExperience; var coins = game.Progression.Social.Coins;
            var initial = Land.ExpeditionHealth;
            for (int i = 0; i < 40 && Land.EncounterWindup != 2; i++) StepLand(0, 0);
            Assert.AreEqual(2, Land.EncounterWindup);
            var warning = GameObject.Find("Wildwood · Schlagradius"); Assert.IsNotNull(warning);
            Assert.IsTrue(warning.GetComponent<LineRenderer>().enabled);
            long rollStartX = Land.Xmm, rollStartZ = Land.Zmm;
            var layout = (ArenaHudLayout)typeof(ArenaRuntime).GetMethod("CurrentHudLayout", Hidden).Invoke(_runtime, null);
            bool Touch(Vector2 p, TouchPhase phase) => (bool)typeof(ArenaRuntime).GetMethod("TryWildwoodTouch", Hidden)
                .Invoke(_runtime, new object[] { layout, p, phase });
            Assert.IsFalse(Touch(layout.MoveRect.center, TouchPhase.Began));
            Assert.IsTrue(Touch(layout.DodgeRect.center, TouchPhase.Began), "The dodge button rolls during the guard's windup: stamina " +
                Land.ExpeditionStamina + ", windup " + Land.EncounterWindup + ", health " + Land.ExpeditionHealth); Assert.IsFalse(Roll());
            Assert.IsFalse(Touch(layout.DodgeRect.center, TouchPhase.Ended));
            for (int i = 0; i < CombatV2Rules.Dodge.Total; i++) StepLand(0, 0);
            Assert.AreEqual(initial, Land.ExpeditionHealth);
            long rolledX = Land.Xmm - rollStartX, rolledZ = Land.Zmm - rollStartZ;
            Assert.GreaterOrEqual(rolledX * rolledX + rolledZ * rolledZ, 700L * 700, "The native dodge action must traverse the terrain.");
            for (int i = 0; i < 40 && Land.ExpeditionHealth == initial; i++) StepLand(0, 0);
            Assert.Less(Land.ExpeditionHealth, initial);
            Assert.IsTrue(Touch(layout.SkillRect(0).center, TouchPhase.Began), "The strike button swings after the guard's blow: stamina " +
                Land.ExpeditionStamina + ", windup " + Land.EncounterWindup + ", health " + Land.ExpeditionHealth + "/" + initial); Assert.IsFalse(Strike());
            for (int i = 0; i < 8 && Land.EncounterHealth(0) == guard.MaxHealth; i++) StepLand(0, 0);
            int wounded = Land.EncounterHealth(0); Assert.That(wounded, Is.InRange(1, guard.MaxHealth - 1));
            string saved = PlayerPrefs.GetString(Slot);
            Assert.IsTrue(CharacterProgression.TryLoad(saved, out var savedWound), "The wounded guard's save reads back");
            // Revision 8 (#433) saves the fight as wildwood-watch.v2; v1 stays readable for revision-7 saves only.
            Assert.IsTrue(savedWound.TryGetSection("wildwood-watch.v2", out _), "The save keeps the Wildwood fight");
            Assert.IsFalse(savedWound.TryGetSection("wildwood-watch.v1", out _), "A revision-8 save writes no revision-7 fight section");
            Assert.AreEqual(wounded, Land.EncounterHealth(0)); Assert.AreEqual(coins, savedWound.Social.Coins);
            yield return ShutDown(); Boot(); yield return WaitForZone();
            Assert.AreEqual(wounded, Land.EncounterHealth(0)); Assert.AreEqual(0, Land.ActiveEncounterIndex);
            for (int i = 0; i < 100 && Land.EncounterHealth(0) > 0; i++) { Strike(); StepLand(0, 0); }
            Assert.AreEqual(0, Land.EncounterHealth(0)); Assert.IsFalse(Strike());
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Slot), out var paid));
            Assert.AreEqual(coins + guard.Coins, paid.Social.Coins); Assert.AreEqual(xp + guard.Experience, paid.TotalExperience);
            yield return ShutDown(); Boot(); yield return WaitForZone();
            Assert.AreEqual(0, Land.EncounterHealth(0)); Assert.IsFalse(Strike()); Assert.IsNull(GameObject.Find("Wildwood · " + guard.Name));
            for (int i = 0; i < 35; i++) StepLand(-10000, 0);
            for (int i = 0; i < 27; i++) StepLand(0, -10000);
            Assert.IsTrue(Gate());
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
            yield return ResourceLandPlayTests.CrossToVillage(_runtime);
#endif
            for (int i = 0; i < 900 && Land != null; i++) yield return null;
            Assert.IsNull(Land); Assert.IsNull(_runtime.Simulation.ActiveResourceLand); Assert.IsFalse(Strike());
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Slot), out var returned));
            Assert.IsFalse(returned.TryGetSection("wildwood-watch.v2", out _)); Assert.IsFalse(returned.TryGetSection("wildwood-watch.v1", out _)); Assert.AreEqual(paid.Social.Coins, returned.Social.Coins);
            Assert.IsTrue(Gate()); yield return WaitForZone(); Assert.AreEqual(guard.MaxHealth, Land.EncounterHealth(0));
            Assert.AreEqual(paid.Social.Coins, _runtime.Simulation.Progression.Social.Coins);
        }
    }
}
#endif
