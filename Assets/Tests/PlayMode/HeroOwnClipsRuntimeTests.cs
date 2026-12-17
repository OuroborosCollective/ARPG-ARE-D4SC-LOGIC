using System.Collections;
using System.Collections.Generic;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        /// <summary>
        /// Owner 2026-12-17 (Play 1.0.12/1.0.13 on tablet and phone): the hero stood stiff and floated in his strikes, guard
        /// and dodge. The HCAP captures of another skeleton were laid over his own humanoid clips without retargeting. Until a
        /// retargeted version passes the owner's look (option C), these actions show the hero's own animator clips only.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator StrikeGuardAndDodgeShowTheHerosOwnClipsWithoutForeignCaptures()
        {
            foreach (var m in Game.Monsters) { m.Xmm = 25000; m.Zmm = 25000; m.AttackCooldownTicks = 99999; }
            var rig = Find("Wanderer").GetComponentInChildren<Animator>();
            Assert.NotNull(rig, "The hero has his humanoid animator");
            Time.captureDeltaTime = 1f / 30;
            for (int i = 0; i < 4; i++) yield return null;
            var queue = (Queue<int>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
            var shown = new HashSet<string>();
            int foreign = 0;
            string foreignClip = null;

            void Observe()
            {
                var projection = rig.GetComponent<HcapHeroProjection>();
                if (projection != null && projection.SampledClip != null) { foreign++; foreignClip = projection.SampledClip; }
                foreach (var state in new[] { "Melee", "Guard", "Dodge" })
                    if (rig.GetCurrentAnimatorStateInfo(0).IsName(state) || rig.GetNextAnimatorStateInfo(0).IsName(state)) shown.Add(state);
            }

            ulong before = Game.ActionSequence;
            queue.Enqueue(0);
            for (int i = 0; i < 45; i++) { yield return null; Observe(); }
            Assert.Greater(Game.ActionSequence, before, "The strike was accepted through the real input path");

            _runtime.ScriptGuard(true);
            try { for (int i = 0; i < 45; i++) { yield return null; Observe(); } }
            finally { _runtime.ScriptGuard(false); }
            for (int i = 0; i < 10; i++) yield return null;

            before = Game.ActionSequence;
            typeof(ArenaRuntime).GetField("_pendingDodge", Flags).SetValue(_runtime, true);
            for (int i = 0; i < 30; i++) { yield return null; Observe(); }
            Assert.Greater(Game.ActionSequence, before, "The dodge was accepted through the real input path");

            Assert.AreEqual(0, foreign, "No foreign capture is laid over the hero; last sampled: " + foreignClip);
            CollectionAssert.IsSupersetOf(shown, new[] { "Melee", "Guard", "Dodge" },
                "The hero's own clips play: " + string.Join(", ", shown));
            Time.captureDeltaTime = 0f;
        }

        /// <summary>Look evidence from the chase camera: two-handed strike, guard and dodge, own clips against the captures.</summary>
        [UnityTest, Explicit, Timeout(900000)]
        public IEnumerator HeroClipsLookFromTheChaseCamera()
        {
            string folder = System.Environment.GetEnvironmentVariable("ARE_HEROCLIPS_LOOK_DIR") ?? "/tmp/heroclips-look";
            System.IO.Directory.CreateDirectory(folder);
            foreach (var m in Game.Monsters) { m.Xmm = 25000; m.Zmm = 25000; m.AttackCooldownTicks = 99999; }
            var claim = typeof(AreArpg.Core.WeaponEquipment).GetMethod("ClaimRegionalRelic", Flags);
            claim.Invoke(Game.Progression.Equipment, new object[] { Game.Progression, AreArpg.Core.RegionalRelic.M_Wehrsaebel });
            Assert.IsTrue(Game.TrySetRegionalRelicEquipped(AreArpg.Core.RegionalRelic.M_Wehrsaebel, true));
            var queue = (Queue<int>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
            Time.captureDeltaTime = 1f / 30;
            try
            {
                foreach (bool captures in new[] { false, true })
                {
                    HcapHeroProjection.Enabled = captures;
                    string mode = captures ? "fremd" : "eigen";
                    for (int i = 0; i < 20; i++) yield return null;
                    queue.Enqueue(0);
                    for (int i = 1; i <= 30; i++) { yield return null; if (i % 6 == 0) Shot(folder, mode + "_schlag_" + i); }
                    for (int i = 0; i < 20; i++) yield return null;
                    _runtime.ScriptGuard(true);
                    try { for (int i = 1; i <= 24; i++) { yield return null; if (i % 8 == 0) Shot(folder, mode + "_block_" + i); } }
                    finally { _runtime.ScriptGuard(false); }
                    for (int i = 0; i < 20; i++) yield return null;
                    typeof(ArenaRuntime).GetField("_pendingDodge", Flags).SetValue(_runtime, true);
                    for (int i = 1; i <= 18; i++) { yield return null; if (i % 4 == 0) Shot(folder, mode + "_ausweichen_" + i); }
                }
            }
            finally { HcapHeroProjection.Enabled = false; Time.captureDeltaTime = 0f; }
        }

        private static void Shot(string folder, string stem)
        {
            var camera = Camera.main;
            var target = RenderTexture.GetTemporary(640, 400, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = camera.targetTexture; var active = RenderTexture.active;
            try
            {
                camera.targetTexture = target; camera.Render();
                RenderTexture.active = target;
                var image = new Texture2D(640, 400, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, 640, 400), 0, 0); image.Apply();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, stem + ".png"), image.EncodeToPNG());
                Object.Destroy(image);
            }
            finally { camera.targetTexture = previous; RenderTexture.active = active; RenderTexture.ReleaseTemporary(target); }
        }
    }
}
