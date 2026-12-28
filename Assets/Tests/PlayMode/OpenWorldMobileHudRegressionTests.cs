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
    }
}
#endif
