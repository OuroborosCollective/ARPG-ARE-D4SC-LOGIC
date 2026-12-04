using System;
using System.IO;
using System.Linq;
using AreArpg.Core;
using UnityEditor;
using UnityEngine;

static class SchwarzOwnerReceipt
{
    [Serializable] class Receipt { public string editor, project, error; public int models, icons, triangles, materials, catalog; public bool ok; }
    [InitializeOnLoadMethod] static void Register()
    {
        if (!Application.isBatchMode && File.Exists("UserSettings/schwarz-armory-review.once"))
            EditorApplication.update += Review;
    }
    static void Review()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        EditorApplication.update -= Review;
        var r = new Receipt {editor=Application.unityVersion, project=Application.dataPath, catalog=((LootCatalog)typeof(AreArpg.UnityClient.ArenaRuntime).GetMethod("InstalledEquipmentCatalog", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null,null)).Revision};
        try
        {
            var models=Resources.LoadAll<GameObject>("ARE/Visuals/Schwarz");
            r.models=models.Length;
            r.icons=models.Count(m=>Resources.Load<Texture2D>("ARE/SchwarzIcons/"+m.name)!=null);
            var meshes=models.SelectMany(m=>m.GetComponentsInChildren<MeshFilter>()).Select(f=>f.sharedMesh);
            foreach(var mesh in meshes) for(int i=0;i<mesh.subMeshCount;i++) r.triangles+=(int)mesh.GetIndexCount(i)/3;
            r.materials=models.SelectMany(m=>m.GetComponentsInChildren<MeshRenderer>()).SelectMany(m=>m.sharedMaterials).Distinct().Count();
            r.ok=r.models==21 && r.icons==21 && r.triangles==287610 && r.materials==9 && r.catalog==4;
        } catch (Exception e) {r.error=e.ToString();}
        File.WriteAllText("UserSettings/schwarz-armory-readback.json",JsonUtility.ToJson(r,true));
        File.Delete("UserSettings/schwarz-armory-review.once");
    }
}
