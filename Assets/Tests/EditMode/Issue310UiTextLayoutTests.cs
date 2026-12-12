using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;

namespace AreArpg.EditMode.Tests
{
    [Category("Issue310")]
    public sealed class Issue310UiTextLayoutTests
    {
        private const string LongQuestDescription =
            "Kehre ins Dorf zurueck: Mara informieren, Ilyan schuetzen oder Maras Fehlbestand aus eigenem Proviant ersetzen.";

        [TestCase(1216f, 720f)]
        [TestCase(1920f, 1080f)]
        [TestCase(2400f, 1080f)]
        public void QuestDescriptionWrapsInsideTrackerAtRequiredResolutions(float width, float height)
        {
            var layout = new ArenaHudLayout(width, height, new Rect(0f, 0f, width, height));
            Rect tracker = layout.QuestTrackerRect;
            // BuildQuestTracker reserves the journal button at EntryAct >= 2; Message starts below Objective.
            var messageRect = new Rect(12f, 41f, tracker.width - 128f + 14f, 16f);
            var settings = new TextGenerationSettings
            {
                generationExtents = messageRect.size,
                font = AshenUiTheme.Font,
                fontSize = 11,
                fontStyle = FontStyle.Normal,
                lineSpacing = 1f,
                scaleFactor = 1f,
                textAnchor = TextAnchor.UpperLeft,
                horizontalOverflow = HorizontalWrapMode.Overflow,
                verticalOverflow = VerticalWrapMode.Truncate,
                richText = true,
                updateBounds = true
            };
            var generator = new TextGenerator();
            Assert.IsTrue(generator.Populate(LongQuestDescription, settings));
            Assert.Greater(generator.characterCountVisible, 0);

            float rightmostVisibleCharacter = 0f;
            var characters = generator.characters;
            int visible = Mathf.Min(generator.characterCountVisible, characters.Count);
            for (int i = 0; i < visible; i++)
                rightmostVisibleCharacter = Mathf.Max(rightmostVisibleCharacter,
                    characters[i].cursorPos.x + characters[i].charWidth);

            Assert.That(rightmostVisibleCharacter, Is.LessThanOrEqualTo(messageRect.width + 0.5f),
                width + "x" + height + ": visible quest characters must wrap inside the tracker text rectangle");
            Assert.That(messageRect.xMin, Is.GreaterThanOrEqualTo(0f));
            Assert.That(messageRect.xMax, Is.LessThanOrEqualTo(tracker.width));
            Assert.That(messageRect.yMax, Is.LessThanOrEqualTo(tracker.height));
        }
    }
}
