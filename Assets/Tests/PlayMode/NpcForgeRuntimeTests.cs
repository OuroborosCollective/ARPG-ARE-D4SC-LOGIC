using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using AshenCrypt.MemoryForge;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest]
        public IEnumerator PersonalMemoryChangesAnActualGreetingAndSurvivesThreeDays()
        {
            EnterVillageAfterScene();
            var ilyan = Game.Npcs.Single(n => n.Id == 0);
            var dorn = Game.Npcs.Single(n => n.Id == 2);
            ilyan.Xmm = Game.PlayerXmm + 900; ilyan.Zmm = Game.PlayerZmm;
            var forge = Game.Progression.Social.Forge;
            Assert.IsTrue(Game.InteractNpc(0, NpcAction.Help).Accepted);
            var e = forge.Archive.Events.Last(ev => ev.Kind == MemoryKind.Help && ev.Target == "ilyan");
            Assert.Greater(ilyan.Mind.Cognition.Weight(ForgeAction.Observe, 3), 0);
            Assert.IsNull(dorn.Mind.Cognition.Recall(e.Id, forge.ProcessedTicks));
            for (int i = 0; i < 12; i++) Game.Step();
            ilyan.Xmm = Game.PlayerXmm + 900; ilyan.Zmm = Game.PlayerZmm;
            var greeting = Game.InteractNpc(0, NpcAction.Greet);
            Assert.AreEqual(SpeechLine.SharedRation, greeting.FollowupSpeech);
            var audio = _runtime.GetComponentInChildren<AshenAtmosphere>();
            audio.AcceptedSpeech(greeting);
            string expected = "Ilyan: " + NpcSpeech.Text(SpeechLine.SharedRation);
            float until = Time.realtimeSinceStartup + 18f;
            while (audio.Subtitle != expected && Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual(expected, audio.Subtitle);
            string checkpoint = Game.Progression.SaveString();
            Assert.IsTrue(CharacterProgression.TryLoad(checkpoint, out var restored));
            var copy = restored.Social.Forge.Archive;
            copy.AdvancePersonalTime(e.Tick + PersonalCognition.DetailLimit);
            var fact = copy.Get("ilyan").Cognition.Recall(e.Id, e.Tick + PersonalCognition.DetailLimit);
            Assert.AreEqual(RecallStage.Fact, fact.Stage);
            Assert.IsNull(fact.Details);
            Assert.AreEqual("player", fact.Subject);
        }

        [UnityTest]
        public IEnumerator RefutingAReportRestoresIlyansGreetingAfterNativeReload()
        {
            EnterVillageAfterScene();
            var ilyan = Game.Npcs.Single(n => n.Id == 0);
            var forge = Game.Progression.Social.Forge;
            var archive = forge.Archive;
            ilyan.Xmm = Game.PlayerXmm + 900;
            ilyan.Zmm = Game.PlayerZmm;
            Assert.IsTrue(Game.InteractNpc(ilyan.Id, NpcAction.Help).Accepted);
            var firsthand = archive.Events.Last(e => e.Kind == MemoryKind.Help && e.Target == "ilyan");
            Assert.AreEqual(1200, ilyan.Mind.RelationshipTo("player").Trust);

            // Arrange the competing report through the archive's provenance rules. The greeting and save paths are the game adapters.
            ulong tick = forge.ProcessedTicks;
            var reported = archive.Append(MemoryKind.Help, "player", "ilyan", tick, 10000, true,
                "provisions", new RelationshipChange(trust: 10000));
            Assert.IsTrue(archive.Learn("mara", reported.Id, KnowledgeOrigin.Witnessed, "mara", tick));
            Assert.IsTrue(archive.Report("mara", "ilyan", reported.Id, tick, personal: 10000));
            Assert.AreEqual(6200, ilyan.Mind.RelationshipTo("player").Trust);

            for (int i = 0; i < 12; i++) Game.Step();
            ilyan.Xmm = Game.PlayerXmm + 900;
            ilyan.Zmm = Game.PlayerZmm;
            var before = Game.InteractNpc(ilyan.Id, NpcAction.Greet);
            Assert.IsTrue(before.Accepted);
            Assert.AreEqual(SpeechLine.HeardOfHelp, before.FollowupSpeech);

            Assert.IsTrue(archive.Learn("ilyan", reported.Id, KnowledgeOrigin.Refuted, "ilyan", forge.ProcessedTicks));
            Assert.AreEqual(1200, ilyan.Mind.RelationshipTo("player").Trust);
            var ownRecall = ilyan.Mind.Cognition.SocialRecall("player", forge.ProcessedTicks);
            Assert.IsNotNull(ownRecall, "Refuting the report must restore Ilyan's independently acquired memory");
            Assert.AreEqual(firsthand.Id, ownRecall.EventId);
            Assert.AreEqual(KnowledgeOrigin.Self, ownRecall.Origin);

            typeof(ArenaRuntime).GetMethod("SaveCharacter", Flags, null, System.Type.EmptyTypes, null).Invoke(_runtime, null);
            string token = PlayerPrefs.GetString(_keys[0]);
            Assert.IsTrue(CharacterProgression.TryLoad(token, NativeJourneyMaps, out var loaded));
            var loadedForge = loaded.Social.Forge;
            var loadedMind = loadedForge.Archive.Get("ilyan");
            Assert.AreEqual(KnowledgeOrigin.Refuted, loadedMind.Knowledge(reported.Id).Origin);
            Assert.AreEqual(1200, loadedMind.RelationshipTo("player").Trust);
            Assert.AreEqual(firsthand.Id, loadedMind.Cognition.SocialRecall("player", loadedForge.ProcessedTicks)?.EventId);

            var savedTick = Game.CurrentTick;
            int catalogRevision = Game.LootRevision;
            yield return ReloadEntryCheckpoint();
            Assert.AreEqual(savedTick, Game.CurrentTick);
            Assert.AreEqual(catalogRevision, Game.LootRevision);
            Assert.AreEqual(token, Game.Progression.SaveString());
            for (int i = 0; i < 12; i++) Game.Step();
            ilyan = Game.Npcs.Single(n => n.Id == 0);
            ilyan.Xmm = Game.PlayerXmm + 900;
            ilyan.Zmm = Game.PlayerZmm;
            var after = Game.InteractNpc(ilyan.Id, NpcAction.Greet);
            Assert.IsTrue(after.Accepted);
            Assert.AreEqual(SpeechLine.SharedRation, after.FollowupSpeech);
            StringAssert.Contains(NpcSpeech.Text(SpeechLine.SharedRation), after.Text);
            yield return null;
        }

        [UnityTest]
        public IEnumerator RoadTravelerReportsTheWitnessedDeathOnlyAtAVillageMeeting()
        {
            EnterVillageAfterScene();
            var ilyan = Game.Npcs.Single(n => n.Id == 0);
            ilyan.Xmm = Game.PlayerXmm + 1000;
            ilyan.Zmm = Game.PlayerZmm;
            yield return StoryAction(HungerAction.HearIlyan);
            MoveStory(0, 24000);
            TravelStory();
            Assert.AreEqual(3, Game.Progression.EntryAct);
            MoveStory(0, 0);
            for (int tick = 0; tick < 400 && Game.Progression.Road.HunterHealth > 0; tick++) Game.Step();
            Assert.AreEqual(0, Game.Progression.Road.HunterHealth);

            var archive = Game.Progression.Social.Forge.Archive;
            var death = archive.Events.Single(e => e.Kind == MemoryKind.Death && e.Target == "hunter");
            var witness = archive.Get("road.traveler").Knowledge(death.Id);
            Assert.IsNotNull(witness);
            Assert.AreEqual(KnowledgeOrigin.Witnessed, witness.Origin);
            foreach (string villager in new[] { "ilyan", "mara", "dorn" })
                Assert.IsNull(archive.Get(villager).Knowledge(death.Id), villager + " was absent from the road");

            MoveStory(0, -24000);
            TravelStory();
            Assert.IsTrue(Game.IsVillage);
            archive = Game.Progression.Social.Forge.Archive; // The travel adapter restores the checkpoint.
            var mara = Game.Npcs.Single(n => n.Id == SocialLedger.MaraNpcId);
            Assert.IsNull(mara.Mind.Knowledge(death.Id));
            int distantObservations = 0;
            for (int tick = 0; tick < 1000 && mara.Mind.Knowledge(death.Id) == null; tick++)
            {
                var uninformed = Game.Npcs.Where(n => n.Mind.Knowledge(death.Id) == null).ToArray();
                Game.Step();
                var traveler = Game.Progression.Road;
                foreach (var npc in uninformed)
                {
                    long dx = traveler.TravelerX - npc.Xmm, dz = traveler.TravelerZ - npc.Zmm;
                    if (traveler.TravelerRegion == 2 && dx * dx + dz * dz <= 2400L * 2400 &&
                        EntryWorldLayout.HasSight(traveler.TravelerX, traveler.TravelerZ, npc.Xmm, npc.Zmm)) continue;
                    Assert.IsNull(npc.Mind.Knowledge(death.Id), "An NPC outside the meeting learned the report");
                    distantObservations++;
                }
            }
            Assert.Greater(distantObservations, 0);
            var report = mara.Mind.Knowledge(death.Id);
            Assert.IsNotNull(report, "The returning eyewitness must meet Mara");
            Assert.AreEqual(KnowledgeOrigin.Reported, report.Origin);
            Assert.AreEqual("road.traveler", report.Source);
            Assert.AreEqual(witness.Sequence, report.SourceSequence);
            Assert.AreSame(archive.Events.Single(e => e.Id == death.Id), report.Event);
            Assert.IsNotEmpty(Game.Progression.Social.RoadRumor(mara.Id));

            typeof(ArenaRuntime).GetMethod("SaveCharacter", Flags, null, System.Type.EmptyTypes, null).Invoke(_runtime, null);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), NativeJourneyMaps, out var saved));
            Assert.AreEqual(report.Checksum, saved.Social.Forge.Archive.Get("mara").Knowledge(death.Id).Checksum);
        }

        [UnityTest]
        public IEnumerator CompanionShortcutLeavesNpcAttackInputAvailable()
        {
            _runtime.enabled=false;_runtime.CloseMenu();
            var route=typeof(ArenaRuntime).GetMethod("TryMenuShortcut",Flags);
            Assert.IsFalse((bool)route.Invoke(_runtime,new object[]{KeyCode.B}),"B belongs to NPC attack");
            Assert.IsFalse(_runtime.MenuOpen);
            Assert.IsTrue((bool)route.Invoke(_runtime,new object[]{KeyCode.O}));
            Assert.AreEqual(ArenaRuntime.MenuCompanion,_runtime.MenuTab);
            yield return null;Assert.IsNotNull(Find("CompanionPanel"));
            Assert.IsTrue((bool)route.Invoke(_runtime,new object[]{KeyCode.O}));Assert.IsFalse(_runtime.MenuOpen);
        }
        [UnityTest]
        public IEnumerator ExplicitVillageRestartRevivesPlayerWhileDeadSaveAndNpcHistoryRemainValid()
        {
            _runtime.enabled=false;
            Assert.AreEqual(3, ArrangeCryptKill().Kills);
            CollectCryptLoot();
            MoveStory(0,24000);TravelStory();yield return null;
            Assert.AreEqual(2,Game.Progression.EntryAct);
            var p=Game.Progression;
            ulong seed=(ulong)typeof(ArenaRuntime).GetField("DemoSeed",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).GetRawConstantValue();
            var ilyan=Game.Npcs.First(n=>n.Id==0);ilyan.Xmm=ilyan.PreviousXmm=Game.PlayerXmm+1200;ilyan.Zmm=ilyan.PreviousZmm=Game.PlayerZmm;
            typeof(ArenaRuntime).GetMethod("QueueNpcAction",Flags).Invoke(_runtime,new object[]{NpcAction.Help});TickOnce();
            Assert.AreEqual(1,ilyan.Mind.Known.Count);
            // Arrange only defeat; the actual save reader and shipped restart adapter execute below.
            DungeonFixtureSet(Game,"PlayerHealth",0);Assert.IsTrue(Game.GameOver);
            var tick=Game.CurrentTick;var history=p.Social.Forge.Archive.Save();var provisions=p.Social.Provisions;
            var positions=Game.Npcs.Select(n=>new Vector2(n.Xmm,n.Zmm)).ToArray();
            typeof(ArenaRuntime).GetMethod("SaveCharacter",Flags,null,System.Type.EmptyTypes,null).Invoke(_runtime,null);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]),out var dead));
            Assert.IsTrue(new ArenaSimulation(seed,dead,1,LootCatalog.Version1).GameOver,"Loading a dead save is not a revival command");
            typeof(ArenaRuntime).GetMethod("Restart",Flags).Invoke(_runtime,null);
            Assert.IsFalse(Game.GameOver,"Explicit restart must not restore zero health");
            Assert.AreEqual(Game.MaxPlayerHealth,Game.PlayerHealth);Assert.AreEqual(tick,Game.CurrentTick,"Restart retains the village timeline");
            Assert.AreEqual(history,Game.Progression.Social.Forge.Archive.Save());Assert.AreEqual(provisions,Game.Progression.Social.Provisions);
            CollectionAssert.AreEqual(positions,Game.Npcs.Select(n=>new Vector2(n.Xmm,n.Zmm)).ToArray());
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]),out var alive));
            Assert.IsFalse(new ArenaSimulation(seed,alive,1,LootCatalog.Version1).GameOver);
            yield return null;
        }
        [UnityTest]
        public IEnumerator IlyanRemembersActualHelpAndReactsAfterNativeSaveReload()
        {
            _runtime.enabled=false;
            Assert.IsNotNull(Game.Progression.Social.Forge,"Shipped runtime must enable the checked NPC contract");
            // The encounter fixture clears the established entry and uses its actual village transition.
            Assert.AreEqual(3, ArrangeCryptKill().Kills);
            CollectCryptLoot();
            MoveStory(0,24000);TravelStory();yield return null;
            Assert.AreEqual(2,Game.Progression.EntryAct);
            // Arrange contact only. Input, transaction, memory, animation and PlayerPrefs are production paths.
            var ilyan=Game.Npcs.First(n=>n.Id==0);ilyan.Xmm=ilyan.PreviousXmm=Game.PlayerXmm+1200;ilyan.Zmm=ilyan.PreviousZmm=Game.PlayerZmm;
            var provisions=Game.Progression.Social.Provisions;
            typeof(ArenaRuntime).GetMethod("QueueNpcAction",Flags).Invoke(_runtime,new object[]{NpcAction.Help});TickOnce();
            Assert.AreEqual(provisions-1,Game.Progression.Social.Provisions);
            var mind=ilyan.Mind;Assert.AreEqual(1,mind.Known.Count);Assert.AreEqual(MemoryKind.Help,mind.Known[0].Event.Kind);
            Assert.AreEqual(KnowledgeOrigin.Self,mind.Known[0].Origin);Assert.AreEqual(2000,mind.RelationshipTo("player").Gratitude);
            Assert.AreEqual(ForgeAction.Observe,mind.DecisionState.Action);
            typeof(ArenaRuntime).GetMethod("SaveCharacter",Flags,null,System.Type.EmptyTypes,null).Invoke(_runtime,null);
            // Combat v2 adds its own save section, which moves the save into the section container (AC22).
            string token=PlayerPrefs.GetString(_keys[0]);Assert.IsTrue(token.StartsWith(Game.CombatV2?"AC22|":"AC17|"),token.Substring(0,5));
            Assert.IsTrue(CharacterProgression.TryLoad(token, NativeJourneyMaps, out var loaded));
            Assert.AreEqual(token, loaded.SaveString());
            string controller=mind.Controller.Hash;ulong episode=mind.Known[0].Event.Id;
            ulong hash=Game.ComputeWorldHash();
            var savedTick = Game.CurrentTick;
            int catalogRevision = Game.LootRevision;
            // Awake reopens the saved slot and selects the catalog for the installed resource banks.
            // The helper disables Update before a tick can run in the new scene.
            yield return ReloadEntryCheckpoint();
            Assert.AreEqual(savedTick, Game.CurrentTick, "Cold boot advanced the village before readback");
            Assert.AreEqual(catalogRevision, Game.LootRevision, "Cold boot selected another loot revision");
            Assert.AreEqual(token, Game.Progression.SaveString(), "Cold boot changed canonical save bytes");
            Assert.AreEqual(hash, Game.ComputeWorldHash());
            for(int tick=0;tick<12;tick++)Game.Step();
            typeof(ArenaRuntime).GetMethod("QueueNpcAction",Flags).Invoke(_runtime,new object[]{NpcAction.Greet});TickOnce();
            Assert.That((string)typeof(ArenaRuntime).GetField("_message",Flags).GetValue(_runtime),Does.Contain("Proviant"));
            Assert.AreEqual(controller,Game.Npcs[0].Mind.Controller.Hash);Assert.AreEqual(episode,Game.Npcs[0].Mind.Known[0].Event.Id);
            Assert.AreEqual(System.Numerics.BigInteger.One,Game.Progression.Social.GetMemory(0).HelpfulActions);
            Assert.AreEqual(0,Game.Npcs[1].Mind.Known.Count);
            DungeonProject();yield return null;
            var actor=Find("ARE_NPC_0");if(PassiveArtVisuals.Has("EntryNpc0")||PassiveArtVisuals.Has("Npc0"))Assert.IsNotEmpty(actor.GetComponentsInChildren<SkinnedMeshRenderer>());
            Vector3 toHero=Find("Wanderer").transform.position-actor.transform.position;toHero.y=0;
            Assert.Greater(Vector3.Dot(actor.transform.forward,toHero.normalized),.95f,"Observed social action faces the real player");
            yield return Capture("forge-ilyan-memory-after-load.png");
        }
    }
}
