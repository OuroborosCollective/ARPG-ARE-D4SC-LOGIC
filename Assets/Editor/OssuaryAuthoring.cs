using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Private art for the ossuary under the start crypt and the western Totenhain (owner approval 2026-12-05). Run in this order,
/// from the menu ARE ARPG/Art/Aschenwacht Ossuary or with -executeMethod: OssuaryAuthoring.Build, OssuaryAuthoring.BuildThreshold,
/// OssuaryAuthoring.BuildGrabhain (or OssuaryAuthoring.BuildAll). Each pass may run again: it first removes only its own groups
/// (never a group of the station sets) and builds them anew. Writes only the gitignored Assets/Resources/ARE/Visuals prefabs and
/// Assets/PrivateArt; the Core decides where the wanderer walks. The Totenhain is slimmed for the tablet's triangle budget
/// (owner decision 2026-12-05): lighter pieces of the same sets where the old ones only added facade or sculpture detail,
/// and fewer small plants where they mostly sat inside the grave stones.
/// </summary>
public static partial class OssuaryAuthoring
{
    const string Visuals="Assets/Resources/ARE/Visuals/";
    const string Models="Assets/PrivateArt/Aschenwacht_II_Game/Models/";
    static readonly HashSet<string> sources=new HashSet<string>();
    static int instances;
    static Transform active;
    static Vector3 V(float x,float y,float z) => new Vector3(x,y,z);
    static Bounds BoundsOf(GameObject go) {
        var renderers=go.GetComponentsInChildren<MeshRenderer>();
        if(renderers.Length==0) throw new Exception("No renderers on "+go.name);
        var bounds=renderers[0].bounds;
        foreach(var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        return bounds;
    }
    static void Group(Transform parent,string name) {
        active=new GameObject(name).transform;
        active.SetParent(parent,false);
    }
    // A group of these builders holds plain copies ("Name(Clone)") and slabs. A station group holds placements: a holder with
    // exactly one child of its own name, a nested prefab instance. The court has a station group "Prozessionsweg" as well.
    static bool IsBuilderGroup(Transform group) {
        foreach(Transform holder in group)
            if(holder.childCount==1 && holder.GetChild(0).name==holder.name) return false;
        return !group.GetComponentsInChildren<Transform>(true).Any(t => PrefabUtility.IsPartOfPrefabInstance(t.gameObject));
    }
    // Removes the earlier output of a pass so it can run again; a station group of the same name is never touched.
    static void Clear(Transform root,params string[] names) {
        foreach(var group in root.Cast<Transform>().Where(t => names.Contains(t.name)).ToArray()) {
            if(!IsBuilderGroup(group)) { Debug.Log("OSSUARY keeps station group "+group.name); continue; }
            Object.DestroyImmediate(group.gameObject);
        }
    }
    // The 24 burial beds of the Totenhain (blocked by ossuary_grid.py): column i along x, row j along z.
    static readonly int[] BedX={-114,-104,-64,-54}, BedZ={-33,-22,-11,15,26,37};
    // Every other bed holds a standing stone (cross or broken stone in diagonal bands), the others a low chest tomb.
    static bool Standing(int i,int j) => (i+j)%2==0;
    // A holder named like the model around a plain copy of it that keeps only its meshes.
    static GameObject Copy(string name,out GameObject holder) {
        var model=AssetDatabase.LoadAssetAtPath<GameObject>(Models+name+".fbx");
        if(!model) model=AssetDatabase.LoadAssetAtPath<GameObject>(Visuals+name+".prefab");
        if(!model) throw new Exception("Missing model "+name);
        holder=new GameObject(name);
        var mesh=Object.Instantiate(model,holder.transform,false);
        foreach(var component in mesh.GetComponentsInChildren<Component>(true))
            if(component && !(component is Transform || component is MeshFilter || component is MeshRenderer))
                Object.DestroyImmediate(component);
        instances++; sources.Add(name);
        return mesh;
    }
    // Size is across the facade, from ground to crown, and through its depth before rotation.
    static void Put(string name,float x,float y,float z,float w,float h,float d,float yaw=0) {
        var mesh=Copy(name,out var holder);
        var b=BoundsOf(mesh);
        if(Mathf.Min(b.size.x,b.size.y,b.size.z)<0.0001f) throw new Exception("Flat source "+name);
        holder.transform.localScale=V(w/b.size.x,h/b.size.y,d/b.size.z);
        b=BoundsOf(mesh);
        var offset=V(b.center.x,b.min.y,b.center.z);
        var rot=Quaternion.Euler(0,yaw,0);
        holder.transform.rotation=rot;
        holder.transform.position=V(x,y,z)-rot*offset;
        holder.transform.SetParent(active,true);
    }
    static void Nave(Transform root) {
        Group(root,"Aschenwacht - Schiff der Wachenden");
        foreach(var t in root.GetComponentsInChildren<Transform>().Where(t=>t.name=="South vault wall" && Mathf.Abs(t.position.x)<5).ToArray())
            t.gameObject.SetActive(false);
        foreach(int z in new[]{-14,0,14}) {
            Put("OldStoreCastleArch",0,6,z,34,11,2.1f);
            foreach(int s in new[]{-1,1}) {
                Put("DungeonPillar",s*15.5f,0,z,2.1f,9,2.1f);
                Put("Ordensbanner",s*15.5f,4.1f,z-1.3f,1.8f,4.6f,.28f);
                Put("Gargoyle",s*15.5f,9,z,2.2f,2.1f,2.8f);
            }
        }
        Put("Kryptenportal",0,0,24.5f,12,11,2.2f);
        Put("Kreuzgangbogen",0,0,-27.5f,9,8,2);
        foreach(int s in new[]{-1,1}) {
            Put("Grabmal_Wimperg",s*15.5f,0,0,2.0f,4,2);
            Put("Votivkerzen",s*15.5f,.2f,1.2f,1.5f,1,1);
        }
        foreach(int start in new[]{-27,-81}) {
            Group(root,start==-27?"Treppe zur Sarkophaggalerie":"Treppe zur Reliquienhalle");
            float top=start==-27?0:-6;
            for(int i=0;i<36;i++)
                Put("Flachstufe",0,top-(i+1)/6f-.35f,start-i*.5f-.25f,8,.35f,.54f);
            foreach(int s in new[]{-1,1}) for(int i=0;i<6;i++) {
                Put("Mauerrest_A",s*4.4f,top-i-1.25f,start-3*i-1.5f,3.05f,2.6f,1,90);
                if(i%2==0) Put("Votivkerzen",s*4.3f,top-i+1.3f,start-3*i-1.5f,.8f,.9f,.8f);
            }
        }
        Hall(root,-45,-6,34,false);
        Hall(root,-99,-12,42,true);
    }
    static void Hall(Transform root,int start,int y,int width,bool deep) {
        Group(root,deep?"Reliquienhalle":"Sarkophaggalerie");
        int length=deep?39:36;
        for(int i=0;i<6;i++) for(int j=0;j<4;j++)
            Put("DungeonFloor",-width/2f+(j+.5f)*width/4,y-.46f,start-(i+.5f)*length/6,width/4f+.03f,.46f,length/6f+.03f);
        foreach(int s in new[]{-1,1}) {
            for(int i=0;i<6;i++) Put("OldStoreRavenholdSide",s*(width/2f+.5f),y,start-(i+.5f)*length/6,length/6f+.03f,8,1,90);
            foreach(int k in new[]{7,19,31}) {
                Put("DungeonPillar",s*10.5f,y,start-k,2.7f,8,2.7f);
                Put(deep?"Votivnische":"Grabmal_Wimperg",s*10.5f,y+.1f,start-k+1,2.4f,4,1.7f);
                Put("Votivkerzen",s*10.5f,y+.2f,start-k+1.55f,1.9f,1,1);
                Put("Ordensbanner",s*10.5f,y+4.3f,start-k+.9f,2,3.5f,.21f);
            }
        }
        foreach(int k in new[]{7,19,31})
            Put("OldStoreCastleArch",0,y+6.6f,start-k,23.5f,7,2.5f);
        foreach(int s in new[]{-1,1}) foreach(int edge in new[]{0,length})
            Put("DungeonWallB",s*(width+8)/4f,y,start-edge,(width-8)/2f,8,1);
        if(deep) {
            Put("Kryptenwestwerk",0,y,start-length-2,26,16,5);
            Put("Votivnische",0,y,start-length-1,8,10,3);
            Put("Gebetsaltar",0,y,start-length-.7f,6,2.3f,2);
        }
    }
    static void Court(Transform root) {
        Group(root,"Westlicher Totenhain");
        // Clear only the sections crossing the new west gate.
        var fence=root.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("Umfriedung")).ToArray();
        foreach(var parent in fence) foreach(Transform t in parent) {
            if(t.GetComponentsInChildren<MeshRenderer>().Length==0) continue;
            var b=BoundsOf(t.gameObject);
            if(b.min.x< -39 && b.max.x> -43 && b.min.z<5.4f && b.max.z>.6f) t.gameObject.SetActive(false);
        }
        // The ground shown is the ash field of BuildGrabhain, 26 mm higher; the terraced Hofboden (3,782 triangles) lay wholly
        // under it, so a plain ash quad stands in. Both paths are the moss slate slabs of BuildThreshold.
        var ground=GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(ground.GetComponent<Collider>());
        ground.name="Totenhain - Unterboden"; ground.transform.SetParent(active,false);
        ground.transform.localPosition=V(-84,0,0); ground.transform.localRotation=Quaternion.Euler(90,0,0); ground.transform.localScale=V(84,92,1);
        var ash=AssetDatabase.LoadAssetAtPath<Material>("Assets/PrivateArt/Aschenwacht_II_Game/Materials/Ash.mat");
        if(!ash) throw new Exception("Missing material Ash");
        ground.GetComponent<MeshRenderer>().sharedMaterial=ash;
        Put("Kreuzgangbogen",-41.5f,0,3,8.5f,7.5f,1.75f,90);
        for(int j=0;j<10;j++) {
            // A ruined cloister: four broken arches (two close the east-west path), low broken wall in the other bays.
            Put(j==2 || j==4 || j==5 || j==7?"Kreuzgangruine":"Mauerrest_B",-125.4f,0,-40.5f+j*9,9,j==2 || j==4 || j==5 || j==7?8:3.4f,1.4f,90);
            foreach(int s in new[]{-1,1}) Put("Mauerrest_A",-122.2f+j*8.3f,0,s*45.4f,8.3f,3.4f,1);
        }
        for(int i=0;i<4;i++) for(int j=0;j<6;j++) {
            int x=BedX[i], z=BedZ[j], n=i*6+j;
            bool standing=Standing(i,j);
            Put(!standing?"Grabmal_Grabplatte":(i+j)/2%2==0?"Grabmal_Kreuz":"Grabmal_Bruch",x,0,z,2.65f,standing?2.5f+n%3*.65f:.8f,3.1f,(n%3-1)*9);
            if(standing) Put("Kryptenfarn_0"+(1+n%3),x+1,0,z-.85f,1.1f,.8f,1.2f);
            if((i+j)%3==0) Put("Votivkerzen",x-.65f,0,z-1,1,.75f,.8f);
        }
        foreach(int x in new[]{-120,-48}) foreach(int z in new[]{-38,-18,20,39})
            Put(z<0?"Totenesche_01":"Totenesche_02",x,0,z,8,10+Mathf.Abs(z)%4,8,z*3);
        Put("Kryptenwestwerk",-84,0,33,10,18,6);
        Put("Votivnische",-84,0,30,7,10,2);
        Put("Gebetsaltar",-84,0,29,6,2.4f,2);
        foreach(int s in new[]{-1,1}) {
            Put("Gargoyle",-84+s*4,0,30,2,2.4f,2);
            Put("Glutkorb",-84+s*3,0,29,1.5f,2,1.5f);
            Put("Ordensbanner",-84+s*3,3.4f,29.9f,1.4f,5,.18f);
        }
    }
    static readonly string[] NaveGroups={"Aschenwacht - Schiff der Wachenden","Treppe zur Sarkophaggalerie","Treppe zur Reliquienhalle","Sarkophaggalerie","Reliquienhalle"};
    [MenuItem("ARE ARPG/Art/Aschenwacht Ossuary/1. Rebuild Ossuary and Western Totenhain")]
    public static void Build() {
        instances=0; sources.Clear();
        foreach(string key in new[]{"EntryCryptWorld","EntryCourtWorld"}) {
            string path=Visuals+key+".prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try {
                // Replaces this pass's own groups; the station sets and the other passes' groups stay as they are.
                if(key=="EntryCryptWorld") { Clear(root.transform,NaveGroups); Nave(root.transform); }
                else { Clear(root.transform,"Westlicher Totenhain"); Court(root.transform); }
                if(!PrefabUtility.SaveAsPrefabAsset(root,path)) throw new Exception("Save failed "+path);
            } finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        Debug.Log("OSSUARY MODELS "+sources.Count+" INSTANCES "+instances+" "+string.Join(",",sources));
    }
    [MenuItem("ARE ARPG/Art/Aschenwacht Ossuary/Rebuild All Three Passes")]
    public static void BuildAll() { Build(); BuildThreshold(); BuildGrabhain(); }
}
