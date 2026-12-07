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
    // A model copy with its holder's transform as measured in the owner's prefab on 2026-12-05: the pass that first laid the
    // burial beds' plinths and plants was not archived, so this one keeps its pieces at the same spots.
    static void Place(string name,float x,float y,float z,float sx,float sy,float sz) {
        Copy(name,out var holder);
        holder.transform.localScale=V(sx,sy,sz);
        holder.transform.position=V(x,y,z);
        holder.transform.SetParent(active,true);
    }
    [MenuItem("ARE ARPG/Art/Aschenwacht Ossuary/3. Rebuild Grabhain")]
    public static void BuildGrabhain() {
        instances=0; sources.Clear();
        var path=Visuals+"EntryCourtWorld.prefab";
        var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(BurialArt+"Sherwood-Ascheboden.jpg");
        if(!tex)throw new Exception("Ash texture missing");
        var moss=AssetDatabase.LoadAssetAtPath<Material>(StoneDir+"/Moosschiefer.mat");
        if(!moss)throw new Exception("Moss slate missing: run BuildThreshold first");
        // The ash material and field are updated in place, so their GUIDs and the prefab's references to them stay.
        var m=AssetDatabase.LoadAssetAtPath<Material>(BurialArt+"Ascheverwehung.mat");
        if(!m){m=new Material(moss);AssetDatabase.CreateAsset(m,BurialArt+"Ascheverwehung.mat");}
        else{m.shader=moss.shader;m.CopyPropertiesFromMaterial(moss);}
        m.color=Color.white;m.mainTexture=tex;
        if(m.HasProperty("_BaseMap"))m.SetTexture("_BaseMap",tex);
        m.DisableKeyword("_NORMALMAP");m.DisableKeyword("_EMISSION");m.SetTexture("_BumpMap",null);
        EditorUtility.SetDirty(m);
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(BurialArt+"Aschefeld.asset");
        bool fresh=!mesh;
        if(fresh)mesh=new Mesh{name="Aschefeld"};else mesh.Clear();
        mesh.vertices=new[]{V(-126,.026f,-46),V(-126,.026f,46),V(-42,.026f,46),V(-42,.026f,-46)};
        mesh.uv=new[]{new Vector2(0,1),new Vector2(0,0),new Vector2(1,0),new Vector2(1,1)};
        mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateNormals();mesh.RecalculateBounds();
        if(fresh)AssetDatabase.CreateAsset(mesh,BurialArt+"Aschefeld.asset");else EditorUtility.SetDirty(mesh);
        var root=PrefabUtility.LoadPrefabContents(path);
        try {
            // Replaces this pass's own groups (the beds' dressing and the family graves); the rest of the court stays.
            Clear(root.transform,"Grabhain - Sockel und Bewuchs","Familiengraeber");
            // Each of the 24 burial beds stands on a moss slate plinth; hellebore grows at the chest tombs and ivy climbs every
            // other standing stone (fern and candles are Build's). Most of these plants sat inside the stones before.
            Group(root.transform,"Grabhain - Sockel und Bewuchs");
            for(int i=0;i<4;i++) for(int j=0;j<6;j++) {
                float x=BedX[i], z=BedZ[j];
                Flagstone(moss,"Grabsockel",x,.15f,z,3.1f,3.8f);
                if(!Standing(i,j)) Place("Nieswurz_01",x-1.05032f,.10865747f,z+.878292f,3.6326418f,1.9096345f,2.8158646f);
                if((i+j)%4==0) Place("Efeufahne_01",x+.93015f,1.0749334f,z+1.028475f,.8773795f,.54352f,4.0745697f);
            }
            Group(root.transform,"Familiengraeber");
            foreach(string row in File.ReadAllLines(Path.Combine(Directory.GetParent(Application.dataPath).FullName,Footprints))) {
                if(row.Length==0) continue;
                var a=row.Split(',');
                // A row names one of the set's grave markers; anything else stops the pass before the prefab is saved.
                if(a.Length!=7 || !System.Text.RegularExpressions.Regex.IsMatch(a[0],"^Grabmal_[A-Za-z]+$")) throw new Exception("Bad grave row: "+row);
                float Num(int i)=>float.Parse(a[i],CultureInfo.InvariantCulture);
                Put(a[0],Num(1),0,Num(2),Num(3),Num(4),Num(5),Num(6));
            }
            var ground=new GameObject("Verwehte Asche");ground.transform.SetParent(active,false);
            ground.AddComponent<MeshFilter>().sharedMesh=mesh;
            ground.AddComponent<MeshRenderer>().sharedMaterial=m;
            if(!PrefabUtility.SaveAsPrefabAsset(root,path))throw new Exception("Save failed");
        }finally{PrefabUtility.UnloadPrefabContents(root);}
        AssetDatabase.SaveAssets();Debug.Log("WORLD_GRABHAIN_SAVED 48 grave markers, 24 bed plinths, "+instances+" model copies");
    }
}
