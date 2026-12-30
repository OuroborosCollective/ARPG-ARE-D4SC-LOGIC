using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>Native Unity HUD layout checks. No gameplay state or test doubles.</summary>
    [Category("Presentation")]
    public sealed class ArenaHudLayoutTests
    {
        [Test]
        public void ExperienceBarStaysFiniteBeyondDoubleRange()
        {
            foreach (var level in new[] { System.Numerics.BigInteger.One, new System.Numerics.BigInteger(42), System.Numerics.BigInteger.Pow(10, 310) })
            {
                var p = new CharacterProgression();
                var floor = CharacterProgression.RequiredExperienceForLevel(level);
                var span = CharacterProgression.RequiredExperienceForLevel(level + 1) - floor;
                p.EarnExperience(floor + span * 3 / 4);
                Assert.IsTrue(CharacterProgression.TryLoad(p.SaveString(), out var loaded));
                float fraction = ArenaRuntime.ExperienceFraction(loaded);
                Assert.IsFalse(float.IsNaN(fraction) || float.IsInfinity(fraction));
                Assert.AreEqual(.75f, fraction, .005f);
            }
        }

        [Test]
        public void QuestChronicleReadsPersistedCoreProgressOnly()
        {
            var fresh = CharacterProgression.CreateEntryProfile();
            var milestones = ArenaRuntime.QuestMilestones(fresh);
            Assert.Greater(milestones.Count, 4);
            Assert.IsTrue(milestones.TrueForAll(m => !m.Value), "a fresh profile has completed nothing");
            Assert.AreEqual(0f, ArenaRuntime.ExperienceFraction(fresh), 1e-6f);
        }

        /// <summary>The entry action has its own visible touch target and is absent from legacy scenes.</summary>
        [Test] public void EntryRationControlIsExplicitAndDoesNotOverlapMovement()
        {
            var layout = FullView(720f, 405f);
            Fits(layout.TakeRationRect, layout, "ration theft");
            Disjoint(layout.TakeRationRect, layout.MoveRect, "theft/movement");
            Disjoint(layout.TakeRationRect, layout.DonationRect, "theft/donation");
            Assert.AreEqual(ArenaHudControl.TakeRation, layout.HitTest(layout.TakeRationRect.center, false, true, true, true, true));
            Assert.AreEqual(ArenaHudControl.None, layout.HitTest(layout.TakeRationRect.center, false, true, true, true));
        }
        /// <summary>Construct a viewport without insets for consistent geometry assertions.</summary>
        private static ArenaHudLayout FullView(float width, float height)
        {
            return new ArenaHudLayout(width, height, new Rect(0f, 0f, width, height));
        }

        /// <summary>Require a visible control to remain inside the safe viewport.</summary>
        private static void Fits(Rect rect, ArenaHudLayout layout, string name)
        {
            Assert.GreaterOrEqual(rect.xMin, 0f, name + " is left of the safe viewport");
            Assert.GreaterOrEqual(rect.yMin, 0f, name + " is above the safe viewport");
            Assert.LessOrEqual(rect.xMax, layout.Width + 0.01f, name + " exceeds viewport width");
            Assert.LessOrEqual(rect.yMax, layout.Height + 0.01f, name + " exceeds viewport height");
        }

        /// <summary>Reject overlapping interactive control rectangles.</summary>
        private static void Disjoint(Rect a, Rect b, string description)
        {
            Assert.IsFalse(a.Overlaps(b), description);
        }

        /// <summary>Check the shared layout across status, movement, NPC and skill panels.</summary>
        private static void ValidateGameView(ArenaHudLayout layout)
        {
            Fits(layout.StatusPanelRect, layout, "status");
            Fits(layout.CampPanelRect, layout, "camp");
            Fits(layout.NpcPanelRect, layout, "NPC");
            Fits(layout.DonationRect, layout, "donation");
            Fits(layout.MoveRect, layout, "movement");
            Fits(layout.PickupRect, layout, "pickup");

            Disjoint(layout.StatusPanelRect, layout.CampPanelRect, "status/camp");
            Disjoint(layout.StatusPanelRect, layout.NpcPanelRect, "status/NPC");
            Disjoint(layout.CampPanelRect, layout.NpcPanelRect, "camp/NPC");
            Disjoint(layout.MoveRect, layout.CampPanelRect, "movement/camp");
            Disjoint(layout.MoveRect, layout.PickupRect, "movement/pickup");

            // Mobile-ARPG frame: menu bar, minimap, camera, tracker, subtitle band and context action never collide.
            Rect[] fixedPanels = { layout.StatusPanelRect, layout.QuestTrackerRect, layout.CampPanelRect, layout.MinimapRect,
                layout.CameraPanelRect, layout.SubtitleBandRect, layout.ContextActionRect, layout.NpcPanelRect, layout.MoveRect,
                layout.PickupRect };
            string[] fixedNames = { "status", "quest", "camp", "minimap", "camera", "subtitles", "context", "npc", "move", "pickup" };
            for (int i = 0; i < fixedPanels.Length; i++)
            {
                Fits(fixedPanels[i], layout, fixedNames[i]);
                for (int j = 0; j < i; j++) Disjoint(fixedPanels[i], fixedPanels[j], fixedNames[i] + "/" + fixedNames[j]);
                for (int m = 0; m < ArenaHudLayout.MenuCount; m++) Disjoint(fixedPanels[i], layout.MenuButtonRect(m), fixedNames[i] + "/menu " + m);
                for (int k = 0; k < 4; k++) Disjoint(fixedPanels[i], layout.SkillRect(k), fixedNames[i] + "/skill " + k);
            }
            for (int m = 0; m < ArenaHudLayout.MenuCount; m++)
            {
                Fits(layout.MenuButtonRect(m), layout, "menu " + m);
                for (int n = 0; n < m; n++) Disjoint(layout.MenuButtonRect(m), layout.MenuButtonRect(n), "menu buttons must be disjoint");
            }
            Assert.Greater(layout.SkillRect(0).width, layout.SkillRect(1).width * 1.5f, "basic attack must be the dominant button");

            for (int i = 0; i < 3; i++)
            {
                Rect mastery = layout.MasteryRect(i);
                Fits(mastery, layout, "mastery " + i);
                Disjoint(mastery, layout.CampPanelRect, "mastery must never cover the camp");
                Disjoint(mastery, layout.NpcPanelRect, "mastery must never cover the NPC");
                for (int j = 0; j < i; j++)
                    Disjoint(mastery, layout.MasteryRect(j), "mastery controls must be disjoint");
            }

            for (int i = 0; i < 4; i++)
            {
                Rect skill = layout.SkillRect(i);
                Rect npc = layout.NpcActionRect(i);
                Fits(skill, layout, "skill " + i);
                Fits(npc, layout, "NPC action " + i);
                Disjoint(skill, layout.NpcPanelRect, "skill must never cover NPC panel");
                Disjoint(skill, layout.CampPanelRect, "skill must never cover camp");
                for (int j = 0; j < i; j++)
                {
                    Disjoint(skill, layout.SkillRect(j), "skill controls must be disjoint");
                    Disjoint(npc, layout.NpcActionRect(j), "NPC actions must be disjoint");
                }
            }

            // Combat v2 (issue #127): the outer ring stays on screen and clear of every other control.
            Rect[] ring = { layout.DodgeRect, layout.FlaskRect, layout.HealRect };
            string[] ringNames = { "dodge", "flask", "Wundschluss" };
            for (int r = 0; r < ring.Length; r++)
            {
                Fits(ring[r], layout, ringNames[r]);
                for (int i = 0; i < fixedPanels.Length; i++) Disjoint(ring[r], fixedPanels[i], ringNames[r] + "/" + fixedNames[i]);
                for (int k = 0; k < 4; k++)
                {
                    Disjoint(ring[r], layout.SkillRect(k), ringNames[r] + "/skill " + k);
                    Disjoint(ring[r], layout.NpcActionRect(k), ringNames[r] + "/NPC action " + k);
                }
                for (int m = 0; m < ArenaHudLayout.MenuCount; m++) Disjoint(ring[r], layout.MenuButtonRect(m), ringNames[r] + "/menu " + m);
                for (int q = 0; q < 3; q++)
                {
                    Disjoint(ring[r], layout.MasteryRect(q), ringNames[r] + "/mastery " + q);
                    Disjoint(ring[r], layout.CameraZoomRect(q), ringNames[r] + "/camera " + q);
                }
                for (int j = 0; j < r; j++) Disjoint(ring[r], ring[j], ringNames[r] + "/" + ringNames[j]);
            }
        }

        /// <summary>Verify scaling in a compact editor Game View.</summary>
        [Test] public void HudFitsCompactGameView_720x405()
        {
            var layout = FullView(720f, 405f);
            Assert.AreEqual(0.75f, layout.Scale, 0.0001f);
            ValidateGameView(layout);
        }

        /// <summary>Verify the baseline landscape viewport.</summary>
        [Test] public void HudFitsDesktop_960x540()
        {
            ValidateGameView(FullView(960f, 540f));
        }

        /// <summary>Verify the known tablet viewport dimensions.</summary>
        [Test] public void HudFitsTablet_1007x601()
        {
            ValidateGameView(FullView(1007f, 601f));
        }

        /// <summary>Require drawing and touch coordinates to use the same safe-area transform.</summary>
        [Test] public void SafeAreaInsetsAreAppliedToVisualsAndTouch()
        {
            var layout = new ArenaHudLayout(1007f, 601f, new Rect(23f, 16f, 964f, 573f));
            Assert.AreEqual(964f / 960f, layout.Scale, 0.0001f);
            Assert.AreEqual(960f, layout.Width, 0.01f);
            ValidateGameView(layout);
            Vector2 center = layout.SkillRect(0).center;
            Vector2 screen = layout.ToScreenTouch(center);
            Assert.IsTrue(layout.IsWithinSafeArea(screen));
            Assert.Less(Vector2.Distance(center, layout.ToGuiTouch(screen)), 0.01f);
            Assert.IsFalse(layout.IsWithinSafeArea(new Vector2(5f, 5f)));
        }

        [Test] public void InsetPhoneKeepsJournalAndCampActionsSeparated()
        {
            var layout = new ArenaHudLayout(854f, 480f, new Rect(36f, 18f, 800f, 432f));
            ValidateGameView(layout);
            var journal = ArenaRuntime.HungerToggleRect(layout);
            Assert.IsTrue(layout.QuestTrackerRect.Contains(journal.center));
            foreach (var target in new[] { journal, layout.DonationRect, layout.TakeRationRect })
            {
                Assert.IsTrue(layout.IsWithinSafeArea(layout.ToScreenTouch(target.min)));
                Assert.IsTrue(layout.IsWithinSafeArea(layout.ToScreenTouch(target.max)));
            }
            Assert.IsFalse(layout.DonationRect.Overlaps(layout.TakeRationRect));
            Assert.AreEqual(ArenaHudControl.Donate, layout.HitTest(layout.DonationRect.center, false, false, true, false, true));
            Assert.AreEqual(ArenaHudControl.TakeRation, layout.HitTest(layout.TakeRationRect.center, false, false, true, false, true));
        }

        /// <summary>Round-trip physical touch coordinates to each displayed action.</summary>
        [Test] public void TouchHitTestMatchesRenderedButton()
        {
            var layout = FullView(720f, 405f);
            ArenaHudControl[] controls =
            {
                ArenaHudControl.NpcGreet, ArenaHudControl.NpcHelp,
                ArenaHudControl.NpcAttack, ArenaHudControl.NpcRob,
                ArenaHudControl.Skill0, ArenaHudControl.Skill1,
                ArenaHudControl.Skill2, ArenaHudControl.Skill3,
                ArenaHudControl.MasteryMight, ArenaHudControl.MasteryVitality,
                ArenaHudControl.MasteryResolve, ArenaHudControl.Donate,
                ArenaHudControl.Pickup, ArenaHudControl.Move,
                ArenaHudControl.MenuCharacter, ArenaHudControl.MenuInventory,
                ArenaHudControl.MenuQuests, ArenaHudControl.MenuSettings
            };
            Rect[] rectangles =
            {
                layout.NpcActionRect(0), layout.NpcActionRect(1),
                layout.NpcActionRect(2), layout.NpcActionRect(3),
                layout.SkillRect(0), layout.SkillRect(1),
                layout.SkillRect(2), layout.SkillRect(3),
                layout.MasteryRect(0), layout.MasteryRect(1),
                layout.MasteryRect(2), layout.DonationRect,
                layout.PickupRect, layout.MoveRect,
                layout.MenuButtonRect(0), layout.MenuButtonRect(1),
                layout.MenuButtonRect(2), layout.MenuButtonRect(3)
            };
            for (int i = 0; i < controls.Length; i++)
            {
                Vector2 touched = layout.ToScreenTouch(rectangles[i].center);
                Vector2 projected = layout.ToGuiTouch(touched);
                Assert.Less(Vector2.Distance(rectangles[i].center, projected), 0.01f);
                Assert.AreEqual(controls[i], layout.HitTest(projected, false, true, true, true),
                    "Visual button and real touch must choose the same action " + controls[i]);
            }
        }

        /// <summary>Prevent gameplay controls from accepting touches after defeat.</summary>
        [Test] public void GameOverHidesGameplayActions()
        {
            var layout = FullView(720f, 405f);
            Assert.AreEqual(ArenaHudControl.None,
                layout.HitTest(layout.NpcActionRect(2).center, true, true, true, true));
            Assert.AreEqual(ArenaHudControl.None,
                layout.HitTest(layout.SkillRect(0).center, true, true, true, true));
            Assert.AreEqual(ArenaHudControl.Restart,
                layout.HitTest(layout.RestartRect.center, true, true, true, true));
            Assert.IsFalse(ArenaHudLayout.ShowGameplayControls(true));
            Assert.IsTrue(ArenaHudLayout.ShowGameplayControls(false));
        }

        [Test]
        public void Issue878LightStickKeepsOutdoorIntentUntilRelease()
        {
            var layout = FullView(960f, 540f);
            var stick = new ArenaHudTouchCapture();
            var start = layout.MoveRect.center;
            Assert.IsTrue(stick.TryMove(17, TouchPhase.Began, start, layout,
                layout.HitTest(start, false, false, false, false), out var neutral));
            Assert.AreEqual(Vector2.zero, neutral);
            var tangent = OpenWorldPilotCliffPath.Tangent(0);

            (long X, long Z) Move(float dx, float dz)
            {
                Assert.IsTrue(stick.TryMove(17, TouchPhase.Moved, start + new Vector2(dx, -dz),
                    layout, ArenaHudControl.None, out var direction));
                Assert.AreEqual(17, stick.FingerId);
                return ((long)(direction.x * 10000), (long)(direction.y * 10000));
            }

            var light = Move(1.4f, .75f);
            Assert.Less(light.X, 200L);
            Assert.Greater(light.X * light.X + light.Z * light.Z, 40000L);
            const int gateX = OpenWorldPilotCliffPath.GateXmm, gateZ = OpenWorldPilotCliffPath.GateZmm;
            Assert.IsTrue(OpenWorldPilotCliffPath.ApproachingGate(light.X, light.Z, gateX - 500, gateZ, gateX, gateZ));
            Assert.IsTrue(OpenWorldPilotBridge.WantsDeparture(light.X, light.Z));
            Assert.IsTrue(OpenWorldPilotHiddenFjordTechnicalVisit.WantsReturn(light.X, light.Z));
            var back = Move(-1.4f, -.75f);
            Assert.IsTrue(OpenWorldPilotCliffPath.WantsReturn(back.X, back.Z, tangent));
            Assert.IsTrue(OpenWorldPilotBridge.WantsWildwoodReturn(back.X, back.Z));
            var quiet = Move(-1f, -.5f);
            Assert.IsFalse(OpenWorldPilotCliffPath.WantsReturn(quiet.X, quiet.Z, tangent));
            Assert.IsFalse(OpenWorldPilotBridge.WantsWildwoodReturn(quiet.X, quiet.Z));
            var held = Move(-1.4f, -.75f);
            Assert.IsTrue(OpenWorldPilotCliffPath.WantsReturn(held.X, held.Z, tangent));
            Assert.IsFalse(stick.TryMove(17, TouchPhase.Ended, start, layout, ArenaHudControl.None, out var released));
            Assert.IsFalse(stick.IsCaptured);
            Assert.AreEqual(Vector2.zero, stick.Direction);
            Assert.AreEqual(Vector2.zero, released);
        }

        /// <summary>Retain movement ownership until the original finger ends or cancels.</summary>
        [Test] public void CapturedMoveContinuesOutsideVisibleRectUntilRelease()
        {
            ArenaHudLayout layout = FullView(960f, 540f);
            var move = new ArenaHudTouchCapture();
            Vector2 direction;
            Assert.IsTrue(move.TryMove(17, TouchPhase.Began, layout.MoveRect.center,
                layout, ArenaHudControl.Move, out direction));
            Assert.AreEqual(0f, direction.magnitude, 0.00001f,
                "A finger starting at the visual center must produce no movement.");

            Vector2 outside = new Vector2(layout.MoveRect.xMax + 85f, layout.MoveRect.center.y);
            Assert.AreEqual(ArenaHudControl.None,
                layout.HitTest(outside, false, false, false, false));
            Assert.IsTrue(move.TryMove(17, TouchPhase.Moved, outside,
                layout, ArenaHudControl.None, out direction),
                "A captured finger must keep driving movement outside MOVE.");
            Assert.AreEqual(1f, direction.x, 0.0001f,
                "Dragging outside the box must clamp to the joystick maximum.");
            Assert.AreEqual(0f, direction.y, 0.0001f);
            Assert.IsTrue(move.IsCaptured);

            Assert.IsFalse(move.TryMove(17, TouchPhase.Ended, outside,
                layout, ArenaHudControl.None, out direction));
            Assert.IsFalse(move.IsCaptured);
            Assert.IsFalse(move.TryMove(17, TouchPhase.Moved, outside,
                layout, ArenaHudControl.None, out direction),
                "Once ended, movement must not resume without a new MOVE start.");
        }

        [Test] public void MoveCaptureIgnoresSecondFingerAndCanceledTouchReleases()
        {
            ArenaHudLayout layout = FullView(1007f, 601f);
            var move = new ArenaHudTouchCapture();
            Vector2 direction;
            Assert.IsFalse(move.TryMove(14, TouchPhase.Began, layout.NpcActionRect(0).center,
                layout, ArenaHudControl.NpcGreet, out direction));
            Assert.IsFalse(move.IsCaptured);
            Assert.IsTrue(move.TryMove(4, TouchPhase.Began, layout.MoveRect.center,
                layout, ArenaHudControl.Move, out direction));
            Assert.IsFalse(move.TryMove(6, TouchPhase.Began, layout.MoveRect.center,
                layout, ArenaHudControl.Move, out direction));
            Assert.IsFalse(move.TryMove(6, TouchPhase.Moved, layout.MoveRect.center,
                layout, ArenaHudControl.None, out direction));
            Assert.IsTrue(move.TryMove(4, TouchPhase.Stationary, layout.MoveRect.center,
                layout, ArenaHudControl.None, out direction));
            Assert.IsFalse(move.TryMove(4, TouchPhase.Canceled, layout.MoveRect.center,
                layout, ArenaHudControl.None, out direction));
            Assert.IsFalse(move.IsCaptured);
            Assert.IsFalse(move.TryMove(4, TouchPhase.Stationary, layout.MoveRect.center,
                layout, ArenaHudControl.None, out direction));
        }

        /// <summary>High-density phones scale the HUD up so thumb targets keep their physical size.</summary>
        [Test] public void HudScalesUpOnModernPhonesAndTablets()
        {
            var phone = FullView(2400f, 1080f);
            Assert.AreEqual(2f, phone.Scale, 0.0001f);
            Assert.AreEqual(540f, phone.Height, 0.01f);
            Assert.GreaterOrEqual(phone.SkillRect(0).width * phone.Scale, 240f, "attack button must stay thumb-sized");
            ValidateGameView(phone);
            var tablet = FullView(2560f, 1600f);
            Assert.AreEqual(960f, tablet.Width, 0.01f);
            ValidateGameView(tablet);
            ValidateGameView(FullView(1334f, 750f));
        }

        /// <summary>The stick floats: the first contact inside MOVE is neutral, deflection is measured from it.</summary>
        [Test] public void MoveStickFloatsFromFirstContact()
        {
            var layout = FullView(960f, 540f);
            var move = new ArenaHudTouchCapture();
            Vector2 start = layout.MoveRect.position + new Vector2(30f, 40f);
            Vector2 direction;
            Assert.IsTrue(move.TryMove(3, TouchPhase.Began, start, layout, layout.HitTest(start, false, false, false, false), out direction));
            Assert.AreEqual(0f, direction.magnitude, 0.0001f, "first contact is the neutral centre");
            Assert.AreEqual(start, move.Origin);
            Assert.IsTrue(move.TryMove(3, TouchPhase.Moved, start + new Vector2(0f, -ArenaHudLayout.StickRadius), layout, ArenaHudControl.None, out direction));
            Assert.AreEqual(1f, direction.y, 0.0001f, "dragging up moves north");
            Assert.AreEqual(direction, move.Direction);
            Assert.IsFalse(move.TryMove(3, TouchPhase.Ended, start, layout, ArenaHudControl.None, out direction));
            Assert.AreEqual(Vector2.zero, move.Direction);
        }

        [Test] public void MobileDefeatInstructionsMatchTouchRestartAction()
        {
            Assert.AreEqual("DEFEATED\nTap RESTART", ArenaRuntime.DefeatPrompt(true));
            Assert.AreEqual("DEFEATED\nPress R to restart", ArenaRuntime.DefeatPrompt(false));
        }

    }
}
