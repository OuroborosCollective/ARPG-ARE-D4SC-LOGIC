using System;
using System.IO;
using System.Linq;
using AreArpg.Core;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class OssuaryAuthoring
{
    const string Wings="Assets/PrivateArt/RegionaleBaukunst/";
    static Texture2D Surface(string name) {
        string path=AssetDatabase.FindAssets(name+" t:Texture2D").Select(AssetDatabase.GUIDToAssetPath)
            .Where(s=>s.StartsWith("Assets/PrivateArt/") && string.Equals(Path.GetFileNameWithoutExtension(s),name,StringComparison.OrdinalIgnoreCase))
            .OrderBy(s=>s,StringComparer.Ordinal).FirstOrDefault();
        if(path==null)throw new Exception("Missing private texture "+name);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
    static void FloorMesh(RegionalCourt c,string tile,float repeat) {
        string key=Wings+"Wing"+c.Act;
        var source=AssetDatabase.LoadAssetAtPath<Material>(StoneDir+"/Moosschiefer.mat");
        var m=AssetDatabase.LoadAssetAtPath<Material>(key+".mat");
        if(!m){ m=new Material(source);AssetDatabase.CreateAsset(m,key+".mat"); }
        var tex=Surface(tile);
        m.mainTexture=tex;m.color=Color.white;
        if(m.HasProperty("_BaseMap"))m.SetTexture("_BaseMap",tex);
        m.SetTexture("_BumpMap",null);m.DisableKeyword("_NORMALMAP");
        if(tile.EndsWith("_Albedo")){
            var stem=tile.Substring(0,tile.Length-7);
            var normal=Surface(stem+"_Normal");
            if(((TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(normal))).textureType==TextureImporterType.NormalMap) {
                m.SetTexture("_BumpMap",normal);m.EnableKeyword("_NORMALMAP");
            }
            if(m.HasProperty("_OcclusionMap"))m.SetTexture("_OcclusionMap",Surface(stem+"_AO"));
        }
        EditorUtility.SetDirty(m);
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(key+".asset");
        if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,key+".asset");}else mesh.Clear();
        var vertices=new Vector3[8];var uv=new Vector2[8];
        void Rect(int i,int start,int end,float half) {
            vertices[i]=V(start,.018f,c.Centre-half);vertices[i+1]=V(start,.018f,c.Centre+half);
            vertices[i+2]=V(end,.018f,c.Centre+half);vertices[i+3]=V(end,.018f,c.Centre-half);
        }
        Rect(0,c.Threshold,c.Hall,2.5f);Rect(4,c.Hall,c.End,c.HalfDepth);
        for(int i=0;i<8;i++)uv[i]=new Vector2(vertices[i].x/repeat,vertices[i].z/repeat);
        mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=new[]{0,1,2,0,2,3,4,5,6,4,6,7};mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
        var g=new GameObject("Boden - "+tile);g.transform.SetParent(active,false);
        g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=m;
    }
    static void Design(int act,string tile,float repeat,string near,string far,string wall,string crown,string detail,float nearHeight,float farHeight,float silhouette) {
        var c=RegionalCourt.For(act);
        var root=new GameObject("RegionWing"+act);
        try {
            Group(root.transform,c.Name);FloorMesh(c,tile,repeat);
            for(int i=0;i<2;i++) {
                Put(i==0?near:far,c.PropX(i),0,c.PropZ(i),c.PropWidth,i==0?nearHeight:farHeight,c.PropDepth);
            }
            float mid=(c.Hall+c.End)*.5f;
            // Deliberately keep tall silhouettes away from the southern camera approach.
            for(int i=0;i<4;i++){
                float x=c.Hall+(c.End-c.Hall)*(i+.5f)/4;
                Put(wall,x,0,c.Centre+c.HalfDepth+1,(c.End-c.Hall)/4f+.15f,silhouette*(i==2?.73f:1),1.7f,(i%2)*180);
                if(i==1||i==3) Put(detail,x,0,c.Centre-c.HalfDepth-1.6f,2.2f,1.3f,1.9f,i*13);
            }
            Put(crown,c.End+2.7f,0,c.Centre+1,Mathf.Min(12,c.HalfDepth*1.35f),silhouette*1.65f,4.2f,90);
            foreach(int sign in new[]{-1,1}) {
                Put(detail,mid,0,c.Centre+sign*(c.HalfDepth+2.7f),2.6f,1.75f,2.2f,sign*23);
                Put(wall,c.End+1f,0,c.Centre+sign*(.64f*c.HalfDepth),c.HalfDepth*.68f,silhouette*.6f,1.5f,90);
            }
            if(!PrefabUtility.SaveAsPrefabAsset(root,Visuals+root.name+".prefab"))throw new Exception(root.name);
            Debug.Log("REGIONAL_DESIGN "+act+" "+c.Name+" "+AssetDatabase.GetAssetPath(Surface(tile)));
        }finally{Object.DestroyImmediate(root);}
    }
    public static void BuildRegionalArt() {
        Directory.CreateDirectory(Wings);AssetDatabase.Refresh();
        Design(2,"T_Floor_Tiles_Dirty_basecolor",4,"Markt_Seilerstand","WorkWoodyard","VillageSupplyHall","Wachturm_West","AshCrate",3.7f,3.2f,4.4f);
        Design(3,"Pavement_7_Albedo",4.8f,"AshRuin","Mauerrest_A","Mauerrest_A","Kreuzgangruine","AshRocks",4.6f,2.9f,3.4f);
        Design(4,"Planks_Wood_16_Albedo",4,"OldMillWaterwheel","WorkBench","WorkWoodyard","VillageSupplyHall","AshCrate",5.5f,1.7f,3.8f);
        Design(5,"T_WoodPlank_01a_A",3.5f,"AshCrate","WorkBench","OldStoreRavenholdSide","OldStoreCastleArch","AshCrate",2.4f,1.5f,3.7f);
        Design(6,"Pavement_7_Albedo",2.8f,"Grabmal_Wimperg","Gebetsaltar","DungeonWallB","Kryptenwestwerk","Votivkerzen",3.5f,1.5f,4.3f);
        Design(7,"Coal_Surface_2_Albedo",3.7f,"WoodlandRock","AshRocks","WoodlandRock","AshRocks","Kryptenfarn_01",2.9f,1.8f,3);
        BuildTideChapel();
        Design(9,"Cliff_Rock_Surface_21_Albedo",5,"AshRocks","WoodlandRock","WoodlandRock","WoodlandRock","Totenesche_01",2.4f,4.2f,5.4f);
        Design(10,"T_WoodPlank_01a_A",4,"AshCrate","Markt_Seilerstand","WorkWoodyard","Wachturm_West","AshCrate",2.8f,3.5f,4);
        Design(11,"Lava_And_Pavement_2_Albedo",4.8f,"Glutkorb","Gebetsaltar","Mauerrest_A","OldStoreCastleArch","AshRocks",3.7f,2.1f,5);
        AssetDatabase.SaveAssets();
    }
}
