using UnityEngine;

namespace AreArpg.UnityClient
{
    // Baked from the two validated avatars by HcapGripBaker. No root, leg or translation
    // tracks exist here. Sampling a generic AnimationClip directly can reset a humanoid.
    public sealed class HcapGripClip : ScriptableObject
    {
        public static readonly HumanBodyBones[] Bones = {
            HumanBodyBones.Spine, HumanBodyBones.Chest,
            HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm,
            HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm
        };
        public float fps;
        public Quaternion[] rotations;
        public float Length => (rotations.Length / Bones.Length - 1) / fps;

        internal void Sample(float time, Quaternion[] result)
        {
            float frame = Mathf.Clamp(time * fps, 0, rotations.Length / Bones.Length - 1);
            int i = Mathf.FloorToInt(frame);
            int a = i * Bones.Length;
            int b = Mathf.Min(a + Bones.Length, rotations.Length - Bones.Length);
            for (int j = 0; j < Bones.Length; j++)
                result[j] = Quaternion.Slerp(rotations[a+j], rotations[b+j], frame-i);
        }
    }
}
