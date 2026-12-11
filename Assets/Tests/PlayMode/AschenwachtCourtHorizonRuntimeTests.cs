using System.Collections;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// Issue #301 (owner's stream of Play 1.0.3): a huge dark geometric "mountain" stands in Aschenwacht's court across the
    /// way to the village. It is the court art's own distant backdrop "Horizonterweiterung/Fernkulisse" (703 x 542 m), whose
    /// slope reaches into the graves beside the path; switched off, the wedge is gone and the Weltferne plate alone gives the
    /// horizon. In the court the Fernkulisse is not shown, the Weltferne horizon is.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest, Timeout(600000), Category("PrivateArt")]
        public IEnumerator AschenwachtCourtHasNoFernkulisseSlabButItsWeltferneHorizon()
        {
            if (Resources.Load<GameObject>("ARE/Visuals/EntryCourtWorld") == null) Assert.Ignore("Requires the private court art (Resources/ARE/Visuals/EntryCourtWorld)");
            _runtime.enabled = false;
            ArrangeCryptKill(); CollectCryptLoot(); MoveStory(0, 24000);
            typeof(ArenaRuntime).GetMethod("AdvanceCrypt", Flags).Invoke(_runtime, null);
            Assert.IsTrue(Game.InCourt, "the cleared crypt opens into Aschenwacht");
            long[] route = CourtLayout.Route(Game.PlayerXmm, Game.PlayerZmm, CourtLayout.ExitXmm, CourtLayout.ExitZmm);
            PlaceHero(route[2], route[3]);
            _runtime.enabled = true;
            try { for (int f = 0; f < 8; f++) yield return null; }
            finally { _runtime.enabled = false; }
            var court = GameObject.Find("AshenCrypt_BellCourt");
            Assert.IsNotNull(court, "the court art stands");
            var fern = court.transform.Find("Art_EntryCourtWorld/Horizonterweiterung/Fernkulisse");
            bool shown = false;
            if (fern != null) foreach (var r in fern.GetComponentsInChildren<Renderer>(true)) shown |= r.enabled && r.gameObject.activeInHierarchy;
            Assert.IsFalse(shown, "the court's Fernkulisse slab is not shown in Aschenwacht");
            var welt = GameObject.Find("Weltferne");
            Assert.IsNotNull(welt, "the Weltferne horizon is there");
            var plate = welt.GetComponent<MeshFilter>();
            Assert.IsTrue(plate != null && plate.sharedMesh != null && welt.GetComponent<Renderer>().enabled, "the court's own Weltferne plate gives the horizon");
        }
    }
}
