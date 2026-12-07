using System;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

/// <summary>
/// Private pilgrim paving for the Wildwood (owner decision 2026-12-07: "Wildwood-Pilgerpfad mit Schutz nach main"). Two terrain-
/// following strips, the arrival road from the spawn and the short walk east of the mansion, are sampled from the Core's own
/// Wildwood height field and baked into the gitignored mesh Assets/PrivateArt/RegionaleBaukunst/Wildwood-Pilgerpfad.asset and the
/// prefab Assets/Resources/ARE/Visuals/WildwoodPilgerpfad.prefab. ArenaRuntime.AttachWildwoodPilgerpfad lays it on the loaded
/// Wildwood only when that prefab exists. Needs the private Wildwood layout and the regional paving material Wing3.mat; may run
/// again (the mesh asset is reused). The Core decides where the wanderer walks; the paving has no collider.
/// </summary>
public static partial class OssuaryAuthoring
{
    const string PilgrimWings="Assets/PrivateArt/RegionaleBaukunst/";
    static Material WingMat(int id)=>AssetDatabase.LoadAssetAtPath<Material>(PilgrimWings+"Wing"+id+".mat");

    [MenuItem("ARE ARPG/Art/Wildwood Pilgerpfad")]
    public static void BuildWildwoodPilgerpfad() {
        WildwoodPath();
        AssetDatabase.SaveAssets();
    }

    static void WildwoodPath() {
        var bytes=Resources.Load<TextAsset>("ARE/ResourceLand/Wildwood");
        if(bytes==null)throw new InvalidOperationException("Der private Wildwood-Plan fehlt (Resources/ARE/ResourceLand/Wildwood).");
        var paving=WingMat(3);
        if(paving==null)throw new InvalidOperationException("Das Pflastermaterial "+PilgrimWings+"Wing3.mat fehlt.");
        var expedition=new ResourceLandExpedition(bytes.bytes);
        var height=typeof(ResourceLandExpedition).GetMethod("HeightAt",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        var vertices=new List<Vector3>();var uv=new List<Vector2>();var tris=new List<int>();
        void Strip(Vector2[] centres,float width){
            float along=0;int start=vertices.Count;
            for(int index=0;index<centres.Length;index++) {
                var centre=centres[index];var tangent=(centres[Mathf.Min(index+1,centres.Length-1)]-centres[Mathf.Max(0,index-1)]).normalized;
                var side=new Vector2(-tangent.y,tangent.x);
                if(index>0)along+=Vector2.Distance(centre,centres[index-1]);
                for(int edge=-1;edge<=1;edge++){
                    var v=centre+side*edge*width;
                    float h=(long)height.Invoke(expedition,new object[]{Mathf.RoundToInt(v.x*1000),Mathf.RoundToInt(v.y*1000)})*.001f;
                    vertices.Add(V(v.x,h+.048f,v.y));uv.Add(new Vector2((edge+1)*width*.36f,along*.36f));
                }
                if(index==0)continue;
                for(int col=0;col<2;col++){int n=start+3*(index-1)+col;tris.AddRange(new[]{n,n+1,n+3,n+1,n+4,n+3});}
            }
        }
        var road=Enumerable.Range(0,91).Select(i=>new Vector2(4.723f+i*.78f,299.88f+Mathf.Sin(i*.036f)*5.5f)).ToArray();Strip(road,1.45f);
        var walk=Enumerable.Range(0,31).Select(i=>new Vector2(431.5f+i*.54f,542.8f+i*.236f+Mathf.Sin(i*.1f)*.7f)).ToArray();Strip(walk,1.12f);
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(PilgrimWings+"Wildwood-Pilgerpfad.asset");
        if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,PilgrimWings+"Wildwood-Pilgerpfad.asset");}else mesh.Clear();
        mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
        var root=new GameObject("WildwoodPilgerpfad");
        try{root.AddComponent<MeshFilter>().sharedMesh=mesh;root.AddComponent<MeshRenderer>().sharedMaterial=paving;
            if(!PrefabUtility.SaveAsPrefabAsset(root,Visuals+root.name+".prefab"))throw new Exception(root.name);
        }finally{Object.DestroyImmediate(root);}
        Debug.Log("WILDWOOD_PATH "+vertices.Count+" terrain sampled vertices");
    }
}
