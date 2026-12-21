using System;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AreArpg.EditorTools
{
    // Run after rebuilding EntryHero, in an isolated private art workspace. The fitted meshes
    // are derivatives of the purchased sources. They must never be copied into a public repo.
    public static class AdventurerGearBaker
    {
        internal const string BodyName = "AshenAdventurer_GameMesh";
        internal const string Folder = "Assets/PrivateArt/AshenAdventurer/";
        private const string Visuals = "Assets/Resources/ARE/Visuals/";

        [MenuItem("ARE ARPG/Art/Refit equipment to the Adventurer")]
        public static void Build()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "AdventurerHero.prefab");
            var entry = AssetDatabase.LoadAssetAtPath<GameObject>(Visuals + "EntryHero.prefab");
            if (!source || !entry) throw new InvalidOperationException("Rebuild the private Adventurer and EntryHero first.");
            var skin = entry.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
            var mesh = skin.sharedMesh;
            if (!mesh || mesh.name != BodyName || source.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single().sharedMesh != mesh
                || skin.sharedMaterials.Length != mesh.subMeshCount || !mesh.isReadable)
                throw new InvalidOperationException("Expected the configured, readable Adventurer mesh in EntryHero.");
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(AschenwachtGearBuilder.GuardHeadModel))
                throw new InvalidOperationException("Missing the original Glockenwacht measurement source.");

            AreArpg.Editor.FieldPauldronPrivateFitBaker.BakeAdventurer(entry);
            if (!AschenwachtGearBuilder.TryBuild()) throw new InvalidOperationException("Aschenwacht source art missing.");
            if (!NachtvesperBuilder.TryBuild()) throw new InvalidOperationException("Nachtvesper source art missing.");
            if (!HunterCantorBuilder.TryBuild()) throw new InvalidOperationException("Rotfaehrte or Russkantor source art missing.");
            ThreeOrderGearBuilder.Build();
            AssetDatabase.SaveAssets();
            Verify();
        }

        // Re-read the resources through the same prefab and Bone_* contract as MountBakedPrefab.
        // Matching joint names alone do not prove that the private armour was fitted to this body.
        public static void Verify()
        {
            var entry = AssetDatabase.LoadAssetAtPath<GameObject>(Visuals + "EntryHero.prefab");
            var actor = Object.Instantiate(entry);
            try
            {
                var animator = actor.GetComponentsInChildren<Animator>(true).Single(a => a.isHuman && a.avatar && a.avatar.isValid);
                var body = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
                var bones = body.bones;
                var bind = body.sharedMesh.bindposes;
                var fit = AssetDatabase.LoadAssetAtPath<RegionalBodyFit>(Visuals + "RegionalFit_EntryHero.asset");
                var shoulder = AssetDatabase.LoadAssetAtPath<FieldPauldronBodyFit>(Visuals + "FieldPauldronBodyFit.asset");
                if (!fit || !fit.Adventurer || !shoulder || fit.Original != body.sharedMesh || shoulder.Original != fit.Original ||
                    !fit.OriginalShoulder || fit.OriginalShoulder != shoulder.WithoutLeftCap || !fit.ShoulderWithoutHair ||
                    !fit.Uniform || !fit.HoodOnly || !fit.HoodedUniform || bind.Length != bones.Length)
                    throw new InvalidOperationException("Adventurer wardrobe is incomplete or bound to another hero.");
                var names = new List<string> { "A_Visierhelm", "A_Kuerass", "A_Schulterplatten", "A_Gliedpanzer" };
                foreach (var spec in new[] { NachtvesperBuilder.Spec, HunterCantorBuilder.Rotfaehrte, HunterCantorBuilder.Russkantor })
                    names.AddRange(spec.Pieces.Select(piece => piece.name));
                foreach (var set in ThreeOrderSet.All) names.AddRange(set.Pieces.Select(id => id.ToString()));
                foreach (var label in names)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Visuals + "Werkarsenal/" + label + ".prefab");
                    if (!prefab) throw new InvalidOperationException("Missing fitted gear " + label);
                    var part = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
                    var joints = part.bones;
                    var poses = part.sharedMesh.bindposes;
                    if (poses.Length == 0 || poses.Length != joints.Length)
                        throw new InvalidOperationException("Invalid bind pose count for " + label);
                    for (int i = 0; i < joints.Length; i++)
                    {
                        var name = joints[i] ? joints[i].name : "";
                        if (!name.StartsWith("Bone_", StringComparison.Ordinal) ||
                            !Enum.TryParse(name.Substring(5), out HumanBodyBones id))
                            throw new InvalidOperationException(label + " invalid joint " + name);
                        var target = animator.GetBoneTransform(id);
                        int j = target ? Array.IndexOf(bones, target) : -1;
                        if (j < 0 || !poses[i].Equals(bind[j]))
                            throw new InvalidOperationException(label + " uses a stale bind pose at " + name);
                    }
                }
                Debug.Log("ADVENTURER_GEAR_VERIFIED " + body.sharedMesh.name + " fitted=" + names.Count + " incl. quiver");
            }
            finally { Object.DestroyImmediate(actor); }
        }

        internal static bool IsHair(Material material) =>
            material && material.name.IndexOf("_Hair", StringComparison.OrdinalIgnoreCase) >= 0;

        internal static HashSet<int> HairVertices(SkinnedMeshRenderer skin)
        {
            var ids = new HashSet<int>();
            var materials = skin.sharedMaterials;
            for (int s = 0; s < materials.Length; s++)
                if (IsHair(materials[s])) ids.UnionWith(skin.sharedMesh.GetTriangles(s));
            if (ids.Count == 0) throw new InvalidOperationException("Expected a separate Adventurer hair material.");
            return ids;
        }
    }
}

