using System.Collections;
using System.Linq;
using System.Reflection;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>Real Unity adapter test; arranged combat fixtures are not an unattended player playthrough.</summary>
    [Category("RuntimeFlow")]
    public sealed partial class EntryJourneyRuntimeTests
    {
        private readonly string[] _keys = { "ARE_ARPG_entry_v1", "ARE_ARPG_entry_v1_backup", "ARE_ARPG_entry_v1_regional_v1", "ARE_ARPG_entry_v1_regional_v1_backup" };
        private readonly string[] _saved = new string[4];
        private readonly bool[] _had = new bool[4];
        private Scene _previous, _scene;
        private ArenaRuntime _runtime;
        private GameObject[] _previousRoots;
        private bool[] _previousActive;
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        private ArenaSimulation Game { get { return (ArenaSimulation)typeof(ArenaRuntime).GetField("_game", Flags).GetValue(_runtime); } }

        // Always bind the key this fixture actually snapshots and restores, even in a private pilot player.
        private ArenaRuntime StartEntryInFixtureSlot(string name)
        {
            var host = new GameObject(name);
            host.SetActive(false);
            var runtime = host.AddComponent<ArenaRuntime>();
            typeof(ArenaRuntime).GetField("EditorTestSaveKey", Flags).SetValue(runtime, _keys[0]);
            host.SetActive(true);
            Assert.AreEqual(_keys[0], typeof(ArenaRuntime).GetProperty("LegacyCharacterKey", Flags).GetValue(runtime));
            return runtime;
        }

        /// <summary>Use a separate entry save slot and restore all its original values after the test.</summary>
        [UnitySetUp]
        public IEnumerator Setup()
        {
            for (int i = 0; i < _keys.Length; i++) { _had[i] = PlayerPrefs.HasKey(_keys[i]); _saved[i] = PlayerPrefs.GetString(_keys[i], ""); PlayerPrefs.DeleteKey(_keys[i]); }
            _previous = SceneManager.GetActiveScene();
            _previousRoots = _previous.GetRootGameObjects();
            _previousActive = new bool[_previousRoots.Length];
            for (int i = 0; i < _previousRoots.Length; i++)
            {
                _previousActive[i] = _previousRoots[i].activeSelf;
                var root = _previousRoots[i];
                // Never disable the test runner/coroutine host. Only suspend the previous game projection.
                if (root.GetComponent<ArenaRuntime>() != null ||
                    root.GetComponentsInChildren<Renderer>(true).Length > 0 ||
                    root.GetComponentsInChildren<Camera>(true).Length > 0 ||
                    root.GetComponentsInChildren<Light>(true).Length > 0)
                    root.SetActive(false);
            }
            _scene = SceneManager.CreateScene("AshenEntry");
            SceneManager.SetActiveScene(_scene);
            _runtime = StartEntryInFixtureSlot("Entry_Runtime_Check");
            yield return null;
        }

        /// <summary>Unload test projections and restore the two entry keys without touching legacy profiles.</summary>
        [UnityTearDown]
        public IEnumerator Restore()
        {
            Time.captureDeltaTime = 0f; // end any device frame clock a test started, also after a failure
            HcapHeroProjection.Enabled = false; // owner 12-17 (C): off outside the tests that study the captures
            if (_previous.IsValid() && _previous.isLoaded) SceneManager.SetActiveScene(_previous);
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
            for (int i = 0; i < _previousRoots.Length; i++)
                if (_previousRoots[i] != null) _previousRoots[i].SetActive(_previousActive[i]);
            for (int i = 0; i < _keys.Length; i++)
                if (_had[i]) PlayerPrefs.SetString(_keys[i], _saved[i]); else PlayerPrefs.DeleteKey(_keys[i]);
            PlayerPrefs.Save();
        }

        /// <summary>The entry keeps its close default and uses the existing combat framing when enemies threaten.</summary>
        [UnityTest]
        public IEnumerator ColdCombatSaveKeepsWoundsAndDeadEnemiesWithIdleHands()
        {
            _runtime.enabled = false;
            var live = Game;
            var ghoul = live.Monsters[0];
            ghoul.Xmm = live.PlayerXmm + 700;
            ghoul.Zmm = live.PlayerZmm;
            for (int i = 0; i < 40 && live.PlayerHealth == live.MaxPlayerHealth; i++) live.Step();
            Assert.Less(live.PlayerHealth, live.MaxPlayerHealth, "A real enemy must have landed its blow.");
            ghoul.Health = 1;
            Assert.IsTrue(live.ActivateSkill(0).Activated);
            for (int i = 0; i < 15 && !ghoul.IsDead; i++) live.Step();
            Assert.IsTrue(ghoul.IsDead);
            Assert.AreNotEqual(CombatActionKind.None, live.ActionKind);
            int hp = live.PlayerHealth;
            var kills = live.Progression.LifetimeKills;
            var coins = live.Progression.Social.Coins;
            typeof(ArenaRuntime).GetMethod("OnApplicationPause", Flags).Invoke(_runtime, new object[] { true });
            string checkpoint = PlayerPrefs.GetString(_keys[0]);
            Assert.IsTrue(CharacterProgression.TryLoad(checkpoint, out var saved));
            Assert.IsTrue(saved.TryGetSection("combat.health", out _));
            Assert.IsTrue(SceneManager.SetActiveScene(_previous));
            yield return SceneManager.UnloadSceneAsync(_scene);
            _scene = SceneManager.CreateScene("AshenEntry");
            Assert.IsTrue(SceneManager.SetActiveScene(_scene));
            _runtime = StartEntryInFixtureSlot("ColdCombatReload");
            _runtime.enabled = false;
            Assert.AreEqual(hp, Game.PlayerHealth);
            Assert.IsTrue(Game.Monsters[0].IsDead && Game.Monsters[0].LootGranted);
            Assert.AreEqual(live.Monsters[1].Health, Game.Monsters[1].Health);
            Assert.AreEqual(CombatActionKind.None, Game.ActionKind);
            Assert.AreEqual(kills, Game.Progression.LifetimeKills);
            Assert.AreEqual(coins, Game.Progression.Social.Coins);
            Assert.AreEqual(live.GroundLoot.Count, Game.GroundLoot.Count);
            Assert.AreEqual(live.GroundSupplies.Count, Game.GroundSupplies.Count);
        }

        [UnityTest]
        public IEnumerator EntryCameraStartsAtTheCloserHeroDistance()
        {
            yield return new WaitForSeconds(0.9f);
            var hero = Find("Wanderer");
            Assert.IsNotNull(hero);
            var rig = Camera.main.GetComponent<ArenaCameraRig>();
            Assert.AreEqual(4.2f, rig.Distance, 0.01f, "The entry profile must start from the close third-person framing");
            Assert.AreEqual(HeroFraming.Combat, rig.Framing, "Nearby crypt enemies activate the existing combat framing");
            Assert.AreEqual(5.4f, Vector3.Distance(Camera.main.transform.position, rig.FocusPoint), .06f,
                "The actual camera must reach its reviewed combat distance while retaining the 4.2-m default");
            Assert.Less(Camera.main.transform.eulerAngles.x, 25f, "The camera looks along the ground, not down from above.");
            Assert.Less(Camera.main.transform.position.y, hero.transform.position.y + 2.5f);
            Vector3 view = Camera.main.WorldToViewportPoint(hero.transform.position);
            Assert.AreEqual(.5f, view.x, .05f, "The hero stays in the horizontal centre.");
            Assert.Less(view.y, .5f, "The hero stands in the lower half so the way ahead is visible.");
        }

        /// <summary>The real native camera magnifies the hero while the actual Core and save bytes remain untouched.</summary>
        [UnityTest]
        public IEnumerator CameraZoomChangesProjectionWithoutChangingTheCore()
        {
            _runtime.enabled = false;
            var hero = Find("Wanderer");
            var camera = Camera.main;
            var rig = camera.GetComponent<ArenaCameraRig>();
            ulong hash = Game.ComputeWorldHash();
            string save = Game.Progression.SaveString();
            float before = Vector2.Distance(camera.WorldToViewportPoint(hero.transform.position),
                camera.WorldToViewportPoint(hero.transform.position + Vector3.up));
            yield return Capture("camera-default.png");
            rig.ZoomSteps(100f);
            // Headless frame stalls are clamped by the camera; advance a bounded presentation interval.
            for (int step = 0; step < 20; step++) rig.AdvancePresentation(.1f);
            yield return null;
            float after = Vector2.Distance(camera.WorldToViewportPoint(hero.transform.position),
                camera.WorldToViewportPoint(hero.transform.position + Vector3.up));
            Assert.Greater(after, before * 1.4f, "The actual projection must visibly magnify the hero");
            Assert.AreEqual(2.2f, rig.Distance);
            Assert.LessOrEqual(Vector3.Distance(camera.transform.position, rig.FocusPoint), 2.25f);
            yield return Capture("camera-close.png");
            rig.ZoomSteps(-100f);
            for (int step = 0; step < 20; step++) rig.AdvancePresentation(.1f);
            yield return null;
            Assert.AreEqual(9f, rig.Distance, "The entry camera never returns to the far overview.");
            Assert.LessOrEqual(Vector3.Distance(camera.transform.position, rig.FocusPoint), 9.05f);
            yield return Capture("camera-overview.png");
            // Without scenery in the way the camera stands exactly at the chosen distance.
            rig.SetOccluders(null);
            for (int step = 0; step < 20; step++) rig.AdvancePresentation(.1f);
            yield return null;
            Assert.AreEqual(9f, Vector3.Distance(camera.transform.position, rig.FocusPoint), .05f);
            Assert.AreEqual(hash, Game.ComputeWorldHash());
            Assert.AreEqual(save, Game.Progression.SaveString());
        }

        /// <summary>Travel through canonical kill/pickup/passage, real PlayerPrefs and private village projection.</summary>
        [UnityTest]
        public IEnumerator CryptLeadsToVillageAndResumesItsCheckpoint()
        {
            Assert.AreEqual(1, Game.Progression.EntryAct);
            Assert.AreEqual(1, Object.FindObjectsByType<ArenaRuntime>(FindObjectsSortMode.None).Length,
                "The fixture must not run or render another world's authority");
            Assert.AreEqual(0, Game.Npcs.Count);
            Assert.IsNull(Find("Aschengrenze_Supply_Hall"), "Village must not appear inside act-one crypt");
            yield return Capture("act1-crypt.png");
            _runtime.enabled = false;
            var cameraRig = Camera.main.GetComponent<ArenaCameraRig>();
            cameraRig.ZoomSteps(1f);
            float chosenCameraDistance = cameraRig.Distance;
            // Test-only arrangement; each kill/drop/pickup still uses the actual Core implementation.
            Assert.AreEqual(3, ArrangeCryptKill().Kills);
            CollectCryptLoot();
            Game.SetMoveInput(0, 10000);
            for (int tick = 0; tick < 50 && !Game.AtWorldPassage; tick++) Game.Step();
            Assert.IsTrue(Game.AtWorldPassage);
            typeof(ArenaRuntime).GetMethod("AdvanceCrypt", Flags).Invoke(_runtime, null);
            Assert.IsTrue(Game.InCourt, "the crypt opens into Aschenwacht");
            Assert.AreEqual(chosenCameraDistance, cameraRig.Distance);
            Assert.AreEqual(0f, Vector3.Distance(cameraRig.FocusPoint,
                Find("Wanderer").transform.position + Vector3.up * ArenaCameraRig.HeadHeight), .01f,
                "The instanced crypt exit must snap the camera to the new hero position");
            CrossCourt(cameraRig);
            Assert.AreEqual(2, Game.Progression.EntryAct);
            // An exterior join preserves the moving camera. The scripted arrival
            // owns the eventual camera snap; finish it through its real line API.
            Assert.IsTrue(Game.ArrivalScenePending);
            float priorClock = Time.captureDeltaTime;
            try
            {
                _runtime.enabled = true;
                UseFrameClock(.25f);
                yield return null;
                yield return null;
                Assert.IsTrue(_runtime.SceneOpen);
                var advance = typeof(ArenaRuntime).GetMethod("AdvanceArrivalScene", Flags);
                Assert.IsNotNull(advance);
                for (int line = 0; line < ArrivalScene.Lines.Length; line++)
                {
                    Assert.AreEqual(line, _runtime.SceneLineIndex);
                    yield return new WaitForSeconds(.65f);
                    advance.Invoke(_runtime, null);
                    if (line + 1 < ArrivalScene.Lines.Length) yield return null;
                }
                Assert.IsFalse(_runtime.SceneOpen);
                Assert.IsFalse(cameraRig.Cinematic);
                Assert.IsFalse(Game.ArrivalScenePending);
                Assert.AreEqual(chosenCameraDistance, cameraRig.Distance);
                Assert.LessOrEqual(Vector3.Distance(Camera.main.transform.position, cameraRig.FocusPoint), chosenCameraDistance + .01f,
                    "The region transition must retain the chosen zoom without snapping away");
                Assert.AreEqual(0f, Vector3.Distance(cameraRig.FocusPoint,
                    Find("Wanderer").transform.position + Vector3.up * ArenaCameraRig.HeadHeight), .01f,
                    "The camera arrives with the hero instead of gliding in from the old region");
                // The normal completed scene opens the journal; dismiss it through
                // the same action before continuing this movement/checkpoint fixture.
                Assert.IsTrue((bool)typeof(ArenaRuntime).GetField("_hungerJournalOpen", Flags).GetValue(_runtime));
                typeof(ArenaRuntime).GetMethod("ToggleStoryJournal", Flags).Invoke(_runtime, null);
            }
            finally
            {
                _runtime.enabled = false;
                Time.captureDeltaTime = priorClock;
            }
            Assert.AreEqual(0, Game.Monsters.Count);
            Assert.AreEqual(3, Game.Npcs.Count);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), out var loaded));
            Assert.AreEqual(2, loaded.EntryAct);
            // Loot revision 2: the knight who carries the field pauldron always drops; the first three bags hold rations.
            Assert.GreaterOrEqual(loaded.Items.Count, 1);
            Assert.AreEqual(Game.Progression.Items.Count, loaded.Items.Count);
            Assert.GreaterOrEqual((int)loaded.Social.Provisions, 3, "The first three bags hold the rations Mara asks for");
            yield return null;
            // The supply hall is part of the private village art; the primitive village fallback has none.
            if (PassiveArtVisuals.Has("EntryVillageWorld"))
            {
                Assert.IsNotNull(Find("Aschengrenze_Supply_Hall"));
                Assert.IsNotNull(Find(AschengrenzeArt.BackdropLabel));
            }
            _runtime.enabled = true;
            yield return new WaitForSeconds(0.8f);
            yield return Capture("act2-arrival.png");
            // Real input along the approach; no player teleport is used for the village view.
            _runtime.enabled = false;
            Game.SetMoveInput(0, 10000);
            for (int i = 0; i < 28; i++) Game.Step();
            Game.SetMoveInput(-10000, 0);
            for (int i = 0; i < 10; i++) Game.Step();
            Game.SetMoveInput(0, 0);
            _runtime.enabled = true;
            yield return new WaitForSeconds(0.8f);
            yield return Capture("act2-supply-square.png");
            _runtime.enabled = false;
            var mara = Game.Npcs.Find(n => n.Id == SocialLedger.MaraNpcId);
            for (int tick = 0; tick < 60; tick++)
            {
                long dx = mara.Xmm - Game.PlayerXmm, dz = mara.Zmm - Game.PlayerZmm;
                if (dx * dx + dz * dz <= 1800L * 1800L) break;
                Game.SetMoveInput(System.Math.Sign(dx) * 10000, System.Math.Sign(dz) * 10000);
                Game.Step();
            }
            Game.SetMoveInput(0, 0);
            int stock = Game.Progression.Social.CampProvisions;
            var provisions = Game.Progression.Social.Provisions;
            typeof(ArenaRuntime).GetField("_pendingTakeRation", Flags).SetValue(_runtime, true);
            _runtime.enabled = true;
            for (int frame = 0; frame < 120 && Game.Progression.Social.CampProvisions == stock; frame++)
                yield return null;
            _runtime.enabled = false;
            Assert.AreEqual(stock - 1, Game.Progression.Social.CampProvisions,
                "The real Unity action queue must execute the Core ration transaction");
            Assert.AreEqual(provisions + 1, Game.Progression.Social.Provisions);
            Assert.AreEqual(System.Numerics.BigInteger.One, mara.Memory.HostileActions);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), out var afterTheft));
            Assert.AreEqual(stock - 1, afterTheft.Social.CampProvisions);
            Assert.AreEqual(provisions + 1, afterTheft.Social.Provisions);
            Assert.AreEqual(System.Numerics.BigInteger.One, afterTheft.Social.GetMemory(1).HostileActions);
            typeof(ArenaRuntime).GetMethod("Restart", Flags).Invoke(_runtime, null);
            Assert.AreEqual(2, Game.Progression.EntryAct);
            Assert.AreEqual(0, Game.Monsters.Count);
            Assert.GreaterOrEqual(Game.Progression.Items.Count, 1);
            Assert.AreEqual(stock - 1, Game.Progression.Social.CampProvisions);
            Assert.AreEqual(System.Numerics.BigInteger.One, Game.Progression.Social.GetMemory(1).HostileActions);
        }

        /// <summary>Native private rig consumes only accepted melee results; posing cannot change Core hashes.</summary>
        [UnityTest]
        public IEnumerator MeleeAnimationRequiresAnAcceptedCoreStrike()
        {
            RequirePrivateArt("EntryHero", "Hero"); AssertActorArt("Wanderer");
            _runtime.enabled = false;
            var hero = Find("Wanderer");
            var animator = hero.GetComponentInChildren<Animator>();
            Assert.IsNotNull(animator);
            Assert.IsTrue(animator.HasState(0, Animator.StringToHash("Melee")), "Reviewed melee state is missing");
            var queue = (System.Collections.Generic.Queue<PendingSkillIntent>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
            foreach (var enemy in Game.Monsters) { enemy.Xmm = 20000; enemy.Zmm = 20000; }
            // The old combat rejects a strike without a target in reach. Combat v2 accepts a strike at the air as a
            // Core action of its own (its swing is covered by EveryExecutedAbilityShowsAVisibleHeroAction).
            if (!Game.CombatV2)
            {
                queue.Enqueue(0);
                TickOnce();
                animator.Update(.05f);
                Assert.AreNotEqual(Animator.StringToHash("Melee"), animator.GetCurrentAnimatorStateInfo(0).shortNameHash, "Rejected out-of-range attacks must not animate");
            }
            var target = Game.Monsters[0]; target.Xmm = Game.PlayerXmm + 1000; target.Zmm = Game.PlayerZmm; target.Health = 1000;
            queue.Enqueue(0);
            TickOnce();
            // Combat v2 winds a strike up for a few ticks before it lands; the old combat hits in the first tick.
            for (int tick = 0; tick < 8 && target.Health == 1000; tick++) TickOnce();
            Assert.Less(target.Health, 1000, "A real Core hit must precede the visual");
            ulong hash = Game.ComputeWorldHash();
            // The first evaluation consumes the trigger; a second advances the fixed-duration blend.
            animator.Update(0f);
            animator.Update(.15f);
            Assert.AreEqual(Animator.StringToHash("Melee"), animator.GetCurrentAnimatorStateInfo(0).shortNameHash,
                "Accepted Core hit must enter Melee after its 40 ms transition");
            Assert.IsFalse(animator.applyRootMotion);
            var weapon = Find("Wanderer's sword");
            Assert.IsTrue(weapon.transform.IsChildOf(animator.GetBoneTransform(HumanBodyBones.RightHand)), "Weapon must follow the animated hand");
            Assert.IsNotNull(Find("Art_EntryWeapon"), "Private melee acceptance requires the fitted weapon mesh");
            var position = hero.transform.position;
            animator.speed = 0f;
            yield return Capture("act1-melee-strike.png");
            yield return Capture("hero-strike-detail.png", true);
            animator.speed = 1f;
            animator.Update(2f); animator.Update(.2f);
            Assert.AreNotEqual(Animator.StringToHash("Melee"), animator.GetCurrentAnimatorStateInfo(0).shortNameHash, "Melee must return to locomotion");
            Assert.AreEqual(position, hero.transform.position);
            Assert.AreEqual(hash, Game.ComputeWorldHash(), "Animation may not write canonical state");
            yield return Capture("act1-melee-ready.png");
            yield return Capture("hero-ready-detail.png", true);
        }

        /// <summary>The real private rig keeps a steady sword grip while running without moving the Core.</summary>
        [UnityTest]
        public IEnumerator ArmedRunKeepsTheReviewedGrip()
        {
            RequirePrivateArt("EntryHero", "Hero"); AssertActorArt("Wanderer");
            _runtime.enabled = false;
            var hero = Find("Wanderer");
            var animator = hero.GetComponentInChildren<Animator>();
            var target = Find("EntryReadyGrip");
            Assert.IsNotNull(target, "Armed locomotion needs a reviewed grip target on the torso");
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            Assert.IsFalse(target.transform.IsChildOf(hand), "A target cannot follow the hand it solves");
            ulong hash = Game.ComputeWorldHash();
            var position = hero.transform.position;
            animator.SetFloat("MoveMagnitude", 1f);
            animator.Update(0f); animator.Update(.2f);
            float maxDistance = 0f, maxAngle = 0f;
            for (int frame = 0; frame < 12; frame++)
            {
                animator.Update(.04f);
                maxDistance = Mathf.Max(maxDistance, Vector3.Distance(hand.position, target.transform.position));
                maxAngle = Mathf.Max(maxAngle, Quaternion.Angle(hand.rotation, target.transform.rotation));
            }
            Assert.AreEqual(position, hero.transform.position);
            Assert.AreEqual(hash, Game.ComputeWorldHash());
            animator.speed = 0f;
            yield return Capture("hero-armed-run.png", true);
            animator.speed = 1f;
            Assert.Less(maxDistance, .04f, "The sword wrist must stay within 4 cm of the authored running grip");
            Assert.Less(maxAngle, 5f, "The sword grip rotation must not swing with the unarmed run");
        }

        /// <summary>A confirmed strike releases the running grip and returns straight to continued locomotion.</summary>
        [UnityTest]
        public IEnumerator StrikeReleasesGripAndResumesRunning()
        {
            RequirePrivateArt("EntryHero", "Hero"); AssertActorArt("Wanderer");
            _runtime.enabled = false;
            var animator = Find("Wanderer").GetComponentInChildren<Animator>();
            animator.SetFloat("MoveMagnitude", 1f);
            animator.Update(0f); animator.Update(.2f);
            var enemy = Game.Monsters[0];
            enemy.Xmm = Game.PlayerXmm + 1000; enemy.Zmm = Game.PlayerZmm; enemy.Health = 1000;
            var queue = (System.Collections.Generic.Queue<PendingSkillIntent>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
            queue.Enqueue(0); TickOnce();
            // The accepted strike reaches its impact after the weapon's Core windup.
            int startup = CombatV2Rules.Primary(Game.Progression.Equipment.Weapon?.Definition).Startup;
            for (int tick = 0; tick <= startup && Game.ActionKind == CombatActionKind.Strike && enemy.Health == 1000; tick++)
                TickOnce();
            Assert.Less(enemy.Health, 1000);
            ulong hash = Game.ComputeWorldHash();
            // Hold the presentation movement input while independently inspecting this animation boundary.
            animator.SetFloat("MoveMagnitude", 1f);
            animator.Update(0f); animator.Update(.15f);
            Assert.AreEqual(Animator.StringToHash("Melee"), animator.GetCurrentAnimatorStateInfo(0).shortNameHash);
            Assert.Less(Mathf.Abs(animator.GetFloat("EntryGripWeight")), .001f,
                "A fully entered strike must release the locomotion constraint");
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            Assert.Greater(Vector3.Distance(hand.position, Find("EntryReadyGrip").transform.position), .08f,
                "The real striking hand must leave the held running pose");
            float duration = animator.GetCurrentAnimatorClipInfo(0)[0].clip.length;
            animator.Update(duration); animator.Update(.09f);
            Assert.AreEqual(Animator.StringToHash("Move"), animator.GetCurrentAnimatorStateInfo(0).shortNameHash,
                "Continued movement must not detour through Idle after the strike");
            Assert.AreEqual(hash, Game.ComputeWorldHash());
            yield return null;
        }

        /// <summary>
        /// Use a skill. Under combat v2 (issue #127) the hit lands on the action's impact tick, so the Core runs on until
        /// the action is over; the impact result is returned (the windup result when nothing landed).
        /// </summary>
        private SkillResult Resolve(int slot) { return ResolveOn(Game, slot); }

        internal static SkillResult ResolveOn(ArenaSimulation world, int slot)
        {
            var start = world.ActivateSkill(slot);
            if (!world.CombatV2 || !start.Activated) return start;
            SkillResult impact = null;
            for (int tick = 0; tick < 40 && world.ActionKind != CombatActionKind.None; tick++)
            {
                world.Step();
                if (world.Impacts.Count > 0) impact = world.Impacts[0];
            }
            return impact ?? start;
        }

        /// <summary>
        /// Test fixture: the crypt's enemies stand next to the hero at one hit point and Ruin kills them; the three drops
        /// must lie within reach. Under combat v2 the Ruin lands after its windup, and a ghoul at one hit point may choose
        /// to flee meanwhile, so the enemies are put next to the hero again on the last windup tick: the impact comes at
        /// the start of the next tick, before anyone moves. A failure names the whole state.
        /// </summary>
        private SkillResult ArrangeCryptKill()
        {
            var g = Game;
            string before = "act " + g.Progression.EntryAct + ", v2 " + g.CombatV2 + ", action " + g.ActionKind + "/" + g.ActionTick +
                ", stamina " + g.Stamina + ", cooldown " + g.Cooldowns[3] + ", player (" + g.PlayerXmm + ", " + g.PlayerZmm + "), hp " +
                g.PlayerHealth + ", over " + g.GameOver + ", monsters " + g.Monsters.Count + ", loot " + g.GroundLoot.Count;
            foreach (var enemy in g.Monsters) { enemy.Xmm = g.PlayerXmm + 1000; enemy.Zmm = g.PlayerZmm; enemy.Health = 1; }
            SkillResult ruin = g.ActivateSkill(3);
            if (g.CombatV2 && ruin.Activated)
            {
                for (int tick = 0; tick < 40 && g.ActionKind == CombatActionKind.Ruin && g.ActionTick < CombatV2Rules.Ruin.Startup; tick++) g.Step();
                foreach (var enemy in g.Monsters) if (!enemy.IsDead) { enemy.Xmm = g.PlayerXmm + 1000; enemy.Zmm = g.PlayerZmm; }
                for (int tick = 0; tick < 40 && g.ActionKind != CombatActionKind.None; tick++)
                {
                    g.Step();
                    if (g.Impacts.Count > 0) ruin = g.Impacts[0];
                }
            }
            string after = "ruin '" + ruin.Message + "' kills " + ruin.Kills + ", player (" + Game.PlayerXmm + ", " + Game.PlayerZmm +
                "), loot " + Game.GroundLoot.Count;
            foreach (var l in Game.GroundLoot) after += " (" + l.Xmm + "," + l.Zmm + ")";
            after += ", bags " + Game.GroundSupplies.Count;
            // Loot revision 2: a weapon is no longer certain, but everybody fell, and a character's first three kills
            // each leave a supply bag. A world on revision 1 still drops one weapon per kill.
            Assert.IsTrue(Game.Monsters.TrueForAll(m => m.IsDead), "crypt fixture: " + before + " -> " + after);
            if (Game.LootRevision < 2) Assert.AreEqual(3, Game.GroundLoot.Count, "crypt fixture: " + before + " -> " + after);
            else if (Game.Progression.LifetimeKills <= 3) Assert.AreEqual((int)Game.Progression.LifetimeKills, Game.GroundSupplies.Count, "crypt fixture: " + before + " -> " + after);
            foreach (var l in Game.GroundLoot)
            {
                long dx = l.Xmm - Game.PlayerXmm, dz = l.Zmm - Game.PlayerZmm;
                Assert.LessOrEqual(dx * dx + dz * dz, ArenaSimulation.PickupRadiusMm * ArenaSimulation.PickupRadiusMm,
                    "crypt fixture drop out of reach: " + before + " -> " + after);
            }
            foreach (var bag in Game.GroundSupplies)
            {
                long dx = bag.Xmm - Game.PlayerXmm, dz = bag.Zmm - Game.PlayerZmm;
                Assert.LessOrEqual(dx * dx + dz * dz, ArenaSimulation.PickupRadiusMm * ArenaSimulation.PickupRadiusMm,
                    "crypt fixture bag out of reach: " + before + " -> " + after);
            }
            return ruin;
        }

        /// <summary>
        /// Take everything the crypt kill left on the ground, as a player does before the north arch opens: the weapons
        /// that fell and the supply bags (loot revision 2). Something must lie there, and nothing may stay.
        /// </summary>
        private void CollectCryptLoot()
        {
            int lying = Game.GroundLoot.Count + Game.GroundSupplies.Count;
            Assert.GreaterOrEqual(lying, 1, "the crypt kill leaves something to take");
            for (int taken = 0; taken < lying; taken++) Assert.IsTrue(Game.TryCollectLoot(), "crypt loot within reach");
            Assert.IsFalse(Game.LootOnGround, "nothing stays on the ground");
        }

        /// <summary>Exercise the real input queue on a scheduled tick without wall-clock waiting.</summary>
        private void TickOnce()
        {
            typeof(ArenaRuntime).GetField("_accumulator", Flags).SetValue(_runtime, .1f);
            typeof(ArenaRuntime).GetMethod("Update", Flags).Invoke(_runtime, null);
        }

        /// <summary>Search only the owned fixture scene, never another test's projection.</summary>
        [UnityTest]
        public IEnumerator EnemyFacesItsAcceptedCoreDisplacement()
        {
            _runtime.enabled = false;
            var enemy = Game.Monsters[0];
            enemy.PreviousXmm = 2000; enemy.Xmm = 1000;
            enemy.PreviousZmm = enemy.Zmm = 0;
            typeof(ArenaRuntime).GetMethod("UpdatePresentation", Flags).Invoke(_runtime, new object[] { 1f });
            Assert.Greater(Vector3.Dot(Find("Enemy_" + enemy.Id).transform.forward, Vector3.left), .99f);
            yield return null;
        }

        /// <summary>Development geometry must expose exactly the Core footprints, even without private world art.</summary>
        [UnityTest]
        public IEnumerator DevelopmentVillageShowsEveryCanonicalBuilding()
        {
            _runtime.enabled = false;
            var method = typeof(ArenaRuntime).GetMethod("BuildEntryVillageFallback", Flags);
            Assert.IsNotNull(method, "Entry needs its own geometry fallback instead of legacy crypt pillars");
            method.Invoke(_runtime, null);
            for (int i = 0; i < EntryWorldLayout.BuildingCount; i++)
            {
                var b = EntryWorldLayout.Building(i);
                var visual = Find("Entry_Footprint_" + b.Id);
                Assert.IsNotNull(visual);
                var bounds = visual.GetComponent<Renderer>().bounds;
                Assert.AreEqual(b.X / 1000f, bounds.center.x, .001f);
                Assert.AreEqual(b.Z / 1000f, bounds.center.z, .001f);
                Assert.AreEqual(b.HalfWidth * 2 / 1000f, bounds.size.x, .001f);
                Assert.AreEqual(b.HalfDepth * 2 / 1000f, bounds.size.z, .001f);
            }
            yield return null;
        }

        /// <summary>A missing cosmetic ration cannot hide real stock from the player.</summary>
        [UnityTest]
        public IEnumerator MissingRationAssetStillShowsStock()
        {
            _runtime.enabled = false;
            var method = typeof(ArenaRuntime).GetMethod("CreateEntryRation", Flags);
            Assert.IsNotNull(method);
            var ration = (Transform)method.Invoke(_runtime, new object[] { 0, "DefinitelyMissingEntryRation" });
            Assert.IsTrue(ration.GetComponent<Renderer>().enabled);
            Assert.IsTrue(ration.gameObject.activeSelf);
            yield return null;
        }

#if UNITY_EDITOR
        /// <summary>Missing private ground input must fail before the material is touched.</summary>
        [UnityTest]
        public IEnumerator MissingGroundTextureRejectsTheArtBuild()
        {
            _runtime.enabled = false;
            System.Type builder = null;
            foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
                if ((builder = assembly.GetType("AreArpg.EditorTools.AreVillageArtBuilder")) != null) break;
            Assert.IsNotNull(builder);
            var inputs = (System.Collections.Generic.Dictionary<string, string>)builder.GetField("Inputs", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            var saved = new System.Collections.Generic.Dictionary<string, string>(inputs);
            var root = new GameObject("MissingGroundFixture");
            try
            {
                inputs["ground.base"] = "Assets/PrivateArt/DefinitelyMissingGround.png";
                inputs["ground.normal"] = "Assets/PrivateArt/DefinitelyMissingNormal.png";
                var error = Assert.Throws<TargetInvocationException>(() => builder.GetMethod("Ground", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { root.transform }));
                Assert.IsInstanceOf<System.InvalidOperationException>(error.InnerException);
                Assert.AreEqual(0, root.transform.childCount);
            }
            finally { inputs.Clear(); foreach (var pair in saved) inputs.Add(pair.Key, pair.Value); Object.Destroy(root); }
            yield return null;
        }
#endif

        /// <summary>Real adapter queues, native checkpoints and scene reload across the road/mill supply branch.</summary>
        [UnityTest]
        public IEnumerator HungerJourneyReturnsAndPersistsReplacement()
        { yield return CompleteSupplyJourney(); }

        /// <summary>Reach the missing-patients checkpoint through real story actions before each crypt branch.</summary>
        private IEnumerator CompleteSupplyJourney(bool patientArt = false)
        {
            _runtime.enabled = false;
            ArrangeCryptKill();
            CollectCryptLoot();
            MoveStory(0, 24000); TravelStory();
            var ilyan = Game.Npcs.Find(n => n.Id == 0);
            ilyan.Xmm = Game.PlayerXmm + 1000; ilyan.Zmm = Game.PlayerZmm;
            yield return StoryAction(HungerAction.HearIlyan);
            MoveStory(0, 24000); TravelStory();
            Assert.AreEqual(3, Game.Progression.EntryAct);
            MoveStory(0, -2000);
            yield return StoryAction(HungerAction.InspectTrail);
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            yield return Capture("act3-ash-road.png");
            MoveStory(0, 24000); TravelStory();
            Assert.AreEqual(4, Game.Progression.EntryAct);
            MoveStory(0, -2000); MoveStory(-4000, -2000);
            yield return StoryAction(HungerAction.InspectShelter);
            yield return null;
            Assert.IsNotNull(Find("OldMill_House"));
            var millRenderers = Find("OldMill_House").GetComponentsInChildren<Renderer>();
            Bounds millBounds = new Bounds(); bool firstRenderer = true;
            foreach (var renderer in millRenderers)
                if (renderer.enabled)
                { if (firstRenderer) { millBounds = renderer.bounds; firstRenderer = false; } else millBounds.Encapsulate(renderer.bounds); }
            Assert.IsFalse(firstRenderer);
            Assert.AreEqual(7f, millBounds.size.x, .02f, "Mill art width must match the Core footprint");
            Assert.AreEqual(11f, millBounds.size.z, .02f, "Mill art depth must match the Core footprint");
            Assert.AreEqual(0f, millBounds.min.y, .02f, "The mill must stand on the visible ground");
            Assert.IsNotNull(Find("ARE_Return_Passage"));
            Assert.IsNotNull(Find("OldMill_Patient_0"));
            if (patientArt)
            {
                AssertRestingPatients(3);
                yield return Capture("mill-patients-present.png", patientDetail: true);
            }
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            yield return Capture("act4-old-mill.png");
            MoveStory(0, -2000); MoveStory(0, -24000); TravelStory();
            Assert.AreEqual(3, Game.Progression.EntryAct);
            Assert.IsFalse(Game.AtAnyPassage, "A return arrival must not bounce into the next region");
            MoveStory(0, -24000); TravelStory();
            Assert.AreEqual(2, Game.Progression.EntryAct);
            var mara = Game.Npcs.Find(n => n.Id == 1);
            mara.Xmm = Game.PlayerXmm + 1000; mara.Zmm = Game.PlayerZmm;
            var before = Game.Progression.Social.Provisions;
            int missing = SocialLedger.CampCapacity - Game.Progression.Social.CampProvisions;
            yield return StoryAction(HungerAction.Replace);
            Assert.AreEqual(before - missing, Game.Progression.Social.Provisions);
            Assert.AreEqual(HungerChoice.Replace, Game.Progression.SupplyChoice);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), out var saved));
            Assert.AreEqual(HungerChoice.Replace, saved.SupplyChoice);
            MoveStory(0, 24000); TravelStory();
            MoveStory(0, 24000); TravelStory();
            MoveStory(0, 5000); MoveStory(-4000, 5000);
            yield return null;
            Assert.IsNull(Find("OldMill_Patient_0"));
            Assert.IsNotNull(Find("OldMill_Patient_1"));
            if (patientArt) AssertRestingPatients(2);
            yield return StoryAction(HungerAction.InspectBeds);
            Assert.AreEqual(4, Game.Progression.HungerStage);
            string checkpoint = PlayerPrefs.GetString(_keys[0]);
            Assert.IsTrue(CharacterProgression.TryLoad(checkpoint, out var final));
            Assert.AreEqual(4, final.EntryAct);
            Assert.AreEqual(4, final.HungerStage);
            foreach (var root in _scene.GetRootGameObjects()) Object.Destroy(root);
            yield return null;
            _runtime = StartEntryInFixtureSlot("Reload_Hunger_Runtime");
            _runtime.enabled = false;
            Assert.AreEqual(4, Game.Progression.EntryAct);
            Assert.AreEqual(4, Game.Progression.HungerStage);
            Assert.AreEqual(HungerChoice.Replace, Game.Progression.SupplyChoice);
            Assert.IsNotNull(Find("OldMill_House"));
        }

        [UnityTest]
        public IEnumerator MillPatientArtPreservesSavedPopulation()
        {
            if (Resources.Load<GameObject>("ARE/Visuals/EntryNpc0") == null)
                Assert.Ignore("Requires the private humanoid art overlay");
            yield return CompleteSupplyJourney(true);
            Assert.AreEqual(2, Game.HungerShelterPatients, "reload must preserve the missing patient");
            AssertRestingPatients(2);
            ulong hash = Game.ComputeWorldHash(); string save = Game.Progression.SaveString();
            yield return Capture("mill-patients-return.png", patientDetail: true);
            Assert.AreEqual(hash, Game.ComputeWorldHash()); Assert.AreEqual(save, Game.Progression.SaveString());
            MoveStory(0, 1000); MoveStory(0, 24000); TravelStory(); yield return null;
            for (int i = 0; i < 3; i++) Assert.IsNull(Find("OldMill_Patient_" + i));
        }

        private void AssertRestingPatients(int expected)
        {
            int count = 0;
            for (int i = 0; i < 3; i++)
            {
                var patient = Find("OldMill_Patient_" + i);
                if (patient == null) continue;
                count++;
                Assert.IsFalse(patient.GetComponent<Renderer>().enabled, "A capsule is not patient art");
                var art = patient.transform.Find("Art_MillPatient" + i);
                Assert.IsNotNull(art, "The saved patient needs resting humanoid art");
                Assert.IsEmpty(art.GetComponentsInChildren<Animator>(), "Baked resting poses need no animator");
                Assert.IsEmpty(art.GetComponentsInChildren<Collider>());
                var renderers = art.GetComponentsInChildren<Renderer>();
                Assert.IsNotEmpty(renderers);
                Bounds bounds = renderers[0].bounds;
                foreach (var renderer in renderers)
                {
                    bounds.Encapsulate(renderer.bounds);
                    foreach (var material in renderer.sharedMaterials)
                    {
                        Assert.IsTrue(material != null && material.shader.isSupported);
                        if (renderer.name != "Blanket")
                        {
                            Assert.IsNotNull(material.mainTexture, "Patient skin and clothing must retain their baked colour atlas");
                            Assert.Greater(material.color.maxColorComponent, .05f, "Patient materials must not turn black during conversion");
                        }
                    }
                }
                Assert.That(bounds.size.z, Is.InRange(1.7f, 2.3f));
                Assert.Less(bounds.size.x, 1.45f); Assert.Less(bounds.size.y, .8f);
                Assert.That(bounds.min.y, Is.InRange(.3f, .38f));
                Assert.AreEqual(-4 - i * 2.5f, bounds.center.x, .05f);
                Assert.AreEqual(5, bounds.center.z, .05f);
                int vertices = 0;
                foreach (var mesh in art.GetComponentsInChildren<MeshFilter>()) vertices += mesh.sharedMesh.vertexCount;
                Assert.That(vertices, Is.InRange(500, 20000));
            }
            Assert.AreEqual(expected, count);
        }

        [UnityTest]
        public IEnumerator MillRefugeKeepsCluesAndTravelAccessible()
        {
            yield return CompleteSupplyJourney();
            var refuge = Find("OldMill_Refuge"); Assert.IsNotNull(refuge);
            Assert.IsNotNull(Find("OldMill_Shelter_Canvas"));
            Assert.IsNotNull(Find("OldMill_Dressing_Roll_0"));
            if (Resources.Load<GameObject>("ARE/Visuals/EntryVillageWorld") != null)
                for (int i = 0; i < 6; i++)
                {
                    var plant = Find("Route_Grass_-1_" + i); Assert.IsNotNull(plant);
                    int plantVertices = 0;
                    foreach (var mesh in plant.GetComponentsInChildren<MeshFilter>()) plantVertices += mesh.sharedMesh.vertexCount;
                    Assert.Greater(plantVertices, 40, "Roadside plants must be real foliage, not blockout cubes");
                }
            for (int i = 0; i < 4; i++)
            {
                ArenaSimulation.MillShelterPost(i, out long x, out long z);
                var post = Find("OldMill_Shelter_Post_" + i);
                Assert.IsNotNull(post); Assert.IsFalse(Game.CanStand(x, z));
                Assert.AreEqual(x * .001f, post.transform.position.x, .001f);
                Assert.AreEqual(z * .001f, post.transform.position.z, .001f);
                Assert.AreEqual(ArenaSimulation.MillShelterPostHalfWidthMm * .002f,
                    post.GetComponent<Renderer>().bounds.size.x, .001f);
            }
            foreach (var collider in refuge.GetComponentsInChildren<Collider>()) Assert.IsFalse(collider.enabled);
            Assert.Greater(Find("OldMill_Shelter_Canvas").GetComponent<Renderer>().bounds.min.y, 2.8f);
            int vertices = 0;
            foreach (var filter in refuge.GetComponentsInChildren<MeshFilter>()) vertices += filter.sharedMesh.vertexCount;
            Assert.Less(vertices, 100000, "Refuge and roadside dressing must have bounded geometry");
            foreach (var renderer in refuge.GetComponentsInChildren<Renderer>())
            {
                foreach (var material in renderer.sharedMaterials) Assert.IsTrue(material != null && material.shader.isSupported);
            }
            foreach (Transform part in refuge.transform)
                if (part.name.StartsWith("Route_OuterRocks"))
                    foreach (var renderer in part.GetComponentsInChildren<Renderer>())
                        Assert.Greater(Mathf.Abs(renderer.bounds.center.x) - renderer.bounds.extents.x, 27f);
            ulong hash = Game.ComputeWorldHash(); string save = Game.Progression.SaveString();
            yield return Capture("mill-refuge-return.png", refugeDetail: true);
            Assert.AreEqual(hash, Game.ComputeWorldHash()); Assert.AreEqual(save, Game.Progression.SaveString());
            MoveStory(0, 5000); MoveStory(0, -24000); TravelStory(); yield return null;
            Assert.AreEqual(3, Game.Progression.EntryAct);
            Assert.IsNull(Find("OldMill_Refuge")); Assert.IsNotNull(Find("AshRoad_Verges"));
            yield return Capture("ash-road-verges.png");
        }

        /// <summary>Investigate all clues through the shipped action queue, then return the discovery to Ilyan.</summary>
        [UnityTest]
        public IEnumerator CryptInvestigationOpensSafelyAndReportsLocally()
        {
            yield return CompleteSupplyJourney();
            MoveStory(0, 24000); TravelStory();
            Assert.AreEqual(5, Game.Progression.EntryAct);
            MoveStory(0, 0); MoveStory(-6500, 0);
            yield return StoryAction(HungerAction.StoreBandage);
            MoveStory(0, 0); MoveStory(0, -3000); MoveStory(6500, -3000);
            yield return StoryAction(HungerAction.StoreTracks);
            MoveStory(0, -3000); MoveStory(0, 18000);
            yield return StoryAction(HungerAction.InspectSeal);
            Assert.AreEqual(7, Game.Progression.Investigation.Clues);
            Assert.IsTrue(Find("OldStore_SealedGate").activeSelf);
            Assert.IsFalse(Game.CanStand(0, 21000));
            Assert.AreEqual(4, Find("OldStore_SealedGate").transform.localScale.x);
            Assert.AreEqual(6, Find("OldStore_Floor").transform.localScale.x);
            AssertInvestigationArt("OldStore_Crates_0", 4f, 4f);
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            yield return Capture("act5-store-seal.png");
            yield return StoryAction(HungerAction.OpenSeal);
            Assert.IsFalse(Find("OldStore_SealedGate").activeSelf);
            Assert.AreEqual(SealApproach.Investigated, Game.Progression.Investigation.Approach);
            MoveStory(0, 24000); TravelStory();
            Assert.AreEqual(6, Game.Progression.EntryAct);
            int hp = Game.PlayerHealth;
            MoveStory(0, -3000); for (int i = 0; i < 15; i++) Game.Step();
            Assert.AreEqual(hp, Game.PlayerHealth);
            Assert.AreEqual(0, Game.Progression.Investigation.TrapTicks);
            AssertInvestigationArt("HiddenCrypt_Sarcophagus_0", 3f, 5.6f);
            MoveStory(0, 15000); yield return StoryAction(HungerAction.InspectCryptTrace);
            Assert.IsTrue(Game.Progression.Investigation.TraceFound);
            Assert.IsFalse(Game.Progression.Investigation.Reported);
            Assert.IsFalse(Game.HungerForwardOpen);
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            yield return Capture("act6-inner-door.png");
            for (int act = 6; act >= 3; act--) { MoveStory(0, -24000); TravelStory(); }
            Assert.AreEqual(2, Game.Progression.EntryAct);
            Assert.IsFalse(Game.ActOnHunger(HungerAction.ReportCrypt).Accepted);
            var ilyan = Game.Npcs.Find(n => n.Id == 0);
            ilyan.Xmm = Game.PlayerXmm + 1000; ilyan.Zmm = Game.PlayerZmm; ilyan.InteractionCooldownTicks = 0;
            yield return StoryAction(HungerAction.ReportCrypt);
            Assert.IsTrue(Game.Progression.Investigation.Reported);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), out var saved));
            Assert.IsTrue(saved.Investigation.Reported);
        }

        /// <summary>The forced route exposes a native warning, actual damage and an unchanged reloaded checkpoint.</summary>
        [UnityTest]
        public IEnumerator CryptSealBreakPersistsWarningDamageAndSpentTrap()
        {
            yield return CompleteSupplyJourney();
            MoveStory(0, 24000); TravelStory(); MoveStory(0, 18000);
            yield return StoryAction(HungerAction.InspectSeal);
            var actions = (HungerAction[])typeof(ArenaRuntime).GetMethod("HungerActions", Flags).Invoke(_runtime, null);
            CollectionAssert.Contains(actions, HungerAction.BreakDungeonSeal);
            CollectionAssert.DoesNotContain(actions, HungerAction.OpenDungeonSeal);
            // Keep exercising the pre-AC14 trap/checkpoint here; the offered UI now starts the generated dungeon.
            yield return StoryAction(HungerAction.BreakSeal);
            MoveStory(0, 24000); TravelStory();
            MoveStory(0, -3000);
            Assert.Greater(Game.Progression.Investigation.TrapTicks, 0);
            typeof(ArenaRuntime).GetMethod("UpdateInvestigationPresentation", Flags).Invoke(_runtime, null);
            typeof(ArenaRuntime).GetMethod("UpdatePresentation", Flags).Invoke(_runtime, new object[] { 1f });
            Assert.IsTrue(Find("HiddenCrypt_FallWarning").activeSelf);
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            yield return Capture("act6-fall-warning.png");
            int hp = Game.PlayerHealth;
            for (int i = 0; i < 15; i++) Game.Step();
            Assert.AreEqual(hp - 320, Game.PlayerHealth);
            Assert.AreEqual(-1, Game.Progression.Investigation.TrapTicks);
            typeof(ArenaRuntime).GetMethod("SaveCharacter", Flags, null, new[] { typeof(CharacterProgression) }, null).Invoke(_runtime, new object[] { Game.Progression });
            long x = Game.PlayerXmm, z = Game.PlayerZmm;
            foreach (var root in _scene.GetRootGameObjects()) Object.Destroy(root);
            yield return null;
            _runtime = StartEntryInFixtureSlot("Reload_Crypt_Runtime"); _runtime.enabled = false;
            Assert.AreEqual(6, Game.Progression.EntryAct);
            Assert.AreEqual(hp - 320, Game.PlayerHealth);
            Assert.AreEqual(x, Game.PlayerXmm); Assert.AreEqual(z, Game.PlayerZmm);
            Assert.IsFalse(Find("HiddenCrypt_FallWarning").activeSelf);
            Assert.IsTrue(Find("HiddenCrypt_SpentFall").activeSelf);
            for (int i = 0; i < 20; i++) Game.Step();
            Assert.AreEqual(hp - 320, Game.PlayerHealth);
        }

        /// <summary>Require the reviewed passive mesh to fit the same footprint as the Core obstacle.</summary>
        private void AssertInvestigationArt(string name, float width, float depth)
        {
            var root = Find(name); Assert.IsNotNull(root);
            Bounds bounds = new Bounds(); bool first = true;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
                if (renderer.enabled) { if (first) { bounds = renderer.bounds; first = false; } else bounds.Encapsulate(renderer.bounds); }
            Assert.IsFalse(first); Assert.AreEqual(width, bounds.size.x, .03f); Assert.AreEqual(depth, bounds.size.z, .03f);
            Assert.AreEqual(0, bounds.min.y, .03f);
            if (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("ARE_ENTRY_EVIDENCE_DIR")))
                Assert.IsFalse(root.GetComponent<Renderer>().enabled, "Native art acceptance must bind the reviewed private mesh");
        }

        /// <summary>Play the road encounter through actual Core attacks, Unity projections, the action queue and PlayerPrefs.</summary>
        [UnityTest]
        public IEnumerator HunterBearRescuePersistsAndProjectsReviewedAnimations()
        {
            _runtime.enabled = false;
            ArrangeCryptKill(); CollectCryptLoot();
            MoveStory(0, 24000); TravelStory();
            var ilyan = Game.Npcs.Find(n => n.Id == 0); ilyan.Xmm = Game.PlayerXmm + 1000; ilyan.Zmm = Game.PlayerZmm;
            yield return StoryAction(HungerAction.HearIlyan);
            MoveStory(0, 24000); TravelStory(); MoveStory(0, 3000);
            typeof(ArenaRuntime).GetMethod("UpdateRoadPresentation", Flags).Invoke(_runtime, null);
            var bearArt = Find("ARE_Road_Bear"); Assert.IsNotNull(bearArt);
            if (PassiveArtVisuals.Has("RoadBear") || !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("ARE_REQUIRE_PRIVATE_ART")))
            {
                Assert.IsNotEmpty(bearArt.GetComponentsInChildren<SkinnedMeshRenderer>(), "Owned bear model is required for art acceptance");
                var animator = bearArt.GetComponentInChildren<Animator>(); Assert.IsNotNull(animator);
                foreach (string state in new[] { "Idle", "Run", "Attack", "Death" }) Assert.IsTrue(animator.HasState(0, Animator.StringToHash(state)), state);
                Assert.IsFalse(animator.applyRootMotion);
                foreach (var clip in animator.runtimeAnimatorController.animationClips)
                {
                    Assert.Greater(clip.length, .25f, "Encounter clips must have usable duration");
                    Assert.AreEqual(0, clip.events.Length, "Vendor events must not execute gameplay");
                }
                var bones = bearArt.GetComponentInChildren<SkinnedMeshRenderer>().bones;
                Assert.IsNotEmpty(bones);
                var positions = new Vector3[bones.Length];
                var rotations = new Quaternion[bones.Length];
                foreach (string state in new[] { "Run", "Attack", "Death" })
                {
                    animator.Play(state, 0, 0f); animator.Update(0f);
                    for (int i = 0; i < bones.Length; i++)
                    { positions[i] = bones[i].localPosition; rotations[i] = bones[i].localRotation; }
                    bool moved = false;
                    foreach (float time in new[] { .25f, .5f, .75f, .95f })
                    {
                        animator.Play(state, 0, time); animator.Update(0f);
                        for (int i = 0; i < bones.Length; i++)
                            moved |= Vector3.Distance(positions[i], bones[i].localPosition) > .001f ||
                                Quaternion.Angle(rotations[i], bones[i].localRotation) > .5f;
                    }
                    Assert.IsTrue(moved, state + " must move real model bones, not hold a bind pose");
                }
                animator.Play("Idle", 0, 0f); animator.Update(0f);
            }
            var crafting = Game.Progression.Crafting;
            if (crafting.PotionCount(PotionType.Heal) == 0)
                Assert.IsTrue(crafting.AddPotion(PotionType.Heal, PotionTier.Small), "The rescue fixture must provide a flask charge.");
            int healChargesBefore = crafting.PotionCount(PotionType.Heal);
            int lowestPlayerHealth = Game.PlayerHealth;
            bool healingFlaskStarted = false;
            bool arrow = false, warning = false, sawSwipe = false;
            int swipesAtHero = 0;
            for (int tick = 0; tick < 1500 && !Game.GameOver && !Game.Progression.Road.Bear.IsDead; tick++)
            {
                var h = Game.Progression.Road; var bear = h.Bear;
                bool atHero = bear.BossWindupTicks > 0 && h.StrikePlayer;
                if (atHero && !sawSwipe) swipesAtHero++;
                sawSwipe = atHero;
                if (atHero)
                {
                    long away = Game.PlayerXmm >= h.StrikeX ? 10000 : -10000;
                    Game.SetMoveInput(away, 0);
                    // Combat v2, revision 8 (#433): the roll (2.34 m over 9 ticks) is still rolling when the 2.4 m swipe
                    // lands, so roll late, through the swipe. The first swipe is taken on purpose, so the flask's
                    // low-health condition below is exercised (Core lock: RattlerTempoTests, bear-tempo-*).
                    if (Game.CombatV2 && swipesAtHero > 1 && bear.BossWindupTicks <= 3) Game.StartDodge(away, 0);
                }
                else
                {
                    long dx = bear.Xmm - Game.PlayerXmm, dz = bear.Zmm - Game.PlayerZmm;
                    Game.SetMoveInput(dx * dx + dz * dz > 2700L * 2700 ? System.Math.Sign(dx) * 10000 : 0,
                        dx * dx + dz * dz > 2700L * 2700 ? System.Math.Sign(dz) * 10000 : 0);
                }
                // Combat v2 commits to each swing: keep the bear busy with short swings and cast Ruin only when
                // its long windup ends before the bear can strike again. A ready flask takes priority over attacks.
                bool startedDrink = false;
                if (!healingFlaskStarted && Game.PlayerHealth * 4 < Game.MaxPlayerHealth * 3 &&
                    Game.ActionKind == CombatActionKind.None && bear.BossWindupTicks == 0 &&
                    bear.AttackCooldownTicks > CombatV2Rules.Drink.Startup + 1 &&
                    crafting.PotionCount(PotionType.Heal) > 0)
                    healingFlaskStarted = startedDrink = Game.DrinkPotion(PotionType.Heal);
                if (!Game.CombatV2) { Game.ActivateSkill(0); Game.ActivateSkill(1); Game.ActivateSkill(3); }
                else if (!atHero && !startedDrink)
                {
                    // Strike only with what ends, with a tick to roll, before the next swipe at the hero can land: after
                    // the swipe at the hunter and its 20-tick rest, or after the current rest, plus the 8-tick windup.
                    int window = bear.BossWindupTicks > 0 ? bear.BossWindupTicks + 20 + 8 : bear.AttackCooldownTicks + 8;
                    var weapon = Game.Progression.Equipment.Weapon?.Definition;
                    int haste = Game.Progression.GearBonus(WeaponAffix.Haste);
                    // Each strike must also leave the roll's real stamina cost: none comes back while it runs.
                    bool Affords(ActionTiming action) => action.Total + 2 <= window && Game.Stamina - action.Stamina >= Game.DodgeStaminaCost;
                    if (Affords(CombatV2Rules.Ruin)) Game.ActivateSkill(3);
                    if (Affords(CombatV2Rules.Heavy(weapon, haste))) Game.ActivateSkill(1);
                    if (Affords(CombatV2Rules.Primary(weapon, haste))) Game.ActivateSkill(0);
                }
                Game.Step(); typeof(ArenaRuntime).GetMethod("UpdateRoadPresentation", Flags).Invoke(_runtime, null);
                typeof(ArenaRuntime).GetMethod("UpdatePresentation", Flags).Invoke(_runtime, new object[] { 1f });
                lowestPlayerHealth = System.Math.Min(lowestPlayerHealth, Game.PlayerHealth);
                if (!warning && h.Bear.BossWindupTicks > 0)
                {
                    warning = true; Assert.IsTrue(Find("ARE_Bear_Swipe_Warning").activeSelf);
                    Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget(); yield return Capture("hunter-bear-telegraph.png");
                }
                arrow |= h.ArrowFlash > 0;
            }
            var road = Game.Progression.Road;
            string outcome = Game.GameOver ? "game over" : road.Rescued ? "rescued" : road.Bear.IsDead ? "bear dead, hunter not rescued" : "bear alive";
            string fight = "bear " + road.Bear.Health + "/" + road.Bear.MaxHealth + ", hunter " + road.HunterHealth + ", player " + Game.PlayerHealth +
                ", player damage " + road.PlayerDamage + ", dodged " + Game.DodgedAttacks + ", tick " + Game.CurrentTick +
                ", flask charges at start " + healChargesBefore + ", lowest player health " + lowestPlayerHealth + "/" + Game.MaxPlayerHealth +
                ", outcome " + outcome;
            Assert.IsTrue(healingFlaskStarted, "The rescue must use the Combat V2 healing flask. " + fight);
            Assert.Less(lowestPlayerHealth * 4, Game.MaxPlayerHealth * 3, "The rescue should exercise the flask's low-health condition. " + fight);
            Assert.Less(Game.Progression.Crafting.PotionCount(PotionType.Heal), healChargesBefore,
                "The flask's five-tick windup must reach its effect tick before the rescue is accepted.");
            Assert.IsFalse(Game.GameOver, fight); Assert.IsTrue(road.Rescued, fight); Assert.IsTrue(arrow && warning, fight);
            // The slower revision-8 fight (#433) ends on other ticks and can leave a supply on the road; the passage refuses
            // travel while anything lies on the ground ("Deine Beute liegt noch hier"), so take it as a player would.
            for (int pickup = 0; pickup < 8 && Game.LootOnGround; pickup++)
            {
                bool item = Game.GroundLoot.Count > 0;
                MoveStory(item ? Game.GroundLoot[0].Xmm : Game.GroundSupplies[0].Xmm, item ? Game.GroundLoot[0].Zmm : Game.GroundSupplies[0].Zmm);
                Assert.IsTrue(Game.TryCollectLoot(), "What the fight left on the road is within reach (loot " + Game.GroundLoot.Count +
                    ", supplies " + Game.GroundSupplies.Count + "). " + fight);
            }
            Assert.IsFalse(Game.LootOnGround, "Nothing stays on the road after the rescue. " + fight);
            typeof(ArenaRuntime).GetMethod("UpdateRoadPresentation", Flags).Invoke(_runtime, null);
            var purse = Find("ARE_HunterPurse");
            Assert.IsNotNull(purse);
            Assert.IsNotNull(purse.transform.Find("CoinStack"));
            Assert.IsNotNull(purse.transform.Find("SupplySack"));
            Assert.IsEmpty(purse.GetComponentsInChildren<Light>());
            foreach (var lod in purse.GetComponentsInChildren<LODGroup>())
                Assert.That(lod.GetLODs()[0].renderers[0].bounds.min.y, Is.EqualTo(0f).Within(.05f));
            MoveStory(2000, -5000);
            Assert.IsFalse((bool)typeof(ArenaRuntime).GetMethod("CanShowHunterAction", Flags).Invoke(_runtime, null));
            MoveStory(2000, 9000);
            Assert.IsTrue((bool)typeof(ArenaRuntime).GetMethod("CanShowHunterAction", Flags).Invoke(_runtime, null));
            typeof(ArenaRuntime).GetField("_pendingHunterAction", Flags).SetValue(_runtime, 0);
            TickOnce();
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), out var saved));
            Assert.IsTrue(saved.Road.Rescued && saved.Road.FavorClaimed); Assert.AreEqual(0, saved.Road.Purse);
            typeof(ArenaRuntime).GetMethod("UpdateRoadPresentation", Flags).Invoke(_runtime, null);
            Assert.IsFalse(purse.activeSelf, "Claiming the Core purse removes the projected coins");
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget(); yield return Capture("hunter-bear-rescued.png");
            var speech = _runtime.GetComponentInChildren<AshenAtmosphere>();
            StringAssert.Contains("Jäger", speech.Subtitle);
            MoveStory(2000, -5000);
            speech.ObserveTick(Game, Game.PlayerXmm, Game.PlayerZmm, Game.PlayerHealth);
            Assert.IsEmpty(speech.Subtitle, "Leaving the rescued hunter must stop his local dialogue.");
            Assert.IsFalse(Find("NPC speech").GetComponent<AudioSource>().isPlaying);
            foreach (var root in _scene.GetRootGameObjects()) Object.Destroy(root);
            yield return null;
            _runtime = StartEntryInFixtureSlot("Reload_Hunter_Runtime"); yield return null; _runtime.enabled = false;
            Assert.IsTrue(Game.Progression.Road.Rescued && Game.Progression.Road.FavorClaimed);
            Assert.IsFalse(Game.InteractHunter(false).Accepted);
            yield return VerifyHunterMillPassage();
        }

        private IEnumerator VerifyHunterMillPassage()
        {
            MoveStory(2000, 9000);
            CallWorldInteraction("QueueCompanionAction", 0);
            TickOnce();
            Assert.IsTrue(Game.CompanionPresent);
            Assert.AreEqual(CompanionStatus.Following, Game.Progression.Companion.Status);
            var experience = Game.Progression.Companion.TotalExperience;

            MoveStory(0, ArenaSimulation.PassageZmm);
            Assert.IsTrue(Game.AtWorldPassage);
            TickOnce();
            Assert.AreEqual(3, Game.Progression.EntryAct);
            Assert.IsTrue(Game.CompanionPresent, "A locked passage keeps the hunter on the road");

            MoveStory(ArenaSimulation.AshRoadBandageXmm, ArenaSimulation.AshRoadBandageZmm - 1300);
            CallWorldInteraction("UpdatePresentation", 1f);
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            TapWorldLabel("Story", (int)HungerAction.InspectTrail);
            TickOnce();
            Assert.AreEqual(2, Game.Progression.HungerStage);

            MoveStory(0, ArenaSimulation.PassageZmm);
            TickOnce();
            Assert.AreEqual(4, Game.Progression.EntryAct, "The mill passage commits with the following hunter: at passage " + Game.AtWorldPassage +
                ", forward open " + Game.HungerForwardOpen + ", ground loot " + Game.GroundLoot.Count + ", ground supplies " + Game.Progression.Supplies.Ground.Count +
                ", game over " + Game.GameOver + ", save reads back " + CharacterProgression.TryLoad(Game.Progression.SaveString(), NativeJourneyMaps, out _) +
                ", message '" + typeof(ArenaRuntime).GetField("_message", Flags).GetValue(_runtime) + "'");
            Assert.IsTrue(Game.CompanionPresent);
            Assert.AreEqual(CompanionStatus.Following, Game.Progression.Companion.Status);
            Assert.AreEqual(experience, Game.Progression.Companion.TotalExperience, "Travel cannot award companion experience");
            yield return null;
            Assert.AreEqual(1, Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .Count(t => t.name == "ARE_Companion_Hunter" && t.gameObject.scene == _scene));

            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), NativeJourneyMaps, out var saved));
            Assert.AreEqual(4, saved.EntryAct);
            Assert.AreEqual(4, saved.Companion.Area);
            Assert.AreEqual(CompanionStatus.Following, saved.Companion.Status);
            yield return ReloadEntryCheckpoint();
            Assert.AreEqual(4, Game.Progression.EntryAct);
            Assert.IsTrue(Game.CompanionPresent);
            Assert.AreEqual(saved.Companion.Health, Game.Progression.Companion.Health);
            Assert.AreEqual(saved.Companion.Xmm, Game.Progression.Companion.Xmm);
            Assert.AreEqual(saved.Companion.Zmm, Game.Progression.Companion.Zmm);
            CallWorldInteraction("UpdateCompanionPresentation", 1f);
            Assert.IsNotNull(Find("ARE_Companion_Hunter"));

            MoveStory(0, ArenaSimulation.ReturnPassageZmm);
            TickOnce();
            Assert.AreEqual(3, Game.Progression.EntryAct);
            Assert.IsTrue(Game.CompanionPresent, "A following hunter returns to the road with the player");
            CallWorldInteraction("QueueCompanionAction", 1);
            TickOnce();
            Assert.AreEqual(CompanionStatus.Waiting, Game.Progression.Companion.Status);
            long waitingX = Game.Progression.Companion.Xmm, waitingZ = Game.Progression.Companion.Zmm;

            MoveStory(0, ArenaSimulation.PassageZmm);
            TickOnce();
            Assert.AreEqual(4, Game.Progression.EntryAct);
            Assert.IsFalse(Game.CompanionPresent, "A waiting hunter stays on the road");
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), NativeJourneyMaps, out saved));
            Assert.AreEqual(3, saved.Companion.Area);
            Assert.AreEqual(CompanionStatus.Waiting, saved.Companion.Status);
            Assert.AreEqual(waitingX, saved.Companion.Xmm);
            Assert.AreEqual(waitingZ, saved.Companion.Zmm);
        }

        [UnityTest]
        public IEnumerator OutdoorBackdropFollowsTravelWithoutChangingTheCore()
        {
            Assert.IsNull(Find("ARE_Outdoor_Backdrop"), "The opening crypt keeps its interior atmosphere");
            yield return CompleteSupplyJourney();
            Assert.AreEqual(4, Game.Progression.EntryAct);
            var backdrop = Find("ARE_Outdoor_Backdrop");
            Assert.IsNotNull(backdrop, "The mill must have a surrounding landscape, not a void horizon");
            Assert.IsNotNull(Find("Outdoor_Sky"));
            Assert.IsNotNull(Find("Outdoor_FarRidge"));
            foreach (var collider in backdrop.GetComponentsInChildren<Collider>(true))
                Assert.IsFalse(collider.enabled, "Backdrop geometry must never supply gameplay collision");
            int vertices = 0;
            foreach (var filter in backdrop.GetComponentsInChildren<MeshFilter>())
            {
                vertices += filter.sharedMesh.vertexCount;
                Assert.IsNotNull(filter.GetComponent<Renderer>().sharedMaterial);
                Assert.IsTrue(filter.GetComponent<Renderer>().sharedMaterial.shader.isSupported);
            }
            Assert.Less(vertices, 30000, "The distant landscape has a bounded geometry budget");
            ulong hash = Game.ComputeWorldHash(); string save = Game.Progression.SaveString();
            var rig = Camera.main.GetComponent<ArenaCameraRig>();
            rig.SnapToTarget();
            yield return Capture("outdoor-mill-north.png");
            Assert.AreEqual(hash, Game.ComputeWorldHash()); Assert.AreEqual(save, Game.Progression.SaveString());
            MoveStory(0, 24000); TravelStory(); yield return null;
            Assert.AreEqual(5, Game.Progression.EntryAct);
            Assert.IsNull(Find("ARE_Outdoor_Backdrop"), "Leaving the outdoor regions removes their backdrop");
        }

        /// <summary>Use fixed-tick input to reach an interaction or portal; no player teleport fixtures.</summary>
        private void MoveStory(long x, long z)
        {
            for (int tick = 0; tick < 150; tick++)
            {
                long dx = x - Game.PlayerXmm, dz = z - Game.PlayerZmm;
                if (System.Math.Abs(dx) < 600 && System.Math.Abs(dz) < 600) { Game.SetMoveInput(0, 0); return; }
                Game.SetMoveInput(System.Math.Abs(dx) < 500 ? 0 : System.Math.Sign(dx) * 10000,
                    System.Math.Abs(dz) < 500 ? 0 : System.Math.Sign(dz) * 10000); Game.Step();
            }
            Assert.Fail("Story movement did not reach its target");
        }

        /// <summary>Invoke the real travel adapter, including checkpoint write/readback and projection replacement.</summary>
        private void TravelStory()
        {
            typeof(ArenaRuntime).GetMethod("AdvanceCrypt", Flags).Invoke(_runtime, null);
            CrossCourt();
            // Story tests model a player who already watched the first-arrival scene; its own test covers playback.
            if (Game.ArrivalScenePending) Assert.IsTrue(Game.CompleteArrivalScene());
        }

        /// <summary>Travel like <see cref="TravelStory"/> but leave the first-arrival scene to the runtime.</summary>
        private void TravelStoryWithArrivalScene()
        { typeof(ArenaRuntime).GetMethod("AdvanceCrypt", Flags).Invoke(_runtime, null); CrossCourt(); }

        /// <summary>
        /// Between the old crypt and the village lies the bell court: walk out of the nave, west past the two figures
        /// on the path and north to the path's end, then take the passage to the village.
        /// </summary>
        private void CrossCourt(ArenaCameraRig continuityRig = null)
        {
            if (!Game.InCourt) return;
            Assert.IsTrue(WalkCourt(CourtLayout.ExitXmm, CourtLayout.ExitZmm, 1500), "the bell tower's door is reachable on foot: " + Game.PlayerXmm + "," + Game.PlayerZmm);
            Assert.IsTrue(Game.AtWorldPassage, "the passage waits at the bell tower's door: " + Game.PlayerXmm + "," + Game.PlayerZmm);
            FollowPilgrimPassage(true, continuityRig);
        }

        // Story fixtures are synchronous. Exercise the real input poll, gate,
        // walk and checkpoint transaction on the runtime's normal Core ticks.
        // Frame-by-frame touch and rendering are covered by the player runs.
        private void FollowPilgrimPassage(bool fromCourt, ArenaCameraRig continuityRig = null)
        {
#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
            var start = Game;
            Assert.IsTrue(fromCourt ? start.InCourt && start.AtWorldPassage : start.AtVillageCourtGate);
            // Walk out of the south trigger first. MoveStory and WalkPlayerTo
            // can stop on either side of its centre, including the last free cell.
            if (!fromCourt) MoveStory(0, ArenaSimulation.ReturnPassageZmm + 2000);
            Assert.AreEqual(100, ArenaSimulation.TickMs);
            var prior = ((long x, long z)?)WorldRuntimeField("_scriptedMove");
            long last = -1;
            var cameraHero = continuityRig == null ? null : (Transform)WorldRuntimeField("_hero");
            if (continuityRig != null) Assert.IsNotNull(cameraHero);
            try
            {
                _runtime.ScriptMove(fromCourt ? (-10000L, 0L) : (0L, -10000L));
                for (int input = 0; input < 100 && ReferenceEquals(Game, start); input++)
                {
                    Vector3 beforeFocus = continuityRig == null ? Vector3.zero : continuityRig.FocusPoint;
                    TickOnce();
                    Assert.IsFalse(Game.GameOver || (bool)WorldRuntimeField("_storageFault"));
                    if (continuityRig != null)
                    {
                        Assert.AreSame(cameraHero, WorldRuntimeField("_hero"), "The exterior join keeps its hero");
                        bool crossed = !ReferenceEquals(Game, start);
                        // CommitPassage changes the native chart, not the physical
                        // focus: destination * (turn * f + shift) = source * f.
                        if (crossed)
                            Assert.AreEqual(0f, Vector3.Distance(beforeFocus, continuityRig.FocusPoint), .01f,
                                "The exterior join must preserve its world-space camera focus before LateUpdate");
                        var target = cameraHero.position + Vector3.up * ArenaCameraRig.HeadHeight;
                        var expected = Vector3.Lerp(continuityRig.FocusPoint, target, 1f - Mathf.Exp(-1f));
                        Assert.IsFalse(continuityRig.Cinematic);
                        // TickOnce invokes Update synchronously, not the camera's
                        // LateUpdate. Use its actual presentation method once per tick.
                        continuityRig.AdvancePresentation(.1f);
                        Assert.AreEqual(0f, Vector3.Distance(expected, continuityRig.FocusPoint), .01f,
                            "The real camera must follow the displayed hero on the presentation tick");
                        if (crossed)
                        {
                            float pace = ArenaSimulation.PlayerSpeedMmPerTick * Game.Progression.MoveSpeedBp / 10000L * .001f;
                            // One injected tick plus at most .25 s of frame catch-up:
                            // at most three strides. The .1 s camera settles by e^-1,
                            // giving a steady lag < 2 strides, not an old district.
                            float lag = Vector2.Distance(new Vector2(continuityRig.FocusPoint.x, continuityRig.FocusPoint.z),
                                new Vector2(target.x, target.z));
                            Assert.LessOrEqual(lag, 2f * pace + .01f,
                                "The advancing camera must stay with the hero across the seam");
                        }
                    }
                    if (Game.Progression.PilgrimWalk is OpenWorldPilotPilgrimWalk walk)
                    {
                        Assert.AreEqual(fromCourt, walk.FromCourt);
                        Assert.Greater(walk.DistanceMm, last, "held input must advance along the path");
                        last = walk.DistanceMm;
                    }
                }
            }
            finally { _runtime.ScriptMove(prior); }
            Assert.Greater(last, 0L, "the story must cross the actual path");
            Assert.AreNotSame(start, Game, "the far side must install the new checkpoint");
            Assert.IsFalse(Game.Progression.PilgrimWalk.HasValue);
            Assert.IsTrue(fromCourt ? Game.IsVillage : Game.InCourt);
#else
            typeof(ArenaRuntime).GetMethod("AdvanceCrypt", Flags).Invoke(_runtime, null);
#endif
        }

        /// <summary>
        /// Walk Aschenwacht's own route with the stick, one Core tick at a time, as the Core checks do (CourtTests.WalkTo):
        /// aim a little ahead on the way and let the rules decide every move.
        /// </summary>
        /// <summary>Aschenwacht's way, keeping 2.4 m from the living Aschbeter (his strike starts at 2.12 m).</summary>
        private long[] CourtRoute(long x, long z)
        {
            var a = Game.Aschbeter;
            return a == null || a.Down ? CourtLayout.Route(Game.PlayerXmm, Game.PlayerZmm, x, z)
                : CourtLayout.Route(Game.PlayerXmm, Game.PlayerZmm, x, z, a.Xmm, a.Zmm, 2400);
        }

        private bool WalkCourt(long x, long z, long stopMm = 650, int limit = 600)
        {
            long[] route = CourtRoute(x, z);
            if (route.Length == 0) return false;
            int points = route.Length / 2, index = 0, stuck = 0;
            long lastX = Game.PlayerXmm, lastZ = Game.PlayerZmm;
            for (int tick = 0; tick < limit; tick++)
            {
                long ex = x - Game.PlayerXmm, ez = z - Game.PlayerZmm;
                if (ex * ex + ez * ez <= stopMm * stopMm) { Game.SetMoveInput(0, 0); return true; }
                // The Aschbeter shuffles after the wanderer: the way is planned round him again every few steps.
                if (tick > 0 && tick % 8 == 0 && Game.Aschbeter != null && !Game.Aschbeter.Down)
                {
                    long[] again = CourtRoute(x, z);
                    if (again.Length > 0) { route = again; points = route.Length / 2; index = 0; }
                }
                while (index < points - 1)
                {
                    long px = route[2 * index] - Game.PlayerXmm, pz = route[2 * index + 1] - Game.PlayerZmm;
                    if (px * px + pz * pz >= 700L * 700L) break;
                    index++;
                }
                int aim = System.Math.Min(points - 1, index + (stuck > 2 ? 0 : 2));
                long dx = route[2 * aim] - Game.PlayerXmm, dz = route[2 * aim + 1] - Game.PlayerZmm;
                long scale = System.Math.Max(1, System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)));
                Game.SetMoveInput(dx * 10000 / scale, dz * 10000 / scale);
                Game.Step();
                stuck = Game.PlayerXmm == lastX && Game.PlayerZmm == lastZ ? stuck + 1 : 0;
                lastX = Game.PlayerXmm; lastZ = Game.PlayerZmm;
            }
            Game.SetMoveInput(0, 0);
            return false;
        }

        /// <summary>Feed the same request queue used by touch/GUI, then wait for an actual Unity tick and save.</summary>
        private IEnumerator StoryAction(HungerAction action)
        {
            typeof(ArenaRuntime).GetField("_pendingHungerAction", Flags).SetValue(_runtime, (int)action);
            _runtime.enabled = true;
            for (int frame = 0; frame < 120 && (int)typeof(ArenaRuntime).GetField("_pendingHungerAction", Flags).GetValue(_runtime) >= 0; frame++)
                yield return null;
            _runtime.enabled = false;
            Assert.AreEqual(-1, (int)typeof(ArenaRuntime).GetField("_pendingHungerAction", Flags).GetValue(_runtime));
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), NativeJourneyMaps, out var saved));
            Assert.AreEqual(Game.Progression.HungerStage, saved.HungerStage);
        }

        /// <summary>Search only the owned fixture scene, never another test's projection.</summary>
        private GameObject Find(string name)
        {
            foreach (var root in _scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t.gameObject;
            return null;
        }

        /// <summary>A figure of private art is the real thing: a skinned body, every material textured, every animator with
        /// its controller. Tests of provisioned art call this themselves; it does not wait for an evidence folder (#312).</summary>
        private void AssertActorArt(string actorName)
        {
            var actor = Find(actorName);
            Assert.IsNotNull(actor, "Private visual acceptance requires the actual actor");
            var skins = actor.GetComponentsInChildren<SkinnedMeshRenderer>();
            Assert.IsNotEmpty(skins, "A primitive cannot satisfy actor art acceptance");
            foreach (var skin in skins)
            {
                Assert.IsNotEmpty(skin.sharedMaterials, actorName + " has a skinned mesh without any material");
                foreach (var material in skin.sharedMaterials)
                    Assert.IsTrue(material != null && material.mainTexture != null, actorName + " has an untextured character material");
            }
            var animators = actor.GetComponentsInChildren<Animator>();
            Assert.IsNotEmpty(animators, actorName + " has no animator");
            foreach (var animator in animators)
                Assert.IsNotNull(animator.runtimeAnimatorController, actorName + " is missing its idle/movement controller");
        }

        /// <summary>Optional real camera render for private visual inspection; never a gameplay input.</summary>
        private IEnumerator Capture(string name, bool heroDetail = false, bool patientDetail = false, bool refugeDetail = false, Transform actorDetail = null, Vector3? overridePosition = null, Vector3? overrideFocus = null)
        {
            string directory = System.Environment.GetEnvironmentVariable("ARE_ENTRY_EVIDENCE_DIR");
            if (string.IsNullOrEmpty(directory)) yield break;
            foreach (string actorName in Game.IsVillage ? new[] { "Wanderer", "ARE_NPC_0", "ARE_NPC_1", "ARE_NPC_2" } : new[] { "Wanderer" })
                AssertActorArt(actorName);
            yield return null;
            var camera = (Camera)typeof(ArenaRuntime).GetField("_camera", Flags).GetValue(_runtime);
            var previous = camera.targetTexture;
            Vector3 previousPosition = camera.transform.position;
            Quaternion previousRotation = camera.transform.rotation;
            var active = RenderTexture.active;
            var target = new RenderTexture(1280, 720, 24);
            var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                if (heroDetail || actorDetail != null)
                {
                    Vector3 focus = (actorDetail != null ? actorDetail : Find("Wanderer").transform).position;
                    focus.y = 1f;
                    camera.transform.position = focus + new Vector3(3f, 1.2f, 4f);
                    camera.transform.LookAt(focus);
                }
                if (patientDetail)
                {
                    Vector3 focus = new Vector3(-6.5f, .5f, 5);
                    camera.transform.position = focus + new Vector3(2.7f, 3.4f, -4f);
                    camera.transform.LookAt(focus);
                }
                if (refugeDetail)
                {
                    camera.transform.position = new Vector3(1, 5.5f, -8);
                    camera.transform.LookAt(new Vector3(-5.5f, 1.3f, 3.8f));
                }
                // Apply the test-only pose after the coroutine's yield. The live
                // Fable camera rig otherwise resets it during LateUpdate.
                if (overridePosition.HasValue)
                {
                    if (!overrideFocus.HasValue)
                        throw new System.ArgumentException("Forced camera pose needs a focus");
                    camera.transform.position = overridePosition.Value;
                    camera.transform.LookAt(overrideFocus.Value);
                }
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                pixels.Apply();
                System.IO.Directory.CreateDirectory(directory);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(directory, name),
                    name.EndsWith(".jpg",System.StringComparison.OrdinalIgnoreCase)?pixels.EncodeToJPG(90):pixels.EncodeToPNG());
            }
            finally
            {
                camera.transform.SetPositionAndRotation(previousPosition, previousRotation);
                camera.targetTexture = previous; RenderTexture.active = active;
                Object.Destroy(pixels); target.Release(); Object.Destroy(target);
            }
        }
    }
}
