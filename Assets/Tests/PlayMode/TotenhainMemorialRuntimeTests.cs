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
    /// The memorial grave in the Totenhain (#266) through the real interaction path: walk to it, tap it, read the
    /// inscription and her story, ask Serach, in every state of his quest, across a scene reload and a death. Reading and
    /// asking never write the save. The wording itself is pinned in the Core test TotenhainMemorialTests.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        // The free cell nearest to the stone, south of the ash's roots.
        private static readonly long[] MemorialSpot = { -48125, 17875 };

        private bool WorldAnswerOffered(string text)
        {
            CallWorldInteraction("RefreshWorldAnswers");
            var answers = (IList)WorldRuntimeField("_worldAnswers");
            for (int i = 0; i < answers.Count; i++)
                if ((string)answers[i].GetType().GetField("Item1").GetValue(answers[i]) == text) return true;
            return false;
        }

        private string MemorialQuestState() =>
            SerachToken() + "|" + Game.Progression.SerachQuestStatus + "|" + Game.Progression.SerachNamesPreserved + "|" +
            Game.Progression.SerachEmbersReturned + "|" + Game.Progression.SerachEnding + "|" + Game.Progression.ChildChapelOpen + "|" +
            (Game.Progression.Social.Forge?.Archive.Events.Count ?? 0);

        /// <summary>Walks to the stone, reads both pages and proves that neither the world nor the stored save changed.</summary>
        private void ReadMemorial(string state)
        {
            Assert.IsTrue(WalkCourt(MemorialSpot[0], MemorialSpot[1], 400, 2600), "The memorial is reached on foot: " + state);
            Assert.IsTrue(Game.CanReadMemorial, state);
            string save = Game.Progression.SaveString(), stored = PlayerPrefs.GetString(_keys[0]), quest = MemorialQuestState();
            ulong hash = Game.ComputeWorldHash();
            TapSerachPlace("Memorial", 0);
            Assert.IsTrue(Game.MemorialReadThisStay, state);
            string inscription = SerachDialogueLine();
            StringAssert.StartsWith(TotenhainMemorial.Name + "\n<i>" + TotenhainMemorial.Inscription[1].Text + "</i>\n", inscription, state);
            StringAssert.EndsWith("<i>" + TotenhainMemorial.Inscription[7].Text + "</i>", inscription, state);
            foreach (var line in TotenhainMemorial.Inscription) StringAssert.Contains(line.Text, inscription, state);
            SelectSerachAnswer("Ihre Geschichte lesen");
            string story = SerachDialogueLine();
            StringAssert.StartsWith(TotenhainMemorial.StoryTitle + "\n\n", story, state);
            foreach (string paragraph in TotenhainMemorial.Story) StringAssert.Contains(paragraph, story, state);
            SelectSerachAnswer("Zur Inschrift");
            Assert.AreEqual(inscription, SerachDialogueLine(), state);
            SelectSerachAnswer("Verlassen");
            Assert.IsNull(WorldRuntimeField("_worldConversation"), state);
            Assert.IsNull(WorldRuntimeField("_pendingWorldInteraction"), "Reading leaves nothing for the next tick: " + state);
            Assert.AreEqual(save, Game.Progression.SaveString(), "Reading changes no save value: " + state);
            Assert.AreEqual(hash, Game.ComputeWorldHash(), "Reading changes nothing in the world: " + state);
            Assert.AreEqual(stored, PlayerPrefs.GetString(_keys[0]), "Reading stores no checkpoint: " + state);
            Assert.AreEqual(quest, MemorialQuestState(), "Reading touches neither quest nor memory: " + state);
        }

        private void AssertMemorialStands()
        {
            var grave = Find("Totenhain_Gedenkgrab");
            Assert.IsNotNull(grave, "The memorial stands in the court");
            Assert.Less(new Vector2(grave.transform.position.x - TotenhainMemorial.StoneXmm * .001f,
                grave.transform.position.z - TotenhainMemorial.StoneZmm * .001f).magnitude, .01f, "It stands at the Core's place");
            var renderers = grave.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray();
            Assert.GreaterOrEqual(renderers.Length, 2, "The stone and its flower are visible");
            Assert.IsFalse(grave.GetComponentsInChildren<Collider>().Any(c => c.enabled), "It never collides; the Core owns collision");
            Assert.IsFalse(grave.GetComponentsInChildren<MonoBehaviour>().Any(), "It carries no behaviour: nothing to loot, fight or break");
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            Assert.Less(bounds.size.x, 3f); Assert.Less(bounds.size.z, 3f); Assert.Less(bounds.size.y, 2.5f);
            Assert.IsFalse(Game.CanStand(TotenhainMemorial.StoneXmm, TotenhainMemorial.StoneZmm), "Nobody stands inside the stone");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator MemorialGraveIsReadInEveryQuestStateAcrossReloadAndDeathAndWritesNothing()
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
                _runtime = new GameObject("Memorial_Runtime").AddComponent<ArenaRuntime>();
                _runtime.enabled = false;
                Assert.AreEqual(3, ArrangeCryptKill().Kills);
                CollectCryptLoot();
                MoveStory(0, 24000);
                CallWorldInteraction("AdvanceCrypt");
                Assert.IsTrue(Game.InCourt);
                AssertMemorialStands();

                // Out of reach nothing is offered; before any talk with Serach the grave is read like any other day.
                Assert.IsFalse(Game.CanReadMemorial);
                Assert.AreEqual("available", Game.Progression.SerachQuestStatus);
                ReadMemorial("before the first meeting");

                // Serach speaks of her only to someone he has met.
                Assert.IsTrue(WalkCourt(CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 500, 2600));
                TapSerachPlace("Serach", 0);
                Assert.IsFalse(WorldAnswerOffered(TotenhainMemorial.Name), "A stranger is not told");
                SelectSerachAnswer("Schweigen"); TickOnce();
                SelectSerachAnswer("Verlassen");
                Assert.IsTrue(Game.Progression.SerachFirstMeeting);
                TapSerachPlace("Serach", 0);
                Assert.IsTrue(WorldAnswerOffered(TotenhainMemorial.Name), "He answers the one who read her name");
                string save = Game.Progression.SaveString(), stored = PlayerPrefs.GetString(_keys[0]), quest = MemorialQuestState();
                SelectSerachAnswer(TotenhainMemorial.Name);
                Assert.AreEqual(string.Join("\n\n", TotenhainMemorial.SerachRemembrance), SerachDialogueLine());
                Assert.IsNull(WorldRuntimeField("_pendingWorldInteraction"), "His remembrance is a page, not an event");
                SelectSerachAnswer("Verlassen");
                Assert.AreEqual(save, Game.Progression.SaveString(), "Asking Serach changes no save value");
                Assert.AreEqual(stored, PlayerPrefs.GetString(_keys[0]), "Asking Serach stores no checkpoint");
                Assert.AreEqual(quest, MemorialQuestState(), "Asking Serach leaves no memory, trust or quest change");

                // The running lantern quest neither blocks the grave nor is moved by it.
                TapSerachPlace("Serach", 0);
                SelectSerachAnswer("Deine Laterne?"); TickOnce();
                SelectSerachAnswer("Was fehlt ihr?"); TickOnce();
                SelectSerachAnswer("Ich hole dir die Funken."); TickOnce();
                SelectSerachAnswer("Verlassen");
                Assert.AreEqual("active", Game.Progression.SerachQuestStatus);
                ReadMemorial("with the lantern quest running");
                typeof(ArenaRuntime).GetMethod("UpdatePresentation", Flags).Invoke(_runtime, new object[] { 1f });
                AssertOnlyMarker(0);
                Assert.AreEqual("Lies den Namen am zerbrochenen Nordgrab.", SerachTracker(), "The quest still points at its own first place");

                // A real scene reload: the grave stands, the save knows nothing of the reading, and it is read again.
                Assert.IsTrue(SceneManager.SetActiveScene(_previous));
                yield return SceneManager.UnloadSceneAsync(_scene);
                yield return SceneManager.LoadSceneAsync("AshenEntry", LoadSceneMode.Additive);
                _scene = SceneManager.GetSceneByPath("Assets/Scenes/AshenEntry.unity");
                Assert.IsTrue(SceneManager.SetActiveScene(_scene));
                _runtime = new GameObject("Memorial_Reload").AddComponent<ArenaRuntime>();
                _runtime.enabled = false;
                Assert.IsTrue(Game.InCourt);
                AssertMemorialStands();
                Assert.IsFalse(Game.MemorialReadThisStay, "The reading is not in the save");
                Assert.IsTrue(WalkCourt(CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 500, 2600));
                TapSerachPlace("Serach", 0);
                Assert.IsFalse(WorldAnswerOffered(TotenhainMemorial.Name), "After a reload he is asked only once the name is read again");
                SelectSerachAnswer("Verlassen");
                ReadMemorial("after a scene reload");

                // Death and restart in the court: the grave is untouched and readable again.
                typeof(ArenaSimulation).GetMethod("ReceiveBlowFrom", Flags).Invoke(Game,
                    new object[] { 9999, Game.PlayerXmm, Game.PlayerZmm - 1000 });
                Assert.IsTrue(Game.GameOver);
                Assert.IsFalse(Game.CanReadMemorial, "The dead read nothing");
                CallWorldInteraction("Restart");
                Assert.IsTrue(Game.InCourt && !Game.GameOver);
                AssertMemorialStands();
                Assert.IsFalse(Game.MemorialReadThisStay);
                ReadMemorial("after death and restart");
            }
            finally { Time.timeScale = 1f; }
        }

        /// <summary>With the private art installed: the original broken stone and exactly one white bloom beside it.</summary>
        [UnityTest, Category("PrivateArt"), Timeout(600000)]
        public IEnumerator MemorialGraveArtIsTheBrokenStoneWithOneWhiteFlower()
        {
            yield return SceneManager.LoadSceneAsync("AshenEntry", LoadSceneMode.Additive);
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/AshenEntry.unity");
            Assert.IsTrue(SceneManager.SetActiveScene(scene));
            yield return SceneManager.UnloadSceneAsync(_scene);
            _scene = scene;
            _runtime = new GameObject("Memorial_Art_Runtime").AddComponent<ArenaRuntime>();
            _runtime.enabled = false;
            Assert.AreEqual(3, ArrangeCryptKill().Kills);
            CollectCryptLoot();
            MoveStory(0, 24000);
            CallWorldInteraction("AdvanceCrypt");
            yield return null; yield return null;
            Assert.IsTrue(Game.InCourt);
            if (Resources.Load<GameObject>("ARE/Visuals/" + ArenaRuntime.MemorialArtKey) == null)
                Assert.Ignore("Requires the private memorial art (ARE ARPG/Art/Build Gedenkgrab)");
            var art = Find("Art_" + ArenaRuntime.MemorialArtKey);
            Assert.IsNotNull(art, "The installed memorial art must bind; a rejected prefab is a failure, not a skip");
            AssertMemorialStands();
            var stone = art.transform.Find("Grabmal_Bruch");
            var flower = art.transform.Find("Weisse_Blume");
            Assert.IsNotNull(stone, "The stone is the original broken gravestone");
            Assert.IsNotNull(flower, "One flower stands beside it");
            Assert.AreEqual(2, art.transform.childCount, "Stone and flower, nothing else");
            var petals = flower.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).Where(m => m != null && m.name.Contains("Bluetenweiss")).ToArray();
            Assert.AreEqual(1, petals.Length, "A single bloom");
            Color petal = petals[0].HasProperty("_BaseColor") ? petals[0].GetColor("_BaseColor") : petals[0].color;
            Assert.Greater(Mathf.Min(petal.r, petal.g, petal.b), .85f, "The bloom is white");
            Assert.Less(Mathf.Max(petal.r, petal.g, petal.b) - Mathf.Min(petal.r, petal.g, petal.b), .08f, "White, not tinted");
            var b = flower.GetComponentsInChildren<Renderer>()[0].bounds;
            Assert.Less(b.size.y, .9f, "A flower, not a shrub");
            Assert.Less(new Vector2(b.center.x - TotenhainMemorial.FlowerXmm * .001f, b.center.z - TotenhainMemorial.FlowerZmm * .001f).magnitude, .45f,
                "The flower stands at the Core's place beside the stone");
            int triangles = art.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh != null).Sum(f =>
                Enumerable.Range(0, f.sharedMesh.subMeshCount).Sum(i => (int)(f.sharedMesh.GetIndexCount(i) / 3)));
            Assert.Less(triangles, 2500, "A small piece: " + triangles + " triangles");
            Assert.Greater(flower.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3, 200, "The bloom has a real shape, not a few shards");
#if UNITY_EDITOR
            // A release build has no glTF importer: nothing of the installed art may come out of a .glb or .gltf file.
            foreach (var renderer in art.GetComponentsInChildren<MeshRenderer>())
            {
                string mesh = UnityEditor.AssetDatabase.GetAssetPath(renderer.GetComponent<MeshFilter>().sharedMesh);
                Assert.IsFalse(mesh.EndsWith(".glb") || mesh.EndsWith(".gltf"), "Mesh from a glTF file: " + mesh);
                foreach (var material in renderer.sharedMaterials)
                {
                    string path = UnityEditor.AssetDatabase.GetAssetPath(material);
                    Assert.IsFalse(path.EndsWith(".glb") || path.EndsWith(".gltf"), "Material from a glTF file: " + path);
                }
            }
#endif

            // Optional picture from the game's own chase camera, a few steps south-east of the stone.
            Assert.IsTrue(WalkCourt(MemorialSpot[0] + 1500, MemorialSpot[1] - 1250, 400, 2600));
            typeof(ArenaRuntime).GetMethod("UpdatePresentation", Flags).Invoke(_runtime, new object[] { 1f });
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            yield return Capture("totenhain-gedenkgrab.png");
        }
    }
}
