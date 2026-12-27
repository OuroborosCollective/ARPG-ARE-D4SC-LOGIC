using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest, Timeout(360000)]
        public IEnumerator QuestTrackerFollowsAcceptedStoryAndReplacesThePreviousDot()
        {
            _runtime.enabled = false;
            ArrangeCryptKill();
            CollectCryptLoot();
            MoveStory(0, 24000);
            TravelStory();

            void Verify(string de, string en, long? x = null, long? z = null)
            {
                var before = Game.Progression.SaveString();
                typeof(ArenaRuntime).GetMethod("UpdateHud", Flags).Invoke(_runtime, null);
                Canvas.ForceUpdateCanvases();
                var label = (Text)typeof(ArenaRuntime).GetField("_hudObjective", Flags).GetValue(_runtime);
                Assert.IsTrue(label.isActiveAndEnabled);
                Assert.IsTrue(label.text.Contains(de) || label.text.Contains(en), label.text);
                Assert.AreEqual(label.text, (string)typeof(ArenaRuntime).GetMethod("PresentedTrackerObjective", Flags).Invoke(_runtime, null));
                var pool = (List<Image>)typeof(ArenaRuntime).GetField("_hudDots", Flags).GetValue(_runtime);
                var markers = pool.Where(i => i.isActiveAndEnabled && i.color == new Color(.32f, 1f, .52f)).ToArray();
                Assert.AreEqual(x.HasValue ? 1 : 0, markers.Length, "Locked or obsolete targets must disappear");
                if (x.HasValue)
                {
                    Vector2 delta = new Vector2(x.Value - Game.PlayerXmm, z.Value - Game.PlayerZmm);
                    Vector2 expected = Vector2.ClampMagnitude(delta * .0036f, 70f);
                    Assert.Less(Vector2.Distance(expected, markers[0].rectTransform.anchoredPosition), .001f);
                    var north = (RectTransform)typeof(ArenaRuntime).GetField("_hudNorth", Flags).GetValue(_runtime);
                    var group = markers[0].rectTransform.parent;
                    Assert.Less(Vector2.Angle(north.anchoredPosition, group.localRotation * Vector3.up), .05f);
                }
                Assert.AreEqual(before, Game.Progression.SaveString(), "Reading HUD must preserve the checkpoint");
            }
            Verify("Keine aktive", "No active");
            var ilyan = Game.Npcs.Find(n => n.Id == 0);
            ilyan.Xmm = Game.PlayerXmm + 1000;
            ilyan.Zmm = Game.PlayerZmm;
            yield return StoryAction(HungerAction.HearIlyan);
            Verify("Aschestraße", "Ash Road", 0, 24000);
            MoveStory(0, 24000);
            TravelStory();
            Verify("Wegzeichen", "waymark", 2350, -2000);
            MoveStory(0, -2000);
            Verify("Wegzeichen", "waymark", 2350, -2000);
            yield return StoryAction(HungerAction.InspectTrail);
            Verify("Mühle", "mill", 0, 24000);
            MoveStory(0, 24000);
            TravelStory();
            Verify("Verbandszeug", "medical supplies", -4000, -2000);
            MoveStory(0, -2000); MoveStory(-4000, -2000);
            yield return StoryAction(HungerAction.InspectShelter);
            Verify("Dorf", "village", 0, -24000);
        }
    }
}
