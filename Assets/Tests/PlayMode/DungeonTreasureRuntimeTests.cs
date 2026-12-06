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
    public sealed class DungeonTreasureRuntimeTests : EntryArtRuntimeFixture
    {
        private static CharacterProgression ReachCrypt(ulong seed)
        {
            var profile = CharacterProgression.CreateEntryProfile();
            var type = typeof(CharacterProgression);
            for (int i = 0; i < 4; i++) type.GetMethod("DiscoverHungerClue", Hidden).Invoke(profile,null);
            type.GetMethod("ChooseHungerSupply", Hidden).Invoke(profile,new object[]{ HungerChoice.Protect });
            type.GetMethod("TravelHunger", Hidden).Invoke(profile,new object[]{5,false});
            profile.Investigation.GetType().GetProperty("Clues").SetValue(profile.Investigation,7);
            var cellar = new ArenaSimulation(seed,profile,1,LootCatalog.Version1);
            typeof(ArenaSimulation).GetProperty("PlayerXmm").SetValue(cellar,0L);
            typeof(ArenaSimulation).GetProperty("PlayerZmm").SetValue(cellar,18000L);
            Assert.IsTrue(cellar.ActOnHunger(HungerAction.OpenDungeonSeal).Accepted);
            // Select a known generated layout after the normal seal action has created the dungeon.
            typeof(CryptDungeonState).GetMethod("Begin",Hidden).Invoke(profile.Dungeon,new object[]{seed});
            typeof(ArenaSimulation).GetProperty("PlayerZmm").SetValue(cellar,24000L);
            var next=cellar.TryTraversePassage();
            Assert.IsTrue(next!=null && next.InDungeon && next.Progression.Dungeon.Seed==seed);
            return next.Progression;
        }

        [UnityTest, Timeout(360000)]
        public IEnumerator OpenedTreasureChestRaisesItsLidAndSurvivesReload()
        {
            if (!PassiveArtVisuals.Has("DungeonTreasureChest"))
                Assert.Ignore("Braucht die private Scharniertruhe (Kaufpaket, nie im Repository).");
            const ulong seed=41;
            Boot(ReachCrypt(seed));
            var map=Game.Progression.Dungeon.Current.Layout;
            Assert.IsTrue(map.HasChest(0));
            var body=Find("Dungeon_Chest_0");
            Assert.IsNotNull(body.Find("Art_DungeonTreasureChest"),"The generated crypt must use the purchased hinged chest");
            var lid=Find("Dungeon_Chest_Lid_0");
            Assert.IsTrue(lid.IsChildOf(body));
            var renderers=body.GetComponentsInChildren<MeshRenderer>();
            Assert.AreEqual(2,renderers.Length);
            Assert.IsTrue(renderers.All(r=>r.sharedMaterial && r.sharedMaterial.mainTexture && r.sharedMaterial.shader.isSupported));
            Assert.IsFalse(body.GetComponentsInChildren<Collider>(true).Any(c=>c.enabled));
            var parcel=renderers.Single(r=>r.transform==lid);
            var lipLocal=parcel.GetComponent<MeshFilter>().sharedMesh.bounds.center + Vector3.back*.22f;
            Vector3 hinge=lid.position;
            float closedHeight=lid.TransformPoint(lipLocal).y;
            var focus=body.position+Vector3.up*.39f;
            var eye=focus+new Vector3(.9f,.62f,-1.65f);
            var closed=Photograph("kryptatruhe-geschlossen",eye,focus);
            map.Chest(0,out var x,out var z);
            Assert.IsTrue(map.CanStand(x,z-900) && map.HasSight(x,z-900,x,z));
            typeof(ArenaSimulation).GetProperty("PlayerXmm").SetValue(Game,x);
            typeof(ArenaSimulation).GetProperty("PlayerZmm").SetValue(Game,z-900);
            var field=typeof(ArenaRuntime).GetField("_pendingHungerAction",Hidden);
            field.SetValue(_runtime,(int)HungerAction.OpenWestChest);
            _runtime.enabled=true;
            for(int f=0;f<180 && (int)field.GetValue(_runtime)>=0;f++)yield return null;
            _runtime.enabled=false;
            Assert.AreEqual(-1,(int)field.GetValue(_runtime));
            Assert.AreEqual(1,Game.Progression.Dungeon.Current.OpenChests & 1);
            Assert.Less(Vector3.Distance(hinge,lid.position),.001f);
            Assert.Greater(lid.TransformPoint(lipLocal).y,closedHeight+.18f);
            var opened=Photograph("kryptatruhe-offen",eye,focus);
            int changed=Enumerable.Range(0,opened.Length).Count(i=>
                Mathf.Abs(opened[i].r-closed[i].r)+Mathf.Abs(opened[i].g-closed[i].g)+Mathf.Abs(opened[i].b-closed[i].b)>24);
            Assert.Greater(changed,150);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Slot),out var saved));
            int id=900+2*saved.Dungeon.Depth;
            Assert.AreEqual(1,saved.Dungeon.Current.Loot.Count(l=>l.Id==id));
            var reloaded=new ArenaSimulation(seed,saved,1,LootCatalog.Version1);
            typeof(ArenaRuntime).GetMethod("InstallNewRun",Hidden).Invoke(_runtime,new object[]{reloaded,"Kryptatruhe geladen"});
            yield return null;
            Present();
            var reopened=Find("Dungeon_Chest_Lid_0");
            Assert.Greater(reopened.TransformPoint(lipLocal).y,closedHeight+.18f);
            Assert.IsFalse(Game.ActOnHunger(HungerAction.OpenWestChest).Accepted);
            Assert.AreEqual(1,Game.Progression.Dungeon.Current.Loot.Count(l=>l.Id==id));
            TestContext.WriteLine("Seed "+seed+", Truhe 0, Scharnier stabil, sichtbare Änderung "+changed+" Pixel, nach Laden ein Beutestapel.");
        }
    }
}
#endif
