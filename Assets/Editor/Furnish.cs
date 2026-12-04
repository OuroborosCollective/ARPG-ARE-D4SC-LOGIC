using System;
using System.IO;
using System.Linq;
using AreArpg.Core;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class OssuaryAuthoring
{
    static GameObject villageFixture;
    // Transfer the finished private material assignments of a specific authored village piece.
    static void VillagePiece(string name,float x,float y,float z,float width,float height,float depth,float yaw=0){
        var source=villageFixture.GetComponentsInChildren<Transform>(true).First(t=>t.name==name);
        var holder=new GameObject(name).transform;
        var copy=Object.Instantiate(source.gameObject,holder,false);copy.SetActive(true);
        copy.transform.localPosition=Vector3.zero;copy.transform.localRotation=Quaternion.identity;
        foreach(var comp in copy.GetComponentsInChildren<Component>(true))
            if(comp && !(comp is Transform || comp is MeshFilter || comp is MeshRenderer))Object.DestroyImmediate(comp);
        var b=BoundsOf(copy);
        if(Mathf.Min(b.size.x,b.size.y,b.size.z)<.00001f)throw new Exception("Flat village model "+name);
        copy.transform.position-=V(b.center.x,b.min.y,b.center.z);
        holder.localScale=V(width/b.size.x,height/b.size.y,depth/b.size.z);
        holder.rotation=Quaternion.Euler(0,yaw,0);holder.position=V(x,y,z);holder.SetParent(active,true);
    }
    static void FinishWing(RegionalCourt c) {
        string path=Visuals+"RegionWing"+c.Act+".prefab";var root=PrefabUtility.LoadPrefabContents(path);
        try{
            var old=root.transform.Find("Handwerk und Spuren");if(old)Object.DestroyImmediate(old.gameObject);
            Group(root.transform,"Handwerk und Spuren");
            float x=c.End,z=c.Centre;
            switch(c.Act){
                case 2:
                    VillagePiece("Westliches Giebelhaus",x+5,0,z+7,11,8.5f,6,72);
                    VillagePiece("Marktdach tent-a",c.PropX(0),3.7f,c.PropZ(0),6.3f,1.8f,5.1f,12);
                    VillagePiece("Fassregal der Marktversorgung",c.PropX(1),0,c.PropZ(1)-1,3.8f,2.1f,2);
                    VillagePiece("Hearthvale-Marktschild",c.Hall-1,2.6f,z+3.1f,1.6f,1.1f,.4f);
                    Put("Mauerrest_A",c.Hall-1,0,z+3.5f,2,2.7f,1);
                    break;
                case 3:
                    for(int i=0;i<3;i++)Put("Kreuzgangruine",c.Hall+4+i*6,0,z+c.HalfDepth+1,6.1f,5.6f-i*.7f,2,i%2*180);
                    Put("Ordensbanner",c.PropX(0),1.6f,c.PropZ(0)+1.2f,1.1f,2.5f,.2f);
                    Put("Totenesche_02",x+3,0,z-8,8,11,8);
                    break;
                case 4:
                    VillagePiece("Vorratshalle mit Schnitzgiebel",c.PropX(0),0,c.PropZ(0)-7,11.5f,8,6.4f,60);
                    VillagePiece("Fassregal der Marktversorgung",c.PropX(1),1.5f,c.PropZ(1),3.2f,1.8f,1.5f);
                    Put("OldMillLantern",c.PropX(1)-1.4f,1,c.PropZ(1)-.5f,1,1.6f,1);
                    Put("Mauerrest_A",c.Hall+7,0,z-c.HalfDepth-2,14,1.05f,1.5f);
                    break;
                case 5:
                    for(int i=0;i<3;i++)VillagePiece("Fassregal der Marktversorgung",c.Hall+2+i*3,0,z+c.HalfDepth+.8f,2.8f,2.2f,1.8f);
                    VillagePiece("Kleines Fass an der Marktkante",c.PropX(0)+.4f,2.4f,c.PropZ(0),1.1f,1.3f,1.1f);
                    Put("OldMillLantern",c.PropX(1),1.5f,c.PropZ(1),.7f,1.4f,.7f);
                    break;
                case 6:
                    foreach(int s in new[]{-1,1}){
                        Put("Ordensbanner",x+1,2.5f,z+s*3,1.5f,3.9f,.22f,90);
                        Put("Votivnische",x+1,0,z+s*3,2.4f,4.2f,1.65f,90);
                        Put("Votivkerzen",x+.5f,.35f,z+s*3,1.6f,1.5f,1.2f);
                    }
                    Put("Votivkerzen",c.PropX(1),1.5f,c.PropZ(1),1.8f,1.2f,1.1f);
                    break;
                case 10:
                    VillagePiece("Fassregal der Marktversorgung",c.PropX(0),2.8f,c.PropZ(0),3.5f,1.8f,1.9f);
                    VillagePiece("Marktdach tent-b",c.PropX(1),3.35f,c.PropZ(1),5.7f,2.1f,4.9f,-8);
                    VillagePiece("Westliches Giebelhaus",x+4,0,z+6,10,7.2f,5.5f,74);
                    break;
                case 11:
                    for(int i=0;i<3;i++){
                        Put("Glutkorb",c.Hall+3+i*8,0,z+c.HalfDepth+.3f,1.8f,2.9f,1.8f);
                        Put("DungeonPillar",c.Hall+3+i*8,0,z+c.HalfDepth+2.5f,2.8f,6+i,2.8f);
                    }
                    Put("OldMillLantern",c.PropX(1),2.1f,c.PropZ(1),1.2f,1.8f,1.2f);
                    break;
            }
            if(!PrefabUtility.SaveAsPrefabAsset(root,path))throw new Exception(path);
        }finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    public static void FurnishRegionalArt(){
        villageFixture=AssetDatabase.LoadAssetAtPath<GameObject>(Visuals+"EntryVillageWorld.prefab");
        foreach(int id in new[]{2,3,4,5,6,10,11})FinishWing(RegionalCourt.For(id));
        AssetDatabase.SaveAssets();Debug.Log("REGIONAL_FURNISHED 7");
        string dir=Environment.GetEnvironmentVariable("OSSUARY_PROOF");
        string[] sceneRoots= new[]{"EntryCryptWorld","EntryCourtWorld","EntryVillageWorld","EntryKilnWorld","WildwoodPilgerpfad"}
            .Concat(new[]{2,3,4,5,6,7,9,10,11}.Select(i=>"RegionWing"+i)).Select(n=>Visuals+n+".prefab").ToArray();
        File.WriteAllLines(dir+"/art-deps.txt",AssetDatabase.GetDependencies(sceneRoots,true).Where(n=>n.StartsWith("Assets/")).OrderBy(n=>n,StringComparer.Ordinal));
    }
}
