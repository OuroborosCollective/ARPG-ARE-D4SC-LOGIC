using System;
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
        private void FjordMove(int x,int z)
        {
            for(int tick=0;tick<320;tick++){
                long dx=x*1000L-Game.PlayerXmm,dz=z*1000L-Game.PlayerZmm;
                if(Math.Abs(dx)<550 && Math.Abs(dz)<550){Game.SetMoveInput(0,0);DungeonProject();return;}
                Game.SetMoveInput(Math.Abs(dx)<500?0:Math.Sign(dx)*10000,Math.Abs(dz)<500?0:Math.Sign(dz)*10000);
                if(Game.Monsters.Any(m=>!m.IsDead && Math.Abs(m.Xmm-Game.PlayerXmm)<4500 && Math.Abs(m.Zmm-Game.PlayerZmm)<4500)){
                    Game.ActivateSkill(0);Game.ActivateSkill(1);
                }
                Game.Step();
                Assert.IsFalse(Game.GameOver,"Klippenburg route ended with a defeated hero");
            }
            Assert.Fail("Unreachable destination "+x+"/"+z+"; moved to "+Game.PlayerXmm+"/"+Game.PlayerZmm);
        }
#if UNITY_EDITOR
        private static (float z, Transform surface) FirstPortalSurface(GameObject art,float x,float fromZ)
        {
            // Trace the mesh triangles Unity draws, including the imported gate kits; the game art is deliberately passive.
            var method=typeof(UnityEditor.HandleUtility).GetMethod("IntersectRayMesh",
                System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public);
            Assert.IsNotNull(method);
            var ray=new Ray(new Vector3(x,1.65f,fromZ),Vector3.forward);
            float first=float.PositiveInfinity;Transform owner=null;
            foreach(var filter in art.GetComponentsInChildren<MeshFilter>()){
                var renderer=filter.GetComponent<MeshRenderer>();
                if(!renderer || !renderer.enabled || renderer.forceRenderingOff || !filter.sharedMesh || !renderer.bounds.IntersectRay(ray))continue;
                object[] args={ray,filter.sharedMesh,filter.transform.localToWorldMatrix,new RaycastHit()};
                if(!(bool)method.Invoke(null,args))continue;
                var hit=(RaycastHit)args[3];
                if(hit.point.z>=fromZ && hit.point.z<first){first=hit.point.z;owner=filter.transform;}
            }
            return(first,owner);
        }
