using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest] public IEnumerator AschenzollOriginalEvidenceSurvivesNativeSaveAndPersonalReport()
        { yield return VerifyAschenzoll(false); }
        [UnityTest] public IEnumerator AschenzollReleasedCargoRequiresActualUpperRampInspection()
        { yield return VerifyAschenzoll(true); }

        [UnityTest]
        public IEnumerator WaystoneTravellersGiveReadOnlyDirectionsAtTheRealStation()
        {
            var guard = Resources.Load<GameObject>("ARE/Visuals/Waystone/PeasantMale");
            var guide = Resources.Load<GameObject>("ARE/Visuals/Waystone/RangerFemale");
            if (guard == null && guide == null) Assert.Ignore("Requires the two private Waystone Travellers prefabs.");
            Assert.IsNotNull(guard, "Both private Waystone variants must be present.");
            Assert.IsNotNull(guide, "Both private Waystone variants must be present.");
            InstallJourneyStationFixture();
            Game.Progression.UseCombatV2(); // Use the current station save contract, like the Nordwechsel fixture below.
            yield return null;
            Assert.IsTrue(Game.InAschenzoll);
            VerifyActor("PeasantMale", -4000, 6200);
            VerifyActor("RangerFemale", -10750, -6300);

            bool priorLanguage = UiText.English;
            try
            {
                MoveStory(-3200, 5250); DungeonProject();
                Read(0, false, "Das Frachtpult steht vor dem Unterstand. Lass den Fußweg neben den Schienen frei.");
                MoveStory(-9600, -6300); DungeonProject();
                Read(1, true, "The west path leads to the ferry pier for Rotwellen. Beyond the harbour, take the north gate towards Klippenburg.");

                typeof(ArenaRuntime).GetMethod("SaveCharacter", Flags, null, System.Type.EmptyTypes, null).Invoke(_runtime, null);
                string station = PlayerPrefs.GetString(_keys[0]);
                Assert.IsTrue(CharacterProgression.TryLoad(station, NativeJourneyMaps, out var saved));
                yield return ReloadEntryCheckpoint();
                Assert.IsTrue(Game.InAschenzoll);
                Assert.IsTrue(Game.Progression.Freight.Reported);
                Assert.AreEqual(saved.Freight.Choice, Game.Progression.Freight.Choice);
                VerifyActor("PeasantMale", -4000, 6200);
                VerifyActor("RangerFemale", -10750, -6300);
                MoveStory(-10000, -4000); MoveStory(-18000, -4000);
                Assert.AreEqual(FjordPlace.HarbourRoad, Game.FjordPlace, "The existing ferry route stays walkable.");
                Assert.IsFalse((bool)CallWorldInteraction("CanSpeakToWaystoneTraveller", 1), "The station ring is not usable from the ferry.");
            }
            finally { UiText.SetEnglish(priorLanguage, false); }

            void VerifyActor(string model, long x, long z)
            {
                Assert.IsTrue(Game.CanStand(x, z));
                string name = "Aschenzoll_Waystone_" + model;
                var actor = Find(name);
                Assert.IsNotNull(actor, "The accepted passive visual is present: " + name);
                Assert.That(actor.transform.position.x, Is.EqualTo(x * .001f).Within(.001f));
                Assert.That(actor.transform.position.z, Is.EqualTo(z * .001f).Within(.001f));
                Assert.IsEmpty(actor.GetComponentsInChildren<Collider>(true));
                Assert.IsNotEmpty(actor.GetComponentsInChildren<SkinnedMeshRenderer>());
                var animators = actor.GetComponentsInChildren<Animator>();
                Assert.IsTrue(animators.Any(a => a.enabled && !a.applyRootMotion && PassiveArtVisuals.HasPlayableClip(a.runtimeAnimatorController)),
                    "A complete Generic rig retains a valid authored idle without root motion: " + model);
            }

            void Read(int id, bool english, string expected)
            {
                UiText.SetEnglish(english, false);
                Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
                string progress = Game.Progression.SaveString();
                string checkpoint = PlayerPrefs.GetString(_keys[0]);
                ulong hash = Game.ComputeWorldHash();
                TapWorldLabel("WaystoneTraveller", id);
                object dialogue = WorldRuntimeField("_worldConversation");
                Assert.IsNotNull(dialogue);
                Assert.AreEqual(expected, CallWorldInteraction("WorldDialogueLine", dialogue));
                CallWorldInteraction("RefreshWorldAnswers");
                CallWorldInteraction("SelectWorldAnswer", 0);
                Assert.IsNull(WorldRuntimeField("_worldConversation"));
                Assert.AreEqual(progress, Game.Progression.SaveString());
                Assert.AreEqual(checkpoint, PlayerPrefs.GetString(_keys[0]));
                Assert.AreEqual(hash, Game.ComputeWorldHash(), "A direction does not advance, reward, or mutate the simulation.");
            }
        }

        [UnityTest]
        public IEnumerator NordwechselCommitsChapterTwoBeforeSwitchAndRestoresItInAshenEntry()
        {
            // Arrange the already reported prologue. Walk the new passage, write and reload through the real client.
            InstallJourneyStationFixture();
            Game.Progression.UseCombatV2();
            typeof(ArenaRuntime).GetMethod("SaveCharacter", Flags, null, System.Type.EmptyTypes, null).Invoke(_runtime, null);
            // Both ends use the entry scene's real seed, loot catalog and Forge population binding.
            yield return ReloadEntryCheckpoint();
            Assert.IsTrue(Game.InAschenzoll);
            MoveStory(-9500, 12500);
            DungeonProject();
            CaptureNordwechselFrame("aschenzoll-nordbogen");
            MoveStory(-9500, 18000);
            typeof(ArenaRuntime).GetMethod("SaveCharacter", Flags, null, System.Type.EmptyTypes, null)
                .Invoke(_runtime, null);
            var source = Game;
            ulong sourceHash = source.ComputeWorldHash();
            string station = PlayerPrefs.GetString(_keys[0]);
            TravelStory();
            Assert.AreEqual(2, Game.ChapterId, "The second, spatially distinct northern arch must lead to Ember Rift.");
            Assert.AreNotSame(source, Game);
            Assert.AreEqual(sourceHash, source.ComputeWorldHash(), "Travel must keep the source world replayable.");
            Assert.AreNotEqual(sourceHash, Game.ComputeWorldHash());
            Assert.AreEqual(station, PlayerPrefs.GetString(_keys[1]), "The last valid station checkpoint is the backup.");
            string destination = PlayerPrefs.GetString(_keys[0]);
            Assert.IsTrue(CharacterProgression.TryLoad(destination, NativeJourneyMaps, out var saved));
            Assert.AreEqual(Game.Progression.StableHash, saved.StableHash);
            Assert.AreEqual("2", saved.UnlockedCryptDepth.ToString());
            Assert.IsTrue(saved.Freight.Reported);
            Assert.AreEqual(FreightChoice.Secured, saved.Freight.Choice);
            yield return null;
            Assert.IsNotNull(Find("Ember_Rift_Causeway"));
            Assert.IsNotNull(Find("Ember_Rift_Boss_Dais"));
            Assert.That(ArenaRuntime.DisplayChapterName(Game), Does.Contain("Glutklamm"));
            Assert.IsNull(Find("Aschenzoll_EmptyFreightCart"));
            DungeonProject();
            var published = Resources.Load<AshenFadenwerkText>(AshenFadenwerkText.ResourceName);
            Assert.IsTrue(published.NordwechselValid);
            var tracker = (UnityEngine.UI.Text)typeof(ArenaRuntime).GetField("_hudObjective", Flags).GetValue(_runtime);
            Assert.AreEqual(published.nordwechselObjectives[0], tracker.text, "The regular quest tracker uses the published Warden objective.");
            CaptureNordwechselFrame("glutklamm-causeway");

            // Recreate the actual entry runtime and let Awake read PlayerPrefs again.
            yield return ReloadEntryCheckpoint();
            Assert.AreEqual(2, Game.ChapterId);
            Assert.AreEqual(saved.StableHash, Game.Progression.StableHash);
            Assert.AreEqual(destination, Game.Progression.SaveString());
            Assert.IsNotNull(Find("Ember_Rift_Causeway"));
            var warden = Game.Monsters.Single(m => m.Kind == 3);
            for (int i = 0; i < 200 && warden.BossWindupTicks == 0 && !Game.GameOver; i++)
            {
                Game.SetMoveInput((warden.Xmm - Game.PlayerXmm) * 10, (warden.Zmm - Game.PlayerZmm) * 10);
                Game.Step();
            }
            Assert.AreEqual(8, warden.BossWindupTicks);
            DungeonProject();
            var warning = Find("Ember_Warden_Telegraph");
            Assert.IsNotNull(warning);
            Assert.IsTrue(warning.activeInHierarchy);
            var ring = warning.GetComponent<LineRenderer>();
            Assert.IsTrue(ring.loop);
            for (int i = 0; i < ring.positionCount; i++)
            {
                var vertex = ring.GetPosition(i);
                Assert.That(new Vector2(vertex.x, vertex.z).magnitude,
                    Is.EqualTo(ArenaSimulation.EmberPulseRadiusMm * .001f).Within(.005f));
            }
            CaptureNordwechselFrame("glutklamm-warden");
            int health = warden.Health;
            for (int i = 0; i < 120 && !Game.GameOver && warden.Health == health; i++)
            {
                Game.SetMoveInput((warden.Xmm - Game.PlayerXmm) * 10, (warden.Zmm - Game.PlayerZmm) * 10);
                Game.ActivateSkill(0);
                Game.Step();
            }
            Assert.Less(warden.Health, health, "A normal combat ability can hit the chapter boss.");
        }

        [UnityTest]
        public IEnumerator NordwechselReadbackFailureKeepsTheStationWorldActive()
        {
            InstallJourneyStationFixture();
            // A real previously visited forest binds this save to the shipped map catalog.
            MoveStory(0, 18000);
            TravelStory();
            Assert.IsTrue(Game.InJourney);
            var route = Game.JourneyGeometry;
            JourneyNativeWalk(route.ReturnX, route.ReturnZ, false);
            TravelStory();
            Assert.IsTrue(Game.InAschenzoll);
            MoveStory(-9500, 18000);
            var station = Game;
            string previousCheckpoint = PlayerPrefs.GetString(_keys[0]);
            string previousBackup = PlayerPrefs.GetString(_keys[1]);
            var field = typeof(ArenaRuntime).GetField("_journeyMaps", Flags);
            var maps = field.GetValue(_runtime);
            try
            {
                // The simulation retains its correct catalog. The independent persistence reader loses it.
                field.SetValue(_runtime, null);
                LogAssert.Expect(LogType.Error, "ARPG character save readback failed; no further overwrites allowed.");
                TravelStory();
                Assert.AreSame(station, Game);
                Assert.AreEqual("1", Game.CryptDepth.ToString());
                Assert.AreEqual(previousCheckpoint, PlayerPrefs.GetString(_keys[0]));
                Assert.AreEqual(previousBackup, PlayerPrefs.GetString(_keys[1]));
                Assert.IsTrue((bool)typeof(ArenaRuntime).GetField("_storageFault", Flags).GetValue(_runtime));
            }
            finally { field.SetValue(_runtime, maps); }
            yield return null;
        }

        private IEnumerator ReloadEntryCheckpoint()
        {
            Assert.IsTrue(UnityEngine.SceneManagement.SceneManager.SetActiveScene(_previous));
            yield return UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(_scene);
            _scene = UnityEngine.SceneManagement.SceneManager.CreateScene("AshenEntry");
            Assert.IsTrue(UnityEngine.SceneManagement.SceneManager.SetActiveScene(_scene));
            _runtime = new GameObject("Entry_Checkpoint").AddComponent<ArenaRuntime>();
            _runtime.enabled = false;
        }

        private void CaptureNordwechselFrame(string name)
        {
            var directory = System.Environment.GetEnvironmentVariable("ASHEN_NORDWECHSEL_OUTPUT");
            if (string.IsNullOrEmpty(directory)) return;
            var camera = Camera.main;
            var rig = camera.GetComponent<ArenaCameraRig>();
            // Let the gameplay camera settle in its current context while the sampled Core tick stays fixed.
            for (int i = 0; i < 40; i++) rig.AdvancePresentation(.05f);
            System.IO.Directory.CreateDirectory(directory);
            var frame = RenderArea(camera, System.IO.Path.Combine(directory, name + ".png"));
            UnityEngine.Object.Destroy(frame);
        }

        private IEnumerator VerifyAschenzoll(bool release)
        {
            InstallWoodlandFixture();Game.Progression.Social.EnableForge();
            // Returning from a loot sweep can encounter another live group. Finish that encounter too.
            for(int sweep=0;sweep<32;sweep++)
            {
                WoodlandWalk(-36000,0);
                if(Game.GroundLoot.Count==0)break;
                while(Game.GroundLoot.Count>0){var drop=Game.GroundLoot[0];WoodlandWalk(drop.Xmm,drop.Zmm);Game.TryCollectLoot();}
                while(Game.GroundSupplies.Count>0){var bag=Game.GroundSupplies[0];WoodlandWalk(bag.Xmm,bag.Zmm);Game.TryCollectLoot();} // loot revision 2: bags too
            }
            Assert.AreEqual(0,Game.GroundLoot.Count,"All encounter loot secured before cave travel");
            Assert.AreEqual(9,Game.WoodlandPassage);
            Assert.IsTrue(CharacterProgression.TryLoad(Game.Progression.SaveString(),out _),"Forest checkpoint is valid before cave travel");
            TravelStory();yield return null;
            Assert.AreEqual(9,Game.Progression.EntryAct,"Reach the cave through the real loot-gated passage");
            MoveStory(0,5000);yield return StoryAction(HungerAction.InspectCubs);
            yield return StoryAction(HungerAction.SpareCubs);
            Assert.AreEqual(CubChoice.Spared,Game.Progression.Woodland.Choice);
            MoveStory(0,-18000);TravelStory();yield return null;
            // The existing forest route is walked and fought; the actual travel adapter owns arrival and saving.
            WoodlandWalk(0,48000);
            while(Game.GroundLoot.Count>0){var loot=Game.GroundLoot[0];WoodlandWalk(loot.Xmm,loot.Zmm);Game.TryCollectLoot();}
                while(Game.GroundSupplies.Count>0){var bag=Game.GroundSupplies[0];WoodlandWalk(bag.Xmm,bag.Zmm);Game.TryCollectLoot();} // loot revision 2: bags too
            WoodlandWalk(0,48000);TravelStory();yield return null;
            Assert.IsTrue(Game.InAschenzoll);
            Assert.That(Game.HungerObjective,Does.StartWith(Game.FreightObjective));
            Assert.That(Game.HungerObjective,Does.Contain("Mara"),"Optional cub follow-up remains visible");
            MoveStory(-5000,-12000);yield return StoryAction(HungerAction.InspectFreightNotice);
            MoveStory(13500,-4000);yield return StoryAction(HungerAction.InspectFreightCage);
            var cart=Find("Aschenzoll_EmptyFreightCart");Assert.IsNotNull(cart);
            Assert.IsEmpty(cart.GetComponentsInChildren<SkinnedMeshRenderer>(),"The cage contains no prisoner or animal");
            MoveStory(-3000,-1000);yield return StoryAction(HungerAction.ReadFreightManifest);
            var actions=(HungerAction[])typeof(ArenaRuntime).GetMethod("HungerActions",Flags).Invoke(_runtime,null);
            CollectionAssert.AreEquivalent(new[]{HungerAction.SecureFreight,HungerAction.ReleaseFreight},actions);
            yield return StoryAction(release?HungerAction.ReleaseFreight:HungerAction.SecureFreight);
            Assert.IsFalse(Game.Progression.Freight.EvidenceReady);
            Assert.IsFalse(Game.ActOnHunger(release?HungerAction.SecureFreight:HungerAction.ReleaseFreight).Accepted);
            if(release)
            {
                for(int tick=0;tick<12;tick++)Game.Step();
                typeof(ArenaRuntime).GetMethod("SaveCharacter",Flags,null,System.Type.EmptyTypes,null).Invoke(_runtime,null);
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]),out var mid));
                int at=Game.Progression.Freight.MotionTicks;
                var resumed=new ArenaSimulation(71,mid,1,LootCatalog.Version1);
                typeof(ArenaRuntime).GetMethod("InstallNewRun",Flags).Invoke(_runtime,new object[]{resumed,"Weiterfahrt geladen"});yield return null;
                Assert.AreEqual(at,Game.Progression.Freight.MotionTicks);
                MoveStory(13500,14000);
                for(int tick=0;tick<100;tick++)Game.Step();
                Assert.IsFalse(Game.Progression.Freight.ArrivalInspected);
                yield return StoryAction(HungerAction.InspectFreightArrival);
                Assert.IsTrue(Game.Progression.Freight.ArrivalInspected);Assert.IsFalse(Game.Progression.Freight.OriginalCollected);
            }
            else
            {
                yield return StoryAction(HungerAction.TakeFreightOriginal);
                MoveStory(11000,14000);MoveStory(11000,-4000);
                Assert.AreEqual(0,Game.Progression.Freight.MotionTicks);
                Assert.IsTrue(Game.Progression.Freight.OriginalCollected);
            }
            DungeonProject();yield return null;
            cart=Find("Aschenzoll_EmptyFreightCart");Assert.AreEqual(Game.Progression.Freight.CargoZ/1000f,cart.transform.position.z,.001f);
            Assert.IsFalse(Find("Freight_OriginalManifest").activeSelf);
            string unchanged=Game.Progression.SaveString();DungeonProject();Assert.AreEqual(unchanged,Game.Progression.SaveString(),"Projection cannot move cargo or change evidence");
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            yield return Capture(release?"aschenzoll-upper-ramp.png":"aschenzoll-secured-empty-cage.png");
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]),out var saved));Assert.IsTrue(saved.Freight.EvidenceReady);
            // Isolate local reporting from already covered forest combat; no travel fact or evidence is invented.
            typeof(CharacterProgression).GetMethod("TravelHunger",Flags).Invoke(saved,new object[]{2,false});
            var village=new ArenaSimulation(71,saved,1,LootCatalog.Version1);
            typeof(ArenaRuntime).GetMethod("InstallNewRun",Flags).Invoke(_runtime,new object[]{village,"Bericht an Ilyan"});yield return null;
            var ilyan=Game.Npcs.First(n=>n.Id==0);ilyan.Xmm=ilyan.PreviousXmm=Game.PlayerXmm+1000;ilyan.Zmm=ilyan.PreviousZmm=Game.PlayerZmm;
            yield return StoryAction(HungerAction.ReportFreightEvidence);
            Assert.IsTrue(Game.Progression.Freight.Reported);
            Assert.That(Game.HungerObjective,Does.Contain("Nordwechsel"),"Completed branch remains in the village journal");
            Assert.That(Game.HungerObjective,Does.Contain("Mara"));
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]),out var final));
            Assert.IsTrue(final.Freight.Reported);Assert.AreEqual(release,final.Freight.ArrivalInspected);
            Assert.AreEqual(1,final.Social.Forge.Archive.Get("ilyan").Known.Count(k=>k.Event.Context=="story.reportfreightevidence"));
            Assert.AreEqual(0,final.Social.Forge.Archive.Get("mara").Known.Count(k=>k.Event.Context=="story.reportfreightevidence"));
        }
    }
}
