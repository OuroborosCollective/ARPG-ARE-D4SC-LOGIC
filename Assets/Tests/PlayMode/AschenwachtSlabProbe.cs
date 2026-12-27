using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>Diagnostic for issue #301 (explicit): names the large scenery around the hero at one court station.</summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest, Explicit, Timeout(900000)]
        public IEnumerator AschenwachtSlabProbe()
        {
            _runtime.enabled = false;
            ArrangeCryptKill(); CollectCryptLoot(); MoveStory(0, 24000);
            typeof(ArenaRuntime).GetMethod("AdvanceCrypt", Flags).Invoke(_runtime, null);
            Assert.IsTrue(Game.InCourt);
            long[] route = CourtLayout.Route(Game.PlayerXmm, Game.PlayerZmm, CourtLayout.ExitXmm, CourtLayout.ExitZmm);
            int i = System.Math.Min(route.Length / 2 - 1, 6);
            PlaceHero(route[2 * i], route[2 * i + 1]);
            _runtime.enabled = true;
            for (int f = 0; f < 8; f++) yield return null;
            _runtime.enabled = false;
            var hero = Find("Wanderer").transform;
            var head = hero.position + Vector3.up * .5f;
            var lines = new System.Collections.Generic.List<string>();
            lines.Add("site " + WorldHorizonSite.For(Game) + " area " + Game.CurrentAreaId + " act " + Game.Progression.EntryAct + " hero " + hero.position.ToString("F1"));
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                var b = r.bounds;
                if (Mathf.Max(b.size.x, b.size.y, b.size.z) < 15f) continue;
                var mf = r.GetComponent<MeshFilter>(); var mesh = mf ? mf.sharedMesh : null;
                long idx = 0; if (mesh) for (int s = 0; s < mesh.subMeshCount; s++) idx += mesh.GetIndexCount(s);
                string near = "";
                if (mesh && mesh.isReadable && idx / 3 <= 400000)
                {
                    var v = mesh.vertices; var m = r.localToWorldMatrix; float best = float.MaxValue, bestH = float.MaxValue;
                    for (int k = 0; k < v.Length; k++) { var w = m.MultiplyPoint3x4(v[k]); float d = Vector3.Distance(w, head); if (d < best) best = d; var flat = new Vector2(w.x - head.x, w.z - head.z).magnitude; if (w.y > hero.position.y - .5f && flat < bestH) bestH = flat; }
                    near = " nearestVertex " + best.ToString("F1") + " m, nearestRaisedVertexFlat " + bestH.ToString("F1") + " m";
                }
                lines.Add(r.name + " [" + string.Join("/", r.GetComponentsInParent<Transform>().Select(t => t.name).Reverse().Take(4)) + "] pos " + r.transform.position.ToString("F1") + " size " + b.size.ToString("F0") + " tris " + idx / 3 + near);
            }
            Debug.Log("SLAB PROBE\n" + string.Join("\n", lines));
            string review = System.Environment.GetEnvironmentVariable("ASHEN_REVIEW_OUTPUT");
            if (!string.IsNullOrEmpty(review))
            {
                // Same court station as the stream's wedge (route start); each horizon layer switched off in turn.
                PlaceHero(route[2], route[3]); _runtime.enabled = true; for (int f = 0; f < 8; f++) yield return null; _runtime.enabled = false;
                var welt = GameObject.Find("Weltferne"); var fern = GameObject.Find("Fernkulisse");
                yield return StoreGameView(review, "slab-beide");
                foreach (var rr in welt ? welt.GetComponentsInChildren<Renderer>() : new Renderer[0]) rr.enabled = false; yield return StoreGameView(review, "slab-ohne-weltferne");
                foreach (var rr in welt ? welt.GetComponentsInChildren<Renderer>() : new Renderer[0]) rr.enabled = true; foreach (var rr in fern ? fern.GetComponentsInChildren<Renderer>() : new Renderer[0]) rr.enabled = false; yield return StoreGameView(review, "slab-ohne-fernkulisse");
                foreach (var rr in fern ? fern.GetComponentsInChildren<Renderer>() : new Renderer[0]) rr.enabled = true;
            }
            Assert.Pass(string.Join(" || ", lines));
        }

        /// <summary>Diagnostic for issue #308 (explicit): the Brennerhof arrival, its large scenery, and the view with and without the ash plain.</summary>
        [UnityTest, Explicit, Timeout(900000)]
        public IEnumerator KilnYardVoidProbe()
        {
            _runtime.enabled = false;
            ArrangeCryptKill(); CollectCryptLoot(); MoveStory(0, 24000);
            typeof(ArenaRuntime).GetMethod("AdvanceCrypt", Flags).Invoke(_runtime, null);
            Assert.IsTrue(WalkCourt(39375, KilnYard.SideGateZmm, 650, 400), "the side gate is reachable on foot");
            typeof(ArenaRuntime).GetMethod("AdvanceCrypt", Flags).Invoke(_runtime, null);
            Assert.IsTrue(Game.InKilnYard);
            _runtime.enabled = true;
            for (int f = 0; f < 8; f++) yield return null;
            _runtime.enabled = false;
            var lines = new System.Collections.Generic.List<string> { "hero " + Game.PlayerXmm + "," + Game.PlayerZmm + " site " + WorldHorizonSite.For(Game) };
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                var b = r.bounds; if (Mathf.Max(b.size.x, b.size.y, b.size.z) < 15f) continue;
                lines.Add(r.name + " [" + string.Join("/", r.GetComponentsInParent<Transform>().Select(t => t.name).Reverse().Take(4)) + "] centre " + b.center.ToString("F0") + " size " + b.size.ToString("F0"));
            }
            Debug.Log("KILN PROBE\n" + string.Join("\n", lines));
            string review = System.Environment.GetEnvironmentVariable("ASHEN_REVIEW_OUTPUT");
            if (!string.IsNullOrEmpty(review))
            {
                yield return StoreGameView(review, "kiln-ankunft");
                var plain = GameObject.Find("Aschenwacht_Ascheebene");
                if (plain) plain.GetComponent<Renderer>().enabled = false;
                yield return StoreGameView(review, "kiln-ohne-ascheebene");
                if (plain) plain.GetComponent<Renderer>().enabled = true;
            }
            Assert.Pass(string.Join(" || ", lines));
        }
    }
}
