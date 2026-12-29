#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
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
    // #878. A chart point can be continuous while a gate snaps sideways.
    // Sample the real, authored gate relative to the live hero as well.
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        [UnityTest, Timeout(1200000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878NorthGateKeepsItsPlaceOnAnOffCentreWalk()
        {
            var old = PlayerDevice.Scripted;
            var player = new JourneyPlayer(() => runtime, 1400);
            var errors = new List<string>();
            var camera = Read<Camera>("_camera");
            var previous = camera.targetTexture;
            var walk = RenderTexture.GetTemporary(320, 200, 24);
            try
            {
                PlayerDevice.Scripted = player.Phone;
                camera.targetTexture = walk;
                Assert.AreEqual(100, ArenaSimulation.TickMs);
                Assert.IsTrue(Game.IsVillage && !Game.HungerForwardOpen);
                yield return player.Story(HungerAction.HearIlyan, () =>
                {
                    var npc = Game.Npcs.Find(n => n.Id == 0);
                    Assert.IsNotNull(npc, "Ilyan must be in the village");
                    return new Vector2Int((int)npc.Xmm, (int)npc.Zmm);
                }, 1800, () => Game.Progression.HungerStage >= 1);
                Assert.IsTrue(Game.HungerForwardOpen);
                yield return player.WalkTo("village gate, right lane", () => new Vector2Int(1450, 19800), 500);
                Assert.AreEqual(0, player.Deaths);
                Assert.IsTrue(Game.IsVillage && !Game.AtAnyPassage);
                var village = Game;
                var hero = Read<Transform>("_hero");
                var rig = Read<ArenaCameraRig>("_cameraRig");

                // The gate can stay put while a decorative slope hides the next
                // region. Sample successive stones up to the first quest marker
                // on the actual road grid, in the shared exterior frame.
                var offset = OpenWorldPilotProjection.StreetSpacingMm * .001f;
                var floor = OpenWorldPilotProjection.RoadGroundMm * .001f;
                var centres = new List<Vector3>();
                for (float z = -12; z < ArenaSimulation.AshRoadBandageZmm * .001f + 4f; z += 4f)
                    centres.Add(new Vector3(0, floor, offset + z));
                bool Below(Transform part, string name)
                {
                    for (; part != null; part = part.parent)
                        if (part.name == name) return true;
                    return false;
                }
                // Keep the original marker samples and also inspect the road
                // beyond it. Measure the rendered top, 2 cm below the anchor.
                for (float z = centres[centres.Count - 1].z + 4f; z <= offset + 24.01f; z += 4f)
                    centres.Add(new Vector3(0, floor, z));
                // Two-sided line segment against actual rendered triangles.
                // Exclude the end points to avoid counting the floor itself.
                bool Cuts(Vector3 from, Vector3 to, Vector3 a, Vector3 b, Vector3 c)
                {
                    var ab = b - a;
                    var ac = c - a;
                    var ray = to - from;
                    var h = Vector3.Cross(ray, ac);
                    float det = Vector3.Dot(ab, h);
                    if (Mathf.Abs(det) < 1e-7f) return false;
                    var d = from - a;
                    float u = Vector3.Dot(d, h) / det;
                    if (u < 0 || u > 1) return false;
                    var q = Vector3.Cross(d, ab);
                    float v = Vector3.Dot(ray, q) / det;
                    if (v < 0 || u + v > 1) return false;
                    float t = Vector3.Dot(ac, q) / det;
                    return t > 0 && t < 1;
                }
                void InspectAvenue(string phase)
                {
                    var eye = camera.transform.position;
                    var sight = centres.Select(p => p + Vector3.up * 1.05f).ToArray();
                    var onScreen = sight.Select(p => camera.WorldToViewportPoint(p)).Select(p =>
                        p.z > camera.nearClipPlane && p.z < camera.farClipPlane &&
                        p.x > 0 && p.x < 1 && p.y > 0 && p.y < 1).ToArray();
                    var stones = new bool[centres.Count];
                    var occlusion = new string[centres.Count];
                    var low = centres.Select(p => p - Vector3.up * .01f).ToArray();
                    var lowScreen = low.Select(p => camera.WorldToViewportPoint(p)).Select(p =>
                        p.z > camera.nearClipPlane && p.z < camera.farClipPlane &&
                        p.x > 0 && p.x < 1 && p.y > 0 && p.y < 1).ToArray();
                    var horizon = new string[centres.Count];
                    var buried = new string[centres.Count];
                    var survey = new Bounds(eye, Vector3.one);
                    foreach (var p in centres) { survey.Encapsulate(p - Vector3.up); survey.Encapsulate(p + 2f * Vector3.up); }
                    foreach (var root in hero.gameObject.scene.GetRootGameObjects())
                    foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
                    {
                        if (!r.enabled || r.forceRenderingOff || r.sharedMaterial == null ||
                            (camera.cullingMask & (1 << r.gameObject.layer)) == 0 || !r.bounds.Intersects(survey) ||
                            !r.TryGetComponent(out MeshFilter mesh) || mesh.sharedMesh == null) continue;
                        bool paving = Below(r.transform, "AshRoad_Paving");
                        bool land = Below(r.transform, "VillageRollingHorizonPass1") ||
                            Below(r.transform, "Schiefergrat") || Below(r.transform, "Gebrochene Aschenkruste") ||
                            r.GetComponentInParent<WorldHorizon>() != null ||
                            r.GetComponentInParent<OutdoorBackdrop>() != null ||
                            r.GetComponentInParent<BorderlandLandscape>() != null;
                        // Also catch a broad unlabelled ground plane. Objects
                        // crossing the camera ray are not necessarily ground.
                        if (!paving && !land && (r.bounds.size.x < 3f || r.bounds.size.z < 4f ||
                            r.bounds.min.y > floor + 1.05f || r.bounds.max.y < floor - .01f)) continue;
                        string part = r.name + "/" + mesh.sharedMesh.name;
                        EntryJourneyRuntimeTests.VisitGateTriangles878(r, (a, b, c) =>
                        {
                            for (int i = 0; i < centres.Count; i++)
                            {
                                if (paving)
                                {
                                    var p = centres[i];
                                    if (Cuts(p + Vector3.up * .25f, p - Vector3.up * .25f, a, b, c)) stones[i] = true;
                                }
                                else
                                {
                                    if (land && onScreen[i] && occlusion[i] == null && Cuts(eye, sight[i], a, b, c))
                                        occlusion[i] = part;
                                    if (land && lowScreen[i] && horizon[i] == null && Cuts(eye, low[i], a, b, c))
                                        horizon[i] = part;
                                    if (buried[i] == null && Cuts(sight[i], low[i], a, b, c))
                                        buried[i] = part;
                                }
                            }
                        });
                    }
                    if (!onScreen.Any(value => value)) errors.Add(phase + " lost the road ahead of the north gate");
                    for (int i = 0; i < centres.Count; i++)
                    {
                        var label = phase + " road at " + centres[i].ToString("F3");
                        TestContext.WriteLine(label + " paving=" + stones[i] + " onScreen=" + onScreen[i] +
                            " blockedBy=" + (occlusion[i] ?? "-") + " eye=" + eye.ToString("F3"));
                        TestContext.WriteLine(label + " lowOnScreen=" + lowScreen[i] + " lowBehind=" +
                            (horizon[i] ?? "-") + " coveredBy=" + (buried[i] ?? "-"));
                        if (horizon[i] != null) errors.Add(label + " slate out of view behind " + horizon[i]);
                        if (buried[i] != null) errors.Add(label + " slate underneath " + buried[i]);
                        if (!stones[i]) errors.Add(label + " missing slate inside the joined road");
                        if (occlusion[i] != null) errors.Add(label + " hidden behind " + occlusion[i]);
                    }
                }
                void CaptureGate(string phase)
                {
                    string folder = System.Environment.GetEnvironmentVariable("ARE_878_EVIDENCE_DIR");
                    if (string.IsNullOrEmpty(folder)) return;
                    var original = camera.targetTexture;
                    var active = RenderTexture.active;
                    var rt = RenderTexture.GetTemporary(1280, 800, 24);
                    var frame = new Texture2D(1280, 800, TextureFormat.RGB24, false);
                    try
                    {
                        camera.targetTexture = rt;
                        camera.Render();
                        RenderTexture.active = rt;
                        frame.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0);
                        frame.Apply(false, false);
                        string name = System.IO.Path.Combine(folder, "edge878-" + Time.frameCount + "-" + phase + ".png");
                        using (var stream = new System.IO.FileStream(name, System.IO.FileMode.CreateNew, System.IO.FileAccess.Write))
                        {
                            byte[] png = frame.EncodeToPNG();
                            stream.Write(png, 0, png.Length);
                        }
                    }
                    finally
                    {
                        camera.targetTexture = original;
                        RenderTexture.active = active;
                        RenderTexture.ReleaseTemporary(rt);
                        Object.Destroy(frame);
                    }
                }
                // The two gate torches are real pieces of the village. A level
                // change cannot remove them, even if the light quality is reduced.
                var postOffsets = new Vector3?[ArenaRuntime.VillageLightReducedBudget];
                var beforeCrossing = new bool[postOffsets.Length];
                void GateLights(Transform gate, string phase)
                {
                    for (int i = 0; i < postOffsets.Length; i++)
                    {
                        var post = GameObject.Find("Torch post " + i);
                        if (post == null || !post.TryGetComponent(out MeshRenderer mesh) || !mesh.enabled ||
                            mesh.forceRenderingOff || mesh.sharedMaterial == null ||
                            (camera.cullingMask & (1 << post.layer)) == 0 ||
                            !post.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
                        {
                            errors.Add(phase + " missing visible gate post " + i);
                            continue;
                        }
                        var relative = post.transform.position - gate.position;
                        var source = GameObject.Find("Torch light " + i);
                        var flame = GameObject.Find("Torch flame " + i);
                        bool lit = source != null && source.TryGetComponent(out Light lamp) && lamp.isActiveAndEnabled &&
                            lamp.intensity > 0 && flame != null && flame.TryGetComponent(out MeshRenderer fire) &&
                            fire.enabled && !fire.forceRenderingOff && fire.sharedMaterial != null;
                        TestContext.WriteLine(phase + " gate post " + i + " relative=" + relative.ToString("F3") + " lit=" + lit);
                        if (!postOffsets[i].HasValue) postOffsets[i] = relative;
                        if ((postOffsets[i].Value - relative).sqrMagnitude > .001f * .001f)
                            errors.Add(phase + " gate post " + i + " moved relative to its arch");
                        if (Game == village) beforeCrossing[i] = lit;
                        else if (beforeCrossing[i] && !lit)
                            errors.Add(phase + " lost the burning gate torch " + i);
                    }
                }
                // Match scenery on the shared road in world metres. Do not equate
                // renderer identity or mesh LOD across the chart boundary.
                List<(Vector3 center, string desc)> beforeGate = null;
                Dictionary<string,List<Vector3>> previousFaces = null;
                void InspectContinuity(string phase)
                {
                    if (phase != "approach" && phase != "arrival-0" && phase != "arrival-3") return;
                    var solid = new List<(Vector3 center, string desc)>();
                    var faces = new Dictionary<string,List<Vector3>>();
                    var bodies = new List<string>();
                    var lights = new List<string>();
                    var frustum = GeometryUtility.CalculateFrustumPlanes(camera);
                    foreach (var root in hero.gameObject.scene.GetRootGameObjects())
                    {
                        foreach (var r in root.GetComponentsInChildren<Renderer>())
                        {
                            if (!r.enabled || r.forceRenderingOff || r.sharedMaterial == null ||
                                (camera.cullingMask & (1 << r.gameObject.layer)) == 0 || r.transform.IsChildOf(hero) ||
                                !GeometryUtility.TestPlanesAABB(frustum, r.bounds)) continue;
                            if (r is MeshRenderer bank && Mathf.Abs(bank.transform.position.z - 43.2f) < .02f &&
                                (r.name == "Outdoor_NearRidge" || r.name == "Outdoor_GroundSkirt" ||
                                 r.name == "WorldForge_" + RegionNetwork.Aschenstrasse))
                            {
                                var points = new List<Vector3>();
                                EntryJourneyRuntimeTests.VisitGateTriangles878(bank, (a,b,c0) =>
                                {
                                    if (a.z < 43.21f || b.z < 43.21f || c0.z < 43.21f) return;
                                    points.Add(a); points.Add(b); points.Add(c0);
                                });
                                if (points.Count == 0 || faces.ContainsKey(r.name))
                                    errors.Add(phase + " missing or duplicate forward faces " + r.name);
                                faces[r.name] = points;
                            }
                            var c = r.bounds.center;
                            var s = r.bounds.size;
                            if (Mathf.Abs(c.x) > 10 || c.z < 26 || c.z > 67 || s.y < .8f || s.y > 18) continue;
                            var vp = camera.WorldToViewportPoint(c);
                            if (vp.x < .1f || vp.x > .9f || vp.y < .1f || vp.y > .95f) continue;
                            var desc = r.name + " " + r.sharedMaterial.name + " " + c.ToString("F2") + " size " + s.ToString("F1");
                            if (r is SkinnedMeshRenderer || r.GetComponentInParent<Animator>() != null)
                            {
                                var chain = new List<string>();
                                for (var parent = r.transform.parent; parent != null; parent = parent.parent)
                                    chain.Add(parent.name);
                                bodies.Add(desc + " in " + string.Join("/", chain));
                                continue;
                            }
                            if (r is MeshRenderer && s.y >= 1.4f && s.x > .55f && s.z > .55f &&
                                c.z >= 30 && c.z <= 64 && Mathf.Abs(c.x) <= 8 && vp.y < .9f)
                                solid.Add((c, desc));
                        }
                        foreach (var l in root.GetComponentsInChildren<Light>())
                        {
                            if (!l.enabled || l.intensity <= 0f || l.type != LightType.Directional &&
                                (l.transform.position - hero.position).sqrMagnitude > l.range * l.range) continue;
                            lights.Add(l.name + " " + l.type + " " + l.transform.position.ToString("F2") + " " +
                                l.color.ToString("F2") + " range=" + l.range.ToString("F2") + " intensity=" + l.intensity.ToString("F2"));
                        }
                    }
                    TestContext.WriteLine($"PASSAGE878 {phase} frame={Time.frameCount} solids={solid.Count} actors={bodies.Count} light={lights.Count}");
                    foreach (var l in lights.Take(10)) TestContext.WriteLine("LIGHT878 " + phase + " " + l);
                    foreach (var actor in bodies.Take(8)) TestContext.WriteLine("BODY878 " + phase + " " + actor);
                    TestContext.WriteLine($"FACES878 {phase} surfaces={faces.Count} triangles={faces.Values.Sum(x => x.Count / 3)}");
                    if (faces.Count != 3) errors.Add(phase + " missing road landscape");
                    if (phase == "approach") { previousFaces = faces; beforeGate = solid; return; }
                    foreach (var group in faces)
                    {
                        if (previousFaces == null || !previousFaces.TryGetValue(group.Key, out var before) ||
                            before.Count != group.Value.Count)
                        {
                            errors.Add("Missing shared road sector " + group.Key);
                            continue;
                        }
                        for (int j = 0; j < before.Count; j++)
                        {
                            if ((before[j] - group.Value[j]).sqrMagnitude <= .001f * .001f) continue;
                            errors.Add("Road face moved by more than 1 mm " + group.Key);
                            break;
                        }
                    }
                    // On the later frame only the geometry is comparable. Characters,
                    // viewpoint and light may already have moved since the first step.
                    if (phase == "arrival-3") return;
                    Assert.IsNotNull(beforeGate, "must have a real approach sample");
                    var missing = beforeGate.Where(a => !solid.Any(b => (b.center - a.center).sqrMagnitude < 1f)).ToArray();
                    var added = solid.Where(b => !beforeGate.Any(a => (b.center - a.center).sqrMagnitude < 1f)).ToArray();
                    foreach (var r in missing.Take(12)) TestContext.WriteLine("LOST878 " + r.desc);
                    foreach (var r in added.Take(12)) TestContext.WriteLine("ADDED878 " + r.desc);
                    if (missing.Length + added.Length > 0) errors.Add("Road scenery changed in one step: lost " +
                        missing.Length + ", appeared " + added.Length);
                }
                Vector3? approachLamp = null;
                float approachGlow = 0f;
                void CheckRoadLamp(string phase)
                {
                    if (phase != "approach" && phase != "arrival-0") return;
                    var lamps = hero.gameObject.scene.GetRootGameObjects()
                        .SelectMany(root => root.GetComponentsInChildren<Light>())
                        .Where(l => l.enabled && l.name == "Glockenlaterne_Licht" && l.type == LightType.Point &&
                            l.intensity > 0 && Vector3.Distance(l.transform.position, hero.position) <= l.range)
                        .ToArray();
                    if (Game.NearCheckpointLantern != (Game != village) ||
                        Game.CheckpointLanternAreaId != (Game == village ? 2 : 3))
                        errors.Add(phase + " passive light changed rest eligibility");
                    var active = Read<Light>("_checkpointLanternLight");
                    Assert.IsNotNull(active);
                    TestContext.WriteLine($"LAMP878 {phase} frame={Time.frameCount} count={lamps.Length} owner={active.transform.position:F3}");
                    if (lamps.Length != 1)
                    {
                        errors.Add(phase + " expected one road lantern in reach of the gate, found " + lamps.Length);
                        return;
                    }
                    var lamp = lamps[0];
                    var pos = lamp.transform.position;
                    TestContext.WriteLine($"LAMP878 {phase} at={pos:F3} brightness={lamp.intensity:F2}");
                    if ((lamp == active) != (Game != village)) errors.Add(phase + " wrong active rest owner");
                    float expected = Game.Progression.IsCheckpointLanternLit(3)
                        ? ArenaRuntime.CheckpointLanternLitIntensity : ArenaRuntime.CheckpointLanternUnlitIntensity;
                    if (Mathf.Abs(lamp.intensity - expected) > .001f) errors.Add(phase + " light ignores the saved road state");
                    if (phase == "approach")
                    {
                        approachLamp = pos;
                        approachGlow = lamp.intensity;
                    }
                    else if (!approachLamp.HasValue || Vector3.Distance(pos, approachLamp.Value) > .02f ||
                        Mathf.Abs(approachGlow - lamp.intensity) > .001f)
                        errors.Add("Glockenlaterne moved or changed light between adjacent frames.");
                }
                // The first clue is already on the path from the village. It must
                // occupy the same place after the gate without extending action range.
                void InspectTrailMarker(string phase)
                {
                    if (Game.TryGetWorldStorySite(HungerAction.InspectTrail, out _, out _, out _) ||
                        Game.Progression.HungerStage != 1)
                        errors.Add(phase + " trail clue triggered outside its reach");
                    const float marker = ArenaSimulation.AshRoadTrailMarkerXmm * .001f;
                    const float cloth = ArenaSimulation.AshRoadBandageXmm * .001f;
                    var z = offset + ArenaSimulation.AshRoadBandageZmm * .001f;
                    var roots = hero.gameObject.scene.GetRootGameObjects();
                    var parts = roots.SelectMany(root => root.GetComponentsInChildren<MeshRenderer>())
                        .Where(r => r.enabled && !r.forceRenderingOff && r.sharedMaterial != null &&
                            (camera.cullingMask & (1 << r.gameObject.layer)) != 0 &&
                            r.name.StartsWith("AshRoad_", System.StringComparison.Ordinal) &&
                            r.TryGetComponent(out MeshFilter mesh) && mesh.sharedMesh != null).ToArray();
                    void Check(string name, float x, float height)
                    {
                        var matches = parts.Where(r => r.name == name).ToArray();
                        if (matches.Length != 1)
                        {
                            errors.Add(phase + " expected one active " + name + ", found " + matches.Length);
                            return;
                        }
                        var point = matches[0].bounds.center;
                        var expected = new Vector3(x, floor + height, z);
                        var vp = camera.WorldToViewportPoint(point);
                        TestContext.WriteLine($"MARK878 {phase} {name} actual={point:F3} target={expected:F3} viewport={vp:F3}");
                        if ((point - expected).sqrMagnitude > .001f * .001f ||
                            vp.x <= 0 || vp.x >= 1 || vp.y <= 0 || vp.y >= 1 ||
                            vp.z <= camera.nearClipPlane || vp.z >= camera.farClipPlane)
                            errors.Add(phase + " displaced or off-screen " + name);
                    }
                    Check("AshRoad_Trail_Marker", marker, .8f);
                    Check("AshRoad_Bandage_Knot", marker, 1.1f);
                    Check("AshRoad_Bandage", cloth, 1.1f);
                }

                // The three visible people beyond the gate belong to the same road.
                // Measure their actual rig roots, not animation-dependent body bounds.
                void InspectPeople(string phase)
                {
                    if (phase != "approach" && phase != "arrival-0") return;
                    var h = Game.Progression.Road;
                    if (h.Started || h.HunterHealth != 700 || h.TravelerRegion != 3 ||
                        Game.Progression.Companion.HasJoined)
                        errors.Add(phase + " unexpected encounter before reaching the hunter");
                    var scene = hero.gameObject.scene.GetRootGameObjects();
                    var frustum = GeometryUtility.CalculateFrustumPlanes(camera);
                    void Check(string name, Vector3 expected)
                    {
                        var roots = scene.SelectMany(root => root.GetComponentsInChildren<Transform>())
                            .Where(t => t.name == name && t.gameObject.activeInHierarchy).ToArray();
                        if (roots.Length != 1)
                        {
                            errors.Add(phase + " expected one road actor " + name + ", found " + roots.Length);
                            return;
                        }
                        var host = roots[0];
                        var meshes = host.GetComponentsInChildren<SkinnedMeshRenderer>()
                            .Where(r => r.enabled && !r.forceRenderingOff && r.sharedMesh != null &&
                                r.sharedMaterial != null && (camera.cullingMask & (1 << r.gameObject.layer)) != 0 &&
                                GeometryUtility.TestPlanesAABB(frustum, r.bounds)).ToArray();
                        var position = host.position;
                        TestContext.WriteLine($"ACTOR878 {phase} {name} at={position:F3} expected={expected:F3} meshes={meshes.Length}");
                        if ((position - expected).sqrMagnitude > .001f * .001f || meshes.Length == 0)
                            errors.Add(phase + " misplaced or invisible road actor " + name);
                        if (Game == village && host.GetComponentsInChildren<Collider>().Any(c => c.enabled))
                            errors.Add(phase + " passive actor obstructs the route " + name);
                    }
                    Check("ARE_Schlackengarde", new Vector3(4.15f, floor, offset - 1.02f));
                    Check("ARE_Road_Hunter", new Vector3(HunterEncounter.HunterX * .001f, floor + 1,
                        offset + HunterEncounter.HunterZ * .001f));
                    Check("ARE_Road_Witness", new Vector3(h.TravelerX * .001f, floor + 1,
                        offset + h.TravelerZ * .001f));
                }

                var fixedScenery = new VillageScenery878(camera);
                var originalGate = GameObject.Find("Hölzernes Nordtor");
                Assert.IsNotNull(originalGate);
                var basis = originalGate.transform.localToWorldMatrix;
                var lintel = originalGate.transform.Find("Geschnitzter Torbalken");
                Assert.IsNotNull(lintel);
                var beam = lintel.GetComponent<MeshRenderer>();
                Assert.IsNotNull(beam);
                Vector2? Offset(string phase)
                {
                    if (Game != village || Game.PlayerZmm > 21500)
                    {
                        CaptureGate(phase);
                        InspectAvenue(phase);
                        InspectContinuity(phase);
                        CheckRoadLamp(phase);
                        InspectPeople(phase);
                        InspectTrailMarker(phase);
                    }
                    var gate = GameObject.Find("Hölzernes Nordtor");
                    if (gate == null || !gate.scene.isLoaded || !gate.GetComponentsInChildren<MeshRenderer>()
                        .Any(r => r.enabled && !r.forceRenderingOff && r.sharedMaterial != null &&
                            (camera.cullingMask & (1 << r.gameObject.layer)) != 0 &&
                            r.TryGetComponent(out MeshFilter mesh) && mesh.sharedMesh != null))
                    {
                        errors.Add(phase + " missing visible north gate geometry");
                        return null;
                    }
                    fixedScenery.Check(phase, camera);
                    Assert.AreSame(originalGate, gate, phase + " replaced the northern gate");
                    Assert.AreEqual(basis, gate.transform.localToWorldMatrix, phase + " moved the northern gate");
                    Assert.IsTrue(beam != null && beam.enabled && beam.gameObject.activeInHierarchy &&
                        !beam.forceRenderingOff && beam.transform.IsChildOf(gate.transform), phase + " lost the gate beam");
                    GateLights(gate.transform, phase);
                    var delta = gate.transform.position - hero.position;
                    TestContext.WriteLine(phase + " frame=" + Time.frameCount + " tick=" + Game.CurrentTick +
                        " x=" + Game.PlayerXmm + " z=" + Game.PlayerZmm + " hero=" + hero.position.ToString("F3") +
                        " gate=" + gate.transform.position.ToString("F3") + " offset=" + delta.ToString("F3"));
                    return new Vector2(delta.x, delta.z);
                }
                void Advance()
                {
                    float correction = Game == village ? Mathf.Clamp((1450f - Game.PlayerXmm) / 620f, -.7f, .7f) : 0f;
                    Vector2 aim = new Vector2(correction, 1f).normalized;
                    float a = rig.ViewYaw * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
                    player.Phone.Stick(player.Layout, new Vector2(aim.x * c - aim.y * s, aim.x * s + aim.y * c));
                    player.Phone.Commit();
                }
                // The gate here has a clear line of sight. A straight walk
                // advances one 100 ms tick per frame. Starting a new shot used
                // to jump ahead of the hero, then pull backwards a frame later.
                Vector3 previousArm = default;
                int previousFrame = -1;
                void ObserveFollowArm(string phase, bool crossing)
                {
                    Vector3 arm = camera.transform.position - hero.position;
                    if (crossing)
                    {
                        Assert.AreEqual(previousFrame + 1, Time.frameCount, "sample consecutive game frames at the arch");
                        float change = Vector3.Distance(previousArm, arm);
                        TestContext.WriteLine(phase + " armDelta=" + change.ToString("F4") + " arm=" + arm.ToString("F3"));
                        if (change > (ArenaSimulation.PlayerSpeedMmPerTick + 1L) * .001f)
                            errors.Add(phase + " follow offset jumped by more than a full step at the open gate");
                    }
                    previousArm = arm;
                    previousFrame = Time.frameCount;
                }
                Vector2? last = null;
                long lastX = 0;
                for (int step = 0; step < 20 && Game == village; step++)
                {
                    last = Offset("approach");
                    ObserveFollowArm("approach", false);
                    lastX = Game.PlayerXmm;
                    Advance();
                    yield return null;
                    Assert.IsFalse(Game.GameOver || Busy || Read<bool>("_storageFault"));
                }
                Assert.IsTrue(Game != village && Game.Progression.EntryAct == 3, "the road must open through input");
                Assert.That(lastX, Is.InRange(1100L, 1750L), "keep a genuine off-centre approach");
                Assert.IsTrue(last.HasValue, "the village must include the original visible northern gate");
                for (int i = 0; i < 4; i++)
                {
                    Assert.IsTrue(camera.isActiveAndEnabled && camera.cullingMask != 0);
                    var current = Offset("arrival-" + i);
                    ObserveFollowArm("arrival-" + i, true);
                    if (last.HasValue && current.HasValue)
                    {
                        float metres = (current.Value - last.Value).magnitude;
                        TestContext.WriteLine("gate travel=" + metres.ToString("F3"));
                        // Held forward on the road. Permit even a full lateral step,
                        // plus one millimetre for the integer projection.
                        float lateral = Mathf.Abs(current.Value.x - last.Value.x);
                        TestContext.WriteLine("lateral=" + lateral.ToString("F3"));
                        if (lateral > (ArenaSimulation.PlayerSpeedMmPerTick + 1L) * .001f)
                            errors.Add("arrival-" + i + " forced " + lateral.ToString("F3") + " m lateral shift at the stationary gate");
                        if (metres > NeuroWaechter.PresentationToleranceMetres)
                            errors.Add("walking past the gate shifted it " + metres.ToString("F3") + " m relative to the hero in one frame");
                    }
                    last = current;
                    Advance();
                    yield return null;
                    Assert.IsTrue(Game.Progression.EntryAct == 3 && !Game.GameOver && !Busy && !Read<bool>("_storageFault"));
                }
                if (Game.PlayerZmm <= -21000L) errors.Add("a held stick must keep advancing on the road");
                Assert.IsEmpty(errors, string.Join("\n", errors));
            }
            finally
            {
                player.Phone.LiftAll();
                PlayerDevice.Scripted = old;
                if (camera != null) camera.targetTexture = previous;
                RenderTexture.ReleaseTemporary(walk);
            }
        }
    }

    public sealed partial class EntryJourneyRuntimeTests
    {
        internal static void VisitGateTriangles878(MeshRenderer surface, System.Action<Vector3, Vector3, Vector3> visit)
            => ReadRenderedFaces(surface, visit);
    }
}
#endif
