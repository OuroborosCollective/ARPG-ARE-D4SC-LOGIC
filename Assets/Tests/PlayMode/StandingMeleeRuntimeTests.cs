using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest]
        public IEnumerator ExplicitQueuedSkillDoesNotResumeAfterFocusPauseOrMenu()
        {
            _runtime.enabled = false;
            var queue = (Queue<PendingSkillIntent>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
            var enqueue = typeof(ArenaRuntime).GetMethod("QueueSkillInput", Flags);
            var focus = typeof(ArenaRuntime).GetMethod("OnApplicationFocus", Flags);
            var pause = typeof(ArenaRuntime).GetMethod("OnApplicationPause", Flags);
            Assert.IsTrue(Game.CombatV2);
            var target = Game.Monsters[0];
            target.Xmm = target.PreviousXmm = Game.PlayerXmm + 700;
            target.Zmm = target.PreviousZmm = Game.PlayerZmm;
            foreach (var m in Game.Monsters) m.AttackCooldownTicks = 99999;
            ulong sequence = Game.ActionSequence;
            int hp = target.Health;
            focus.Invoke(_runtime, new object[] { true });
            pause.Invoke(_runtime, new object[] { false });
            for (int boundary = 0; boundary < 3; boundary++)
            {
                Assert.IsTrue((bool)enqueue.Invoke(_runtime, new object[] { 0, (int?)target.Id }));
                Assert.AreEqual(1, queue.Count);
                Assert.IsTrue(queue.Peek().IsExplicit);
                if (boundary == 0) focus.Invoke(_runtime, new object[] { false });
                else if (boundary == 1) pause.Invoke(_runtime, new object[] { true });
                else _runtime.OpenMenu(0);
                Assert.AreEqual(0, queue.Count, "The actual boundary discards the queued target");
                Assert.IsFalse((bool)enqueue.Invoke(_runtime, new object[] { 0, (int?)target.Id }));
                if (boundary == 0) focus.Invoke(_runtime, new object[] { true });
                else if (boundary == 1) pause.Invoke(_runtime, new object[] { false });
                else _runtime.CloseMenu();
                TickOnce();
                Assert.AreEqual(sequence, Game.ActionSequence);
                Assert.AreEqual(hp, target.Health);
            }
            // Positive control: the same actual admission and tick drain can still accept an explicit action.
            target.Xmm = target.PreviousXmm = Game.PlayerXmm + 700;
            target.Zmm = target.PreviousZmm = Game.PlayerZmm;
            Assert.IsTrue((bool)enqueue.Invoke(_runtime, new object[] { 0, (int?)target.Id }));
            TickOnce();
            Assert.AreEqual(sequence + 1, Game.ActionSequence);
            Assert.AreEqual(target.Id, Game.CommittedTargetId);
            Assert.AreEqual(0, queue.Count);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ScriptedPhoneSelectsVisibleEnemyAndAttacksTheCapturedActor()
        {
            _runtime.enabled = false;
            var game = Game;
            typeof(ArenaRuntime).GetMethod("OnApplicationFocus", Flags).Invoke(_runtime, new object[] { true });
            typeof(ArenaRuntime).GetMethod("OnApplicationPause", Flags).Invoke(_runtime, new object[] { false });
            Assert.IsTrue(game.CombatV2);
            Assert.GreaterOrEqual(game.Monsters.Count, 2, "The public entry fixture must contain two real monsters");
            var a = game.Monsters[0]; var b = game.Monsters[1];
            foreach (var m in game.Monsters)
            { m.Xmm = m.PreviousXmm = 25000; m.Zmm = m.PreviousZmm = 25000; m.AttackCooldownTicks = 99999; }
            b.Health = b.MaxHealth = 100000;
            var camera = Camera.main;
            var rig = camera.GetComponent<ArenaCameraRig>();
            rig.SnapToTarget();
            // Real game camera and actor projections; choose deterministic fixture poses by independent
            // renderer-ray witnesses, not by accepting whichever actor the picker happens to return.
            float yaw = rig.ViewYaw * Mathf.Deg2Rad;
            long OffsetX(float forward, float right) => (long)Mathf.Round(Mathf.Sin(yaw) * forward + Mathf.Cos(yaw) * right);
            long OffsetZ(float forward, float right) => (long)Mathf.Round(Mathf.Cos(yaw) * forward - Mathf.Sin(yaw) * right);
            long bx = OffsetX(1700f, 0), bz = OffsetZ(1700f, 0), ax = 0, az = 0;
            void Project()
            {
                typeof(ArenaRuntime).GetMethod("UpdatePresentation", Flags).Invoke(_runtime, new object[] { 1f });
            }
            void Place()
            {
                a.Xmm = a.PreviousXmm = game.PlayerXmm + ax; a.Zmm = a.PreviousZmm = game.PlayerZmm + az;
                b.Xmm = b.PreviousXmm = game.PlayerXmm + bx; b.Zmm = b.PreviousZmm = game.PlayerZmm + bz;
                Project();
            }
            var layout = (ArenaHudLayout)typeof(ArenaRuntime).GetMethod("CurrentHudLayout", Flags).Invoke(_runtime, null);
            var reticle = typeof(ArenaRuntime).GetMethod("TryCombatReticle", Flags);
            var pick = typeof(ArenaRuntime).GetMethod("TryPickCombatTarget", Flags);
            var selection = typeof(ArenaRuntime).GetField("_combatSelection", Flags).GetValue(_runtime);
            var current = selection.GetType().GetProperty("Current", Flags);
            var poll = typeof(ArenaRuntime).GetMethod("PollInputs", Flags);
            var oldDevice = PlayerDevice.Scripted;
            var phone = new ScriptedPhone();
            bool Marker(out Rect r)
            {
                object[] args = { layout, default(Rect) };
                bool shown = (bool)reticle.Invoke(_runtime, args); r = (Rect)args[1]; return shown;
            }
            int? SelectedId() => current.GetValue(selection) is CombatInputTarget token ? token.TargetId : (int?)null;
            bool Pick(Vector2 guiPoint, out int id)
            {
                object[] args = { layout, layout.ToScreenTouch(guiPoint), default(CombatInputTarget) };
                bool found = (bool)pick.Invoke(_runtime, args); id = ((CombatInputTarget)args[2]).TargetId; return found;
            }
            Renderer[] Renderers(MonsterState actor) => Find("Enemy_" + actor.Id).GetComponentsInChildren<Renderer>();
            bool Visible(Renderer candidate) => candidate.enabled && candidate.gameObject.activeInHierarchy &&
                (candidate is MeshRenderer || candidate is SkinnedMeshRenderer) && !candidate.forceRenderingOff &&
                candidate.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly &&
                (camera.cullingMask & (1 << candidate.gameObject.layer)) != 0;
            float RayDepth(MonsterState actor, Vector2 guiPoint)
            {
                Ray ray = camera.ScreenPointToRay(layout.ToScreenTouch(guiPoint));
                float depth = float.PositiveInfinity;
                foreach (var renderer in Renderers(actor))
                    if (Visible(renderer) && renderer.bounds.IntersectRay(ray, out float hit) && hit >= 0f)
                        depth = Mathf.Min(depth, hit);
                return depth;
            }
            bool FreePoint(Vector2 guiPoint) => layout.IsWithinSafeArea(layout.ToScreenTouch(guiPoint)) &&
                !layout.BlocksCameraGesture(guiPoint, false, game.NearestNpc() != null, game.CampPanelVisible,
                    game.Progression.UnspentMasteryPoints > 0, game.Progression.EntryAct == 2 && game.CampPanelVisible, game.CanDonateCampRation);
            Vector2 ScreenPointB()
            {
                foreach (var renderer in Renderers(b))
                {
                    if (!Visible(renderer)) continue;
                    Vector3 screen = camera.WorldToScreenPoint(renderer.bounds.center);
                    Vector2 point = layout.ToGuiTouch(screen);
                    if (screen.z > 0f && FreePoint(point)) return point;
                }
                Assert.Fail("B has no actual visible free-world renderer center"); return default;
            }
            bool ClearPointA(out Vector2 point)
            {
                // A visible patch outside B's ray bounds, including an exposed edge of an overlapping actor.
                foreach (var renderer in Renderers(a))
                {
                    if (!Visible(renderer)) continue;
                    Bounds bounds = renderer.bounds;
                    Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity), max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
                    for (int x = 0; x < 2; x++) for (int y = 0; y < 2; y++) for (int z = 0; z < 2; z++)
                    {
                        Vector3 screen = camera.WorldToScreenPoint(new Vector3(x == 0 ? bounds.min.x : bounds.max.x,
                            y == 0 ? bounds.min.y : bounds.max.y, z == 0 ? bounds.min.z : bounds.max.z));
                        if (screen.z <= 0f) continue;
                        Vector2 gui = layout.ToGuiTouch(screen); min = Vector2.Min(min, gui); max = Vector2.Max(max, gui);
                    }
                    if (float.IsInfinity(min.x) || float.IsInfinity(max.x)) continue;
                    for (int y = 1; y < 9; y++) for (int x = 1; x < 9; x++)
                    {
                        Vector2 gui = new Vector2(Mathf.Lerp(min.x, max.x, x / 9f), Mathf.Lerp(min.y, max.y, y / 9f));
                        if (FreePoint(gui) && !float.IsInfinity(RayDepth(a, gui)) && float.IsInfinity(RayDepth(b, gui)) &&
                            Pick(gui, out int id) && id == a.Id)
                        { point = gui; return true; }
                    }
                }
                point = default; return false;
            }
            bool Eligible(MonsterState actor, long radius) => game.TryCaptureCombatTarget(actor.Id, out var capture) &&
                game.IsCapturedCombatTargetSelectable(capture, radius);
            void Tap(Vector2 guiPoint)
            {
                phone.Tap(layout, guiPoint); phone.Commit(); poll.Invoke(_runtime, null);
                phone.Commit(); poll.Invoke(_runtime, null);
            }
            try
            {
                PlayerDevice.Scripted = phone;
                int hpA = a.Health, hpB = b.Health; ulong sequence = game.ActionSequence;
                bool clearFixture = false; Vector2 target = default, clearA = default;
                foreach (int side in new[] { -1200, -1400, -1600, 1200, 1400, 1600 })
                {
                    ax = OffsetX(0, side); az = OffsetZ(0, side); Place(); target = ScreenPointB();
                    if (!Eligible(a, game.AttackRange(0)) || !Eligible(b, game.AttackRange(0)) ||
                        !float.IsInfinity(RayDepth(a, target)) || float.IsInfinity(RayDepth(b, target)) ||
                        !Pick(target, out int expectedB) || expectedB != b.Id || !ClearPointA(out clearA)) continue;
                    clearFixture = true; break;
                }
                Assert.IsTrue(clearFixture, "A and B must be actual selectable separate ray hits before the substitution");
                Assert.Less(ax * ax + az * az, bx * bx + bz * bz, "A is nearer than the explicit B target");
                long clearAx = ax, clearAz = az;
                Assert.IsTrue(Pick(target, out int initialB) && initialB == b.Id, "Pre-substitution picker must select B, actual ID " + initialB);
                Assert.IsTrue(Pick(clearA, out int initialA) && initialA == a.Id, "Clear A ray must select A, actual ID " + initialA);
                Debug.Log($"TARGET880 clear a={a.Id} b={b.Id} tap={target} Bdepth={RayDepth(b,target)} Adepth={RayDepth(a,target)}");
                // Unique foreground B, then the actual same-ID substitution before projection.
                var replacement = (MonsterState)typeof(object).GetMethod("MemberwiseClone", Flags).Invoke(b, null);
                game.Monsters[game.Monsters.IndexOf(b)] = replacement;
                Tap(target);
                Assert.IsNull(SelectedId(), "Stale displayed incarnation cannot bind the substituted actor; actual ID " + SelectedId());
                Assert.IsFalse(Marker(out _));
                b = replacement; Place(); target = ScreenPointB();
                Assert.IsTrue(Pick(target, out int projectedB) && projectedB == b.Id, "Successful real projection authorizes the new B incarnation");

                // Real overlapping projected bounds: B is in front, A is live behind yet has a clear exposed patch.
                bool overlap = false; Vector2 overlapTap = default, exposedA = default;
                foreach (int behind in new[] { 300, 600, 900, 1200, 1500 })
                {
                    foreach (int side in new[] { -300, 300, -600, 600, -900, 900, -1200, 1200 })
                    {
                        ax = bx + OffsetX(behind, side); az = bz + OffsetZ(behind, side); Place(); overlapTap = ScreenPointB();
                        float front = RayDepth(b, overlapTap), rear = RayDepth(a, overlapTap);
                        if (float.IsInfinity(front) || float.IsInfinity(rear) || rear <= front + .01f || !Eligible(a, 14000) ||
                            !Pick(overlapTap, out int expectedB) || expectedB != b.Id || !ClearPointA(out exposedA)) continue;
                        overlap = true; break;
                    }
                    if (overlap) break;
                }
                Assert.IsTrue(overlap, "A valid current rear actor must intersect B's ray behind it and expose a separate clear ray");
                Assert.IsTrue(Pick(overlapTap, out int frontId) && frontId == b.Id, "Actual overlapping front winner must be B, ID " + frontId);
                Assert.IsTrue(Pick(exposedA, out int exposedId) && exposedId == a.Id, "Actual separate ray must select A, ID " + exposedId);
                Debug.Log($"TARGET880 overlap front={b.Id}:{RayDepth(b,overlapTap)} rear={a.Id}:{RayDepth(a,overlapTap)} exposedA={exposedA}");
                var secondReplacement = (MonsterState)typeof(object).GetMethod("MemberwiseClone", Flags).Invoke(b, null);
                game.Monsters[game.Monsters.IndexOf(b)] = secondReplacement;
                Tap(overlapTap);
                Assert.IsNull(SelectedId(), "Stale front B blocks live rear A; actual ID " + SelectedId());
                Assert.IsFalse(Marker(out _));
                Tap(exposedA);
                Assert.AreEqual(a.Id, SelectedId(), "A truly separate ray still deliberately selects A while B is stale");
                Tap(exposedA); Assert.IsNull(SelectedId(), "A deliberately toggles off");
                b = secondReplacement; ax = clearAx; az = clearAz; Place(); target = ScreenPointB();
                Assert.IsTrue(Pick(target, out int finalB) && finalB == b.Id, "Fresh B projection remains the exact selected actor");
                phone.Tap(layout, target); phone.Commit(); poll.Invoke(_runtime, null);
                Assert.IsFalse(Marker(out _), "Began is not a deliberate selection yet");
                phone.Commit(); poll.Invoke(_runtime, null);
                Assert.IsTrue(Marker(out Rect box), "Actual gameplay projection has the selected reticle");
                Assert.AreEqual(b.Id, SelectedId());
                Assert.IsFalse(layout.OverlapsCombatControl(box));
                Assert.AreEqual(sequence, game.ActionSequence, "Selection itself is not a strike");
                phone.Tap(layout, layout.SkillRect(0).center); phone.Commit(); TickOnce();
                Assert.AreEqual(sequence + 1, game.ActionSequence);
                Assert.AreEqual(b.Id, game.CommittedTargetId);
                phone.Commit(); TickOnce();
                for (int i = 0; i < 30 && game.ActionKind != CombatActionKind.None; i++) TickOnce();
                Assert.AreEqual(hpA, a.Health);
                Assert.Less(b.Health, hpB, "Actual accepted strike contacts B, never nearer A");
                Assert.AreEqual(sequence + 1, game.ActionSequence);
                // Re-establish the same actual positions after actor motion. Same live B tap toggles off.
                Place();
                Assert.IsTrue(Marker(out _), "Still a live selected actor, not an automatic retarget");
                phone.Tap(layout, ScreenPointB()); phone.Commit(); poll.Invoke(_runtime, null);
                phone.Commit(); poll.Invoke(_runtime, null);
                Assert.IsFalse(Marker(out _)); Assert.IsNull(current.GetValue(selection));
                for (int i = 0; i < 20 && game.Cooldowns[0] > 0; i++) TickOnce();
                Place();
                phone.Tap(layout, layout.SkillRect(0).center); phone.Commit(); TickOnce();
                Assert.AreEqual(sequence + 2, game.ActionSequence);
                Assert.IsNull(game.CommittedTargetId, "Deliberate unlock restores the historical free command");
            }
            finally { PlayerDevice.Scripted = oldDevice; }
            yield return null;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator PartlyVisibleForegroundBlocksRearCombatSelection()
        {
            _runtime.enabled = false;
            var game = Game;
            typeof(ArenaRuntime).GetMethod("OnApplicationFocus", Flags).Invoke(_runtime, new object[] { true });
            typeof(ArenaRuntime).GetMethod("OnApplicationPause", Flags).Invoke(_runtime, new object[] { false });
            Assert.IsTrue(game.CombatV2);
            Assert.GreaterOrEqual(game.Monsters.Count, 2);
            var rear = game.Monsters[0]; var front = game.Monsters[1];
            foreach (var m in game.Monsters)
            { m.Xmm = m.PreviousXmm = 25000; m.Zmm = m.PreviousZmm = 25000; m.AttackCooldownTicks = 99999; }
            var camera = Camera.main;
            var rig = camera.GetComponent<ArenaCameraRig>();
            rig.SnapToTarget();
            var arena = typeof(ArenaRuntime);
            var project = arena.GetMethod("UpdatePresentation", Flags);
            var pick = arena.GetMethod("TryPickCombatTarget", Flags);
            var reticle = arena.GetMethod("TryCombatReticleFor", Flags);
            var occlusion = typeof(ArenaCameraRig).GetMethod("TargetPointVisible", Flags);
            var actionHud = arena.GetMethod("BlocksActionHudCameraGesture", Flags);
            var visuals = (Dictionary<int, Transform>)arena.GetField("_monsterVisuals", Flags).GetValue(_runtime);
            var projected = (Dictionary<int, MonsterState>)arena.GetField("_combatProjectedActors", Flags).GetValue(_runtime);
            var layout = (ArenaHudLayout)arena.GetMethod("CurrentHudLayout", Flags).Invoke(_runtime, null);
            float yaw = rig.ViewYaw * Mathf.Deg2Rad;
            long X(float forward, float right) => (long)Mathf.Round(Mathf.Sin(yaw) * forward + Mathf.Cos(yaw) * right);
            long Z(float forward, float right) => (long)Mathf.Round(Mathf.Cos(yaw) * forward - Mathf.Sin(yaw) * right);
            void Place(MonsterState actor, long x, long z)
            {
                actor.Xmm = actor.PreviousXmm = game.PlayerXmm + x;
                actor.Zmm = actor.PreviousZmm = game.PlayerZmm + z;
            }
            bool Visible(Renderer candidate) => candidate != null && candidate.enabled && candidate.gameObject.activeInHierarchy &&
                (candidate is MeshRenderer || candidate is SkinnedMeshRenderer) && !candidate.forceRenderingOff &&
                candidate.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly &&
                (camera.cullingMask & (1 << candidate.gameObject.layer)) != 0;
            var renderers = new Dictionary<int, Renderer[]>();
            void SnapshotRenderers()
            {
                renderers.Clear();
                foreach (var actor in projected)
                    if (visuals.TryGetValue(actor.Key, out var visual) && visual != null && visual.gameObject.activeInHierarchy)
                        renderers.Add(actor.Key, visual.GetComponentsInChildren<Renderer>(false));
            }
            var frontCenters = new List<Vector2>(); var rearCenters = new List<Vector2>();
            float Hits(int actorId, Ray ray, List<Vector2> centers)
            {
                centers?.Clear();
                float nearest = float.PositiveInfinity;
                if (!renderers.TryGetValue(actorId, out var list)) return nearest;
                foreach (var renderer in list)
                {
                    if (!Visible(renderer)) continue;
                    Bounds bounds = renderer.bounds;
                    Vector3 center = camera.WorldToScreenPoint(bounds.center);
                    if (center.z <= 0f || !bounds.IntersectRay(ray, out float depth) || depth < 0f ||
                        float.IsNaN(depth) || float.IsInfinity(depth) || depth > camera.farClipPlane ||
                        !(bool)occlusion.Invoke(rig, new object[] { ray.GetPoint(depth) })) continue;
                    nearest = Mathf.Min(nearest, depth); centers?.Add(center);
                }
                return nearest;
            }
            List<Vector2> RearSamplePoints()
            {
                var points = new List<Vector2>();
                Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity), max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
                if (!renderers.TryGetValue(rear.Id, out var list)) return points;
                foreach (var renderer in list)
                {
                    if (!Visible(renderer)) continue;
                    Bounds bounds = renderer.bounds;
                    Vector3 center = camera.WorldToScreenPoint(bounds.center);
                    if (center.z > 0f) points.Add(center);
                    for (int x = 0; x < 2; x++) for (int y = 0; y < 2; y++) for (int z = 0; z < 2; z++)
                    {
                        Vector3 screen = camera.WorldToScreenPoint(new Vector3(x == 0 ? bounds.min.x : bounds.max.x,
                            y == 0 ? bounds.min.y : bounds.max.y, z == 0 ? bounds.min.z : bounds.max.z));
                        if (screen.z > 0f) { min = Vector2.Min(min, screen); max = Vector2.Max(max, screen); }
                    }
                }
                if (float.IsInfinity(min.x) || float.IsInfinity(max.x)) return points;
                for (int y = 1; y < 10; y++) for (int x = 1; x < 10; x++)
                    points.Add(new Vector2(Mathf.Lerp(min.x, max.x, x / 10f), Mathf.Lerp(min.y, max.y, y / 10f)));
                return points;
            }
            bool Markable(ArenaHudLayout candidate, CombatInputTarget token) => (bool)reticle.Invoke(_runtime,
                new object[] { candidate, token, default(Rect) });
            bool Pick(ArenaHudLayout candidate, Vector2 screen, out int id)
            {
                object[] args = { candidate, screen, default(CombatInputTarget) };
                bool accepted = (bool)pick.Invoke(_runtime, args); id = ((CombatInputTarget)args[2]).TargetId; return accepted;
            }
            bool FreePoint(ArenaHudLayout candidate, Vector2 screen)
            {
                Vector2 gui = candidate.ToGuiTouch(screen);
                return candidate.IsWithinSafeArea(screen) && !candidate.BlocksCameraGesture(gui, false, game.NearestNpc() != null,
                    game.CampPanelVisible, game.Progression.UnspentMasteryPoints > 0,
                    game.Progression.EntryAct == 2 && game.CampPanelVisible, game.CanDonateCampRation) &&
                    !(bool)actionHud.Invoke(_runtime, new object[] { candidate, gui });
            }
            // Fixed, bounded real actor poses; choose solely using independent ray/marker witnesses, never Pick.
            long fx = X(1700f, 0), fz = Z(1700f, 0);
            bool found = false; ArenaHudLayout edge = default; Vector2 tap = default;
            float frontDepth = 0f, rearDepth = 0f;
            foreach (int behind in new[] { 300, 600, 900, 1200, 1500 })
            {
                foreach (int side in new[] { -300, 300, -600, 600, -900, 900, -1200, 1200 })
                {
                    Place(front, fx, fz); Place(rear, fx + X(behind, side), fz + Z(behind, side));
                    project.Invoke(_runtime, new object[] { 1f }); SnapshotRenderers();
                    if (!game.TryCaptureCombatTarget(front.Id, out var frontToken) || !game.TryCaptureCombatTarget(rear.Id, out var rearToken) ||
                        !game.IsCapturedCombatTargetSelectable(frontToken, 14000) || !game.IsCapturedCombatTargetSelectable(rearToken, 14000)) continue;
                    foreach (Vector2 screen in RearSamplePoints())
                    {
                        if (!layout.IsWithinSafeArea(screen)) continue;
                        Ray ray = camera.ScreenPointToRay(screen);
                        float f = Hits(front.Id, ray, frontCenters), r = Hits(rear.Id, ray, rearCenters);
                        if (float.IsInfinity(f) || float.IsInfinity(r) || Mathf.RoundToInt(f * 1000f) >= Mathf.RoundToInt(r * 1000f)) continue;
                        bool third = false;
                        foreach (var actor in projected)
                            if (actor.Key != front.Id && actor.Key != rear.Id && !float.IsInfinity(Hits(actor.Key, ray, null)))
                            { third = true; break; }
                        if (third) continue;
                        // Cut just outside every ray-hitting foreground renderer's center. Keep the ray within the original physical bounds.
                        float minX = float.PositiveInfinity, minY = float.PositiveInfinity, maxX = float.NegativeInfinity, maxY = float.NegativeInfinity;
                        foreach (Vector2 center in frontCenters)
                        { minX = Mathf.Min(minX, center.x); minY = Mathf.Min(minY, center.y); maxX = Mathf.Max(maxX, center.x); maxY = Mathf.Max(maxY, center.y); }
                        for (int cut = 0; cut < 4; cut++)
                        {
                            Rect safe = layout.SafeArea;
                            float left = safe.xMin, right = safe.xMax, bottom = safe.yMin, top = safe.yMax;
                            if (cut == 0) left = Mathf.Max(left, maxX + 1f);
                            else if (cut == 1) right = Mathf.Min(right, minX - 1f);
                            else if (cut == 2) bottom = Mathf.Max(bottom, maxY + 1f);
                            else top = Mathf.Min(top, minY - 1f);
                            if (right <= left || top <= bottom) continue;
                            Rect inset = Rect.MinMaxRect(left, bottom, right, top);
                            var candidate = new ArenaHudLayout(Mathf.Max(Screen.width, safe.xMax), Mathf.Max(Screen.height, safe.yMax),
                                inset, layout.CombatRingShown, layout.HealShown);
                            if (!FreePoint(candidate, screen)) continue;
                            bool frontCenterInside = false, rearCenterInside = false;
                            foreach (Vector2 center in frontCenters) if (candidate.IsWithinSafeArea(center)) frontCenterInside = true;
                            foreach (Vector2 center in rearCenters) if (candidate.IsWithinSafeArea(center)) rearCenterInside = true;
                            if (frontCenterInside || !rearCenterInside || Markable(candidate, frontToken) || !Markable(candidate, rearToken)) continue;
                            edge = candidate; tap = screen; frontDepth = f; rearDepth = r; found = true; break;
                        }
                        if (found) break;
                    }
                    if (found) break;
                }
                if (found) break;
            }
            Assert.IsTrue(found, "Need a real front ray hit with every hit center outside, a markable rear ray hit, and a free touch inside a physical inset");
            Debug.Log($"TARGET880 edge front={front.Id}:{frontDepth} rear={rear.Id}:{rearDepth} screen={tap} safe={edge.SafeArea}");
            // Independent positive control: only removing the actual front projection exposes the markable rear.
            Assert.IsTrue(projected.TryGetValue(front.Id, out var displayedFront));
            projected.Remove(front.Id);
            try
            {
                Assert.IsTrue(Pick(edge, tap, out int rearId) && rearId == rear.Id, "Rear actor must be selectable without the front projection");
            }
            finally { projected.Add(front.Id, displayedFront); }
            Assert.IsFalse(Pick(edge, tap, out int actualId), "An unmarkable front must reject a touch instead of selecting the rear; actual ID " + actualId);
            yield return null;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator StandingWeaponChainsMoveTheEquippedHero()
        {
            var hero = Find("Wanderer").GetComponentInChildren<Animator>();
            string evidence = Environment.GetEnvironmentVariable("ARE_CHAIN_FRAMES");
            if ((hero == null || hero.GetComponent<EntryWeaponGrip>() == null) && string.IsNullOrEmpty(evidence))
                Assert.Ignore("Requires the private humanoid EntryHero and its socket");
            Assert.NotNull(hero);
            Assert.NotNull(hero.GetComponent<EntryWeaponGrip>());
            Time.captureDeltaTime = 1f/30;
            var queue = (Queue<PendingSkillIntent>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
            foreach (var m in Game.Monsters) { m.Xmm = 25000; m.Zmm = 25000; m.AttackCooldownTicks = 99999; }
            Transform hand = hero.GetBoneTransform(HumanBodyBones.RightHand);
            Transform hips = hero.GetBoneTransform(HumanBodyBones.Hips);
            var socket = hand.Find("EntryWeaponSocket");
            Assert.NotNull(socket);
            if (!string.IsNullOrEmpty(evidence))
            {
                // A front three-quarter inspection light makes hand paths readable in the dark entry vault.
                var light = new GameObject("Chain review light").AddComponent<Light>();
                light.type = LightType.Directional;
                light.transform.rotation = Quaternion.LookRotation(hero.transform.rotation * new Vector3(-.5f, -.7f, -1f));
                light.intensity = 2.8f;
            }
            int frame = 0;
            foreach (var weapon in new[] {RegionalRelic.M_Lotklinge, RegionalRelic.R_Rippenschild, RegionalRelic.R_Scharrbeil})
            {
                var gear = Game.Progression.Equipment;
                var claim = typeof(WeaponEquipment).GetMethod("ClaimRegionalRelic",Flags);
                if (weapon == RegionalRelic.R_Scharrbeil) Assert.True(Game.TrySetRegionalRelicEquipped(RegionalRelic.R_Rippenschild,false));
                claim.Invoke(gear,new object[]{Game.Progression, weapon});
                Assert.True(Game.TrySetRegionalRelicEquipped(weapon,true));
                for (int i = 0; i < 45; i++)
                {
                    yield return null;
                    if (i >= 30) CaptureChainFrame(evidence, hero.transform, ref frame);
                }
                Assert.NotNull(Find("Equipped_" + gear.Weapon.Definition.Id), "Visible equipped weapon");
                if (gear.Shield != null)
                {
                    var shield = Find("Equipped_" + gear.Shield.Definition.Id);
                    Assert.NotNull(shield, "Visible equipped shield");
                    Assert.Greater(Vector3.Dot(shield.transform.up, Vector3.up), .85f, "Shield stands upright at rest");
                    var oldFace = shield.transform.forward;
                    // Region transitions re-register the same hero without equipping the shield again.
                    typeof(ArenaRuntime).GetMethod("RegisterActorMotion", Flags)
                        .Invoke(_runtime, new object[] { Find("Wanderer").transform });
                    for (int i = 0; i < 30; i++) yield return null;
                    Assert.Greater(Vector3.Dot(oldFace, shield.transform.forward), .92f,
                        "Re-registering the hero preserves the exposed side of the shield");
                }
                if (weapon == RegionalRelic.M_Lotklinge)
                {
                    var left = hero.GetBoneTransform(HumanBodyBones.LeftHand);
                    var elbow = hero.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                    Assert.Less(left.position.y, elbow.position.y, "The free hand hangs below the elbow at rest");
                }
                var ends = new List<Vector3>();
                float maxBodyTurn = 0;
                Quaternion idle = hips.rotation;
                int count = weapon == RegionalRelic.M_Lotklinge ? 4 : 3;
                queue.Enqueue(0);
                ulong first = Game.ActionSequence + 1;
                for (int i=0;i<300;i++)
                {
                    yield return null;
                    CaptureChainFrame(evidence, hero.transform, ref frame);
                    if (Game.ActionKind != CombatActionKind.Strike) continue;
                    int index = (int)(Game.ActionSequence-first);
                    maxBodyTurn = Mathf.Max(maxBodyTurn,Quaternion.Angle(idle,hips.rotation));
                    if (Game.ActionTick != Game.CurrentActionTiming.Total-1 || ends.Count != index) continue;
                    ends.Add(hero.transform.InverseTransformDirection(socket.up));
                    if (ends.Count == count) break;
                    queue.Enqueue(0); // a real follow-up press inside the two-tick window
                }
                Debug.Log(weapon + " strokes=" + ends.Count + " maxHipsTurnDegrees=" + maxBodyTurn + " finishes=" + string.Join(", ", ends));
                Assert.AreEqual(count,ends.Count,weapon + " accepted every follow-up");
                Assert.Greater(maxBodyTurn,8f,weapon + " turns the body");
                for (int i=0;i<count;i++) Assert.Greater(Vector3.Angle(ends[i],ends[(i+1)%count]),12f,weapon + " distinct blade finish " + i);
            }
        }

        private static void CaptureChainFrame(string directory, Transform hero, ref int frame)
        {
            if (string.IsNullOrEmpty(directory)) return;
            string name = "chain-frame-" + (frame++).ToString("D4") + ".png";
            var camera = Camera.main;
            var position = camera.transform.position;
            var rotation = camera.transform.rotation;
            try
            {
                var focus = hero.position + Vector3.up * .95f;
                camera.transform.position = focus + hero.rotation * new Vector3(1.45f, .32f, 2.25f);
                camera.transform.LookAt(focus);
                SaveReviewFrame(name);
            }
            finally { camera.transform.SetPositionAndRotation(position, rotation); }
            string temp = System.IO.Path.Combine(Application.dataPath, "..", "Temp", name);
            File.Copy(temp, System.IO.Path.Combine(directory, name), true);
            File.Delete(temp);
        }
    }
}
