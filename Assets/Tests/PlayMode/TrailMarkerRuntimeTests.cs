using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// Issue #305 (owner's stream of Play 1.0.3): "Die Binde, die man suchen muss, hängt mitten auf dem Holzschild, das
    /// mitten auf dem Weg steht." The way marker stands beside the ash road's paving, and the bandage hangs on its road
    /// side instead of passing through the post. Both are plain shapes, so this runs without private art too.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest, Timeout(600000)]
        public IEnumerator TheTrailMarkerStandsBesideTheAshRoadAndTheBandageHangsOnItsRoadSide()
        {
            _runtime.enabled = false;
            ArrangeCryptKill();
            CollectCryptLoot();
            MoveStory(0, 24000); TravelStory();
            var ilyan = Game.Npcs.Find(n => n.Id == 0);
            ilyan.Xmm = Game.PlayerXmm + 1000; ilyan.Zmm = Game.PlayerZmm;
            yield return StoryAction(HungerAction.HearIlyan);
            MoveStory(0, 24000); TravelStory();
            Assert.AreEqual(3, Game.Progression.EntryAct, "The hero stands on the ash road");

            Bounds marker = ShownBounds("AshRoad_Trail_Marker"), bandage = ShownBounds("AshRoad_Bandage");
            float pavingEdge = float.MinValue;
            foreach (var root in _scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "AshRoad_Paving")
                        foreach (var r in t.GetComponentsInChildren<Renderer>())
                            if (r.enabled) pavingEdge = Mathf.Max(pavingEdge, r.bounds.max.x);
            Assert.Greater(pavingEdge, 1f, "The ash road shows its paving");
            Assert.GreaterOrEqual(marker.min.x, pavingEdge - .005f, "The way marker stands beside the paving, not on it: the marker begins at " +
                marker.min.x.ToString("F2") + " m, the paving reaches to " + pavingEdge.ToString("F2") + " m");
            Assert.LessOrEqual(bandage.max.x, marker.min.x + .02f, "The bandage hangs on the marker's road side; it does not pass through the post: the bandage reaches to " +
                bandage.max.x.ToString("F2") + " m, the post begins at " + marker.min.x.ToString("F2") + " m");
            Assert.GreaterOrEqual(bandage.max.x, marker.min.x - .04f, "The bandage touches the post it is tied to");
            Assert.IsTrue(bandage.min.y < marker.max.y && bandage.max.y > marker.min.y, "The bandage hangs at the post's height");

            // Nothing else that stands up is within 1.5 m of the place where the hero examines the bandage: no second sign,
            // no piece of roadside dressing on the find (issue #305). Ground, paving and low growth lie there, of course.
            var site = new Vector2(ArenaSimulation.AshRoadBandageXmm * .001f, ArenaSimulation.AshRoadBandageZmm * .001f);
            var own = new[] { "AshRoad_Trail_Marker", "AshRoad_Bandage", "AshRoad_Bandage_Knot" }.Select(Find).Where(o => o != null).Select(o => o.transform).ToArray();
            var crowding = new List<string>();
            foreach (var root in _scene.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled || r is ParticleSystemRenderer || own.Any(o => r.transform == o || r.transform.IsChildOf(o))) continue;
                    Bounds b = r.bounds;
                    if (b.max.y < .8f || b.size.x > 8f || b.size.z > 8f) continue; // low growth and paving; an area's sheet is no object
                    float dx = Mathf.Max(b.min.x - site.x, 0f, site.x - b.max.x), dz = Mathf.Max(b.min.z - site.y, 0f, site.y - b.max.z);
                    if (dx * dx + dz * dz < 1.5f * 1.5f) crowding.Add(Path(r.transform) + " at " + b.center.ToString("F1"));
                }
            Assert.IsEmpty(crowding, "Nothing else stands within 1.5 m of the bandage: " + string.Join("; ", crowding));

            MoveStory(0, ArenaSimulation.AshRoadBandageZmm);
            Assert.IsTrue(Game.TryGetWorldStorySite(HungerAction.InspectTrail, out long x, out long z, out _),
                "From the middle of the road the hero reaches the bandage");
            Assert.AreEqual(bandage.center.x, x * .001f, .02f, "The hero examines the bandage where it hangs (x)");
            Assert.AreEqual(bandage.center.z, z * .001f, .02f, "The hero examines the bandage where it hangs (z)");
            yield return StoryAction(HungerAction.InspectTrail);
            Assert.AreEqual(2, Game.Progression.HungerStage, "Examining the bandage moves the story on");
        }

        /// <summary>What a named piece of the scene shows: the bounds of its enabled renderers.</summary>
        private Bounds ShownBounds(string name)
        {
            var piece = Find(name);
            Assert.IsNotNull(piece, name + " is part of the scene");
            bool any = false; Bounds all = default;
            foreach (var r in piece.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                if (any) all.Encapsulate(r.bounds); else { all = r.bounds; any = true; }
            }
            Assert.IsTrue(any, name + " is drawn");
            return all;
        }
    }
}
