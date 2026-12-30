using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>Protect scene semantics: art remapping must never recolour interactive signals or actors.</summary>
    [Category("Presentation")]
    public sealed class WorldSurfacePresentationTests
    {
        [TestCase("Wanderer")]
        [TestCase("ARE_NPC_0")]
        [TestCase("ARE_World_Passage")]
        [TestCase("ARE_Return_Passage")]
        [TestCase("HiddenCrypt_FallWarning")]
        [TestCase("OldStore_Door_Seal")]
        [TestCase("Ground")]
        [TestCase("OldMill_Patient_0")]
        [TestCase("OldMill_Torn_Bandage")]
        [TestCase(null)]
        public void ActorsUiAndSignalsDoNotReceiveSceneryMaterials(string label)
        {
            Assert.IsNull(WorldSurfacePresentation.KeyFor(label));
        }

        [TestCase("AshRoad_Ground", "OutdoorGround")]
        [TestCase("OldMill_Ground", "OutdoorGround")]
        [TestCase("HiddenCrypt_Ground", "CryptSubfloor")]
        [TestCase("OldMill_Wheel", "MillWood")]
        [TestCase("OldMill_Bed_0", "BedWood")]
        [TestCase("Grass verge", "GrassVerge")]
        [TestCase("Mill wooden board", "MillBoard")]
        [TestCase("Mill shallow puddle", "MillWater")]
        [TestCase("Ember_Rift_Basalt_-7_7", "BasaltStructure")]
        public void ExistingSceneryHasExplicitSurfaceIdentity(string label, string expected)
        {
            Assert.AreEqual(expected, WorldSurfacePresentation.KeyFor(label));
        }

        [TestCase("Ember_Rift_Ground", "BasaltGround", 5.4f)]
        [TestCase("Ember_Rift_Causeway", "BasaltRoad", 1.65f)]
        [TestCase("Ember_Rift_Basalt_7_7", "BasaltStructure", 2.8f)]
        public void RiftBasaltKeepsAuthoredSurfacesOrUsesTexturedPublicSlate(string label, string key, float metres)
        {
            var shape = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var renderer = shape.GetComponent<Renderer>();
                Assert.IsTrue(WorldSurfacePresentation.TryApply(renderer, label));
                var authored = Resources.Load<Material>("ARE/Visuals/WorldSurfaces/" + key);
                if (authored != null) Assert.AreSame(authored, renderer.sharedMaterial);
                else
                {
                    Assert.AreSame(Resources.Load<Material>("ARE/Borderland/RoughSlate"), renderer.sharedMaterial);
                    Assert.IsNotNull(renderer.sharedMaterial.GetTexture("_Mask"));
                    var properties = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(properties);
                    Assert.AreEqual(metres, properties.GetFloat("_Metres"), .001f);
                    Assert.That(properties.GetVector("_StoneTint").x, Is.InRange(.1f, .8f));
                }
            }
            finally { Object.DestroyImmediate(shape); }
        }
    }

    // Exercise the real floor binders on controlled Unity geometry in the
    // isolated entry fixture. These cases do not certify the licensed maps.
    public sealed partial class EntryJourneyRuntimeTests
    {
        [TestCase(false, "visible")]
        [TestCase(true, "visible")]
        [TestCase(false, "complete slots")]
        [TestCase(true, "complete slots")]
        [TestCase(false, "inactive child")]
        [TestCase(true, "inactive child")]
        [TestCase(false, "inactive parent")]
        [TestCase(true, "inactive parent")]
        [TestCase(false, "renderer off")]
        [TestCase(true, "renderer off")]
        [TestCase(false, "forced off")]
        [TestCase(true, "forced off")]
        [TestCase(false, "shadows only")]
        [TestCase(true, "shadows only")]
        [TestCase(false, "no material")]
        [TestCase(true, "no material")]
        [TestCase(false, "missing slot")]
        [TestCase(true, "missing slot")]
        [TestCase(false, "empty slot")]
        [TestCase(true, "empty slot")]
        public void ExteriorFloorCollisionRequiresVisibleMeshSources(bool court, string variant)
        {
            var type = typeof(ArenaRuntime);
            var gate = type.GetField("_gateBuildings", Flags);
            var floor = type.GetField(court ? "_courtFloor" : "_villageFloor", Flags);
            var feather = type.GetField("_villageFeather", Flags);
            var bind = type.GetMethod(court ? "BindCourtFloor" : "BindVillageFloor", Flags);
            Assert.IsNotNull(gate);
            Assert.IsNotNull(floor);
            Assert.IsNotNull(feather);
            Assert.IsNotNull(bind);
            var oldGate = gate.GetValue(_runtime);
            var oldFloor = floor.GetValue(_runtime);
            var oldFeather = feather.GetValue(_runtime);
            var owner = new GameObject("Isolated exterior bind").transform;
            var art = new GameObject("Floor source").transform;
            Mesh split = null;
            try
            {
                gate.SetValue(_runtime, owner);
                floor.SetValue(_runtime, null);
                var parent = new GameObject("Boden").transform;
                parent.SetParent(art, false);
                var piece = GameObject.CreatePrimitive(PrimitiveType.Plane);
                piece.name = court ? "Hofboden_Probe" : "Ground";
                piece.transform.SetParent(parent, false);
                piece.transform.SetLocalPositionAndRotation(new Vector3(3, .25f, -2), Quaternion.Euler(0, 31, 0));
                piece.transform.localScale = new Vector3(.7f, 1f, .9f);
                Object.DestroyImmediate(piece.GetComponent<Collider>());
                var filter = piece.GetComponent<MeshFilter>();
                var face = piece.GetComponent<MeshRenderer>();
                var material = face.sharedMaterial;
                Assert.IsNotNull(material);
                if (variant.EndsWith("slot", System.StringComparison.Ordinal) || variant == "complete slots")
                {
                    split = Object.Instantiate(filter.sharedMesh);
                    var triangles = split.triangles;
                    int half = triangles.Length / 6 * 3;
                    Assert.Greater(half, 0);
                    split.subMeshCount = 2;
                    split.SetTriangles(triangles, 0, half, 0);
                    split.SetTriangles(triangles, half, triangles.Length - half, 1);
                    filter.sharedMesh = split;
                    face.sharedMaterials = new[] { material, material };
                }
                switch (variant)
                {
                    case "visible": case "complete slots": break;
                    case "inactive child": piece.SetActive(false); break;
                    case "inactive parent": parent.gameObject.SetActive(false); break;
                    case "renderer off": face.enabled = false; break;
                    case "forced off": face.forceRenderingOff = true; break;
                    case "shadows only": face.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly; break;
                    case "no material": face.sharedMaterials = System.Array.Empty<Material>(); break;
                    case "missing slot": face.sharedMaterials = new[] { material }; break;
                    case "empty slot": face.sharedMaterials = new[] { material, null }; break;
                    default: Assert.Fail(variant); break;
                }

                bind.Invoke(_runtime, court ? new object[] { art } : new object[] { art, piece.transform });
                var root = (Transform)floor.GetValue(_runtime);
                Assert.IsNotNull(root);
                var surfaces = owner.GetComponentsInChildren<MeshCollider>(true);
                bool visible = variant == "visible" || variant == "complete slots";
                Assert.AreEqual(visible ? 1 : 0, surfaces.Length, bind.Name + " / " + variant);
                if (!visible) return;

                var support = surfaces[0];
                Assert.AreSame(root, support.transform.parent);
                Assert.AreSame(filter.sharedMesh, support.sharedMesh);
                Assert.AreEqual(29, support.gameObject.layer);
                var expected = root.localToWorldMatrix * piece.transform.localToWorldMatrix;
                for (int i = 0; i < 16; i++)
                    Assert.AreEqual(expected[i], support.transform.localToWorldMatrix[i], .0001f);
                Physics.SyncTransforms();
                var point = expected.MultiplyPoint3x4(new Vector3(.34f, 0f, -.21f));
                Assert.IsTrue(support.Raycast(new Ray(point + Vector3.up, Vector3.down), out var hit, 2f));
                Assert.Less(Vector3.Distance(point, hit.point), .001f);
                Assert.Greater(hit.normal.y, .99f);
            }
            finally
            {
                gate.SetValue(_runtime, oldGate);
                floor.SetValue(_runtime, oldFloor);
                feather.SetValue(_runtime, oldFeather);
                Object.DestroyImmediate(owner.gameObject);
                Object.DestroyImmediate(art.gameObject);
                if (split != null) Object.DestroyImmediate(split);
            }
        }
    }
}
