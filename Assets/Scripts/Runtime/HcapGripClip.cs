using UnityEngine;

namespace AreArpg.UnityClient
{
    // Baked from the two validated avatars by HcapGripBaker. No root or translation
    // tracks exist here. Sampling a generic AnimationClip directly can reset a humanoid.
    public sealed class HcapGripClip : ScriptableObject
    {
        public static readonly HumanBodyBones[] Bones = {
            HumanBodyBones.Spine, HumanBodyBones.Chest,
            HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm,
            HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm
        };
        // A dodge has its own leg and pelvis rotations. Guard and travel leave the
        // native controller in charge of all these joints.
        public static readonly HumanBodyBones[] RollBones = {
            HumanBodyBones.Hips, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg,
            HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg,
            HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.Head
        };
        public Quaternion[] roll;
        public float fps;
        public Quaternion[] rotations;
        public float Length => (rotations.Length / Bones.Length - 1) / fps;

        internal void Sample(float time, Quaternion[] result) => SampleTrack(rotations, time, result);
        internal void SampleRoll(float time, Quaternion[] result) => SampleTrack(roll, time, result);

        private void SampleTrack(Quaternion[] track, float time, Quaternion[] result)
        {
            int stride = result.Length;
            float frame = Mathf.Clamp(time * fps, 0, track.Length / stride - 1);
            int i = Mathf.FloorToInt(frame);
            int a = i * stride;
            int b = Mathf.Min(a + stride, track.Length - stride);
            for (int j = 0; j < stride; j++)
                result[j] = Quaternion.Slerp(track[a+j], track[b+j], frame-i);
        }
    }
}
