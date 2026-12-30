#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System.Collections;
using System.Collections.Generic;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        // Raycast with the gameplay camera's trace settings, then independently
        // intersect the active render triangles. A bounds-only floor cannot pass.
        [UnityTest, Timeout(120000), Category("PrivateArt")]
        public IEnumerator Issue878StreetFootingMatchesVisibleStoneAndShoulder()
        {
            VillageOnly();
            yield return null;
            var camera = Read<Camera>("_camera");
            var scenery = Read<List<Transform>>("_chapterScenery");
            var failures = new List<string>();
            Physics.SyncTransforms();

            void Sample(float x, float z, string part)
            {
                float top = float.NegativeInfinity;
                foreach (Transform piece in scenery)
                {
                    if (piece == null || piece.name != part || !piece.gameObject.activeInHierarchy) continue;
                    foreach (var face in piece.GetComponentsInChildren<MeshRenderer>())
                    {
                        if (!face.enabled || face.forceRenderingOff || face.sharedMaterial == null ||
                            face.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly ||
                            (camera.cullingMask & (1 << face.gameObject.layer)) == 0) continue;
                        var bounds = face.bounds;
                        if (x < bounds.min.x || x > bounds.max.x || z < bounds.min.z || z > bounds.max.z) continue;
                        EntryJourneyRuntimeTests.VisitGateTriangles878(face, (a, b, c) =>
                        {
                            var ab = b - a;
                            var ac = c - a;
                            float det = ab.x * ac.z - ab.z * ac.x;
                            if (Mathf.Abs(det) < 1e-9f) return;
                            float u = ((x - a.x) * ac.z - (z - a.z) * ac.x) / det;
                            float v = (ab.x * (z - a.z) - ab.z * (x - a.x)) / det;
                            if (u >= 0f && v >= 0f && u + v <= 1f)
                                top = Mathf.Max(top, a.y + u * ab.y + v * ac.y);
                        });
                    }
                }
                var foot = new Vector3(x, OpenWorldPilotProjection.RoadGroundMm * .001f, z);
                bool found = Physics.Raycast(foot + Vector3.up * 1.55f, Vector3.down,
                    out var hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                string result = $"{part} ({x:F3},{z:F3}) mesh={top:F5} hit=" +
                    (found ? $"{hit.point.y:F5} {hit.collider.name}" : "none");
                TestContext.WriteLine(result);
                if (!found || !(hit.normal.y > 0f) || !(Mathf.Abs(hit.point.y - top) <= .002f) ||
                    !(Mathf.Abs(hit.point.y - foot.y) <= .075f)) failures.Add(result);
            }

            Sample(-.010f, 27.174f, "AshRoad_Paving");
            Sample(-.008f, 29.652f, "AshRoad_Paving");
            Sample(-.008f, 33.372f, "AshRoad_Paving");
            Sample(-.008f, 37.092f, "AshRoad_Paving");
            Sample(-.020f, 60.474f, "AshRoad_Paving");
            Sample(1.45f, 63.2f, "AshRoad_Paving");
            Sample(4.025f, 48.125f, "AshRoad_Ground");
            Sample(-3.932f, 53.257f, "AshRoad_Ground");
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [UnityTest, Timeout(720000), Category("PlayerRun")]
        public IEnumerator Issue878MillAndReturnRoadKeepTheLastStepBeforeRegionalTravel()
        {
            VillageOnly();
            Assert.AreEqual(100, ArenaSimulation.TickMs);
            Assert.AreEqual(.1f, Time.captureDeltaTime, .0001f);
            Assert.IsTrue(Game.CombatV2 && !Game.ArrivalScenePending && !Game.HungerForwardOpen);
            var prior = PlayerDevice.Scripted;
            var player = new JourneyPlayer(() => runtime, 1100);
            var failures = new List<string>();

            Vector2Int Ilyan()
            {
                var npc = Game.Npcs.Find(n => n.Id == 0);
                Assert.IsNotNull(npc, player.Describe());
                return new Vector2Int((int)npc.Xmm, (int)npc.Zmm);
            }

            IEnumerator PauseAfterStep(string place, int act)
            {
                Assert.AreEqual(act, Game.Progression.EntryAct);
                Assert.IsNotNull(Game.RegionalMap, "Real map catalog required even on the inner road");
                Assert.IsTrue(Game.Progression.Road.Started);
                Assert.AreEqual(2, Game.Progression.HungerStage);
                player.Phone.LiftAll();
                yield return player.Frame();
                PlayerDevice.Scripted = phone;
                long start = Game.PlayerXmm;
                yield return StickUntil(Vector2.right, () => Game.PlayerXmm >= start + 1500, place, 20);
                Assert.IsTrue(Read<ArenaHudTouchCapture>("_movementTouch").IsCaptured);
                phone.LiftAll();
                for (int i = 0; i < 3; i++) { phone.Commit(); yield return null; }
                Assert.IsFalse(Read<ArenaHudTouchCapture>("_movementTouch").IsCaptured || Game.AtAnyPassage);
                Assert.IsFalse(Game.GameOver || Busy || runtime.SceneOpen);
                long x = Game.PlayerXmm, z = Game.PlayerZmm, fx = Game.FacingXbp, fz = Game.FacingZbp;
                int hp = Game.PlayerHealth;
                ulong tick = Game.CurrentTick;
                Assert.AreEqual(x, Game.PrevPlayerXmm);
                Assert.AreEqual(z, Game.PrevPlayerZmm);
                Assert.Greater(fx, System.Math.Abs(fz), "Real east-facing step required");
                runtime.SendMessage("OnApplicationPause", true);
                Assert.IsFalse(Read<bool>("_storageFault"));
                Assert.AreEqual(Slot, Key, "Leave the regional slot untouched");
                string primary = PlayerPrefs.GetString(Key);
                StringAssert.StartsWith("AC22|", primary);
                Assert.IsTrue(CharacterProgression.TryLoad(primary, Read<JourneyMapCatalog>("_journeyMaps"), out var saved));
                Assert.AreEqual(act, saved.EntryAct);
                Assert.AreEqual(Game.Progression.StableHash, saved.StableHash);

                yield return Reopen();
                Assert.AreEqual(act, Game.Progression.EntryAct);
                Assert.AreEqual(2, Game.Progression.HungerStage);
                Assert.IsTrue(Game.Progression.Road.Started);
                Assert.IsFalse(Game.GameOver || Busy || Read<bool>("_storageFault"));
                string result = $"{place} pause ({x},{z}) tick {tick} heading ({fx},{fz}) HP {hp}, " +
                    $"reopened ({Game.PlayerXmm},{Game.PlayerZmm}) tick {Game.CurrentTick} " +
                    $"heading ({Game.FacingXbp},{Game.FacingZbp}) HP {Game.PlayerHealth}";
                TestContext.WriteLine(result);
                if (Game.PlayerXmm != x || Game.PlayerZmm != z || Game.CurrentTick < tick ||
                    Game.FacingXbp != fx || Game.FacingZbp != fz || Game.PlayerHealth != hp)
                    failures.Add(result);
                PlayerDevice.Scripted = player.Phone;
            }

            try
            {
                PlayerDevice.Scripted = player.Phone;
                yield return player.Story(HungerAction.HearIlyan, Ilyan, 1800, () => Game.Progression.HungerStage >= 1);
                Assert.IsTrue(Game.HungerForwardOpen);
                yield return player.Travel("Village to road", ArenaSimulation.PassageZmm, 3);
                Assert.IsFalse(Game.HungerForwardOpen);
                var clue = new Vector2Int((int)ArenaSimulation.AshRoadBandageXmm, (int)ArenaSimulation.AshRoadBandageZmm);
                yield return player.Story(HungerAction.InspectTrail, () => clue, 1500, () => Game.Progression.HungerStage >= 2);
                Assert.IsTrue(Game.HungerForwardOpen);
                yield return player.Travel("Road to mill", ArenaSimulation.PassageZmm, 4);
                yield return PauseAfterStep("Mill", 4);
                yield return player.Travel("Return to the road", ArenaSimulation.ReturnPassageZmm, 3);
                yield return PauseAfterStep("Return road", 3);
                Assert.AreEqual(0, player.Deaths);
                Assert.IsEmpty(failures, string.Join("\n", failures));
            }
            finally
            {
                player.Phone.LiftAll();
                PlayerDevice.Scripted = prior;
            }
        }

        [UnityTest, Timeout(1200000), Category("PlayerRun")]
        public IEnumerator Issue878MillRoadSharesOneStoneGridAndKeepsThePlayersLane()
        {
            VillageOnly();
            Assert.AreEqual(100, ArenaSimulation.TickMs);
            Assert.AreEqual(.1f, Time.captureDeltaTime, .0001f);
            Assert.IsTrue(Game.CombatV2 && !Game.ArrivalScenePending && !Game.HungerForwardOpen);
            var prior = PlayerDevice.Scripted;
            var player = new JourneyPlayer(() => runtime, 1100);
            var failures = new List<string>();

            Vector2Int Ilyan()
            {
                var npc = Game.Npcs.Find(n => n.Id == 0);
                Assert.IsNotNull(npc, player.Describe());
                return new Vector2Int((int)npc.Xmm, (int)npc.Zmm);
            }

            var witness = runtime.gameObject.AddComponent<ChapelCameraWitness878>();
            var camera = Read<Camera>("_camera");
            var target = RenderTexture.GetTemporary(320, 200, 24);
            var priorTarget = camera.targetTexture;
            const long spacing = OpenWorldPilotProjection.StreetSpacingMm;
            // Both active districts lay the same four-metre grid. Pick the last
            // complete road stone before the north trigger, also present on return.
            const long stoneZ = spacing + 20000;
            // This exact slab is shared by all three views. Mesh and pose
            // alone cannot distinguish a continuous road from a new copy.
            Transform sharedStone = null;
            MeshRenderer sharedFace = null;
            Mesh sharedMesh = null;
            Vector3 initialPosition = default;
            void CheckSharedStone(string phase)
            {
                int count = 0;
                Transform candidate = null;
                MeshRenderer face = null;
                foreach (var piece in Read<List<Transform>>("_chapterScenery"))
                {
                    if (piece == null || piece.name != "AshRoad_Paving" ||
                        Mathf.Abs(piece.position.z - stoneZ * .001f) > .002f) continue;
                    count++;
                    candidate = piece;
                    foreach (var r in piece.GetComponentsInChildren<MeshRenderer>())
                        if (r.enabled && !r.forceRenderingOff && r.sharedMaterial != null &&
                            (camera.cullingMask & (1 << r.gameObject.layer)) != 0 &&
                            r.TryGetComponent(out MeshFilter f) && f.sharedMesh != null)
                        { face = r; break; }
                }
                Assert.AreEqual(1, count, phase + " shared paving count");
                Assert.IsNotNull(face, phase + " missing shared paving renderer");
                if (ReferenceEquals(sharedStone, null))
                {
                    sharedStone = candidate;
                    sharedFace = face;
                    sharedMesh = face.GetComponent<MeshFilter>().sharedMesh;
                    initialPosition = candidate.position;
                }
                bool same = sharedStone != null && sharedFace != null && sharedMesh != null &&
                    sharedStone == candidate && sharedFace == face && sharedMesh == face.GetComponent<MeshFilter>().sharedMesh;
                TestContext.WriteLine(phase + " shared slab=" + same + " at " + candidate.position.ToString("F4"));
                if (!same || Vector3.Distance(candidate.position, initialPosition) > .002f)
                    failures.Add(phase + " replaced or moved the shared road slab");
            }

            IEnumerator Cross(string step, int direction, int lane, int expected)
            {
                var source = Game;
                int before = 0, after = 0;
                long prevX = 0, prevZ = 0, worst = 0;
                float stoneDrift = 0;
                int missingStoneFrames = 0;
                Transform stone = null;
                ArenaSimulation owner = null;
                witness.Observe = () =>
                {
                    var game = Game;
                    int act = game.Progression.EntryAct;
                    long origin = (act - 2) * spacing;
                    Assert.IsTrue(act == 3 || act == 4);
                    Assert.IsFalse(game.GameOver || Busy || Read<bool>("_storageFault") || runtime.SceneOpen);
                    var p = OpenWorldPilotProjection.Capture(game);
                    Assert.IsTrue(p.HasWorldPose && camera.isActiveAndEnabled && camera.cullingMask != 0);
                    var frame = Read<Transform>("_exteriorOrigin");
                    if (owner != game)
                    {
                        owner = game;
                        stone = null;
                        foreach (var t in Read<List<Transform>>("_chapterScenery"))
                        {
                            if (t == null || t.name != "AshRoad_Paving") continue;
                            var native = frame.InverseTransformPoint(t.position);
                            if (Mathf.Abs(native.z - (stoneZ - origin) * .001f) > .002f) continue;
                            foreach (var r in t.GetComponentsInChildren<MeshRenderer>())
                                if (r.enabled && !r.forceRenderingOff && r.sharedMaterial != null &&
                                    (camera.cullingMask & (1 << r.gameObject.layer)) != 0 &&
                                    r.TryGetComponent(out MeshFilter f) && f.sharedMesh != null) stone = t;
                        }
                        Assert.IsNotNull(stone, step + " lost road paving in act " + act);
                        CheckSharedStone(step + " act " + act);
                    }
                    if (stone != sharedStone || sharedFace == null || !sharedFace.enabled || sharedFace.forceRenderingOff ||
                        !sharedFace.gameObject.activeInHierarchy || sharedFace.gameObject.scene != village ||
                        sharedFace.GetComponent<MeshFilter>().sharedMesh != sharedMesh)
                        missingStoneFrames++;
                    float drift = new Vector2(stone.position.x, stone.position.z - stoneZ * .001f).magnitude;
                    stoneDrift = Mathf.Max(stoneDrift, drift);
                    long x = game.PlayerXmm, z = game.PlayerZmm + origin;
                    long dx = p.WorldXmm - x, dz = p.WorldZmm - z;
                    worst = System.Math.Max(worst, dx * dx + dz * dz);
                    if (game == source)
                    {
                        before++;
                        prevX = x;
                        prevZ = z;
                    }
                    else if (after++ == 0)
                    {
                        long mx = x - prevX, mz = z - prevZ;
                        TestContext.WriteLine($"{step} lane={lane} last={prevX},{prevZ} first={x},{z} stride={mx},{mz} mm");
                        Assert.That(prevX * direction, Is.InRange(900L, 1800L), "exercise an off-centre walk");
                        long speed = ArenaSimulation.PlayerSpeedMmPerTick * game.Progression.MoveSpeedBp / 10000L;
                        if (mx * mx + mz * mz > (speed + 2) * (speed + 2) || mz * direction < 0)
                            failures.Add($"{step} forced displacement {mx},{mz} mm in one frame");
                        if (game.PrevPlayerXmm != prevX || game.PrevPlayerZmm + origin != prevZ)
                            failures.Add(step + " lost the prior sample for interpolation");
                    }
                };
                yield return player.WalkTo(step, () => new Vector2Int(lane, direction * 20000), 410);
                yield return player.Travel(step, lane, direction * ArenaSimulation.PassageZmm, expected);
                for (int i = 0; i < 5; i++) yield return player.Frame();
                witness.Observe = null;
                if (witness.Failure != null) throw witness.Failure;
                Assert.Greater(before, 0);
                Assert.GreaterOrEqual(after, 4);
                CheckSharedStone(step + " settled");
                TestContext.WriteLine($"{step} before={before} after={after} maxStoneDrift={stoneDrift:F4} m maxWarpSquared={worst}");
                if (worst != 0 || stoneDrift > .002f) failures.Add(step + " changed the fixed road frame under the player");
                if (missingStoneFrames > 0) failures.Add(step + " original road paving missing for " + missingStoneFrames + " frames");
            }

            try
            {
                camera.targetTexture = target;
                PlayerDevice.Scripted = player.Phone;
                yield return player.Story(HungerAction.HearIlyan, Ilyan, 1800, () => Game.Progression.HungerStage >= 1);
                Assert.IsTrue(Game.HungerForwardOpen);
                CheckSharedStone("village approach");
                yield return player.Travel("Village to road", ArenaSimulation.PassageZmm, 3);
                CheckSharedStone("village to road");
                Assert.IsFalse(Game.HungerForwardOpen);
                var clue = new Vector2Int((int)ArenaSimulation.AshRoadBandageXmm, (int)ArenaSimulation.AshRoadBandageZmm);
                yield return player.Story(HungerAction.InspectTrail, () => clue, 1500, () => Game.Progression.HungerStage >= 2);
                Assert.IsTrue(Game.HungerForwardOpen);
                yield return Cross("road to mill", 1, 1450, 4);
                yield return Cross("mill to road", -1, -1450, 3);
                Assert.AreEqual(0, player.Deaths);
                Assert.AreEqual(2, Game.Progression.HungerStage);
                Assert.IsEmpty(failures, string.Join("\n", failures));
            }
            finally
            {
                witness.Observe = null;
                Object.Destroy(witness);
                if (camera != null) camera.targetTexture = priorTarget;
                RenderTexture.ReleaseTemporary(target);
                player.Phone.LiftAll();
                PlayerDevice.Scripted = prior;
            }
        }
    }
}
#endif
