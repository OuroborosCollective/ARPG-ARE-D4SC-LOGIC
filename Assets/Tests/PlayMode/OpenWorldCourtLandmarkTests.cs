#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Profiling;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        [Test, Category("PrivateArt")]
        public void Issue878PlayableVillageUsesTheBakedMeshes()
        {
            var tools = System.AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("AreArpg.EditorTools.AreVillageMeshLods")).Single(t => t != null);
            var check = tools.GetMethod("RequirePlayableVillage",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.IsNotNull(check);
            check.Invoke(null, null);
        }

        // Loaded geometry and collision can agree while a distant visual level
        // fills the arch. Inspect the level actually selected for each submitted view.
        [UnityTest, Timeout(360000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878VillageStoneArchesStayOpenWhenBackingOutOfTown()
        {
            VillageOnly();
            var camera = Read<Camera>("_camera");
            var town = Read<Transform>("_gateVillage");
            var arches = town.GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.enabled && !r.forceRenderingOff && r.bounds.min.z < 0 &&
                    r.bounds.min.x < -.45f && r.bounds.max.x > .45f &&
                    r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null &&
                    f.sharedMesh.name == "SM_FCK_Lrg_Wall_Archway_6m").ToArray();
            Assert.AreEqual(2, arches.Length, "Both faces of the village arch must be present");
            var mesh = arches[0].GetComponent<MeshFilter>().sharedMesh;
            Assert.AreSame(mesh, arches[1].GetComponent<MeshFilter>().sharedMesh);
            Assert.AreEqual(6, mesh.lodCount, "The private village bake must be in the playable projection");
            var vertices = mesh.vertices;
            // Rays through the full depth of the arch, in mesh-local metres.
            // A triangle intersects an axial ray iff its XY projection covers it.
            bool Blocked(int level, Vector2 point)
            {
                float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var faces = mesh.GetIndices(s, level, true);
                    for (int i = 0; i < faces.Length; i += 3)
                    {
                        Vector2 a = vertices[faces[i]], b = vertices[faces[i + 1]], c = vertices[faces[i + 2]];
                        float det = Cross(b - a, c - a);
                        if (Mathf.Abs(det) < 1e-8f) continue;
                        float u = Cross(point - a, c - a) / det;
                        float v = Cross(b - a, point - a) / det;
                        if (u >= 0 && v >= 0 && u + v <= 1) return true;
                    }
                }
                return false;
            }
            var openings = new[] { new Vector2(1.575f, 2.275f), new Vector2(3.425f, 2.525f),
                new Vector2(2.675f, 2.975f), new Vector2(2.775f, 3.625f) };
            var blocked = Enumerable.Range(0, mesh.lodCount)
                .Select(level => openings.Count(p => Blocked(level, p))).ToArray();
            Assert.Zero(blocked[0], "The original opening must be clear");
            var observed = new HashSet<int>();
            int frames = 0, hits = 0, missing = 0;
            var prior = camera.targetTexture;
            var target = RenderTexture.GetTemporary(640, 400, 24);
            void Inspect(ScriptableRenderContext _, Camera view)
            {
                if (view != camera || view.targetTexture != target) return;
                var frustum = GeometryUtility.CalculateFrustumPlanes(view);
                foreach (var arch in arches)
                {
                    if (!arch || !arch.enabled || !arch.gameObject.activeInHierarchy || arch.forceRenderingOff ||
                        (view.cullingMask & (1 << arch.gameObject.layer)) == 0 ||
                        !GeometryUtility.TestPlanesAABB(frustum, arch.bounds)) { missing++; continue; }
                    int level = arch.forceMeshLod;
                    if (level < 0 || level >= blocked.Length) { missing++; continue; }
                    observed.Add(level);
                    hits += blocked[level];
                }
                frames++;
            }
            try
            {
                camera.targetTexture = target;
                RenderPipelineManager.endCameraRendering += Inspect;
                for (int i = 0; i < 6; i++) { phone.Commit(); yield return null; }
                long start = OpenWorldPilotProjection.Capture(Game).WorldZmm;
                yield return StickUntil(Vector2.down,
                    () => OpenWorldPilotProjection.Capture(Game).WorldZmm <= -33000, "Back out past the gate", 40);
                phone.LiftAll();
                for (int i = 0; i < 3; i++) { phone.Commit(); yield return null; }
                yield return StickUntil(Vector2.up,
                    () => OpenWorldPilotProjection.Capture(Game).WorldZmm >= start, "Return to the village", 40);
                VillageOnly();
                Assert.Greater(frames, 6);
                Assert.Zero(missing, "Both visible arch faces must have an explicit selected level");
                Assert.GreaterOrEqual(observed.Count, 2, "Exercise a real automatic level change");
                TestContext.WriteLine($"ARCH878 frames={frames} selected={string.Join(",", observed.OrderBy(l => l))} hits={hits}");
                Assert.Zero(hits, "Selected village arch triangles closed the passage");
            }
            finally
            {
                RenderPipelineManager.endCameraRendering -= Inspect;
                camera.targetTexture = prior;
                RenderTexture.ReleaseTemporary(target);
                phone.LiftAll();
            }
        }

        // Compare live identities, including the inactive children of an outgoing
        // graph. Finding the same asset at the same coordinates is insufficient.
        private sealed class VillageScenery878
        {
            readonly Transform art;
            readonly Transform[] parts;
            readonly Matrix4x4[] poses;
            readonly MeshRenderer floor;
            readonly Mesh ground;
            readonly UnityEngine.SceneManagement.Scene scene;
            readonly Vector4 tiling;
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

            public VillageScenery878(Camera camera)
            {
                scene = camera.gameObject.scene;
                art = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>())
                    .Single(t => t.name == "Art_EntryVillageWorld");
                parts = new[] { "Ground", "VillageHeroPass1", "VillageRollingHorizonPass1", "Abtei am Aschengrat" }
                    .Select(path => art.Find(path)).ToArray();
                Assert.IsTrue(parts.All(t => t != null));
                poses = parts.Select(t => t.localToWorldMatrix).ToArray();
                floor = parts[0].GetComponent<MeshRenderer>();
                ground = parts[0].GetComponent<MeshFilter>().sharedMesh;
                Assert.IsNotNull(ground);
                floor.GetPropertyBlock(block);
                tiling = block.GetVector("_VillageEarth_ST");
                Check("spawn", camera);
            }

            public void Check(string phase, Camera camera)
            {
                Assert.IsTrue(art != null && art.gameObject.activeInHierarchy, phase + " discarded the village");
                Assert.AreEqual(scene, camera.gameObject.scene, phase);
                Assert.AreEqual(scene, art.gameObject.scene, phase);
                for (int i = 0; i < parts.Length; i++)
                {
                    Transform t = parts[i];
                    Assert.IsTrue(t != null && t.gameObject.activeInHierarchy && t.IsChildOf(art),
                        phase + " replaced a village landmark " + i);
                    Assert.AreEqual(poses[i], t.localToWorldMatrix, phase + " moved " + t.name);
                }
                Assert.IsTrue(floor != null && floor.enabled && !floor.forceRenderingOff &&
                    (camera.cullingMask & (1 << floor.gameObject.layer)) != 0, phase + " lost the earth");
                Assert.AreSame(ground, floor.GetComponent<MeshFilter>().sharedMesh);
                floor.GetPropertyBlock(block);
                Assert.AreEqual(tiling, block.GetVector("_VillageEarth_ST"), phase + " cropped the ground twice");
            }
        }

        // #878. The ground and the hero can both pass their checks while the
        // architecture around them is completely exchanged in a single step.
        [UnityTest, Timeout(600000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878VillageCourtWalkKeepsNearbyLandmarksOnBothSides()
        {
            // StartVillage loads the ordinary Act II checkpoint after the arrival dialogue.
            // From here the phone drives both passages and the game owns every pose.
            var prior = PlayerDevice.Scripted;
            var player = new JourneyPlayer(() => runtime, 180);
            var camera = Read<Camera>("_camera");
            var hero = Read<Transform>("_hero");
            var failures = new List<string>();
            var witness = runtime.gameObject.AddComponent<ChapelCameraWitness878>();
            var rt = RenderTexture.GetTemporary(1280, 800, 24);
            var frame = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            var request = new RenderPipeline.StandardRequest { destination = rt };
            var folder = System.Environment.GetEnvironmentVariable("ARE_878_EVIDENCE_DIR");
            try
            {
                PlayerDevice.Scripted = player.Phone;
                Assert.IsTrue(Game.IsVillage && !Game.ArrivalScenePending && !runtime.SceneOpen);
                Assert.IsTrue(RenderPipeline.SupportsRenderRequest(camera, request));
                Assert.AreEqual(ArenaSimulation.TickMs * .001f, Time.captureDeltaTime);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);

                // Identify authored structures by their real meshes, not instance
                // names, transforms, the camera angle or a particular prefab copy.
                var bellArt = Resources.Load<CourtBellArt>(CourtBellArt.ResourceKey);
                Assert.IsNotNull(bellArt);
                Assert.IsNotNull(bellArt.TowerWithoutBell);
                var buildings = new HashSet<Mesh> { bellArt.TowerWithoutBell };
                void Include(string area, params string[] paths)
                {
                    var site = Resources.Load<GameObject>("ARE/Visuals/" + area);
                    Assert.IsNotNull(site, area);
                    foreach (var path in paths)
                    {
                        var root = site.transform.Find(path);
                        Assert.IsNotNull(root, path);
                        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                            if (filter.sharedMesh != null) buildings.Add(filter.sharedMesh);
                    }
                }
                Include("EntryVillageWorld", "VillageHeroPass1/east-road-fence", "VillageHeroPass1/west-road-fence",
                    "VillagePalisadeRimPass1/SouthWall", "Abtei am Aschengrat");
                Include("EntryCourtWorld", "Glockenhof/Chorkapelle", "Glockenhof/Glockenturm");
                // A surviving arch cannot vouch for the street behind it. Query the actual
                // authored mesh and its basis in village world coordinates, independently
                // of both the active chapter and any duplicated approach object names.
                var model = Resources.Load<GameObject>("ARE/Visuals/EntryVillageWorld");
                var outlook = new Dictionary<string, MeshFilter[]>();
                void RequireView(string path)
                {
                    var group = model.transform.Find(path);
                    Assert.IsNotNull(group, path);
                    var meshes = group.GetComponentsInChildren<MeshFilter>(true)
                        .Where(f => f.sharedMesh != null && f.TryGetComponent(out MeshRenderer r) && r.enabled).ToArray();
                    Assert.IsNotEmpty(meshes, path);
                    outlook.Add(path, meshes);
                }
                RequireView("AschengrenzeDorfumbau/Pflaster und Ascheboden/Durchgehende Dorfstraße");
                RequireView("AschengrenzeDorfumbau/Marktplatz/Marktdach tent-b");
                RequireView("AschengrenzeDorfumbau/Häuser und Vorratshalle/Vorratshalle mit Schnitzgiebel");
                RequireView("AschengrenzeDorfumbau/Hölzernes Nordtor/Geschnitzter Torbalken");
                RequireView("Abtei am Aschengrat/Glut unter der Kruste");
                var inView = new HashSet<string>();
                bool SamePlacement(MeshFilter original, MeshFilter live)
                {
                    if (original.sharedMesh != live.sharedMesh) return false;
                    var a = original.transform.localToWorldMatrix;
                    var b = live.transform.localToWorldMatrix;
                    var bounds = original.sharedMesh.bounds;
                    // Also catch a road with one end fixed and the other cut short.
                    for (int i = 0; i < 8; i++)
                    {
                        var p = new Vector3((i & 1) == 0 ? bounds.min.x : bounds.max.x,
                            (i & 2) == 0 ? bounds.min.y : bounds.max.y, (i & 4) == 0 ? bounds.min.z : bounds.max.z);
                        if ((a.MultiplyPoint3x4(p) - b.MultiplyPoint3x4(p)).sqrMagnitude > .02f * .02f) return false;
                    }
                    return true;
                }
                // The prefab's horizontal soil is a quad rotated about X.
                // Compare surface contact in world space, including its rotated clone.
                var fixedScenery = new VillageScenery878(camera);
                var soilSource = model.transform.Find("Ground").GetComponent<MeshFilter>().sharedMesh;
                var soilMaterial = Resources.Load<Material>("ARE/Borderland/VillageAsh");
                Assert.IsNotNull(soilSource);
                Assert.IsNotNull(soilMaterial);
                var groundSamples = new[] { new Vector3(-3.2f, 0, -21f), new Vector3(3.2f, 0, -28f) };
                var torchPosts = new Dictionary<int, Vector3>();
                void CheckVillageGround(string phase)
                {
                    var ground = village.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<MeshRenderer>())
                        .Where(r => r.enabled && !r.forceRenderingOff && r.sharedMaterial == soilMaterial &&
                            (camera.cullingMask & (1 << r.gameObject.layer)) != 0 &&
                            r.TryGetComponent(out MeshFilter f) && f.sharedMesh == soilSource).ToArray();
                    foreach (var sample in groundSamples)
                    {
                        bool found = false;
                        foreach (var surface in ground)
                        {
                            var p = surface.transform.InverseTransformPoint(sample);
                            var bounds = soilSource.bounds;
                            var floor = surface.transform.TransformPoint(bounds.ClosestPoint(p));
                            TestContext.WriteLine(phase + " soil centre=" + surface.bounds.center.ToString("F3") +
                                " point=" + sample.ToString("F3") + " nearest=" + floor.ToString("F3"));
                            if ((floor - sample).sqrMagnitude <= .02f * .02f) found = true;
                        }
                        if (!found) failures.Add(phase + " missing village ground under " + sample.ToString("F3"));
                    }
                    // Compare the authored southern posts to the live village. This
                    // checks their position without forcing night or an effect tier.
                    for (int i = 2; i < ArenaRuntime.VillageLightBudget; i++)
                    {
                        var post = GameObject.Find("Torch post " + i);
                        var lamp = GameObject.Find("Torch light " + i);
                        if (post == null || !post.TryGetComponent(out MeshRenderer r) || !r.enabled || r.forceRenderingOff ||
                            !post.TryGetComponent(out MeshFilter f) || f.sharedMesh == null ||
                            lamp == null || !lamp.TryGetComponent(out Light light) || light.type != LightType.Point)
                        {
                            failures.Add(phase + " missing southern village torch " + i);
                            continue;
                        }
                        if (!torchPosts.TryGetValue(i, out var initial)) torchPosts.Add(i, post.transform.position);
                        else if (Vector3.Distance(initial, post.transform.position) > .02f)
                            failures.Add(phase + " village torch shifted " + i);
                        TestContext.WriteLine(phase + " post=" + i + " at=" + post.transform.position.ToString("F3") +
                            " on=" + light.isActiveAndEnabled);
                    }
                }
                void CheckOutlook(string phase)
                {
                    foreach (var path in outlook.Keys)
                        if (!inView.Contains(path)) failures.Add(phase + " missing through the gate: " + path);
                    TestContext.WriteLine(phase + " outlook=" + inView.Count + "/" + outlook.Count);
                }

                // Limit the survey to the length of the actual return walk plus its trigger.
                var start = new Vector2(OpenWorldPilotProjection.CourtReturnXmm, OpenWorldPilotProjection.CourtReturnZmm);
                var exit = new Vector2(CourtLayout.ExitXmm, CourtLayout.ExitZmm);
                float radius = (Vector2.Distance(start, exit) + ArenaSimulation.PassageRadiusMm) * .001f;

                void Save(string label)
                {
                    if (string.IsNullOrEmpty(folder)) return;
                    using (var stream = new FileStream(Path.Combine(folder, "verge878-" + label + ".png"),
                        FileMode.CreateNew, FileAccess.Write))
                    {
                        var bytes = frame.EncodeToPNG();
                        stream.Write(bytes, 0, bytes.Length);
                    }
                }

                // Compare the same physical patches beside the path on either side
                // of both crossings. A distant arch can survive while the floor
                // directly beside the player changes from ash to glowing fissures.
                var bank = new List<Vector3>();
                foreach (float z in new[] { -53.1f, -49.4f, -46.1f, -43.2f, -40.5f, -37.5f })
                    foreach (float x in new[] { -4.1f, -2.3f, 2.3f, 4.1f })
                        bank.Add(new Vector3(x, OpenWorldPilotPilgrimWalk.FloorYmm(
                            Mathf.RoundToInt(x * 1000f), Mathf.RoundToInt(z * 1000f)) * .001f, z));
                // Both the court underlay and the real village bank use AshSnow.
                // Track the actual generated mesh, including a crossing and reversal.
                var relief = village.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BorderlandLandscape>())
                    .Single(g => g.name == "WorldForge_" + RegionNetwork.Aschengrenze);
                var bankMesh = relief.GetComponent<MeshFilter>().sharedMesh;
                var bankPose = relief.transform.localToWorldMatrix;
                Assert.IsNotNull(bankMesh);
                string[] beforeSkin = null;
                float[] beforeY = null;
                void CheckBank(string phase, bool source)
                {
                    if (relief == null || !relief.isActiveAndEnabled || relief.gameObject.scene != village ||
                        relief.GetComponent<MeshFilter>().sharedMesh != bankMesh || bankMesh == null ||
                        !relief.transform.localToWorldMatrix.Equals(bankPose) ||
                        !relief.TryGetComponent(out MeshRenderer face) || !face.enabled || face.forceRenderingOff ||
                        (camera.cullingMask & (1 << face.gameObject.layer)) == 0)
                        failures.Add(phase + " lost, moved or replaced the village bank");
                    var top = Enumerable.Repeat(float.NegativeInfinity, bank.Count).ToArray();
                    var skin = new string[bank.Count];
                    var parts = new string[bank.Count];
                    var visible = new Bounds(bank[0], new Vector3(.1f, 6f, .1f));
                    foreach (var p in bank) visible.Encapsulate(p);
                    var courtFire = new Vector3(OpenWorldPilotProjection.CourtOriginXmm * .001f + 57.5f,
                        OpenWorldPilotProjection.CourtOffsetYmm * .001f + 3.8f,
                        OpenWorldPilotProjection.CourtOriginZmm * .001f);
                    int flames = 0, towers = 0, bells = 0, oldTowers = 0;
                    foreach (var root in village.GetRootGameObjects())
                    {
                        // Check the actual renderers. A stripped tower without
                        // its intact bronze must not pass a landmark comparison.
                        foreach (var view in root.GetComponentsInChildren<CourtBellVisual>())
                        {
                            if (!view.isActiveAndEnabled) continue;
                            bool broken = Game.Progression.Bell == BellState.Broken;
                            if (view.BellVisible == broken || view.VisibleFragmentCount != (broken ? 4 : 0))
                                failures.Add(phase + " bronze differs from " + Game.Progression.Bell);
                        }
                        foreach (var lamp in root.GetComponentsInChildren<Light>())
                            if (lamp.isActiveAndEnabled && lamp.type == LightType.Point && lamp.range > 0f &&
                                lamp.intensity > 0f && Vector3.Distance(lamp.transform.position, courtFire) < .02f)
                                flames++;
                        foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
                        {
                            if (!r.enabled || r.forceRenderingOff || r.sharedMaterial == null ||
                                (camera.cullingMask & (1 << r.gameObject.layer)) == 0 ||
                                !r.TryGetComponent(out MeshFilter mesh) || mesh.sharedMesh == null) continue;
                            if (mesh.sharedMesh == bellArt.SourceMesh) oldTowers++;
                            if (mesh.sharedMesh == bellArt.TowerWithoutBell) towers++;
                            if (mesh.sharedMesh == bellArt.Bell) bells++;
                            if (!r.bounds.Intersects(visible)) continue;
                            // Broad, fixed ground only. Exclude actors, foliage and
                            // the small animated or dressed items at the entrance.
                            var box = r.bounds;
                            if (box.size.x < 3f || box.size.z < 3f || box.min.y > .9f) continue;
                            var surface = r.sharedMaterial.name.Replace(" (Instance)", "");
                            var part = r.name + "/" + mesh.sharedMesh.name;
                            EntryJourneyRuntimeTests.VisitGateTriangles878(r, (a, b, c) =>
                            {
                                Vector3 u = b - a, v = c - a;
                                float d = u.x * v.z - u.z * v.x;
                                if (Mathf.Abs(d) < 1e-8f || Mathf.Abs(Vector3.Cross(u, v).normalized.y) < .85f) return;
                                for (int i = 0; i < bank.Count; i++)
                                {
                                    var p = bank[i] - a;
                                    float s = (p.x * v.z - p.z * v.x) / d, t = (u.x * p.z - u.z * p.x) / d;
                                    if (s < -.00001f || t < -.00001f || s + t > 1.00001f) continue;
                                    float y = a.y + s * u.y + t * v.y;
                                    if (y > bank[i].y + .35f || y <= top[i]) continue;
                                    top[i] = y; skin[i] = surface; parts[i] = part;
                                }
                            });
                        }
                    }
                    if (flames != 1) failures.Add(phase + " court brazier lights=" + flames);
                    if (oldTowers != 0 || towers != 1 || bells != (Game.Progression.Bell == BellState.Broken ? 0 : 1))
                        failures.Add(phase + " unsplit=" + oldTowers + " towers=" + towers + " bells=" + bells);
                    for (int i = 0; i < bank.Count; i++)
                    {
                        string sample = phase + " at " + bank[i].ToString("F2");
                        if (float.IsNegativeInfinity(top[i])) failures.Add(sample + " no rendered ground");
                        if (!source && (Mathf.Abs(beforeY[i] - top[i]) > .02f || beforeSkin[i] != skin[i]))
                            failures.Add(sample + " replaced " + beforeSkin[i] + " " + beforeY[i].ToString("F3") +
                                " with " + skin[i] + " " + top[i].ToString("F3"));
                        TestContext.WriteLine("BANK878 " + sample + " " + top[i].ToString("F3") + " " +
                            skin[i] + " " + parts[i] + " lamps=" + flames);
                    }
                    if (source) { beforeSkin = skin; beforeY = top; }
                }

                List<(MeshRenderer renderer, Mesh mesh, Vector3 centre)> Observe(string label, bool source)
                {
                    var active = RenderTexture.active;
                    var hash = Game.ComputeWorldHash();
                    var eye = camera.transform.position;
                    var rotation = camera.transform.rotation;
                    try
                    {
                        RenderPipeline.SubmitRenderRequest(camera, request);
                        if (!string.IsNullOrEmpty(folder))
                        {
                            RenderTexture.active = rt;
                            frame.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                            frame.Apply(false, false);
                        }
                    }
                    finally { RenderTexture.active = active; }
                    Assert.AreEqual(hash, Game.ComputeWorldHash(), "camera readback must not change the simulation");
                    Assert.AreEqual(eye, camera.transform.position);
                    Assert.AreEqual(rotation, camera.transform.rotation);
                    fixedScenery.Check(label, camera);
                    CheckVillageGround(label);
                    CheckBank(label, source);
                    var planes = GeometryUtility.CalculateFrustumPlanes(camera);
                    inView.Clear();
                    var pieces = new List<(MeshRenderer renderer, Mesh mesh, Vector3 centre)>();
                    foreach (var root in village.GetRootGameObjects())
                    foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
                    {
                        if (!r.enabled || r.forceRenderingOff || r.sharedMaterial == null ||
                            (camera.cullingMask & (1 << r.gameObject.layer)) == 0 ||
                            !r.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null) continue;
                        if (GeometryUtility.TestPlanesAABB(planes, r.bounds))
                            foreach (var group in outlook)
                                if (!inView.Contains(group.Key) && group.Value.Any(f => SamePlacement(f, filter)))
                                    inView.Add(group.Key);
                        if (!buildings.Contains(filter.sharedMesh)) continue;
                        // Select nearby architecture in the real source view. It must still
                        // exist even when a subsequent camera turn takes it out of frame.
                        if (source && (r.bounds.SqrDistance(hero.position) > radius * radius ||
                            !GeometryUtility.TestPlanesAABB(planes, r.bounds))) continue;
                        pieces.Add((r, filter.sharedMesh, r.bounds.center));
                    }
                    TestContext.WriteLine(label + " frame=" + Time.frameCount + " tick=" + Game.CurrentTick +
                        " core=" + Game.PlayerXmm + "," + Game.PlayerZmm + " hero=" + hero.position.ToString("F3") +
                        " eye=" + eye.ToString("F3") + " pieces=" + pieces.Count + " nearby=" + string.Join(" ",
                        pieces.OrderBy(p => (p.centre - hero.position).sqrMagnitude).Take(4)
                            .Select(p => p.mesh.name + p.centre.ToString("F3"))));
                    return pieces;
                }

                IEnumerator Walk(string label, long x, long z, long reach)
                {
                    var source = Game;
                    // One frame is one existing 100 ms tick. Allow one full stride plus
                    // one millimetre of coordinate quantisation on each horizontal axis.
                    float stride = (ArenaSimulation.PlayerSpeedMmPerTick * Game.Progression.MoveSpeedBp / 10000f + 2f) * .001f;
                    int before = -1, crossed = -1, checkedFrames = 0;
                    var tracked = new List<(MeshRenderer renderer, Mesh mesh, Vector3 centre)>();
                    Vector3 previousHero = default;
                    Vector2 previousCore = default;
                    Vector2 CoreXZ()
                    {
                        var pose = OpenWorldPilotProjection.Capture(Game);
                        Assert.IsTrue(pose.HasWorldPose, label);
                        return new Vector2(pose.WorldXmm, pose.WorldZmm) * .001f;
                    }
                    witness.Observe = () =>
                    {
                        if (Game == source)
                        {
                            long dx = Game.PlayerXmm - x, dz = Game.PlayerZmm - z;
                            if (dx * dx + dz * dz > (reach + stride * 1000f) * (reach + stride * 1000f)) return;
                            before = Time.frameCount;
                            previousHero = hero.position;
                            previousCore = CoreXZ();
                            tracked = Observe(label + "-before", true);
                            return;
                        }
                        if (crossed < 0)
                        {
                            crossed = Time.frameCount;
                            Assert.AreEqual(crossed - 1, before, label + " missing the last source frame");
                            Save(label + "-before");
                            CheckOutlook(label + "-before");
                            if (tracked.Count == 0) failures.Add(label + " no source architecture in the approach view");
                        }
                        int age = Time.frameCount - crossed;
                        if (age > 10) return;
                        Assert.AreEqual(checkedFrames, age, label + " missing an intervening frame");
                        string phase = label + "-" + age;
                        var current = Observe(phase, false);
                        if (age == 0 || age == 1 || age == 10) Save(phase);
                        CheckOutlook(phase);
                        checkedFrames++;
                        // The crossing frame draws the last full step, then the next
                        // draws the residual. Compare adjacent pictures against one
                        // stride, and the stationary renderer against its ORIGINAL pose.
                        var movement = hero.position - previousHero;
                        var renderedXZ = new Vector2(hero.position.x, hero.position.z);
                        float error = Vector2.Distance(renderedXZ, previousCore);
                        if (movement.magnitude > stride || error > .002f)
                            failures.Add(phase + " hero step " + movement.ToString("F4") +
                                " versus previous Core " + previousCore.ToString("F4") + " error " + error.ToString("F4"));
                        previousHero = hero.position;
                        previousCore = CoreXZ();
                        // Track the same piece through all samples. Deferred Destroy
                        // can leave an outgoing renderer alive for just the first frame.
                        float closest = float.PositiveInfinity;
                        for (int i = tracked.Count - 1; i >= 0; i--)
                        {
                            var old = tracked[i];
                            float best = float.PositiveInfinity;
                            foreach (var item in current)
                            {
                                if (item.renderer != old.renderer || item.mesh != old.mesh) continue;
                                Vector3 drift = item.centre - old.centre;
                                if (drift.magnitude > .00025f) continue;
                                best = Mathf.Min(best, Mathf.Max(drift.magnitude, (drift - movement).magnitude));
                            }
                            closest = Mathf.Min(closest, best);
                            if (best > stride) tracked.RemoveAt(i);
                        }
                        TestContext.WriteLine(phase + " hero movement=" + movement.ToString("F3") +
                            " surviving pieces=" + tracked.Count + " nearest drift=" + closest.ToString("F3") +
                            " Core error mm=" + (error * 1000f).ToString("F4"));
                        if (tracked.Count == 0)
                            failures.Add(phase + " no nearby structure survived within " + stride.ToString("F3") +
                                " m of its world and hero-relative positions");
                    };
                    yield return player.Frame();
                    yield return player.Travel(label, x, z, 2);
                    for (int i = 0; i < 12; i++) yield return player.Frame();
                    witness.Observe = null;
                    if (witness.Failure != null) throw witness.Failure;
                    Assert.AreEqual(11, checkedFrames, label);
                    Assert.IsFalse(Game.GameOver || Busy || Read<bool>("_storageFault") || runtime.SceneOpen);
                }

                yield return Walk("village-court", 0, ArenaSimulation.ReturnPassageZmm, ArenaSimulation.VillageCourtGateRadiusMm);
                Assert.IsTrue(Game.InCourt);
                yield return Walk("court-village", CourtLayout.ExitXmm, CourtLayout.ExitZmm, ArenaSimulation.PassageRadiusMm);
                Assert.IsTrue(Game.IsVillage && !Game.ArrivalScenePending);
                Assert.AreEqual(0, player.Deaths);
                Assert.IsEmpty(failures, string.Join("\n", failures));
            }
            finally
            {
                witness.Observe = null;
                Object.Destroy(witness);
                Object.Destroy(frame);
                RenderTexture.ReleaseTemporary(rt);
                player.Phone.LiftAll();
                PlayerDevice.Scripted = prior;
            }
        }

        // One normal game-camera render per sample. No readback, duplicate
        // render request or camera motion added by the landmark survey.
        [UnityTest, Timeout(600000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878PortalWalkStaysWithinTheRenderedFrameBudget()
        {
            var prior = PlayerDevice.Scripted;
            var player = new JourneyPlayer(() => runtime, 220);
            var camera = Read<Camera>("_camera");
            var previous = camera.targetTexture;
            var rect = camera.rect;
            float aspect = camera.aspect;
            var target = RenderTexture.GetTemporary(1280, 800, 24);
            var rows = new List<(int frame, bool court, long x, long z, Vector3 eye, Quaternion rotation,
                double ms, long triangles, long draws, ulong texture, long allocated)>(240);
            var witness = runtime.gameObject.AddComponent<ChapelCameraWitness878>();
            var triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", 1);
            var draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count", 1);
            int rendered = -1, renders = 0, pending = -1;
            long x = 0, z = 0;
            bool court = false;
            Vector3 eye = default;
            Quaternion rotation = default;
            double start = 0;
            // The profile totals come from Unity. This short list of submitted candidates
            // counts geometry once per renderer, not repeated passes or shadow maps.
            void DescribeGeometry(string phase)
            {
                var planes = GeometryUtility.CalculateFrustumPlanes(camera);
                var parts = new List<(long tris, string mesh, string path, bool shadow)>();
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (!r.enabled || r.forceRenderingOff || !r.isVisible ||
                        (camera.cullingMask & (1 << r.gameObject.layer)) == 0 ||
                        !GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                    Mesh m = r is SkinnedMeshRenderer skin ? skin.sharedMesh :
                        r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null;
                    if (m == null) continue;
                    long tris = 0;
                    var meshRenderer = r as MeshRenderer;
                    // Count the chosen index range once. Never add all levels
                    // together, or substitute this census for Unity's counters.
                    int chosen = meshRenderer == null ? -1 : meshRenderer.forceMeshLod;
                    if (chosen >= 0) Assert.Less(chosen, m.lodCount, m.name);
                    for (int k = 0; k < m.subMeshCount; k++)
                        if (m.GetTopology(k) == MeshTopology.Triangles)
                            tris += (m.lodCount > 1 ? m.GetIndexCount(k, chosen < 0 ? 0 : chosen) : m.GetIndexCount(k)) / 3;
                    if (m.name.StartsWith("SM_HouseBuilding_", System.StringComparison.Ordinal) ||
                        m.name.StartsWith("SM_FCK_XLrg_Buttress_Base", System.StringComparison.Ordinal))
                        TestContext.WriteLine($"VILLAGE_BAND {phase} frame={Time.frameCount} mesh={m.name} " +
                            $"level={chosen} bands={m.lodCount} tris={tris} shadows={r.shadowCastingMode}");
                    var path = r.name;
                    for (var t = r.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
                    parts.Add((tris, m.name, path, r.shadowCastingMode != ShadowCastingMode.Off));
                }
                TestContext.WriteLine($"MESH_TOTAL {phase} frame={Time.frameCount} count={parts.Count} tris={parts.Sum(p => p.tris)} shadow={parts.Where(p => p.shadow).Sum(p => p.tris)}");
                foreach (var row in parts.GroupBy(p => p.mesh).OrderByDescending(g => g.Sum(p => p.tris))
                    .ThenBy(g => g.Key, System.StringComparer.Ordinal).Take(20))
                    TestContext.WriteLine($"MESH_GROUP {phase} tris={row.Sum(p => p.tris)} count={row.Count()} key={row.Key} path={row.OrderBy(p => p.path, System.StringComparer.Ordinal).First().path}");
            }
            void ObserveCamera(ScriptableRenderContext context, Camera actual)
            {
                if (actual != camera) return;
                rendered = Time.frameCount;
                renders++;
            }
            try
            {
                Assert.IsTrue(Game.IsVillage && !Game.ArrivalScenePending && !runtime.SceneOpen);
                Assert.AreEqual(.001f * ArenaSimulation.TickMs, Time.captureDeltaTime);
                PlayerDevice.Scripted = player.Phone;
                camera.targetTexture = target;
                camera.rect = new Rect(0, 0, 1, 1);
                camera.aspect = 1280f / 800f;
                for (int i = 0; i < 6; i++) yield return player.Frame();
                TestContext.WriteLine($"PORTAL_PROFILE renderer={SystemInfo.graphicsDeviceType} device={SystemInfo.graphicsDeviceName}" +
                    $" quality={QualitySettings.GetQualityLevel()} target={camera.pixelWidth}x{camera.pixelHeight} warmup=6");
                RenderPipelineManager.endCameraRendering += ObserveCamera;
                witness.Observe = () =>
                {
                    // Wall time is diagnostic only. The test drives exactly one 100 ms tick
                    // per frame, so unscaledDeltaTime is not a timing observation here.
                    double now = Time.realtimeSinceStartupAsDouble;
                    if (pending >= 0)
                    {
                        Assert.AreEqual(pending + 1, Time.frameCount, "unobserved game frame");
                        Assert.AreEqual(pending, rendered, "game camera was not rendered");
                        Assert.AreEqual(1, renders, "game camera renders per sample");
                        long t = System.Math.Max(UnityEditor.UnityStats.triangles, triangles.Valid ? triangles.LastValue : 0L);
                        long d = System.Math.Max(UnityEditor.UnityStats.drawCalls, draws.Valid ? draws.LastValue : 0L);
                        rows.Add((pending, court, x, z, eye, rotation, (now - start) * 1000.0, t, d,
                            Texture.currentTextureMemory, UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()));
                    }
                    Assert.IsTrue(camera == Read<Camera>("_camera") && camera.targetTexture == target);
                    Assert.IsTrue(camera.enabled && camera.cullingMask != 0 && camera.pixelWidth == 1280 && camera.pixelHeight == 800);
                    Assert.IsTrue(Game.IsVillage != Game.InCourt);
                    if (rows.Count == 5 || rows.Count == 51 || rows.Count == 85 ||
                        (rows.Count >= 5 && rows[rows.Count - 1].court == Game.InCourt && rows[rows.Count - 5].court != Game.InCourt &&
                            rows[rows.Count - 4].court == Game.InCourt)) DescribeGeometry(Game.InCourt ? "court" : "village");
                    pending = Time.frameCount;
                    renders = 0;
                    start = now;
                    court = Game.InCourt;
                    x = Game.PlayerXmm;
                    z = Game.PlayerZmm;
                    eye = camera.transform.position;
                    rotation = camera.transform.rotation;
                };
                for (int i = 0; i < 8; i++) yield return player.Frame();
                yield return player.Travel("village-court", 0, ArenaSimulation.ReturnPassageZmm, 2);
                for (int i = 0; i < 14; i++) yield return player.Frame();
                Assert.IsTrue(Game.InCourt);
                yield return player.Travel("court-village", CourtLayout.ExitXmm, CourtLayout.ExitZmm, 2);
                for (int i = 0; i < 14; i++) yield return player.Frame();
                witness.Observe = null;
                if (witness.Failure != null) throw witness.Failure;
                Assert.IsTrue(Game.IsVillage && !Game.ArrivalScenePending);
                Assert.IsFalse(Game.GameOver || Busy || Read<bool>("_storageFault") || runtime.SceneOpen);
                Assert.Zero(player.Deaths);
                var transitions = new List<int>();
                for (int i = 0; i < rows.Count; i++)
                {
                    var r = rows[i];
                    if (i > 0 && r.court != rows[i - 1].court) transitions.Add(i);
                    TestContext.WriteLine($"PORTAL_FRAME {r.frame} court={r.court} posMm={r.x},{r.z} eye={r.eye:F3} rotation={r.rotation:F4}" +
                        $" elapsedMs={r.ms:F3} triangles={r.triangles} draws={r.draws} texture={r.texture} allocated={r.allocated}");
                }
                Assert.AreEqual(2, transitions.Count);
                Assert.IsTrue(rows[transitions[0]].court && !rows[transitions[1]].court);
                Assert.IsTrue(rows.All(r => r.ms > 0 && r.triangles > 0 && r.draws > 0 && r.texture > 0 && r.allocated > 0),
                    "A missing frame counter is not a zero-cost frame");
                foreach (int i in transitions)
                {
                    Assert.GreaterOrEqual(i, 6);
                    Assert.Less(i + 10, rows.Count);
                    var around = rows.GetRange(i - 6, 17);
                    TestContext.WriteLine($"PORTAL_JOIN frame={rows[i].frame} court={rows[i].court} window=-6..10" +
                        $" maxMs={around.Max(r => r.ms):F3} triangles={around.Max(r => r.triangles)} draws={around.Max(r => r.draws)}" +
                        $" peakTexture={around.Max(r => r.texture)} peakAllocated={around.Max(r => r.allocated)}");
                }
                var times = rows.Select(r => r.ms).OrderBy(n => n).ToArray();
                double Quantile(double p) => times[(int)System.Math.Ceiling(p * times.Length) - 1];
                TestContext.WriteLine($"PORTAL_TIMING n={times.Length} p50={Quantile(.50):F3} p95={Quantile(.95):F3} p99={Quantile(.99):F3} above50={times.Count(t => t > 50)}");
                Assert.LessOrEqual(rows.Max(r => r.triangles), 2530000L, "processed triangles per frame along the walk");
            }
            finally
            {
                witness.Observe = null;
                RenderPipelineManager.endCameraRendering -= ObserveCamera;
                if (triangles.Valid) triangles.Dispose();
                if (draws.Valid) draws.Dispose();
                if (camera != null) { camera.targetTexture = previous; camera.rect = rect; camera.aspect = aspect; }
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(witness);
                player.Phone.LiftAll();
                PlayerDevice.Scripted = prior;
            }
        }
    }
}
#endif
