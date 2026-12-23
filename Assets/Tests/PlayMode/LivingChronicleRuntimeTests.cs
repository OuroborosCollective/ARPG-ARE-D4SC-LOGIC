using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using AreArpg.Core;
using AreArpg.UnityClient;
using AshenCrypt.MemoryForge;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest]
        public IEnumerator QuestMenuOpensChronicleAndKeepsTheSpurenEntrySeparate()
        {
            EnterVillageAfterScene();
            var mara = Game.Npcs.Single(n => n.Id == SocialLedger.MaraNpcId);
            mara.Xmm = Game.PlayerXmm + 900;
            mara.Zmm = Game.PlayerZmm;
            Assert.IsTrue(Game.DonateCampRation().Accepted);
            string token = Game.Progression.SaveString();
            var originalDevice = PlayerDevice.Scripted;
            var originalViewport = ArenaRuntime.HudScreenOverride;
            var phone = new ScriptedPhone();
            PlayerDevice.Scripted = phone;
            try
            {
                foreach (Vector2 viewport in new[] { new Vector2(1340, 800), new Vector2(1920, 1080) })
                {
                    ArenaRuntime.HudScreenOverride = viewport;
                    _runtime.OpenMenu(ArenaRuntime.MenuQuests);
                    yield return null;
                    var menu = (RectTransform)WorldRuntimeField("_menuRoot");
                    var chronicle = menu.GetComponentsInChildren<Button>().SingleOrDefault(b => b.name == "Chronicle");
                    Assert.IsNotNull(chronicle, "The quest menu must offer direct access to the Ashen Chronicle");
                    Assert.IsTrue(chronicle.IsInteractable());
                    CheckChronicleButtonBounds(chronicle);
                    chronicle.onClick.Invoke();
                    Assert.IsFalse(_runtime.MenuOpen);
                    Assert.IsTrue((bool)WorldRuntimeField("_hungerJournalOpen"));
                    Assert.IsTrue((bool)WorldRuntimeField("_chroniclePageOpen"));
                    Assert.That((int)WorldRuntimeField("_chroniclePage"), Is.Zero);
                    var entries = (System.Collections.Generic.IReadOnlyList<ChronicleEntry>)CallWorldInteraction("CachedPlayerChronicle");
                    Assert.IsTrue(entries.Any(e => e.TextKey == "chronicle.camp.donation" && e.ConfirmedByPlayer));

                    var layout = new ArenaHudLayout(viewport.x, viewport.y, new Rect(0, 0, viewport.x, viewport.y));
                    void TapJournal(Rect rect)
                    {
                        phone.Tap(layout, rect.center);
                        phone.Commit();
                        CallWorldInteraction("PollInputs");
                        phone.Commit();
                        CallWorldInteraction("PollInputs");
                    }

                    TapJournal(ArenaRuntime.HungerToggleRect(layout));
                    Assert.IsFalse((bool)WorldRuntimeField("_hungerJournalOpen"));
                    TapJournal(ArenaRuntime.HungerToggleRect(layout));
                    Assert.IsTrue((bool)WorldRuntimeField("_hungerJournalOpen"));
                    Assert.IsFalse((bool)WorldRuntimeField("_chroniclePageOpen"), "The Spuren control opens the objectives tab");
                    TapJournal(ArenaRuntime.ChronicleTabRect(layout));
                    Assert.IsTrue((bool)WorldRuntimeField("_chroniclePageOpen"));

                    _runtime.OpenMenu(ArenaRuntime.MenuQuests);
                    yield return null;
                    menu = (RectTransform)WorldRuntimeField("_menuRoot");
                    menu.GetComponentsInChildren<Button>().Single(b => b.name == "Journal").onClick.Invoke();
                    Assert.IsFalse(_runtime.MenuOpen);
                    Assert.IsTrue((bool)WorldRuntimeField("_hungerJournalOpen"));
                    Assert.IsFalse((bool)WorldRuntimeField("_chroniclePageOpen"), "Quest-menu Spuren must open the objectives tab");
                    Assert.AreEqual(token, Game.Progression.SaveString(), "Journal navigation is read-only");
                }
            }
            finally
            {
                PlayerDevice.Scripted = originalDevice;
                ArenaRuntime.HudScreenOverride = originalViewport;
            }
        }

        private static void CheckChronicleButtonBounds(Button shortcut)
        {
            var panel = (RectTransform)shortcut.transform.parent;
            Bounds button = RectTransformUtility.CalculateRelativeRectTransformBounds(panel, shortcut.transform);
            Assert.That(button.min.y, Is.GreaterThanOrEqualTo(panel.rect.yMin));
            Assert.That(button.min.x, Is.GreaterThanOrEqualTo(panel.rect.xMin));
            Assert.That(button.max.x, Is.LessThanOrEqualTo(panel.rect.xMax));
            foreach (var row in panel.GetComponentsInChildren<Text>().Where(t => t.name == "Entry"))
            {
                Bounds label = RectTransformUtility.CalculateRelativeRectTransformBounds(panel, row.transform);
                Assert.That(button.max.y, Is.LessThanOrEqualTo(label.min.y), "The shortcut must not cover a milestone");
            }
        }

        [UnityTest]
        public IEnumerator EnglishLatestCombatFeedbackSwitchesBackWithoutASecondAction()
        {
            _runtime.enabled = false;
            UiText.SetEnglish(true, false);
            try
            {
                foreach (var foe in Game.Monsters)
                {
                    foe.Xmm = Game.PlayerXmm + 50000;
                    foe.Zmm = Game.PlayerZmm + 50000;
                }
                CallWorldInteraction("RouteHudControl", ArenaHudControl.Skill0);
                string canonical = "";
                for (int i = 0; i < 30; i++)
                {
                    TickOnce();
                    canonical = (string)WorldRuntimeField("_message");
                    if (canonical.Contains("ins Leere")) break;
                }
                StringAssert.Contains("ins Leere", canonical, "The real swing misses and keeps its canonical feedback");
                string checkpoint = Game.Progression.SaveString();
                var display = typeof(ArenaRuntime).GetProperty("MessageForDisplay", Flags);
                Assert.IsNotNull(display);
                StringAssert.Contains("struck empty air", (string)display.GetValue(_runtime));
                UiText.SetEnglish(false, false);
                Assert.AreEqual(canonical, (string)display.GetValue(_runtime));
                Assert.AreEqual(canonical, (string)WorldRuntimeField("_message"));
                Assert.AreEqual(checkpoint, Game.Progression.SaveString());
                UiText.SetEnglish(true, false);
                StringAssert.Contains("struck empty air", (string)display.GetValue(_runtime));
                Assert.AreEqual(checkpoint, Game.Progression.SaveString());
            }
            finally { UiText.SetEnglish(false, false); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator LivingChronicleShowsRealNpcReportOnlyAfterPlayerConversationAndReload()
        {
            EnterVillageAfterScene();
            Assert.IsNotNull(_runtime);
            var world = Game;
            Assert.IsNotNull(world.Progression.Social.Forge);
            var mara = world.Npcs.Single(n => n.Id == SocialLedger.MaraNpcId);
            var ilyan = world.Npcs.Single(n => n.Id == 0);
            mara.Xmm = world.PlayerXmm + 900;
            mara.Zmm = world.PlayerZmm;
            mara.InteractionCooldownTicks = 0;

            // Only contact positions are arranged. The real Core owns both donations,
            // the cooldown, the later report and the existing camp-decision event.
            var provisionsBefore = world.Progression.Social.Provisions;
            Assert.IsTrue(world.DonateCampRation().Accepted);
            for (int tick = 0; tick < 10; tick++) world.Step();
            mara.Xmm = world.PlayerXmm + 900;
            mara.Zmm = world.PlayerZmm;
            Assert.IsTrue(world.DonateCampRation().Accepted);
            Assert.AreEqual(provisionsBefore - 2, world.Progression.Social.Provisions);
            var archive = world.Progression.Social.Forge.Archive;
            var action = archive.Events.Last(e => e.Context == "camp.donation");
            var decision = archive.Events.Single(e => e.Context == "camp.decision.replaced");
            Assert.AreEqual(action.Id, decision.CauseEventId);
            Assert.IsTrue(world.Progression.CampDecisionMade);
            Assert.IsNotNull(archive.Get("mara").Knowledge(action.Id));
            Assert.IsNull(archive.Get("ilyan").Knowledge(action.Id));

            for (int tick = 0; tick < 125 && archive.Get("ilyan").Knowledge(action.Id) == null; tick++)
            {
                ilyan.Xmm = mara.Xmm + 900;
                ilyan.Zmm = mara.Zmm;
                world.Step();
            }
            var reported = archive.Get("ilyan").Knowledge(action.Id);
            Assert.IsNotNull(reported, "A real village contact did not relay the witnessed ration event");
            Assert.AreEqual(KnowledgeOrigin.Reported, reported.Origin);
            Assert.AreEqual("mara", reported.Source);
            Assert.AreEqual(archive.Get("mara").Knowledge(action.Id).Sequence, reported.SourceSequence);
            Assert.IsFalse(LivingChronicle.VisibleToPlayer(world.Progression)
                .Any(e => e.EventId == action.Id && e.Origin == ChronicleOrigin.Heard));

            ilyan.Xmm = world.PlayerXmm + 900;
            ilyan.Zmm = world.PlayerZmm;
            ilyan.InteractionCooldownTicks = 0;
            var conversation = world.InteractNpc(0, NpcAction.Greet);
            Assert.IsTrue(conversation.Accepted);
            Assert.AreEqual("chronicle.camp.donation", conversation.ChronicleTextKey);
            Assert.AreEqual("ilyan", conversation.ChronicleSpeakerId);
            Assert.AreEqual(KnowledgeOrigin.Reported, conversation.ChronicleKnowledgeOrigin);
            Assert.AreEqual(action.Id, conversation.ChronicleEventId);
            var presented = typeof(ArenaRuntime).GetMethod("PresentedNpcResult",
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(presented);
            var text = (string)presented.Invoke(_runtime, new object[] { conversation });
            StringAssert.Contains("Mir wurde erzaehlt:", text);
            StringAssert.Contains("Du hast Mara eine echte Ration gebracht.", text);
            Assert.IsTrue(LivingChronicle.VisibleToPlayer(world.Progression).Any(e =>
                e.EventId == action.Id && e.Origin == ChronicleOrigin.Heard &&
                e.SourceNpcId == "ilyan" && e.KnowledgeOrigin == KnowledgeOrigin.Reported));

            string saved = world.Progression.SaveString();
            var fields = BindingFlags.NonPublic | BindingFlags.Instance;
            typeof(ArenaRuntime).GetField("_hungerJournalOpen", fields).SetValue(_runtime, true);
            typeof(ArenaRuntime).GetField("_chroniclePageOpen", fields).SetValue(_runtime, true);
            var view = typeof(ArenaRuntime).GetMethod("CachedPlayerChronicle", fields);
            Assert.IsNotNull(view);
            var projected = (System.Collections.Generic.IReadOnlyList<ChronicleEntry>)view.Invoke(_runtime, null);
            Assert.IsTrue(projected.Any(e => e.EventId == action.Id &&
                e.Origin == ChronicleOrigin.Heard && e.SourceNpcId == "ilyan"));
            Assert.AreEqual(saved, world.Progression.SaveString(),
                "Opening the real Unity Chronicle projection must not change canonical save");
            var firsthand = projected.Single(e => e.EventId == action.Id && e.Origin == ChronicleOrigin.Performed);
            var reportedEntry = projected.Single(e => e.EventId == action.Id && e.Origin == ChronicleOrigin.Heard);
            UiText.SetEnglish(false, false);
            try
            {
                StringAssert.StartsWith("Selbst erlebt: ", (string)CallWorldInteraction("ChronicleStatement", firsthand));
                UiText.SetEnglish(true, false);
                Assert.AreEqual("Experienced firsthand: You brought Mara a real ration.", (string)CallWorldInteraction("ChronicleStatement", firsthand));
                Assert.AreEqual("Only reported by ilyan: You brought Mara a real ration.", (string)CallWorldInteraction("ChronicleStatement", reportedEntry));
                var englishDialogue = (string)presented.Invoke(_runtime, new object[] { conversation });
                StringAssert.Contains("I was told:", englishDialogue);
                StringAssert.Contains("You brought Mara a real ration.", englishDialogue);
                Assert.AreEqual("AT ILYAN: Ask about his secret", (string)CallWorldInteraction("HungerActionLabel", HungerAction.HearIlyan));
                Assert.AreEqual(saved, world.Progression.SaveString(), "Changing language must not rewrite provenance or the checkpoint");
            }
            finally { UiText.SetEnglish(false, false); }

            Assert.IsTrue(CharacterProgression.TryLoad(saved, out var restored));
            Assert.AreEqual(saved, restored.SaveString());
            Assert.IsTrue(LivingChronicle.VisibleToPlayer(restored).Any(e =>
                e.EventId == action.Id && e.Origin == ChronicleOrigin.Heard));

            var readCached = (System.Func<IReadOnlyList<ChronicleEntry>>)view.CreateDelegate(
                typeof(System.Func<IReadOnlyList<ChronicleEntry>>), _runtime);
            ulong readHash = world.ComputeWorldHash();
            string archiveBeforeRead = archive.Save();
            TestContext.Out.WriteLine("CHRONICLE_NATIVE Unity=" + Application.unityVersion +
                " renderer=" + SystemInfo.graphicsDeviceType + " npcs=" + world.Npcs.Count +
                " events=" + archive.Events.Count + " acquisitions=" + archive.Acquisitions.Count +
                " saveBytes=" + System.Text.Encoding.UTF8.GetByteCount(saved) +
                " monoHeapUsedBytes=" + UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong());
            TestContext.Out.WriteLine("Unity Editor managed query costs; not Android-device or rendered-frame timings.");
            TestContext.Out.WriteLine("operation,operations,median_batch_us,p95_batch_us,allocated_bytes_per_operation");
            MeasureChronicleRead("native-cached-chronicle", readCached);
            MeasureChronicleRead("native-uncached-chronicle", () => LivingChronicle.VisibleToPlayer(world.Progression));
            Assert.AreSame(projected, readCached(), "Unchanged history must retain the existing projection cache");
            Assert.AreEqual(readHash, world.ComputeWorldHash());
            Assert.AreEqual(saved, world.Progression.SaveString());
            Assert.AreEqual(archiveBeforeRead, archive.Save(), "Presentation must not rewrite knowledge or its provenance");

            // Exercise the shipped adapter and an actual new ArenaRuntime. TryLoad alone
            // does not establish PlayerPrefs persistence or the cold Unity projection.
            typeof(ArenaRuntime).GetMethod("SaveCharacter", Flags, null, System.Type.EmptyTypes, null).Invoke(_runtime, null);
            string checkpoint = PlayerPrefs.GetString(_keys[0]);
            Assert.IsTrue(CharacterProgression.TryLoad(checkpoint, NativeJourneyMaps, out var persisted));
            Assert.AreEqual(checkpoint, persisted.SaveString());
            ulong savedHash = world.ComputeWorldHash();
            ulong savedTick = world.CurrentTick;
            int catalogRevision = world.LootRevision;
            yield return ReloadEntryCheckpoint();
            Assert.AreNotSame(world, Game);
            Assert.AreEqual(checkpoint, Game.Progression.SaveString());
            Assert.AreEqual(savedHash, Game.ComputeWorldHash());
            Assert.AreEqual(savedTick, Game.CurrentTick);
            Assert.AreEqual(catalogRevision, Game.LootRevision);
            Assert.AreEqual(archiveBeforeRead, Game.Progression.Social.Forge.Archive.Save());
            var reloadedReport = Game.Progression.Social.Forge.Archive.Get("ilyan").Knowledge(action.Id);
            Assert.AreEqual(reported.Checksum, reloadedReport.Checksum);
            CallWorldInteraction("OpenStoryJournal", true);
            var reloadedProjection = (IReadOnlyList<ChronicleEntry>)CallWorldInteraction("CachedPlayerChronicle");
            var heard = reloadedProjection.Single(e =>
                e.EventId == action.Id && e.Origin == ChronicleOrigin.Heard);
            Assert.AreEqual(reported.Sequence, heard.KnowledgeSequence);
            StringAssert.Contains("Nur berichtet von ilyan:",
                (string)CallWorldInteraction("ChronicleStatement", heard));
            Assert.AreEqual(checkpoint, Game.Progression.SaveString(), "The new native journal remains read-only");
            Assert.AreEqual(savedHash, Game.ComputeWorldHash());
            CallWorldInteraction("ToggleStoryJournal");
            Assert.IsFalse((bool)WorldRuntimeField("_hungerJournalOpen"));

            // The real request queue supplies the visible HUD response after restart.
            // As above, this arranges contact; it is not evidence of autonomous pathfinding.
            ilyan = Game.Npcs.Single(n => n.Id == 0);
            ilyan.Xmm = Game.PlayerXmm + 500;
            ilyan.Zmm = Game.PlayerZmm;
            ilyan.InteractionCooldownTicks = 0;
            Assert.AreEqual(ilyan.Id, Game.NearestNpc().Id);
            CallWorldInteraction("QueueNpcAction", NpcAction.Greet);
            TickOnce();
            StringAssert.Contains("Mir wurde erzaehlt:", (string)WorldRuntimeField("_message"));
            Assert.IsTrue(((Text)WorldRuntimeField("_hudMessage")).gameObject.activeInHierarchy,
                "The later NPC response must be visible outside the journal");
            StringAssert.Contains("Du hast Mara eine echte Ration gebracht.",
                ((Text)WorldRuntimeField("_hudMessage")).text);
            Assert.AreEqual(1, LivingChronicle.VisibleToPlayer(Game.Progression).Count(e =>
                e.EventId == action.Id && e.Origin == ChronicleOrigin.Heard), "Repeating the greeting must not duplicate the reference");

            ilyan.InteractionCooldownTicks = 0;
            Assert.IsTrue(Game.ActOnHunger(HungerAction.HearIlyan).Accepted);
            MoveStory(0, ArenaSimulation.PassageZmm); TravelStory();
            Assert.AreEqual(3, Game.Progression.EntryAct);
            MoveStory(0, ArenaSimulation.ReturnPassageZmm); TravelStory();
            Assert.IsTrue(Game.IsVillage);
            Assert.IsFalse(Game.CampPanelVisible, "The persisted camp decision must remain visible on return");
            var returned = LivingChronicle.VisibleToPlayer(Game.Progression).Where(e => e.EventId == action.Id).ToArray();
            Assert.AreEqual(2, returned.Length);
            Assert.AreEqual(1, returned.Count(e => e.Origin == ChronicleOrigin.Performed));
            Assert.AreEqual(1, returned.Count(e => e.Origin == ChronicleOrigin.Heard &&
                e.SourceNpcId == "ilyan" && e.KnowledgeSequence == reported.Sequence &&
                e.KnowledgeOrigin == KnowledgeOrigin.Reported));
            Assert.AreEqual(action.Id, Game.Progression.Social.Forge.Archive.Events
                .Single(e => e.Id == decision.Id).CauseEventId);
            var saveKey = (string)typeof(ArenaRuntime).GetProperty("CharacterSaveKey", Flags).GetValue(_runtime);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(saveKey), NativeJourneyMaps, out var returnSave));
            Assert.AreEqual(Game.Progression.SaveString(), returnSave.SaveString());
            TestContext.Out.WriteLine("CHRONICLE_CHAIN event=" + action.Id + " causeOf=" + decision.Id +
                " sourceSequence=" + reported.SourceSequence + " reportSequence=" + reported.Sequence +
                " speaker=ilyan origin=Reported coldHash=" + savedHash.ToString("X16", CultureInfo.InvariantCulture) +
                " returnedRegion=" + Game.Progression.Regions.CurrentRegion(Game.Progression.EntryAct));
            yield return null;
        }

        [UnityTest]
        public IEnumerator LivingRoadRumorReachesVisibleHudAndChronicleThroughRealQueueAndColdReload()
        {
            EnterVillageAfterScene();
            Assert.IsTrue(Game.CombatV2, "Exercise the shipped entry combat contract");
            var ilyan = Game.Npcs.Single(n => n.Id == 0);
            // Contact positions are fixtures. Story acceptance, walking, combat, reports and persistence use their real owners.
            ilyan.Xmm = Game.PlayerXmm + 900;
            ilyan.Zmm = Game.PlayerZmm;
            ilyan.InteractionCooldownTicks = 0;
            Assert.IsTrue(Game.ActOnHunger(HungerAction.HearIlyan).Accepted);
            MoveStory(0, ArenaSimulation.PassageZmm); TravelStory();
            Assert.AreEqual(3, Game.Progression.EntryAct);
            Assert.IsFalse(Game.Progression.Road.Started, "Loading the road must not start the encounter");
            MoveStory(0, 0);
            Assert.IsTrue(Game.Progression.Road.Started);
            for (int tick = 0; tick < 400 && Game.Progression.Road.HunterHealth > 0; tick++) Game.Step();
            Assert.IsFalse(Game.GameOver);
            Assert.AreEqual(0, Game.Progression.Road.HunterHealth, "The actual bear must resolve the unattended fight");
            Assert.AreEqual(0, Game.Progression.Road.PlayerDamage);
            Assert.AreEqual(HunterEncounter.BearMaximumHealth, Game.Progression.Road.Bear.Health);
            var roadArchive = Game.Progression.Social.Forge.Archive;
            var death = roadArchive.Events.Single(e => e.Kind == MemoryKind.Death && e.Target == "hunter");
            var refusal = roadArchive.Events.Single(e => e.Kind == MemoryKind.Quest && e.Target == "hunter");
            var witness = roadArchive.Get("road.traveler").Knowledge(refusal.Id);
            Assert.IsNotNull(witness, "The existing traveler must actually witness the unattended attack");
            Assert.AreEqual(KnowledgeOrigin.Witnessed, witness.Origin);
            Assert.IsFalse(LivingChronicle.VisibleToPlayer(Game.Progression)
                .Any(e => e.EventId == death.Id || e.EventId == refusal.Id));

            MoveStory(0, ArenaSimulation.ReturnPassageZmm); TravelStory();
            Assert.IsTrue(Game.IsVillage);
            var world = Game;
            var traveler = world.Progression.Road;
            var mara = world.Npcs.Single(n => n.Id == SocialLedger.MaraNpcId);
            for (int tick = 0; tick < 1500 && mara.Mind.Knowledge(refusal.Id) == null; tick++)
            {
                // Arrange the listener only after the traveler has walked through the real region boundary.
                // StepRoadEncounter still owns its age, sight, range, awareness and original-source checks.
                if (traveler.TravelerRegion == 2)
                {
                    mara.Xmm = traveler.TravelerX + 900;
                    mara.Zmm = traveler.TravelerZ;
                }
                world.Step();
            }
            Assert.AreEqual(2, traveler.TravelerRegion);
            var archive = world.Progression.Social.Forge.Archive;
            var reported = mara.Mind.Knowledge(refusal.Id);
            Assert.IsNotNull(reported, "A real village meeting must deliver the eyewitness report");
            Assert.AreEqual(KnowledgeOrigin.Reported, reported.Origin);
            Assert.AreEqual("road.traveler", reported.Source);
            Assert.AreEqual(witness.Sequence, reported.SourceSequence);
            Assert.AreEqual(SpeechLine.RumorRefused, NpcSpeech.Rumor(world.Progression.Social, mara.Id));
            Assert.IsFalse(((IReadOnlyList<ChronicleEntry>)CallWorldInteraction("CachedPlayerChronicle"))
                .Any(e => e.EventId == death.Id || e.EventId == refusal.Id),
                "An NPC report must not become player knowledge before a conversation");

            if ((bool)WorldRuntimeField("_hungerJournalOpen")) CallWorldInteraction("ToggleStoryJournal");
            mara.Xmm = world.PlayerXmm + 500;
            mara.Zmm = world.PlayerZmm;
            mara.InteractionCooldownTicks = 0;
            Assert.AreEqual(mara.Id, world.NearestNpc().Id);
            var meetings = mara.Memory.Meetings;
            CallWorldInteraction("QueueNpcAction", NpcAction.Greet);
            Assert.IsFalse(LivingChronicle.VisibleToPlayer(world.Progression).Any(e => e.EventId == refusal.Id),
                "Queuing input must not invent an accepted conversation");
            TickOnce();
            Assert.AreSame(world, Game);
            Assert.AreEqual(meetings + 1, mara.Memory.Meetings, "The existing runtime queue must accept the greeting");
            const string spokenText = "Der Reisende sagt, du sahst den Angriff und hast nicht geholfen.";
            StringAssert.Contains(spokenText, (string)WorldRuntimeField("_message"));
            var hud = (Text)WorldRuntimeField("_hudMessage");
            Assert.IsTrue(hud.gameObject.activeInHierarchy, "The real HUD response must be visible outside the journal");
            StringAssert.Contains(spokenText, hud.text);

            string beforeRead = world.Progression.SaveString();
            string archiveBeforeRead = archive.Save();
            ulong hashBeforeRead = world.ComputeWorldHash();
            CallWorldInteraction("OpenStoryJournal", true);
            var projected = (IReadOnlyList<ChronicleEntry>)CallWorldInteraction("CachedPlayerChronicle");
            var heard = projected.Single(e => e.EventId == refusal.Id);
            Assert.AreEqual(ChronicleOrigin.Heard, heard.Origin);
            Assert.IsFalse(heard.ConfirmedByPlayer);
            Assert.AreEqual("chronicle.road.refused", heard.TextKey);
            Assert.AreEqual(RegionNetwork.Aschenstrasse, heard.RegionId);
            Assert.AreEqual("mara", heard.SourceNpcId);
            Assert.AreEqual(KnowledgeOrigin.Reported, heard.KnowledgeOrigin);
            Assert.AreEqual(reported.Sequence, heard.KnowledgeSequence);
            Assert.IsFalse(projected.Any(e => e.EventId == death.Id), "Only the actually spoken road line is learned");
            Assert.AreEqual("Nur berichtet von mara: " + spokenText,
                (string)CallWorldInteraction("ChronicleStatement", heard), "Resolve the published Fadenwerk text and provenance");
            Assert.AreSame(projected, CallWorldInteraction("CachedPlayerChronicle"));
            Assert.AreEqual(beforeRead, world.Progression.SaveString());
            Assert.AreEqual(archiveBeforeRead, archive.Save());
            Assert.AreEqual(hashBeforeRead, world.ComputeWorldHash(), "Journal reads cannot advance or rewrite the Core");

            typeof(ArenaRuntime).GetMethod("SaveCharacter", Flags, null, System.Type.EmptyTypes, null).Invoke(_runtime, null);
            string saveKey = (string)typeof(ArenaRuntime).GetProperty("CharacterSaveKey", Flags).GetValue(_runtime);
            string checkpoint = PlayerPrefs.GetString(saveKey);
            Assert.IsTrue(CharacterProgression.TryLoad(checkpoint, NativeJourneyMaps, out var persisted));
            Assert.AreEqual(checkpoint, persisted.SaveString());
            ulong savedHash = world.ComputeWorldHash();
            ulong savedTick = world.CurrentTick;
            yield return ReloadEntryCheckpoint();
            Assert.AreNotSame(world, Game);
            Assert.AreEqual(checkpoint, Game.Progression.SaveString());
            Assert.AreEqual(savedHash, Game.ComputeWorldHash());
            Assert.AreEqual(savedTick, Game.CurrentTick);
            Assert.AreEqual(archiveBeforeRead, Game.Progression.Social.Forge.Archive.Save());
            Assert.AreEqual(reported.Checksum, Game.Progression.Social.Forge.Archive.Get("mara").Knowledge(refusal.Id).Checksum);
            CallWorldInteraction("OpenStoryJournal", true);
            var restored = (IReadOnlyList<ChronicleEntry>)CallWorldInteraction("CachedPlayerChronicle");
            var restoredHearing = restored.Single(e => e.EventId == refusal.Id);
            Assert.AreEqual(reported.Sequence, restoredHearing.KnowledgeSequence);
            Assert.AreEqual(ChronicleOrigin.Heard, restoredHearing.Origin);
            Assert.IsFalse(restoredHearing.ConfirmedByPlayer);
            Assert.AreEqual("Nur berichtet von mara: " + spokenText,
                (string)CallWorldInteraction("ChronicleStatement", restoredHearing));
            Assert.AreEqual(checkpoint, Game.Progression.SaveString());
            Assert.AreEqual(savedHash, Game.ComputeWorldHash());
            TestContext.Out.WriteLine("LIVING_ROAD_CHAIN Unity=" + Application.unityVersion +
                " event=" + refusal.Id + " death=" + death.Id + " source=road.traveler" +
                " sourceSequence=" + reported.SourceSequence + " reportSequence=" + reported.Sequence +
                " speaker=mara origin=Reported key=chronicle.road.refused" +
                " coldHash=" + savedHash.ToString("X16", CultureInfo.InvariantCulture) +
                " tick=" + savedTick + " saveBytes=" + System.Text.Encoding.UTF8.GetByteCount(checkpoint));
            yield return null;
        }

        private static void MeasureChronicleRead(string operation, System.Func<IReadOnlyList<ChronicleEntry>> read)
        {
            const int batches = 20, perBatch = 50;
            for (int i = 0; i < 20; i++) read();
            var samples = new double[batches];
            long rows = 0, before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int batch = 0; batch < batches; batch++)
            {
                long start = System.Diagnostics.Stopwatch.GetTimestamp();
                for (int i = 0; i < perBatch; i++) rows += read().Count;
                samples[batch] = (System.Diagnostics.Stopwatch.GetTimestamp() - start) *
                    1000000d / System.Diagnostics.Stopwatch.Frequency / perBatch;
            }
            long after = System.GC.GetAllocatedBytesForCurrentThread();
            System.Array.Sort(samples);
            Assert.Greater(rows, 0, "The measured query must read actual player knowledge");
            // Some Unity Mono versions return zero unconditionally. Measure GC.Alloc separately
            // so recording does not affect the latency samples, and never equate event counts with bytes.
            string allocation = before == 0 && after == 0 ? "unavailable" :
                ((after - before) / (double)(batches * perBatch)).ToString("F1", CultureInfo.InvariantCulture);
            if (before == 0 && after == 0)
            {
                // Unity's synchronous SumAllSamplesInFrame recipe reads GetSample after Stop,
                // without yielding a frame or including other threads' allocations.
                using (var recorder = new ProfilerRecorder(ProfilerCategory.Internal, "GC.Alloc", 1,
                    ProfilerRecorderOptions.SumAllSamplesInFrame | ProfilerRecorderOptions.CollectOnlyOnCurrentThread))
                {
                    Assert.IsTrue(recorder.Valid, "GC.Alloc must be available when the Mono byte counter is unsupported");
                    recorder.Start();
                    var allocationControl = new byte[4096];
                    recorder.Stop();
                    System.GC.KeepAlive(allocationControl);
                    var control = recorder.Count == 0 ? default(ProfilerRecorderSample) : recorder.GetSample(0);
                    Assert.Greater(control.Count, 0L, "GC.Alloc must detect a real allocation before a zero count is credible");
                    var unit = recorder.UnitType;
                    if (unit == ProfilerMarkerDataUnit.Bytes)
                        Assert.Greater(control.Value, 0L, "The byte-valued recorder must detect the positive allocation control");

                    recorder.Reset();
                    recorder.Start();
                    for (int i = 0; i < batches * perBatch; i++) rows += read().Count;
                    recorder.Stop();
                    var sample = recorder.Count == 0 ? default(ProfilerRecorderSample) : recorder.GetSample(0);
                    if (operation == "native-uncached-chronicle")
                        Assert.Greater(sample.Count, 0L, "The uncached Chronicle query must provide a real allocation control");
                    if (unit == ProfilerMarkerDataUnit.Bytes)
                        allocation = (sample.Value / (double)(batches * perBatch)).ToString("F1", CultureInfo.InvariantCulture);
                    TestContext.Out.WriteLine("CHRONICLE_GC_ALLOC operation=" + operation +
                        " operations=" + (batches * perBatch).ToString(CultureInfo.InvariantCulture) +
                        " allocationEvents=" + sample.Count.ToString(CultureInfo.InvariantCulture) +
                        " rawValue=" + sample.Value.ToString(CultureInfo.InvariantCulture) + " unit=" + unit +
                        " controlEvents=" + control.Count.ToString(CultureInfo.InvariantCulture) +
                        " controlValue=" + control.Value.ToString(CultureInfo.InvariantCulture) +
                        " bytesPerRead=" + allocation);
                }
            }
            TestContext.Out.WriteLine(string.Join(",", operation, (batches * perBatch).ToString(CultureInfo.InvariantCulture),
                samples[batches / 2].ToString("F3", CultureInfo.InvariantCulture),
                samples[18].ToString("F3", CultureInfo.InvariantCulture), allocation));
        }
    }
}
