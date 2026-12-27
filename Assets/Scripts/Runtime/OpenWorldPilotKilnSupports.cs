using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;

namespace AreArpg.UnityClient
{
    // Pilot-only visual supports fitted to two pinned original Dachhaus meshes.
    // No collision, walkability, Core state, or original asset is changed.
    internal static class OpenWorldPilotKilnSupports
    {
        const string Asset = "ARE/OpenWorldPilot/KilnSupports";
        const string Sha = "c6435a89a283a3f763b625cdf55b5f7a79b4052c7fdb3c7fe746a0d8c0e436f5";
        const string RootName = "ARE_Pilot_Kiln_FittedSupports";
        static readonly ulong[] SourceIds = { 4014336567941404358UL, 1966512459090599502UL };
        static readonly Vector3[] SourcePositions = { new Vector3(23f,1.282f,44f), new Vector3(-15f,1.4383f,48f) };
        static readonly Vector3[] SourceScales = { new Vector3(1.02f,1.1298571f,1.15f), new Vector3(1.02f,1.2056578f,1.15f) };
        static readonly float[] Yaw = { -5f,35f };
        static readonly int[] VertexCount = { 592*3,600*3 };

        internal static bool TryBind(Transform root)
        {
            if (root == null || root.Find(RootName) != null) return false;
            var original = root.Find("Art_EntryKilnWorld");
            var asset = Resources.Load<TextAsset>(Asset);
            if (original == null || asset == null) return false;
            var houses = new MeshRenderer[2];
            var stone = new Material[2];
            for (int i=0;i<2;i++)
            {
                int index=i;
                var matching=original.GetComponentsInChildren<MeshRenderer>().Where(r=>r.gameObject.name=="Dachhaus" &&
                    Vector3.Distance(root.InverseTransformPoint(r.transform.position),SourcePositions[index])<.01f &&
                    Quaternion.Angle(Quaternion.Inverse(root.rotation)*r.transform.rotation,Quaternion.Euler(0,Yaw[index],0))<.1f &&
                    Vector3.Distance(r.transform.lossyScale,SourceScales[index])<.01f).ToArray();
                if (matching.Length!=1) return false;
                houses[i]=matching[0];
                var filter=houses[i].GetComponent<MeshFilter>();
                if (filter==null || filter.sharedMesh==null || filter.sharedMesh.name!="Dachhaus") return false;
                stone[i]=houses[i].sharedMaterials.FirstOrDefault(m=>m!=null&&m.name.Contains("Limestone"));
                if (stone[i]==null || stone[i].shader==null || !stone[i].shader.isSupported) return false;
            }
            byte[] data=asset.bytes;
            using(var sha=SHA256.Create())
                if (BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant()!=Sha) return false;
            // Decode all records before attaching any objects, to make failure atomic.
            var vertices=new Vector3[2][];var uvs=new Vector2[2][];
            using(var reader=new BinaryReader(new MemoryStream(data)))
            {
                if(System.Text.Encoding.ASCII.GetString(reader.ReadBytes(4))!="OWKS"||reader.ReadInt32()!=1||reader.ReadInt32()!=2)return false;
                for(int i=0;i<2;i++)
                {
                    if(reader.ReadUInt64()!=SourceIds[i]||reader.ReadInt32()!=VertexCount[i])return false;
                    vertices[i]=new Vector3[VertexCount[i]];uvs[i]=new Vector2[VertexCount[i]];
                    for(int j=0;j<VertexCount[i];j++)
                    {
                        var v=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                        var uv=new Vector2(reader.ReadSingle(),reader.ReadSingle());
                        if(float.IsNaN(v.x)||float.IsNaN(v.y)||float.IsNaN(v.z)||float.IsInfinity(v.x)||float.IsInfinity(v.y)||float.IsInfinity(v.z)||
                           Mathf.Abs(v.x-SourcePositions[i].x)>5f||Mathf.Abs(v.z-SourcePositions[i].z)>5f||Mathf.Abs(v.y-SourcePositions[i].y)>2f)
                            return false;
                        vertices[i][j]=v;uvs[i][j]=uv;
                    }
                }
                if(reader.BaseStream.Position!=reader.BaseStream.Length)return false;
            }
            var owner=new GameObject(RootName);owner.transform.SetParent(root,false);
            for(int i=0;i<2;i++)
            {
                var go=new GameObject("Fitted limestone "+SourceIds[i]);go.transform.SetParent(owner.transform,false);
                var mesh=new Mesh{name=go.name};mesh.vertices=vertices[i];mesh.uv=uvs[i];mesh.triangles=Enumerable.Range(0,vertices[i].Length).ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=stone[i];
                renderer.shadowCastingMode=houses[i].shadowCastingMode;renderer.receiveShadows=houses[i].receiveShadows;
                go.AddComponent<WoodlandMeshOwner>().Mesh=mesh; // material borrowed, not owned
            }
            return true;
        }
    }
}
