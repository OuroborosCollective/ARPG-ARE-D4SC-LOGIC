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

        /// <summary>The pilgrim scenery exists exactly when the private paving binds, and is a passive picture.</summary>
        [UnityTest]
        public IEnumerator PilgrimSceneryOnlyAppearsWithThePavingAndIsPassive()
        {
            var wildwood = new GameObject("Wildwood");
            try
            {
                var trail = (Transform)typeof(ArenaRuntime).GetMethod("AttachWildwoodPilgerpfad", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, new object[] { wildwood.transform });
                yield return null;
                if (!PassiveArtVisuals.Has("WildwoodPilgerpfad"))
                {
                    Assert.IsNull(trail);
                    Assert.AreEqual(0, wildwood.transform.childCount, "Without the paving there is no pilgrim scenery either.");
                    Assert.Ignore("The private Wildwood pilgrim paving is not provisioned in this checkout.");
                }
                var holder = trail.Find(PathDressing.PilgrimHolder);
                Assert.IsNotNull(holder, "The scenery hangs under the paving holder.");
                Assert.AreEqual(PathDressing.PlanPilgerpfad(trail.Find("Art_WildwoodPilgerpfad").GetComponent<MeshFilter>().sharedMesh).Count, holder.childCount);
                Assert.IsEmpty(holder.GetComponentsInChildren<Collider>(true));
                Assert.IsEmpty(holder.GetComponentsInChildren<MonoBehaviour>(true));
                Assert.IsEmpty(holder.GetComponentsInChildren<Light>(true), "The candles are cold.");
                Assert.IsNotNull(trail.Find("Art_WildwoodPilgerpfad"), "The paving itself is unchanged.");
            }
            finally { Object.Destroy(wildwood); }
        }
    }
}
