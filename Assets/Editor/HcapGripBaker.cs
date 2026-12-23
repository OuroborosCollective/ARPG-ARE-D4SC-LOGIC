using System;
using System.Collections.Generic;
using System.IO;
using AreArpg.UnityClient;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hcap.Editor
{
    // Private authoring inputs and output stay outside Git. Explicit rotations only,
    // with an additional track for dodges. No captured translations or actor scale.
    public static class HcapGripBaker
    {
        const string Input = "Assets/PrivateArt/HcapAuthoring/";
        const string Output = "Assets/Resources/ARE/Hcap/Adventurer";
        static HumanBodyBones[] Bones => HcapGripClip.Bones;

        static bool IsDodge(string key) => key.StartsWith("armor_", StringComparison.Ordinal)
            || key.StartsWith("dodge_", StringComparison.Ordinal);

        static IEnumerable<string> Keys()
        {
            foreach (var grip in new[] { "one_handed", "two_handed", "shield", "polearm", "catalyst", "bow", "unarmed" })
                foreach (var action in new[] { "idle", "walk", "run", "block_start", "block_hold", "block_hit" })
                    yield return grip + "__" + action;
            foreach (var load in new[] { "light", "medium", "heavy", "overloaded" })
            {
                yield return "armor_" + load + "__dodge_forward";
                yield return "armor_" + load + "__backstep";
            }
            yield return "dodge_left";
            yield return "dodge_right";
            yield return "dodge_back";
        }

        // Sample the authored transform curves explicitly. Sampling a generic clip on a
        // humanoid Animator can leave all its mapped bones at the bind pose in preview scenes.
        private sealed class RotationTrack
        {
            readonly Transform joint;
            readonly AnimationCurve[] axes = new AnimationCurve[4];

            public RotationTrack(AnimationClip clip, Transform rig, string path)
            {
                joint = rig.Find(path);
                if (!joint) throw new InvalidDataException(path);
                for (int a = 0; a < 4; a++)
                {
                    var binding = EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation." + "xyzw"[a]);
                    axes[a] = AnimationUtility.GetEditorCurve(clip, binding) ?? throw new InvalidDataException(path);
                }
            }

            public void Sample(float t)
            {
                joint.localRotation = new Quaternion(axes[0].Evaluate(t), axes[1].Evaluate(t),
                    axes[2].Evaluate(t), axes[3].Evaluate(t)).normalized;
            }
        }

        [MenuItem("ARE ARPG/Animation/Bake Adventurer grip clips")]
        public static void Bake()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                Animator Rig(string name)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/ARE/Visuals/" + name + ".prefab");
                    if (!prefab) throw new FileNotFoundException(name);
                    var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    var rig = root.GetComponentInChildren<Animator>(true);
                    if (!rig || !rig.isHuman || !rig.avatar.isValid) throw new InvalidDataException(name);
                    rig.enabled = false;
                    return rig;
                }
                var source = Rig("Hero");
                var target = Rig("EntryHero");
                if (!source.transform.Find("armature/root/pelvis") || !target.transform.Find("root/pelvis"))
                    throw new InvalidDataException("Unexpected source or target armature");
                if (!AssetDatabase.IsValidFolder(Output)) AssetDatabase.CreateFolder(Path.GetDirectoryName(Output).Replace('\\','/'), "Adventurer");
                using var reader = new HumanPoseHandler(source.avatar, source.transform);
                using var writer = new HumanPoseHandler(target.avatar, target.transform);
                var pose = new HumanPose();
                var joints = Array.ConvertAll(Bones, bone => target.GetBoneTransform(bone));
                var legs = Array.ConvertAll(HcapGripClip.RollBones, bone => target.GetBoneTransform(bone));
                foreach (var key in Keys())
                {
                    var capture = AssetDatabase.LoadAssetAtPath<AnimationClip>(Input + key + ".hcap");
                    if (!capture || capture.length <= 0) throw new InvalidDataException(key);
                    var clip = ScriptableObject.CreateInstance<HcapGripClip>();
                    clip.name = key;
                    clip.fps = capture.frameRate;
                    var tracks = new List<RotationTrack>();
                    bool dodge = IsDodge(key);
                    string prefix = dodge ? "armature/root/pelvis" : "armature/root/pelvis/spine_01";
                    foreach (var b in AnimationUtility.GetCurveBindings(capture))
                        if (b.propertyName == "m_LocalRotation.x" && b.path.StartsWith(prefix, StringComparison.Ordinal)
                            && source.transform.Find(b.path))
                            tracks.Add(new RotationTrack(capture, source.transform, b.path));
                    if (tracks.Count < Bones.Length) throw new InvalidDataException("Incomplete capture " + key);
                    int frames = Mathf.RoundToInt(capture.length * capture.frameRate);
                    clip.rotations = new Quaternion[(frames+1)*joints.Length];
                    if (dodge) clip.roll = new Quaternion[(frames+1)*legs.Length];
                    for (int f = 0; f <= frames; f++)
                    {
                        float time = f / capture.frameRate;
                        foreach (var track in tracks) track.Sample(time);
                        reader.GetHumanPose(ref pose);
                        for (int j = 0; j < pose.muscles.Length; j++)
                        {
                            if (!float.IsFinite(pose.muscles[j])) throw new InvalidDataException(key);
                            pose.muscles[j] = Mathf.Clamp(pose.muscles[j], -1, 1);
                        }
                        writer.SetHumanPose(ref pose);
                        if (dodge)
                            for (int j = 0; j < legs.Length; j++)
                                clip.roll[f*legs.Length+j] = legs[j].localRotation;
                        for (int j = 0; j < joints.Length; j++)
                        {
                            clip.rotations[f*joints.Length+j] = joints[j].localRotation;
                        }
                    }
                    Verify(clip);
                    var pathOut = Output + "/" + key + ".asset";
                    var old = AssetDatabase.LoadAssetAtPath<HcapGripClip>(pathOut);
                    if (!old) AssetDatabase.CreateAsset(clip, pathOut);
                    else
                    {
                        EditorUtility.CopySerialized(clip, old);
                        EditorUtility.SetDirty(old);
                        UnityEngine.Object.DestroyImmediate(clip);
                    }
                }
                AssetDatabase.SaveAssets();
                Validate();
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        public static void Validate()
        {
            var index = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Resources/ARE/Hcap/index.json");
            var target = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/ARE/Visuals/EntryHero.prefab");
            var rig = target ? target.GetComponentInChildren<Animator>(true) : null;
            if (!index || !rig || !rig.avatar || !rig.avatar.isValid || !rig.avatar.isHuman || !rig.transform.Find("root/pelvis"))
                throw new InvalidDataException("Missing HCAP index or invalid Adventurer rig");
            foreach (var key in Keys())
            {
                var clip = AssetDatabase.LoadAssetAtPath<HcapGripClip>(Output + "/" + key + ".asset");
                if (!clip || clip.name != key) throw new InvalidDataException("Missing retargeted motion " + key);
                Verify(clip);
            }
        }

        static void Verify(HcapGripClip clip)
        {
            var values = clip.rotations;
            if (!(clip.fps > 0 && clip.fps <= 240) || values == null || values.Length < Bones.Length * 2 ||
                values.Length % Bones.Length != 0) throw new InvalidDataException(clip.name);
            CheckRotationTrack(clip.name, values, Bones.Length);
            if (!IsDodge(clip.name)) return;
            int width = HcapGripClip.RollBones.Length;
            if (clip.roll == null || clip.roll.Length != values.Length / Bones.Length * width)
                throw new InvalidDataException("Incomplete dodge " + clip.name);
            CheckRotationTrack(clip.name, clip.roll, width);
        }

        static void CheckRotationTrack(string key, Quaternion[] values, int width)
        {
            bool moves = false;
            for (int i = 0; i < values.Length; i++)
            {
                float norm = Quaternion.Dot(values[i], values[i]);
                if (!float.IsFinite(norm) || Mathf.Abs(norm-1) > .001f) throw new InvalidDataException(key);
                if (Quaternion.Angle(values[i], values[i % width]) > .05f) moves = true;
            }
            if (!moves) throw new InvalidDataException("Frozen pose " + key);
        }
    }
}
