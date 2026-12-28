using System.Collections.Generic;
using AreArpg.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace AreArpg.UnityClient
{
    /// <summary>Static road and refuge dressing. Only the Core supplies solid shelter footprints.</summary>
    public sealed class RefugeScenery : MonoBehaviour
    {
        private readonly List<Material> _materials = new List<Material>();
        private readonly List<(Renderer renderer, int slot, int property, Color source)> _emberSurfaces
            = new List<(Renderer, int, int, Color)>();
        private MaterialPropertyBlock _emberBlock;
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private Mesh _canopy;
        private Light _millLantern;
        private const float MillLanternIntensity = 8f;

        public static Transform Create(bool mill) => Create(mill, 0f);

        internal static Transform Create(bool mill, float spacing)
        {
            var root = new GameObject(mill ? "OldMill_Refuge" : "AshRoad_Verges");
            var scenery = root.AddComponent<RefugeScenery>();
            scenery.AddRoadside(mill);
            scenery.AddAshFlora(mill, spacing, 0f, 0f);
            if (mill) scenery.AddShelter();
            return root.transform;
        }

        private Material Surface(string key, Color fallback)
        {
            var existing = Resources.Load<Material>("ARE/Visuals/WorldSurfaces/" + key);
            if (existing != null) return existing;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", fallback); material.SetFloat("_Smoothness", .05f);
            _materials.Add(material); return material;
        }

        private Transform Shape(string name, PrimitiveType type, Vector3 position, Vector3 size, Material material)
        {
            var part = GameObject.CreatePrimitive(type); part.name = name;
            part.transform.SetParent(transform, false); part.transform.localPosition = position; part.transform.localScale = size;
            var collider = part.GetComponent<Collider>(); collider.enabled = false; Destroy(collider);
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part.transform;
        }

        private void AddShelter()
        {
            Material wood = Surface("MillWood", new Color(.28f, .20f, .13f));
            Material cloth = Surface("RefugeCanvas", new Color(.52f, .43f, .29f));
            Material linen = Surface("RefugeLinen", new Color(.73f, .69f, .56f));
            Material board = Surface("MillBoard", new Color(.30f, .22f, .14f));
            AddMillLantern(wood);
            float width = ArenaSimulation.MillShelterPostHalfWidthMm * .002f;
            for (int i = 0; i < 4; i++)
            {
                ArenaSimulation.MillShelterPost(i, out long x, out long z);
                float height = i < 2 ? 3.4f : 3.0f;
                Shape("OldMill_Shelter_Post_" + i, PrimitiveType.Cube,
                    new Vector3(x * .001f, height * .5f, z * .001f), new Vector3(width, height, width), wood);
            }
            Shape("OldMill_Shelter_FrontBeam", PrimitiveType.Cube, new Vector3(-6.5f, 3.4f, 2.9f), new Vector3(8.3f, .15f, .18f), wood);
            Shape("OldMill_Shelter_BackBeam", PrimitiveType.Cube, new Vector3(-6.5f, 3f, 7.2f), new Vector3(8.3f, .15f, .18f), wood);
            AddCanopy(cloth);

            // Flat boards connect the existing supply platform to the bed approach without inventing an obstacle.
            for (int i = 0; i < 7; i++)
                Shape("OldMill_Refuge_Walkboard_" + i, PrimitiveType.Cube, new Vector3(-5.1f, -.035f, .25f + i * .46f),
                    new Vector3(2.7f, .07f, .41f), board);
            for (int i = 0; i < 3; i++)
                Shape("OldMill_Bed_Linen_" + i, PrimitiveType.Cube, new Vector3(-4 - i * 2.5f, .31f, 5),
                    new Vector3(1.25f, .02f, 2.14f), cloth);
            Shape("OldMill_Folded_Linen", PrimitiveType.Cube, new Vector3(-4.15f, .64f, -2.1f), new Vector3(.6f, .08f, .35f), linen);
            for (int i = 0; i < 3; i++)
            {
                var roll = Shape("OldMill_Dressing_Roll_" + i, PrimitiveType.Cylinder,
                    new Vector3(-4.35f + i * .22f, .76f, -2.08f), new Vector3(.14f, .13f, .14f), linen);
                roll.localRotation = Quaternion.Euler(90, 0, 0);
            }
            // Sealed small food parcels sit on the same existing supply crate, not a new stock ledger.
            Material parcel = Surface("RefugeParcel", new Color(.36f, .29f, .18f));
            Shape("OldMill_Supply_Parcel", PrimitiveType.Cube, new Vector3(-3.65f, .69f, -1.9f), new Vector3(.24f, .18f, .3f), parcel);
        }

        private void AddMillLantern(Material wood)
        {
            var hook = new GameObject("OldMill_WallLantern").transform;
            hook.SetParent(transform, false);
            hook.localPosition = new Vector3(5.85f, 3.36f, 5.2f);
            if (!PassiveArtVisuals.TryBind(hook, "OldMillLantern"))
            {
                Destroy(hook.gameObject);
                return;
            }

            // Overhead bracket meets the west wall. Neither the lamp nor the beam obstructs the path.
            Shape("OldMill_LampBracket", PrimitiveType.Cube, new Vector3(6.54f, 3.40f, 5.2f),
                new Vector3(1.48f, .10f, .11f), wood);
            var flame = new GameObject("Mill lamp light").transform;
            flame.SetParent(hook, false);
            flame.localPosition = Vector3.down * .33f;
            _millLantern = flame.gameObject.AddComponent<Light>();
            _millLantern.type = LightType.Point;
            _millLantern.color = new Color(1f, .68f, .36f);
            _millLantern.intensity = MillLanternIntensity;
            _millLantern.range = 6.5f;
            _millLantern.shadows = LightShadows.None;
        }

        internal static readonly Vector3 WheelHub = new Vector3(7.53f, 1.90f, 7f);
        internal static Vector3 WheelSplash => new Vector3(WheelHub.x, .18f, WheelHub.z);
        private Transform _axle;
        private readonly List<(MeshRenderer renderer, Bounds native)> _wheelBounds = new List<(MeshRenderer, Bounds)>();
        private Matrix4x4 _wheelDisplay = Matrix4x4.identity;
        private GameObject _moon;
        private bool _quiet;

        private Material Wash(int pass, string stamp)
        {
            var material = new Material(Resources.Load<Shader>("LastLights"));
            material.SetFloat("_Kind", pass);
            var map = Resources.Load<Texture2D>("ARE/" + stamp);
            if (map != null) material.mainTexture = map;
            _materials.Add(material);
            return material;
        }

        internal void DressMill(Transform wheel)
        {
            // The host is the centred axle. Its two radial dimensions are identical.
            // Keep the circular wheel's culling envelope as it turns instead of rotating a square box.
            var art = wheel.Find("Art_OldMillWaterwheel");
            if (art != null)
            {
                _axle = wheel;
                foreach (var renderer in art.GetComponentsInChildren<MeshRenderer>())
                {
                    Bounds wheelMesh = renderer.bounds;
                    Vector3 size = wheelMesh.size;
                    float diameter = Mathf.Max(size.y, size.z);
                    var native = new Bounds(wheelMesh.center, new Vector3(size.x, diameter, diameter));
                    _wheelBounds.Add((renderer, native));
                    renderer.bounds = native;
                }
            }
            var water = Wash(1, "LastLights/Ripples");
            var foam = Resources.Load<Texture2D>("ARE/Waybook/Mill");
            if (foam != null) water.SetTexture("_Haze", foam);
            Shape("Mill_Tailrace", PrimitiveType.Quad, new Vector3(6.78f, .045f, 6.85f),
                new Vector3(2.4f, 7.4f, 1f), water).localRotation = Quaternion.Euler(90f, 0f, 0f);

            // Ivy follows the west timber face above the wet stones, away from the beds and road.
            AddIvy();

            var sky = Wash(3, "Waybook/Mist");
            _moon = new GameObject("Mill_Moonlight"); _moon.transform.SetParent(transform, false);
            for (int i = 0; i < 3; i++)
            {
                var ray = Shape("Mill_Moonbeam", PrimitiveType.Quad, new Vector3(5.85f, 2.45f, 7.5f + i * .68f),
                    new Vector3(i == 1 ? .57f : 1.1f, 5.3f, 1f), sky);
                ray.SetParent(_moon.transform, false);
                ray.localRotation = Quaternion.Euler(0, 58f, -23f);
            }
        }

        private Mesh _ivy;
        private Renderer _ivyFallback;
        private GameObject _ivyBaked;

        private void AddIvy()
        {
            // One mesh and one material for the entire vine on mobile.
            var ivy = Wash(2, "LastLights/Ivy");
            if (!ivy.mainTexture) ivy.mainTexture = Resources.Load<Texture2D>("ARE/Waybook/Leaves");
            var vine = new GameObject("Mill_Ivy");
            vine.transform.SetParent(transform, false);
            const int count = 13;
            var vertices = new Vector3[count * 4];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                int v = 4 * i, t = 6 * i;
                var position = new Vector3(6.91f - i * .002f, .32f + i * .235f, 4.65f + .2f * Mathf.Sin(i * .83f));
                var turn = Quaternion.Euler(0, 90f, (i % 2 == 0 ? 48f : -33f) + i * 6f);
                uv[v] = Vector2.zero; uv[v + 1] = Vector2.up; uv[v + 2] = Vector2.one; uv[v + 3] = Vector2.right;
                for (int j = v; j < v + 4; j++)
                {
                    Vector3 corner = uv[j] - Vector2.one * .5f;
                    vertices[j] = position + turn * corner * (.56f - .012f * i);
                }
                triangles[t] = v; triangles[t+1] = v+1; triangles[t+2] = v+2;
                triangles[t+3] = v; triangles[t+4] = v+2; triangles[t+5] = v+3;
            }
            _ivy = new Mesh { name = "West wall ivy", vertices = vertices, uv = uv, triangles = triangles };
            _ivy.RecalculateBounds();
            vine.AddComponent<MeshFilter>().sharedMesh = _ivy;
            var renderer = vine.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.sharedMaterial = ivy;
            _ivyFallback = renderer;

            // Reviewed private source crop: two static materials, no Ivy Studio component or shader.
            // Retain the old 26-triangle wall strip in Reduced and when the optional bake is unavailable.
            var prefab = Resources.Load<GameObject>("ARE/Visuals/MillIvyArch");
            if (prefab == null || !FitsIvyBudget(prefab) || !PassiveArtVisuals.TryBindPrefab(vine.transform, prefab)) return;
            _ivyBaked = vine.transform.GetChild(vine.transform.childCount - 1).gameObject;
            _ivyBaked.transform.localPosition = new Vector3(6.91f, .32f, 4.65f);
            foreach (var piece in _ivyBaked.GetComponentsInChildren<MeshRenderer>(true))
                piece.shadowCastingMode = ShadowCastingMode.Off;
            SetIvyQuality();
        }

        private static bool FitsIvyBudget(GameObject prefab)
        {
            var renderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length == 0 || renderers.Length > 2) return false;
            ulong indices = 0;
            foreach (var part in renderers)
            {
                var filter = part.GetComponent<MeshFilter>();
                var mesh = filter == null ? null : filter.sharedMesh;
                if (mesh == null || mesh.subMeshCount != 1 || part.sharedMaterials.Length != 1 ||
                    part.sharedMaterial == null || !part.sharedMaterial.shader.isSupported ||
                    mesh.GetTopology(0) != MeshTopology.Triangles) return false;
                indices += mesh.GetIndexCount(0);
            }
            return indices > 0 && indices <= 720 * 3;
        }

        // The circular envelope ignores axle spin but follows the exterior's rigid transform.
        internal void SetWheelDisplay(Matrix4x4 frame)
        {
            if (_wheelBounds.Count == 0 || _wheelDisplay == frame) return;
            _wheelDisplay = frame;
            foreach (var part in _wheelBounds)
            {
                if (frame == Matrix4x4.identity) { part.renderer.bounds = part.native; continue; }
                Vector3 size = part.native.size;
                Vector3 worldSize = new Vector3(
                    Mathf.Abs(frame.m00) * size.x + Mathf.Abs(frame.m01) * size.y + Mathf.Abs(frame.m02) * size.z,
                    Mathf.Abs(frame.m10) * size.x + Mathf.Abs(frame.m11) * size.y + Mathf.Abs(frame.m12) * size.z,
                    Mathf.Abs(frame.m20) * size.x + Mathf.Abs(frame.m21) * size.y + Mathf.Abs(frame.m22) * size.z);
                part.renderer.bounds = new Bounds(frame.MultiplyPoint3x4(part.native.center), worldSize);
            }
        }

        private void SetIvyQuality()
        {
            if (_ivyBaked == null || _ivyFallback == null) return;
            _ivyBaked.SetActive(!_quiet);
            _ivyFallback.enabled = _quiet;
        }

        private void Update()
        {
            if (_axle != null) _axle.Rotate(Vector3.right, 7.5f * Time.deltaTime, Space.Self);
            if (_quiet || !_millLantern) return;
            float t = Time.time;
            _millLantern.intensity = MillLanternIntensity * (1f + .042f * Mathf.Sin(7f * t) + .025f * Mathf.Sin(13.7f * t));
        }

        private void AddCanopy(Material material)
        {
            const int columns = 8, rows = 4;
            var vertices = new Vector3[(columns + 1) * (rows + 1)];
            var uv = new Vector2[vertices.Length]; var triangles = new List<int>();
            for (int row = 0; row <= rows; row++)
                for (int column = 0; column <= columns; column++)
                {
                    float u = column / (float)columns, v = row / (float)rows;
                    int n = row * (columns + 1) + column;
                    vertices[n] = new Vector3(-10.9f + u * 8.8f, 3.52f - v * .46f - Mathf.Sin(u * Mathf.PI * 4) * .045f,
                        2.5f + v * 5.1f);
                    uv[n] = new Vector2(u, v);
                    if (column == columns || row == rows) continue;
                    triangles.AddRange(new[] { n, n + columns + 1, n + 1, n + 1, n + columns + 1, n + columns + 2 });
                }
            _canopy = new Mesh { name = "Refuge canvas", vertices = vertices, uv = uv, triangles = triangles.ToArray() };
            _canopy.RecalculateNormals(); _canopy.RecalculateBounds();
            // Only a private instance is made double-sided; imported material assets remain untouched.
            var canvas = new Material(material); canvas.SetFloat("_Cull", 0); _materials.Add(canvas);
            var roof = new GameObject("OldMill_Shelter_Canvas"); roof.transform.SetParent(transform, false);
            roof.AddComponent<MeshFilter>().sharedMesh = _canopy;
            roof.AddComponent<MeshRenderer>().sharedMaterial = canvas;
        }

        private void AddRoadside(bool mill)
        {
            PlaceVerge(mill, 0f, 0f);
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 3; i++)
                    BindClump("Route_OuterRocks_" + side + "_" + i, "AshRocks", new Vector3(side * 31, -.1f, -18 + i * 17), 3.2f, 4f);
        }

        // Reuse the same authored clumps at the same landmarks in both charts.
        internal void PlaceVerge(bool mill, float offset, float rise)
        {
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 6; i++)
                {
                    float z = offset - 20 + i * 8;
                    if (Mathf.Abs(z) > 34f) continue;
                    float x = side * (5.4f + i % 3 * .75f);
                    if (mill && side < 0) x = -15f - i % 2;
                    BindClump("Route_Grass_" + side + "_" + i, "RoadsideShrub" + i % 2,
                        new Vector3(x, rise - .08f, z), 1f, 2.9f, i * 47 + side * 15);
                }
        }

        /// <summary>
        /// Ember plants in the open ash field (owner direction 2026-11-20). Passive art only: without the private
        /// plant visuals nothing is placed, and nothing here blocks movement.
        /// </summary>
        internal void AddAshFlora(bool mill, float spacing, float offset, float rise)
        {
            int number = 0;
            foreach (AshFloraScatter.Spot spot in AshFloraScatter.Spots(mill))
            {
                string name = "Ash_Flora_" + number++;
                var position = spot.Position;
                if (spacing > 0f)
                {
                    // Both views use the same world strip. Keep the whole clump
                    // on its own side, including a 5 cm margin at the seam.
                    float side = mill ? -1f : 1f;
                    float limit = (spacing - spot.Width) * .5f - .05f;
                    position.z = side * Mathf.Min(side * position.z, limit);
                }
                position.z += offset;
                position.y += rise;
                if (offset != 0f && Mathf.Abs(position.z) > 34f) continue;
                BindClump(name, spot.Key, position, spot.Height, spot.Width, spot.Yaw);
            }
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int slot = 0; slot < materials.Length; slot++)
                {
                    var mat = materials[slot];
                    if (mat == null) continue;
                    int property;
                    if (mat.name == "EmberCap" || mat.name == "AshFlora") property = EmissionId;
                    else if (mat.name == "EmberGlow") property = BaseColorId;
                    else continue;
                    _emberSurfaces.Add((renderer,slot,property,mat.GetColor(property)));
                }
            }
        }

        public void SetReducedEffects(bool reduced)
        {
            _quiet = reduced;
            SetIvyQuality();
            if (_moon != null) _moon.SetActive(!reduced);
            if (_millLantern != null) _millLantern.intensity = MillLanternIntensity * (reduced ? .45f : 1f);
            if (_emberSurfaces.Count == 0) return;
            if (_emberBlock == null) _emberBlock = new MaterialPropertyBlock();
            foreach (var slot in _emberSurfaces)
            {
                Color value = slot.source;
                if (slot.property == BaseColorId) value.a *= reduced ? .10f : .58f;
                else value *= reduced ? .08f : .38f;
                slot.renderer.GetPropertyBlock(_emberBlock,slot.slot);
                _emberBlock.SetColor(slot.property,value);
                slot.renderer.SetPropertyBlock(_emberBlock,slot.slot);
            }
        }

        private void BindClump(string name, string key, Vector3 position, float height, float width, float yaw = 0)
        {
            var host = new GameObject(name); host.transform.SetParent(transform, false);
            if (!PassiveArtVisuals.TryBindGrounded(host.transform, key, 0)) { Destroy(host); return; }
            host.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var renderers = host.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) { Destroy(host); return; }
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            if (bounds.size.y <= 0 || Mathf.Max(bounds.size.x, bounds.size.z) <= 0) { Destroy(host); return; }
            host.transform.localScale = Vector3.one * Mathf.Min(height / bounds.size.y, width / Mathf.Max(bounds.size.x, bounds.size.z));
            bounds = renderers[0].bounds;
            foreach (var renderer in renderers) { bounds.Encapsulate(renderer.bounds); renderer.shadowCastingMode = ShadowCastingMode.Off; }
            host.transform.position += position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }

        private void OnDestroy()
        {
            if (_ivy != null) Destroy(_ivy);
            if (_canopy != null) Destroy(_canopy);
            foreach (var material in _materials) if (material != null) Destroy(material);
        }
    }
}