namespace AreArpg.Editor
{
    using AreArpg.EditorTools;

    public static partial class FieldPauldronPrivateFitBaker
    {
        internal static void BakeAdventurer(GameObject prefab)
        {
            var instance = Object.Instantiate(prefab);
            try
            {
                var avatar = instance.GetComponentsInChildren<Animator>(true).Single(a => a.isHuman && a.avatar && a.avatar.isValid);
                var skin = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
                var mesh = skin.sharedMesh;
                var bind = mesh.bindposes;
                var bones = skin.bones;
                var vertices = mesh.vertices;
                if (mesh.name != AdventurerGearBaker.BodyName || bind.Length != bones.Length || mesh.boneWeights.Length != vertices.Length)
                    throw new InvalidOperationException("Invalid Adventurer skin or weights.");
                int Index(HumanBodyBones id)
                {
                    var joint = avatar.GetBoneTransform(id);
                    int index = joint ? Array.IndexOf(bones, joint) : -1;
                    if (index < 0) throw new InvalidOperationException("Missing Adventurer skin joint " + id);
                    return index;
                }
                Vector3 Joint(HumanBodyBones id) => bind[Index(id)].inverse.MultiplyPoint3x4(Vector3.zero);
                var left = Joint(HumanBodyBones.LeftUpperArm);
                var right = Joint(HumanBodyBones.RightUpperArm);
                var hips = Joint(HumanBodyBones.Hips);
                var up = (Joint(HumanBodyBones.Chest) - hips).normalized;
                var shoulder = (left + right) * .5f;
                var front = Vector3.Cross(right - left, up).normalized;
                var body = Quaternion.LookRotation(front, up);
                var toBody = Quaternion.Inverse(body);
                float unit = Vector3.Distance(left, Joint(HumanBodyBones.LeftLowerArm)) / .30f;
                if (!(unit > .4f && unit < 1.8f) || front.sqrMagnitude < .95f)
                    throw new InvalidOperationException("Expected a metric humanoid bind frame.");
                var materials = skin.sharedMaterials;
                var faces = mesh.triangles;
                var uniform = new HashSet<int>();
                var hair = new HashSet<int>();
                var cap = new HashSet<int>();
                var sleeve = new List<Vector3>();
                int at = 0;
                // Only shirt triangles may be hidden below the rigid shells. The original hero
                // has no detachable pauldron. Never strip skin, the belt or the lower sleeve.
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    int end = checked(at + (int)mesh.GetIndexCount(s));
                    bool scalp = AdventurerGearBaker.IsHair(materials[s]);
                    bool shirt = materials[s].name.IndexOf("Outfit_Shirt", StringComparison.OrdinalIgnoreCase) >= 0;
                    for (; at < end; at += 3)
                    {
                        if (scalp) hair.Add(at);
                        if (!shirt) continue;
                        var center = (vertices[faces[at]] + vertices[faces[at + 1]] + vertices[faces[at + 2]]) / 3f;
                        var torso = toBody * (center - shoulder) / unit;
                        if (Mathf.Abs(torso.x) < .145f && torso.y > -.225f && torso.y < -.035f)
                            uniform.Add(at);
                        var local = toBody * (center - left) / unit;
                        if (local.x < -.115f || local.x > .035f || Mathf.Abs(local.z) > .16f || Mathf.Abs(local.y) > .14f) continue;
                        sleeve.Add(local);
                        // Only trim the narrow strip below the centre of the shell. Its open front
                        // and the edge at the collar must still show fabric during a strike.
                        if (local.x > -.070f && local.x < -.038f && local.y > .03f && Mathf.Abs(local.z) < .017f)
                            cap.Add(at);
                    }
                }
                if (hair.Count == 0 || uniform.Count == 0 || sleeve.Count == 0 || cap.Count == 0 || at != faces.Length)
                    throw new InvalidOperationException($"Adventurer clothing not identified: hair={hair.Count} torso={uniform.Count} sleeve={sleeve.Count} cap={cap.Count}.");
                var envelope = new Bounds(sleeve[0], Vector3.zero);
                foreach (var point in sleeve) envelope.Encapsulate(point);
                var capCentre = new Vector3(envelope.center.x, envelope.max.y * .50f, envelope.center.z);
                var field = Profile<FieldPauldronBodyFit>(FitPath);
                field.Original = mesh;
                field.WithoutLeftCap = Mask(mesh, cap, "LeftSleeve");
                field.CapCenterInUpperArm = bind[Index(HumanBodyBones.LeftUpperArm)].MultiplyPoint3x4(left + body * (capCentre * unit));
                field.CapWidthDepthInSkin = unit * new Vector2(Mathf.Max(.17f, envelope.size.x + .042f), Mathf.Max(.16f, envelope.size.z + .022f));
                var fit = Profile<RegionalBodyFit>("Assets/Resources/ARE/Visuals/RegionalFit_EntryHero.asset");
                fit.Adventurer = true;
                fit.Original = mesh;
                fit.Uniform = Mask(mesh, uniform, "Uniform");
                fit.HoodOnly = Mask(mesh, hair, "Hood");
                fit.OriginalShoulder = field.WithoutLeftCap;
                fit.ShoulderWithoutHair = Mask(mesh, new HashSet<int>(hair.Concat(cap)), "SleeveHood");
                fit.HoodedUniform = Mask(mesh, new HashSet<int>(hair.Concat(uniform)), "UniformHood");
                MeasureRegionalFit(avatar, skin, mesh, faces, hair, fit);
                CalibrateHands(prefab, fit, false, true);
                CalibrateHands(prefab, fit, true, true);
                EditorUtility.SetDirty(field);
                EditorUtility.SetDirty(fit);
                AssetDatabase.SaveAssets();
                Debug.Log($"ADVENTURER_OUTFIT hair={hair.Count} torso={uniform.Count} sleeve={cap.Count} upperArm={field.CapCenterInUpperArm} dimensions={field.CapWidthDepthInSkin}");
            }
            finally { Object.DestroyImmediate(instance); }
        }