#endif
        [UnityTest, Timeout(600000)]
        public IEnumerator FjordhafenBisKlippenburg()
        {
            InstallJourneyStationFixture();yield return null;DungeonProject();
            var art=Find("Art_FjordCastleRoute");Assert.IsNotNull(art,"The normal station entry binds the private art prefab.");
            var exterior=art.transform.Find("Fjord und Außenburg");var interior=art.transform.Find("Saal und Seitenkammern");
            Assert.IsNotNull(exterior);Assert.IsNotNull(interior);
            var all=art.GetComponentsInChildren<Transform>(true);
            Assert.AreEqual(4,all.Count(n=>n.name.StartsWith("ModularVikingVillage -")));
            Assert.Greater(all.Count(n=>n.name.StartsWith("Ravenhold -")),12);
            Assert.GreaterOrEqual(all.Count(n=>n.name.StartsWith("CastleForge -")),6);
            Assert.IsEmpty(art.GetComponentsInChildren<Collider>(true));
            var geometry=art.GetComponentsInChildren<MeshRenderer>(true);
            Assert.IsTrue(geometry.Any(r=>r.sharedMaterials.Any(m=>m && m.name=="Mondgraues Schlosspflaster" && m.mainTexture)),
                "The route binds the Hivemind grey cobble albedo.");
            Assert.GreaterOrEqual(geometry.Count(r=>r.sharedMaterials.Any(m=>m && m.shader && m.shader.name=="AshenCrypt/Art/Regional Brazier Flame")),8,
                "The actual private fire shader renders flames on the north road, in the bailey and in the hall.");
            Assert.AreEqual(4,all.Count(n=>n.name=="CastleForge - Wehrgangarkade"));
            Assert.IsTrue(all.Any(n=>n.name=="CastleForge - Baldachin des Hochsitzes"));

            FjordMove(-10,-4);FjordMove(-42,-4);Assert.AreEqual(FjordPlace.Village,Game.FjordPlace);
            Assert.IsTrue(exterior.gameObject.activeInHierarchy);Assert.IsFalse(interior.gameObject.activeInHierarchy);
            WorldDesignPhoto("Rotwellen-Fjordhafen",new Vector3(-38,3.8f,-9),new Vector3(-53,3.1f,5.3f),65);
            FjordMove(-42,14);FjordMove(-42,55);Assert.AreEqual(FjordPlace.CastleRoad,Game.FjordPlace);
            var lit=exterior.GetComponentsInChildren<Light>(true).Where(l=>l.enabled && l.gameObject.activeInHierarchy).ToArray();
            Assert.That(lit.Length,Is.InRange(1,2),"The mobile route bounds simultaneous local lights.");
            Assert.IsTrue(lit.All(l=>l.name.StartsWith("Signalfeuer") && l.shadows==LightShadows.None),"The gate signal lights are active near the approach.");
            WorldDesignPhoto("Klippenburg-Tor",new Vector3(-39.6f,3.1f,43.2f),new Vector3(-42.7f,6.6f,90),62);
            FjordMove(-42,83);Assert.AreEqual(FjordPlace.Bailey,Game.FjordPlace);
            Assert.IsTrue(interior.gameObject.activeInHierarchy,"The actual nave is visible from its exterior approach.");
#if UNITY_EDITOR
            var through=FirstPortalSurface(art,-42,97.8f);
            var shoulder=FirstPortalSurface(art,-48.7f,102.2f);
            Debug.Log($"FJORD_GATE_SIGHT center-z={through.z:F2} ({through.surface?.name}), shoulder-z={shoulder.z:F2} ({shoulder.surface?.name})");
            Assert.That(through.z,Is.InRange(118f,136.8f),"The eight-metre open doorway reaches opaque interior geometry beyond the entrance.");
            Assert.IsTrue(through.surface.IsChildOf(interior),"The centre ray hits the actual playable hall.");
            Assert.That(shoulder.z,Is.InRange(102.51f,102.85f),"Stone remains at eye height immediately beside the opening.");
            Assert.IsTrue(shoulder.surface.IsChildOf(exterior));
#endif
            FjordMove(-42,92);
            WorldDesignPhoto("Klippenburg-Offene-Saalpforte",new Vector3(-42.3f,2.62f,91.8f),new Vector3(-41.8f,2.75f,124),66);
            FjordMove(-42,108);Assert.AreEqual(FjordPlace.Hall,Game.FjordPlace);
            Assert.IsFalse(exterior.gameObject.activeInHierarchy);Assert.IsTrue(interior.gameObject.activeInHierarchy);
            WorldDesignPhoto("Klippenburg-Thronbogen",new Vector3(-42,3.2f,104.1f),new Vector3(-41.8f,3.8f,131),67);
            FjordMove(-42,114);FjordMove(-64,114);FjordMove(-20,114);FjordMove(-42,114);FjordMove(-42,133);
            var hero=(Transform)typeof(ArenaRuntime).GetField("_hero",Flags).GetValue(_runtime);
            Assert.That(hero.position.y,Is.InRange(3.43f,3.48f),"The normal player model climbs the throne dais.");
            long actualX=Game.PlayerXmm,actualZ=Game.PlayerZmm;
            typeof(ArenaRuntime).GetMethod("SaveCharacter",Flags,null,Type.EmptyTypes,null).Invoke(_runtime,null);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]),NativeJourneyMaps,out var restored));
            typeof(ArenaRuntime).GetMethod("InstallNewRun",Flags).Invoke(_runtime,new object[]{
                new ArenaSimulation(71,restored,1,LootCatalog.Version1,NativeJourneyMaps),"Rittersaal"});
            yield return null;DungeonProject();
            Assert.AreEqual(actualX,Game.PlayerXmm);Assert.AreEqual(actualZ,Game.PlayerZmm);
            Assert.AreEqual(FjordPlace.Hall,Game.FjordPlace);
            Assert.IsFalse(Find("Art_FjordCastleRoute").transform.Find("Fjord und Außenburg").gameObject.activeInHierarchy);
            FjordMove(-42,83);FjordMove(-42,14);FjordMove(-42,-4);FjordMove(-10,-4);FjordMove(0,-18);
            Assert.IsTrue(Game.AtWoodlandPassage);Assert.AreEqual(FjordPlace.None,Game.FjordPlace);
        }
    }
}
