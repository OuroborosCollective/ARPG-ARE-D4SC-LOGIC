using System;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using Fadenwerk;
using Fadenwerk.EditorTools;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class AshenFadenwerkEditor
{
    public const string DatabasePath="Assets/FadenwerkData/AshenCryptDatabase.asset";
    public const string PublishedPath="Assets/Resources/AshenFadenwerkText.asset";
    static readonly string[] Objectives={
        "Ilyan verbirgt etwas. Sprich mit ihm in der Aschengrenze.",
        "Folge dem Nordweg. Untersuche das Wegzeichen auf der Aschestrasse.",
        "Die Spur fuehrt zur alten Muehle. Untersuche das Verbandszeug westlich des Weges.",
        "Kehre ins Dorf zurueck: Mara informieren, Ilyan schuetzen oder Maras Fehlbestand aus eigenem Proviant ersetzen.",
        "Kehre zur Muehle zurueck. Untersuche die verlassenen Lagerstaetten nordwestlich des Weges."};
    static readonly string[] Labels={"BEI ILYAN: Nach seinem Geheimnis fragen","AM WEGZEICHEN: Verband und Spuren untersuchen",
        "IM LAGER: Verbandszeug und Essensreste untersuchen","BEI MARA: Hilfe offenlegen – Mara erfährt das Geheimnis",
        "BEI ILYAN: Schweigen zusagen – Fehlbestand bleibt","BEI MARA: Geheimnis bewahren, Lager auffüllen",
        "AN DEN BETTEN: Das Verschwinden untersuchen"};
    static readonly string[] Responses={
        "Ilyan: Ich bringe Verwundeten heimlich Essen. Folge der Aschestrasse zur alten Muehle.",
        "Ein Verband haengt am Wegzeichen. Fussspuren fuehren nach Norden zur Muehle.",
        "Verbandszeug und Essensreste belegen Ilyans Hilfe. Kehre zurueck: offenlegen, schuetzen oder Vorrat ersetzen.",
        "Mara erfährt von Ilyans Versorgung.","Ilyans Geheimnis bleibt bewahrt.","Der Core prüft und verbraucht die tatsächlich fehlenden Rationen.",
        "Im Verletztenlager fehlt ein Patient."};

    static AshenFadenwerkEditor()
    {
        FadenwerkAuthoringBridge.ReadState=State;
        FadenwerkAuthoringBridge.Command=Command;
    }
    [Serializable] class BridgeState
    {
        public string contract=AuthoredHungerBinding.Contract, questId=AuthoredHungerBinding.QuestId, publishedHash="", questStatus="editor";
        public bool installed, published, playing;
    }
    public static string State()
    {
        var p=AssetDatabase.LoadAssetAtPath<AshenFadenwerkText>(PublishedPath);
        var s=new BridgeState { installed=FadenwerkAuthoringBridge.Database?.FindQuest(AuthoredHungerBinding.QuestId)!=null,
            published=p!=null&&p.Valid,publishedHash=p!=null?p.sourceHash:"",playing=EditorApplication.isPlaying };
        if(s.playing){var r=UnityEngine.Object.FindFirstObjectByType<ArenaRuntime>();if(r!=null)s.questStatus=AuthoredHungerBinding.Status(r.Simulation?.Progression);}
        return JsonUtility.ToJson(s);
    }
    static string Command(string command)
    {
        if(command=="setup") Install();
        else if(command=="publish") Publish();
        else throw new InvalidOperationException("Unbekannter Spielbefehl.");
        return "{\"ok\":true}";
    }
    [MenuItem("Tools/Ashen Crypt/Fadenwerk/Autorenanbindung öffnen")]
    public static void Install()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Play-Modus zuerst beenden.");
        var db=AssetDatabase.LoadAssetAtPath<FadenwerkDatabase>(DatabasePath);
        if(db==null)
        {
            if(System.IO.File.Exists(DatabasePath))throw new InvalidOperationException("Datenbankpfad bereits belegt.");
            if(!AssetDatabase.IsValidFolder("Assets/FadenwerkData"))AssetDatabase.CreateFolder("Assets","FadenwerkData");
            db=ScriptableObject.CreateInstance<FadenwerkDatabase>();db.worldSeed="ashen-authoring-v1";
            var q=new QuestDef { id=AuthoredHungerBinding.QuestId,title="HUNGER HINTER DEN MAUERN",
                description="Ilyans geheime Versorgung, die alte Mühle und die verschwundenen Verletzten. Die bestehenden Spielregeln bleiben verbindlich.",requiredLevel=1,giverNpcId="ilyan" };
            for(int i=0;i<Objectives.Length;i++)q.objectives.Add(new ObjectiveDef {type="custom",targetId="ashen.hunger.stage."+i,count=1,text=Objectives[i]});
            db.quests.Add(q);
            // The authored Glutklamm quest only supplies text for the three existing Core states.
            var rift = new QuestDef { id = AshenFadenwerkText.NordwechselQuestId, title = "Der Nordwechsel", giverNpcId = "ilyan" };
            string[] riftIds = { "warden", "loot", "descent" };
            string[] riftTexts = {
                "Glutklamm: Besiege den Ember Warden und seine Wächter.",
                "Sichere die zurückgelassene Beute in der Glutklamm.",
                "Folge dem nördlichen Ausgang in die nächste Tiefe."
            };
            for (int i = 0; i < riftIds.Length; i++)
                rift.objectives.Add(new ObjectiveDef { type = "custom", targetId = rift.id + "." + riftIds[i], count = 1, text = riftTexts[i] });
            db.quests.Add(rift);
            var d=new DialogueDef {id=AuthoredHungerBinding.DialogueId,title="Ilyan / Mühle – gebundene Handlungen",startNodeId="hear_ilyan"};
            for(int i=0;i<7;i++)d.nodes.Add(new DialogueNode {id=AuthoredHungerBinding.ActionId((HungerAction)i),text=Responses[i],
                choices=new List<DialogueChoice>{new DialogueChoice {text=Labels[i],action="end"}}});
            db.dialogues.Add(d);AssetDatabase.CreateAsset(db,DatabasePath);AssetDatabase.SaveAssetIfDirty(db);
        }
        FadenwerkAuthoringBridge.UseDatabase(db);
    }
    static string Text(string s,string name,int max=2000)
    { if(string.IsNullOrWhiteSpace(s)||s.Length>max)throw new InvalidOperationException(name+": Text fehlt oder ist zu lang.");return s; }
    private static string[] ReadNordwechselObjectives(FadenwerkDatabase db)
    {
        var rifts = db.quests.Where(x => x != null && x.id == AshenFadenwerkText.NordwechselQuestId).ToArray();
        if (rifts.Length == 0) return null; // Previously published Hunger-only databases remain supported.
        if (rifts.Length != 1) throw new InvalidOperationException("Nordwechsel-Quest ist doppelt.");
        FadenwerkAuthoringBridge.ValidateQuestForPublication(db, AshenFadenwerkText.NordwechselQuestId);
        var rift = rifts[0];
        if (rift.giverNpcId != "ilyan" || !string.IsNullOrEmpty(rift.turnInNpcId) || rift.repeatable ||
            rift.requiredLevel != 1 || !string.IsNullOrEmpty(rift.rewardKitId) || rift.prerequisiteQuestIds.Count != 0 ||
            rift.objectives.Count != 3)
            throw new InvalidOperationException("Die drei Nordwechsel-Ziele bilden ausschließlich den Core-Verlauf ab.");
        var ids = new[] { "warden", "loot", "descent" };
        var riftTexts = new string[ids.Length];
        for (int i = 0; i < ids.Length; i++)
        {
            var objective = rift.objectives[i];
            if (objective == null || objective.type != "custom" || objective.count != 1 ||
                objective.targetId != AshenFadenwerkText.NordwechselQuestId + "." + ids[i])
                throw new InvalidOperationException("Ungültiges Nordwechsel-Ziel: " + ids[i]);
            riftTexts[i] = Text(objective.text, "Nordwechsel-Ziel");
        }
        return riftTexts;
    }
    /// <summary>Serach's lore (chapters 8-9) and barks (chapter 11): text-only nodes under their own binding and hash.</summary>
    private static void ReadSerachLore(FadenwerkDatabase db, AshenFadenwerkText result)
    {
        var lore = db.dialogues.Where(d => d != null && d.id == AuthoredSerachLoreBinding.DialogueId).ToArray();
        var barks = db.dialogues.Where(d => d != null && d.id == AuthoredSerachLoreBinding.BarksDialogueId).ToArray();
        if (lore.Length == 0 && barks.Length == 0) return; // Older author databases remain publishable.
        if (lore.Length != 1 || barks.Length != 1) throw new InvalidOperationException("Serachs Lore- und Bark-Dialog müssen genau einmal vorhanden sein.");
        var texts = SerachLoreNodes(lore[0], AuthoredSerachLoreBinding.Keys, "Serach-Lore")
            .Concat(SerachLoreNodes(barks[0], AuthoredSerachLoreBinding.BarkKeys, "Serach-Bark")).ToArray();
        result.serachLoreKeys = AuthoredSerachLoreBinding.PublishedKeys(); result.serachLoreTexts = texts;
        result.serachLoreSourceHash = result.SerachLoreContentHash();
    }
    private static string[] SerachLoreNodes(DialogueDef dialogue, string[] keys, string name)
    {
        if (dialogue.startNodeId != keys[0] || dialogue.nodes == null || dialogue.nodes.Count != keys.Length)
            throw new InvalidOperationException(name + ": Textknoten sind unvollständig.");
        var texts = new string[keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            var matches = dialogue.nodes.Where(n => n != null && n.id == keys[i]).ToArray();
            if (matches.Length != 1) throw new InvalidOperationException(name + "-Text fehlt oder ist doppelt: " + keys[i]);
            var node = matches[0]; var choice = node.choices != null && node.choices.Count == 1 ? node.choices[0] : null;
            if (choice == null || choice.action != "end" || !string.IsNullOrEmpty(choice.actionParam) ||
                !string.IsNullOrEmpty(choice.nextNodeId) || !string.IsNullOrEmpty(choice.requiresFlag) ||
                !string.IsNullOrEmpty(choice.conditionQuestId) || !string.IsNullOrEmpty(choice.conditionState))
                throw new InvalidOperationException(name + "-Textknoten dürfen keine eigene Spielwirkung haben.");
            texts[i] = Text(node.text, name + "-Text");
        }
        return texts;
    }
    private static void ReadSerach(FadenwerkDatabase db, AshenFadenwerkText result)
    {
        var quests = db.quests.Where(q => q != null && q.id == AuthoredSerachBinding.QuestId).ToArray();
        var dialogues = db.dialogues.Where(d => d != null && d.id == AuthoredSerachBinding.DialogueId).ToArray();
        if (quests.Length == 0 && dialogues.Length == 0) return; // Older author databases remain publishable.
        if (quests.Length != 1 || dialogues.Length != 1) throw new InvalidOperationException("Serachs Quest und Dialog müssen genau einmal vorhanden sein.");
        var quest = quests[0]; var dialogue = dialogues[0];
        FadenwerkAuthoringBridge.ValidateQuestForPublication(db, AuthoredSerachBinding.QuestId);
        // The Core owns order, places and completion; Fadenwerk supplies the five objective texts in that order.
        string[] objectives = AuthoredSerachBinding.ObjectiveIds;
        if (quest.giverNpcId != "resident.serach" || !string.IsNullOrEmpty(quest.turnInNpcId) || quest.repeatable ||
            quest.requiredLevel != 1 || !string.IsNullOrEmpty(quest.rewardKitId) || quest.prerequisiteQuestIds == null ||
            quest.prerequisiteQuestIds.Count != 0 || quest.objectives == null || quest.objectives.Count != objectives.Length)
            throw new InvalidOperationException("Serachs Queststruktur muss an den Core gebunden bleiben.");
        var objectiveTexts = new string[objectives.Length];
        for (int i = 0; i < objectives.Length; i++)
        {
            var objective = quest.objectives[i];
            if (objective == null || objective.type != "custom" || objective.count != 1 ||
                objective.targetId != AuthoredSerachBinding.QuestId + "." + objectives[i])
                throw new InvalidOperationException("Ungültiges Serach-Ziel: " + objectives[i]);
            objectiveTexts[i] = Text(objective.text, "Serach-Ziel");
        }
        var keys = AuthoredSerachBinding.Keys;
        if (dialogue.startNodeId != keys[0] || dialogue.nodes == null || dialogue.nodes.Count != keys.Length)
            throw new InvalidOperationException("Serachs Textknoten sind unvollständig.");
        var texts = new string[keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            var matches = dialogue.nodes.Where(n => n != null && n.id == keys[i]).ToArray();
            if (matches.Length != 1) throw new InvalidOperationException("Serach-Text fehlt oder ist doppelt: " + keys[i]);
            var node = matches[0]; var choice = node.choices != null && node.choices.Count == 1 ? node.choices[0] : null;
            if (choice == null || choice.action != "end" || !string.IsNullOrEmpty(choice.actionParam) ||
                !string.IsNullOrEmpty(choice.nextNodeId) || !string.IsNullOrEmpty(choice.requiresFlag) ||
                !string.IsNullOrEmpty(choice.conditionQuestId) || !string.IsNullOrEmpty(choice.conditionState))
                throw new InvalidOperationException("Serach-Textknoten dürfen keine eigene Spielwirkung haben.");
            texts[i] = Text(node.text, "Serach-Text");
        }
        result.serachKeys = (string[])keys.Clone(); result.serachTexts = texts; result.serachObjectives = objectiveTexts;
        result.serachSourceHash = result.SerachContentHash();
    }
    public static AshenFadenwerkText Compile(FadenwerkDatabase db)
    {
        if(db==null)throw new InvalidOperationException("Ashen-Datenbank zuerst anbinden.");
        var qs=db.quests.Where(q=>q!=null&&q.id==AuthoredHungerBinding.QuestId).ToArray();
        var ds=db.dialogues.Where(d=>d!=null&&d.id==AuthoredHungerBinding.DialogueId).ToArray();
        if(qs.Length!=1||ds.Length!=1)throw new InvalidOperationException("Genau eine gebundene Quest und ein Handlungsdialog sind erforderlich.");
        var q=qs[0];var d=ds[0];
        if(q.giverNpcId!="ilyan"||!string.IsNullOrEmpty(q.turnInNpcId)||q.repeatable||q.requiredLevel!=1||!string.IsNullOrEmpty(q.rewardKitId)||q.prerequisiteQuestIds==null||q.prerequisiteQuestIds.Count!=0||q.objectives==null||q.objectives.Count!=5)
            throw new InvalidOperationException("Belohnungen, Wiederholung, Voraussetzungen und Queststruktur bleiben im Core; diese Änderung braucht eine eigene Anbindung.");
        if(d.nodes==null||d.nodes.Count!=7||d.startNodeId!="hear_ilyan")throw new InvalidOperationException("Die sieben gebundenen Handlungen müssen erhalten bleiben.");
        var objectives=new string[5];var labels=new string[7];var responses=new string[7];
        for(int i=0;i<5;i++)
        {
            var o=q.objectives[i];if(o==null||o.type!="custom"||o.targetId!="ashen.hunger.stage."+i||o.count!=1)throw new InvalidOperationException("Ziel-ID, Reihenfolge, Typ und Anzahl sind an den Core gebunden.");
            objectives[i]=Text(o.text,"Questziel");
        }
        for(int i=0;i<7;i++)
        {
            var matches=d.nodes.Where(n=>n!=null&&n.id==AuthoredHungerBinding.ActionId((HungerAction)i)).ToArray();
            if(matches.Length!=1)throw new InvalidOperationException("Fehlende oder doppelte Handlungs-ID.");
            var n=matches[0];var c=n.choices!=null&&n.choices.Count==1?n.choices[0]:null;
            if(c==null||c.action!="end"||!string.IsNullOrEmpty(c.actionParam)||!string.IsNullOrEmpty(c.nextNodeId)||!string.IsNullOrEmpty(c.requiresFlag)||!string.IsNullOrEmpty(c.conditionQuestId)||!string.IsNullOrEmpty(c.conditionState))
                throw new InvalidOperationException("Keine freien Kit-, Flag- oder Questaktionen: Bedingungen und Folgen prüft der Core.");
            labels[i]=Text(c.text,"Handlung",180);responses[i]=Text(n.text,"Rückmeldung");
        }
        var riftTexts = ReadNordwechselObjectives(db);
        string title=Text(q.title,"Titel",100);
        var result=ScriptableObject.CreateInstance<AshenFadenwerkText>();
        result.name=AshenFadenwerkText.ResourceName;result.title=title;result.objectives=objectives;result.labels=labels;result.responses=responses;
        // The Living Chronicle is text-only. Each Fadenwerk dialogue is a single
        // terminal node with no reward, quest, flag or client-side action authority.
        var keys = ChronicleFadenwerkBinding.Keys;
        var chronicleTexts = new string[keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            string authoredId = ChronicleFadenwerkBinding.DialogueId(keys[i]);
            var authored = db.dialogues.Where(x => x != null && x.id == authoredId).ToArray();
            if (authored.Length != 1 || authored[0].startNodeId != "line" ||
                authored[0].nodes == null || authored[0].nodes.Count != 1)
                throw new InvalidOperationException("Chronikdialog fehlt oder hat eine unzulaessige Struktur: " + authoredId);
            var line = authored[0].nodes[0];
            var choice = line?.choices != null && line.choices.Count == 1 ? line.choices[0] : null;
            if (line == null || line.id != "line" || choice == null ||
                choice.action != "end" || !string.IsNullOrEmpty(choice.actionParam) ||
                !string.IsNullOrEmpty(choice.nextNodeId) ||
                !string.IsNullOrEmpty(choice.requiresFlag) ||
                !string.IsNullOrEmpty(choice.conditionQuestId) ||
                !string.IsNullOrEmpty(choice.conditionState))
                throw new InvalidOperationException("Chronikdialog darf keine frei erfundene Spielwirkung besitzen: " + authoredId);
            chronicleTexts[i] = Text(line.text, "Chroniktext");
        }
        result.chronicleKeys = (string[])keys.Clone();
        result.chronicleTexts = chronicleTexts;
        result.chronicleSourceHash = result.ChronicleContentHash();
        result.nordwechselObjectives = riftTexts;
        result.nordwechselSourceHash = result.NordwechselContentHash();
        ReadSerachLore(db, result);
        ReadSerach(db, result);
        result.sourceHash=result.ContentHash();
        if (!result.Valid || !result.ChronicleValid)
            throw new InvalidOperationException("Publizierte Chronik-Texte sind nicht pruefsummengebunden");
        return result;
    }
    public static void Publish()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Play-Modus zuerst beenden.");
        var compiled=Compile(FadenwerkAuthoringBridge.Database);
        try
        {
            if(!AssetDatabase.IsValidFolder("Assets/Resources"))AssetDatabase.CreateFolder("Assets","Resources");
            var existing=AssetDatabase.LoadAssetAtPath<AshenFadenwerkText>(PublishedPath);
            if(existing==null)
            {
                if(System.IO.File.Exists(PublishedPath))throw new InvalidOperationException("Publikationspfad bereits belegt.");
                AssetDatabase.CreateAsset(compiled,PublishedPath);compiled=null;
            }
            else {Undo.RecordObject(existing,"Fadenwerk-Texte übernehmen");EditorUtility.CopySerialized(compiled,existing);EditorUtility.SetDirty(existing);AssetDatabase.SaveAssetIfDirty(existing);}
        }
        finally {if(compiled!=null)UnityEngine.Object.DestroyImmediate(compiled);}
    }
}
