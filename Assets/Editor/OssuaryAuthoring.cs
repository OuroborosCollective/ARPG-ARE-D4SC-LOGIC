using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Private art for the ossuary under the start crypt and the western Totenhain (owner approval 2026-12-05). Run once on fresh
/// prefabs, in this order, with -executeMethod: OssuaryAuthoring.Build, OssuaryAuthoring.BuildThreshold, OssuaryAuthoring.BuildGrabhain.
/// Writes only the gitignored Assets/Resources/ARE/Visuals prefabs and Assets/PrivateArt; the Core decides where the wanderer walks.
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
    // Size is across the facade, from ground to crown, and through its depth before rotation.
    static void Put(string name,float x,float y,float z,float w,float h,float d,float yaw=0) {
        var model=AssetDatabase.LoadAssetAtPath<GameObject>(Models+name+".fbx");
        if(!model) model=AssetDatabase.LoadAssetAtPath<GameObject>(Visuals+name+".prefab");
        if(!model) throw new Exception("Missing model "+name);
        var holder=new GameObject(name);
        var mesh=Object.Instantiate(model,holder.transform,false);
        foreach(var component in mesh.GetComponentsInChildren<Component>(true))
            if(component && !(component is Transform || component is MeshFilter || component is MeshRenderer))
                Object.DestroyImmediate(component);
        var b=BoundsOf(mesh);
        if(Mathf.Min(b.size.x,b.size.y,b.size.z)<0.0001f) throw new Exception("Flat source "+name);
        holder.transform.localScale=V(w/b.size.x,h/b.size.y,d/b.size.z);
        b=BoundsOf(mesh);
        var offset=V(b.center.x,b.min.y,b.center.z);
        var rot=Quaternion.Euler(0,yaw,0);
        holder.transform.rotation=rot;
        holder.transform.position=V(x,y,z)-rot*offset;
        holder.transform.SetParent(active,true);
        instances++; sources.Add(name);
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
        Put("Hofboden_84x92",-84,-.44f,0,84,.44f,92);
        for(int j=0;j<14;j++) {
            Put("Gehwegplatte_03",-123+j*6,.005f,3,6,.09f,4.2f);
            Put("Gehwegplatte_07",-84,.009f,-39+j*6,5,.1f,6);
        }
        Put("Kreuzgangbogen",-41.5f,0,3,8.5f,7.5f,1.75f,90);
        for(int j=0;j<10;j++) {
            Put(j==2 || j==8?"Kreuzgangruine":"Kreuzgangbogen",-125.4f,0,-40.5f+j*9,9,8,1.4f,90);
            foreach(int s in new[]{-1,1}) Put("Mauerrest_A",-122.2f+j*8.3f,0,s*45.4f,8.3f,3.4f,1);
        }
        string[] stones={"Grabmal_Wimperg","Grabmal_Kreuz","Grabmal_Rosette","Grabmal_Zwilling","Grabmal_Bruch","Grabmal_Grabplatte"};
        int n=0;
        foreach(int x in new[]{-114,-104,-64,-54}) foreach(int z in new[]{-33,-22,-11,15,26,37}) {
            Put(stones[n%6],x,0,z,2.65f,n%6==5?.8f:2.5f+n%3*.65f,3.1f,(n%3-1)*9);
            Put("Kryptenfarn_0"+(1+n%3),x+1,0,z-.85f,1.1f,.8f,1.2f);
            if(n%2==0) Put("Votivkerzen",x-.65f,0,z-1,1,.75f,.8f);
            n++;
        }
        foreach(int x in new[]{-120,-48}) foreach(int z in new[]{-38,-18,20,39})
            Put(z<0?"Totenesche_01":"Totenesche_02",x,0,z,8,10+Mathf.Abs(z)%4,8,z*3);
        Put("Kryptenwestwerk",-84,0,33,10,18,6);
        Put("Votivnische",-84,0,30,7,10,2);
        Put("Gebetsaltar",-84,0,29,6,2.4f,2);
        foreach(int s in new[]{-1,1}) {
            Put("Gargoyle",-84+s*4,0,30,2,2.4f,2);
            Put("Glutkorb",-84+s*3,0,29,1.5f,2,1.5f);
            Put("Ordensbanner",-84+s*3,3.4f,29.3f,1.4f,5,.18f);
        }
    }
    public static void Build() {
        foreach(string key in new[]{"EntryCryptWorld","EntryCourtWorld"}) {
            string path=Visuals+key+".prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try {
                // Runs once on a prefab without the ossuary: a second run would stack every placement again.
                if(root.transform.Find(key=="EntryCryptWorld"?"Aschenwacht - Schiff der Wachenden":"Westlicher Totenhain")) throw new Exception("Already authored "+key);
                if(key=="EntryCryptWorld") Nave(root.transform); else Court(root.transform);
                if(!PrefabUtility.SaveAsPrefabAsset(root,path)) throw new Exception("Save failed "+path);
            } finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        Debug.Log("OSSUARY MODELS "+sources.Count+" INSTANCES "+instances+" "+string.Join(",",sources));
    }
}
