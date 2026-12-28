using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// Serach's lantern quest after the acceptance, walked through the real interaction path: tap the place, choose, tick,
    /// talk to Serach, reload the scene. Core rules and save formats are proven in SerachEmberTests; this checks the projection.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        // Standing spots beside each place (the free cells nearest to SerachQuestSites, as the Core test finds them). The
        // Glockenwacht is the exception: its nearest free cell lies north of the figure, where the figure stands between the
        // resting camera (behind the hero, from the south) and the hero and pulls the camera in front of itself, so the place
        // is behind the camera. The spot south of it, 1.4 m away, is where a wanderer coming from Serach stands anyway.
        private static readonly long[] NorthGraveSpot = { -105625, 36875 }, BellGuardSpot = { -375, 56875 },
            OpenGraveSpot = { -55625, -11125 }, ChapelInsideSpot = { 125, 64875 };

        // These walks advance Core directly between taps. Present the same frame
        // as ArenaRuntime.Update before asking the camera for a touch target.
        private void PresentSerachCourt()
        {
            CallWorldInteraction("BeginExteriorUpdate");
            try { CallWorldInteraction("UpdatePresentation", 1f); }
            finally { CallWorldInteraction("PresentExterior"); }
            var view = (Camera)WorldRuntimeField("_camera");
            view.GetComponent<ArenaCameraRig>().SnapToTarget();
        }

        private void TapSerachPlace(string kind, int id)
        {
            PresentSerachCourt();
            TapWorldLabel(kind, id);
        }

        private GameObject SerachMarker(SerachSite site) => Find("Serach_Funkenort_" + SerachQuestSites.Id(site));

        private void AssertOnlyMarker(int objective)
        {
            for (int i = 0; i < 4; i++)
            {
                var marker = SerachMarker((SerachSite)i);
                Assert.IsNotNull(marker, "Every place has its glow");
                var collider = marker.GetComponent<Collider>();
                Assert.IsTrue(collider == null || !collider.enabled, "A glow never collides; the Core owns collision");
                Assert.AreEqual(i == objective, marker.activeSelf, "Only the current place glows: " + i);
                var flame = marker.transform.Find("MemoryFlame");
                if (i == (int)SerachSite.NorthGrave) Assert.IsNull(flame, "The name is not an ember");
                else
                {
                    Assert.IsNotNull(flame, "Each actual ember has its own flame");
                    Assert.AreEqual(i == objective, flame.gameObject.activeInHierarchy);
                }
            }
        }

        private string SerachTracker() => (string)CallWorldInteraction("PresentedTrackerObjective");

        private string SerachToken() =>
            Game.Progression.TryGetSection(CharacterProgression.SerachQuestSection, out string token) ? token : "";

        [UnityTest, Timeout(600000)]
        public IEnumerator SerachEmbersAreWalkedReportedAndReturnedAcrossReload()
        {
            Time.timeScale = 5f;
            try
            {
                yield return SceneManager.LoadSceneAsync("AshenEntry", LoadSceneMode.Additive);
                var scene = SceneManager.GetSceneByPath("Assets/Scenes/AshenEntry.unity");
                Assert.IsTrue(scene.IsValid() && scene.isLoaded);
                Assert.IsTrue(SceneManager.SetActiveScene(scene));
                yield return SceneManager.UnloadSceneAsync(_scene);
                _scene = scene;
                _runtime = new GameObject("Serach_Embers_Runtime").AddComponent<ArenaRuntime>();
                _runtime.enabled = false;
                Assert.AreEqual(3, ArrangeCryptKill().Kills);
                CollectCryptLoot();
                MoveStory(0, 24000);
                CallWorldInteraction("AdvanceCrypt");
                Assert.IsTrue(Game.InCourt);
                AssertOnlyMarker(-1);

                // The lantern quest through Serach's conversation (first part).
                Assert.IsTrue(WalkCourt(CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 500, 720));
                TapSerachPlace("Serach", 0);
                SelectSerachAnswer("Schweigen"); TickOnce();
                SelectSerachAnswer("Verlassen");
                TapSerachPlace("Serach", 0);
                SelectSerachAnswer("Deine Laterne?"); TickOnce();
                SelectSerachAnswer("Was fehlt ihr?"); TickOnce();
                SelectSerachAnswer("Ich hole dir die Funken."); TickOnce();
                SelectSerachAnswer("Verlassen");
                Assert.AreEqual("active", Game.Progression.SerachQuestStatus);
                PresentSerachCourt();
                AssertOnlyMarker(0);
                var serach = Find(CourtLore.SerachName).transform;
                var socket = serach.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Socket_Lantern_Flame");
                if (socket != null)
                {
                    var plane = serach.GetComponentsInChildren<Transform>(true).Single(t => t.name == "MemoryFlame");
                    Assert.That(plane.lossyScale.x, Is.EqualTo(plane.lossyScale.y).Within(.001f));
                    Assert.Less(Vector3.Distance(plane.position, socket.position), .16f);
                    yield return Capture("serach-lantern.png", overridePosition: socket.position + serach.forward * 2.45f,
                        overrideFocus: socket.position);
                }
                Assert.AreEqual("Lies den Namen am zerbrochenen Nordgrab.", SerachTracker());

                // 1. The name at the broken north grave.
                Assert.IsTrue(WalkCourt(NorthGraveSpot[0], NorthGraveSpot[1], 400, 2600), "The north grave is reached on foot");
                TapSerachPlace("SerachSite", (int)SerachSite.NorthGrave); TickOnce();
                Assert.AreEqual("2,a,---,0", SerachToken());
                AssertOnlyMarker(1);
                Assert.AreEqual("Hole den ersten Erinnerungsfunken aus der Glockenwacht.", SerachTracker());

                PresentSerachCourt();
                yield return null;
                var distant = SerachMarker(SerachSite.BellGuard).transform.Find("MemoryFlame");
                Assert.Less(distant.GetComponent<Renderer>().sharedMaterial.GetFloat("_Gather"), .05f,
                    "The Glockenwacht stays quiet while reading at the north grave");

                // 2. The first ember at the Glockenwacht: speak the name and take it; Serach sees it in his light.
                Assert.IsTrue(WalkCourt(BellGuardSpot[0], BellGuardSpot[1], 400, 2600));
                PresentSerachCourt();
                yield return null;
                var light = SerachMarker(SerachSite.BellGuard).transform.Find("MemoryFlame");
                var wick = light.GetComponent<Renderer>().sharedMaterial;
                Assert.IsTrue(wick.shader.isSupported);
                Assert.AreEqual("AshenCrypt/LastLights", wick.shader.name);
                Assert.Greater(wick.GetFloat("_Gather"), .65f, "Approach gathers the sparks");
                yield return Capture("bell-ember.png", overridePosition: light.position + new Vector3(.3f, .4f, -3f),
                    overrideFocus: light.position);
                var glass = Resources.Load<Texture2D>("ARE/LastLights/GlassNoise");
                if (glass != null) Assert.AreSame(glass, wick.GetTexture("_Grain"));
                TapSerachPlace("SerachSite", (int)SerachSite.BellGuard);
                Assert.IsNull(Find("MemoryAfterglow"), "Opening a choice has no release effect");
                Assert.AreEqual("Hier glimmt ein Erinnerungsfunke.", SerachDialogueLine());
                SelectSerachAnswer("Namen aussprechen und Funken nehmen"); TickOnce();
                Assert.AreEqual("2,a,s--,0", SerachToken());
                Assert.IsFalse(light.gameObject.activeInHierarchy);
                Assert.IsNotNull(Find("MemoryAfterglow"), "Accepted collection dissolves the flame");
                yield return new WaitForSeconds(.75f);
                yield return null;
                Assert.IsNull(Find("MemoryAfterglow"));
                Assert.AreEqual("2,a,s--,0", SerachToken());
                Assert.AreEqual(1, Game.Progression.SerachNamesPreserved);
                Assert.AreEqual(0, Game.Progression.SerachEmbersReturned, "An ember counts as returned only at the return");
                Assert.IsTrue(WalkCourt(CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 500, 720));
                TapSerachPlace("Serach", 0);
                StringAssert.StartsWith("Du hast den ersten gefunden.", SerachDialogueLine());
                SelectSerachAnswer("Der Name auf dem Grab war kaum noch zu lesen."); TickOnce();
                StringAssert.StartsWith("Ein Name muss nicht gut lesbar sein", SerachDialogueLine());
                SelectSerachAnswer("Verlassen");
                Assert.AreEqual("2,a,s--,1", SerachToken());

                // 3. The second ember behind the seal of the child chapel, taken without speaking the name.
                Assert.IsTrue(WalkCourt(0, 62800, 500, 1000));
                TapSerachPlace("ChildChapel", 0); TickOnce();
                Assert.IsTrue(Game.Progression.ChildChapelOpen);
                Assert.IsTrue(WalkCourt(ChapelInsideSpot[0], ChapelInsideSpot[1], 400, 1000), "The ember lies inside the opened room");
                TapSerachPlace("SerachSite", (int)SerachSite.ChildChapel);
                SelectSerachAnswer("Funken ohne Aussprechen nehmen"); TickOnce();
                Assert.AreEqual("2,a,st-,1", SerachToken());

                // A real scene reload in the middle of the quest keeps the place and the glow of the next one.
                Assert.IsTrue(SceneManager.SetActiveScene(_previous));
                yield return SceneManager.UnloadSceneAsync(_scene);
                yield return SceneManager.LoadSceneAsync("AshenEntry", LoadSceneMode.Additive);
                _scene = SceneManager.GetSceneByPath("Assets/Scenes/AshenEntry.unity");
                Assert.IsTrue(SceneManager.SetActiveScene(_scene));
                _runtime = new GameObject("Serach_Embers_Reload").AddComponent<ArenaRuntime>();
                _runtime.enabled = false;
                Assert.IsTrue(Game.InCourt);
                Assert.AreEqual("2,a,st-,1", SerachToken());
                PresentSerachCourt();
                AssertOnlyMarker(3);
                Assert.IsNull(Find("MemoryAfterglow"), "No afterimage is restored from save");

                // 4. The third ember in the open grave of the Totenhain, its name spoken.
                Assert.IsTrue(WalkCourt(OpenGraveSpot[0], OpenGraveSpot[1], 400, 2600));
                TapSerachPlace("SerachSite", (int)SerachSite.OpenGrave);
                SelectSerachAnswer("Namen aussprechen und Funken nehmen"); TickOnce();
                Assert.AreEqual("2,a,sts,1", SerachToken());
                Assert.AreEqual("Kehre zur Laterne des Dochtpilgers zurück.", SerachTracker());

                // 5. The return: both open reports in the order of the embers, then the neutral completion (a name passed over).
                Assert.IsTrue(WalkCourt(CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 500, 2600));
                TapSerachPlace("Serach", 0);
                SelectSerachAnswer("In der Kapelle waren Kinderstimmen."); TickOnce();
                StringAssert.StartsWith("Nein.", SerachDialogueLine());
                SelectSerachAnswer("Du redest, als wären die Toten noch dort."); TickOnce();
                StringAssert.StartsWith("Manche sind dort.", SerachDialogueLine());
                SelectSerachAnswer("Der dritte Funke lag in einem offenen Grab. Darunter war kein Körper."); TickOnce();
                Assert.AreEqual("Dann war das Grab nicht leer.", SerachDialogueLine());
                SelectSerachAnswer("Es war leer."); TickOnce();
                Assert.AreEqual("Ein Körper ist nicht das Einzige, was man begraben kann.", SerachDialogueLine());
                SelectSerachAnswer("Weiter"); TickOnce();
                StringAssert.StartsWith("Die Flamme brennt wieder.", SerachDialogueLine());
                Assert.AreEqual("active", Game.Progression.SerachQuestStatus, "Showing the return page changes nothing");
                SelectSerachAnswer("Was habe ich damit geweckt?"); TickOnce();
                StringAssert.StartsWith("Etwas, das bereits wach war.", SerachDialogueLine());
                SelectSerachAnswer("Verlassen");
                Assert.AreEqual("completed", Game.Progression.SerachQuestStatus);
                Assert.AreEqual(SerachQuestEnding.Neutral, Game.Progression.SerachEnding);
                Assert.AreEqual(2, Game.Progression.SerachNamesPreserved);
                Assert.AreEqual(3, Game.Progression.SerachEmbersReturned);
                Assert.AreEqual(1, Game.Progression.Social.Forge.Archive.Events.Count(e => e.Context == "serach.quest.completed.neutral"));

                // The completed quest survives a second reload; nothing glows and Serach opens with his return reply.
                Assert.IsTrue(SceneManager.SetActiveScene(_previous));
                yield return SceneManager.UnloadSceneAsync(_scene);
                yield return SceneManager.LoadSceneAsync("AshenEntry", LoadSceneMode.Additive);
                _scene = SceneManager.GetSceneByPath("Assets/Scenes/AshenEntry.unity");
                Assert.IsTrue(SceneManager.SetActiveScene(_scene));
                _runtime = new GameObject("Serach_Embers_Done").AddComponent<ArenaRuntime>();
                _runtime.enabled = false;
                Assert.AreEqual("completed", Game.Progression.SerachQuestStatus);
                Assert.AreEqual(SerachQuestEnding.Neutral, Game.Progression.SerachEnding);
                PresentSerachCourt();
                AssertOnlyMarker(-1);
                Assert.IsTrue(WalkCourt(CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 500, 720));
                TapSerachPlace("Serach", 0);
                StringAssert.StartsWith("Etwas, das bereits wach war.", SerachDialogueLine());
                SelectSerachAnswer("Verlassen");
            }
            finally { Time.timeScale = 1f; }
        }

        /// <summary>With the private court art, the places sit on their figure, stones and tomb (no picture, positions only).</summary>
        [UnityTest, Category("PrivateArt"), Timeout(600000)]
        public IEnumerator SerachEmberPlacesSitOnTheirCourtArt()
        {
            _runtime.enabled = false;
            ArrangeCryptKill(); CollectCryptLoot(); MoveStory(0, 24000);
            CallWorldInteraction("AdvanceCrypt");
            yield return null; yield return null;
            Assert.IsTrue(Game.InCourt);
            var art = Find("Art_EntryCourtWorld");
            var guard = art != null ? art.transform.Find("Glockenhof/Glockenwacht") : null;
            var garden = art != null ? art.transform.Find("Westlicher Totenhain") : null;
            if (guard == null || garden == null)
                Assert.Ignore("Requires the private Aschenwacht court art with the Glockenwacht and the Totenhain beds");
            bool Near(Vector3 position, long x, long z) =>
                new Vector2(position.x - x * .001f, position.z - z * .001f).magnitude < .5f;
            Assert.IsTrue(Near(guard.position, SerachQuestSites.BellGuardXmm, SerachQuestSites.BellGuardZmm), "The Glockenwacht holds the first ember");
            Assert.IsTrue(garden.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Grabmal_Bruch" &&
                Near(t.position, SerachQuestSites.NorthGraveXmm, SerachQuestSites.NorthGraveZmm)), "The north grave is the broken stone of the northern bed row");
            Assert.IsTrue(garden.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Grabmal_Grabplatte" &&
                Near(t.position, SerachQuestSites.OpenGraveXmm, SerachQuestSites.OpenGraveZmm)), "The open grave is a chest tomb of the Totenhain");
        }
    }
}
