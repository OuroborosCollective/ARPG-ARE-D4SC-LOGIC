using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest, Category("PrivateArt"), Timeout(360000)]
        public IEnumerator AdventurerVisorCoversTheBackOfTheHeadDuringCombat()
        {
            RequirePrivateArt("EntryHero", "Hero");
            RequireAdventurerGrip("one_handed__block_start", out var rig);
            var hero = ArtisanOne("Wanderer");
            const RegionalRelic id = RegionalRelic.A_Visierhelm;
            var fit = Resources.Load<RegionalBodyFit>("ARE/Visuals/RegionalFit_EntryHero");
            Assert.IsTrue(fit && fit.Adventurer && fit.Original);
            var body = hero.GetComponentsInChildren<SkinnedMeshRenderer>().Single(s => s.sharedMesh == fit.Original);
            var claim = typeof(WeaponEquipment).GetMethod("ClaimRegionalRelic", Flags);
            Assert.AreEqual(true, claim.Invoke(Game.Progression.Equipment, new object[] { Game.Progression, id }));
            Assert.IsTrue(Game.TrySetRegionalRelicEquipped(id, true));
            var sword = OwnImportedChainWeapon(Game.Progression, WeaponFamily.Sword, false);
            var shield = OwnImportedChainWeapon(Game.Progression, WeaponFamily.Shield, false);
            Assert.IsTrue(Game.TryEquipWeapon(sword.KillOrdinal));
            Assert.IsTrue(Game.TryEquipWeapon(shield.KillOrdinal));
            var update = typeof(ArenaRuntime).GetMethod("UpdateEquipmentPresentation", Flags);
            update.Invoke(_runtime, null);
            var helmet = ArtisanOne("Equipped_" + id).GetComponentsInChildren<SkinnedMeshRenderer>().Single();
            Assert.IsTrue(helmet.enabled && helmet.sharedMesh && body.sharedMesh != fit.Original,
                "The real visor and its reversible hair mask must be active.");
            var head = rig.GetBoneTransform(HumanBodyBones.Head);
            var skullBones = body.bones.Select(b => b && (b == head || b.IsChildOf(head))).ToArray();
            float clock = Time.captureDeltaTime;
            var shots = new List<string>();
            int worst = 0;
            var m = Game.Monsters[0];
            long hx = Game.PlayerXmm, hz = Game.PlayerZmm;
            var skills = (Queue<PendingSkillIntent>)typeof(ArenaRuntime).GetField("_pendingSkills", Flags).GetValue(_runtime);
            try
            {
                Time.captureDeltaTime = .05f;
                void Threat(bool near)
                {
                    m.Xmm = near ? hx + 3600 : 25000; m.Zmm = near ? hz : 25000;
                    m.AttackCooldownTicks = 99999;
                }
                for (int i = 0; i < 32; i++) { Threat(false); yield return null; }
                Assert.IsFalse(Game.InCombat);
                // The anatomical rear moves with the head joint, not with the camera or torso.
                Vector3 headBasisForward = head.InverseTransformDirection(hero.forward);
                Check("Ruhe");
                for (int i = 0; i < 28; i++) { Threat(true); yield return null; }
                Assert.IsTrue(Game.InCombat);
                Assert.AreEqual(CombatActionKind.None, Game.ActionKind);
                Check("Bereit");
                ulong accepted = Game.ActionSequence + 1;
                skills.Enqueue(0);
                bool hit = false;
                for (int i = 0; i < 60; i++)
                {
                    Threat(true); yield return null;
                    if (Game.ActionSequence == accepted && Game.ActionKind == CombatActionKind.Strike &&
                        (Game.ActionPhase == CombatPhase.Active || Game.ActionPhase == CombatPhase.Recovery))
                    { hit = true; break; }
                }
                Assert.IsTrue(hit, "The final sample needs a real accepted sword strike.");
                Check("Schlag");
                ArtisanWrite("Vollhelm-Hinterkopf.txt", System.Text.Encoding.UTF8.GetBytes(string.Join("\n", shots)));
                foreach (string row in shots) Debug.Log(row);
                Assert.LessOrEqual(worst, 2, "Back of head protrudes. See VOLLHELM measurements.");

                void Check(string pose)
                {
                    var weights = body.sharedMesh.isReadable ? body.sharedMesh.boneWeights : fit.Original.boneWeights;
                    var skin = ReadBeastSkin(hero, body, true);
                    var shell = ReadBeastSkin(hero, helmet, true);
                    Assert.AreEqual(skin.points.Length, weights.Length);
                    float Coverage(BoneWeight w) => (skullBones[w.boneIndex0] ? w.weight0 : 0) +
                        (skullBones[w.boneIndex1] ? w.weight1 : 0) + (skullBones[w.boneIndex2] ? w.weight2 : 0) +
                        (skullBones[w.boneIndex3] ? w.weight3 : 0);
                    var skull = weights.Select(w => Coverage(w) > .84f).ToArray();
                    var tris = new List<int>();
                    for (int i = 0; i < skin.triangles.Length; i += 3)
                        if (skull[skin.triangles[i]] && skull[skin.triangles[i+1]] && skull[skin.triangles[i+2]])
                        { tris.Add(skin.triangles[i]); tris.Add(skin.triangles[i+1]); tris.Add(skin.triangles[i+2]); }
                    Assert.Greater(tris.Count, 150, "Native head geometry is required.");
                    var bounds = BeastBounds(tris.Select(i => skin.points[i]));
                    // Leave the natural lower neck opening out of this rear-scalp measurement.
                    float cut = bounds.min.y + .26f * bounds.size.y;
                    Vector3 center = bounds.center;
                    Vector3 headForward = hero.InverseTransformDirection(head.TransformDirection(headBasisForward)).normalized;
                    for (int a = -1; a <= 1; a++)
                    {
                        Vector3 towardsViewer = new Vector3(a * .55f, .20f + (pose == "Schlag" ? .13f : 0), -1).normalized;
                        Vector3 right = Vector3.Cross(Vector3.up, towardsViewer).normalized;
                        Vector3 up = Vector3.Cross(towardsViewer, right).normalized;
                        const int size = 180;
                        const float span = .54f;
                        var scalp = VisorDepth(skin.points, tris, cut, center, right, up, towardsViewer, size, span);
                        var cover = VisorDepth(shell.points, shell.triangles, float.NegativeInfinity, center,
                            right, up, towardsViewer, size, span);
                        int total = 0, visible = 0, outside = 0, anterior = 0;
                        float protrusion = 0;
                        Vector3 worstPoint = Vector3.zero;
                        for (int i = 0; i < scalp.Length; i++)
                        {
                            if (float.IsNegativeInfinity(scalp[i])) continue;
                            Vector3 point = right * (((i % size + .5f) / size - .5f) * span) +
                                up * (((i / size + .5f) / size - .5f) * span) + towardsViewer * scalp[i];
                            // An oblique rear view of a moving hero can see cheek or jaw through
                            // the original opening. That is not posterior scalp and must stay.
                            if (Vector3.Dot(point, headForward) > .012f)
                            {
                                if (scalp[i] > cover[i] + .001f) anterior++;
                                continue;
                            }
                            total++;
                            if (scalp[i] <= cover[i] + .001f) continue;
                            visible++;
                            if (float.IsNegativeInfinity(cover[i])) { outside++; continue; }
                            float difference = scalp[i] - cover[i];
                            if (difference <= protrusion) continue;
                            protrusion = difference;
                            worstPoint = point;
                        }
                        Assert.Greater(total, 400, "The rear scalp must have measurable projected area.");
                        worst = Math.Max(worst, visible);
                        shots.Add($"VOLLHELM {pose} view={a} rearSkin={visible}/{total} (3 mm pixel) outside={outside} anterior={anterior} depthMm={protrusion*1000f:F1} relative={worstPoint.ToString("F3")}");
                        if (!string.IsNullOrEmpty(AshWorksOutput))
                            ArtisanPortrait($"Vollhelm-{pose}-{a+1}", hero, new Renderer[] { helmet },
                                true, hero.TransformPoint(center), towardsViewer, .22f, 520, 520);
                    }
                }
            }
            finally
            {
                Time.captureDeltaTime = clock;
                Assert.IsTrue(Game.TrySetRegionalRelicEquipped(id, false));
                update.Invoke(_runtime, null);
                Assert.AreSame(fit.Original, body.sharedMesh, "Unequipping restores the original head and hair.");
            }
        }

        private static float[] VisorDepth(Vector3[] points, IList<int> triangles, float minimumY, Vector3 center,
            Vector3 right, Vector3 up, Vector3 view, int size, float span)
        {
            var result = Enumerable.Repeat(float.NegativeInfinity, size * size).ToArray();
            float scale = size / span;
            var p = points.Select(point =>
            {
                var d = point - center;
                return new Vector3(Vector3.Dot(d,right)*scale + size*.5f, Vector3.Dot(d,up)*scale + size*.5f, Vector3.Dot(d,view));
            }).ToArray();
            float Edge(Vector3 a, Vector3 b, float x, float y) => (b.x-a.x)*(y-a.y)-(b.y-a.y)*(x-a.x);
            for (int i = 0; i < triangles.Count; i += 3)
            {
                int ia = triangles[i], ib = triangles[i+1], ic = triangles[i+2];
                if (Mathf.Max(points[ia].y, points[ib].y, points[ic].y) < minimumY) continue;
                var a = p[ia]; var b = p[ib]; var c = p[ic];
                float area = Edge(a,b,c.x,c.y);
                if (Mathf.Abs(area) < .00001f) continue;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x,b.x,c.x))), x1 = Mathf.Min(size-1, Mathf.CeilToInt(Mathf.Max(a.x,b.x,c.x)));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y,b.y,c.y))), y1 = Mathf.Min(size-1, Mathf.CeilToInt(Mathf.Max(a.y,b.y,c.y)));
                for(int y = y0; y <= y1; y++) for(int x = x0; x <= x1; x++)
                {
                    float u = Edge(b,c,x+.5f,y+.5f)/area, v = Edge(c,a,x+.5f,y+.5f)/area, w = 1-u-v;
                    if(u < 0 || v < 0 || w < 0 || u*points[ia].y+v*points[ib].y+w*points[ic].y < minimumY) continue;
                    int index = y*size+x;
                    result[index] = Mathf.Max(result[index], u*a.z+v*b.z+w*c.z);
                }
            }
            return result;
        }
    }
}
