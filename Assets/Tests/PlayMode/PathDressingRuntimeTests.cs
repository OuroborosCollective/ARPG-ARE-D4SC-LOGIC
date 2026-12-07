using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
        /// The accepted forest run is laid in revision 2: its ridge trail carries the planned scenery under the forest chunks
        /// (sharing their distance culling), without collider, script or light, and building it moves neither the save nor
        /// the world hash.
        /// </summary>
        [UnityTest]
        public IEnumerator RidgeTrailSceneryIsPassiveAndLeavesTheWorldAlone()
        {
            InstallWoodlandFixture(); yield return null;
            Assert.IsTrue(Game.InForest);
            var map = Game.Progression.Woodland.Layout;
            Assert.IsTrue(map.HasRidgeTrail, "A newly accepted forest run has the ridge trail.");
            ulong hash = Game.ComputeWorldHash(); string save = Game.Progression.SaveString();
            typeof(ArenaRuntime).GetMethod("BuildChapterScenery", Flags).Invoke(_runtime, null);
            yield return null;
            DungeonProject();
            Assert.AreEqual(hash, Game.ComputeWorldHash(), "Scenery never touches the simulation.");
            Assert.AreEqual(save, Game.Progression.SaveString());
            var chunks = (List<Transform>)typeof(ArenaRuntime).GetField("_woodlandChunks", Flags).GetValue(_runtime);
            var pieces = chunks.Where(c => c != null).SelectMany(c => c.GetComponentsInChildren<Transform>(true)).Where(t => t.name.StartsWith("Weg_")).ToArray();
            Assert.AreEqual(PathDressing.PlanRidgeTrail(map).Count, pieces.Length, "Every planned piece hangs under its forest chunk.");
            foreach (var piece in pieces)
            {
                Assert.AreEqual("Forest_Vegetation", piece.parent.name);
                Assert.IsEmpty(piece.GetComponentsInChildren<Collider>(true), piece.name);
                Assert.IsEmpty(piece.GetComponentsInChildren<MonoBehaviour>(true), piece.name);
                Assert.IsEmpty(piece.GetComponentsInChildren<Light>(true), piece.name + ": the lanterns stay dark");
                Assert.IsNotEmpty(piece.GetComponentsInChildren<Renderer>(true), piece.name);
            }
            if (!PassiveArtVisuals.Has(PathDressing.Waymark) || !PassiveArtVisuals.Has(PathDressing.Wall))
                Assert.Ignore("Stand-ins checked; the private way stones and walls are not provisioned in this checkout.");
            Assert.IsTrue(pieces.Where(p => p.name == "Weg_Wegstein").All(p => p.Find("Art_" + PathDressing.Waymark) != null), "Way stones use the reviewed art.");
            Assert.IsTrue(pieces.Where(p => p.name == "Weg_Mauerrest").All(p => p.Find("Art_" + PathDressing.Wall) != null));
        }
    }
}
