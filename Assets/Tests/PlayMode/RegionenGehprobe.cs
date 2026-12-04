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
        public IEnumerator NeueRegionalhoefeAmSpielweg() {
            _runtime.enabled=false;
            foreach(int act in new[]{2,3,4,5,6,7,9,10,11}){
                var p=act==11?new CharacterProgression():CharacterProgression.CreateEntryProfile();
                if(act!=11)DungeonFixtureSet(p,"EntryAct",act);
                var sim=new ArenaSimulation(71,p,act==11?2:1,LootCatalog.Version1);
                typeof(ArenaRuntime).GetMethod("InstallNewRun",Flags).Invoke(_runtime,new object[]{sim,"Gehprobe"});
                yield return null;yield return null;
                var c=RegionalCourt.For(act);
                var art=Find("Art_RegionWing"+act);Assert.IsNotNull(art,"Missing private art "+act);
                Assert.IsTrue(art.GetComponentsInChildren<MeshRenderer>().All(r=>r.sharedMaterials.All(m=>m && m.shader && m.shader.isSupported)),c.Name+" material");
                var renderers=art.GetComponentsInChildren<MeshRenderer>();
                var meshes=art.GetComponentsInChildren<MeshFilter>();
                long triangles=meshes.Sum(f=>Enumerable.Range(0,f.sharedMesh.subMeshCount).Sum(part=>(long)(f.sharedMesh.GetIndexCount(part)/3)));
                Debug.Log("REGION_COST act="+act+" renderers="+renderers.Length+" triangles="+triangles+" materials="+renderers.SelectMany(r=>r.sharedMaterials).Distinct().Count());
                // All actors, controls and chapter projection run through the normal simulation after chapter setup.
                MoveStory(0,c.Centre*1000);
                if(act==2){MoveStory(0,-9000);MoveStory(22000,-9000);}
                if(act==11){MoveStory(0,-11000);MoveStory(23000,-11000);}
                MoveStory((c.Threshold-1)*1000,c.Centre*1000);
                MoveStory((c.Hall+1)*1000,c.Centre*1000);
                MoveStory((c.End-2)*1000,c.Centre*1000);
                for(int prop=0;prop<2;prop++)Assert.IsFalse(Game.CanStand(c.PropX(prop)*1000,c.PropZ(prop)*1000),c.Name);
                Assert.IsFalse(Game.CanStand(c.End*1000L+1,c.Centre*1000L));
                typeof(ArenaRuntime).GetMethod("UpdatePresentation",Flags).Invoke(_runtime,new object[]{1f});
                WorldDesignPhoto("Region-"+act,new Vector3(c.Hall-2,4.7f,c.Centre-3.1f),new Vector3(c.End,2.4f,c.Centre+2),67);
                MoveStory((c.Hall+1)*1000,c.Centre*1000);MoveStory((c.Threshold-1)*1000,c.Centre*1000);
                Debug.Log("REGION_WALKED "+act+" "+c.Name);
            }
        }
    }
}
