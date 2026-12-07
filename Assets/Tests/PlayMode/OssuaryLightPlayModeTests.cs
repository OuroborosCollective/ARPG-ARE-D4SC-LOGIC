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
        /// <summary>
        /// Dauernacht (owner 2026-12-05): the start crypt is an interior, so the sky refresh keeps the slate light the ossuary
        /// sets when its art is built, and the wanderer stands on the floor of the Sarkophaggalerie six metres down.
        /// </summary>
        [UnityTest, Category("PrivateArt")]
        public IEnumerator OssuaryKeepsItsSlateLightAndStairsUnderDauernacht()
        {
            _runtime.enabled = false;
            if (Find("Art_EntryCryptWorld") == null) Assert.Ignore("Requires the private start crypt art (EntryCryptWorld)");
            var refresh = typeof(ArenaRuntime).GetMethod("RefreshWorldSky", Flags);
            var present = typeof(ArenaRuntime).GetMethod("UpdatePresentation", Flags);
            var slate = new Color(.59f, .61f, .65f);
            Assert.IsFalse(WorldHorizonSite.IsOutdoors(Game), "The start crypt lies under a roof");
            // The fixture already built the crypt at start; a refresh must keep what that build set.
            yield return null;
            refresh.Invoke(_runtime, null);
            Assert.AreEqual(slate, RenderSettings.ambientLight, "The interior refresh keeps the ossuary's slate light");
            Assert.IsNull(RenderSettings.skybox, "No sky under the crypt roof");
            int lamps = 0;
            foreach (var root in _scene.GetRootGameObjects())
                foreach (var light in root.GetComponentsInChildren<Light>(true))
                    if (light.name == "Ossuary architectural light") lamps++;
            Assert.AreEqual(7, lamps, "seven niche lights from the nave down to the Reliquienhalle");
            ArrangeCryptKill();
            CollectCryptLoot();
            MoveStory(0, -44000);
            MoveStory(0, -60000);
            present.Invoke(_runtime, new object[] { 1f });
            Assert.That(Find("Wanderer").transform.position.y, Is.EqualTo(1.05f + ArenaSimulation.OssuaryHeightMm(Game.PlayerZmm) / 1000f).Within(.01f));
            Assert.AreEqual(-6000, ArenaSimulation.OssuaryHeightMm(Game.PlayerZmm), "the wanderer stands in the Sarkophaggalerie");
            refresh.Invoke(_runtime, null);
            Assert.AreEqual(slate, RenderSettings.ambientLight, "Walking down changes no light rule");
        }

        /// <summary>
        /// Without the ossuary art (no private crypt art, or crypt art built before the ossuary) a primitive fallback stands where
        /// the Core blocks and on its heights: the six nave pillars, both stairs, both halls with twelve pillars and eight end
        /// walls. None of it collides. With the ossuary art it is not built, so here it is put up once to be measured all the same.
        /// </summary>
        [UnityTest]
        public IEnumerator OssuaryFallbackStandsWhereTheCoreBlocksAndOnItsHeights()
        {
            _runtime.enabled = false;
            yield return null;
            Assert.IsTrue(Game.ChapterId == 1 && Game.Progression.EntryAct == 1 && !Game.InCourt && !Game.InDungeon, "The fixture starts in the crypt");
            var art = Find("Art_EntryCryptWorld");
            if (art != null && art.transform.Find("Aschenwacht - Schiff der Wachenden") != null)
            {
                Assert.IsNull(Find("Ossuary_FallbackNavePillar"), "Crypt art with the ossuary needs no fallback");
                typeof(ArenaRuntime).GetMethod("BuildOssuaryFallback", Flags).Invoke(_runtime, null);
            }
            else if (art == null)
                Assert.That(Find("Cracked Crypt Floor").GetComponent<Renderer>().bounds.min.z, Is.EqualTo(-27f).Within(.01f),
                    "The crypt floor ends where the first stair begins");
            var parts = new List<Transform>();
            foreach (var root in _scene.GetRootGameObjects())
                if (root.name.StartsWith("Ossuary_Fallback", System.StringComparison.Ordinal)) parts.Add(root.transform);
            int Pieces(string name) => parts.Count(p => p.name == name);
            CollectionAssert.AreEqual(new[] { 6, 2, 2, 12, 8 }, new[] { Pieces("Ossuary_FallbackNavePillar"), Pieces("Ossuary_FallbackStair"),
                Pieces("Ossuary_FallbackHallFloor"), Pieces("Ossuary_FallbackHallPillar"), Pieces("Ossuary_FallbackEndWall") });
            Assert.IsTrue(parts.All(p => p.GetComponents<Collider>().All(c => !c.enabled)), "The Core decides the walk, not physics");
            long Mm(float metres) => (long)Mathf.Round(metres * 1000f);
            float Ground(float z) => ArenaSimulation.OssuaryHeightMm(Mm(z)) / 1000f;
            foreach (var p in parts)
            {
                if (p.name == "Ossuary_FallbackStair")
                {
                    // The slab's top face runs from the upper landing to the hall floor on the Core's stair heights.
                    foreach (float along in new[] { -.5f, 0f, .5f })
                    {
                        Vector3 top = p.TransformPoint(new Vector3(0f, .5f, along));
                        Assert.That(top.y, Is.EqualTo(Ground(top.z)).Within(.02f), "the stair runs on the Core's heights at z " + top.z);
                    }
                    continue;
                }
                Bounds b = p.GetComponent<Renderer>().bounds;
                if (p.name == "Ossuary_FallbackHallFloor")
                {
                    Assert.That(b.max.y, Is.EqualTo(Ground(b.center.z)).Within(.01f), "the hall floor lies on the Core's height");
                    continue;
                }
                Assert.That(b.min.y, Is.EqualTo(Ground(b.center.z)).Within(.01f), p.name + " stands on the Core's floor");
                Assert.IsFalse(Game.CanStand(Mm(b.center.x), Mm(b.center.z)), p.name + " stands where the Core blocks");
            }
            Assert.IsTrue(Game.CanStand(0, -45000) && Game.CanStand(0, -81000) && Game.CanStand(0, -99000), "the stairs pass between the end walls");
        }
    }
}
