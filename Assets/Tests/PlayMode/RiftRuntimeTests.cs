using System.Collections;
using System.IO;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest, Timeout(600000)]
        public IEnumerator RiftRouteProjectsTheLockedStrikeAndTransformation()
        {
            yield return RiftJourney(false);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator RiftSidePathProjectsTheThreePhasesAndPersistsTheReward()
        {
            yield return RiftJourney(true);
        }

        private IEnumerator RiftJourney(bool duel)
        {
            // The prepared station history and a trained fighter let us stand still through attacks for
            // inspection. No encounter, enemy, hit, item, path flag or checkpoint is fabricated here.
            InstallJourneyStationFixture();
            var profile = Game.Progression;
            profile.UseCombatV2();
            profile.EarnExperience(CharacterProgression.RequiredExperienceForLevel(199));
            for (int i = 0; i < 198; i++) Assert.IsTrue(profile.TrySpendMastery(i < 99 ? MasteryPath.Vitality : MasteryPath.Might));
            // Start the trained station fixture at its earned health before Woodland saves its pose.
            typeof(ArenaRuntime).GetMethod("InstallNewRun", Flags).Invoke(_runtime, new object[] {
                new ArenaSimulation(71, profile, 1, LootCatalog.Version1, NativeJourneyMaps), "Aschenzoll" });
            Assert.AreEqual(Game.MaxPlayerHealth, Game.PlayerHealth);
            RiftSave();
            const string reducedKey = AshenAtmosphere.PreferencePrefix + "reduced";
            bool had = PlayerPrefs.HasKey(reducedKey);
            int old = PlayerPrefs.GetInt(reducedKey);
            try
            {
                PlayerPrefs.SetInt(reducedKey, duel ? 0 : 1);
                yield return ReloadEntryCheckpoint();
            }
            finally
            {
                if (had) PlayerPrefs.SetInt(reducedKey, old); else PlayerPrefs.DeleteKey(reducedKey);
                PlayerPrefs.Save();
            }
            Assert.IsTrue(Game.InAschenzoll && Game.CombatV2);
            MoveStory(ArenaSimulation.NordwechselXmm, ArenaSimulation.NordwechselZmm);
            yield return RiftTravel(1);
            var atmosphere = (AshenAtmosphere)typeof(ArenaRuntime).GetField("_atmosphere", Flags).GetValue(_runtime);
            Assert.AreEqual(!duel, atmosphere.ReducedEffects);
            var demon = Game.Monsters.Single(m => m.Rift == RiftFoe.LittleDemon);
            var warden = Game.Monsters.Single(m => m.Kind == 3);
            Assert.AreEqual(4, Game.Monsters.Count);
            MoveStory(0, -18000);
            RiftWaitUntil(() => demon.RiftTransforming);
            var actor = RiftActorView(demon);
            var small = actor.Find("Rift_LittleDemon");
            int hp = Game.PlayerHealth, enemyHp = demon.Health;
            var ordinal = Game.Progression.LifetimeKills;
            RiftRing(demon, 9, 2600);
            yield return RiftFrame(demon, duel, "01-demon");
            for (int i = 9; i > 0; i--)
            {
                Assert.AreEqual(i, demon.RiftWarningTicks);
                Assert.IsTrue(small.gameObject.activeInHierarchy);
                if (i == 3 && !duel) Assert.IsTrue(Game.StartDodge(10000, 0));
                Game.Step();
                RiftProject();
                if (i > 1) Assert.AreEqual(RiftFoe.LittleDemon, demon.Rift);
            }
            Assert.AreEqual(RiftFoe.HellBrute, demon.Rift);
            Assert.AreSame(actor, RiftActorView(demon));
            Assert.IsFalse(small.gameObject.activeInHierarchy);
            Assert.AreEqual(enemyHp, demon.Health);
            Assert.AreEqual(ordinal, Game.Progression.LifetimeKills);
            Assert.IsFalse(Game.LootOnGround);
            Assert.IsFalse(Find("Rift_Warning_" + demon.Id).activeInHierarchy);
            Assert.AreEqual(duel, Find("Rift_Cinders") != null);
            if (duel) Assert.Less(Game.PlayerHealth, hp);
            else Assert.AreEqual(hp, Game.PlayerHealth);
            yield return RiftFrame(demon, duel, "02-brute");
            RiftWaitUntil(() => demon.RiftWarning);
            RiftRing(demon, 10, 2600);
            RiftFight(demon);
            Assert.AreEqual(ordinal + 1, Game.Progression.LifetimeKills);
            Assert.IsTrue(Game.LootOnGround);
            RiftPickup();

            // Approach from the south. Pull each sentry without running into the Warden's pulse.
            MoveStory(-5000, -7400);
            RiftWaitUntil(() => Game.Monsters[0].BossWindupTicks > 0);
            RiftFight(Game.Monsters[0]);
            MoveStory(3000, -7800);
            RiftWaitUntil(() => Game.Monsters[1].BossWindupTicks > 0);
            RiftFight(Game.Monsters[1]);
            RiftFight(warden);
            Assert.IsTrue(warden.IsDead && Game.CryptCleared);
            RiftPickup();
            yield return RiftTravel(2);

            Assert.IsNotNull(Find("Rift_Sundered_Altar"));
            var knight = Game.Monsters.Single(m => m.Rift == RiftFoe.DeathKnight);
            MoveStory(0, -18000);
            RiftWaitUntil(() => knight.RiftWarning);
            var shield = RiftActorView(knight).Find("Rift_DeathKnight/Rift_Guard");
            Assert.IsTrue(shield.gameObject.activeInHierarchy);
            Assert.Less(knight.RiftTargetZmm, knight.Zmm);
            RiftRing(knight, 12, 1900);
            yield return RiftFrame(knight, duel, "03-shield");
            var raised = shield.localRotation;
            RiftWaitUntil(() => knight.RecoveryTicksLeft > 0 && !knight.RiftWarning);
            Assert.Greater(Quaternion.Angle(raised, shield.localRotation), 45f);
            RiftFight(knight);
            RiftPickup();

            var mage = Game.Monsters.Single(m => m.Rift == RiftFoe.Archmage);
            MoveStory(0, -3000);
            RiftWaitUntil(() => mage.RiftCasting);
            RiftActorView(mage);
            RiftRing(mage, 12, 1800);
            var lockPoint = Find("Rift_Warning_" + mage.Id).transform.position;
            Assert.That(lockPoint.x, Is.EqualTo(Game.PlayerXmm * .001f).Within(.002f));
            Assert.That(lockPoint.z, Is.EqualTo(Game.PlayerZmm * .001f).Within(.002f));
            Game.SetMoveInput(10000, 0);
            for (int i = 0; i < 4; i++) Game.Step();
            Game.SetMoveInput(0, 0);
            RiftProject();
            Assert.Greater(Game.PlayerXmm * .001f - lockPoint.x, 1.8f);
            Assert.AreEqual(lockPoint, Find("Rift_Warning_" + mage.Id).transform.position);
            Assert.Less(Find("Rift_Countdown_" + mage.Id).GetComponent<LineRenderer>().positionCount, 64);
            yield return RiftFrame(mage, duel, "04-mage");
            RiftFight(mage);
            RiftPickup();
            yield return RiftTravel(3);

            var destroyer = Game.Monsters.Single(m => m.Rift == RiftFoe.Destroyer);
            var boss = Game.Monsters.Single(m => m.Rift == RiftFoe.Warlord);
            int ore = Game.Progression.Crafting.MaterialCount(MaterialKind.Runenerz);
            MoveStory(0, -16000);
            RiftWaitUntil(() => destroyer.RiftWarning);
            RiftActorView(destroyer);
            RiftRing(destroyer, 14, 3600);
            yield return RiftFrame(destroyer, duel, "05-destroyer");
            RiftFight(destroyer);
            // The Destroyer awards ore directly; its ordinary gear and supply rolls may both miss.
            Assert.AreEqual(ore + 1, Game.Progression.Crafting.MaterialCount(MaterialKind.Runenerz),
                "The guaranteed ore is credited once at the kill, even without a ground drop.");
            if (!duel) yield return RestartRift();
            RiftPickup();
            if (duel) yield return RestartRift();
            boss = Game.Monsters.Single(m => m.Rift == RiftFoe.Warlord);
            Assert.IsTrue(Game.Monsters.Single(m => m.Rift == RiftFoe.Destroyer).IsDead);
            Assert.AreEqual(ore + 1, Game.Progression.Crafting.MaterialCount(MaterialKind.Runenerz));
            Assert.IsTrue(Game.CryptCleared && !boss.IsDead);
            MoveStory(0, 4500);
            MoveStory(10000, 4500);
            for (int i = 0; i < 40; i++) Game.Step();
            RiftProject();
            Assert.IsFalse(Game.RiftBossAwake || boss.RiftWarning);
            Assert.IsFalse(Find("Rift_Awakened").activeInHierarchy);
            Assert.AreEqual(12f, Find("Rift_East_Arch").transform.position.x);
            Assert.AreEqual(18500, boss.Xmm);
            Assert.AreEqual(4500, boss.Zmm);
            RiftActorView(boss);
            yield return RiftFrame(boss, duel, "06-spur");

            if (duel)
            {
                MoveStory(13500, 4500);
                Assert.IsTrue(Game.RiftBossAwake);
                RiftWaitUntil(() => boss.RiftWarning);
                Assert.IsTrue(Find("Rift_Awakened").activeInHierarchy);
                RiftRing(boss, 11, 2650);
                RiftPhaseView(boss, 1);
                yield return RiftFrame(boss, true, "07-warlord");
                RiftFight(boss, 2);
                RiftWaitUntil(() => boss.RiftWarningTicks == 12 && boss.RiftRadiusMm == 4200);
                RiftRing(boss, 12, 4200);
                RiftPhaseView(boss, 2);
                yield return RiftFrame(boss, true, "08-wave");
                RiftFight(boss, 3);
                RiftWaitUntil(() => boss.RiftWarningTicks == 7 && boss.RiftWarningTotalTicks == 7);
                RiftRing(boss, 7, 2650);
                RiftPhaseView(boss, 3);
                yield return RiftFrame(boss, true, "09-combo");
                RiftFight(boss);
                Assert.IsFalse(Find("Rift_Awakened").activeInHierarchy);
                Assert.IsTrue(Game.LootOnGround, "The Warlord guarantees a boss drop.");
                yield return RestartRift();
                Assert.IsTrue(Game.LootOnGround, "The uncollected boss drop survives the restart.");
                RiftPickup();
            }
            else Assert.IsFalse(Game.RiftBossAwake || boss.IsDead);

            var kills = Game.Progression.LifetimeKills;
            RiftSave();
            yield return ReloadEntryCheckpoint();
            RiftProject();
            Assert.AreEqual(3, Game.RiftFloor);
            Assert.AreEqual(duel, Game.RiftBossAwake);
            Assert.AreEqual(duel, Game.Monsters.Single(m => m.Rift == RiftFoe.Warlord).IsDead);
            Assert.AreEqual(ore + 1, Game.Progression.Crafting.MaterialCount(MaterialKind.Runenerz));
            Assert.AreEqual(kills, Game.Progression.LifetimeKills);
            Assert.IsFalse(Game.LootOnGround || Game.TryCollectLoot());
            yield return RiftTravel(0);
            Assert.AreEqual("5", Game.CryptDepth.ToString());
            Assert.AreEqual(kills, Game.Progression.LifetimeKills);
            Assert.IsNull(Find("Rift_East_Spur"));
        }

        private IEnumerator RestartRift()
        {
            var old = Game;
            int bags = old.GroundSupplies.Count, gear = old.GroundLoot.Count;
            var kills = old.Progression.LifetimeKills;
            var health = old.Monsters.Select(m => m.Health).ToArray();
            typeof(ArenaRuntime).GetMethod("Restart", Flags).Invoke(_runtime, null);
            yield return null;
            Assert.AreNotSame(old, Game);
            Assert.AreEqual(Game.MaxPlayerHealth, Game.PlayerHealth);
            Assert.AreEqual(kills, Game.Progression.LifetimeKills);
            CollectionAssert.AreEqual(health, Game.Monsters.Select(m => m.Health).ToArray(),
                "A restart must not bring a rewarded enemy back.");
            Assert.AreEqual(bags, Game.GroundSupplies.Count);
            Assert.AreEqual(gear, Game.GroundLoot.Count);
            Assert.AreEqual(Game.SaveHealthCheckpoint(), PlayerPrefs.GetString(_keys[0]));
            Assert.IsTrue(Game.Monsters.All(m => !m.RiftWarning && m.LootGranted == m.IsDead));
            RiftProject();
        }

        private void RiftSave()
        {
            typeof(ArenaRuntime).GetMethod("SaveCharacter", Flags, null, System.Type.EmptyTypes, null).Invoke(_runtime, null);
            Assert.AreEqual(Game.SaveHealthCheckpoint(), PlayerPrefs.GetString(_keys[0]));
        }

        private IEnumerator RiftTravel(int floor)
        {
            bool fromStation = Game.InAschenzoll;
            int old = Game.RiftFloor;
            if (!fromStation)
            {
                Assert.IsTrue(Game.CryptCleared && !Game.LootOnGround);
                MoveStory(0, Game.PlayerZmm);
                MoveStory(ArenaSimulation.PassageXmm, ArenaSimulation.PassageZmm);
                Assert.IsTrue(Game.AtWorldPassage);
            }
            var source = Game;
            TravelStory();
            Assert.AreNotSame(source, Game);
            Assert.AreEqual(floor, Game.RiftFloor);
            Assert.AreEqual(Game.SaveHealthCheckpoint(), PlayerPrefs.GetString(_keys[0]),
                "A passage must preserve the arriving hero before the next tick.");
            yield return null;
            RiftProject();
            if (old > 0) Assert.IsNull(Find("Rift_Floor_" + old));
            if (floor > 0) Assert.IsTrue(Find("Rift_Floor_" + floor).activeInHierarchy);
        }

        private void RiftProject()
        {
            ulong hash = Game.ComputeWorldHash();
            DungeonProject();
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            Assert.AreEqual(hash, Game.ComputeWorldHash(), "A projection changed the accepted combat tick.");
        }

        private void RiftWaitUntil(System.Func<bool> ready)
        {
            for (int i = 0; i < 250 && !ready() && !Game.GameOver; i++) Game.Step();
            Assert.IsTrue(ready() && !Game.GameOver, $"No expected attack on floor {Game.RiftFloor} at {Game.CurrentTick}.");
            RiftProject();
        }

        private void RiftFight(MonsterState target, int phase = 0)
        {
            var game = Game;
            for (int i = 0; i < 1400 && !game.GameOver && !target.IsDead; i++)
            {
                if (phase != 0 && target.RiftPhase == phase) break;
                long dx = target.Xmm - game.PlayerXmm, dz = target.Zmm - game.PlayerZmm;
                if (target.BossWindupTicks == 3) game.StartDodge(dx * 10, dz * 10);
                if (dx * dx + dz * dz > 1950L * 1950L) game.SetMoveInput(dx * 10, dz * 10);
                else
                {
                    game.SetMoveInput(0, 0);
                    if (game.ActionKind == CombatActionKind.None && game.Stamina >= 50 &&
                        target.BossWindupTicks == 0 && !game.ActivateSkill(1).Activated)
                        game.ActivateSkill(0);
                }
                game.Step();
            }
            game.SetMoveInput(0, 0);
            Assert.IsFalse(game.GameOver, $"Hero fell at {game.CurrentTick}, target={target.Id}/{target.Rift} HP={target.Health}");
            if (phase == 0) Assert.IsTrue(target.IsDead && target.LootGranted, $"Unresolved kill {target.Id}/{target.Rift}");
            else Assert.IsTrue(!target.IsDead && target.RiftPhase == phase);
            RiftProject();
        }

        private void RiftPickup()
        {
            var game = Game;
            int drops = game.GroundLoot.Count + game.GroundSupplies.Count;
            for (int i = 0; i < drops; i++)
            {
                if (game.GroundLoot.Count > 0) MoveStory(game.GroundLoot[0].Xmm, game.GroundLoot[0].Zmm);
                else MoveStory(game.GroundSupplies[0].Xmm, game.GroundSupplies[0].Zmm);
                Assert.IsTrue(game.TryCollectLoot());
            }
            Assert.IsFalse(game.LootOnGround || game.TryCollectLoot());
        }

        private Transform RiftActorView(MonsterState enemy)
        {
            var actor = Find("Enemy_" + enemy.Id).transform;
            var model = actor.Find("Rift_" + enemy.Rift);
            Assert.IsTrue(model != null && model.gameObject.activeInHierarchy);
            Assert.That(actor.position.x, Is.EqualTo(enemy.Xmm * .001f).Within(.002f));
            Assert.That(actor.position.z, Is.EqualTo(enemy.Zmm * .001f).Within(.002f));
            Assert.IsFalse(model.GetComponentsInChildren<Collider>().Any(c => c.enabled));
            string key = "Rift" + enemy.Rift;
            bool available = PassiveArtVisuals.Has(key);
            if (System.Environment.GetEnvironmentVariable("ARE_RIFT_REQUIRE_PRIVATE") == "1")
                Assert.IsTrue(available, "Private visual required for " + key);
            if (available)
            {
                Assert.IsNull(model.Find("Fallback"));
                AssertActorArt(actor.name);
                var art = model.Find("Art_" + key);
                Assert.IsNotNull(art);
                Assert.That(Vector3.Distance(art.position, model.position), Is.LessThan(.002f));
                var rig = actor.GetComponentsInChildren<Animator>().Single();
                Assert.IsTrue(rig.isActiveAndEnabled && rig.isHuman && !rig.applyRootMotion);
                Assert.IsTrue(PassiveArtVisuals.HasPlayableClip(rig.runtimeAnimatorController));
                foreach (var state in new[] { "Attack", "Death", "Hit" })
                    Assert.IsTrue(rig.HasState(0, Animator.StringToHash(state)), key + "/" + state);
            }
            else
            {
                var puppet = model.Find("Fallback");
                Assert.IsNotNull(puppet);
                foreach (string part in new[] { "Mantle", "Mask", "Visor", "Horn" })
                {
                    var mesh = puppet.Find(part);
                    var view = mesh.GetComponent<MeshRenderer>();
                    Assert.IsTrue(view.enabled && view.gameObject.activeInHierarchy && view.sharedMaterial != null);
                    Assert.IsNotNull(mesh.GetComponent<MeshFilter>().sharedMesh);
                }
            }
            return actor;
        }

        private void RiftRing(MonsterState enemy, int ticks, long radius)
        {
            Assert.AreEqual(ticks, enemy.RiftWarningTicks);
            Assert.AreEqual(radius, enemy.RiftRadiusMm);
            var edge = Find("Rift_Warning_" + enemy.Id).GetComponent<LineRenderer>();
            Assert.IsTrue(edge.enabled && edge.gameObject.activeInHierarchy && edge.loop && !edge.useWorldSpace);
            Assert.AreEqual(64, edge.positionCount);
            Assert.That(edge.transform.position.x, Is.EqualTo(enemy.RiftTargetXmm * .001f).Within(.002f));
            Assert.That(edge.transform.position.z, Is.EqualTo(enemy.RiftTargetZmm * .001f).Within(.002f));
            for (int i = 0; i < edge.positionCount; i++)
            {
                var p = edge.GetPosition(i);
                Assert.That(new Vector2(p.x, p.z).magnitude, Is.EqualTo(radius * .001f).Within(.002f));
            }
        }

        private void RiftPhaseView(MonsterState boss, int phase)
        {
            Assert.AreEqual(phase, boss.RiftPhase);
            var model = RiftActorView(boss).Find("Rift_Warlord");
            for (int i = 1; i <= 3; i++)
                Assert.AreEqual(i == phase, model.Find("Rift_Phase_" + i).gameObject.activeInHierarchy);
            if (model.Find("Fallback") != null)
            {
                Assert.AreEqual(phase != 3, model.Find("Fallback/Pauldron").gameObject.activeSelf);
                return;
            }
            var armour = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Assert.AreEqual(phase != 3, armour.Single(s => s.name == "Armor_Forearms").enabled);
            var block = new MaterialPropertyBlock();
            armour.Single(s => s.name == "Armor_Chest").GetPropertyBlock(block);
            Assert.AreEqual(phase == 2, block.GetColor("_EmissionColor").r > 1f);
        }

        // Render twice at one fixed simulation tick. Compare the actual body against the same
        // shot without its meshes, so the floor, indicators or a crown alone cannot pass.
        private IEnumerator RiftFrame(MonsterState enemy, bool duel, string shot)
        {
            yield return null;
            var model = RiftActorView(enemy).Find("Rift_" + enemy.Rift);
            var art = model.Find("Fallback") ?? model.Find("Art_Rift" + enemy.Rift);
            var draw = art.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            Assert.IsNotEmpty(draw);
            string directory = System.Environment.GetEnvironmentVariable("ARE_ENTRY_EVIDENCE_DIR");
            bool save = !string.IsNullOrEmpty(directory);
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Assert.IsFalse(save, "A graphics device is required to capture Rift evidence.");
                yield break;
            }
            string identity = model.Find("Fallback") == null ? "private" : "fallback";
            string file = "rift-" + identity + (duel ? "-duel-" : "-reduced-") + shot + ".png";
            if (save) Directory.CreateDirectory(directory);
            string path = save ? System.IO.Path.Combine(directory, file) : null;
            ulong hash = Game.ComputeWorldHash();
            var camera = Camera.main;
            var position = camera.transform.position;
            var rotation = camera.transform.rotation;
            float fov = camera.fieldOfView;
            Texture2D frame = null, comparison = null;
            try
            {
                var focus = model.position + Vector3.up;
                var offset = new Vector3(3.8f, 4.2f, -5.6f);
                if (enemy.RiftCasting)
                {
                    focus = Vector3.Lerp(focus, Find("Rift_Warning_" + enemy.Id).transform.position, .5f);
                    offset = new Vector3(8f, 7f, -2f);
                }
                else if (enemy.Rift == RiftFoe.Warlord)
                {
                    if (!Game.RiftBossAwake) focus = new Vector3(15, 1, 4.5f);
                    offset = new Vector3(-3.1f, 5.3f, -8f);
                }
                camera.fieldOfView = 54f;
                camera.transform.position = focus + offset;
                camera.transform.LookAt(focus);
                frame = RenderArea(camera, path);
                foreach (var renderer in draw) renderer.enabled = false;
                comparison = RenderArea(camera, null);
                var a = frame.GetPixels32();
                var b = comparison.GetPixels32();
                int changed = 0;
                for (int i = 0; i < a.Length; i++)
                    if (Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b) > 24)
                        changed++;
                Assert.Greater(changed, 100, file + " has no visible actor.");
                if (save) Debug.Log($"{file} tick={Game.CurrentTick} hash={hash:X16} pixels={changed} sha256={VerifiedCaptureDigest(frame, path)}");
            }
            finally
            {
                foreach (var renderer in draw) renderer.enabled = true;
                camera.transform.SetPositionAndRotation(position, rotation);
                camera.fieldOfView = fov;
                if (frame != null) Object.Destroy(frame);
                if (comparison != null) Object.Destroy(comparison);
            }
            Assert.AreEqual(hash, Game.ComputeWorldHash());
        }
    }
}
