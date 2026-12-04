using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class OssuaryAuthoring
{
    public static void SetMarketHorizon(){
        string path=Visuals+"EntryVillageWorld.prefab";
        var root=PrefabUtility.LoadPrefabContents(path);
        try{
            var horizon=root.GetComponentsInChildren<Transform>().Single(t=>t.name=="OneBatchedEarthRidge" && t.parent.name=="VillageRollingHorizonPass1");
            var filter=horizon.GetComponent<MeshFilter>();
            string output=Wings+"Osthang-Aschengrenze.asset";
            if(AssetDatabase.GetAssetPath(filter.sharedMesh)!=output){
                var mesh=Object.Instantiate(filter.sharedMesh);
                mesh.name="Durchgehender Osthang hinter dem Zimmermannsmarkt";
                var vertices=mesh.vertices;
                for(int i=0;i<vertices.Length;i++){
                    var v=horizon.TransformPoint(vertices[i]);
                    if(v.x<=0)continue;
                    v.x*=2.38f;vertices[i]=horizon.InverseTransformPoint(v);
                }
                mesh.vertices=vertices;mesh.RecalculateBounds();mesh.RecalculateNormals();
                AssetDatabase.CreateAsset(mesh,output);filter.sharedMesh=mesh;
                if(!PrefabUtility.SaveAsPrefabAsset(root,path))throw new Exception(path);
            }
        }finally{PrefabUtility.UnloadPrefabContents(root);}
        AssetDatabase.SaveAssets();FurnishRegionalArt();
    }
}
