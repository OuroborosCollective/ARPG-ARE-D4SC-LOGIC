using System;
using System.Linq;
using AreArpg.Core;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class OssuaryAuthoring
{
    const string Ravenhold = "Assets/PrivateArt/Ravenhold/Festung/Modelle/";
    const string Crownfall = "Assets/PrivateArt/Crownfall/Architecture/";

    // Keep references to the imported meshes and their material slots. Vendor colliders
    // and scripts must never migrate into the visual-only regional prefab.
    static void ChapelStone(string file, Vector3 position, Vector3 size, float yaw = 0)
    {
        var source = PrefabUtility.LoadPrefabContents(file + ".prefab");
        var pivot = new GameObject(source.name).transform;
        pivot.SetParent(active, false);
        Bounds bounds;
        try {
            var filter = source.GetComponent<MeshFilter>();
            var renderer = source.GetComponent<MeshRenderer>();
            if (!filter || !filter.sharedMesh || !renderer || renderer.sharedMaterials.Any(m => !m))
                throw new InvalidOperationException("Unvollständige Modellbindung: " + file);
            var model = new GameObject(source.name);
            model.transform.SetParent(pivot, false);
            model.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            model.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            bounds = filter.sharedMesh.bounds;
            model.transform.localPosition = -new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        } finally { PrefabUtility.UnloadPrefabContents(source); }
        pivot.localScale = new Vector3(size.x / bounds.size.x, size.y / bounds.size.y, size.z / bounds.size.z);
        pivot.localRotation = Quaternion.Euler(0, yaw, 0);
        pivot.localPosition = position;
    }

    static void ChapelPavement()
    {
        const string meshPath = Wings + "Gezeitenpflaster.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (!mesh) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, meshPath); }
        var vertices = new Vector3[8];
        void Slab(int i, float west, float east, float south, float north)
        {
            vertices[i] = V(west, .021f, south); vertices[i+1] = V(west, .021f, north);
            vertices[i+2] = V(east, .021f, north); vertices[i+3] = V(east, .021f, south);
        }
        Slab(0, RegionalCourt.ChapelDoorWest, RegionalCourt.ChapelDoorEast, 2, RegionalCourt.ChapelSouth);
        Slab(4, RegionalCourt.ChapelWest, RegionalCourt.ChapelEast, RegionalCourt.ChapelSouth, RegionalCourt.ChapelNorth);
        mesh.Clear();
        mesh.vertices = vertices;
        mesh.uv = vertices.Select(p => new Vector2(p.x / 3.8f, p.z / 3.8f)).ToArray();
        mesh.triangles = new[] {0,1,2,0,2,3,4,5,6,4,6,7};
        mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        var floor = new GameObject("Nasses Prozessionspflaster");
        floor.transform.SetParent(active, false);
        floor.AddComponent<MeshFilter>().sharedMesh = mesh;
        floor.AddComponent<MeshRenderer>().sharedMaterial = WingMat(3);
    }

    static void ChancelStep(string name, Vector3 center, Vector3 size)
    {
        // These shelves continue the visible floor underneath the masonry outside the
        // walkable boundary. Reuse the game's textured stone mesh for their exposed risers.
        var block = AssetDatabase.LoadAssetAtPath<GameObject>(Visuals+"DungeonFloor.prefab");
        if (!block) throw new InvalidOperationException("DungeonFloor fehlt.");
        var host = new GameObject(name).transform;
        host.SetParent(active,false);
        var slab = Object.Instantiate(block,host,false);
        foreach (var component in slab.GetComponentsInChildren<Component>(true))
            if (!(component is Transform || component is MeshFilter || component is MeshRenderer))
                Object.DestroyImmediate(component);
        var bounds = BoundsOf(slab);
        slab.transform.position -= bounds.center;
        host.localScale = V(size.x/bounds.size.x,size.y/bounds.size.y,size.z/bounds.size.z);
        host.localPosition = center;
    }

    const string StatueDir = "Assets/PrivateArt/Gezeitenkapelle/";
    static Texture2D StatueMap(string key, bool normal, bool color)
    {
        string path = StatueDir + key + ".png";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (!importer) throw new InvalidOperationException(path);
        var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (importer.textureType != type || importer.sRGBTexture != color || importer.maxTextureSize != 1024) {
            importer.textureType = type;
            importer.sRGBTexture = color;
            importer.maxTextureSize = 1024;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material StatueMaterial(string part)
    {
        var path = StatueDir + part + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material) {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material,path);
        }
        material.SetTexture("_BaseMap", StatueMap(part+"_Base", false, true));
        material.SetTexture("_BumpMap", StatueMap(part+"_Normal", true, false));
        var mask = StatueMap(part+"_Mask", false, false);
        material.SetTexture("_MetallicGlossMap", mask);
        material.SetTexture("_OcclusionMap", mask);
        material.SetFloat("_Smoothness", .82f);
        material.EnableKeyword("_NORMALMAP");
        material.EnableKeyword("_METALLICSPECGLOSSMAP");
        material.EnableKeyword("_OCCLUSIONMAP");
        EditorUtility.SetDirty(material);
        return material;
    }

    static void ChapelIdol()
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(StatueDir+"Cthulhu.fbx");
        if (!fbx) throw new InvalidOperationException("Das private Cthulhu-LOD2 fehlt.");
        var pose = new GameObject("Kultbild von Cthulhu").transform;
        pose.SetParent(active, false);
        var statue = Object.Instantiate(fbx,pose,false);
        var sculpt = statue.GetComponentsInChildren<MeshRenderer>().Single();
        var mesh = sculpt.GetComponent<MeshFilter>().sharedMesh;
        if (mesh.subMeshCount != 2 || mesh.GetIndexCount(0) != 1988*3 || mesh.GetIndexCount(1) != 6350*3)
            throw new InvalidOperationException("Sockel und Figur entsprechen nicht dem freigegebenen LOD2.");
        sculpt.sharedMaterials = new[] {StatueMaterial("Plinth"), StatueMaterial("Figure")};
        var b = sculpt.bounds;
        statue.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
        pose.localScale = Vector3.one * (5.7f / b.size.y);
        pose.localRotation = Quaternion.Euler(0, 90f, 0);
        pose.localPosition = V(24,.49f,25.2f);
    }

    static void CaveShell()
    {
        var rock = AssetDatabase.LoadAssetAtPath<GameObject>(StatueDir+"RockWall.fbx");
        if (!rock) throw new InvalidOperationException("Das private Höhlen-LOD2 fehlt.");
        var path = StatueDir + "Felshaut.mat";
        var stone = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!stone) {
            stone = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(stone,path);
        }
        stone.SetTexture("_BaseMap", StatueMap("Rock_Base",false,true));
        stone.SetTexture("_BumpMap", StatueMap("Rock_Normal",true,false));
        stone.SetColor("_BaseColor", new Color(.8f,.8f,.8f,1));
        stone.SetFloat("_Metallic",0);
        stone.SetFloat("_Smoothness",.5f);
        stone.EnableKeyword("_NORMALMAP");
        EditorUtility.SetDirty(stone);
        // Keep authored FBX axis conversion, UVs and vertex normals for every outcrop.
        void Ledge(string name, Vector3 bottom, Vector3 size, float yaw)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(active,false);
            var piece = Object.Instantiate(rock,pivot,false);
            var renderer = piece.GetComponentInChildren<MeshRenderer>();
            renderer.sharedMaterial = stone;
            var world = renderer.bounds;
            piece.transform.position -= new Vector3(world.center.x,world.min.y,world.center.z);
            pivot.localScale = V(size.x/world.size.x,size.y/world.size.y,size.z/world.size.z);
            pivot.localRotation = Quaternion.Euler(0,yaw,0);
            pivot.localPosition = bottom;
        }
        Ledge("Nordklippe",V(22,-1.5f,37),V(23,21,15),11);
        Ledge("Östlicher Bruch",V(39,-1.5f,22),V(13,16,24),-8);
        Ledge("Fels über dem Chor",V(24,12.4f,24),V(24,7,17),-12);
        Ledge("Überhang am Westgang",V(12,7.6f,12),V(13,7,19),-14);
        Ledge("Gewachsene Schwelle",V(19,5.55f,4.7f),V(11,4.8f,8),8);
    }

    [MenuItem("Ashen Crypt/Umgebungen/Gezeitenkapelle im Schiefernest bauen")]
    public static void BuildTideChapel()
    {
        const string path = Visuals + "RegionWing7.prefab";
        var wing = PrefabUtility.LoadPrefabContents(path);
        try {
            var cave = wing.transform.Find("Schiefernest");
            if (!cave) throw new InvalidOperationException("Schiefernest fehlt");
            var previous = wing.transform.Find("Gezeitenkapelle");
            if (previous) Object.DestroyImmediate(previous.gameObject);
            // Only open the section of the old north rim that crosses the new passage.
            foreach (Transform child in cave) {
                if (child.name != "WoodlandRock" && child.name != "Kryptenfarn_01") continue;
                var renderers = child.GetComponentsInChildren<MeshRenderer>(true);
                if (renderers.Length == 0) continue;
                var b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                if (b.center.z > 1.8f && b.min.x < RegionalCourt.ChapelDoorEast && b.max.x > RegionalCourt.ChapelDoorWest)
                    child.gameObject.SetActive(false);
            }
            Group(wing.transform, "Gezeitenkapelle");
            ChapelPavement();
            CaveShell();
            ChapelStone(Ravenhold+"SM_FCK_Med_Wall_Archway_B_Tunnel_4m", V(18.5f,0,4.6f), V(7.5f,5.7f,4.7f));
            // An open nave preserves the low game camera's sightline from the doorway.
            for (int i=0; i<2; i++) {
                float z = 11 + i*8;
                ChapelStone(Ravenhold+"SM_FCK_Ruin_Med_Wall_8m_B", V(14.55f,0,z), V(8,3.8f+i, .8f), 90);
                ChapelStone(Ravenhold+"SM_FCK_Ruin_Med_Wall_8m_A", V(31.55f,0,z), V(8,4.6f-i,1), -90);
            }
            ChapelStone(Ravenhold+"SM_FCK_Ruin_Med_Wall_8m_A", V(26,0,6.45f), V(10,.72f,1));
            ChapelStone(Crownfall+"SM_S_NaveSecondFloorWallWindow", V(24,2.7f,27.7f), V(7.8f,8.7f,.7f));
            ChapelStone(Ravenhold+"SM_FCK_Med_Wall_4x2m", V(24,0,27.65f), V(8,2.8f,1));
            foreach (int side in new[]{-1,1}) {
                float x = 24+side*4.25f;
                ChapelStone(Ravenhold+"SM_FCK_Pillar_A_Base", V(x,0,27.4f), V(2,1.4f,2));
                ChapelStone(Ravenhold+"SM_FCK_Pillar_A_3m", V(x,1.35f,27.4f), V(1.25f,5.8f,1.25f));
                ChapelStone(Ravenhold+"SM_FCK_Pillar_A_Cap", V(x,7.1f,27.4f), V(1.8f,1.1f,1.8f));
                ChapelStone(Ravenhold+"SM_FCK_Med_Wall_Blind_Arch_BB", V(side<0?14.5f:31.5f,0,14.4f), V(4,4.7f,.85f), side*90);
                Put("Ordensbanner", side<0?14.9f:31.1f,2.1f,14.5f,1.4f,2.3f,.16f,side*90);
                ChapelStone(Ravenhold+"SM_FCK_Ruin_Med_Wall_8m_B", V(24+side*6.4f,0,24.3f), V(4.5f,4.4f,1), side*9);
                Put("Gargoyle",x,8.15f,27.1f,1.45f,1.45f,1.9f,180+side*21);
                Put("Votivkerzen",24+side*2.15f,.25f,23.6f,1.3f,.95f,.95f);
            }
            Put("Gebetsaltar",18.1f,.49f,24.8f,3.2f,1.45f,1.9f,12);
            ChancelStep("Fundament der Schwelle",V(18.5f,-.265f,4.48f),V(8.7f,.52f,5.75f));
            ChancelStep("Untere Chorstufe",V(23,.04f,25.9f),V(18.8f,.42f,5.8f));
            ChancelStep("Obere Chorstufe",V(23,.29f,26.35f),V(17.7f,.4f,5.3f));
            ChapelIdol();
            Put("Glutkorb",15.6f,0,6.1f,1.25f,1.65f,1.25f);
            Put("Grabmal_Bruch",14.05f,0,12,1.7f,2.2f,2.1f,38);
            Put("Kryptenfarn_01",31.7f,.02f,16.3f,1.4f,1.1f,1.4f,82);
            if (!PrefabUtility.SaveAsPrefabAsset(wing,path)) throw new InvalidOperationException(path);
            AssetDatabase.SaveAssets();
        } finally { PrefabUtility.UnloadPrefabContents(wing); }
    }
}
