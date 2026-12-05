using System;
using System.IO;
using System.Globalization;
using UnityEditor;
using UnityEngine;
public static partial class OssuaryAuthoring
{
    const string BurialArt="Assets/PrivateArt/Aschenwacht_II_Game/Grabhain/";
    // The footprints are public (CourtLayout.cs is generated from the same rows); only models, texture and material stay private.
    const string Footprints="Tools/Art/aschenwacht/totenhain_grabgruppen.csv";
    public static void BuildGrabhain() {
        var path=Visuals+"EntryCourtWorld.prefab";
        var root=PrefabUtility.LoadPrefabContents(path);
        try {
            if(root.transform.Find("Familiengraeber"))throw new Exception("Already authored");
            Group(root.transform,"Familiengraeber");
            foreach(string row in File.ReadAllLines(Path.Combine(Directory.GetParent(Application.dataPath).FullName,Footprints))) {
                var a=row.Split(',');
                float Num(int i)=>float.Parse(a[i],CultureInfo.InvariantCulture);
                Put(a[0],Num(1),0,Num(2),Num(3),Num(4),Num(5),Num(6));
            }
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(BurialArt+"Sherwood-Ascheboden.jpg");
            if(!tex)throw new Exception("Ash texture missing");
            var source=AssetDatabase.LoadAssetAtPath<Material>(StoneDir+"/Moosschiefer.mat");
            var m=new Material(source);m.color=Color.white;m.mainTexture=tex;
            if(m.HasProperty("_BaseMap"))m.SetTexture("_BaseMap",tex);
            m.DisableKeyword("_NORMALMAP");m.DisableKeyword("_EMISSION");m.SetTexture("_BumpMap",null);
            AssetDatabase.CreateAsset(m,BurialArt+"Ascheverwehung.mat");
            var mesh=new Mesh{name="Aschefeld"};
            mesh.vertices=new[]{V(-126,.026f,-46),V(-126,.026f,46),V(-42,.026f,46),V(-42,.026f,-46)};
            mesh.uv=new[]{new Vector2(0,1),new Vector2(0,0),new Vector2(1,0),new Vector2(1,1)};
            mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateNormals();mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,BurialArt+"Aschefeld.asset");
            var ground=new GameObject("Verwehte Asche");ground.transform.SetParent(active,false);
            ground.AddComponent<MeshFilter>().sharedMesh=mesh;
            ground.AddComponent<MeshRenderer>().sharedMaterial=m;
            if(!PrefabUtility.SaveAsPrefabAsset(root,path))throw new Exception("Save failed");
        }finally{PrefabUtility.UnloadPrefabContents(root);}
        AssetDatabase.SaveAssets();Debug.Log("WORLD_GRABHAIN_SAVED 48 grave markers");
    }
}
