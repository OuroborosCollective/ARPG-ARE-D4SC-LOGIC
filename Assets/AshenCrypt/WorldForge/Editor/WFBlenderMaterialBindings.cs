using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using UnityEditor;
using UnityEngine;

namespace AshenCrypt.WorldForge.EditorTools
{
    // FBX keeps scene, skin and animation. The worker's companion glTF identifies the
    // PBR textures which Unity's FBX material importer can leave unbound.
    internal static class WFBlenderMaterialBindings
    {
        [DataContract] sealed class Document
        {
            [DataMember] public Surface[] materials;
            [DataMember] public TextureSource[] textures;
            [DataMember] public ImageSource[] images;
            [DataMember] public Sampler[] samplers;
        }
        [DataContract] sealed class Surface
        {
            [DataMember] public string name;
            [DataMember] public bool doubleSided;
            [DataMember] public Pbr pbrMetallicRoughness;
            [DataMember] public Slot normalTexture;
        }
        [DataContract] sealed class Pbr
        {
            [DataMember] public Slot baseColorTexture, metallicRoughnessTexture;
            [DataMember] public float[] baseColorFactor;
            [DataMember] public float? metallicFactor, roughnessFactor;
        }
        [DataContract] sealed class Slot
        {
            [DataMember(IsRequired = true)] public int index;
            [DataMember] public int texCoord;
            [DataMember] public float? scale;
            [DataMember] public TransformExtensions extensions;
        }
        [DataContract] sealed class TransformExtensions { [DataMember] public object KHR_texture_transform; }
        [DataContract] sealed class TextureSource
        {
            [DataMember(IsRequired = true)] public int source;
            [DataMember] public int? sampler;
        }
        [DataContract] sealed class ImageSource { [DataMember] public string uri; }
        [DataContract] sealed class Sampler { [DataMember] public int? wrapS, wrapT, minFilter, magFilter; }

        internal static void Apply(GameObject model, ModelImporter importer, string folder, Func<string, byte[]> read)
        {
            Document doc;
            using (var stream = new MemoryStream(read("model.gltf"), false))
                doc = (Document)new DataContractJsonSerializer(typeof(Document)).ReadObject(stream);
            if (doc.materials == null) return;
            var surfaces = doc.materials.Select((value, index) => (value, index)).Where(x =>
                x.value.pbrMetallicRoughness?.baseColorTexture != null || x.value.normalTexture != null ||
                x.value.pbrMetallicRoughness?.metallicRoughnessTexture != null).ToArray();
            if (surfaces.Length == 0) return;

            var sourceMaterials = model.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials)
                .Where(m => m).Distinct().ToDictionary(m => m.name, StringComparer.Ordinal);
            var remaps = importer.GetExternalObjectMap();
            var pending = new List<KeyValuePair<AssetImporter.SourceAssetIdentifier, Material>>();
            string target = folder + "/Pbr";
            bool created = !AssetDatabase.IsValidFolder(target);
            WFBlenderIntake.EnsureFolder(folder, "Pbr");
            try
            {
                foreach (var (surface, index) in surfaces)
                {
                    var key = new AssetImporter.SourceAssetIdentifier(typeof(Material), surface.name);
                    string path = target + "/Material-" + index + ".mat";
                    var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (remaps.TryGetValue(key, out var existing) && existing && existing != material)
                        throw new InvalidDataException("Ein bestehendes FBX-Material wurde manuell zugeordnet: " + surface.name);
                    var original = existing as Material;
                    if (!original && !sourceMaterials.TryGetValue(surface.name, out original))
                        throw new InvalidDataException("Das FBX hat kein passendes Material: " + surface.name);
                    if (File.Exists(path) && (!material || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0))
                        throw new InvalidDataException("Ungültiges privates Material: " + path);
                    var pbr = surface.pbrMetallicRoughness;
                    Texture2D albedo = ReadTexture(doc, pbr?.baseColorTexture, "Albedo", read, target);
                    Texture2D normal = ReadTexture(doc, surface.normalTexture, "Normal", read, target);
                    Texture2D metal = ReadTexture(doc, pbr?.metallicRoughnessTexture, "MetalSmooth", read, target,
                        pbr?.metallicFactor ?? 1f, pbr?.roughnessFactor ?? 1f);
                    if (!material)
                    {
                        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                        if (!shader) throw new InvalidDataException("Kein kompatibler PBR-Shader gefunden.");
                        material = new Material(original) { name = surface.name, shader = shader };
                        bool urp = material.HasProperty("_BaseMap");
                        if (albedo)
                        {
                            material.SetTexture(urp ? "_BaseMap" : "_MainTex", albedo);
                            var f = pbr.baseColorFactor;
                            var tint = f == null ? Color.white : new Color(f[0], f[1], f[2], f[3]);
                            material.SetColor(urp ? "_BaseColor" : "_Color", tint.gamma);
                        }
                        if (normal)
                        {
                            material.SetTexture("_BumpMap", normal);
                            material.SetFloat("_BumpScale", surface.normalTexture.scale ?? 1f);
                            material.EnableKeyword("_NORMALMAP");
                        }
                        material.SetFloat("_Metallic", metal ? 1f : pbr?.metallicFactor ?? 1f);
                        material.SetFloat(urp ? "_Smoothness" : "_Glossiness", metal ? 1f : 1f - (pbr?.roughnessFactor ?? 1f));
                        if (metal)
                        {
                            material.SetTexture("_MetallicGlossMap", metal);
                            material.EnableKeyword(urp ? "_METALLICSPECGLOSSMAP" : "_METALLICGLOSSMAP");
                            if (material.HasProperty("_GlossMapScale")) material.SetFloat("_GlossMapScale", 1f);
                        }
                        if (surface.doubleSided && material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);
                        AssetDatabase.CreateAsset(material, path);
                    }
                    if (!existing) pending.Add(new KeyValuePair<AssetImporter.SourceAssetIdentifier, Material>(key, material));
                }
                foreach (var pair in pending) importer.AddRemap(pair.Key, pair.Value);
                if (pending.Count != 0) importer.SaveAndReimport();
            }
            catch
            {
                foreach (var pair in pending) importer.RemoveRemap(pair.Key);
                if (created) AssetDatabase.DeleteAsset(target);
                throw;
            }
        }

