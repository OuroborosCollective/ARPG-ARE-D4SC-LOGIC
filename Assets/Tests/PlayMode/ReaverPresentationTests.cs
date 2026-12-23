using System.Collections;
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
        // Sample actual skinned vertices. Renderer.bounds is a culling volume shared by all poses.
        private static Bounds ReaverPose(SkinnedMeshRenderer skin, Transform art)
        {
            var mesh = new Mesh();
            try
            {
                skin.BakeMesh(mesh, false);
                var points = mesh.vertices;
                var intoArt = art.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                var b = new Bounds(intoArt.MultiplyPoint3x4(points[0]), Vector3.zero);
                foreach (var v in points) b.Encapsulate(intoArt.MultiplyPoint3x4(v));
                return b;
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [UnityTest, Timeout(360000)]
        public IEnumerator DungeonReaversFollowRoleMovementStrikeAndDeath()
        {
            var keys = new[] { "GravebornRavager", "SkullhornReaver", "DreadclawWarlord" };
            var roles = new[] { MonsterRole.Swarm, MonsterRole.Shield, MonsterRole.Elite };
            var strikes = new[] { 14, 19, 22 };
            bool sourcePresent = System.IO.Directory.Exists(System.IO.Path.Combine(Application.dataPath, "PrivateArt/Reavers"));
            if (!sourcePresent && !keys.Any(k => Resources.Load<GameObject>("ARE/Visuals/" + k) != null))
                Assert.Ignore("The three private crypt figures are absent from this checkout");

            InstallDungeonFixture();
            MoveStory(0, 18000);
            yield return StoryAction(HungerAction.OpenDungeonSeal);
            MoveStory(0, 24000);
            TravelStory();
            yield return null;
            Assert.IsTrue(Game.InDungeon);
            DungeonProject();
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i];
                int depth = i + 1;
                Assert.AreEqual(depth, Game.Progression.Dungeon.Depth);
                var original = CryptDungeonLayout.Create(Game.Progression.Dungeon.Seed, depth, CryptDungeonLayout.BurialVaultRevision);
                var current = Game.Progression.Dungeon.Current.Monsters;
                Assert.AreEqual(original.MonsterCount + 1, current.Length, "New enemies must be additional to the original roster");
                for (int slot = 0; slot < original.MonsterCount; slot++)
                {
                    var previous = original.Monster(slot);
                    var other = current[slot];
                    Assert.AreEqual(previous.Id, other.Id);
                    Assert.AreEqual(previous.Role, other.Role);
                    var oldBody = Find("Enemy_" + other.Id).transform;
                    Assert.IsFalse(keys.Any(k => oldBody.Find("Art_" + k) != null), "Original creature reskinned");
                    string oldKey = "EntryEnemy" + other.Kind;
                    if (Resources.Load<GameObject>("ARE/Visuals/" + oldKey) != null)
                        Assert.IsNotNull(oldBody.Find("Art_" + oldKey), oldKey);
                }
                var m = current[original.MonsterCount];
                Assert.AreSame(m, Game.Monsters.Single(x => x.Id == m.Id));
                Assert.AreEqual(MonsterFamily.Undead, m.Family);
                Assert.AreEqual(roles[i], m.Role);
                string before = Game.Progression.SaveString();
                var visual = Find("Enemy_" + m.Id);
                Assert.IsNotNull(visual, key);
                var art = visual.transform.Find("Art_" + key);
                Assert.IsNotNull(art, key + " must be present on the additional spawn");
                var a = ClipEnemy(visual);
                Assert.IsNotNull(a, key);
                Assert.IsFalse(a.applyRootMotion);
                Assert.IsEmpty(art.GetComponentsInChildren<Collider>(true));
                var skin = art.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
                Assert.IsTrue(skin.enabled && skin.gameObject.activeInHierarchy);
                Assert.AreEqual(30000u, skin.sharedMesh.GetIndexCount(0) / 3u);
                Assert.IsTrue(skin.bones.Length >= 24 && skin.bones.All(b => b != null));
                Assert.AreEqual("Universal Render Pipeline/Lit", skin.sharedMaterial.shader.name);
                foreach (string slot in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap" })
                    Assert.IsNotNull(skin.sharedMaterial.GetTexture(slot), key + " " + slot);
                var clips = a.runtimeAnimatorController.animationClips.Distinct().ToArray();
                CollectionAssert.AreEquivalent(new[] { "Idle", "Move", "Attack", "Hit", "Death" }, clips.Select(c => c.name));
                foreach (var clip in clips) Assert.AreEqual(clip.name == "Idle" || clip.name == "Move", clip.isLooping);
                // Arrange Core presentation signals, then step the real controller even if outside the camera.
                a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                a.Update(.02f);
                var leg = skin.bones.First(b => b.name == "Thigh.L");
                var arm = skin.bones.First(b => b.name == (i == 1 ? "Arm.L" : "Arm.R"));
                Quaternion restLeg = leg.localRotation, restArm = arm.localRotation;
                var idle = ReaverPose(skin, art);
                Assert.That(idle.size.y, Is.InRange(1.60f, 2.55f), key);
                Assert.Less(Mathf.Abs(idle.min.y), .065f, key + " idle floor");
                m.PreviousXmm = m.Xmm - 100;
                DungeonProject();
                for (int f = 0; f < 19; f++) a.Update(.02f);
                Assert.IsTrue(EnemyShows(a, "Move"), key);
                Assert.Greater(Quaternion.Angle(restLeg, leg.localRotation), 3f, key + " stride");
                m.PreviousXmm = m.Xmm;
                int ticks = CombatV2Rules.EnemyWindupTicks(m.Role, m.Kind);
                m.BossWindupTicks = ticks;
                DungeonProject();
                for (int f = 0; f < ticks * 5; f++) a.Update(.02f);
                var swing = a.GetCurrentAnimatorStateInfo(0);
                Assert.IsTrue(swing.IsName("Attack"), key);
                float strike = swing.normalizedTime * clips.Single(c => c.name == "Attack").length;
                Assert.AreEqual(strikes[i] / 30f, strike, .08f, key + " windup");
                Assert.Greater(Quaternion.Angle(restArm, arm.localRotation), 25f, key + " arm");
                m.BossWindupTicks = 0;
                m.Health--;
                DungeonProject();
                for (int f = 0; f < 7; f++) a.Update(.02f);
                Assert.IsTrue(EnemyShows(a, "Hit"), key);
                m.Health = 0;
                DungeonProject();
                for (int f = 0; f < 95; f++) a.Update(.02f);
                Assert.IsTrue(a.GetBool("Dead") && EnemyShows(a, "Death"), key);
                var fallen = ReaverPose(skin, art);
                Debug.Log($"CRYPT_REAVER {key} bones={skin.bones.Length} height={idle.size.y:F3} hit={strike:F3} ticks={ticks} fallen={fallen.size.y:F3} ground={fallen.min.y:F3}");
                Assert.Less(fallen.size.y, idle.size.y * .60f, key);
                Assert.Less(Mathf.Abs(fallen.min.y), .09f, key + " death floor");

                // Discard the arranged animation inputs before playing through the floor.
                Assert.IsTrue(CharacterProgression.TryLoad(before, out var restored));
                typeof(ArenaRuntime).GetMethod("InstallNewRun", Flags).Invoke(_runtime, new object[] {
                    new ArenaSimulation(123, restored, 1, LootCatalog.Version1), "Restore unmodified floor" });
                yield return null;
                DungeonProject();
                var reloaded = Game.Monsters.Single(e => e.Id == m.Id);
                Assert.IsFalse(reloaded.IsDead);
                Assert.IsNotNull(Find("Enemy_" + reloaded.Id).transform.Find("Art_" + key));
                if (depth == 3) break;

                var map = Game.Progression.Dungeon.Current.Layout;
                for (int room = 1; room < map.RoomCount; room++)
                {
                    map.Room(room, out var x, out var z);
                    DungeonWalk(x, z);
                }
                foreach (var enemy in Game.Monsters.ToArray()) if (!enemy.IsDead) DungeonWalk(enemy.Xmm, enemy.Zmm);
                Assert.IsTrue(reloaded.IsDead && reloaded.LootGranted, key + " defeated in play");
                while (Game.GroundLoot.Count > 0) { var item = Game.GroundLoot[0]; DungeonWalk(item.Xmm, item.Zmm); Game.TryCollectLoot(); }
                while (Game.GroundSupplies.Count > 0) { var bag = Game.GroundSupplies[0]; DungeonWalk(bag.Xmm, bag.Zmm); Game.TryCollectLoot(); }
                if (depth == 2)
                {
                    DungeonWalk(0, 15000);
                    yield return StoryAction(HungerAction.InspectCryptTrace);
                    yield return StoryAction(HungerAction.OpenInnerDoor);
                }
                DungeonWalk(0, 24000);
                TravelStory();
                yield return null;
                DungeonProject();
            }
        }
    }
}
