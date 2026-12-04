#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed class IndoorVisibilityTests : EntryArtRuntimeFixture
    {
        private static int Changed(Color32[] a, Color32[] b)
        {
            int changed = 0;
            for (int i = 0; i < a.Length; i++)
                if (Mathf.Abs(a[i].r-b[i].r) + Mathf.Abs(a[i].g-b[i].g) + Mathf.Abs(a[i].b-b[i].b) > 24)
                    changed++;
            return changed;
        }

        private void MeasurePass(string label, Vector3 eye, Vector3 focus, bool outdoors)
        {
            Present();
            var camera = Camera.main;
            var renderer = camera.GetUniversalAdditionalCameraData().scriptableRenderer;
            var features = (List<ScriptableRendererFeature>)typeof(ScriptableRenderer)
                .GetProperty("rendererFeatures", Hidden).GetValue(renderer);
            var mist = features.Single(f => f && f.GetType().Name == "AshenOutdoorFogFeature");
            Assert.IsTrue(mist.isActive && RenderSettings.fog, "Der Versuch braucht die echte Kamerafunktion und den Gebietsnebel.");
            ulong hash = Game.ComputeWorldHash();
            var first = Photograph(label+"-kontrolle", eye, focus);
            var active = Photograph(label+"-normal", eye, focus);
            Color32[] off;
            try
            {
                mist.SetActive(false);
                off = Photograph(label+"-ohne-aussenpass", eye, focus);
            }
            finally { mist.SetActive(true); }
            int repeat = Changed(first,active), effect = Changed(active,off);
            TestContext.WriteLine(label+" Wiederholungsabweichung="+repeat+" Außenpass="+effect+" von "+active.Length+" Pixeln");
            Assert.AreEqual(hash, Game.ComputeWorldHash());
            Assert.Less(repeat, 2000, "Das feste Vergleichsbild muss stabil sein.");
            if (outdoors) Assert.Greater(effect, repeat+1500, "Die Alte Mühle behält den sichtbaren Außennebel.");
            else Assert.LessOrEqual(effect, repeat+100, "Der Außennebel überdeckt den Boden im Innenraum "+label+".");
        }

        private void AssertFallenMasonry(string root, Vector3 focus, Vector3 offset, string photo)
        {
            var debris = Find(root);
            var art = debris.Find("Art_CryptFallenMasonry");
            Photograph(art ? photo : photo+"-ausgangszustand",focus+offset,focus);
            Assert.IsNotNull(art, "An der verbrauchten Kryptafallstelle fehlt das begehbare Bruchgestein.");
            Assert.IsTrue(art.gameObject.activeInHierarchy && !debris.GetComponent<Renderer>().enabled);
            Assert.IsFalse(art.GetComponentsInChildren<Collider>(true).Any(c=>c.enabled));
            var pieces = art.GetComponentsInChildren<MeshRenderer>();
            Assert.AreEqual(7,pieces.Length);
            var models = new System.Collections.Generic.HashSet<string>();
            foreach (var piece in pieces)
            {
                var filter = piece.GetComponent<MeshFilter>();
                models.Add(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(filter.sharedMesh)));
                Assert.IsTrue(piece.sharedMaterial.shader.isSupported && piece.sharedMaterial.mainTexture &&
                    piece.sharedMaterial.GetTexture("_BumpMap"));
                var bounds=piece.bounds;
                Assert.That(bounds.min.y,Is.InRange(-.01f,.025f));
                Assert.That(bounds.max.y,Is.InRange(.09f,.29f));
                Assert.IsTrue(bounds.max.x <= -.45f || bounds.min.x >= .45f, "Die freie Mittelspur bleibt sichtbar.");
                Assert.Less(new Vector2(Mathf.Abs(bounds.center.x)+bounds.extents.x,
                    Mathf.Abs(bounds.center.z - focus.z)+bounds.extents.z).magnitude, ArenaSimulation.CryptTrapRadiusMm/1000f);
            }
            CollectionAssert.AreEquivalent(new[]{"66bbb4e4bcb5d384db7e0afc2db60d53","ea91a82cee0f7e6419dba7242119b64b","4aae08cb924e47f4a938b50c0ce65051"},models);
            Compare(photo+"-gestein",focus,offset,pieces,new Renderer[0]);
        }

        [UnityTest, Timeout(360000)]
        public IEnumerator OutdoorMistStaysAtTheMillAndTheCryptWarningIsVisible()
        {
            var profile = CharacterProgression.CreateEntryProfile();
            typeof(CharacterProgression).GetMethod("EnterVillage", Hidden).Invoke(profile, null);
            for (int i=0; i<4; i++)
                typeof(CharacterProgression).GetMethod("DiscoverHungerClue", Hidden).Invoke(profile, null);
            typeof(CharacterProgression).GetMethod("ChooseHungerSupply", Hidden).Invoke(profile, new object[] { HungerChoice.Protect });
            typeof(CharacterProgression).GetMethod("TravelHunger", Hidden).Invoke(profile, new object[] { 4,false });
            Boot(profile);
            Walk(0,6900); Walk(5650,6900);
            var wheel = Find("OldMill_Wheel").position;
            MeasurePass("sicht-muehle",wheel+new Vector3(-5.4f,1.15f,-2f),wheel,true);
            Walk(0,6900); Walk(0,24000); TravelTo(5);
            yield return null;
            Walk(0,18000);
            MeasurePass("sicht-speicher",new Vector3(-1.3f,2.7f,9.5f),new Vector3(0,2.85f,21),false);
            Assert.IsTrue(Game.ActOnHunger(HungerAction.InspectSeal).Accepted);
            Assert.IsTrue(Game.ActOnHunger(HungerAction.BreakDungeonSeal).Accepted);
            Walk(0,24000); TravelTo(6);
            yield return null;
            Assert.IsTrue(Game.InDungeon && Game.Progression.Dungeon.Depth==1);
            var risk=Game.Progression.Investigation;
            for (int tick=0; tick<100 && risk.TrapTicks==0; tick++)
            {
                Game.SetMoveInput(0,10000);
                Game.Step();
            }
            Game.SetMoveInput(0,0);
            Assert.AreEqual(10,risk.TrapTicks);
            typeof(ArenaRuntime).GetMethod("UpdateInvestigationPresentation",Hidden).Invoke(_runtime,null);
            var warning=Find("Dungeon_Fall_Warning");
            Assert.IsTrue(warning.gameObject.activeInHierarchy);
            Vector3 at=warning.position,offset=new Vector3(2.4f,3.8f,-5.7f);
            MeasurePass("sicht-krypta-warnung",at+offset,at,false);
            Compare("sicht-fallstelle",at,offset,new[]{warning.GetComponent<Renderer>()},new Renderer[0]);
            int hp=Game.PlayerHealth;
            Game.SetMoveInput(0,-10000);
            for (int tick=0; tick<10; tick++) Game.Step();
            Game.SetMoveInput(0,0);
            typeof(ArenaRuntime).GetMethod("UpdateInvestigationPresentation",Hidden).Invoke(_runtime,null);
            Present();
            Assert.AreEqual(-1,risk.TrapTicks);
            Assert.AreEqual(hp,Game.PlayerHealth,"Das Verlassen der markierten Fallzone muss schützen.");
            Assert.IsFalse(warning.gameObject.activeSelf);
            Assert.IsTrue(Find("Dungeon_Fallen_Debris").gameObject.activeInHierarchy);
            AssertFallenMasonry("Dungeon_Fallen_Debris",at,offset,"bruchkrypta");
            Walk(0,ArenaSimulation.CryptTrapZmm);
            Assert.AreEqual(-1,risk.TrapTicks);
            Assert.IsTrue(Game.CanStand(Game.PlayerXmm,Game.PlayerZmm));

            typeof(ArenaRuntime).GetMethod("SaveCharacter",Hidden,null,System.Type.EmptyTypes,null).Invoke(_runtime,null);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Slot),out var saved));
            Assert.AreEqual(-1,saved.Investigation.TrapTicks);
            Assert.AreEqual(Game.Progression.Dungeon.Seed,saved.Dungeon.Seed);
            object[] slotArgs = {null};
            Assert.IsTrue((bool)typeof(ArenaRuntime).GetMethod("TryLoadCharacter",Hidden).Invoke(_runtime,slotArgs));
            var progress=(CharacterProgression)slotArgs[0];
            const System.Reflection.BindingFlags statics=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic;
            ulong runSeed=(ulong)typeof(ArenaRuntime).GetField("DemoSeed",statics).GetRawConstantValue();
            var catalog=(LootCatalog)typeof(ArenaRuntime).GetMethod("InstalledEquipmentCatalog",statics).Invoke(null,null);
            var maps=(JourneyMapCatalog)typeof(ArenaRuntime).GetField("_journeyMaps",Hidden).GetValue(_runtime);
            var loaded=new ArenaSimulation(runSeed,progress,Game.CryptDepth,catalog,maps);
            typeof(ArenaRuntime).GetMethod("InstallNewRun",Hidden).Invoke(_runtime,new object[]{loaded,"Fallstelle geladen"});
            yield return null;
            Present();
            Assert.AreEqual(-1,Game.Progression.Investigation.TrapTicks);
            Assert.AreEqual(saved.Dungeon.Seed,Game.Progression.Dungeon.Seed);
            Assert.IsFalse(Find("Dungeon_Fall_Warning").gameObject.activeSelf);
            AssertFallenMasonry("Dungeon_Fallen_Debris",at,offset,"bruchkrypta-geladen");
            TestContext.WriteLine("Fallstelle nach zehn 100-ms-Ticks verbraucht, rechtzeitig verlassen, HP="+hp+"; Dungeon-Seed und Fallzustand zurückgelesen.");
        }
        [UnityTest, Timeout(360000)]
        public IEnumerator ExistingNonProceduralCryptSavesKeepTheirSpentFall()
        {
            // The old seal action produces a supported serialized Act 6 without a generated dungeon.
            var profile=CharacterProgression.CreateEntryProfile();
            for(int i=0;i<4;i++) typeof(CharacterProgression).GetMethod("DiscoverHungerClue",Hidden).Invoke(profile,null);
            typeof(CharacterProgression).GetMethod("ChooseHungerSupply",Hidden).Invoke(profile,new object[]{HungerChoice.Protect});
            typeof(CharacterProgression).GetMethod("TravelHunger",Hidden).Invoke(profile,new object[]{5,false});
            Boot(profile);
            Walk(0,18000);
            Assert.IsTrue(Game.ActOnHunger(HungerAction.InspectSeal).Accepted);
            Assert.IsTrue(Game.ActOnHunger(HungerAction.BreakSeal).Accepted);
            Walk(0,24000);TravelTo(6);
            yield return null;
            Assert.IsFalse(Game.InDungeon);
            Walk(0,ArenaSimulation.CryptTrapZmm);
            for (int tick=0;tick<10 && Game.Progression.Investigation.TrapTicks>0;tick++) Game.Step();
            Assert.AreEqual(-1,Game.Progression.Investigation.TrapTicks);
            typeof(ArenaRuntime).GetMethod("UpdateInvestigationPresentation",Hidden).Invoke(_runtime,null);
            Present();
            var spent=Find("HiddenCrypt_SpentFall");
            AssertFallenMasonry("HiddenCrypt_SpentFall",spent.position,new Vector3(2.4f,3.8f,-5.7f),"bruchkrypta-altstand");
            typeof(ArenaRuntime).GetMethod("SaveCharacter",Hidden,null,System.Type.EmptyTypes,null).Invoke(_runtime,null);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Slot),out var saved));
            Assert.AreEqual(-1,saved.Investigation.TrapTicks);
            Assert.IsFalse(saved.Dungeon.Active);
            TestContext.WriteLine("Kompatibilitätslauf mit altem Siegelpfad: Akt 6 ohne generierte Dungeon-Daten, gespeicherte verbrauchte Fallstelle.");
        }
    }
}
#endif
