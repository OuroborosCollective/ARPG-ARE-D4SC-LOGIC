using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// Owner 2026-12-12 (issue #320): the Glockenlaterne, the rest point instead of a campfire, was nowhere to be seen in the game;
    /// only its rules existed (PR #288). It must stand at every area's checkpoint: beside the anchor where the hero rests, as the
    /// approved model when provisioned, with a warm light and embers, dim until lit and brighter after the rest.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        private Transform RequireCheckpointLantern(string where)
        {
            var lantern = Find("ARE_Glockenlaterne");
            Assert.IsNotNull(lantern, where + ": the Glockenlaterne stands in the area");
            Assert.IsTrue(Game.TryGetCheckpointLanternAnchor(out long ax, out long az), where + ": the Core has a rest anchor");
            var p = lantern.transform.position;
            float off = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(ax * .001f, az * .001f));
            Assert.Less(off, 3.2f, where + ": it stands beside the rest anchor (" + off.ToString("F2") + " m)");
            Assert.Greater(off, 2.3f, where + ": it stands clear of the 4 m path corridor (" + off.ToString("F2") + " m)");
            Assert.Less(off * 1000f, ArenaSimulation.CheckpointLanternRadiusMm, where + ": the hero at the lantern can use it");
            var drawn = lantern.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
            Assert.IsNotEmpty(drawn, where + ": the lantern is drawn");
            if (Resources.Load<GameObject>("ARE/Visuals/" + ArenaRuntime.CheckpointLanternKey) != null)
                Assert.IsFalse(drawn.Any(r => r.name.StartsWith("Glockenlaterne_Stab")), where + ": the approved model, not the fallback staff");
            var body = drawn[0].bounds; foreach (var r in drawn) body.Encapsulate(r.bounds);
            Assert.Greater(body.size.y, 1.2f, where + ": nearly as tall as a person (" + body.size.y.ToString("F2") + " m)");
            Assert.IsNotNull(lantern.GetComponentInChildren<Light>(), where + ": it gives a warm light");
            // The embers use the kiln's private ember material; a checkout without private art shows the lantern without them.
            if (Resources.Load<Material>("ARE/Visuals/Brennerhof/Glutflug") != null)
                Assert.IsNotNull(lantern.GetComponentInChildren<ParticleSystem>(), where + ": embers rise from its ground");
            return lantern.transform;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator GlockenlaterneStandsAtEveryCheckpointAndBurnsBrighterOnceLit()
        {
            _runtime.enabled = false;
            yield return null;
            var crypt = RequireCheckpointLantern("Startkrypta");
            var light = crypt.GetComponentInChildren<Light>();
            Assert.IsFalse(Game.CheckpointLanternLit);
            Assert.AreEqual(ArenaRuntime.CheckpointLanternUnlitIntensity, light.intensity, .001f, "Dim before it is lit");

            Assert.IsTrue(Game.TryGetCheckpointLanternAnchor(out long ax, out long az));
            MoveStory(ax, az);
            Assert.IsTrue(Game.NearCheckpointLantern, "The hero reaches the rest anchor");
            typeof(ArenaRuntime).GetField("_pendingLantern", Flags).SetValue(_runtime, true);
            TickOnce(); yield return null;
            Assert.IsTrue(Game.CheckpointLanternLit, "The rest lights the lantern in the Core");
            Assert.AreEqual(ArenaRuntime.CheckpointLanternLitIntensity, light.intensity, .001f, "It burns brighter once lit");

            ArrangeCryptKill(); CollectCryptLoot();
            MoveStory(0, 24000);
            CallWorldInteraction("AdvanceCrypt");
            Assert.IsTrue(Game.InCourt);
            yield return null;
            RequireCheckpointLantern("Glockenhof");
        }
    }
}
