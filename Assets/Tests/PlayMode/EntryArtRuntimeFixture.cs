#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>Shared base for explicit art-review tests: an isolated AshenEntry scene, its own save slot (deleted in TearDown), walking, travel and photographs.</summary>
    public abstract class EntryArtRuntimeFixture
    {
        protected const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        protected const string Slot = "ARE_QA_FigurenMarkt_v1";
        private static readonly string[] Keys = { Slot, Slot + "_backup" };
        private Scene _previous, _scene;
        private GameObject[] _roots;
        private bool[] _active;
        protected ArenaRuntime _runtime;
        private Camera _camera;
        protected ArenaSimulation Game => (ArenaSimulation)typeof(ArenaRuntime).GetField("_game", Hidden).GetValue(_runtime);
        private static string Evidence => Path.Combine(Application.temporaryCachePath, "AshenCryptFigurenMarkt");
        protected Transform Find(string name) => _scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).First(t => t.name == name);
        protected void Present() => typeof(ArenaRuntime).GetMethod("UpdatePresentation", Hidden).Invoke(_runtime, new object[]{ 1f });

        protected void Walk(long x, long z)
        {
            for (int tick = 0; tick < 240; tick++)
            {
                long dx = x - Game.PlayerXmm, dz = z - Game.PlayerZmm;
                if (System.Math.Abs(dx) < 550 && System.Math.Abs(dz) < 550)
                {
                    Game.SetMoveInput(0, 0);
                    return;
                }
                Game.SetMoveInput(System.Math.Abs(dx) < 500 ? 0 : System.Math.Sign(dx) * 10000,
                    System.Math.Abs(dz) < 500 ? 0 : System.Math.Sign(dz) * 10000);
                Game.Step();
            }
            Assert.Fail("Unreachable destination " + x + ", " + z + " from " + Game.PlayerXmm + ", " + Game.PlayerZmm);
        }

        protected void TravelTo(int act)
        {
            Assert.IsTrue(Game.AtAnyPassage);
            typeof(ArenaRuntime).GetMethod("AdvanceCrypt", Hidden).Invoke(_runtime, null);
            Assert.AreEqual(act, Game.Progression.EntryAct);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Slot), out var saved));
            Assert.AreEqual(act, saved.EntryAct);
        }

        [UnitySetUp]
        public IEnumerator OpenScene()
        {
            _previous = SceneManager.GetActiveScene();
            _roots = _previous.GetRootGameObjects().Where(r => r.GetComponent<ArenaRuntime>() || r.GetComponentInChildren<Renderer>(true) || r.GetComponentInChildren<Camera>(true) || r.GetComponentInChildren<Light>(true)).ToArray();
            _active = _roots.Select(r => r.activeSelf).ToArray();
            foreach (var r in _roots) r.SetActive(false);
            _scene = SceneManager.CreateScene("AshenEntry");
            SceneManager.SetActiveScene(_scene);
            Directory.CreateDirectory(Evidence);
            foreach (string key in Keys) PlayerPrefs.DeleteKey(key);
            yield return null;
        }

        protected void Boot(CharacterProgression checkpoint)
        {
            if (checkpoint != null) PlayerPrefs.SetString(Slot, checkpoint.SaveString());
            var root = new GameObject("QA isolated entry");
            root.SetActive(false);
            _runtime = root.AddComponent<ArenaRuntime>();
            typeof(ArenaRuntime).GetField("EditorTestSaveKey", Hidden).SetValue(_runtime, Slot);
            root.SetActive(true);
            _runtime.enabled = false;
            _camera = (Camera)typeof(ArenaRuntime).GetField("_camera", Hidden).GetValue(_runtime);
            Assert.AreEqual(Slot, typeof(ArenaRuntime).GetProperty("CharacterSaveKey", Hidden).GetValue(_runtime));
        }

        [UnityTearDown]
        public IEnumerator CloseScene()
        {
            if (_previous.IsValid() && _previous.isLoaded) SceneManager.SetActiveScene(_previous);
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
            for (int i=0; i<_roots.Length; i++) if (_roots[i]) _roots[i].SetActive(_active[i]);
            foreach (var key in Keys) PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }

        protected Color32[] Photograph(string label, Vector3 eye, Vector3 focus)
        {
            var target = RenderTexture.GetTemporary(640, 400, 24);
            var tex = new Texture2D(640, 400, TextureFormat.RGB24, false);
            var previous = _camera.targetTexture; var active = RenderTexture.active;
            Vector3 position = _camera.transform.position; var rotation = _camera.transform.rotation;
            try
            {
                _camera.transform.position = eye; _camera.transform.LookAt(focus);
                _camera.targetTexture = target; _camera.Render(); RenderTexture.active = target;
                tex.ReadPixels(new Rect(0,0,640,400),0,0); tex.Apply();
                File.WriteAllBytes(Path.Combine(Evidence,label+".jpg"), tex.EncodeToJPG(90));
                return tex.GetPixels32();
            }
            finally
            {
                _camera.transform.SetPositionAndRotation(position, rotation); _camera.targetTexture = previous;
                RenderTexture.active = active; RenderTexture.ReleaseTemporary(target); Object.Destroy(tex);
            }
        }

        protected void Compare(string label, Vector3 focus, Vector3 offset, Renderer[] added, Renderer[] old)
        {
            Assert.IsTrue(added.Length>0 && added.All(r=>r.enabled && r.gameObject.activeInHierarchy));
            var after = Photograph(label, focus+offset, focus);
            Color32[] before;
            try
            {
                foreach (var r in added) r.enabled=false;
                foreach (var r in old) r.enabled=true;
                before = Photograph(label+"-vorher",focus+offset,focus);
            }
            finally
            {
                foreach (var r in old) r.enabled=false;
                foreach (var r in added) r.enabled=true;
            }
            int changed=0;
            for (int i=0; i<after.Length; i++)
                if (Mathf.Abs(after[i].r-before[i].r)+Mathf.Abs(after[i].g-before[i].g)+Mathf.Abs(after[i].b-before[i].b)>24) changed++;
            TestContext.WriteLine(label+" geänderte Pixel = "+changed+" / "+after.Length);
            Assert.Greater(changed,150,label+" muss für diese Spielkamera sichtbar sein");
        }

    }
}
#endif
