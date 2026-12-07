using System;
using System.Reflection;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AreArpg.EditMode.Tests
{
    public class FadenwerkBindingTests
    {
        const string DbPath="Assets/FadenwerkData/AshenCryptDatabase.asset";
        [Test] public void PublishedTextIsBuildIncludedAndIntact()
        {var p=Resources.Load<AshenFadenwerkText>(AshenFadenwerkText.ResourceName);Assert.IsNotNull(p);Assert.IsTrue(p.Valid);}
        /// <summary>#180: Serach's lore and barks have their own binding and hash, match the authoring and reveal no origin.</summary>
        [Test] public void SerachLoreTextsMatchAuthoringAndRejectTampering()
        {
            var editor = Type.GetType("AshenFadenwerkEditor, Assembly-CSharp-Editor", true);
            var db = AssetDatabase.LoadAssetAtPath<ScriptableObject>(DbPath);
            var published = Resources.Load<AshenFadenwerkText>(AshenFadenwerkText.ResourceName);
            var compiled = (AshenFadenwerkText)editor.GetMethod("Compile").Invoke(null, new object[] { db });
            try
            {
                Assert.IsTrue(compiled.SerachLoreValid && published.SerachLoreValid && published.Valid && published.SerachValid);
                CollectionAssert.AreEqual(AreArpg.Core.AuthoredSerachLoreBinding.PublishedKeys(), published.serachLoreKeys);
                CollectionAssert.AreEqual(compiled.serachLoreKeys, published.serachLoreKeys);
                CollectionAssert.AreEqual(compiled.serachLoreTexts, published.serachLoreTexts);
                Assert.AreEqual(compiled.serachLoreSourceHash, published.serachLoreSourceHash);
                Assert.AreEqual("Was weißt du über mich?", published.SerachLoreTextFor("warning.ask"));
                Assert.AreEqual("Weil er den letzten Befehl noch trägt.\n\nNicht im Herzen. Im Metall.", published.SerachLoreTextFor("guard.line"));
                Assert.AreEqual("Dein Schatten ist heute zu spät.", published.SerachLoreTextFor("bark.10"));
                Assert.IsNull(published.SerachLoreTextFor("offer.intro"), "The lantern quest keeps its own texts");
                Assert.IsNull(published.SerachTextFor("warning.ask"));
                foreach (string text in published.serachLoreTexts)
                    Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(text, @"\bKönig\b|Immergrün|Ehemann|Gemahl"), text);
                compiled.serachLoreTexts[3] += "!";
                Assert.IsFalse(compiled.SerachLoreValid);
                Assert.IsFalse(compiled.Valid);
                Assert.IsNull(compiled.SerachLoreTextFor("warning.line"));
            }
            finally { UnityEngine.Object.DestroyImmediate(compiled); }
        }
        /// <summary>A bark that gains a game effect or loses a line is refused at publication.</summary>
        [Test] public void SerachLorePublicationRejectsEffectsAndMissingLines()
        {
            var editor = Type.GetType("AshenFadenwerkEditor, Assembly-CSharp-Editor", true);
            foreach (bool effect in new[] { true, false })
            {
                var db = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<ScriptableObject>(DbPath));
                try
                {
                    object barks = null;
                    foreach (object dialogue in (System.Collections.IList)db.GetType().GetField("dialogues").GetValue(db))
                        if ((string)dialogue.GetType().GetField("id").GetValue(dialogue) == AreArpg.Core.AuthoredSerachLoreBinding.BarksDialogueId) barks = dialogue;
                    Assert.IsNotNull(barks);
                    var nodes = (System.Collections.IList)barks.GetType().GetField("nodes").GetValue(barks);
                    if (effect)
                    {
                        var choice = ((System.Collections.IList)nodes[4].GetType().GetField("choices").GetValue(nodes[4]))[0];
                        choice.GetType().GetField("action").SetValue(choice, "giveKit");
                    }
                    else nodes.RemoveAt(9);
                    var error = Assert.Throws<TargetInvocationException>(() => editor.GetMethod("Compile").Invoke(null, new object[] { db }));
                    StringAssert.Contains(effect ? "keine eigene Spielwirkung" : "unvollständig", error.InnerException.Message);
                }
                finally { UnityEngine.Object.DestroyImmediate(db); }
            }
        }
        [Test] public void ValidDraftCompilesToPublishedHash()
        {
            var type=Type.GetType("AshenFadenwerkEditor, Assembly-CSharp-Editor",true);
            var db=AssetDatabase.LoadAssetAtPath<ScriptableObject>(DbPath);
            var compiled=(AshenFadenwerkText)type.GetMethod("Compile").Invoke(null,new object[]{db});
            try { Assert.AreEqual(AshenFadenwerkText.ResourceName,compiled.name); Assert.IsTrue(compiled.Valid); Assert.AreEqual(Resources.Load<AshenFadenwerkText>(AshenFadenwerkText.ResourceName).sourceHash,compiled.sourceHash); }
            finally { UnityEngine.Object.DestroyImmediate(compiled); }
        }
        [Test] public void NordwechselPublishesTheValidatedThreeCoreObjectives()
        {
            var editor = Type.GetType("AshenFadenwerkEditor, Assembly-CSharp-Editor", true);
            var db = AssetDatabase.LoadAssetAtPath<ScriptableObject>(DbPath);
            var compiled = (AshenFadenwerkText)editor.GetMethod("Compile").Invoke(null, new object[] { db });
            try
            {
                var published = Resources.Load<AshenFadenwerkText>(AshenFadenwerkText.ResourceName);
                Assert.IsTrue(published.NordwechselValid && compiled.NordwechselValid);
                CollectionAssert.AreEqual(compiled.nordwechselObjectives, published.nordwechselObjectives);
                compiled.nordwechselObjectives[0] += "!";
                Assert.IsFalse(compiled.NordwechselValid);
                Assert.IsFalse(compiled.Valid);
            }
            finally { UnityEngine.Object.DestroyImmediate(compiled); }
        }

        [Test] public void SerachTextsMatchAuthoringAndRejectTampering()
        {
            var editor = Type.GetType("AshenFadenwerkEditor, Assembly-CSharp-Editor", true);
            var db = AssetDatabase.LoadAssetAtPath<ScriptableObject>(DbPath);
            var published = Resources.Load<AshenFadenwerkText>(AshenFadenwerkText.ResourceName);
            var compiled = (AshenFadenwerkText)editor.GetMethod("Compile").Invoke(null, new object[] { db });
            try
            {
                Assert.IsTrue(compiled.SerachValid && published.SerachValid);
                CollectionAssert.AreEqual(compiled.serachKeys, published.serachKeys);
                CollectionAssert.AreEqual(compiled.serachTexts, published.serachTexts);
                Assert.AreEqual(compiled.serachSourceHash, published.serachSourceHash);
                compiled.serachTexts[0] += "!";
                Assert.IsFalse(compiled.SerachValid);
                Assert.IsFalse(compiled.Valid);
                Assert.IsNull(compiled.SerachTextFor("offer.intro"));
            }
            finally { UnityEngine.Object.DestroyImmediate(compiled); }
        }

        /// <summary>Chapters 6 and 7 and the five objectives are published with the offer, bound to the Core's stable IDs.</summary>
        [Test] public void SerachEmbersAndReturnsArePublishedWithTheirObjectives()
        {
            var editor = Type.GetType("AshenFadenwerkEditor, Assembly-CSharp-Editor", true);
            var db = AssetDatabase.LoadAssetAtPath<ScriptableObject>(DbPath);
            var published = Resources.Load<AshenFadenwerkText>(AshenFadenwerkText.ResourceName);
            var compiled = (AshenFadenwerkText)editor.GetMethod("Compile").Invoke(null, new object[] { db });
            try
            {
                CollectionAssert.AreEqual(AreArpg.Core.AuthoredSerachBinding.Keys, published.serachKeys);
                CollectionAssert.AreEqual(compiled.serachObjectives, published.serachObjectives);
                Assert.AreEqual(AreArpg.Core.AuthoredSerachBinding.ObjectiveIds.Length, published.serachObjectives.Length);
                Assert.AreEqual("Ein Funke fehlt.\n\nDie Laterne brennt, aber sie kennt jetzt eine Lüge.", published.SerachTextFor("return.dark"));
                Assert.AreEqual("Es war leer.", published.SerachTextFor("answer.ember.open_grave.empty"));
                Assert.AreEqual("Kehre zur Laterne des Dochtpilgers zurück.", published.SerachObjectiveFor(4));
                Assert.IsNull(published.SerachObjectiveFor(5));
                Assert.IsNull(published.SerachObjectiveFor(-1));
                compiled.serachObjectives[2] += "!";
                Assert.IsFalse(compiled.SerachValid);
                Assert.IsFalse(compiled.Valid);
                Assert.IsNull(compiled.SerachObjectiveFor(0));
            }
            finally { UnityEngine.Object.DestroyImmediate(compiled); }
        }

        [Test] public void SerachPublicationRejectsAReturnNodeWithItsOwnEffect()
        {
            var editor = Type.GetType("AshenFadenwerkEditor, Assembly-CSharp-Editor", true);
            var db = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<ScriptableObject>(DbPath));
            try
            {
                var dialogue = db.GetType().GetMethod("FindDialogue").Invoke(db, new object[] { AreArpg.Core.AuthoredSerachBinding.DialogueId });
                var node = dialogue.GetType().GetMethod("FindNode").Invoke(dialogue, new object[] { "return.good" });
                var choices = (System.Collections.IList)node.GetType().GetField("choices").GetValue(node);
                choices[0].GetType().GetField("action").SetValue(choices[0], "completeQuest");
                var error = Assert.Throws<TargetInvocationException>(() => editor.GetMethod("Compile").Invoke(null, new object[] { db }));
                StringAssert.Contains("keine eigene Spielwirkung", error.InnerException.Message);
            }
            finally { UnityEngine.Object.DestroyImmediate(db); }
        }

        [Test] public void NordwechselPublicationRejectsAnInvalidAuthoredObjective()
        {
            var editor = Type.GetType("AshenFadenwerkEditor, Assembly-CSharp-Editor", true);
            var db = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<ScriptableObject>(DbPath));
            try
            {
                var quest = db.GetType().GetMethod("FindQuest").Invoke(db, new object[] { AshenFadenwerkText.NordwechselQuestId });
                var goals = (System.Collections.IList)quest.GetType().GetField("objectives").GetValue(quest);
                var loot = goals[1];
                loot.GetType().GetField("count").SetValue(loot, 0);
                var error = Assert.Throws<TargetInvocationException>(() => editor.GetMethod("Compile").Invoke(null, new object[] { db }));
                StringAssert.Contains("Anzahl muss mindestens 1 sein", error.InnerException.Message);
            }
            finally { UnityEngine.Object.DestroyImmediate(db); }
        }

        [Test] public void LivingChronicleKeysArePublishedFromValidFadenwerkDialogues()
        {
            var published = Resources.Load<AshenFadenwerkText>(AshenFadenwerkText.ResourceName);
            Assert.IsNotNull(published);
            Assert.IsTrue(published.Valid);
            Assert.IsTrue(published.ChronicleValid, "Published Chronicle must carry a valid independent content hash");
            var db = AssetDatabase.LoadAssetAtPath<ScriptableObject>(DbPath);
            var editor = Type.GetType("AshenFadenwerkEditor, Assembly-CSharp-Editor", true);
            var compiled = (AshenFadenwerkText)editor.GetMethod("Compile").Invoke(null, new object[] { db });
            try
            {
                Assert.IsTrue(compiled.ChronicleValid);
                CollectionAssert.AreEqual(compiled.chronicleKeys, published.chronicleKeys);
                CollectionAssert.AreEqual(compiled.chronicleTexts, published.chronicleTexts);
                Assert.AreEqual(compiled.chronicleSourceHash, published.chronicleSourceHash);
                foreach (string key in AreArpg.Core.ChronicleFadenwerkBinding.Keys)
                {
                    Assert.IsNotNull(AreArpg.Core.ChronicleFadenwerkBinding.DialogueId(key));
                    Assert.IsNotEmpty(published.ChronicleTextFor(key));
                }
                Assert.IsNull(published.ChronicleTextFor("chronicle.unknown"));
            }
            finally { UnityEngine.Object.DestroyImmediate(compiled); }
        }
        [Test] public void TamperedChronicleFadenwerkTextFailsClosed()
        {
            var published = Resources.Load<AshenFadenwerkText>(AshenFadenwerkText.ResourceName);
            var altered = UnityEngine.Object.Instantiate(published);
            try
            {
                altered.chronicleTexts[0] = "new text without authoring receipt";
                Assert.IsFalse(altered.ChronicleValid);
                Assert.IsFalse(altered.Valid);
                Assert.IsNull(altered.ChronicleTextFor("chronicle.camp.theft"));
            }
            finally { UnityEngine.Object.DestroyImmediate(altered); }
        }

        [Test] public void TamperedPublishedTextIsRejected()
        {
            var p=UnityEngine.Object.Instantiate(Resources.Load<AshenFadenwerkText>(AshenFadenwerkText.ResourceName));
            try{p.responses[0]="changed outside publication";Assert.IsFalse(p.Valid);}finally{UnityEngine.Object.DestroyImmediate(p);}
        }
        [TestCase("reward")][TestCase("objective")][TestCase("action")][TestCase("repeatable")]
        public void UnsupportedGameplayEditsDoNotChangePublishedAsset(string kind)
        {
            var original=AssetDatabase.LoadAssetAtPath<ScriptableObject>(DbPath);Assert.IsNotNull(original);
            var db=UnityEngine.Object.Instantiate(original);
            var published=Resources.Load<AshenFadenwerkText>(AshenFadenwerkText.ResourceName);string before=JsonUtility.ToJson(published);
            try
            {
                string json=JsonUtility.ToJson(db);
                if(kind=="reward")json=json.Replace("\"rewardKitId\":\"\"","\"rewardKitId\":\"free-reward\"");
                if(kind=="objective")json=json.Replace("ashen.hunger.stage.0","unknown-objective");
                if(kind=="action")json=json.Replace("\"action\":\"end\"","\"action\":\"giveKit\"");
                if(kind=="repeatable")json=json.Replace("\"repeatable\":false","\"repeatable\":true");
                JsonUtility.FromJsonOverwrite(json,db);
                var type=Type.GetType("AshenFadenwerkEditor, Assembly-CSharp-Editor",true);
                var e=Assert.Throws<TargetInvocationException>(()=>type.GetMethod("Compile").Invoke(null,new object[]{db}));
                Assert.IsInstanceOf<InvalidOperationException>(e.InnerException);
                Assert.AreEqual(before,JsonUtility.ToJson(published));
            }
            finally {UnityEngine.Object.DestroyImmediate(db);}
        }
    }
}
