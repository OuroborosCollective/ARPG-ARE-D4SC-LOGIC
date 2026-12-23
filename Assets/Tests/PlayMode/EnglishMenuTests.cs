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

        [UnityTest]
        public IEnumerator LiveSubtitleAndArrivalMessageSwitchWithoutReplayingTheEvent()
        {
            _runtime.enabled = false;
            var atmosphere = (AshenAtmosphere)WorldRuntimeField("_atmosphere");
            bool wasEnglish = UiText.English;
            try
            {
                UiText.SetEnglish(false, false);
                atmosphere.AcceptedSpeech(new AreArpg.Core.SocialResult { Accepted = true, SpeakerId = 1,
                    Speech = AreArpg.Core.SpeechLine.ThankHelp });
                Assert.AreEqual("Mara: Deinen Beistand vergesse ich nicht. Danke.", atmosphere.Subtitle);
                int speaker = atmosphere.SpeakerId;
                UiText.SetEnglish(true, false);
                Assert.AreEqual("Mara: I will not forget your aid. Thank you.", atmosphere.Subtitle);
                Assert.AreEqual(speaker, atmosphere.SpeakerId);
                UiText.SetEnglish(false, false);
                Assert.AreEqual("Mara: Deinen Beistand vergesse ich nicht. Danke.", atmosphere.Subtitle);
                UiText.SetEnglish(true, false);
                var set = typeof(ArenaRuntime).GetMethod("SetMessage", Flags);
                var display = typeof(ArenaRuntime).GetProperty("MessageForDisplay", Flags);
                set.Invoke(_runtime, new object[] { (System.Func<string>)(() => string.Format(
                    UiText.T("Du betrittst {0}. Der Weg fuehrt tiefer."), UiText.English ? "Ember Rift" : "Glutriss")) });
                StringAssert.Contains("Ember Rift", (string)display.GetValue(_runtime));
                UiText.SetEnglish(false, false);
                Assert.AreEqual("Du betrittst Glutriss. Der Weg fuehrt tiefer.", (string)display.GetValue(_runtime));
                yield return null;
            }
            finally { UiText.SetEnglish(wasEnglish, false); }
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
            var savedScreen = ArenaRuntime.HudScreenOverride;
            try
            {
                ArrangeCryptKill();
                CollectCryptLoot();
                MoveStory(0, 24000);
                TravelStory();
                Assert.IsTrue(Game.IsVillage);
                string save = Game.Progression.SaveString();
                ulong hash = Game.ComputeWorldHash();
                foreach (var viewport in new Vector2?[] { savedScreen, new Vector2(640f, 480f) })
                foreach (bool english in new[] { true, false })
                {
                    ArenaRuntime.HudScreenOverride = viewport;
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

                    // A tall viewport can fit the 24-line report. Also force genuine overflow.
                    int overflowLines = Mathf.Max(64, Mathf.CeilToInt(layout.Height / 10f) + 4);
                    foreach (int lines in new[] { 24, overflowLines })
                    {
                        string report = string.Join("\n", Enumerable.Repeat(hint, lines));
                        if (lines == overflowLines)
                            report += "\n" + UiText.T("Unter der Beute: ") +
                                AreArpg.Core.RegionalRelics.Name(AreArpg.Core.RegionalRelic.A_Schulterplatten) +
                                UiText.T("! Anlegen kannst du es in der Tasche.");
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
                            CheckScrollableEnd(details, FindButton("Journal"));
                            scroll.verticalNormalizedPosition = 0f;
                            Canvas.ForceUpdateCanvases();
                        }
                        else
                        {
                            var journal = FindButton("Journal");
                            var button = (RectTransform)journal.transform;
                            Assert.Greater(details.rectTransform.TransformPoint(details.rectTransform.rect.min).y,
                                button.TransformPoint(button.rect.max).y, "Keep every line above the journal button");
                            Assert.IsTrue(journal.IsInteractable());
                        }
                        var end = view.InverseTransformPoint(details.rectTransform.TransformPoint(details.rectTransform.rect.min));
                        Assert.That(end.y, Is.InRange(view.rect.yMin - 1f, view.rect.yMax));
                        Assert.GreaterOrEqual(details.cachedTextGenerator.lineCount, lines + 1, "The journal must render the full report");
                        Assert.AreEqual(details.text.Length, details.cachedTextGenerator.characterCountVisible);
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
                ArenaRuntime.HudScreenOverride = savedScreen;
                UiText.SetEnglish(originalLanguage, false);
                _runtime.CloseMenu();
            }
        }

        // Actual uGUI geometry and font metrics on simulated viewports, not hardware tests.
        private static readonly Vector2[] LayoutScreens =
        {
            new Vector2(1340, 800), new Vector2(2560, 1600), // Tab A9, Idea Tab 11
            new Vector2(854, 480), new Vector2(640, 360), new Vector2(1280, 720), new Vector2(800, 432)
        };

        private static void CheckLayoutText(Text label)
        {
            var box = label.rectTransform.rect;
            var generator = label.cachedTextGenerator;
            Assert.IsTrue(label.isActiveAndEnabled, label.name);
            Assert.Greater(generator.vertexCount, 0, label.name);
            float tolerance = 1.5f / label.pixelsPerUnit;
            foreach (var vertex in generator.verts)
            {
                var point = vertex.position / label.pixelsPerUnit;
                Assert.That(point.x, Is.InRange(box.xMin - tolerance, box.xMax + tolerance), label.name + " width");
                Assert.That(point.y, Is.InRange(box.yMin - tolerance, box.yMax + tolerance), label.name + " height");
            }
            Assert.AreEqual(HorizontalWrapMode.Wrap, label.horizontalOverflow, label.name);
            if (!label.resizeTextForBestFit)
                Assert.LessOrEqual(label.preferredHeight, box.height + tolerance, label.name + " clipped");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator LocalizedLayoutKeepsCluesClearOfJournalAndCamp()
        {
            _runtime.enabled = false;
            var original = ArenaRuntime.HudScreenOverride;
            bool language = UiText.English;
            try
            {
                ArrangeCryptKill();
                CollectCryptLoot();
                MoveStory(0, 24000);
                typeof(ArenaRuntime).GetMethod("AdvanceCrypt", Flags).Invoke(_runtime, null);
                Assert.IsTrue(Game.InCourt);
                for (int stage = 0; stage < 2; stage++)
                {
                    if (stage == 1)
                    {
                        CrossCourt();
                        if (Game.ArrivalScenePending) Assert.IsTrue(Game.CompleteArrivalScene());
                        Assert.IsTrue(Game.IsVillage);
                    }
                    string save = Game.Progression.SaveString();
                    ulong hash = Game.ComputeWorldHash();
                    foreach (var screen in LayoutScreens)
                    foreach (bool english in new[] { true, false })
                    {
                        ArenaRuntime.HudScreenOverride = screen;
                        UiText.SetEnglish(english, false);
                        string hint = UiText.T("Alte Mühle: Erst den Verband am Wegzeichen untersuchen.");
                        if (english) StringAssert.EndsWith("waymark.", hint);
                        typeof(ArenaRuntime).GetField("_message", Flags).SetValue(_runtime, hint);
                        CallWorldInteraction("UpdateHud");
                        yield return null;
                        Canvas.ForceUpdateCanvases();
                        var line = (Text)WorldRuntimeField("_hudMessage");
                        var task = (Text)WorldRuntimeField("_hudObjective");
                        var layout = new ArenaHudLayout(screen.x, screen.y, new Rect(Vector2.zero, screen));
                        var frame = layout.QuestTrackerRect;
                        float journal = ArenaRuntime.HungerToggleRect(layout).xMin - frame.x;
                        Debug.Log($"Tracker {screen} english={english} court={Game.InCourt} " +
                            $"objective={task.cachedTextGenerator.characterCountVisible}/{task.text.Length} " +
                            $"lines={line.cachedTextGenerator.lineCount} visible={line.cachedTextGenerator.characterCountVisible}/{hint.Length}");
                        Assert.AreEqual(hint, line.text);
                        CheckLayoutText(line);
                        CheckLayoutText(task);
                        Assert.AreEqual(task.text.Length, task.cachedTextGenerator.characterCountVisible, task.text);
                        Assert.GreaterOrEqual(line.cachedTextGenerator.lineCount, 2);
                        Assert.GreaterOrEqual(task.resizeTextMinSize, 11);
                        Assert.GreaterOrEqual(line.fontSize, 11);
                        Assert.AreEqual(hint.Length, line.cachedTextGenerator.characterCountVisible);
                        foreach (var label in new[] { task, line })
                        {
                            var rt = label.rectTransform;
                            Assert.LessOrEqual(rt.anchoredPosition.x + rt.rect.width, journal - 3f);
                            Assert.LessOrEqual(-rt.anchoredPosition.y + rt.rect.height, frame.height);
                            Assert.IsFalse(label.raycastTarget);
                        }
                        Assert.LessOrEqual(-task.rectTransform.anchoredPosition.y + task.rectTransform.rect.height,
                            -line.rectTransform.anchoredPosition.y);
                        if (Game.CampPanelVisible)
                        {
                            var camp = (Text)WorldRuntimeField("_hudCampState");
                            var donate = (Text)WorldRuntimeField("_hudDonateLabel");
                            var stock = (Text)WorldRuntimeField("_hudCampStock");
                            if (english)
                            {
                                StringAssert.StartsWith("2 rations missing.", camp.text);
                                StringAssert.EndsWith("GIVE MARA A RATION", donate.text);
                                Assert.AreEqual("GIVE MARA A RATION", UiText.T(ArenaRuntime.DonationButtonLabel(true)));
                            }
                            else
                            {
                                Assert.AreEqual(Game.CampSideTask, camp.text);
                                StringAssert.EndsWith("RATION AN MARA", donate.text);
                            }
                            CheckLayoutText(donate);
                            CheckLayoutText(stock);
                            CheckLayoutText(camp);
                            Assert.AreEqual(camp.text.Length, camp.cachedTextGenerator.characterCountVisible);
                            Assert.GreaterOrEqual(layout.TakeRationRect.xMin - layout.DonationRect.xMax, 16f);
                            Assert.GreaterOrEqual(layout.DonationRect.height, 40f);
                            Assert.GreaterOrEqual(layout.TakeRationRect.height, 40f);
                        }
                        Assert.IsFalse(frame.Overlaps(layout.CampPanelRect));
                        Assert.IsFalse(frame.Overlaps(layout.StatusPanelRect));
                    }
                    Assert.AreEqual(save, Game.Progression.SaveString());
                    Assert.AreEqual(hash, Game.ComputeWorldHash());
                }
            }
            finally
            {
                UiText.SetEnglish(language, false);
                ArenaRuntime.HudScreenOverride = original;
            }
        }

        private static void CheckScrollableEnd(Text details, Button footer)
        {
            var scroll = details.GetComponentInParent<ScrollRect>();
            Assert.IsNotNull(scroll, "All lines must remain reachable");
            Assert.IsNotNull(scroll.viewport.GetComponent<RectMask2D>());
            Assert.IsTrue(scroll.viewport.GetComponent<Image>().raycastTarget);
            Assert.IsTrue(scroll.vertical);
            Assert.IsFalse(scroll.horizontal);
            Assert.Greater(scroll.content.rect.height, scroll.viewport.rect.height);
            Assert.AreEqual(1f, scroll.verticalNormalizedPosition, 0.01f);
            var button = (RectTransform)footer.transform;
            Assert.IsTrue(footer.IsInteractable());
            Assert.GreaterOrEqual(button.rect.height, 40f);
            Assert.Greater(scroll.viewport.TransformPoint(scroll.viewport.rect.min).y,
                button.TransformPoint(button.rect.max).y, "Keep the button outside the scroll area");
            var wheel = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
            {
                scrollDelta = new Vector2(0f, -100f)
            };
            scroll.OnScroll(wheel);
            Assert.AreEqual(0f, scroll.verticalNormalizedPosition, 0.01f);
            Canvas.ForceUpdateCanvases();
            var end = scroll.viewport.InverseTransformPoint(details.rectTransform.TransformPoint(details.rectTransform.rect.min));
            Assert.That(end.y, Is.InRange(scroll.viewport.rect.yMin - 1f, scroll.viewport.rect.yMax));
            CheckLayoutText(details);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator LocalizedLayoutScrollsFullQuestAndCreditsAboveButtons()
        {
            _runtime.enabled = false;
            var original = ArenaRuntime.HudScreenOverride;
            bool language = UiText.English;
            var credits = typeof(ArenaRuntime).GetField("_audioCredits", Flags);
            var savedCredits = credits.GetValue(_runtime);
            var longCredits = new TextAsset(string.Join("\n", Enumerable.Repeat("Voice · Musik · Märchen", 60)));
            try
            {
                ArrangeCryptKill();
                CollectCryptLoot();
                MoveStory(0, 24000);
                TravelStory();
                Assert.IsTrue(Game.IsVillage);
                credits.SetValue(_runtime, longCredits);
                string save = Game.Progression.SaveString();
                ulong hash = Game.ComputeWorldHash();
                foreach (var screen in LayoutScreens)
                foreach (bool english in new[] { true, false })
                {
                    ArenaRuntime.HudScreenOverride = screen;
                    UiText.SetEnglish(english, false);
                    string hint = UiText.T("Alte Mühle: Erst den Verband am Wegzeichen untersuchen.");
                    string report = string.Join("\n", Enumerable.Repeat(hint, 32)) + "\n" + new string('W', 95);
                    typeof(ArenaRuntime).GetField("_message", Flags).SetValue(_runtime, report);
                    _runtime.OpenMenu(ArenaRuntime.MenuQuests);
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    var details = MenuText("Where");
                    StringAssert.EndsWith(report, details.text);
                    CheckScrollableEnd(details, FindButton("Journal"));
                    var entries = _runtime.GetComponentsInChildren<Text>().Where(t => t.name == "Entry").ToArray();
                    Assert.AreEqual(ArenaRuntime.QuestMilestones(Game.Progression).Count, entries.Length);
                    foreach (var entry in entries) CheckLayoutText(entry);
                    var last = entries.Last().rectTransform;
                    var chronicle = (RectTransform)FindButton("Chronicle").transform;
                    Assert.Greater(last.TransformPoint(last.rect.min).y, chronicle.TransformPoint(chronicle.rect.max).y);
                    for (int i = 0; i < ArenaRuntime.MenuTitles.Length; i++)
                        CheckLayoutText(FindButton("Tab" + i).GetComponentInChildren<Text>());
                    FindButton("Tab" + ArenaRuntime.MenuSettings).onClick.Invoke();
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    CheckLayoutText(MenuText("Help"));
                    FindButton("Credits").onClick.Invoke();
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    Assert.AreEqual(longCredits.text, MenuText("Credits").text);
                    CheckScrollableEnd(MenuText("Credits"), FindButton("Back"));
                    FindButton("Back").onClick.Invoke();
                    yield return null;
                    Assert.IsTrue(FindButton("Language").IsInteractable());
                    FindButton("Close").onClick.Invoke();
                    yield return null;
                    Assert.IsFalse(_runtime.MenuOpen);
                }
                Assert.AreEqual(save, Game.Progression.SaveString());
                Assert.AreEqual(hash, Game.ComputeWorldHash());
            }
            finally
            {
                _runtime.CloseMenu();
                credits.SetValue(_runtime, savedCredits);
                Object.Destroy(longCredits);
                UiText.SetEnglish(language, false);
                ArenaRuntime.HudScreenOverride = original;
            }
        }

        // A best-fit label can still drop whole lines. Compare each actual mesh with the same
        // text laid out at the same width and minimum allowed font size, without a height limit.
        [UnityTest, Timeout(600000)]
        public IEnumerator LocalizedLayoutKeepsAllSevenMenuTabsReadable()
        {
            _runtime.enabled = false;
            var original = ArenaRuntime.HudScreenOverride;
            bool language = UiText.English;
            try
            {
                foreach (var screen in LayoutScreens)
                foreach (bool english in new[] { true, false })
                {
                    ArenaRuntime.HudScreenOverride = screen;
                    UiText.SetEnglish(english, false);
                    for (int tab = 0; tab < ArenaRuntime.MenuTitles.Length; tab++)
                    {
                        _runtime.OpenMenu(tab);
                        yield return null;
                        Canvas.ForceUpdateCanvases();
                        var root = (RectTransform)WorldRuntimeField("_menuRoot");
                        foreach (var label in root.GetComponentsInChildren<Text>())
                        {
                            if (string.IsNullOrWhiteSpace(label.text)) continue;
                            var spec = label.GetGenerationSettings(label.rectTransform.rect.size);
                            spec.verticalOverflow = VerticalWrapMode.Overflow;
                            spec.resizeTextForBestFit = false;
                            if (label.resizeTextForBestFit) spec.fontSize = label.resizeTextMinSize;
                            using (var full = new TextGenerator())
                            {
                                Assert.IsTrue(full.Populate(label.text, spec), label.name);
                                Assert.AreEqual(full.characterCountVisible, label.cachedTextGenerator.characterCountVisible,
                                    $"{screen} English={english} tab={tab} {label.name}: {label.text}");
                            }
                        }
                    }
                }
            }
            finally
            {
                _runtime.CloseMenu();
                UiText.SetEnglish(language, false);
                ArenaRuntime.HudScreenOverride = original;
            }
        }

        private static string ButtonText(Button button) => button.GetComponentInChildren<Text>(true).text;

        private bool HasText(string text) => _runtime.GetComponentsInChildren<Text>(true).Any(t => t.text == text);
    }
}
