using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using AreArpg.Core;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class OssuaryAuthoring
{
    static Material WingMat(int id)=>AssetDatabase.LoadAssetAtPath<Material>(Wings+"Wing"+id+".mat");
    static void DressCave(RegionalCourt c) {
        string path=Visuals+"RegionWing"+c.Act+".prefab";var root=PrefabUtility.LoadPrefabContents(path);
        try {
            active=root.transform.GetChild(0);
            var dressed=AssetDatabase.LoadAssetAtPath<GameObject>(Visuals+"BearDenRockMobile.fbx");
            var cliff=WingMat(9);
            var source=AssetDatabase.LoadAssetAtPath<Material>(Wings+"Felsadern.mat");
            if(!source){
                source=new Material(cliff);var stone=AssetDatabase.LoadAssetAtPath<Texture2D>(Visuals+"BearDenStone.jpg");
                source.mainTexture=stone;if(source.HasProperty("_BaseMap"))source.SetTexture("_BaseMap",stone);
                AssetDatabase.CreateAsset(source,Wings+"Felsadern.mat");
            }
            for(int j=0;j<4;j++) {
                var shell=Object.Instantiate(dressed);
                foreach(var other in shell.GetComponentsInChildren<Component>(true))
                    if(other && !(other is Transform || other is MeshFilter || other is MeshRenderer))Object.DestroyImmediate(other);
                var b=BoundsOf(shell);var pivot=new GameObject("Schieferbruch "+j).transform;
                shell.transform.SetParent(pivot,true);shell.transform.position-=V(b.center.x,b.min.y,b.center.z);
                pivot.localScale=V((c.HalfDepth*.75f)/b.size.x,(4.5f+j*.52f)/b.size.y,3.8f/b.size.z);
                pivot.rotation=Quaternion.Euler(0,83+(j%2)*14,0);
                pivot.position=V(c.End+2.6f,0,c.Centre+(j-1.5f)*c.HalfDepth*.55f);
                pivot.SetParent(active,true);
                foreach(var r in shell.GetComponentsInChildren<MeshRenderer>())r.sharedMaterials=r.sharedMaterials.Select(m=>source).ToArray();
            }
            foreach(var r in active.GetComponentsInChildren<MeshRenderer>()) {
                if(r.transform.parent==null || r.gameObject.name.StartsWith("Boden"))continue;
                if(r.GetComponentInParent<MeshFilter>()!=null && r.sharedMaterials.All(m=>m && m.mainTexture==null))
                    r.sharedMaterials=r.sharedMaterials.Select(m=>source).ToArray();
            }
            Put("Votivkerzen",c.PropX(1),c.Act==7?1.8f:4.2f,c.PropZ(1),1.25f,1.05f,1.0f);
            Put("Kryptenfarn_01",c.PropX(0),.06f,c.PropZ(0)+.5f,1.9f,1.5f,1.7f);
            if(!PrefabUtility.SaveAsPrefabAsset(root,path))throw new Exception(path);
        }finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    static void KilnSurfaces() {
        string path=Visuals+"EntryKilnWorld.prefab";var root=PrefabUtility.LoadPrefabContents(path);
        try{
            int count=0;
            foreach(var t in root.GetComponentsInChildren<Transform>()){
                var mat=t.name=="Ofenschutt"?WingMat(7):t.name=="Pflaster"?WingMat(3):null;
                if(!mat)continue;
                foreach(var r in t.GetComponents<MeshRenderer>()){r.sharedMaterials=r.sharedMaterials.Select(old=>mat).ToArray();count++;}
            }
            if(count==0)throw new Exception("Kiln surfaces missing");
            if(!PrefabUtility.SaveAsPrefabAsset(root,path))throw new Exception(path);
            Debug.Log("KILN_DRESSED "+count);
        }finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    static void WildwoodPath() {
        var bytes=Resources.Load<TextAsset>("ARE/ResourceLand/Wildwood");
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
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Wings+"Wildwood-Pilgerpfad.asset");
        if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,Wings+"Wildwood-Pilgerpfad.asset");}else mesh.Clear();
        mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
        var root=new GameObject("WildwoodPilgerpfad");
        try{root.AddComponent<MeshFilter>().sharedMesh=mesh;root.AddComponent<MeshRenderer>().sharedMaterial=WingMat(3);
            if(!PrefabUtility.SaveAsPrefabAsset(root,Visuals+root.name+".prefab"))throw new Exception(root.name);
        }finally{Object.DestroyImmediate(root);}
        Debug.Log("WILDWOOD_PATH "+vertices.Count+" terrain sampled vertices");
    }
    public static void PolishRegionalArt() {
        BuildRegionalArt();DressCave(RegionalCourt.For(7));DressCave(RegionalCourt.For(9));KilnSurfaces();WildwoodPath();
        AssetDatabase.SaveAssets();
    }
}
