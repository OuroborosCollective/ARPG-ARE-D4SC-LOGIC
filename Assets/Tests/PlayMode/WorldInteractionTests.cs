using System.Collections;
using System.Linq;
using System.Reflection;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest, Timeout(600000)]
        public IEnumerator WorldInteractionSerachUsesTheCourtRingAndLeavesTheVillagePassageOpen()
        {
            _runtime.enabled = false;
            Assert.AreEqual(3, ArrangeCryptKill().Kills);
            CollectCryptLoot();
            MoveStory(0, 24000);
            CallWorldInteraction("AdvanceCrypt");
            Assert.IsTrue(Game.InCourt);
            yield return null;
            var serach = Find(CourtLore.SerachName);
            Assert.IsNotNull(serach);
            Assert.IsNotNull(Find("Serach_Grabstein"));
            // Serach's own figure: the owner's revised Dochtpilger (2026-12-12) when installed, else the first Pilgerkutte.
            string key = Resources.Load<GameObject>("ARE/Visuals/Serach_Dochtpilger") != null ? "Serach_Dochtpilger" : "Serach_Pilgerkutte";
            string model = "ARE/Visuals/" + key;
#if UNITY_EDITOR
            if (System.IO.File.Exists("Assets/Resources/" + model + ".prefab"))
                Assert.IsNotNull(Resources.Load<GameObject>(model), "The installed private prefab must import and load");
#endif
            if (Resources.Load<GameObject>(model) != null)
            {
                Assert.IsNotNull(serach.transform.Find("Art_" + key), "Use the existing unique figure when installed");
                bool redFlame = false;
                var properties = new MaterialPropertyBlock();
                foreach (var renderer in serach.GetComponentsInChildren<Renderer>())
                {
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        if (materials[i] == null || materials[i].name != "MAT_AW_Dochtpilger_Lantern") continue;
                        renderer.GetPropertyBlock(properties, i);
                        var color = properties.GetColor("_EmissionColor");
                        redFlame |= color.r > .4f && color.r < 1f && color.g < .1f && color.b < .1f;
                    }
                }
                Assert.IsTrue(redFlame, "The private lantern has a dark red memory flame");
            }
            else
            {
                Assert.IsNotNull(Find("Serach_Schleier"));
                Assert.IsNotNull(Find("Serach_Stabkrümmung"));
                Assert.IsNotNull(Find("Serach_Erinnerungsflamme"));
            }
            Assert.IsFalse(Game.CanSpeakToSerach);
            var layout = (ArenaHudLayout)CallWorldInteraction("CurrentHudLayout");
            CallWorldInteraction("RefreshWorldTargets", layout);
            foreach (var target in (IList)WorldRuntimeField("_worldTargets"))
                Assert.AreNotEqual("Serach", target.GetType().GetField("Kind").GetValue(target).ToString());

            Assert.IsTrue(WalkCourt(CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 500, 720));
            Assert.IsTrue(Game.CanSpeakToSerach);
            CallWorldInteraction("UpdatePresentation", 1f);
            var camera = Camera.main.GetComponent<ArenaCameraRig>();
            camera.SnapToTarget();
            string before = Game.Progression.SaveString();
            TapWorldLabel("Serach", 0);
            Assert.AreEqual(CourtLore.SerachGreeting, SerachDialogueLine());
            CallWorldInteraction("UpdateHud");
            Assert.IsFalse(((GameObject)WorldRuntimeField("_hudGameplay")).activeSelf);
            CallWorldInteraction("UpdateWorldCamera");
            camera.AdvancePresentation(.1f);
            Assert.AreEqual(HeroFraming.Dialogue, camera.Framing);
            SelectSerachAnswer("Verlassen");
            Assert.IsNull(WorldRuntimeField("_worldConversation"));
            Assert.AreEqual(before, Game.Progression.SaveString(), "An aborted greeting writes no memory");
            CallWorldInteraction("UpdateHud");
            Assert.IsTrue(((GameObject)WorldRuntimeField("_hudGameplay")).activeSelf);
            CallWorldInteraction("UpdateWorldCamera");
            camera.AdvancePresentation(.1f);
            Assert.AreNotEqual(HeroFraming.Dialogue, camera.Framing);
            camera.SnapToTarget();

            TapWorldLabel("Serach", 0);
            Assert.AreEqual(CourtLore.SerachGreeting, SerachDialogueLine());
            SelectSerachAnswer("Welche Flamme?");
            Assert.AreEqual(before, Game.Progression.SaveString(), "The answer waits for a simulation tick");
            SelectSerachAnswer("Verlassen");
            Assert.IsNotNull(WorldRuntimeField("_worldConversation"), "A queued response cannot be cancelled by another click");
            TickOnce();
            Assert.AreEqual("Die, die du mitgebracht hast.", SerachDialogueLine());
            Assert.IsTrue(Game.Progression.SerachFirstMeeting);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), out var meetingSave));
            Assert.IsTrue(meetingSave.SerachFirstMeeting, "Serach's confirmed meeting is saved");
            ulong frozenTick = Game.CurrentTick;
            SelectSerachAnswer("Ich trage kein Feuer.");
            TickOnce();
            Assert.AreEqual("Noch nicht.", SerachDialogueLine());
            Assert.AreEqual(frozenTick, Game.CurrentTick, "Reading another page leaves the world paused");
            SelectSerachAnswer("Verlassen");
            TapWorldLabel("Serach", 0);
            SelectSerachAnswer("Schweigen");
            TickOnce();
            Assert.AreEqual("Du riechst nach kaltem Stein und ungelebtem Morgen. Das ist selten.", SerachDialogueLine());
            SelectSerachAnswer("Weiter"); TickOnce();
            Assert.AreEqual("Die meisten, die hierherkommen, bringen Blut, Gold oder einen Namen mit.", SerachDialogueLine());
            SelectSerachAnswer("Weiter"); TickOnce();
            Assert.AreEqual("Du bringst Leere.", SerachDialogueLine());
            SelectSerachAnswer("Verlassen");
            TapWorldLabel("Serach", 0);
            SelectSerachAnswer("Wer bist du?");
            TickOnce();
            Assert.AreEqual("Heute? Serach.", SerachDialogueLine());
            SelectSerachAnswer("Weiter"); TickOnce();
            Assert.AreEqual("Gestern war ich ein Sohn, ein Glockengießer, ein Mann mit warmen Händen.", SerachDialogueLine());
            SelectSerachAnswer("Weiter"); TickOnce();
            Assert.AreEqual("Morgen bin ich vielleicht nur noch der Docht in dieser Laterne.", SerachDialogueLine());
            SelectSerachAnswer("Bist du tot?"); TickOnce();
            Assert.AreEqual("Das ist eine Frage für jene, die noch an klare Grenzen glauben.", SerachDialogueLine());
            SelectSerachAnswer("Verlassen");
            TapWorldLabel("Serach", 0);
            SelectSerachAnswer("Was ist dort drinnen?"); TickOnce();
            Assert.AreEqual("Ein Grab, das sich an seinen Besitzer nicht mehr erinnert.", SerachDialogueLine());
            SelectSerachAnswer("Weiter"); TickOnce();
            Assert.AreEqual("Und etwas, das gerade versucht, sich selbst wieder einen Namen zu geben.", SerachDialogueLine());
            SelectSerachAnswer("Verlassen");
            Assert.AreEqual(1, Game.Progression.Social.Forge.Archive.Get("resident.serach").Known.Count(k =>
                k.Event.Context == "serach.first_meeting"), "Reopening cannot duplicate the meeting");

            CrossCourt();
            Assert.IsTrue(Game.IsVillage);
            Assert.IsFalse(Game.CanSpeakToSerach);
        }

        private string SerachDialogueLine() =>
            (string)CallWorldInteraction("WorldDialogueLine", WorldRuntimeField("_worldConversation"));

        private void SelectSerachAnswer(string text)
        {
            CallWorldInteraction("RefreshWorldAnswers");
            var answers = (IList)WorldRuntimeField("_worldAnswers");
            for (int i = 0; i < answers.Count; i++)
                if ((string)answers[i].GetType().GetField("Item1").GetValue(answers[i]) == text)
                {
                    CallWorldInteraction("SelectWorldAnswer", i);
                    return;
                }
            Assert.Fail("Missing Serach reply: " + text);
        }

        [UnityTest]
        public IEnumerator WorldInteractionMaraWaitsForAnExplicitAnswer()
        {
            _runtime.enabled = false;
            Assert.AreEqual(3, ArrangeCryptKill().Kills);
            CollectCryptLoot();
            Game.SetMoveInput(0, 10000);
            for (int i = 0; i < 50 && !Game.AtWorldPassage; i++) Game.Step();
            CallWorldInteraction("AdvanceCrypt");
            CrossCourt();
            Assert.IsTrue(Game.CompleteArrivalScene());
            var compact = new ArenaHudLayout(960f, 540f, new Rect(0f, 0f, 960f, 540f));
            var edge = new Rect(671f, 476f, 110f, 48f);
            Assert.IsFalse(compact.SkillRect(1).Contains(edge.center));
            Assert.IsTrue(compact.OverlapsCombatControl(edge), "Skill 1 covers only the upper right of the speaker label");
            Assert.IsFalse(compact.OverlapsCombatControl(new Rect(544f, 476f, 110f, 48f)));
            var mara = Game.Npcs.Find(n => n.Id == SocialLedger.MaraNpcId);
            // Put the player on the village side of the conversation after the real region transition.
            StandNearWorldNpc(mara);
            Assert.IsTrue(Game.CanTalkToWorldNpc(mara.Id));
            // Arrange an empty place in the camp for the real ration transaction.
            int stock = Game.Progression.Social.CampProvisions;
            Assert.IsTrue(Game.CanDonateCampRation);
            CallWorldInteraction("UpdatePresentation", 1f);
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            Assert.IsNull(WorldRuntimeField("_worldConversation"), "Approach alone never opens a dialogue");

            string before = Game.Progression.SaveString();
            TapWorldLabel("Npc", mara.Id);
            Assert.AreEqual(before, Game.Progression.SaveString(), "Opening the dialogue cannot accept a quest or spend a ration");
            object maraTarget = WorldRuntimeField("_worldConversation");
            string beforeDialogue = (string)CallWorldInteraction("WorldDialogueLine", maraTarget);
            StringAssert.Contains("Ration", beforeDialogue);
            CallWorldInteraction("UpdateHud");
            Assert.IsFalse(((GameObject)WorldRuntimeField("_hudGameplay")).activeSelf);
            CallWorldInteraction("UpdateWorldCamera");
            var camera = Camera.main.GetComponent<ArenaCameraRig>();
            camera.AdvancePresentation(.1f);
            Assert.AreEqual(HeroFraming.Dialogue, camera.Framing);

            CallWorldInteraction("RefreshWorldAnswers");
            var answers = (IList)WorldRuntimeField("_worldAnswers");
            CallWorldInteraction("SelectWorldAnswer", answers.Count - 1);
            Assert.IsNull(WorldRuntimeField("_pendingWorldInteraction"));
            Assert.AreEqual(before, Game.Progression.SaveString(), "Leaving the dialogue must leave the save unchanged");
            CallWorldInteraction("UpdateHud");
            Assert.IsTrue(((GameObject)WorldRuntimeField("_hudGameplay")).activeSelf);
            CallWorldInteraction("UpdateWorldCamera");
            camera.AdvancePresentation(.1f);
            Assert.AreNotEqual(HeroFraming.Dialogue, camera.Framing);

            TapWorldLabel("Npc", mara.Id);
            CallWorldInteraction("RefreshWorldAnswers");
            int donation = -1;
            for (int i = 0; i < answers.Count; i++)
                if ((string)answers[i].GetType().GetField("Item1").GetValue(answers[i]) == "Eine Ration übergeben")
                    donation = i;
            Assert.GreaterOrEqual(donation, 0);
            CallWorldInteraction("SelectWorldAnswer", donation);
            _runtime.enabled = true;
            for (int frame = 0; frame < 120 && Game.Progression.Social.CampProvisions == stock; frame++) yield return null;
            Assert.AreEqual(stock + 1, Game.Progression.Social.CampProvisions);
            Assert.AreNotEqual(beforeDialogue, (string)CallWorldInteraction("WorldDialogueLine", maraTarget));
            Assert.IsNull(WorldRuntimeField("_worldConversation"));
        }

        [UnityTest]
        public IEnumerator WorldInteractionBreaksTheTappedVaseAndKeepsTheHud()
        {
            _runtime.enabled = false;
            Assert.AreEqual(3, ArrangeCryptKill().Kills);
            CollectCryptLoot();
            Game.SetMoveInput(0, 10000);
            for (int i = 0; i < 50 && !Game.AtWorldPassage; i++) Game.Step();
            CallWorldInteraction("AdvanceCrypt");
            // Authoritative foot positions are deliberately arranged for the two-vase overlap.
            SetWorldPosition(KilnYard.SideGateXmm - 400, KilnYard.SideGateZmm);
            var yard = Game.TryEnterKilnYard();
            Assert.IsNotNull(yard);
            CallWorldInteraction("InstallNewRun", yard, "Brennerhof");
            SetWorldPosition(-3950, -5700);
            CallWorldInteraction("UpdatePresentation", 1f);
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            Assert.AreEqual(0, Game.NearKilnVase.Value.Id);
            TapWorldLabel("Vase", 1);
            Assert.IsNull(WorldRuntimeField("_worldConversation"), "Vases are a direct action");
            _runtime.enabled = true;
            for (int frame = 0; frame < 120 && !Game.Progression.KilnVaseBroken(1); frame++) yield return null;
            Assert.IsTrue(Game.Progression.KilnVaseBroken(1));
            Assert.IsFalse(Game.Progression.KilnVaseBroken(0));
            Assert.IsTrue(((GameObject)WorldRuntimeField("_hudGameplay")).activeSelf);
        }

        [UnityTest]
        public IEnumerator WorldInteractionCollectsASupplyAndFindsTheRoadMarker()
        {
            _runtime.enabled = false;
            Assert.AreEqual(3, ArrangeCryptKill().Kills);
            var drop = Game.Progression.Supplies.Ground[0];
            long startX = Game.PlayerXmm, startZ = Game.PlayerZmm;
            SetWorldPosition(drop.Xmm, drop.Zmm - 1200);
            CallWorldInteraction("UpdatePresentation", 1f);
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            var provisions = Game.Progression.Social.Provisions;
            TapWorldLabel("Supplies", drop.Id);
            _runtime.enabled = true;
            for (int frame = 0; frame < 120 && Game.Progression.Social.Provisions == provisions; frame++) yield return null;
            Assert.AreEqual(provisions + drop.Bag.Rations, Game.Progression.Social.Provisions);
            Assert.IsFalse(Game.CanTakeWorldSupply(drop));
            Assert.IsNull(WorldRuntimeField("_worldConversation"));

            _runtime.enabled = false;
            SetWorldPosition(startX, startZ);
            CollectCryptLoot();
            SetWorldPosition(0, ArenaSimulation.PassageZmm);
            CallWorldInteraction("AdvanceCrypt");
            CrossCourt();
            Assert.IsTrue(Game.CompleteArrivalScene());
            StandNearWorldNpc(Game.Npcs.Find(n => n.Id == 0));
            Assert.IsTrue(Game.ActOnHunger(HungerAction.HearIlyan).Accepted);
            SetWorldPosition(0, ArenaSimulation.PassageZmm);
            CallWorldInteraction("AdvanceCrypt");
            Assert.AreEqual(3, Game.Progression.EntryAct);
            SetWorldPosition(0, 21000);
            MoveStory(0, ArenaSimulation.PassageZmm);
            CallWorldInteraction("UpdatePresentation", 1f);
            var gate = ((Transform)WorldRuntimeField("_worldPassage")).gameObject;
            Assert.IsTrue(gate.activeSelf, "The road to the mill needs a visible landmark before the clue is found");
            CallWorldInteraction("UpdateHud");
            var message = (UnityEngine.UI.Text)WorldRuntimeField("_hudMessage");
            StringAssert.Contains("Verband am Wegzeichen", message.text);
            CollectionAssert.DoesNotContain((HungerAction[])CallWorldInteraction("StoryActions"), HungerAction.InspectTrail);
            string lockedSave = PlayerPrefs.GetString(_keys[0]);
            Assert.IsTrue(Game.AtWorldPassage);
            CallWorldInteraction("AdvanceCrypt");
            Assert.AreEqual(3, Game.Progression.EntryAct);
            Assert.AreEqual(lockedSave, PlayerPrefs.GetString(_keys[0]), "A locked passage cannot install a new checkpoint");

            SetWorldPosition(0, -3200);
            CallWorldInteraction("UpdatePresentation", 1f);
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            Assert.IsTrue(Game.TryGetWorldStorySite(HungerAction.InspectTrail, out long x, out long z, out _));
            CollectionAssert.Contains((HungerAction[])CallWorldInteraction("StoryActions"), HungerAction.InspectTrail);
            Vector3 bandage = Find("AshRoad_Bandage").transform.position;
            Assert.AreEqual(bandage.x, x * .001f, .001f);
            Assert.AreEqual(bandage.z, z * .001f, .001f);
            TapWorldLabel("Story", (int)HungerAction.InspectTrail);
            _runtime.enabled = true;
            for (int frame = 0; frame < 120 && Game.Progression.HungerStage == 1; frame++) yield return null;
            Assert.AreEqual(2, Game.Progression.HungerStage);
            Assert.IsFalse(Game.TryGetWorldStorySite(HungerAction.InspectTrail, out _, out _, out _));
            Assert.IsTrue(((GameObject)WorldRuntimeField("_hudGameplay")).activeSelf);

            _runtime.enabled = false;
            SetWorldPosition(0, 21000);
            CallWorldInteraction("UpdateHud");
            StringAssert.DoesNotContain("Verband am Wegzeichen", message.text);
            Assert.IsTrue(gate.activeSelf, "The open road uses the same landmark");
            MoveStory(0, ArenaSimulation.PassageZmm);
            _runtime.enabled = true;
            for (int frame = 0; frame < 120 && Game.Progression.EntryAct == 3; frame++) yield return null;
            Assert.AreEqual(4, Game.Progression.EntryAct);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), out var saved));
            Assert.AreEqual(4, saved.EntryAct);
            Assert.AreEqual(2, saved.HungerStage);
            yield return ReloadEntryCheckpoint();
            Assert.AreEqual(4, Game.Progression.EntryAct);
            Assert.IsFalse(Game.TryGetWorldStorySite(HungerAction.InspectTrail, out _, out _, out _));
        }

        [UnityTest]
        public IEnumerator PublishedRoadAndMillOuterGroundUsesRealSlotsAndColdResume()
        {
            _runtime.enabled = false;
            EnterVillageAfterScene();
            StandNearWorldNpc(Game.Npcs.Find(n => n.Id == 0));
            Assert.IsTrue(Game.ActOnHunger(HungerAction.HearIlyan).Accepted);
            MoveStory(0, ArenaSimulation.PassageZmm);
            TravelStory();
            string lastLegacySave = PlayerPrefs.GetString(_keys[0]);
            foreach (int act in new[] { 3, 4 })
            {
                Assert.AreEqual(act, Game.Progression.EntryAct);
                Assert.IsNotNull(Game.RegionalMap);
                long lane = 0;
                bool found = false;
                for (long x = -20000; x <= 20000 && !found; x += 2000)
                {
                    found = true;
                    for (long z = -21000; z >= -82000; z -= 250)
                        if (!Game.CanStand(x, z)) { found = false; break; }
                    if (found) lane = x;
                }
                Assert.IsTrue(found);
                MoveStory(lane, -21000);
                foreach (int z in new[] { -41000, -61000, -81000 }) MoveStory(lane, z);
                CallWorldInteraction("UpdatePresentation", 1f);
                var hero = (Transform)WorldRuntimeField("_hero");
                var terrain = Find("WorldForge_" + (act == 3 ? RegionNetwork.Aschenstrasse : RegionNetwork.AlteMuehle));
                Assert.IsNotNull(terrain);
                var collider = terrain.AddComponent<MeshCollider>();
                collider.sharedMesh = terrain.GetComponent<MeshFilter>().sharedMesh;
                Physics.SyncTransforms();
                Assert.IsTrue(collider.Raycast(new Ray(hero.position + 40f * Vector3.up, Vector3.down), out var hit, 90f));
                Assert.That(hero.position.y - 1.05f, Is.EqualTo(hit.point.y).Within(.003f));
                Assert.Greater(hit.point.y, 0f);
                var save = typeof(ArenaRuntime).GetMethod("SaveCharacter", Flags, null, System.Type.EmptyTypes, null);
                save.Invoke(_runtime, null);
                long xAtSave = Game.PlayerXmm, zAtSave = Game.PlayerZmm;
                string regional = PlayerPrefs.GetString(_keys[2]);
                Assert.That(regional, Does.StartWith("AC23|1|"));
                Assert.AreEqual(lastLegacySave, PlayerPrefs.GetString(_keys[0]));
                yield return ReloadEntryCheckpoint();
                Assert.AreEqual(xAtSave, Game.PlayerXmm);
                Assert.AreEqual(zAtSave, Game.PlayerZmm);
                Assert.AreEqual(regional, Game.Progression.SaveString());
                if (act == 4)
                {
                    Game.SetMoveInput(0, 10000); Game.Step();
                    save.Invoke(_runtime, null);
                    Assert.AreEqual(regional, PlayerPrefs.GetString(_keys[3]));
                    PlayerPrefs.SetString(_keys[2], "AC23|broken");
                    PlayerPrefs.Save();
                    yield return ReloadEntryCheckpoint();
                    Assert.AreEqual(regional, Game.Progression.SaveString(), "An intact regional backup restores the previous outer pose.");
                    Assert.AreEqual(lastLegacySave, PlayerPrefs.GetString(_keys[0]));
                }
                for (long z = zAtSave + 15000; z < -21000; z += 15000) MoveStory(lane, z);
                MoveStory(lane, -21000); MoveStory(0, -21000);
                if (act == 3)
                {
                    MoveStory(ArenaSimulation.AshRoadBandageXmm, ArenaSimulation.AshRoadBandageZmm - 1300);
                    Assert.IsTrue(Game.ActOnHunger(HungerAction.InspectTrail).Accepted);
                    MoveStory(0, ArenaSimulation.PassageZmm);
                    TravelStory();
                }
            }
        }

        [UnityTest]
        public IEnumerator MillShortcutOpensAfterTheBedsAndSavesTheVillageReturn()
        {
            EnterVillageAfterScene();
            StandNearWorldNpc(Game.Npcs.Find(n => n.Id == 0));
            Assert.IsTrue(Game.ActOnHunger(HungerAction.HearIlyan).Accepted);
            MoveStory(0, ArenaSimulation.PassageZmm);
            TravelStory();
            Assert.AreEqual(3, Game.Progression.EntryAct);
            MoveStory(ArenaSimulation.AshRoadBandageXmm, ArenaSimulation.AshRoadBandageZmm - 1300);
            Assert.IsTrue(Game.ActOnHunger(HungerAction.InspectTrail).Accepted);
            MoveStory(0, ArenaSimulation.PassageZmm);
            TravelStory();
            Assert.AreEqual(4, Game.Progression.EntryAct);

            MoveStory(0, 14400);
            MoveStory(-13800, 14400);
            CallWorldInteraction("UpdatePresentation", 1f);
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            var layout = (ArenaHudLayout)CallWorldInteraction("CurrentHudLayout");
            CallWorldInteraction("RefreshWorldTargets", layout);
            foreach (object target in (IList)WorldRuntimeField("_worldTargets"))
                Assert.AreNotEqual("MillShortcut", target.GetType().GetField("Kind").GetValue(target).ToString());
            Assert.AreEqual(4, Game.Progression.EntryAct, "Approaching the locked way does not carry the player anywhere");

            MoveStory(0, 14400);
            MoveStory(0, -2000);
            MoveStory(-4000, -2000);
            Assert.IsTrue(Game.ActOnHunger(HungerAction.InspectShelter).Accepted);
            MoveStory(0, -2000);
            MoveStory(0, ArenaSimulation.ReturnPassageZmm);
            TravelStory();
            MoveStory(0, ArenaSimulation.ReturnPassageZmm);
            TravelStory();
            Assert.AreEqual(2, Game.Progression.EntryAct);
            StandNearWorldNpc(Game.Npcs.Find(n => n.Id == 0));
            Assert.IsTrue(Game.ActOnHunger(HungerAction.Protect).Accepted);
            MoveStory(0, ArenaSimulation.PassageZmm);
            TravelStory();
            MoveStory(0, ArenaSimulation.PassageZmm);
            TravelStory();
            Assert.AreEqual(4, Game.Progression.EntryAct);
            MoveStory(0, 5000);
            MoveStory(-4000, 5000);
            Assert.IsTrue(Game.ActOnHunger(HungerAction.InspectBeds).Accepted);
            Assert.AreEqual(4, Game.Progression.HungerStage);

            MoveStory(-4000, 14400);
            MoveStory(-13800, 14400);
            CallWorldInteraction("UpdatePresentation", 1f);
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            Assert.IsFalse(Game.AtAnyPassage, "The ordinary exits must keep their own triggers");
            Assert.IsNotNull(Find("OldMill_Shortcut_Waymark"), "The unlocked shortcut needs a physical waymark");
            var supplies = Game.Progression.Social.Provisions;
            TapWorldLabel("MillShortcut", 0);
            Assert.AreEqual(4, Game.Progression.EntryAct, "The selected route waits for the authoritative tick");
            TickOnce();
            Assert.AreEqual(2, Game.Progression.EntryAct);
            Assert.AreEqual(4, Game.Progression.HungerStage);
            Assert.AreEqual(HungerChoice.Protect, Game.Progression.SupplyChoice);
            Assert.AreEqual(supplies, Game.Progression.Social.Provisions);
            Assert.IsFalse(Game.AtAnyPassage);
            string token = PlayerPrefs.GetString(_keys[0]);
            Assert.IsTrue(CharacterProgression.TryLoad(token, NativeJourneyMaps, out var saved));
            Assert.AreEqual(2, saved.EntryAct);
            Assert.AreEqual(4, saved.HungerStage);
            Assert.AreEqual(HungerChoice.Protect, saved.SupplyChoice);
            yield return ReloadEntryCheckpoint();
            Assert.AreEqual(2, Game.Progression.EntryAct);
            Assert.AreEqual(HungerChoice.Protect, Game.Progression.SupplyChoice);
        }

        private void StandNearWorldNpc(NpcAgent npc)
        {
            Assert.IsNotNull(npc);
            foreach (var offset in new[] { (0, -1400), (-1400, 0), (1400, 0), (0, 1400) })
            {
                long x = npc.Xmm + offset.Item1, z = npc.Zmm + offset.Item2;
                if (!Game.CanStand(x, z)) continue;
                SetWorldPosition(x, z);
                if (Game.CanTalkToWorldNpc(npc.Id)) return;
            }
            Assert.Fail("The conversation fixture needs a walkable point in sight of the NPC");
        }

        private object CallWorldInteraction(string name, params object[] args) =>
            typeof(ArenaRuntime).GetMethod(name, Flags).Invoke(_runtime, args);

        private object WorldRuntimeField(string name) => typeof(ArenaRuntime).GetField(name, Flags).GetValue(_runtime);

        private void SetWorldPosition(long x, long z)
        {
            foreach (string name in new[] { "PlayerXmm", "PrevPlayerXmm" })
                typeof(ArenaSimulation).GetProperty(name).SetValue(Game, x);
            foreach (string name in new[] { "PlayerZmm", "PrevPlayerZmm" })
                typeof(ArenaSimulation).GetProperty(name).SetValue(Game, z);
        }

        private void TapWorldLabel(string kind, int id)
        {
            var layout = (ArenaHudLayout)CallWorldInteraction("CurrentHudLayout");
            CallWorldInteraction("RefreshWorldTargets", layout);
            foreach (object target in (IList)WorldRuntimeField("_worldTargets"))
            {
                var type = target.GetType();
                if (type.GetField("Kind").GetValue(target).ToString() != kind ||
                    (int)type.GetField("Id").GetValue(target) != id) continue;
                var hit = (Rect)type.GetField("Hit").GetValue(target);
                Assert.GreaterOrEqual(hit.height, 48f, "The target must have a usable touch label");
                Vector2 point = hit.center;
                Vector2 screen = new Vector2(layout.SafeArea.xMin + point.x * layout.Scale,
                    layout.SafeArea.yMax - point.y * layout.Scale);
                Assert.IsTrue((bool)CallWorldInteraction("TryTapWorldTarget", screen, point));
                return;
            }
            Assert.Fail("Missing visible interaction: " + kind + " " + id);
        }
    }
}
