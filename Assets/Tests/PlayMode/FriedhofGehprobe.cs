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
        [UnityTest,Category("PrivateArt"),Timeout(900000)]
        public IEnumerator NeueGrabgruppenAmSpielweg() {
            _runtime.enabled=false;ArrangeCryptKill();CollectCryptLoot();MoveStory(0,24000);
            typeof(ArenaRuntime).GetMethod("AdvanceCrypt",Flags).Invoke(_runtime,null);
            yield return null;yield return null;
            Assert.IsTrue(Game.InCourt);
            // The grave groups are private art (OssuaryAuthoring.BuildGrabhain); a source-only checkout has none to photograph.
            var art=Find("Art_EntryCourtWorld");
            var family=art!=null?art.transform.Find("Familiengraeber"):null;
            if(family==null) Assert.Ignore("Requires the private Aschenwacht court art with the Totenhain grave groups (Familiengraeber)");
            Assert.AreEqual(49,family.childCount);
            Assert.IsTrue(WalkCourt(-84000,3000,850,1700));
            typeof(ArenaRuntime).GetMethod("UpdatePresentation",Flags).Invoke(_runtime,new object[]{1f});
            var eye=new Vector3(-69,4.8f,-8);var focus=new Vector3(-85,4,27);
            var world=Game.ComputeWorldHash();
            family.gameObject.SetActive(false);WorldDesignPhoto("Friedhof-Vorher",eye,focus,65);
            family.gameObject.SetActive(true);WorldDesignPhoto("Friedhof-Nachher",eye,focus,65);
            Assert.AreEqual(world,Game.ComputeWorldHash());
            foreach(Transform stone in family) {
                if(stone.name=="Verwehte Asche")continue;
                var renderers=stone.GetComponentsInChildren<MeshRenderer>();
                var b=renderers[0].bounds;foreach(var r in renderers)b.Encapsulate(r.bounds);
                Assert.That(b.min.y,Is.EqualTo(0f).Within(.025f));
                Assert.IsFalse(Game.CanStand((long)(1000*b.center.x),(long)(1000*b.center.z)),stone.name);
            }
            Assert.IsTrue(WalkCourt(CourtLayout.ExitXmm,CourtLayout.ExitZmm,1500,2400));
        }
    }
}
