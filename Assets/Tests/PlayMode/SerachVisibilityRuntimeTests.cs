using System.Collections;
using System.Collections.Generic;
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
    /// Owner's TikTok stream of Play 1.0.3 (#302): "Man sieht Serach nicht" – in the crypt, the court and Aschenwacht he never
    /// showed. Serach has his own model (Serach_Pilgerkutte, owner 2026-12-12). After the crypt, a hero who walks up the bell
    /// court towards him must see that model: active, drawn, upright, on the court floor and inside the chase camera's view.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest, Timeout(600000), Category("PrivateArt")]
        public IEnumerator SerachStandsVisiblyInTheBellCourtInHisOwnModel()
        {
            if (Resources.Load<GameObject>("ARE/Visuals/Serach_Dochtpilger") == null && Resources.Load<GameObject>("ARE/Visuals/Serach_Pilgerkutte") == null)
                Assert.Ignore("Requires Serach's own model (Resources/ARE/Visuals/Serach_Dochtpilger or Serach_Pilgerkutte)");
            yield return SceneManager.LoadSceneAsync("AshenEntry", LoadSceneMode.Additive);
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/AshenEntry.unity");
            Assert.IsTrue(scene.IsValid() && scene.isLoaded && SceneManager.SetActiveScene(scene));
            yield return SceneManager.UnloadSceneAsync(_scene);
            _scene = scene;
            _runtime = new GameObject("Serach_Visibility_Runtime").AddComponent<ArenaRuntime>();
            _runtime.enabled = false;
            ArrangeCryptKill(); CollectCryptLoot();
            MoveStory(0, 24000);
            CallWorldInteraction("AdvanceCrypt");
            Assert.IsTrue(Game.InCourt, "The crypt opens into the bell court");
            Assert.IsTrue(Game.Progression.SerachPerson.CanSpeak, "A new game meets Serach alive");
            // The hero comes up the court from the south, 7 m before Serach.
            Assert.IsTrue(WalkCourt(CourtLore.SerachXmm, CourtLore.SerachZmm - 7000, 500, 1500), "Walk up the court on foot");
            _runtime.enabled = true;
            try { for (int i = 0; i < 40; i++) yield return null; }
            finally { _runtime.enabled = false; }

            var serach = Find(CourtLore.SerachName);
            Assert.IsNotNull(serach, "The court places Serach");
            var all = serach.GetComponentsInChildren<Renderer>(true);
            var drawn = all.Where(r => r.enabled && r.gameObject.activeInHierarchy && !r.forceRenderingOff && !r.name.StartsWith("Serach_Grabstein")).ToArray();
            var camera = (Camera)typeof(ArenaRuntime).GetField("_camera", Flags).GetValue(_runtime);
            var report = new List<string> { "active=" + serach.activeInHierarchy, "host=" + serach.transform.position.ToString("F2"),
                "cam=" + camera.transform.position.ToString("F2") + " mask=" + camera.cullingMask };
            foreach (var r in all)
                report.Add(r.name + "[" + r.GetType().Name + " en=" + r.enabled + " act=" + r.gameObject.activeInHierarchy + " off=" + r.forceRenderingOff +
                    " layer=" + r.gameObject.layer + " min=" + r.bounds.min.ToString("F2") + " max=" + r.bounds.max.ToString("F2") + "]");
            string facts = string.Join(" | ", report);

            Assert.IsTrue(serach.activeInHierarchy, "Serach is present: " + facts);
            Assert.IsTrue(drawn.Any(r => r is SkinnedMeshRenderer || r.GetComponentInParent<Animator>() != null),
                "Serach shows his own model, not primitives or nothing: " + facts);
            var body = drawn[0].bounds;
            foreach (var r in drawn) body.Encapsulate(r.bounds);
            Assert.Greater(body.size.y, 1.2f, "He stands upright at full height: " + facts);
            Assert.AreEqual(serach.transform.position.y, body.min.y, .35f, "His feet are on the court floor: " + facts);
            Assert.IsTrue(drawn.Any(r => (camera.cullingMask & (1 << r.gameObject.layer)) != 0), "The chase camera draws his layer: " + facts);
            Assert.IsTrue(GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(camera), body),
                "The chase camera of the approaching hero sees him: " + facts);

            // The owner's revised model (Serach_Dochtpilger, delivered 2026-12-12) when it is provisioned: its passive figure with
            // the looping lantern idle, and the idle really moves him.
            if (Resources.Load<GameObject>("ARE/Visuals/Serach_Dochtpilger") == null) yield break;
            var rig = serach.GetComponentsInChildren<Animator>(true).FirstOrDefault(a => a.runtimeAnimatorController != null);
            Assert.IsNotNull(rig, "Serach is animated: " + facts);
            Assert.AreEqual("Serach_Passive", rig.runtimeAnimatorController.name, "Serach shows the owner's revised Dochtpilger model: " + facts);
            var bones = rig.GetComponentsInChildren<Transform>(true).Where(t => t != rig.transform).ToArray();
            var before = bones.Select(t => t.localRotation).ToArray();
            _runtime.enabled = true;
            try { for (float t = 0; t < 1.5f; t += Time.deltaTime) yield return null; }
            finally { _runtime.enabled = false; }
            float turned = 0f;
            for (int i = 0; i < bones.Length; i++) turned = Mathf.Max(turned, Quaternion.Angle(before[i], bones[i].localRotation));
            Assert.Greater(turned, 1f, "The lantern idle moves him (largest bone turn " + turned.ToString("F2") + " deg)");
        }
    }
}
