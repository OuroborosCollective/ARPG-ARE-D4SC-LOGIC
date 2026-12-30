#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {

        // Revisit all sixteen obstructed positions of the original private walk
        // (85dfa68e), in fixed court coordinates, even when an NPC changes the
        // detour. The full live walk still checks every kind of obstruction.
        internal static void CheckCourtVerges331(Transform liveCourt, IEnumerable<MeshRenderer> faces, string stage, List<string> failures)
        {
            var frame = Matrix4x4.TRS(new Vector3(OpenWorldPilotProjection.CourtOriginXmm,
                OpenWorldPilotProjection.CourtOffsetYmm, OpenWorldPilotProjection.CourtOriginZmm) * .001f,
                Quaternion.Euler(0, 90, 0), Vector3.one);
            var points = new (long x, long z)[]
            {
                (-2618, 10114), (-2623, 11954), (-2624, 18114), (-2624, 19974),
                (-2624, 21834), (-2624, 24314), (-2624, 28034), (-2624, 29894),
                (-2624, 31754), (-1184, 50660), (-1131, 52517), (-1127, 54377),
                (-1127, 56237), (-1778, 57960), (-2480, 58880), (-4325, 59084),
                (CourtLayout.ExitXmm, CourtLayout.ExitZmm), (-1850, 58100), (-1850, 57290), (-590, 57290),
                (OpenWorldPilotProjection.CourtReturnXmm, OpenWorldPilotProjection.CourtReturnZmm),
                (CourtLore.BellCourtRestXmm, CourtLore.BellCourtRestZmm)
            };
            var bands = points.Select(p => new CourtPathBand331(frame, frame.MultiplyPoint3x4(
                new Vector3(p.x, CourtLayout.HeightMm(p.x, p.z), p.z) * .001f))).ToArray();
            foreach (var p in points)
            {
                var local = new Vector3(p.x, CourtLayout.HeightMm(p.x, p.z), p.z) * .001f;
                Assert.LessOrEqual(Vector3.Distance(frame.MultiplyPoint3x4(local), liveCourt.TransformPoint(local)),
                    .002f, $"{stage}: corridor band ({p.x},{p.z}) differs from the live court by more than 2 mm");
            }
            int checkedMeshes = 0;
            foreach (var face in faces)
            {
                var nearby = bands.Where(b => b.WorldBounds.Intersects(face.bounds)).ToArray();
                if (nearby.Length == 0) continue;
                int count = 0;
                bool hit = false;
                ReadRenderedFaces(face, (a, b, c) =>
                {
                    count++;
                    if (hit) return;
                    foreach (var band in nearby)
                        if (band.Intersects(a, b, c)) { hit = true; break; }
                });
                Assert.Positive(count, face.name);
                checkedMeshes++;
                if (hit) failures.Add($"{stage} {face.name} at {face.bounds.center:F3}");
            }
            TestContext.WriteLine($"VERGE331 {stage} sites={points.Length} narrow={checkedMeshes} failures={failures.Count}");
        }

        // #331. Keep the existing four-metre corridor gate. Separately test
        // contact under the moving player's origin, including unloaded gaps,
        // descent and return. A stair behind the player is not the floor here.
        [UnityTest, Timeout(600000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue331WalkOverTheImportedStepsAndBackKeepsTheHeroGrounded()
        {
            var device = PlayerDevice.Scripted;
            var screen = ArenaRuntime.HudScreenOverride;
            ChapelCameraWitness878 witness = null;
            var player = new JourneyPlayer(() => _runtime, 180);
            try
            {
                var profile = CharacterProgression.CreateEntryProfile();
                profile.Social.EnableForge();
                Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("EnterCourt", Flags).Invoke(profile, null));
                string checkpoint = profile.SaveString();
                Assert.IsTrue(CharacterProgression.TryLoad(checkpoint, NativeJourneyMaps, out var saved) && saved.InCourt);
                foreach (var root in _scene.GetRootGameObjects()) Object.Destroy(root);
                yield return null;
                PlayerPrefs.SetString(_keys[0], checkpoint);
                PlayerPrefs.Save();
                PlayerDevice.Scripted = player.Phone;
                ArenaRuntime.HudScreenOverride = new Vector2(1280, 800);
                UseFrameClock(PlayerRunFrame);
                _runtime = new GameObject("CourtSteps331").AddComponent<ArenaRuntime>();
                yield return player.Frame();
                Assert.IsTrue(Game.InCourt && Game.Progression.EntryAct == 1);
                Assert.AreEqual(CourtLayout.SpawnXmm, Game.PlayerXmm);
                Assert.AreEqual(CourtLayout.SpawnZmm, Game.PlayerZmm);
                Assert.AreEqual(100, ArenaSimulation.TickMs);
                var art = Find("Art_EntryCourtWorld").transform;
                var hero = (Transform)WorldRuntimeField("_hero");
                var kinds = new[] { "Boden", "Treppenabstieg", "Prozessionsweg" };
                var names = new[] { "Hofboden_", "Flachstufe", "Gehwegplatte_" };
                var layers = new List<(MeshRenderer renderer, int group)>();
                for (int i = 0; i < kinds.Length; i++)
                {
                    var group = art.Find(kinds[i]);
                    Assert.IsNotNull(group, kinds[i]);
                    foreach (var r in group.GetComponentsInChildren<MeshRenderer>())
                        if (r.name.StartsWith(names[i], StringComparison.Ordinal)) layers.Add((r, i));
                    Assert.IsTrue(layers.Any(item => item.group == i), "Missing surface " + kinds[i]);
                }
                var failures = new List<string>();
                int leg = 0, gaps = 0, samples = 0, rough = 0;
                var stair = new int[2];
                var before = new int[2];
                var after = new int[2];
                float above = 0f, below = 0f;
                ulong last = ulong.MaxValue;
                witness = _runtime.gameObject.AddComponent<ChapelCameraWitness878>();
                witness.Observe = () =>
                {
                    if (Game.CurrentTick == last) return;
                    last = Game.CurrentTick;
                    Assert.IsTrue(Game.InCourt && !Game.GameOver);
                    var foot = hero.position - Vector3.up * 1.05f;
                    float top = float.NegativeInfinity;
                    string hit = null;
                    int group = -1;
                    foreach (var entry in layers)
                    {
                        var r = entry.renderer;
                        if (!r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue;
                        var box = r.bounds;
                        if (foot.x < box.min.x || foot.x > box.max.x || foot.z < box.min.z || foot.z > box.max.z) continue;
                        ReadRenderedFaces(r, (a, b, c) =>
                        {
                            if (!new HouseFloorFace(a, b, c).TryHeight(foot, out var y) || y <= top) return;
                            top = y;
                            hit = r.name;
                            group = entry.group;
                        });
                    }
                    samples++;
                    if (hit == null)
                    {
                        gaps++;
                        failures.Add($"leg={leg} tick={last} no ground under {foot.ToString("F3")}");
                        return;
                    }
                    float delta = top - foot.y;
                    if (group == 1) stair[leg]++;
                    if (Game.PlayerZmm <= -34500) before[leg]++;
                    if (Game.PlayerZmm >= -28000) after[leg]++;
                    if (Mathf.Abs(delta) > .05f) rough++;
                    above = Mathf.Max(above, delta);
                    below = Mathf.Max(below, -delta);
                    string report = $"leg={leg} tick={last} local={Game.PlayerXmm},{Game.PlayerZmm} " +
                        $"foot={foot.ToString("F3")} layer={hit} surface={top:F3} deviation_mm={delta * 1000f:F1}";
                    TestContext.WriteLine(report);
                    if (Mathf.Abs(delta) >= .2f) failures.Add(report);
                };
                yield return player.Frame();
                yield return player.WalkTo("stair base", () => new Vector2Int(0, -26700), 400);
                yield return player.Frame();
                leg = 1;
                yield return player.WalkTo("stair landing", () => new Vector2Int((int)CourtLayout.SpawnXmm, (int)CourtLayout.SpawnZmm), 400);
                yield return player.Frame();
                if (witness.Failure != null) throw witness.Failure;
                TestContext.WriteLine($"court contact count={samples} holes={gaps} rough={rough} " +
                    $"max_above_mm={above * 1000f:F1} max_below_mm={below * 1000f:F1} stairs={stair[0]}/{stair[1]}");
                Assert.IsTrue(stair.All(i => i > 0) && before.All(i => i > 0) && after.All(i => i > 0),
                    "Both legs must cross the actual stair model");
                Assert.Zero(rough, "The seated court meshes must keep the moving feet within 50 mm in both directions");
                Assert.Zero(player.Deaths);
                Assert.Zero(player.Phone.TapCount);
                Assert.IsEmpty(failures, string.Join("\n", failures));
            }
            finally
            {
                if (witness != null) { witness.Observe = null; Object.Destroy(witness); }
                player.Phone.LiftAll();
                PlayerDevice.Scripted = device;
                ArenaRuntime.HudScreenOverride = screen;
            }
        }
    }
}
#endif
