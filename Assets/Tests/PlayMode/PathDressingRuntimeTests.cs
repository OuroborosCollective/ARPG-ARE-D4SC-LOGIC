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
        // The known moon effect owns a material and three pictures. The approach
        // still admits no other behaviours or gameplay authority.
        internal static void AssertOnlyDecorativeWildwoodMoonRays(Transform root)
        {
            var scripts = root.GetComponentsInChildren<MonoBehaviour>(true);
            if (!Resources.Load<Shader>("WildwoodMoonbeam"))
            {
                Assert.IsEmpty(scripts);
                return;
            }
            Assert.That(scripts, Has.Length.EqualTo(1));
            var moon = scripts.Single();
            Assert.AreEqual("AreArpg.UnityClient.WildwoodMoonRays", moon.GetType().FullName);
            Assert.AreEqual("Mondsäume", moon.name);
            Assert.AreEqual("Wildwood_MoonTrail", moon.transform.parent.name);
            Assert.That(moon.GetComponentsInChildren<MeshRenderer>(true), Has.Length.EqualTo(3));
            Assert.IsEmpty(moon.GetComponentsInChildren<Light>(true));
            Assert.IsEmpty(moon.GetComponentsInChildren<Collider>(true));
        }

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
            if (!PassiveArtVisuals.Has("DungeonProp7") || !PassiveArtVisuals.Has(PathDressing.Wall))
                Assert.Ignore("Stand-ins checked; the private way stones and walls are not provisioned in this checkout.");
            Assert.IsTrue(pieces.Where(p => p.name == "Weg_Wegstein" || p.name == "Weg_Mauerrest")
                .All(p => p.Cast<Transform>().Any(c => c.name.StartsWith("Art_"))), "Way stones and walls use reviewed art.");
        }

        /// <summary>The pilgrim scenery exists exactly when the private paving binds, and is a passive picture.</summary>
        [UnityTest]
        public IEnumerator PilgrimSceneryOnlyAppearsWithThePavingAndIsPassive()
        {
            var wildwood = new GameObject("Wildwood");
            try
            {
                var trail = (Transform)typeof(ArenaRuntime).GetMethod("AttachWildwoodPilgerpfad", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, new object[] { wildwood.transform, null });
                yield return null;
                if (!PassiveArtVisuals.Has("WildwoodPilgerpfad"))
                {
                    Assert.IsNull(trail);
                    Assert.AreEqual(0, wildwood.transform.childCount, "Without the paving there is no pilgrim scenery either.");
                    Assert.Ignore("The private Wildwood pilgrim paving is not provisioned in this checkout.");
                }
                var holder = trail.Find(PathDressing.PilgrimHolder);
                Assert.IsNotNull(holder, "The scenery hangs under the paving holder.");
                var verge = holder.Find("Wildwood_MoonTrail");
                Assert.IsNotNull(verge, "The side verge has its own passive holder.");
                Assert.IsNotNull(verge.Find("Weg_Trockene Büschel"), "Without a layout the original verge still appears.");
                Assert.IsNull(verge.Find("Weg_Büschel am Herrenhaus"), "Without a layout the private grass cannot be grounded.");
                Assert.AreEqual(PathDressing.PlanPilgerpfad(trail.Find("Art_WildwoodPilgerpfad").GetComponent<MeshFilter>().sharedMesh).Count, holder.childCount - 1);
                Assert.IsEmpty(holder.GetComponentsInChildren<Collider>(true));
                AssertOnlyDecorativeWildwoodMoonRays(holder);
                Assert.IsEmpty(holder.GetComponentsInChildren<Light>(true), "The candles are cold.");
                Assert.IsNotNull(trail.Find("Art_WildwoodPilgerpfad"), "The paving itself is unchanged.");
            }
            finally { Object.Destroy(wildwood); }
        }
    }
}
