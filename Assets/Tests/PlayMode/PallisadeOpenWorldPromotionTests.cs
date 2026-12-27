#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using NUnit.Framework;
using AreArpg.UnityClient;
using Object=UnityEngine.Object;
namespace AreArpg.PlayMode.Tests
{
    // A failed precondition must never give teardown ownership of somebody else's checkpoint.
    internal sealed class PilotQaSaveSlot
    {
        private string[] owned;

        public void Acquire(string slot)
        {
            Assert.IsNull(owned);
            var keys=new[]{slot,slot+"_backup",slot+"_regional_v1",slot+"_regional_v1_backup"};
            foreach(var key in keys) Assert.IsFalse(PlayerPrefs.HasKey(key),"Occupied pilot QA key "+key);
            owned=keys;
        }

        public void Release()
        {
            if(owned==null)return;
            foreach(var key in owned)PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
            owned=null;
        }
    }

    public sealed class PallisadeOpenWorldPromotionTests
    {
        readonly PilotQaSaveSlot qaSlot=new PilotQaSaveSlot();
        [Test]
        public void Issue879OccupiedRegionalBackupSurvivesRejectedSlot()
        {
            const string key=Slot+"_regional_v1_backup";
            Assert.IsFalse(PlayerPrefs.HasKey(key));
            try
            {
                PlayerPrefs.SetString(key,"owned by another run");
                Assert.Throws<AssertionException>(()=>qaSlot.Acquire(Slot));
                qaSlot.Release();
                Assert.AreEqual("owned by another run",PlayerPrefs.GetString(key));
            }
            finally{PlayerPrefs.DeleteKey(key);PlayerPrefs.Save();}
        }

        const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        const string Slot="ARE_PALLISADE_OPENWORLD_QA_original_save_20261226";
        [UnityTest,Timeout(120000)]
        public IEnumerator ExistingPallisadeIdentitySaveKeysAndOriginalVillageCheckpointRemainValid()
        {
            var isolated=Environment.GetEnvironmentVariable("ARE_PALLISADE_QA_CONFIG_HOME");
            Assert.IsFalse(string.IsNullOrEmpty(isolated),"explicit isolated QA config home required");
            Assert.IsTrue(Application.persistentDataPath.StartsWith(isolated+"/",StringComparison.Ordinal),"QA must not touch actual Pallisade PlayerPrefs");
            Assert.AreEqual("OuroborosCollective",Application.companyName);
            Assert.AreEqual("ARE Ashen Crypt",Application.productName);
            Assert.AreEqual("com.ouroboroscollective.areashencrypt",PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android));
            var policy=typeof(ArenaRuntime).Assembly.GetType("AreArpg.UnityClient.OpenWorldPilotActivation",true);
            var stat=BindingFlags.Static|BindingFlags.NonPublic;
            Assert.IsTrue((bool)policy.GetProperty("Active",stat).GetValue(null));
            Assert.IsFalse((bool)policy.GetProperty("UsesPrivateSaveSlot",stat).GetValue(null));
            var match=policy.GetMethod("MatchesIdentity",stat);
            Assert.IsTrue((bool)match.Invoke(null,new object[]{"OuroborosCollective","ARE Ashen Crypt"}));
            Assert.IsFalse((bool)match.Invoke(null,new object[]{"OC_OpenWorldPilot_20261224","OpenWorldPilotGame_20261224"}));
            var previous=SceneManager.GetActiveScene();
            var old=previous.GetRootGameObjects().Where(q=>q.GetComponent<ArenaRuntime>()!=null||q.GetComponentsInChildren<Camera>(true).Length!=0||q.GetComponentsInChildren<Light>(true).Length!=0||q.GetComponentsInChildren<Renderer>(true).Length!=0).ToArray();
            var active=old.Select(q=>q.activeSelf).ToArray();foreach(var q in old)q.SetActive(false);
            Scene scene=default;GameObject host=null;
            try
            {
                scene=SceneManager.CreateScene("AshenEntry");SceneManager.SetActiveScene(scene);
                host=new GameObject("QA Pallisade legacy-save proof");host.SetActive(false);
                var r=host.AddComponent<ArenaRuntime>();var entry=typeof(ArenaRuntime).GetField("_entryProfile",Hidden);
                var prop=typeof(ArenaRuntime).GetProperty("LegacyCharacterKey",Hidden);var slot=typeof(ArenaRuntime).GetField("EditorTestSaveKey",Hidden);
                entry.SetValue(r,true);Assert.AreEqual("ARE_ARPG_entry_v1",prop.GetValue(r));
                entry.SetValue(r,false);Assert.AreEqual("ARE_ARPG_character_ac1",prop.GetValue(r));
                // No existing production PlayerPrefs key is read or written; exercise the exact old source in a QA slot.
                slot.SetValue(r,Slot);Assert.AreEqual(Slot,prop.GetValue(r));
                var source=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Tests/PlayMode/OpenWorldNorthFixture/actual-unlocked-village.txt");
                Assert.IsNotNull(source);qaSlot.Acquire(Slot);PlayerPrefs.SetString(Slot,source.text);PlayerPrefs.Save();
                host.SetActive(true);yield return null;
                var g=r.Simulation;Assert.IsTrue(g.IsVillage&&g.Progression.Woodland.ReachedAschenzoll);
                Assert.IsFalse(g.Progression.Freight.Reported);Assert.IsFalse(g.Progression.OpenWorldPilotTransit.HasValue);
                Assert.IsFalse((bool)typeof(ArenaRuntime).GetField("_storageFault",Hidden).GetValue(r));
                Assert.IsNotNull(Resources.Load<GameObject>("ARE/Fjordwellen/Guard"));
                Assert.IsNotNull(Resources.Load<TextAsset>("ARE/OpenWorldPilot/BridgeTerrain"));
                Debug.Log("PALLISADE_PROMOTION_LEGACY_SAVE_PASS original company/product/Android ID and save-key namespace; real original village checkpoint loaded in isolated QA slot");
            }
            finally
            {
                if(host!=null)Object.DestroyImmediate(host);
                if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);
                qaSlot.Release();
                for(int i=0;i<old.Length;i++)if(old[i]!=null)old[i].SetActive(active[i]);
            }
            if(scene.IsValid()&&scene.isLoaded)yield return SceneManager.UnloadSceneAsync(scene);
        }
    }
}
#endif
