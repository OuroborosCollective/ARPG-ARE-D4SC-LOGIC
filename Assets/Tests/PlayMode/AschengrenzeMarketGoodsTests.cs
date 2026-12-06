#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>Market goods in Aschengrenze sit inside the original stall footprints; world hash and save stay untouched.</summary>
    public sealed class AschengrenzeMarketGoodsTests : EntryArtRuntimeFixture
    {
        private static readonly string[][] Stalls =
        {
            new[] { "west-market-barrels", "Markt_Seilerstand" },
            new[] { "east-market-barrels", "Markt_Toepferstand" },
            new[] { "Mara supply chest", "Markt_Vorratskisten" },
        };

        [UnityTest, Timeout(360000)]
        public IEnumerator AschengrenzeProjectsGoodsInsideTheOriginalFootprints()
        {
            if (!PassiveArtVisuals.Has("EntryVillageWorld") || Stalls.Any(pair => !PassiveArtVisuals.Has(pair[1])))
                Assert.Ignore("Braucht die privaten Markt_*-Waren und die Dorfkunst (Kaufpakete, nie im Repository).");
            var p=CharacterProgression.CreateEntryProfile();
            Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("EnterVillage",Hidden).Invoke(p,null));
            Boot(p); yield return null;
            var baseline=Game.ComputeWorldHash(); var checkpoint=Game.Progression.SaveString();
            foreach(var pair in Stalls){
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
