#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AreArpg.PlayMode.Tests
{
    // #878. Existing entry fixture owns the isolated profiles and scene.
    // These are rendered layout and locale probes, not a physical tablet run.
    public sealed partial class EntryJourneyRuntimeTests
    {
        static readonly Vector2[] GateViewports =
        {
            new Vector2(1280, 800), new Vector2(960, 540), new Vector2(720, 405),
            new Vector2(1007, 601), new Vector2(1340, 800), new Vector2(1920, 1080), new Vector2(2560, 1600)
        };

        // Compare the actual clipped generator with a full-height pass using its
        // actual font size. The string property alone does not prove a rendered line.
        static void CheckGateGlyphs(Text label, string phase)
        {
            Assert.IsTrue(label != null && label.isActiveAndEnabled && !string.IsNullOrEmpty(label.text), phase);
            var rect = label.rectTransform.rect;
            var settings = label.GetGenerationSettings(rect.size);
            var live = label.cachedTextGenerator;
            int shown = live.characterCountVisible;
            if (settings.resizeTextForBestFit && live.fontSizeUsedForBestFit > 0)
                settings.fontSize = live.fontSizeUsedForBestFit;
            settings.resizeTextForBestFit = false;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            using (var all = new TextGenerator())
            {
                Assert.IsTrue(all.Populate(label.text, settings), phase);
                Assert.Greater(shown, 0, phase + " produced no glyphs");
                Assert.AreEqual(all.characterCountVisible, shown, phase + " clipped " + label.name + " " + label.text);
                float height = all.GetPreferredHeight(label.text, settings) / label.pixelsPerUnit;
                Assert.LessOrEqual(height, rect.height + 1f, phase + " " + label.name + " exceeds its rectangle");
            }
        }

        static void CheckGateBox(GUIStyle skin, Rect r, string label, string phase)
        {
            Assert.IsTrue(r.width > 0 && r.height >= 40f, phase + " touch target missing");
            var content = new GUIContent(label);
            Assert.LessOrEqual(skin.CalcSize(content).x, r.width + .5f, phase + " breaks inside " + label);
            Assert.LessOrEqual(skin.CalcHeight(content, r.width), r.height + .5f, phase + " clipped " + label);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator Issue878CourtTitleMinimapAndTrackerShowCompleteLines()
        {
            var viewport = ArenaRuntime.HudScreenOverride;
            bool language = UiText.English;
            try
            {
                _runtime.enabled = false;
                yield return ArriveAtCourt();
                _runtime.enabled = true;
                foreach (bool english in new[] { false, true })
                foreach (var size in GateViewports)
                {
                    UiText.SetEnglish(english, false);
                    ArenaRuntime.HudScreenOverride = size;
                    yield return null;
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    string phase = (english ? "EN " : "DE ") + size;
                    var title = (Text)WorldRuntimeField("_hudChapter");
                    var map = (Text)WorldRuntimeField("_hudMinimapLabel");
                    foreach (var text in new[] { title, map })
                    {
                        StringAssert.Contains("ASCHENWACHT", text.text.ToUpperInvariant());
                        CheckGateGlyphs(text, phase);
                    }
                    var objective = (Text)WorldRuntimeField("_hudObjective");
                    var message = (Text)WorldRuntimeField("_hudMessage");
                    CheckGateGlyphs(objective, phase);
                    if (message.text.Length > 0) CheckGateGlyphs(message, phase);
                    var layout = (ArenaHudLayout)CallWorldInteraction("CurrentHudLayout");
                    var journal = ArenaRuntime.HungerToggleRect(layout);
                    var root = (RectTransform)WorldRuntimeField("_hudRoot");
                    foreach (var text in new[] { objective, message })
                    {
                        var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(root, text.transform);
                        Assert.LessOrEqual(bounds.max.x - root.rect.xMin, journal.xMin, phase + " tracker overlaps journal");
                    }
                }
            }
            finally
            {
                UiText.SetEnglish(language, false);
                ArenaRuntime.HudScreenOverride = viewport;
            }
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Issue878MobileJournalAndRoadPickupKeepTheirWholeWords()
        {
            var viewport = ArenaRuntime.HudScreenOverride;
            bool language = UiText.English;
            try
            {
                _runtime.enabled = false;
                yield return ArriveOnRoad();
                MoveStory(0, -2000);
                yield return StoryAction(HungerAction.InspectTrail);
                Assert.IsTrue(Game.TryGetRegionalRelicSource(RegionalRelic.Schlackengarde, out long x, out long z));
                MoveStory(x, z);
                Assert.IsTrue(Game.TryGetWorldRelic(RegionalRelic.Schlackengarde, out _, out _));
                _runtime.enabled = true;
                UseDeviceFrameClock();
                yield return null;
                Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
                yield return null;
                var skin = (GUISkin)WorldRuntimeField("_ashenSkin");
                Assert.IsNotNull(skin, "Need the actual runtime IMGUI skin");
                foreach (bool english in new[] { false, true })
                foreach (var size in GateViewports)
                {
                    ArenaRuntime.HudScreenOverride = size;
                    UiText.SetEnglish(english, false);
                    yield return null;
                    var layout = (ArenaHudLayout)CallWorldInteraction("CurrentHudLayout");
                    var journal = ArenaRuntime.HungerToggleRect(layout);
                    string phase = (english ? "EN " : "DE ") + size;
                    string traces = UiText.T("SPUREN");
                    Assert.AreEqual(english ? "TRACES" : "SPUREN", traces);
                    CheckGateBox(skin.box, journal, traces, phase);
                    string verb = UiText.T("Mitnehmen");
                    Assert.AreEqual(english ? "Take" : "Mitnehmen", verb);
                    var camera = (Camera)WorldRuntimeField("_camera");
                    var prior = camera.targetTexture;
                    var target = RenderTexture.GetTemporary((int)size.x, (int)size.y, 24);
                    try
                    {
                        camera.targetTexture = target;
                        CallWorldInteraction("RefreshWorldTargets", layout);
                    }
                    finally
                    {
                        camera.targetTexture = prior;
                        RenderTexture.ReleaseTemporary(target);
                    }
                    var targets = ((IList)WorldRuntimeField("_worldTargets")).Cast<object>();
                    var relic = targets.Single(t => (string)t.GetType().GetField("Verb").GetValue(t) == verb &&
                        (int)t.GetType().GetField("Id").GetValue(t) == (int)RegionalRelic.Schlackengarde);
                    var hit = (Rect)relic.GetType().GetField("Hit").GetValue(relic);
                    CheckGateBox(skin.box, hit, verb, phase);
                    Assert.IsFalse(hit.Overlaps(journal) || hit.Overlaps(layout.MoveRect) ||
                        hit.Overlaps(layout.PickupRect) || hit.Overlaps(layout.SkillRect(0)), phase);
                }
            }
            finally
            {
                UiText.SetEnglish(language, false);
                ArenaRuntime.HudScreenOverride = viewport;
            }
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Issue878BearWarningHasSpaceForStatusAndInstructions()
        {
            var viewport = ArenaRuntime.HudScreenOverride;
            bool language = UiText.English;
            try
            {
                _runtime.enabled = false;
                yield return ArriveOnRoad();
                MoveStory(0, 3000);
                UseDeviceFrameClock();
                _runtime.enabled = true;
                yield return null;
                yield return null;
                var skin = (GUISkin)WorldRuntimeField("_ashenSkin");
                Assert.IsNotNull(skin);
                foreach (bool english in new[] { false, true })
                foreach (var size in GateViewports)
                {
                    UiText.SetEnglish(english, false);
                    ArenaRuntime.HudScreenOverride = size;
                    yield return null;
                    var h = Game.Progression.Road;
                    Assert.IsTrue(h.Started && !h.Bear.IsDead && h.HunterHealth > 0);
                    var layout = (ArenaHudLayout)CallWorldInteraction("CurrentHudLayout");
                    string status = UiText.T("JAEGER IN GEFAHR  ") + h.HunterHealth +
                        UiText.T("/700  |  BAER  ") + h.Bear.Health + "/" + h.Bear.MaxHealth;
                    string hint = UiText.T("\nAngreifen lenkt ihn ab. Dem roten Prankenhieb ausweichen!");
                    var unit = new GUIContent(status + hint);
                    var box = (GUIStyle)WorldRuntimeField("_roadWarningStyle");
                    Assert.IsNotNull(box, "The real warning must have been drawn");
                    Assert.AreNotSame(skin.box, box, "Road warning must not restyle other panels");
                    Assert.GreaterOrEqual(box.fontSize, 14);
                    // DrawRoadHud dedicates the first 62 logical units of the subtitle band to the warning.
                    Assert.LessOrEqual(box.CalcHeight(unit, layout.SubtitleBandRect.width), 62.5f,
                        (english ? "EN " : "DE ") + size + " clips the hunter warning");
                    Assert.IsFalse(layout.SubtitleBandRect.Overlaps(layout.ContextActionRect));
                }
            }
            finally
            {
                UiText.SetEnglish(language, false);
                ArenaRuntime.HudScreenOverride = viewport;
            }
        }

        // #878. Exercise the normal input frame and redraw the same targets after
        // the road has been placed in world space. A local coordinate must not
        // become a second on-screen location for the same piece of equipment.
        [UnityTest, Timeout(240000), Category("PlayerRun")]
        public IEnumerator Issue878RoadRelicTouchMatchesTheRenderedFrameAndPersists()
        {
            const RegionalRelic id = RegionalRelic.Schlackengarde;
            var prior = PlayerDevice.Scripted;
            var size = ArenaRuntime.HudScreenOverride;
            var phone = new ScriptedPhone();
            var camera = (Camera)WorldRuntimeField("_camera");
            var previous = camera.targetTexture;
            var target = RenderTexture.GetTemporary(1280, 800, 24);
            object Relic() => ((IList)WorldRuntimeField("_worldTargets")).Cast<object>().Single(t =>
                t.GetType().GetField("Kind").GetValue(t).ToString() == "Relic" &&
                (int)t.GetType().GetField("Id").GetValue(t) == (int)id);
            try
            {
                _runtime.enabled = false;
                yield return ArriveOnRoad();
                MoveStory(0, -2000);
                yield return StoryAction(HungerAction.InspectTrail);
                Assert.IsTrue(Game.TryGetRegionalRelicSource(id, out long x, out long z));
                MoveStory(x, z);
                Assert.IsTrue(Game.TryGetWorldRelic(id, out _, out _));
                Assert.IsFalse(Game.Progression.Equipment.OwnsRegionalRelic(id));
                PlayerDevice.Scripted = phone;
                ArenaRuntime.HudScreenOverride = new Vector2(target.width, target.height);
                camera.targetTexture = target;
                UseDeviceFrameClock();
                _runtime.enabled = true;
                phone.Commit();
                yield return null;
                camera.GetComponent<ArenaCameraRig>().SnapToTarget();
                for (int i = 0; i < 3; i++) { phone.Commit(); yield return null; }

                var layout = (ArenaHudLayout)CallWorldInteraction("CurrentHudLayout");
                var frame = OpenWorldPilotProjection.Capture(Game);
                Assert.IsTrue(frame.HasWorldPose && frame.Location == OpenWorldPilotProjection.Space.AshRoad);
                Assert.AreEqual(OpenWorldPilotProjection.StreetSpacingMm, frame.WorldZmm - frame.LocalZmm);
                var actual = Relic();
                var hit = (Rect)actual.GetType().GetField("Hit").GetValue(actual);
                Assert.GreaterOrEqual(hit.height, 48, "Normal live pickup");
                Vector3 anchor = (Vector3)actual.GetType().GetField("Anchor").GetValue(actual);
                Assert.AreEqual(x * .001f, anchor.x, .002f);
                Assert.AreEqual(z * .001f, anchor.z, .002f);
                Vector3 world = anchor + .001f * new Vector3(frame.WorldXmm - frame.LocalXmm,
                    frame.WorldYmm - frame.LocalYmm, frame.WorldZmm - frame.LocalZmm);
                Vector3 screen = camera.WorldToScreenPoint(world);
                Assert.IsTrue(screen.z > 0 && layout.IsWithinSafeArea(screen), "Road item not in the live view");
                Vector2 expected = layout.ToGuiTouch(screen);
                TestContext.WriteLine("road pickup local=" + anchor + " world=" + world +
                    " raw=" + camera.WorldToScreenPoint(anchor) + " visible=" + screen + " box=" + hit);
                string before = Game.Progression.SaveString();
                CallWorldInteraction("RefreshWorldTargets", layout);
                var refreshed = Relic();
                var updated = (Rect)refreshed.GetType().GetField("Hit").GetValue(refreshed);
                var ring = (Vector2)refreshed.GetType().GetField("Point").GetValue(refreshed);
                Assert.GreaterOrEqual(updated.height, 48, "Pickup disappeared on redraw");
                Assert.LessOrEqual(Vector2.Distance(ring, expected), .5f, "Ring must follow the rendered relic");
                Assert.IsTrue(updated.Contains(hit.center), "A redraw displaced the touch target");
                Assert.AreEqual(before, Game.Progression.SaveString(), "Redrawing must not alter progress");

                phone.Tap(layout, updated.center);
                for (int i = 0; i < 12 && !Game.Progression.Equipment.OwnsRegionalRelic(id); i++)
                { phone.Commit(); yield return null; }
                Assert.IsTrue(Game.Progression.Equipment.OwnsRegionalRelic(id));
                Assert.IsFalse(Game.TryGetWorldRelic(id, out _, out _));
                Assert.IsFalse((bool)WorldRuntimeField("_storageFault"));
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), NativeJourneyMaps, out var saved));
                Assert.IsTrue(saved.Equipment.OwnsRegionalRelic(id), "The pickup must survive a cold read");
            }
            finally
            {
                if (camera != null) camera.targetTexture = previous;
                RenderTexture.ReleaseTemporary(target);
                PlayerDevice.Scripted = prior;
                ArenaRuntime.HudScreenOverride = size;
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Issue878RealStrikeAndHeavyStrikeAreLocalizedInBothDirections()
        {
            var original = PlayerDevice.Scripted;
            var viewport = ArenaRuntime.HudScreenOverride;
            bool language = UiText.English;
            var phone = new ScriptedPhone();
            try
            {
                UiText.SetEnglish(false, false);
                ArenaRuntime.HudScreenOverride = new Vector2(1280, 800);
                PlayerDevice.Scripted = phone;
                UseFrameClock(.05f);
                yield return null;
                Assert.IsTrue(Game.CombatV2);
                // At spawn a ghoul can enter heavy-strike range before impact. Walk away on the live stick first.
                for (int i = 0; i < 160 && Game.PlayerZmm > -25500; i++)
                {
                    var current = (ArenaHudLayout)CallWorldInteraction("CurrentHudLayout");
                    float yaw = ((ArenaCameraRig)WorldRuntimeField("_cameraRig")).ViewYaw * Mathf.Deg2Rad;
                    phone.Stick(current, new Vector2(Mathf.Sin(yaw), -Mathf.Cos(yaw)));
                    phone.Commit();
                    yield return null;
                }
                phone.LiftAll();
                phone.Commit();
                yield return null;
                Assert.LessOrEqual(Game.PlayerZmm, -25500L, "Move clear before testing missed attacks");
                // No target in range. The attack and the impact must both run through real input and ticks.
                foreach (var slot in new[] { 1, 0 })
                {
                    var layout = (ArenaHudLayout)CallWorldInteraction("CurrentHudLayout");
                    phone.Tap(layout, layout.SkillRect(slot).center);
                    bool windup = false, impact = false;
                    for (int i = 0; i < 80; i++)
                    {
                        phone.Commit();
                        yield return null;
                        string de = ((Text)WorldRuntimeField("_hudMessage")).text;
                        bool starting = de.Contains("holt aus");
                        bool missing = de.Contains("ins Leere");
                        if ((starting && !windup) || (missing && windup && !impact))
                        {
                            string save = Game.Progression.SaveString();
                            StringAssert.DoesNotContain("Strike", de, "English skill name leaked into a German sentence: " + de);
                            var display = typeof(ArenaRuntime).GetProperty("MessageForDisplay", Flags);
                            UiText.SetEnglish(true, false);
                            string en = (string)display.GetValue(_runtime);
                            StringAssert.Contains(SkillCatalog.Get(slot).DisplayName, en);
                            StringAssert.Contains(starting ? "winding up" : "struck empty air", en);
                            UiText.SetEnglish(false, false);
                            Assert.AreEqual(de, (string)display.GetValue(_runtime));
                            Assert.AreEqual(save, Game.Progression.SaveString(), "Locale may not rewrite character state");
                            windup |= starting;
                            impact |= missing;
                        }
                        if (impact && Game.ActionKind == CombatActionKind.None) break;
                    }
                    Assert.IsTrue(windup && impact, "Both windup and impact must reach the visible HUD in slot " + slot);
                }
            }
            finally
            {
                PlayerDevice.Scripted = original;
                ArenaRuntime.HudScreenOverride = viewport;
                UiText.SetEnglish(language, false);
            }
        }

        // Run the fixture's real Core while the adapter is paused. Only combat inputs,
        // walkable directions and ordinary pickups precede the adapter's own transition.
        static class FirstCourtWalk
        {
            static long Distance2(long x, long z) => x * x + z * z;

            static void Move(ArenaSimulation game, long x, long z)
            {
                long scale = System.Math.Max(1L, System.Math.Max(System.Math.Abs(x), System.Math.Abs(z)));
                game.SetMoveInput(x * 10000 / scale, z * 10000 / scale);
            }

            // Floor loot can lie behind a crypt prop. Find the first passable step
            // in a fixed order and plan again from the position the Core accepted.
            static void Approach(ArenaSimulation game, long x, long z)
            {
                long step = ArenaSimulation.PlayerSpeedMmPerTick;
                var queue = new Queue<(long x, long z, int firstX, int firstZ)>();
                var seen = new HashSet<(long x, long z)>();
                queue.Enqueue((game.PlayerXmm, game.PlayerZmm, 0, 0));
                seen.Add((game.PlayerXmm, game.PlayerZmm));
                var directions = new[] { (dx: 1, dz: 0), (dx: 0, dz: 1), (dx: -1, dz: 0), (dx: 0, dz: -1) };
                while (queue.Count > 0)
                {
                    var p = queue.Dequeue();
                    bool first = p.firstX == 0 && p.firstZ == 0;
                    if (Distance2(x - p.x, z - p.z) < 720L * 720)
                    {
                        if (first) Move(game, x - p.x, z - p.z);
                        else Move(game, p.firstX, p.firstZ);
                        return;
                    }
                    foreach (var d in directions)
                    {
                        long nx = p.x + d.dx * step, nz = p.z + d.dz * step;
                        if (System.Math.Abs(nx) > 27000 || System.Math.Abs(nz) > 27000 || seen.Contains((nx, nz))) continue;
                        bool passable = true;
                        for (int j = 1; j <= 4; j++)
                            passable &= game.CanStand(p.x + j * d.dx * step / 4, p.z + j * d.dz * step / 4);
                        if (!passable) continue;
                        seen.Add((nx, nz));
                        queue.Enqueue((nx, nz, first ? d.dx : p.firstX, first ? d.dz : p.firstZ));
                    }
                }
                throw new System.InvalidOperationException($"No crypt path from {game.PlayerXmm},{game.PlayerZmm} to {x},{z}");
            }

            internal static void ReachDoor(ArenaSimulation game)
            {
                if (game.InCourt || !game.CombatV2 || game.Progression.LifetimeKills != 0)
                    throw new System.InvalidOperationException("Expected a fresh combat-v2 crypt");
                long step = ArenaSimulation.PlayerSpeedMmPerTick;
                long side = 2;
                for (int i = 0; i < 2000 && !game.GameOver; i++)
                {
                    var enemy = game.Monsters.Where(m => !m.IsDead)
                        .OrderBy(m => Distance2(m.Xmm - game.PlayerXmm, m.Zmm - game.PlayerZmm)).ThenBy(m => m.Id).FirstOrDefault();
                    if (enemy != null)
                    {
                        long dx = game.PlayerXmm - enemy.Xmm, dz = game.PlayerZmm - enemy.Zmm;
                        long d = Distance2(dx, dz);
                        // Let the last opponent land a real hit. Use the basic weapon
                        // so fresh focus on a cold start cannot mask an HP mismatch.
                        if (game.Progression.LifetimeKills == 2 && game.PlayerHealth == game.MaxPlayerHealth && d <= 2400L * 2400)
                            game.SetMoveInput(0, 0);
                        else
                        {
                            long steer = d < 2400L * 2400 ? 3 : d < 2750L * 2750 ? 1 : d < 3200L * 3200 ? 0 : -2;
                            bool Clear(long x, long z)
                            {
                                long range = System.Math.Max(1L, System.Math.Max(System.Math.Abs(x), System.Math.Abs(z)));
                                for (int j = 1; j <= 2; j++)
                                    if (!game.CanStand(game.PlayerXmm + j * x * step / range, game.PlayerZmm + j * z * step / range))
                                        return false;
                                return true;
                            }
                            if (d > 4700L * 4700)
                            {
                                if (Clear(-dx, -dz)) Move(game, -dx, -dz);
                                else Approach(game, enemy.Xmm, enemy.Zmm);
                            }
                            else
                            {
                                if (!Clear(dx * steer + side * dz, dz * steer - side * dx)) side = -side;
                                if (Clear(dx * steer + side * dz, dz * steer - side * dx))
                                    Move(game, dx * steer + side * dz, dz * steer - side * dx);
                                else if (Clear(dz * side, -dx * side)) Move(game, dz * side, -dx * side);
                                else if (Clear(-dz * side, dx * side)) Move(game, -dz * side, dx * side);
                                else Approach(game, enemy.Xmm, enemy.Zmm);
                            }
                            if (game.ActionKind == CombatActionKind.None && game.Cooldowns[0] == 0 && d <= 2900L * 2900)
                                game.ActivateSkill(0);
                        }
                    }
                    else if (game.LootOnGround)
                    {
                        if (game.TryCollectLoot()) game.SetMoveInput(0, 0);
                        else
                        {
                            var drop = game.GroundLoot.Select(n => (n.Xmm, n.Zmm))
                                .Concat(game.GroundSupplies.Select(n => (n.Xmm, n.Zmm)))
                                .OrderBy(n => Distance2(n.Xmm - game.PlayerXmm, n.Zmm - game.PlayerZmm)).First();
                            Approach(game, drop.Xmm, drop.Zmm);
                        }
                    }
                    else if (game.AtWorldPassage && game.CryptCleared)
                    {
                        game.SetMoveInput(0, 0);
                        return;
                    }
                    else Approach(game, ArenaSimulation.PassageXmm, ArenaSimulation.PassageZmm);
                    ulong previous = game.CurrentTick;
                    game.Step();
                    if (game.CurrentTick != previous + 1) throw new System.InvalidOperationException("Core tick did not advance");
                }
                throw new System.InvalidOperationException($"Could not clear the crypt. HP {game.PlayerHealth}, tick {game.CurrentTick}");
            }
        }

        void EnterFirstCourtWounded()
        {
            _runtime.enabled = false;
            var crypt = Game;
            Assert.AreEqual(100, ArenaSimulation.TickMs);
            FirstCourtWalk.ReachDoor(crypt);
            Assert.IsTrue(crypt.AtWorldPassage && crypt.CryptCleared && !crypt.LootOnGround);
            Assert.AreEqual(3, (int)crypt.Progression.LifetimeKills);
            int hp = crypt.PlayerHealth;
            Assert.That(hp, Is.InRange(1, crypt.MaxPlayerHealth - 1));
            Assert.AreEqual(100, crypt.Resource, "Control cold-start focus regeneration");
            ulong before = crypt.ComputeWorldHash();
            AuditTravel();
            Assert.IsTrue(Game.InCourt && !Game.GameOver);
            Assert.IsFalse((bool)WorldRuntimeField("_storageFault"));
            Assert.AreEqual(before, crypt.ComputeWorldHash(), "Travel mutated the departing encounter");
            Assert.AreEqual(hp, Game.PlayerHealth, "The first court must inherit the wound");
        }

        // Read the automatic checkpoint before any Update, manual save, pause or quit.
        [UnityTest, Timeout(300000)]
        public IEnumerator Issue878FirstCryptWoundSurvivesImmediateColdRead()
        {
            EnterFirstCourtWounded();
            int hp = Game.PlayerHealth;
            ulong hash = Game.ComputeWorldHash();
            var progress = Game.Progression.StableHash;
            var key = (string)typeof(ArenaRuntime).GetProperty("CharacterSaveKey", Flags).GetValue(_runtime);
            Assert.IsTrue(key == _keys[0] || key == _keys[2]);
            string primary = PlayerPrefs.GetString(key);
            Assert.IsTrue(CharacterProgression.TryLoad(primary, out var saved) && saved.InCourt);
            Assert.AreEqual(progress, saved.StableHash);
            Assert.IsTrue(UnityEngine.SceneManagement.SceneManager.SetActiveScene(_previous));
            yield return UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(_scene);
            Assert.AreEqual(primary, PlayerPrefs.GetString(key), "Teardown rewrote the first automatic checkpoint");
            _scene = UnityEngine.SceneManagement.SceneManager.CreateScene("AshenEntry");
            Assert.IsTrue(UnityEngine.SceneManagement.SceneManager.SetActiveScene(_scene));
            _runtime = StartEntryInFixtureSlot("FirstCourtColdRead");
            _runtime.enabled = false;
            Assert.IsFalse((bool)WorldRuntimeField("_storageFault"));
            Assert.IsTrue(Game.InCourt && !Game.GameOver);
            Assert.AreEqual(primary, PlayerPrefs.GetString(key));
            Assert.AreEqual(progress, Game.Progression.StableHash);
            TestContext.WriteLine($"First court HP before={hp} cold={Game.PlayerHealth}, focus={Game.Resource}");
            Assert.AreEqual(hp, Game.PlayerHealth, "Loading after the crypt exit healed the hero");
            Assert.AreEqual(hash, Game.ComputeWorldHash(), "The wound and full focus must round-trip at the door");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Issue878FirstCourtJournalClearanceGerman() => FirstCourtTracker(false);

        [UnityTest, Timeout(300000)]
        public IEnumerator Issue878FirstCourtJournalClearanceEnglish() => FirstCourtTracker(true);

        // A locale or viewport change AFTER the passage rebuilds the HUD and masks this regression.
        IEnumerator FirstCourtTracker(bool english)
        {
            var viewport = ArenaRuntime.HudScreenOverride;
            bool language = UiText.English;
            try
            {
                ArenaRuntime.HudScreenOverride = new Vector2(1280, 800);
                UiText.SetEnglish(english, false);
                yield return null;
                yield return null;
                Assert.IsFalse(Game.InCourt);
                Assert.IsTrue(((Text)WorldRuntimeField("_hudObjective")).isActiveAndEnabled);
                EnterFirstCourtWounded();
                _runtime.enabled = true;
                yield return null;
                yield return null;
                Canvas.ForceUpdateCanvases();
                Assert.IsTrue(Game.InCourt);
                var layout = (ArenaHudLayout)CallWorldInteraction("CurrentHudLayout");
                var journal = ArenaRuntime.HungerToggleRect(layout);
                var root = (RectTransform)WorldRuntimeField("_hudRoot");
                Assert.AreEqual(english, UiText.English);
                Assert.AreEqual(1280f, layout.Width * layout.Scale, .5f);
                Assert.AreEqual(800f, layout.Height * layout.Scale, .5f);
                foreach (string field in new[] { "_hudObjective", "_hudMessage" })
                {
                    var text = (Text)WorldRuntimeField(field);
                    Assert.IsTrue(text.isActiveAndEnabled && !string.IsNullOrEmpty(text.text), field);
                    var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(root, text.transform);
                    float gap = journal.xMin - (bounds.max.x - root.rect.xMin);
                    TestContext.WriteLine($"First court {field} journal gap = {gap} at scale {layout.Scale}");
                    Assert.GreaterOrEqual(gap, 0f, field + " crosses behind the traces button");
                    CheckGateGlyphs(text, field);
                }
            }
            finally
            {
                ArenaRuntime.HudScreenOverride = viewport;
                UiText.SetEnglish(language, false);
            }
        }

        // Check the actual IMGUI style and live targets. These do not use the canvas
        // text generator. A readable tracker alone cannot detect cropped IMGUI text.
        [UnityTest, Timeout(300000)]
        public IEnumerator Issue878FirstCourtTraceCaptionFitsItsTouchTarget()
        {
            bool language = UiText.English;
            try
            {
                EnterFirstCourtWounded();
                _runtime.enabled = true;
                foreach (bool english in new[] { false, true })
                {
                    UiText.SetEnglish(english, false);
                    yield return null;
                    yield return null;
                    var layout = (ArenaHudLayout)CallWorldInteraction("CurrentHudLayout");
                    Assert.IsTrue(Game.CanReadWorldTrace(CourtLore.Traces[0]), "The portal trace is still in reach");
                    CallWorldInteraction("RefreshWorldTargets", layout);
                    var trace = ((IList)WorldRuntimeField("_worldTargets")).Cast<object>().Single(t =>
                        t.GetType().GetField("Kind").GetValue(t).ToString() == "CourtTrace" &&
                        (int)t.GetType().GetField("Id").GetValue(t) == 0);
                    var caption = (string)trace.GetType().GetField("Verb").GetValue(trace);
                    var hit = (Rect)trace.GetType().GetField("Hit").GetValue(trace);
                    Assert.AreEqual(UiText.T("Untersuchen"), caption);
                    var skin = (GUISkin)WorldRuntimeField("_ashenSkin");
                    Assert.IsNotNull(skin);
                    var traceCamera = (Camera)WorldRuntimeField("_camera");
                    var traceRig = (ArenaCameraRig)WorldRuntimeField("_cameraRig");
                    var anchor878 = (Vector3)trace.GetType().GetField("Anchor").GetValue(trace);
                    var project878 = typeof(ArenaCameraRig).GetMethod("DisplayPoint", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                    Assert.IsNotNull(project878);
                    var anchorScreen878 = traceCamera.WorldToScreenPoint((Vector3)project878.Invoke(traceRig, new object[] {anchor878}));
                    TestContext.WriteLine($"TRACE878 eye={traceCamera.transform.position} forward={traceCamera.transform.forward} " +
                        $"anchor={anchor878} screen={anchorScreen878} safe={layout.SafeArea} projected={layout.IsWithinSafeArea(anchorScreen878)} " +
                        $"hit={hit} required={skin.box.CalcSize(new GUIContent(caption))}");
                    CheckGateBox(skin.box, hit, caption, "portal trace");
                    Assert.IsFalse(hit.Overlaps(ArenaRuntime.HungerToggleRect(layout)) || hit.Overlaps(layout.QuestTrackerRect));
                    Assert.IsFalse(hit.Overlaps(layout.MoveRect) || hit.Overlaps(layout.PickupRect));
                    Assert.IsTrue(hit.xMin >= 0 && hit.yMin >= 0 && hit.xMax <= layout.Width && hit.yMax <= layout.Height);
                }
            }
            finally { UiText.SetEnglish(language, false); }
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Issue878FirstCourtPortalHintOnlyActsOnReachableGroundAndDisappearsAfterTap()
        {
            EnterFirstCourtWounded();
            _runtime.enabled = true;
            yield return null;yield return null;
            var layout = (ArenaHudLayout)CallWorldInteraction("CurrentHudLayout");
            CallWorldInteraction("RefreshWorldTargets", layout);
            var trace = ((IList)WorldRuntimeField("_worldTargets")).Cast<object>().Single(t =>
                t.GetType().GetField("Kind").GetValue(t).ToString() == "CourtTrace" &&
                (int)t.GetType().GetField("Id").GetValue(t) == 0);
            var safe=layout.SafeArea;
            Vector3 below=new Vector3(safe.center.x,safe.yMin-50f,1f);
            Assert.IsTrue((bool)CallWorldInteraction("PortalTraceContext",trace,below,layout));
            Assert.IsFalse((bool)CallWorldInteraction("PortalTraceContext",trace,new Vector3(below.x,below.y,-1f),layout));
            Assert.IsFalse((bool)CallWorldInteraction("PortalTraceContext",trace,new Vector3(safe.xMin-1f,below.y,1f),layout));
            Assert.IsFalse((bool)CallWorldInteraction("PortalTraceContext",trace,new Vector3(below.x,safe.yMax+1f,1f),layout));
            TapWorldLabel("CourtTrace",0);
            for(int frames=0;frames<120 && Game.CanReadWorldTrace(CourtLore.Traces[0]);frames++) yield return null;
            Assert.IsFalse(Game.CanReadWorldTrace(CourtLore.Traces[0]),"Tap must be accepted by the real input router and subsequent Core step");
            Assert.AreNotEqual(0,Game.Progression.CourtTraces & 1);
            Assert.IsFalse((bool)CallWorldInteraction("PortalTraceContext",trace,below,layout));
            Assert.IsFalse((bool)WorldRuntimeField("_storageFault"));
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Issue878FirstCourtLanternShowsBothLinesAndLeavesRestReachable()
        {
            var viewport = ArenaRuntime.HudScreenOverride;
            bool language = UiText.English;
            try
            {
                ArenaRuntime.HudScreenOverride = new Vector2(1280, 800);
                EnterFirstCourtWounded();
                _runtime.enabled = true;
                const BindingFlags statics = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
                object Call(string method, params object[] args) =>
                    typeof(ArenaRuntime).GetMethod(method, statics).Invoke(null, args);
                foreach (bool english in new[] { false, true })
                {
                    UiText.SetEnglish(english, false);
                    yield return null;
                    yield return null;
                    var layout = (ArenaHudLayout)CallWorldInteraction("CurrentHudLayout");
                    var skin = (GUISkin)WorldRuntimeField("_ashenSkin");
                    Assert.IsNotNull(skin);
                    Assert.IsTrue(Game.NearCheckpointLantern);
                    var upgrade = (Rect)Call("LanternUpgradeRect", layout);
                    var rest = (Rect)Call("LanternRestRect", layout);
                    var crafting = Game.Progression.Crafting;
                    var missing = (string)Call("FlaskUpgradeMissingText", crafting);
                    Assert.IsNotEmpty(missing, "Start with insufficient materials for the next flask level");
                    var cost = (string)Call("FlaskUpgradeCostText", crafting.FlaskLevel);
                    foreach (string hint in new[] { "", " (U)" })
                    {
                        var caption = UiText.T(HealingFlask.UpgradeLabel) + hint + ": " + cost + "\n" + UiText.T("Es fehlt:") + " " + missing;
                        float needed = skin.box.CalcHeight(new GUIContent(caption), upgrade.width);
                        TestContext.WriteLine($"Lantern text {needed}, rectangle {upgrade.height}");
                        Assert.LessOrEqual(needed, upgrade.height + .5f, caption);
                    }
                    Assert.IsTrue(rest.height >= 40 && upgrade.height >= 40);
                    Assert.IsFalse(upgrade.Overlaps(rest) || upgrade.Overlaps(layout.QuestTrackerRect));
                    Assert.IsTrue(upgrade.yMin >= 0 && upgrade.xMax <= layout.Width && rest.yMax <= layout.Height);
                    int count = Enumerable.Range(0, 3).Count(i => (bool)Call("FlaskRecipeOffered", crafting, i));
                    for (int i = 0; i < count; ++i)
                        Assert.IsFalse(upgrade.Overlaps((Rect)Call("LanternRecipeRect", layout, i, count)));
                }
            }
            finally
            {
                ArenaRuntime.HudScreenOverride = viewport;
                UiText.SetEnglish(language, false);
            }
        }


        [UnityTest, Timeout(300000)]
        public IEnumerator Issue878LanternWidthsCoverBothLanguagesAndEveryFlaskTier()
        {
            bool language = UiText.English;
            try
            {
                EnterFirstCourtWounded();
                _runtime.enabled = true;
                yield return null;
                yield return null;
                var skin = (GUISkin)WorldRuntimeField("_ashenSkin");
                Assert.IsNotNull(skin);
                const BindingFlags statics = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
                object Call(string method, params object[] args) =>
                    typeof(ArenaRuntime).GetMethod(method, statics).Invoke(null, args);
                Assert.IsTrue(Game.NearCheckpointLantern);
                foreach (var size in new[] {new Vector2(960,540), new Vector2(1280,800), new Vector2(2560,1600),
                    new Vector2(2400,1080), new Vector2(691,270)})
                {
                    var layout = new ArenaHudLayout(size.x, size.y, new Rect(0,0,size.x,size.y),true,true);
                    var upgrade = (Rect)Call("LanternUpgradeRect",layout);
                    var rest = (Rect)Call("LanternRestRect",layout);
                    foreach(var box in new[] {rest,upgrade})
                    {
                        Assert.GreaterOrEqual(box.height,40);
                        Assert.IsTrue(box.xMin >= 0 && box.yMin >= 0 && box.yMax <= layout.Height && box.xMax <= layout.Width);
                        Assert.IsFalse(box.Overlaps(layout.QuestTrackerRect) || box.Overlaps(layout.CameraPanelRect) ||
                            box.Overlaps(layout.MinimapRect) || box.Overlaps(layout.PickupRect) ||
                            box.Overlaps(layout.ContextActionRect) || layout.OverlapsCombatControl(box));
                        for(int menu = 0; menu < ArenaHudLayout.MenuCount; menu++)
                            Assert.IsFalse(box.Overlaps(layout.MenuButtonRect(menu)));
                        for(int count = 1; count <= 3; count++)
                            for(int i = 0; i < count; i++)
                                Assert.IsFalse(box.Overlaps((Rect)Call("LanternRecipeRect",layout,i,count)));
                        Assert.IsTrue((bool)CallWorldInteraction("BlocksActionHudCameraGesture",layout,box.center));
                    }
                    Assert.IsFalse(upgrade.Overlaps(rest));
                    foreach(bool english in new[] {false,true})
                    {
                        UiText.SetEnglish(english,false);
                        foreach(bool touch in new[] {true,false})
                        {
                            var verb = UiText.T(touch ? "An der Glockenlaterne rasten" : "An der Glockenlaterne rasten (E)");
                            Assert.LessOrEqual(skin.button.CalcHeight(new GUIContent(verb),rest.width),rest.height+.5f,verb);
                            for(int i=0;i<HealingFlask.MaxLevel;i++)
                            {
                                string cost=(string)Call("FlaskUpgradeCostText",i);
                                string label=UiText.T(HealingFlask.UpgradeLabel)+(touch ? "" : " (U)")+": "+cost;
                                string full=label+"\n"+UiText.T("Es fehlt:")+" "+cost;
                                TestContext.WriteLine($"Lantern upgrade {size} tier {i} {english} {touch} need={skin.box.CalcHeight(new GUIContent(full),upgrade.width)}");
                                Assert.LessOrEqual(skin.box.CalcHeight(new GUIContent(full),upgrade.width),upgrade.height+.5f,full);
                                Assert.LessOrEqual(skin.button.CalcHeight(new GUIContent(label),upgrade.width),upgrade.height+.5f,label);
                            }
                        }
                    }
                }
            }
            finally { UiText.SetEnglish(language, false); }
        }
    }
}
#endif
