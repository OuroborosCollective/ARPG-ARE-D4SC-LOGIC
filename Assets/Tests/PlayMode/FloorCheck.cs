using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
        public IEnumerator NeueMarktflaecheBleibtSichtbar(){
#if UNITY_EDITOR
            _runtime.enabled=false;
            var p=CharacterProgression.CreateEntryProfile();
            DungeonFixtureSet(p,"EntryAct",2);
            typeof(ArenaRuntime).GetMethod("InstallNewRun",Flags).Invoke(_runtime,new object[]{new ArenaSimulation(71,p,1,LootCatalog.Version1),"Marktpflaster"});
            yield return null;yield return null;
            var method=typeof(UnityEditor.HandleUtility).GetMethod("IntersectRayMesh",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
            Assert.IsNotNull(method);
            var hits=new List<string>();
            foreach(float x in new[]{34,38,44,52,55}){
                float best=-900;string top="";
                var ray=new Ray(new Vector3(x,200,-6),Vector3.down);
                foreach(var f in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)){
                    var renderer=f.GetComponent<MeshRenderer>();
                    if(!renderer||!renderer.enabled||!renderer.bounds.IntersectRay(ray)||!f.sharedMesh)continue;
                    object[] args={ray,f.sharedMesh,f.transform.localToWorldMatrix,new RaycastHit()};
                    if(!(bool)method.Invoke(null,args))continue;
                    float h=((RaycastHit)args[3]).point.y;
                    string path=f.name;for(var t=f.transform.parent;t;t=t.parent)path=t.name+"/"+path;
                    if(h>best){best=h;top=path;}
                }
                hits.Add(top);Debug.Log("WING_FLOOR_AT "+x+" HEIGHT "+best+" "+top);
            }
            Assert.IsTrue(hits.All(name=>name.Contains("Art_RegionWing2")),"Market paving under foreign geometry: "+string.Join(" | ",hits));
#endif
            yield return null;
        }
    }
}