        static Texture2D ReadTexture(Document doc, Slot slot, string usage, Func<string, byte[]> read, string target,
            float metallic = 1f, float roughness = 1f)
        {
            if (slot == null) return null;
            if (slot.texCoord != 0 || slot.extensions?.KHR_texture_transform != null)
                throw new InvalidDataException("Die PBR-Textur benötigt UV0 ohne zusätzlichen Texturtransform.");
            var texture = doc.textures[slot.index];
            string uri = Uri.UnescapeDataString(doc.images[texture.source].uri);
            string ext = Path.GetExtension(uri).ToLowerInvariant();
            if (ext != ".png" && ext != ".jpg" && ext != ".jpeg")
                throw new InvalidDataException("Nicht unterstütztes PBR-Bildformat: " + ext);
            var bytes = read(uri);
            string suffix = "";
            if (usage == "MetalSmooth")
            {
                bytes = MetallicSmoothnessPng(bytes, metallic, roughness);
                ext = ".png";
                suffix = "-" + BitConverter.SingleToInt32Bits(metallic).ToString("x8") +
                    "-" + BitConverter.SingleToInt32Bits(roughness).ToString("x8");
            }
            string path = target + "/" + usage + "-" + slot.index + suffix + ext;
            if (File.Exists(path))
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0 || !File.ReadAllBytes(path).SequenceEqual(bytes))
                    throw new InvalidDataException("Die private Materialtextur wurde verändert: " + path);
            }
            else
            {
                using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    file.Write(bytes, 0, bytes.Length);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!ti) throw new InvalidDataException("Unity konnte die Materialtextur nicht importieren: " + uri);
            var sampler = texture.sampler.HasValue ? doc.samplers[texture.sampler.Value] : null;
            var type = usage == "Normal" ? TextureImporterType.NormalMap : TextureImporterType.Default;
            bool srgb = usage == "Albedo", mip = sampler?.minFilter != 9728 && sampler?.minFilter != 9729;
            var filter = sampler?.magFilter == 9728 ? FilterMode.Point : sampler?.minFilter == 9987 ?
                FilterMode.Trilinear : FilterMode.Bilinear;
            var u = Wrap(sampler?.wrapS);
            var v = Wrap(sampler?.wrapT);
            if (ti.textureType != type || ti.sRGBTexture != srgb || ti.mipmapEnabled != mip ||
                ti.filterMode != filter || ti.wrapModeU != u || ti.wrapModeV != v)
            {
                ti.textureType = type;
                ti.sRGBTexture = srgb;
                ti.mipmapEnabled = mip;
                ti.filterMode = filter;
                ti.wrapModeU = u;
                ti.wrapModeV = v;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static TextureWrapMode Wrap(int? mode) => mode == 33071 ? TextureWrapMode.Clamp :
            mode == 33648 ? TextureWrapMode.Mirror : TextureWrapMode.Repeat;

        internal static byte[] MetallicSmoothnessPng(byte[] input, float metallic, float roughness)
        {
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            try
            {
                if (!ImageConversion.LoadImage(image, input)) throw new InvalidDataException("Ungültige PBR-Kanaltextur.");
                var pixels = image.GetPixels32();
                for (int i = 0; i < pixels.Length; i++)
                {
                    var p = pixels[i];
                    pixels[i] = new Color32((byte)Mathf.RoundToInt(p.b * metallic), 0, 0,
                        (byte)Mathf.RoundToInt(255f - p.g * roughness));
                }
                // LoadImage may choose RGB24 for opaque input. The Unity smoothness channel must be RGBA.
                if (!image.Reinitialize(image.width, image.height, TextureFormat.RGBA32, false))
                    throw new InvalidDataException("Rauheitskanal konnte nicht angelegt werden.");
                image.SetPixels32(pixels);
                image.Apply();
                return ImageConversion.EncodeToPNG(image);
            }
            finally { UnityEngine.Object.DestroyImmediate(image); }
        }
    }
}
