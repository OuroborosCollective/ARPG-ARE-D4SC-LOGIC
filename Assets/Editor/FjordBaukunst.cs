using System;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using AshenCrypt.WorldForge.Core;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

// Builds visual-only art from the owned kits, at the exact coordinates of the baked Rotwellen map (version 2):
// parcels and building footprints come from its anchors, never from a second hand-kept plan.
public static class FjordBaukunst
{
    readonly struct Parcel {
        public readonly int West, East, South, North; public readonly string Name; public readonly FjordPlace Place;
        public Parcel(FjordFootprint f){ West=(int)(f.West/1000);East=(int)(f.East/1000);South=(int)(f.South/1000);North=(int)(f.North/1000);Name=f.Name;Place=f.Place; }
    }
    static Parcel[] PlanFloors=new Parcel[0], PlanSolids=new Parcel[0];
    static void LoadPlan(){
        var bytes=Need<TextAsset>("Assets/Resources/ARE/RegionalMaps/"+BorderlandMaps.FjordAsset+".bytes").bytes;
        var map=ForgedWorldMap.FromBytes(bytes);
        if(map.ContentHash!=BorderlandMaps.FjordHash)throw new InvalidOperationException("Fjord map differs from the published bake");
        var layout=FjordLayout.FromMap(map);
        PlanFloors=layout.Zones.Select(z=>new Parcel(z)).ToArray();PlanSolids=layout.Buildings.Select(b=>new Parcel(b)).ToArray();
    }
    const string Generated="Assets/PrivateArt/Klippenburg/";
    const string Visuals="Assets/Resources/ARE/Visuals/";
    const string Region="Assets/PrivateArt/RegionaleBaukunst/";
    const string Joinery="Assets/PrivateArt/AschengrenzeCloudPilot/Dorfumbau/";
    const string Raven="Assets/PrivateArt/Ravenhold/";
    const string Forge="Assets/PrivateArt/CastleForge/Architecture/";
    static Transform current;
    static readonly Dictionary<string,Material> materials=new Dictionary<string,Material>();
    static readonly Dictionary<Material,Builder> batches=new Dictionary<Material,Builder>();
    static Material masonry, pavement, rough, deck, wood, roof, brass, ember, cloth, water;
    static T Need<T>(string path) where T:Object {
        var asset=AssetDatabase.LoadAssetAtPath<T>(path);
        if(!asset)throw new System.IO.FileNotFoundException(path);
        return asset;
    }
    static Material Mat(string path) {
        if(!materials.TryGetValue(path,out var m)){m=Need<Material>(path);materials[path]=m;}
        return m;
    }
    static Material Make(string name,Material basis,Color color,Color glow,float smoothness) {
        string path=Generated+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(basis);AssetDatabase.CreateAsset(m,path);}
        m.CopyPropertiesFromMaterial(basis);m.name=name;m.color=color;m.mainTexture=null;
        if(m.HasProperty("_BaseMap"))m.SetTexture("_BaseMap",null);
        if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",smoothness);
        if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",smoothness);
        if(m.HasProperty("_EmissionColor")){m.SetColor("_EmissionColor",glow);if(glow.maxColorComponent>0)m.EnableKeyword("_EMISSION");}
        m.enableInstancing=true;EditorUtility.SetDirty(m);return m;
    }
    static Transform Group(Transform parent,string label) { var t=new GameObject(label).transform;t.SetParent(parent,false);return t; }
    sealed class Builder {
        public readonly List<Vector3> V=new List<Vector3>();public readonly List<Vector2> U=new List<Vector2>();public readonly List<int> I=new List<int>();
        public void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d) {
            var n=V.Count;V.AddRange(new[]{a,b,c,d});float w=(b-a).magnitude,h=(d-a).magnitude;
            U.AddRange(new[]{new Vector2(0,0),new Vector2(w*.33f,0),new Vector2(w*.33f,h*.33f),new Vector2(0,h*.33f)});
            I.AddRange(new[]{n,n+1,n+2}); if(c!=d)I.AddRange(new[]{n,n+2,n+3});
        }
    }
    static Builder Batch(Material mat) {
        if(!batches.TryGetValue(mat,out var b)){b=new Builder();batches.Add(mat,b);}
        return b;
    }
    static void Box(Material mat,float x,float y,float z,float width,float height,float depth) =>
        Box(Batch(mat),x,y,z,width,height,depth);
    static void Box(Builder b,float x,float y,float z,float width,float height,float depth) {
        float w=width*.5f,d=depth*.5f;
        Vector3 A(int i,int j,int k)=>new Vector3(x+i*w,y+j*height,z+k*d);
        b.Face(A(-1,1,-1),A(-1,1,1),A(1,1,1),A(1,1,-1));
        b.Face(A(-1,0,1),A(-1,0,-1),A(1,0,-1),A(1,0,1));
        b.Face(A(-1,0,-1),A(-1,1,-1),A(1,1,-1),A(1,0,-1));
        b.Face(A(1,0,1),A(1,1,1),A(-1,1,1),A(-1,0,1));
        b.Face(A(-1,0,1),A(-1,1,1),A(-1,1,-1),A(-1,0,-1));
        b.Face(A(1,0,-1),A(1,1,-1),A(1,1,1),A(1,0,1));
    }
    static void Face(Material m,Vector3 a,Vector3 b,Vector3 c,Vector3 d) => Batch(m).Face(a,b,c,d);
    static void Flush(string area) {
        foreach(var entry in batches) WriteMesh(area+"-"+entry.Key.name.Replace("/","_"),entry.Key,entry.Value);
        batches.Clear();
    }
    static void WriteMesh(string key,Material mat,Builder b) {
        string path=Generated+key+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}else mesh.Clear();
        mesh.name=key;mesh.SetVertices(b.V);mesh.SetUVs(0,b.U);mesh.SetTriangles(b.I,0);
        mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
        var fixture=Group(current,key);fixture.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        fixture.gameObject.AddComponent<MeshRenderer>().sharedMaterial=mat;
    }
    static void Fit(Transform parent,GameObject model,float x,float y,float z,float w,float h,float d,float yaw) {
        var obj=Object.Instantiate(model,parent,false);
        // Keep one actual render tier and remove imported collision hulls and game behaviour.
        foreach(var g in obj.GetComponentsInChildren<LODGroup>(true)){
            var lods=g.GetLODs();if(lods.Length==0)continue;
            var chosen=new HashSet<Renderer>(lods[lods.Length>=3?1:0].renderers);
            foreach(var renderer in lods.SelectMany(l=>l.renderers).Distinct().Where(r=>r&&!chosen.Contains(r)))Object.DestroyImmediate(renderer);
        }
        foreach(var f in obj.GetComponentsInChildren<MeshFilter>(true)){
            if(!f.sharedMesh)continue;
            string id=(f.name+" "+f.sharedMesh.name).ToLowerInvariant();
            if(id.Contains("convexhull")||id.Contains("collision")||id.Contains("ucx_")){
                var r=f.GetComponent<MeshRenderer>();if(r)Object.DestroyImmediate(r);
            }
        }
        foreach(var component in obj.GetComponentsInChildren<Component>(true))
            if(component && !(component is Transform || component is MeshFilter || component is MeshRenderer))
                Object.DestroyImmediate(component);
        var renderers=obj.GetComponentsInChildren<MeshRenderer>().Where(r=>r.enabled && r.GetComponent<MeshFilter>()!=null && r.GetComponent<MeshFilter>().sharedMesh!=null).ToArray();
        if(renderers.Length==0)throw new InvalidOperationException(model.name+" has no display mesh");
        var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
        var size=bounds.size;if(Mathf.Min(size.x,size.y,size.z)<.00001f)throw new InvalidOperationException(model.name+" is flat");
        obj.transform.position-=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
        parent.localScale=new Vector3(w/size.x,h/size.y,d/size.z);parent.rotation=Quaternion.Euler(0,yaw,0);
        parent.position=new Vector3(x,y,z);
    }
    static void Prop(string id,float x,float y,float z,float w,float h,float d,float yaw=0){
        string path=Visuals+id+".prefab";var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if(!model)model=Need<GameObject>("Assets/PrivateArt/Aschenwacht_II_Game/Models/"+id+".fbx");
        Fit(Group(current,id),model,x,y,z,w,h,d,yaw);
    }
    // Mesh fitted in its native axes, keeping the source UVs and any material slots.
    static void Kit(string name,string path,Material[] mats,float x,float y,float z,float w,float h,float d,float yaw=0){
        var mesh=Need<Mesh>(path);var pivot=Group(current,name);
        var shape=Group(pivot,mesh.name);shape.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=shape.gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterials=Enumerable.Range(0,mesh.subMeshCount).Select(i=>mats[Math.Min(mats.Length-1,i)]).ToArray();
        var b=mesh.bounds;shape.localPosition=-new Vector3(b.center.x,b.min.y,b.center.z);
        pivot.localScale=new Vector3(w/b.size.x,h/b.size.y,d/b.size.z);
        pivot.rotation=Quaternion.Euler(0,yaw,0);pivot.position=new Vector3(x,y,z);
    }
    static void VikingHouse(Parcel h,int i) {
        var names=new[]{"001_a","001_b","002_a","003_b"};
        string id="SM_HouseBuilding_"+names[i];
        var src=Need<GameObject>(Joinery+"Statische Modelle/"+id+".fbx");
        float x=(h.West+h.East)*.5f,z=(h.South+h.North)*.5f;
        var holder=Group(current,"ModularVikingVillage - "+h.Name);
        Fit(holder,src,x,.015f,z,h.East-h.West,6.6f+i*.65f,h.North-h.South,i%2==0?0:180);
        foreach(var r in holder.GetComponentsInChildren<MeshRenderer>())
            r.sharedMaterials=r.sharedMaterials.Select(m=>{
                string n=(m?m.name:"").ToLowerInvariant();
                if(n.Contains("roof"))return roof;
                if(n.Contains("cobble")||n.Contains("stone"))return masonry;
                if(n.Contains("carv"))return Mat(Joinery+"Geschnitztes Holz.mat");
                if(n.Contains("rope")||n.Contains("hay"))return Mat(Joinery+"Dunkles Ried.mat");
                return wood;
            }).ToArray();
        // Windows with actual amber emissive panes and framing; positioned on the harbour-facing gable.
        float face=z<0?h.North+.04f:h.South-.04f;
        foreach(float dx in new[]{-1.6f,1.6f}){
            Box(wood,x+dx,1.72f,face,1.22f,1.42f,.19f);
            Box(ember,x+dx,1.85f,face+(z<0?.12f:-.12f),.92f,1.08f,.095f);
            Box(wood,x+dx,1.82f,face+(z<0?.20f:-.20f),.08f,1.13f,.08f);
        }
    }
    static void Battlement(float x,float z,float length,float h,bool alongX){
        int count=Mathf.Max(1,Mathf.RoundToInt(length/6f));
        for(int i=0;i<count;i++){
            float s=(i+.5f)*length/count-length*.5f;
            Kit("Ravenhold - Kurtine",Raven+"Festung/Spielgeometrie/OldStoreRavenholdSide.asset",new[]{masonry},
                x+(alongX?s:0),0,z+(alongX?0:s),1.25f,h,length/count+.03f,alongX?90:0);
        }
        for(float s=-length*.5f+.48f;s<length*.5f;s+=2.05f)
            Box(masonry,x+(alongX?s:0),h-.05f,z+(alongX?0:s),alongX?1.13f:1.55f,.81f,alongX?1.55f:1.13f);
    }
    // The regional kit already supplies a camera-facing flame and a mobile shader with a shared
    // reduced-effects gain. Keep each billboard's real origin so tongues animate at its own position.
    static void Flame(float x,float y,float z,float width,float height){
        const string regional="Assets/AshenCrypt/Aschepass/Regional/";
        var wick=Group(current,"Lodernde Kohlenflamme");
        var mesh=Need<Mesh>(regional+"Kohlenflamme.asset");
        wick.position=new Vector3(x,y-mesh.bounds.min.y*height,z);wick.localScale=new Vector3(width,height,1);
        wick.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=wick.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=Mat(regional+"Feuerpfanne.mat");
        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
        r.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;
    }
    static void Beacon(float x,float z,float scale){
        Box(masonry,x,0,z,2.4f*scale,.36f*scale,2.4f*scale);
        Box(pavement,x,.35f*scale,z,2.1f*scale,.35f*scale,2.1f*scale);
        Prop("Glutkorb",x,.68f*scale,z,1.9f*scale,1.95f*scale,1.9f*scale);
        Flame(x,2.00f*scale,z,4.2f*scale,3.8f*scale);
        Flame(x-.38f*scale,2.06f*scale,z+.08f,1.45f*scale,1.77f*scale);
    }
    static void HangingStandard(float x,float top,float z,float width,float drop){
        var linen=Mat(Joinery+"Leinen.mat");
        Vector3 Edge(int index,bool bottom){
            float u=index/6f;
            float hem=bottom?drop-(1-Mathf.Abs(2*u-1))*.67f:0;
            return new Vector3(x+(u-.5f)*width,top-hem,z-.10f*Mathf.Cos(u*4*Mathf.PI));
        }
        for(int i=0;i<6;i++){
            var a=Edge(i,false);var b=Edge(i,true);var c=Edge(i+1,true);var d=Edge(i+1,false);
            var dye=i==0 || i==5?brass:cloth;Face(dye,a,b,c,d);Face(dye,d,c,b,a);
        }
        // A pale stitched lozenge picks out each standard against the night masonry.
        var left=new Vector3(x-width*.19f,top-drop*.35f,z-.14f);var right=left+Vector3.right*(width*.38f);
        var apex=new Vector3(x,top-drop*.17f,z-.14f);var tip=new Vector3(x,top-drop*.54f,z-.14f);
        Face(linen,apex,left,tip,right);Face(linen,right,tip,left,apex);
        Box(brass,x,top+.035f,z,width+.42f,.11f,.15f);
    }
    static void Arcades(){
        var cut=Mat(Forge+"MI_Stone_Arch_Pillars_01a.mat");var stones=new[]{cut};
        foreach(float side in new[]{-1f,1f}){
            float wallX=-42+side*24.15f;
            foreach(float z in new[]{77.2f,83.8f,90.4f}){
                Kit("CastleForge - Pfeiler am Wehrgang",Forge+"SM_Castle_Stone_Pillar_01a_NN.asset",stones,
                    wallX,0,z,.92f,3.6f,.96f);
            }
            foreach(float z in new[]{80.5f,87.1f}){
                Kit("CastleForge - Wehrgangarkade",Forge+"SM_Castle_Stone_Arch_01a_NN.asset",stones,
                    wallX,3.16f,z,7.0f,2.9f,1.2f,90);
                Box(wood,wallX,5.95f,z,2.6f,.38f,6.65f);
            }
            // Stone gargoyles and a slotted heraldic pennon on the two rear towers, above the fight space.
            float rearX=side<0?-61f:-23f;
            Box(masonry,rearX,3.36f,89.83f,3.07f,.45f,1.15f);
            Prop("Gargoyle",rearX,3.72f,89.59f,2.4f,2.45f,1.57f,side<0?166:194);
            HangingStandard(rearX,9.1f,89.35f,2.3f,4.2f);
            // The shrines occupy a wall recess. The centre of the bailey and the guard anchors stay open.
            float shrineX=-42+side*23.96f;
            Prop("Votivnische",shrineX,.24f,85.9f,2.15f,3.3f,.62f,side<0?90:270);
            Flame(shrineX-side*.34f,1.23f,85.8f,.59f,.71f);
        }
    }
    static void Torch(float x,float y,float z,float size=1){
        Box(brass,x,y,z,.27f*size,1.45f*size,.27f*size);
        Flame(x,y+1.44f*size,z,1.43f*size,1.39f*size);
        Box(brass,x,y+1.45f*size,z,.57f*size,.14f*size,.57f*size);
    }
    static void Tower(Parcel s,int ordinal) {
        float x=(s.West+s.East)*.5f,z=(s.South+s.North)*.5f,w=s.East-s.West,d=s.North-s.South;
        float h=ordinal<2?11.8f:15;
        Battlement(x,s.South+.55f,w,h,true);Battlement(x,s.North-.55f,w,h,true);
        Battlement(s.West+.55f,z,d-1,h,false);Battlement(s.East-.55f,z,d-1,h,false);
        Box(pavement,x,h-.18f,z,w-.6f,.2f,d-.6f);
        Box(pavement,x,3.8f,z,w+.14f,.37f,d+.14f);
        Box(pavement,x,h-1.3f,z,w+.32f,.32f,d+.32f);
        foreach(float side in new[]{-1f,1f}){
            Box(brass,x+side*1.35f,h-3.1f,s.South-.06f,.6f,1.72f,.1f);
            Box(ember,x+side*1.35f,h-2.95f,s.South-.12f,.29f,1.4f,.1f);
        }
        if(ordinal>=2){
            float top=h+4.5f;
            var a=new Vector3(x-w*.5f-.5f,h,z-d*.5f-.5f);var b=new Vector3(x-w*.5f-.5f,h,z+d*.5f+.5f);
            var c=new Vector3(x+w*.5f+.5f,h,z+d*.5f+.5f);var e=new Vector3(x+w*.5f+.5f,h,z-d*.5f-.5f);
            var t=new Vector3(x,top,z);
            Face(roof,a,b,t,t);Face(roof,b,c,t,t);Face(roof,c,e,t,t);Face(roof,e,a,t,t);
        }
    }
    static float ShoreHeight(float x,float z){
        float open=Mathf.Max(Mathf.Max(-17-x,x-48),Mathf.Max(-27-z,z-28));
        foreach(var p in PlanFloors)open=Mathf.Min(open,
            Mathf.Max(Mathf.Max(p.West-x,x-p.East),Mathf.Max(p.South-z,z-p.North)));
        float inlet=Mathf.Max(Mathf.Max(-123-x,x+62.4f),Mathf.Max(-49-z,z-31));
        float land=Mathf.SmoothStep(0,1,Mathf.Clamp01((open-3.1f)/16));
        float inletRim=Mathf.SmoothStep(0,1,Mathf.Clamp01((inlet+2)/11));
        float seam=1.6f+1.12f*Mathf.Sin(x*.115f+z*.035f)+.61f*Mathf.Cos(z*.22f-x*.035f);
        float ridge=4.2f+.18f*Mathf.Max(0,open)+seam*1.65f;
        return Mathf.Lerp(-1.5f,-.5f+land*ridge,inletRim);
    }
    static void Coast(){
        // This is the actual midground of the playable northern district. The station's generic
        // relief is hidden there. A low basin keeps the water visible and a level apron supports each road tile.
        const int w=57,h=62;
        var vertices=new Vector3[w*h];var uv=new Vector2[w*h];var tri=new int[(w-1)*(h-1)*6];
        int t=0;
        for(int j=0;j<h;j++)for(int i=0;i<w;i++){
            int n=j*w+i;float x=-162+i*4,z=-49+j*4;
            vertices[n]=new Vector3(x,ShoreHeight(x,z),z);uv[n]=new Vector2(x*.12f,z*.12f);
            if(i==w-1 || j==h-1)continue;
            tri[t++]=n;tri[t++]=n+w;tri[t++]=n+1;tri[t++]=n+1;tri[t++]=n+w;tri[t++]=n+w+1;
        }
        string name="Basaltküste und Klippenhang";string path=Generated+name+".asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}else mesh.Clear();
        mesh.name=name;mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=tri;mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        var slope=Group(current,name);slope.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        slope.gameObject.AddComponent<MeshRenderer>().sharedMaterial=Mat(Joinery+"Zertretene Asche.mat");
        var cliffs=new[]{new Vector3(-75,5,17),new Vector3(-84,6,-23),new Vector3(-67,5,30),
            new Vector3(-58,3.8f,33),new Vector3(-59,4.2f,43),new Vector3(-28,3.5f,40),
            new Vector3(-57.4f,3.4f,52),new Vector3(-27,4.4f,60),new Vector3(-72,5.1f,81),
            new Vector3(-11,5.6f,93),new Vector3(-73,5.3f,98)};
        for(int i=0;i<cliffs.Length;i++){
            var p=cliffs[i];Prop("AshRocks",p.x,ShoreHeight(p.x,p.z)-.65f,p.z,p.y*1.55f,p.y,p.y*1.7f,i*73);
        }
        for(int i=0;i<17;i++){
            float z=20+i*4.4f,x=i%2==0?-61.5f-(i%3)*1.8f:-22+(i%3)*2.1f;
            if(z>=66){x=i%2==0?-73.8f:-10f;}
            float stature=4.7f+i%4*1.02f;
            Prop(i%2==0?"Totenesche_01":"Totenesche_02",x,ShoreHeight(x,z)-.23f,z,stature*.60f,stature,stature*.57f,33*i);
        }
    }
    static void Longship(){
        const float cx=-68.1f,cz=-3.3f;var trim=Mat(Joinery+"Geschnitztes Holz.mat");var linen=Mat(Joinery+"Leinen.mat");
        Vector3 Hull(int station,int strake,float side){
            float q=(station-6)/6f, end=Mathf.Abs(q), s=strake*.25f;
            float beam=.12f+1.95f*(1-Mathf.Pow(end,1.65f));
            return new Vector3(cx+side*beam*(.17f+.83f*Mathf.Sin(s*Mathf.PI*.5f)),
                -.75f+s*1.67f+end*end*1.12f,cz+q*7.7f);
        }
        for(int i=0;i<12;i++){
            foreach(float side in new[]{-1f,1f})for(int n=0;n<4;n++){
                var a=Hull(i,n,side);var b=Hull(i+1,n,side);var c=Hull(i+1,n+1,side);var d=Hull(i,n+1,side);
                var m=n==3?trim:n==1?Mat(Joinery+"Schwarzbraune Balken.mat"):wood;
                if(side<0)Face(m,a,b,c,d);else Face(m,d,c,b,a);
            }
            Face(wood,Hull(i,4,-1),Hull(i+1,4,-1),Hull(i+1,4,1),Hull(i,4,1));
            if(i>1 && i<10){
                float q=(i-6)/6f, zz=cz+q*7.7f;
                Box(trim,cx,.98f+q*q,zz,3.1f*(1-q*q),.12f,.29f);
            }
        }
        Box(wood,cx,.88f,cz,.27f,5.95f,.27f);
        Vector3 Sail(int stripe,int level){
            float u=stripe/8f,v=level*.5f;
            return new Vector3(cx-.94f+u*1.88f+.60f*Mathf.Sin(v*Mathf.PI),
                2.45f+v*3.86f+.36f*(u-.5f)+.21f*Mathf.Cos((u-.5f)*Mathf.PI*2)*(1-v),
                cz+(u-.5f)*(5.7f+v*.65f));
        }
        for(int i=0;i<8;i++)for(int j=0;j<2;j++){
            var a=Sail(i,j);var b=Sail(i+1,j);var c=Sail(i+1,j+1);var d=Sail(i,j+1);
            var m=i%2==0?cloth:linen;Face(m,a,b,c,d);Face(m,d,c,b,a);
        }
        for(int i=0;i<6;i++)foreach(float side in new[]{-1f,1f}){
            float zz=cz+(i-2.5f)*1.56f,x=cx+side*(1.9f-.032f*(zz-cz)*(zz-cz));
            var center=new Vector3(x,.99f,zz);
            for(int j=0;j<12;j++){
                float a=j*Mathf.PI/6,b=(j+1)*Mathf.PI/6;
                var p=center+new Vector3(0,.39f*Mathf.Cos(a),.39f*Mathf.Sin(a));
                var q=center+new Vector3(0,.39f*Mathf.Cos(b),.39f*Mathf.Sin(b));
                if(side>0)Face(i%2==0?cloth:brass,center,p,q,q);else Face(i%2==0?cloth:brass,center,q,p,p);
            }
        }
    }
    static void Harbour() {
        int i=0;foreach(var h in PlanSolids.Where(s=>s.Place==FjordPlace.Village))VikingHouse(h,i++);
        // Water is below the dock, beyond the western mainland. Plausible shallows around individual mooring piles.
        float[] xs={-119,-104,-84,-68,-63};
        float[] zs={-43,-28,-14,0,14,30};
        for(int a=0;a<xs.Length-1;a++)for(int b=0;b<zs.Length-1;b++){
            Vector3 P(int j,int k)=>new Vector3(xs[j],-.21f+.075f*Mathf.Sin(j*1.3f+k*.85f),zs[k]);
            Face(water,P(a,b),P(a,b+1),P(a+1,b+1),P(a+1,b));
        }
        for(int z=-17;z<15;z+=4) {
            Box(wood,-62.8f,-.5f,z,.48f,1.3f,.48f);
            Box(brass,-62.8f,.78f,z,.57f,.14f,.57f);
        }
        for(int i2=0;i2<5;i2++){
            Box(wood,-14.5f-i2*2,0,-7.2f,.35f,1.4f,.35f);
            Box(wood,-14.5f-i2*2,0,-.8f,.35f,1.4f,.35f);
        }
        Box(wood,-19,.98f,-7.2f,10,.18f,.18f);Box(wood,-19,.98f,-.8f,10,.18f,.18f);
        // Close only the shoulders of the north palisade; the centre remains a passage to the north.
        foreach(float x in new[]{-53f,-31f}){
            Box(wood,x,0,15.4f,11.5f,1.35f,.48f);
            for(float q=-5.3f;q<5.7f;q+=1.3f)Box(wood,x+q,0,15.4f,.31f,2.4f,.72f);
        }
        foreach(float x in new[]{-46.5f,-37.5f}){Box(wood,x,0,15.3f,.82f,4.3f,.8f);Torch(x,4.3f,15.3f,.8f);}
        Box(wood,-42,3.8f,15.3f,9.7f,.63f,.78f);
        for(int i2=0;i2<6;i2++){
            float z=26+i2*6;float x=z<43?-52.8f:z<59?-49f:-47f;
            Prop("Mauerrest_A",x,0,z,2.8f,1.5f+(i2%3)*.65f,3.2f,i2*17);
            if(i2%2==0)Torch(x,.9f,z);
        }
        // Low stone shoulders and chains frame the final bridge without hiding the entry arch.
        foreach(float side in new[]{-1f,1f}){
            Box(masonry,-42+side*4.45f,0,63.4f,.7f,1.15f,8.7f);
            Torch(-42+side*4.45f,1.12f,59.7f);
        }
    }
    static void MainGate(float z,float top) {
        // Canonical gate aperture spans x=-46..-38. A complete Ravenhold six-metre arch crowns that opening.
        Prop("OldStoreCastleArch",-42,0,z,11.3f,top,2.55f);
        Fit(Group(current,"Ravenhold - Bogenkrone"),Need<GameObject>(Raven+"Architektur/SM_FCK_Lrg_Wall_Archway_6m.prefab"),
            -42,top-.58f,z,12.4f,3.8f,2.85f,0);
        foreach(float x in new[]{-47f,-37f}){
            Box(masonry,x,0,z,1.7f,top-.8f,3.2f);
            HangingStandard(x,top-1.1f,z-1.66f,1.4f,3.7f);
            Torch(x,1.4f,z-2,.87f);
        }
    }
    static void Bailey(){
        int n=0;foreach(var s in PlanSolids.Where(s=>s.Place==FjordPlace.Bailey))Tower(s,n++);
        Battlement(-66.6f,83.5f,32,5.8f,false);Battlement(-17.4f,83.5f,32,5.8f,false);
        Battlement(-56.25f,67.4f,19.5f,6.2f,true);Battlement(-27.75f,67.4f,19.5f,6.2f,true);
        Battlement(-56.1f,99.6f,19.8f,9.2f,true);Battlement(-27.9f,99.6f,19.8f,9.2f,true);
        MainGate(67.3f,9.2f);MainGate(99.9f,11.4f);Arcades();
        Beacon(-48.1f,65.6f,1.17f);Beacon(-35.9f,65.6f,1.17f);
        Beacon(-48.1f,97.8f,.82f);Beacon(-35.9f,97.8f,.82f);
        // The tall nave is a shell. Its south opening matches the eight-metre Core doorway,
        // exposing the real hall and its stairs from the courtyard.
        foreach(float x in new[]{-51.5f,-32.5f})Box(masonry,x,0,102.93f,11,12.4f,.56f);
        Box(masonry,-42,5.4f,102.93f,8,7,.56f);
        foreach(float x in new[]{-56.7f,-27.3f}){
            Box(masonry,x,0,107.3f,.6f,12.4f,9.4f);
            Box(masonry,x,0,126.8f,.6f,12.4f,19.6f);
            Box(masonry,x,5.25f,114.5f,.6f,7.15f,5.02f);
        }
        Box(masonry,-42,0,136.42f,30,12.4f,.56f);
        Box(roof,-42,12.12f,119.7f,30,.28f,34);
        var a=new Vector3(-58,12.4f,101);var b=new Vector3(-58,12.4f,137);var c=new Vector3(-26,12.4f,137);var d=new Vector3(-26,12.4f,101);
        var p=new Vector3(-42,19.8f,101);var q=new Vector3(-42,19.8f,137);
        Face(roof,a,b,q,p);Face(roof,p,q,c,d);Face(masonry,d,a,p,p);Face(masonry,b,c,q,q);
        for(float z=106;z<=133;z+=8.7f){
            Box(masonry,-57.7f,0,z,2.3f,10,2.3f);Box(masonry,-26.3f,0,z,2.3f,10,2.3f);
        }
        foreach(float side in new[]{-1f,1f}){Torch(-42+side*13.8f,.7f,85);Torch(-42+side*22.2f,1.2f,79);}
    }
    // Interior planes have real backs and ceilings. The side doorways, columns and stair
    // shoulders sit on the same boundaries as player movement and line of sight.
    static void Hall() {
        var cut=Mat(Forge+"MI_Stone_Arch_Pillars_01a.mat");var stone=new[]{cut};
        foreach(float x in new[]{-56.3f,-27.7f}){
            Box(masonry,x,0,106.9f,.62f,10.4f,10.2f);
            Box(masonry,x,0,121.2f,.62f,10.4f,8.4f);
            Box(masonry,x,5.1f,114.5f,.62f,5.3f,5.1f);
        }
        foreach(float x in new[]{-50.9f,-33.1f})Box(masonry,x,0,101.75f,9.8f,10.4f,.55f);
        Box(masonry,-42,5.4f,101.75f,8.1f,5,.55f);
        foreach(float side in new[]{-1f,1f}){
            float jamb=-42+side*4.29f;
            Box(pavement,jamb,0,102.44f,.56f,5.45f,1.96f);
            Box(brass,jamb,1.89f,103.62f,.48f,.22f,.72f);
            Flame(jamb,2.07f,103.73f,1.2f,1.24f);
        }
        // Hipped apsidal east/west shoulders of the raised end.
        foreach(float side in new[]{-1f,1f}){
            Box(masonry,-42+side*9.5f,0,125.3f,9.1f,10.5f,.6f);
            Box(masonry,-42+side*5.25f,0,128.15f,.5f,8.7f,6.1f);
            Box(masonry,-42+side*7.5f,0,130.75f,5.1f,8.7f,.5f);
            Box(masonry,-42+side*10.25f,0,133.6f,.5f,8.7f,6.2f);
            for(int j=0;j<3;j++){
                float sx=-42+side*(4.6f+j*1.65f);
                Box(cloth,sx,4.2f,135.95f,1.35f,3.8f,.14f);
                Box(brass,sx,7.99f,135.85f,1.7f,.1f,.14f);
            }
        }
        Box(masonry,-42,0,136.3f,21,9.4f,.6f);
        // Underside-facing soffit retains normal line of sight when the camera is inside.
        Face(roof,new Vector3(-56.7f,10.5f,136.8f),new Vector3(-56.7f,10.5f,101.2f),
            new Vector3(-27.3f,10.5f,101.2f),new Vector3(-27.3f,10.5f,136.8f));
        foreach(var p in PlanSolids.Where(s=>s.Place==FjordPlace.Hall)){
            float x=(p.West+p.East)*.5f,z=(p.South+p.North)*.5f;
            Kit("CastleForge - "+p.Name,Forge+"SM_Castle_Stone_Pillar_01a_NN.asset",stone,x,0,z,2,6.8f,2);
            Box(masonry,x,0,z,2.1f,.37f,2.1f);Box(pavement,x,6.4f,z,2.22f,.52f,2.24f);
        }
        foreach(float z in new[]{107f,120f}){
            Kit("CastleForge - Rippenbogen",Forge+"SM_Castle_Stone_Arch_01a_NN.asset",stone,-42,6.18f,z,17.1f,3.95f,1.48f);
            foreach(float side in new[]{-1f,1f}) {
                float x=-42+side*11.8f;
                Box(cloth,x,4.9f,z,1.45f,3.1f,.12f);
                Box(brass,x,7.9f,z,1.85f,.15f,.19f);
                Torch(-42+side*11.95f,0,z+1,.95f);
            }
        }
        // Each off-axis chamber has a genuine through-door, solid return walls, independent ceiling,
        // dressed backing wall and low furnishings outside the tested transverse walk line.
        foreach(float side in new[]{-1f,1f}){
            float outer=side<0?-68.25f:-15.75f, jamb=side<0?-59.25f:-24.75f, mid=side<0?-63.5f:-20.5f;
            Box(masonry,outer,0,115,.5f,6.2f,14.7f);
            Box(masonry,mid,0,107.75f,9.5f,6.2f,.5f);Box(masonry,mid,0,122.25f,9.5f,6.2f,.5f);
            Box(masonry,jamb,0,109.9f,.5f,6.2f,4.2f);Box(masonry,jamb,0,119.7f,.5f,6.2f,5.4f);
            Box(masonry,side<0?-57.5f:-26.5f,0,111.75f,3.4f,6.2f,.5f);
            Box(masonry,side<0?-57.5f:-26.5f,0,117.25f,3.4f,6.2f,.5f);
            Box(roof,mid-side*1.5f,6.21f,115,12.4f,.26f,14.7f);
            Torch(mid,0,109.5f);
            for(int i=0;i<3;i++){
                float x=mid-2.7f+i*2.7f;
                Box(wood,x,0,121.25f,.24f,3.5f,.85f);
                Box(wood,x+.95f,side<0?1.12f:2.6f,121.25f,2.1f,.15f,.82f);
                for(int j=0;j<4;j++){
                    float y=side<0?1.27f:.15f;
                    Box(side<0?(j%2==0?cloth:wood):brass,x+.21f+j*.48f,y,121.22f,side<0?.36f:.12f,side<0?.68f:2.8f,.42f);
                }
            }
        }
        Box(cloth,-42,.036f,113.7f,4.6f,.032f,22.9f);
        foreach(float side in new[]{-1f,1f})Box(brass,-42+side*2.22f,.068f,113.7f,.08f,.013f,22.9f);
        for(int i=0;i<16;i++){
            float z=125+i*.375f, rise=(i+1)*.15f;
            Box(pavement,-42,0,z+.1875f,10,rise,.376f);
            Box(cloth,-42,rise+.005f,z+.1875f,4.6f,.018f,.374f);
        }
        Box(pavement,-42,0,133.5f,20,2.4f,5);Box(cloth,-42,2.405f,133.45f,4.6f,.025f,4.9f);
        // The dais sits in a carved apse; the archivolt leaves the approach and the view through to the seat open.
        Prop("Votivnische",-42,4.63f,135.84f,6.35f,4.15f,.81f,180);
        Kit("CastleForge - Baldachin des Hochsitzes",Forge+"SM_Castle_Stone_Arch_01a_NN.asset",stone,
            -42,5.44f,134.7f,13.4f,3.4f,1.15f);
        foreach(float side in new[]{-1f,1f}){
            float shrineX=-42+side*5.7f;
            Kit("CastleForge - Thronpfeiler",Forge+"SM_Castle_Stone_Pillar_01a_NN.asset",stone,shrineX,2.42f,135.58f,1.05f,3.69f,1.22f);
            HangingStandard(-42+side*8.15f,7.4f,135.65f,2.0f,3.33f);
            for(int i=0;i<2;i++){
                float sx=-42+side*13.97f,sz=106.8f+i*14.5f;
                Prop("Votivnische",sx,.5f,sz,2.21f,3.56f,.58f,side<0?90:270);
                Prop("Votivkerzen",sx-side*.32f,1.06f,sz,.59f,.67f,1.23f);
                Flame(sx-side*.36f,1.49f,sz,.72f,.60f);
            }
        }
        // Court seat is placed against the wall, beyond the playable throne approach.
        Box(wood,-42,2.4f,135.58f,2.35f,1.06f,.82f);
        Box(wood,-42,2.4f,136.0f,2.0f,3.6f,.41f);
        Box(cloth,-42,3.49f,135.75f,1.47f,2.13f,.19f);
        foreach(float x in new[]{-43.12f,-40.88f})Box(brass,x,3.35f,135.62f,.25f,.42f,1);
        foreach(float x in new[]{-48.8f,-35.2f}){
            Prop("Glutkorb",x,2.4f,134.25f,1.2f,1.5f,1.2f);
            Flame(x,3.57f,134.25f,2.6f,2.05f);
        }
    }
    static void Floors(bool interior){
        foreach(var p in PlanFloors) {
            if((p.Place==FjordPlace.Hall)!=interior || p.Name=="Throntreppe" || p.Name=="Hochsitz")continue;
            var ground=p.Place==FjordPlace.Village?rough:p.Place==FjordPlace.HarbourRoad?deck:
                p.Place==FjordPlace.CastleRoad && p.North<=59?rough:pavement;
            // Runtime moves the named ferry pier out of the culled exterior group.
            bool pier=p.Place==FjordPlace.HarbourRoad;
            var floor=pier?new Builder():Batch(ground);
            Box(floor,(p.West+p.East)*.5f,-.21f,(p.South+p.North)*.5f,p.East-p.West,.24f,p.North-p.South);
            if(pier)WriteMesh(p.Name,ground,floor);
        }
    }
    [MenuItem("Ashen Crypt/Weltgestaltung/Rotwellen und Klippenburg bauen")]
    public static void Build(){
        if(!System.IO.Directory.Exists(Generated)){System.IO.Directory.CreateDirectory(Generated);AssetDatabase.Refresh();}
        materials.Clear();batches.Clear();LoadPlan();
        masonry=Mat(Raven+"Festung/Materialien/MI_FCK_Fort_Stone_Wall.mat");
        pavement=Mat(Raven+"Architektur/MI_FCK_Cobble_Floor.mat");
        // Preserve the actual Hivemind albedo and normal. The mossy low-value GameBuffs atlas
        // swallows the marker silhouettes at night, even on a clear, fully exposed road tile.
        var sourcePaving=Mat(Joinery+"Graues Kopfsteinpflaster.mat");
        string roadPath=Generated+"Mondgraues Schlosspflaster.mat";rough=AssetDatabase.LoadAssetAtPath<Material>(roadPath);
        if(!rough){rough=new Material(sourcePaving);AssetDatabase.CreateAsset(rough,roadPath);}
        rough.CopyPropertiesFromMaterial(sourcePaving);rough.name="Mondgraues Schlosspflaster";rough.color=new Color(1.06f,1.04f,1.02f);
        if(rough.HasProperty("_Smoothness"))rough.SetFloat("_Smoothness",.27f);
        EditorUtility.SetDirty(rough);
        deck=Mat(Region+"Wing10.mat");wood=Mat(Joinery+"Gebürstetes Holz.mat");
        roof=Mat(Joinery+"Blaugrauer Dachschiefer.mat");brass=Mat(Joinery+"Dunkles Messing.mat");
        cloth=Mat(Joinery+"Krappfarbener Marktstoff.mat");
        ember=Make("Bernsteinglut",brass,new Color(.99f,.52f,.13f),new Color(2.9f,1.04f,.21f),.45f);
        water=Make("Nachtwasser",brass,new Color(.13f,.27f,.34f),new Color(.024f,.052f,.066f),.88f);
        var root=new GameObject("FjordCastleRoute");
        try {
            current=Group(root.transform,"Fjord und Außenburg"); Coast();Longship();Floors(false);Harbour();Flush("Hafenweg");Bailey();Flush("Vorburg");
            current=Group(root.transform,"Saal und Seitenkammern");Floors(true);Hall();Flush("Rittersaal");
            string path=Visuals+"FjordCastleRoute.prefab";
            PrefabUtility.SaveAsPrefabAsset(root,path,out bool saved);
            if(!saved)throw new InvalidOperationException("Could not save "+path);
            AssetDatabase.SaveAssets();AssetDatabase.Refresh();
            string outDir=Environment.GetEnvironmentVariable("OSSUARY_PROOF");
            if(!string.IsNullOrEmpty(outDir)){
                System.IO.Directory.CreateDirectory(outDir);System.IO.File.WriteAllLines(System.IO.Path.Combine(outDir,"Rotwellen-Quellen.txt"),
                    AssetDatabase.GetDependencies(path,true).OrderBy(n=>n,StringComparer.Ordinal));
            }
            Debug.Log("Klippenburg authored. "+root.GetComponentsInChildren<MeshRenderer>().Length+" renderers. "+path);
        } finally {current=null;Object.DestroyImmediate(root);batches.Clear();}
    }
}
