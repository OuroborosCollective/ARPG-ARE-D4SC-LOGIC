using System;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
public static partial class OssuaryAuthoring
{
    // The owner's Meshy pieces in the Totenhain (owner order 2026-12-17, package 1): cemetery gate, mausoleum with two
    // gargoyles, mourning angels beside the shrine, grave group, broken cross, gothic and rune graves, lanterns, and the two
    // cherubs alone as the altar figure of the children's chapel. Reduced on the VPS (Decimate +
    // baked normal map); the models and their private prefabs TotenhainOwner_<model> stay in Resources/ARE/Visuals. The
    // footprints are public: ossuary_grid.py blocks the same rows in CourtLayout.cs.
    public const string OwnerPieces = "Tools/Art/aschenwacht/totenhain_ownerstuecke.csv";
    public const string OwnerGroup = "Totenhain - Owner-Stuecke";

    [MenuItem("ARE ARPG/Art/Aschenwacht Ossuary/4. Rebuild the owner's Totenhain pieces")]
    public static void BuildOwnerPieces() {
        instances=0; sources.Clear();
        var path=Visuals+"EntryCourtWorld.prefab";
        var root=PrefabUtility.LoadPrefabContents(path);
        int placed=0;
        try {
            Clear(root.transform,OwnerGroup);
            Group(root.transform,OwnerGroup);
            foreach(string row in File.ReadAllLines(Path.Combine(Directory.GetParent(Application.dataPath).FullName,OwnerPieces))) {
                if(row.Length==0) continue;
                var a=row.Split(',');
                if(a.Length!=7 || !System.Text.RegularExpressions.Regex.IsMatch(a[0],"^([A-Z][A-Za-z]+|-)$")) throw new Exception("Bad owner piece row: "+row);
                if(a[0]=="-") continue;   // a block of the gate's pillars only, no picture of its own
                float Num(int i)=>float.Parse(a[i],CultureInfo.InvariantCulture);
                Scaled("TotenhainOwner_"+a[0],Num(1),Num(2),Num(3),Num(4));
                placed++;
            }
            if(!PrefabUtility.SaveAsPrefabAsset(root,path))throw new Exception("Save failed");
        }finally{PrefabUtility.UnloadPrefabContents(root);}
        AssetDatabase.SaveAssets();Debug.Log("WORLD_OWNER_PIECES_SAVED "+placed+" pieces, "+instances+" model copies");
    }

    // A copy at a uniform scale, its footprint centred on (x, z) and its foot on the Core's ground there (0 m in the garden;
    // the children's chapel lies higher), turned by yaw degrees.
    static void Scaled(string name,float x,float z,float scale,float yaw) {
        float ground=AreArpg.Core.CourtLayout.HeightMm((long)Mathf.Round(x*1000),(long)Mathf.Round(z*1000))/1000f;
        var mesh=Copy(name,out var holder);
        holder.transform.localScale=Vector3.one*scale;
        var b=BoundsOf(mesh);
        var offset=V(b.center.x,b.min.y,b.center.z);
        var rot=Quaternion.Euler(0,yaw,0);
        holder.transform.rotation=rot;
        holder.transform.position=V(x,ground,z)-rot*offset;
        holder.transform.SetParent(active,true);
    }
}
