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

    public sealed class CourtFiguresAndMarketTests : EntryArtRuntimeFixture
    {
        [UnityTest, Timeout(360000)]
        public IEnumerator AschenvogtFightsInTheCryptWithHisPolearm()
        {
            Boot(null);
            var enemy = Game.EntryAschenvogt;
            Assert.IsNotNull(enemy);
            Assert.AreSame(enemy, Game.Monsters.Single(m=>m.Id==2));
            var rig=Find("Art_Aschenvogt_II").GetComponentInChildren<Animator>();
            Assert.AreEqual(7,rig.runtimeAnimatorController.animationClips.Distinct().Count());
            var skin=rig.GetComponentInChildren<SkinnedMeshRenderer>();
            Assert.IsTrue(skin.sharedMesh && skin.bones.All(t=>t));
            Assert.AreEqual(7,skin.sharedMaterials.Length);
            Assert.GreaterOrEqual(skin.sharedMaterials.Count(m=>m && m.mainTexture),5);
            var spear=Find("Aschenvogt_Brennerspeer");
            var rear=Find("PolearmSocket"); var front=Find("SupportGrip");
            foreach(var other in Game.Monsters.Where(x=>x!=enemy)) { other.Xmm=23000;other.Zmm=23000; }
            enemy.Xmm=enemy.PreviousXmm=Game.PlayerXmm+1300; enemy.Zmm=enemy.PreviousZmm=Game.PlayerZmm;
            var initialHP=Game.PlayerHealth;
            for(int i=0;i<30 && enemy.BossWindupTicks==0;i++) Game.Step();
            Assert.Greater(enemy.BossWindupTicks,0,"core announced the attack"); Present();
            rig.Update(0f);
            Assert.IsTrue(rig.GetCurrentAnimatorStateInfo(0).IsName("06_Vorstoss"));
            yield return null;
            Assert.Less(Vector3.Distance(rear.position,spear.position),.02f);
            Assert.Greater(Vector3.Dot(spear.up,(front.position-rear.position).normalized),.98f);
            var focus=skin.bounds.center;
            Compare("aschenvogt",focus,new Vector3(2f,.7f,3.0f),rig.GetComponentsInChildren<Renderer>(),new Renderer[0]);
            for(int i=0;i<30 && !Game.GameOver && Game.PlayerHealth==initialHP;i++){ Game.Step();Present(); }
            Assert.Less(Game.PlayerHealth,initialHP,"the core resolved real melee damage");
            TestContext.WriteLine("LP "+initialHP+" -> "+Game.PlayerHealth+"; Knochen "+skin.bones.Length);
        }

        [UnityTest, Timeout(360000)]
        public IEnumerator SerachGreetsOnTheWayToTheVillage()
        {
            var p=CharacterProgression.CreateEntryProfile();
            Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("EnterCourt",Hidden).Invoke(p,null));
            Boot(p);
            Assert.IsFalse(Game.ActOnHunger(HungerAction.SpeakToSerach).Accepted);
            var model=Find("Art_Serach_Pilgerkutte");
            var rig=model.GetComponentInChildren<Animator>();
            Assert.AreEqual(14,rig.runtimeAnimatorController.animationClips.Distinct().Count());
            Assert.IsFalse(Find("AshenCrypt_BellCourt").Find("Art_EntryCourtWorld/Glockenhof/Dochtpilger").gameObject.activeSelf);
            var skins=model.GetComponentsInChildren<SkinnedMeshRenderer>();
            Assert.AreEqual(6,skins.Length);
            Assert.IsTrue(skins.All(r=>r.sharedMesh && r.bones.All(t=>t) && r.sharedMaterials.All(m=>m && m.mainTexture)));
            Assert.IsTrue(skins.SelectMany(r=>r.sharedMaterials).Any(m=>m.name.Contains("Lantern") && m.GetTexture("_EmissionMap") && m.IsKeywordEnabled("_EMISSION")));
            Assert.Greater(CourtLayout.Route(Game.PlayerXmm,Game.PlayerZmm,1125,54125).Length,0);
            // Put the fixture on the legal approach; walk the final metres with the ordinary fixed tick.
            typeof(ArenaSimulation).GetProperty("PlayerXmm").SetValue(Game,1125L);
            typeof(ArenaSimulation).GetProperty("PlayerZmm").SetValue(Game,54125L);
            Assert.IsTrue(CourtLayout.CanStand(1125,54125)); Assert.IsFalse(Game.CanSpeakToSerach);
            Game.SetMoveInput(0,10000);
            for(int i=0;i<5 && !Game.CanSpeakToSerach;i++)Game.Step();
            Game.SetMoveInput(0,0);
            Assert.IsTrue(Game.CanSpeakToSerach);
            var actions=(HungerAction[])typeof(ArenaRuntime).GetMethod("HungerActions",Hidden).Invoke(_runtime,null);
            Assert.Contains(HungerAction.SpeakToSerach,actions);
            var field=typeof(ArenaRuntime).GetField("_pendingHungerAction",Hidden);
            field.SetValue(_runtime,(int)HungerAction.SpeakToSerach); _runtime.enabled=true;
            for(int i=0;i<180 && (int)field.GetValue(_runtime)>=0;i++)yield return null;
            _runtime.enabled=false;
            StringAssert.Contains("Wegen der Flamme", (string)typeof(ArenaRuntime).GetField("_message",Hidden).GetValue(_runtime));
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Slot), out var read) && read.InCourt);
            Assert.Greater(CourtLayout.Route(Game.PlayerXmm,Game.PlayerZmm,CourtLayout.ExitXmm,CourtLayout.ExitZmm).Length,0);
            var focus=model.position+Vector3.up*1.12f;
            Compare("serach",focus,new Vector3(.9f,.42f,-2.9f),skins,new Renderer[0]);
            TestContext.WriteLine("Serach "+model.position+"; Gespräch, Laterne, gespeicherter Vorhof und Dorfweg geprüft");
        }

        [UnityTest, Timeout(360000)]
        public IEnumerator AschengrenzeProjectsGoodsInsideTheOriginalFootprints()
        {
            var p=CharacterProgression.CreateEntryProfile();
            Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("EnterVillage",Hidden).Invoke(p,null));
            Boot(p); yield return null;
            var baseline=Game.ComputeWorldHash(); var checkpoint=Game.Progression.SaveString();
            foreach(var pair in new[]{new[]{"west-market-barrels","Markt_Seilerstand"},new[]{"east-market-barrels","Markt_Toepferstand"},new[]{"Mara supply chest","Markt_Vorratskisten"}}){
                var site=Find(pair[0]); var holder=site.GetComponentsInChildren<Transform>().Single(t=>t.name==pair[1]);
                var shown=holder.GetComponentsInChildren<Renderer>();
                var old=site.GetComponentsInChildren<Renderer>(true).Where(r=>!r.transform.IsChildOf(holder)).ToArray();
                Assert.IsTrue(old.Length>0 && old.All(r=>!r.enabled));
                Assert.IsTrue(shown.All(r=>r.sharedMaterials.All(m=>m && m.shader.isSupported && m.mainTexture)));
                Assert.AreEqual(0,holder.GetComponentsInChildren<Collider>().Length);
                Bounds footprint=old[0].bounds;foreach(var r in old)footprint.Encapsulate(r.bounds);
                Bounds actual=shown[0].bounds;foreach(var r in shown)actual.Encapsulate(r.bounds);
                footprint.Expand(.03f);
                Assert.IsTrue(footprint.Contains(actual.min) && footprint.Contains(actual.max),pair[1]+" "+footprint+" "+actual);
                Compare(pair[1],actual.center,new Vector3(.55f,1.05f,-2.4f),shown,old);
            }
            Assert.AreEqual(baseline,Game.ComputeWorldHash());
            Assert.AreEqual(checkpoint,Game.Progression.SaveString());
            TestContext.WriteLine("3 Warenplätze und ihre unveränderten Spielflächen geprüft");
        }
    }
}
#endif
