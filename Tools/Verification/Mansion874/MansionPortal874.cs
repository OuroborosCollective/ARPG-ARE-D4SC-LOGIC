#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using AreArpg.Core;
using AreArpg.TestFixtures;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AreArpg.UnityClient
{
    // Private Pallisade candidate. The original additive scene owns this view.
    // The existing entrance, boards, inside rooms and interaction remain untouched.
    internal sealed class MansionPortal874 : MonoBehaviour
    {
        const string Art = "Assets/PrivateArt/HIVEMIND/HauntedMansion/URP/Art/Meshes/Assets/Doors/Materials/";
        const string Digest = "2a5f802f3ab6de8a17fbff7b183b03264858eb179d5cb5c39a3f530cee925948";
        readonly MeshRenderer[] renderers = new MeshRenderer[3];
        readonly Mesh[] meshes = new Mesh[3];

        internal static MansionPortal874 Load(Scene scene)
        {
            var data = Resources.Load<TextAsset>("QA874/Portal");
            if (!data) throw new InvalidDataException("Missing V6 portal");
            byte[] bytes = data.bytes;
            using (var h = SHA256.Create())
                if (BitConverter.ToString(h.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant() != Digest)
                    throw new InvalidDataException("V6 portal digest");
            var root = new GameObject("Mansion_Suedportal874");
            root.SetActive(false);
            SceneManager.MoveGameObjectToScene(root, scene);
            try
            {
                var portal = root.AddComponent<MansionPortal874>();
                portal.Read(bytes);
                return portal;
            }
            catch { Destroy(root); throw; }
        }

        void Read(byte[] data)
        {
            using (var r = new BinaryReader(new MemoryStream(data)))
            {
                if (new string(r.ReadChars(4)) != "V6UV") throw new InvalidDataException("V6 format");
                for (int i = 0; i < 3; i++)
                {
                    int count = r.ReadInt32() * 3;
                    if (count != (i == 2 ? 5043 : 10314)) throw new InvalidDataException("V6 triangle count");
                    var vertices = new Vector3[count];
                    var normals = new Vector3[count];
                    var uv = new Vector2[count];
                    for (int j = 0; j < count; j++)
                    {
                        vertices[j] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        normals[j] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        uv[j] = new Vector2(r.ReadSingle(), r.ReadSingle());
                    }
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(Art + (i == 2 ? "MI_DoorStep02" : "MI_Door") + ".mat");
                    if (!mat || !mat.shader || !mat.shader.isSupported) throw new InvalidDataException("V6 material");
                    var mesh = meshes[i] = new Mesh { name = "874-" + i, vertices = vertices, normals = normals,
                        uv = uv, triangles = Enumerable.Range(0, count).ToArray() };
                    mesh.RecalculateBounds();
                    mesh.RecalculateTangents();
                    var part = new GameObject(mesh.name);
                    part.transform.SetParent(transform, false);
                    part.AddComponent<MeshFilter>().sharedMesh = mesh;
                    renderers[i] = part.AddComponent<MeshRenderer>();
                    renderers[i].sharedMaterial = mat;
                }
                if (r.BaseStream.Position != data.Length) throw new InvalidDataException("V6 trailing data");
            }
        }

        internal void Present(ResourceLandExpedition land, Vector3 hero)
        {
            long x = land.Xmm + OpenWorldPilotProjection.WildwoodOffsetXmm;
            long z = land.Zmm + OpenWorldPilotProjection.WildwoodOffsetZmm;
            bool show = MansionDoorProjection874.ShowClosed(land.InMansion, x, z,
                Mathf.RoundToInt(hero.x * 1000f), Mathf.RoundToInt(hero.z * 1000f));
            renderers[0].enabled = renderers[1].enabled = show;
            if (!gameObject.activeSelf) gameObject.SetActive(true);
        }

        void OnDestroy()
        {
            foreach (var mesh in meshes) if (mesh) Destroy(mesh);
        }
    }
}
#endif
