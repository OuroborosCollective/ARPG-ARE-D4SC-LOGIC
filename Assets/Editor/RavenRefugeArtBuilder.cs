#if UNITY_EDITOR
using UnityEditor;
namespace AreArpg.EditorTools
{
    [InitializeOnLoad]
    public static class RavenRefugeArtBuilder
    {
        static RavenRefugeArtBuilder(){ EditorApplication.delayCall += () => BuildIfAvailable(); }
        [MenuItem("Ashen Crypt/Build private Raven refuge")]
        public static void BuildMenu(){ BuildIfAvailable(); }
        private static void PrepareFilmIfAvailable()
        {
            // The owned film masters travel with private art, never via a public source checkout.
            const string source="Assets/PrivateArt/RavenFilmSource~/";
            const string editor="FilmEditor/Linux/Raven.webm";
            const string player="Assets/StreamingAssets/AshenFilms/Raven.mp4";
            if(!System.IO.File.Exists(source+"Raven.mp4")||!System.IO.File.Exists(source+"Raven.webm"))return;
            bool changed=false;
            void CopyMissing(string input,string output)
            {
                if(System.IO.File.Exists(output))return;
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(output));
                System.IO.File.Copy(source+input,output,false);changed=true;
            }
            CopyMissing("Raven.webm",editor);CopyMissing("Raven.mp4",player);
            if(changed)AssetDatabase.Refresh();
        }
        public static bool BuildIfAvailable()
        {
            PrepareFilmIfAvailable();
            const string src="Assets/PrivateArt/HIVEMIND/ModularDungeon/Art/Prefabs/";
            const string outDir="Assets/PrivateArt/Resources/ARE/Raben";
            const string path=outDir+"/RavenRefugeRoom.prefab";
            if(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(path)!=null)return true;
            foreach(string asset in new[]{"SM_FloorHall","SM_CorridorWall_01","SM_ArchDoorWay_01","SM_OrnamentPanel_01","SM_CandleFat_01"})
                if(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(src+asset+".prefab")==null)return false;
            var root=new UnityEngine.GameObject("RavenRefugeRoom_Art");
            UnityEngine.Transform Part(string asset,string name,UnityEngine.Vector3 targetSize,UnityEngine.Vector3 targetCenter,float yaw)
            {
             var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(src+asset+".prefab");
             if(prefab==null)throw new System.Exception("Missing "+asset);
             var holder=new UnityEngine.GameObject(name).transform;holder.SetParent(root.transform,false);
             var child=(UnityEngine.GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab,holder);
             UnityEditor.PrefabUtility.UnpackPrefabInstance(child,UnityEditor.PrefabUnpackMode.Completely,UnityEditor.InteractionMode.AutomatedAction);
             foreach(var c in child.GetComponentsInChildren<UnityEngine.Collider>(true))UnityEngine.Object.DestroyImmediate(c);
             foreach(var ps in child.GetComponentsInChildren<UnityEngine.ParticleSystem>(true)){if(ps.GetComponentsInChildren<UnityEngine.MeshRenderer>(true).Length!=0)throw new System.Exception("Particle object also holds authored mesh");UnityEngine.Object.DestroyImmediate(ps.gameObject);}
             foreach(var lod in child.GetComponentsInChildren<UnityEngine.LODGroup>(true)){
              var levels=lod.GetLODs();var keep=new System.Collections.Generic.HashSet<UnityEngine.Renderer>(levels[0].renderers);
              foreach(var l in levels)foreach(var r in l.renderers)if(r!=null&&!keep.Contains(r)){var mf=r.GetComponent<UnityEngine.MeshFilter>();UnityEngine.Object.DestroyImmediate(r);if(mf!=null)UnityEngine.Object.DestroyImmediate(mf);}
              UnityEngine.Object.DestroyImmediate(lod);
             }
             var rs=child.GetComponentsInChildren<UnityEngine.MeshRenderer>(true);if(rs.Length==0)throw new System.Exception("Missing renderers "+asset);
             foreach(var r in rs)foreach(var m in r.sharedMaterials)if(m==null||m.shader==null||!m.shader.isSupported||m.shader.name=="Hidden/InternalErrorShader")throw new System.Exception("Invalid source material "+asset);
             var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);
             bool rotate=UnityEngine.Mathf.Abs(yaw)%180>45;
             var localSize=rotate?new UnityEngine.Vector3(targetSize.z,targetSize.y,targetSize.x):targetSize;
             holder.localScale=new UnityEngine.Vector3(localSize.x>0&&b.size.x>.001f?localSize.x/b.size.x:1f,localSize.y>0&&b.size.y>.001f?localSize.y/b.size.y:1f,localSize.z>0&&b.size.z>.001f?localSize.z/b.size.z:1f);
             holder.localRotation=UnityEngine.Quaternion.Euler(0,yaw,0);
             b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);
             holder.localPosition+=targetCenter-b.center;
             long tris=0;foreach(var f in child.GetComponentsInChildren<UnityEngine.MeshFilter>(true))if(f.sharedMesh!=null)for(int i=0;i<f.sharedMesh.subMeshCount;i++)tris+=(long)f.sharedMesh.GetIndexCount(i)/3;
             UnityEngine.Debug.Log("RAVEN_ROOM_PART "+name+" tris="+tris+" bounds="+rs[0].bounds);
             return holder;
            }
            try{
             Part("SM_FloorHall","Raben_Kammer_Boden",new UnityEngine.Vector3(8f,0f,9.5f),new UnityEngine.Vector3(0,0,0),0);
             Part("SM_CorridorWall_01","Raben_Kammer_Westwand",new UnityEngine.Vector3(.30f,3.35f,9.8f),new UnityEngine.Vector3(-4.15f,1.675f,0),0);
             Part("SM_CorridorWall_01","Raben_Kammer_Ostwand",new UnityEngine.Vector3(.30f,3.35f,9.8f),new UnityEngine.Vector3(4.15f,1.675f,0),180);
             Part("SM_CorridorWall_01","Raben_Kammer_Nordwand",new UnityEngine.Vector3(8.3f,3.35f,.30f),new UnityEngine.Vector3(0,1.675f,4.90f),90);
             Part("SM_CorridorWall_01","Raben_Kammer_Suedwand_West",new UnityEngine.Vector3(1.70f,3.35f,.30f),new UnityEngine.Vector3(-3.15f,1.675f,-4.90f),-90);
             Part("SM_CorridorWall_01","Raben_Kammer_Suedwand_Ost",new UnityEngine.Vector3(4.70f,3.35f,.30f),new UnityEngine.Vector3(1.65f,1.675f,-4.90f),-90);
             Part("SM_ArchDoorWay_01","Raben_Kammer_Eingang",new UnityEngine.Vector3(1.85f,3.35f,.38f),new UnityEngine.Vector3(-1.5f,1.675f,-4.90f),90);
             Part("SM_OrnamentPanel_01","Raben_Kammer_Nordornament",new UnityEngine.Vector3(2.2f,.85f,.18f),new UnityEngine.Vector3(0,1.85f,4.62f),180);
             Part("SM_CandleFat_01","Raben_Kammer_Licht_West",new UnityEngine.Vector3(.20f,.30f,.20f),new UnityEngine.Vector3(-3.67f,.15f,4.1f),0);
             Part("SM_CandleFat_01","Raben_Kammer_Licht_Ost",new UnityEngine.Vector3(.20f,.30f,.20f),new UnityEngine.Vector3(3.67f,.15f,4.1f),0);
             foreach(var c in root.GetComponentsInChildren<UnityEngine.Component>(true))if(c==null||!(c is UnityEngine.Transform||c is UnityEngine.MeshFilter||c is UnityEngine.MeshRenderer||c is UnityEngine.SkinnedMeshRenderer||c is UnityEngine.Animator||c is UnityEngine.LODGroup))throw new System.Exception("Room contains non-passive component");
             System.IO.Directory.CreateDirectory(outDir);UnityEditor.AssetDatabase.Refresh();
             var saved=UnityEditor.PrefabUtility.SaveAsPrefabAsset(root,path);
             if(saved==null)throw new System.Exception("Refuge art not saved");UnityEditor.AssetDatabase.SaveAssets();
             var rr=root.GetComponentsInChildren<UnityEngine.MeshRenderer>(true);var final=rr[0].bounds;foreach(var r in rr)final.Encapsulate(r.bounds);
             long sum=0;foreach(var f in root.GetComponentsInChildren<UnityEngine.MeshFilter>(true))if(f.sharedMesh!=null)for(int i=0;i<f.sharedMesh.subMeshCount;i++)sum+=(long)f.sharedMesh.GetIndexCount(i)/3;
             UnityEngine.Debug.Log("RAVEN_ROOM_BAKE "+UnityEditor.AssetDatabase.AssetPathToGUID(path)+" triangles="+sum+" renderers="+rr.Length+" bounds="+final+" colliders=0 scripts=0");
            return true;
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
    }
}
#endif
