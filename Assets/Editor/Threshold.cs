using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static partial class OssuaryAuthoring
{
    const string StoneDir="Assets/PrivateArt/Aschenwacht_II_Game/OssuaryStone";
    static float StoneHeight(int x,int y,bool green) {
        x=(x+512)%512; y=(y+512)%512;
        int course=y/64, seam=(x+(course%2)*64)%128, row=y%64;
        int edge=Mathf.Min(Mathf.Min(seam,127-seam),Mathf.Min(row,63-row));
        float grit=Mathf.PerlinNoise(x*.047f+11,y*.047f+17);
        float face=Mathf.Clamp01((edge-1+grit*2)*.24f);
        float band=green?0:(Mathf.Abs(Mathf.Abs((x%64)-32)-(y%64))<1.6f?.12f:0);
        return .25f+face*.48f+grit*.15f+band;
    }
    static Material Slate(bool green) {
        const int size=512;
        var rgb=new Texture2D(size,size,TextureFormat.RGB24,false);
        var normal=new Texture2D(size,size,TextureFormat.RGB24,false);
        var colorPixels=new Color32[size*size];
        var normals=new Color32[size*size];
        for(int y=0;y<size;y++) for(int x=0;x<size;x++) {
            float h=StoneHeight(x,y,green);
            float l=Mathf.PerlinNoise(x*.017f+42,y*.017f+7);
            float brightness=.24f+.67f*h+.21f*l;
            float patina=green?Mathf.Clamp01((l-.44f)*3)*(1-h*.65f):0;
            var tone=Color.Lerp(green?new Color(.44f,.45f,.42f):new Color(.38f,.43f,.50f),new Color(.32f,.43f,.23f),patina);
            colorPixels[y*size+x]=new Color(tone.r*brightness,tone.g*brightness,tone.b*brightness);
            var n=new Vector3(3*(StoneHeight(x-1,y,green)-StoneHeight(x+1,y,green)),3*(StoneHeight(x,y-1,green)-StoneHeight(x,y+1,green)),1).normalized;
            normals[y*size+x]=new Color(.5f+n.x*.5f,.5f+n.y*.5f,.5f+n.z*.5f);
        }
        rgb.SetPixels32(colorPixels);rgb.Apply();normal.SetPixels32(normals);normal.Apply();
        string prefix=StoneDir+(green?"/Moosschiefer":"/Rautenschiefer");
        File.WriteAllBytes(prefix+".png",rgb.EncodeToPNG()); File.WriteAllBytes(prefix+"-Normal.png",normal.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(rgb);UnityEngine.Object.DestroyImmediate(normal);
        AssetDatabase.ImportAsset(prefix+".png"); AssetDatabase.ImportAsset(prefix+"-Normal.png");
        var importer=(TextureImporter)AssetImporter.GetAtPath(prefix+"-Normal.png");importer.textureType=TextureImporterType.NormalMap;importer.SaveAndReimport();
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline==null || !shader) shader=Shader.Find("Standard");
        var mat=AssetDatabase.LoadAssetAtPath<Material>(prefix+".mat");
        if(!mat) {mat=new Material(shader);AssetDatabase.CreateAsset(mat,prefix+".mat");}
        var albedo=AssetDatabase.LoadAssetAtPath<Texture2D>(prefix+".png");
        mat.mainTexture=albedo;
        if(mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap",albedo);
        mat.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(prefix+"-Normal.png"));
        mat.EnableKeyword("_NORMALMAP");
        if(mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness",.27f);
        EditorUtility.SetDirty(mat);
        return mat;
    }
    static void Flagstone(Material mat,string name,float x,float y,float z,float w,float d) {
        var slab=GameObject.CreatePrimitive(PrimitiveType.Cube);
        UnityEngine.Object.DestroyImmediate(slab.GetComponent<Collider>());
        slab.name=name; slab.transform.SetParent(active,false);
        slab.transform.position=V(x,y-.07f,z);slab.transform.localScale=V(w,.14f,d);
        slab.GetComponent<MeshRenderer>().sharedMaterial=mat;
    }
    [MenuItem("ARE ARPG/Art/Aschenwacht Ossuary/2. Rebuild Threshold and Processional Way")]
    public static void BuildThreshold() {
        instances=0; sources.Clear();
        Directory.CreateDirectory(StoneDir);
        AssetDatabase.Refresh();
        var blue=Slate(false);var moss=Slate(true);
        foreach(string key in new[]{"EntryCryptWorld","EntryCourtWorld"}) {
            string path=Visuals+key+".prefab"; var root=PrefabUtility.LoadPrefabContents(path);
            try {
                // Replaces this pass's own group; the court's station set has a group called Prozessionsweg too, which stays.
                Clear(root.transform,"Prozessionsweg");
                Group(root.transform,"Prozessionsweg");
                if(key=="EntryCourtWorld") {
                    // Two watch towers of the set carry the gate (the squeezed crypt west fronts carried 36,000 triangles); the
                    // set's cloister arch spans them, high above the chase camera, where the castle arch needed 40,986.
                    foreach(int s in new[]{-1,1}) {
                        float x=s<0?-12.37f:11.83f;
                        Put(s<0?"Wachturm_West":"Wachturm_Ost",x,.68f,-32,4,12.6f,3.8f);
                        Put("Ordensbanner",x,5,-30,2.2f,5.6f,.2f);
                        Put("Glutkorb",x,1,-30.4f,1.3f,1.6f,1.3f);
                    }
                    Put("Kreuzgangbogen",-.27f,8.6f,-32,27,9,2.7f);
                    foreach(float x in new[]{-5.8f,5.8f}) for(int i=0;i<5;i++)
                        Flagstone(moss,"Bemooste Randplatte",x,.13f,-26+i*4,2.3f,3.95f);
                    // The cross of paths in the Totenhain; the north-south band lies 10 mm lower where the two cross.
                    for(int i=0;i<14;i++) {
                        Flagstone(moss,"Totenhain - Prozessionsstein",-123+i*6,.13f,3,5.98f,3.8f);
                        Flagstone(moss,"Totenhain - Mittelweg",-84,.12f,-39+i*6,4.98f,5.98f);
                    }
                } else {
                    for(int i=0;i<9;i++) Flagstone(blue,"Rautenband im Hauptschiff",0,.055f,-22+5*i,4,4.96f);
                    foreach(int start in new[]{-45,-99}) for(int i=0;i<7;i++)
                        Flagstone(blue,"Eingelegter Schiefer",0,(start==-45?-6:-12)+.045f,start-2.5f-i*5,4,4.97f);
                }
                if(!PrefabUtility.SaveAsPrefabAsset(root,path)) throw new Exception("Save failed "+path);
            } finally {PrefabUtility.UnloadPrefabContents(root);}
        }
        AssetDatabase.SaveAssets();
        Debug.Log("OSSUARY THRESHOLD "+instances+" new model placements; two albedo and two normal maps");
    }
}