        private static T Profile<T>(string path) where T : ScriptableObject
        {
            var data = AssetDatabase.LoadAssetAtPath<T>(path);
            if (data) return data;
            data = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(data, path);
            return data;
        }

        // Keep the material order, skin weights, blend shapes and topology of every uncovered submesh.
        private static Mesh Mask(Mesh mesh, HashSet<int> excluded, string variant)
        {
            var copy = Object.Instantiate(mesh);
            try
            {
                int at = 0;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var src = mesh.GetTriangles(s);
                    var kept = new List<int>(src.Length);
                    for (int i = 0; i < src.Length; i += 3, at += 3)
                        if (!excluded.Contains(at)) { kept.Add(src[i]); kept.Add(src[i + 1]); kept.Add(src[i + 2]); }
                    if (kept.Count != src.Length) copy.SetTriangles(kept, s, false);
                }
                string path = AdventurerGearBaker.Folder + variant + ".asset";
                copy.name = "AshenAdventurer_" + variant;
                var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (!saved) { saved = Object.Instantiate(copy); saved.name = copy.name; AssetDatabase.CreateAsset(saved, path); }
                else EditorUtility.CopySerialized(copy, saved);
                SetReadable(saved, false);
                EditorUtility.SetDirty(saved);
                return saved;
            }
            finally { Object.DestroyImmediate(copy); }
        }
    }
}
