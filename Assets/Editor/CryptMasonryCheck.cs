using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
internal static class CryptMasonryCheck
{
    [InitializeOnLoadMethod] static void Schedule() { EditorApplication.delayCall += Inspect; }
    static void Inspect()
    {
        const string output = "Temp/crypt-masonry-prefab-readback.txt";
        if (File.Exists("Temp/masonry-verified-Marble.jpg")) return;
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var result = new System.Text.StringBuilder(Application.unityVersion + "\n");
            var bind = typeof(AreArpg.UnityClient.ArenaRuntime).GetMethod("ApplyCryptMasonry", BindingFlags.Static | BindingFlags.NonPublic);
            foreach (string name in new[] {"Moss","Limestone","Slate","Marble"})
            {
                bool floor = name == "Marble";
                var prefab = Resources.Load<GameObject>("ARE/Visuals/" + (floor ? "DungeonFloor" : "DungeonWallB"));
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var texture = Resources.Load<Texture2D>("ARE/Visuals/CryptMasonry/" + name);
                if (!texture) throw new Exception("Missing " + name);
                bind.Invoke(null,new object[]{instance.transform,texture,floor});
                int hits = 0;
                foreach(var renderer in instance.GetComponentsInChildren<MeshRenderer>())
                    for(int i=0;i<renderer.sharedMaterials.Length;i++)
                    {
                        var block = new MaterialPropertyBlock();
                        renderer.GetPropertyBlock(block,i);
                        if(block.GetTexture("_BaseMap")==texture) hits++;
                    }
                if(hits==0) throw new Exception("No bound surface for " + name);
                var view = new PreviewRenderUtility();
                try
                {
                    var preview = UnityEngine.Object.Instantiate(instance);
                    view.AddSingleGO(preview);
                    bind.Invoke(null,new object[]{preview.transform,texture,floor});
                    var meshes = preview.GetComponentsInChildren<MeshRenderer>();
                    var bounds = meshes[0].bounds;
                    foreach (var mesh in meshes) bounds.Encapsulate(mesh.bounds);
                    var target = bounds.center;
                    var direction = floor ? new Vector3(.1f,1f,.2f) : new Vector3(.18f,.1f,1f);
                    view.camera.transform.position = target + direction.normalized * bounds.size.magnitude * 1.25f;
                    view.camera.transform.LookAt(target);
                    view.camera.fieldOfView = 45;
                    view.camera.farClipPlane = 100;
                    view.lights[0].transform.rotation = Quaternion.Euler(30,165,0);
                    view.lights[0].intensity=1.4f;
                    view.ambientColor = new Color(.45f,.45f,.45f);
                    view.BeginStaticPreview(new Rect(0,0,640,480));
                    view.Render(true);
                    var rendered = view.EndStaticPreview();
                    File.WriteAllBytes("Temp/masonry-verified-"+name+".jpg",rendered.EncodeToJPG(82));
                    UnityEngine.Object.DestroyImmediate(rendered);
                }
                finally { view.Cleanup(); }
                result.AppendLine(name + " " + texture.width + "x" + texture.height + " slots=" + hits);
            }
            File.WriteAllText(output,result.ToString());
        }
        catch(Exception e) { File.WriteAllText(output,e.ToString()); }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }
}
