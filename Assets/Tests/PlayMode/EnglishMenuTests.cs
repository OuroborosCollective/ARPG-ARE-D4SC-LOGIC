using System.Collections;
using System.Linq;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        /// <summary>
        /// Owner decision 2026-12-17 (a tester asked for English): the options switch menus, buttons, hints and the HUD to
        /// English and back. Proper names stay German, and the language never touches the save or the world.
        /// </summary>
        [UnityTest]
        public IEnumerator TheOptionsSwitchMenusButtonsAndTheHudToEnglishAndBack()
        {
            _runtime.enabled = false;
            var updateHud = typeof(ArenaRuntime).GetMethod("UpdateHud", Flags);
            try
            {
                Assert.IsFalse(UiText.English, "The editor and the tests start German");
                string save = Game.Progression.SaveString();
                ulong hash = Game.ComputeWorldHash();
                updateHud.Invoke(_runtime, null);
                Assert.IsTrue(HasText("HELD"), "The German HUD shows HELD");

                _runtime.OpenMenu(ArenaRuntime.MenuSettings);
                yield return null;
                var language = FindButton("Language");
                Assert.GreaterOrEqual(((RectTransform)language.transform).rect.height, 40f, "A full-size touch target");
                StringAssert.Contains("DEUTSCH", ButtonText(language));
                Assert.AreEqual("OPTIONEN", ButtonText(FindButton("Tab" + ArenaRuntime.MenuSettings)));

                language.onClick.Invoke();
                yield return null;
                Assert.IsTrue(UiText.English);
                StringAssert.Contains("ENGLISH", ButtonText(FindButton("Language")));
                Assert.AreEqual("OPTIONS", ButtonText(FindButton("Tab" + ArenaRuntime.MenuSettings)));
                Assert.AreEqual("CAMERA BEHIND THE HERO", ButtonText(FindButton("CameraAuto")));
                StringAssert.Contains(Application.isMobilePlatform ? "Drag bottom left: move" : "WASD: move", MenuText("Help").text);
                _runtime.OpenMenu(ArenaRuntime.MenuInventory);
                yield return null;
                Assert.AreEqual("BAG", ButtonText(FindButton("Tab" + ArenaRuntime.MenuInventory)));
                _runtime.CloseMenu();
                updateHud.Invoke(_runtime, null);
                yield return null; // the replaced German HUD is destroyed at the end of the frame
                Assert.IsTrue(HasText("HERO"), "The HUD rebuilds in English");
                Assert.IsFalse(HasText("HELD"), "No German HUD label is left behind");
                Assert.AreEqual("Hunter", UiText.T("Jäger"));
                Assert.AreEqual("Back in Aschengrenze.", UiText.T("Zurück in Aschengrenze."), "Proper names stay German");
                Assert.AreEqual(save, Game.Progression.SaveString(), "The language never writes the save");
                Assert.AreEqual(hash, Game.ComputeWorldHash(), "The language never changes the world");

                _runtime.OpenMenu(ArenaRuntime.MenuSettings);
                yield return null;
                FindButton("Language").onClick.Invoke();
                yield return null;
                Assert.IsFalse(UiText.English);
                Assert.AreEqual("OPTIONEN", ButtonText(FindButton("Tab" + ArenaRuntime.MenuSettings)));
                _runtime.CloseMenu();
                updateHud.Invoke(_runtime, null);
                yield return null;
                Assert.IsTrue(HasText("HELD"), "Back to German");
                Assert.IsFalse(HasText("HERO"));
            }
            finally
            {
                UiText.SetEnglish(false, false);
            }
        }

        // Verify generated glyph positions, including spaces around the journal button, not just label anchors.
        private static void CheckQuestGlyphs(Text label)
        {
            var generator = label.cachedTextGenerator;
            var bounds = label.rectTransform.rect;
            var vertices = generator.verts;
            Assert.Greater(vertices.Count, 0, label.name);
            float left = float.MaxValue;
            float right = float.MinValue;
            float bottom = float.MaxValue;
            foreach (var vertex in vertices)
            {
                var point = vertex.position / label.pixelsPerUnit;
                left = Mathf.Min(left, point.x);
                right = Mathf.Max(right, point.x);
                bottom = Mathf.Min(bottom, point.y);
            }
            Debug.Log($"QuestLayout english={UiText.English} {label.name} box={bounds.width}x{bounds.height} left={left} right={right} bottom={bottom} lines={generator.lineCount}");
            Assert.GreaterOrEqual(left, bounds.xMin - 1f, label.name + " runs past its left edge");
            Assert.LessOrEqual(right, bounds.xMax + 1f, label.name + " runs past its right edge");
            Assert.GreaterOrEqual(bottom, bounds.yMin - 1f, label.name + " runs past its bottom edge");
            Assert.AreEqual(HorizontalWrapMode.Wrap, label.horizontalOverflow);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator QuestLayoutKeepsEnglishAndGermanInsideTrackerAndJournal()
        {
            _runtime.enabled = false;
            var message = typeof(ArenaRuntime).GetField("_message", Flags);
            bool originalLanguage = UiText.English;
            try
            {
                ArrangeCryptKill();
                CollectCryptLoot();
                MoveStory(0, 24000);
                TravelStory();
                Assert.IsTrue(Game.IsVillage);
                string save = Game.Progression.SaveString();
                ulong hash = Game.ComputeWorldHash();
                foreach (bool english in new[] { true, false })
                {
                    UiText.SetEnglish(english, false);
                    string hint = UiText.T("Alte Mühle: Erst den Verband am Wegzeichen untersuchen.");
                    message.SetValue(_runtime, hint);
                    CallWorldInteraction("UpdateHud");
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    var line = (Text)WorldRuntimeField("_hudMessage");
                    var objective = (Text)WorldRuntimeField("_hudObjective");
                    Assert.IsTrue(line.gameObject.activeInHierarchy);
                    Assert.AreEqual(hint, line.text);
                    if (english) StringAssert.Contains("waymark", hint);
                    CheckQuestGlyphs(line);
                    CheckQuestGlyphs(objective);
                    Assert.GreaterOrEqual(objective.cachedTextGenerator.characterCountVisible, objective.text.Length - 1,
                        "The objective must fit even when the runner wraps it onto three lines");
                    var layout = (ArenaHudLayout)CallWorldInteraction("CurrentHudLayout");
                    Assert.IsFalse(layout.QuestTrackerRect.Overlaps(layout.CampPanelRect));
                    Assert.IsFalse(layout.DonationRect.Overlaps(layout.TakeRationRect));
                    Assert.LessOrEqual(-line.rectTransform.anchoredPosition.y + line.rectTransform.rect.height, layout.QuestTrackerRect.height);
                    Assert.GreaterOrEqual(line.cachedTextGenerator.lineCount, 2, "The clue needs a second line beside the journal");
                    Assert.GreaterOrEqual(line.cachedTextGenerator.characterCountVisible, hint.Length - 1, "The final word must be visible");
                    var frame = (RectTransform)line.transform.parent;
                    Assert.LessOrEqual(line.rectTransform.anchoredPosition.x + line.rectTransform.rect.width, frame.rect.width - 98f);
                    Assert.LessOrEqual(-objective.rectTransform.anchoredPosition.y + objective.rectTransform.rect.height, -line.rectTransform.anchoredPosition.y);

                    int overflowLines = Mathf.Max(64, Mathf.CeilToInt(layout.Height / 10f) + 4);
                    foreach (int lines in new[] { 24, overflowLines })
                    {
                        string report = string.Join("\n", Enumerable.Repeat(hint, lines));
                        message.SetValue(_runtime, report);
                        _runtime.OpenMenu(ArenaRuntime.MenuQuests);
                        yield return null;
                        Canvas.ForceUpdateCanvases();
                        var details = MenuText("Where");
                        StringAssert.EndsWith(report, details.text);
                        var scroll = details.GetComponentInParent<ScrollRect>();
                        var view = (RectTransform)details.transform.parent.parent;
                        Assert.AreEqual("QuestViewport", view.name);
                        if (lines == overflowLines || details.rectTransform.rect.height - details.rectTransform.anchoredPosition.y > view.rect.height)
                            Assert.IsNotNull(scroll, "All lines must remain reachable");
                        if (scroll != null)
                        {
                            Assert.AreSame(view, scroll.viewport);
                            Assert.IsNotNull(scroll.viewport.GetComponent<RectMask2D>());
                            Assert.Greater(scroll.content.rect.height, scroll.viewport.rect.height);
                            scroll.verticalNormalizedPosition = 0f;
                            Canvas.ForceUpdateCanvases();
                        }
                        var end = view.InverseTransformPoint(details.rectTransform.TransformPoint(details.rectTransform.rect.min));
                        Assert.That(end.y, Is.InRange(view.rect.yMin - 1f, view.rect.yMax));
                        Assert.GreaterOrEqual(details.cachedTextGenerator.lineCount, lines + 1, "The journal must render the full report");
                        CheckQuestGlyphs(details);
                        var entries = _runtime.GetComponentsInChildren<Text>().Where(t => t.name == "Entry" && t.transform.parent.name == "Log").ToArray();
                        Assert.AreEqual(ArenaRuntime.QuestMilestones(Game.Progression).Count, entries.Length);
                        foreach (var entry in entries) CheckQuestGlyphs(entry);
                        var marks = _runtime.GetComponentsInChildren<Text>().Where(t => t.name == "QuestMark" && t.transform.parent.name == "Log").ToArray();
                        Assert.AreEqual(entries.Length, marks.Length);
                        foreach (var mark in marks) CheckQuestGlyphs(mark);
                        _runtime.CloseMenu();
                        yield return null;
                        Assert.AreEqual(save, Game.Progression.SaveString());
                        Assert.AreEqual(hash, Game.ComputeWorldHash());
                    }
                }
            }
            finally
            {
                UiText.SetEnglish(originalLanguage, false);
                _runtime.CloseMenu();
            }
        }

        private static string ButtonText(Button button) => button.GetComponentInChildren<Text>(true).text;

        private bool HasText(string text) => _runtime.GetComponentsInChildren<Text>(true).Any(t => t.text == text);
    }
}
