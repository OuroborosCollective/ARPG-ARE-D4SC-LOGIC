#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// The pilgrim paving in the Wildwood is private art (OssuaryAuthoring.BuildWildwoodPilgerpfad). Without it this test checks
    /// that the runtime adds nothing and then ignores itself, also in CI; with it the paving must be a passive, upward-facing
    /// picture with its own texture and no collider.
    /// </summary>
    public sealed class WildwoodPilgerpfadPlayTests
    {
        private const string Key = "WildwoodPilgerpfad";

        private static Transform Attach(Transform wildwood) => (Transform)typeof(ArenaRuntime)
            .GetMethod("AttachWildwoodPilgerpfad", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { wildwood, null });

        [UnityTest]
        public IEnumerator PilgerpfadIsPassivePavingAndOnlyAppearsWithPrivateArt()
        {
            var wildwood = new GameObject("Wildwood");
            try
            {
                Transform trail = Attach(wildwood.transform);
                yield return null;
                if (!PassiveArtVisuals.Has(Key))
                {
                    Assert.IsNull(trail);
                    Assert.AreEqual(0, wildwood.transform.childCount, "Without the private paving the Wildwood stays untouched.");
                    Assert.Ignore("The private Wildwood pilgrim paving is not provisioned in this checkout.");
                }
                Assert.IsNotNull(trail, "The private paving binds.");
                var art = wildwood.transform.Find("Wildwood - Pilgerpflaster/Art_" + Key);
                Assert.IsNotNull(art, "Both stretches of authored paving hang under the Wildwood root.");
                var paving = art.GetComponent<MeshFilter>().sharedMesh;
                Assert.IsNotNull(paving);
                Assert.AreEqual(366, paving.vertexCount, "91 road and 31 walk centres, three vertices each.");
                Assert.IsTrue(paving.normals.All(n => n.y > 0), "All walking surfaces face upwards.");
                Assert.IsNotNull(art.GetComponent<MeshRenderer>().sharedMaterial.mainTexture);
                Assert.IsEmpty(trail.GetComponentsInChildren<Collider>(true), "The paving never decides where the wanderer walks.");
                var slate=Resources.Load<Material>("ARE/Borderland/RoughSlate");
                Assert.IsNotNull(slate,"Reviewed world-space slate material is shipped");
                var props=trail.Find(PathDressing.PilgrimHolder);
                Assert.IsNotNull(props);
                var actualMaterials=props.GetComponentsInChildren<MeshRenderer>().SelectMany(r=>r.sharedMaterials).Where(m=>m!=null).ToArray();
                var palette=actualMaterials.Where(m=>m.mainTexture!=null&&m.mainTexture.name=="TEXTURE"&&
                    (m.name=="WegStein"||m.name.StartsWith("BASIC MATERIAL",System.StringComparison.Ordinal))).ToArray();
                Assert.IsEmpty(palette,"Decorative Wildwood stones must not show the vendor rainbow atlas");
                var privateStone=Resources.Load<GameObject>("ARE/Visuals/WegPilgerstein1");
                if(privateStone!=null)
                {
                    Assert.IsTrue(actualMaterials.Any(m=>m==slate),"Actual private stone renderer uses the reviewed world-space material");
                    Assert.IsTrue(privateStone.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r=>r.sharedMaterials)
                        .Any(m=>m!=null&&m.name=="WegStein"),"Never mutate the private source prefab");
                }
                EntryJourneyRuntimeTests.AssertOnlyDecorativeWildwoodMoonRays(trail);
            }
            finally
            {
                Object.Destroy(wildwood);
            }
        }
    }
}
#endif
