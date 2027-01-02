using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>Real Unity camera input boundary; touch samples are explicit test inputs, not device evidence.</summary>
    [Category("Presentation")]
    public sealed class ArenaCameraRigTests
    {
        private GameObject _hero, _camera;
        private ArenaCameraRig _rig;

        [SetUp] public void Setup()
        {
            _hero = new GameObject("Camera test hero");
            _camera = new GameObject("Camera test projection");
            _rig = _camera.AddComponent<ArenaCameraRig>();
            _rig.Configure(_hero.transform, true);
        }

        [TearDown] public void Cleanup()
        {
            Object.DestroyImmediate(_camera);
            Object.DestroyImmediate(_hero);
        }

        [Test]
        public void WorldTapIsConsumedOnceWithoutStealingOrbitOrPinch()
        {
            var consume = typeof(ArenaCameraRig).GetMethod("TryConsumeWorldTap", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            bool Take(out int id)
            {
                object[] args = { -1, Vector2.zero };
                bool result = (bool)consume.Invoke(_rig, args); id = (int)args[0]; return result;
            }
            void TouchFrame(int id, TouchPhase phase, Vector2 p, bool free = true)
            { _rig.BeginTouchFrame(); _rig.ObserveTouch(id, phase, p, free); _rig.EndTouchFrame(); }
            Vector2 start = new Vector2(400f, 200f);
            TouchFrame(9, TouchPhase.Began, start); Assert.IsFalse(Take(out _));
            TouchFrame(9, TouchPhase.Ended, start); Assert.IsTrue(Take(out int tapId)); Assert.AreEqual(9, tapId); Assert.IsFalse(Take(out _));
            float yaw = _rig.Yaw;
            TouchFrame(9, TouchPhase.Began, start);
            TouchFrame(9, TouchPhase.Moved, start + Vector2.right * 30f);
            TouchFrame(9, TouchPhase.Ended, start + Vector2.right * 30f);
            Assert.IsFalse(Take(out _)); Assert.AreNotEqual(yaw, _rig.Yaw, "Real orbit still turns the same camera");
            TouchFrame(9, TouchPhase.Began, start);
            TouchFrame(9, TouchPhase.Canceled, start); Assert.IsFalse(Take(out _));
            TouchFrame(9, TouchPhase.Began, start);
            TouchFrame(9, TouchPhase.Ended, start, false); Assert.IsFalse(Take(out _));
            TouchFrame(9, TouchPhase.Began, start);
            _rig.BeginTouchFrame(); _rig.EndTouchFrame(); Assert.IsFalse(Take(out _));
            TouchFrame(9, TouchPhase.Ended, start); Assert.IsFalse(Take(out _));
            _rig.BeginTouchFrame(); _rig.ObserveTouch(9, TouchPhase.Began, start, true);
            _rig.ObserveTouch(7, TouchPhase.Began, start + Vector2.right * 100f, true); _rig.EndTouchFrame();
            float before = _rig.Distance;
            _rig.BeginTouchFrame(); _rig.ObserveTouch(9, TouchPhase.Moved, start - Vector2.right * 50f, true);
            _rig.ObserveTouch(7, TouchPhase.Stationary, start + Vector2.right * 100f, true); _rig.EndTouchFrame();
            Assert.Less(_rig.Distance, before, "Actual pinch still zooms");
            _rig.BeginTouchFrame(); _rig.ObserveTouch(9, TouchPhase.Ended, start, true);
            _rig.ObserveTouch(7, TouchPhase.Ended, start + Vector2.right * 100f, true); _rig.EndTouchFrame();
            Assert.IsFalse(Take(out _), "No pinch participant becomes a selection on release");
        }

        [Test]
        public void SlowWallApproachAndRetreatKeepTheElevatedEyeContinuous()
        {
            var lens = _camera.GetComponent<Camera>();
            lens.fieldOfView = 48f;
            lens.aspect = 1.6f;
            lens.nearClipPlane = .12f;
            var frame = new GameObject("Rear wall clearance");
            try
            {
                var setFrame = typeof(ArenaCameraRig).GetMethod("SetExteriorOrigin",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                setFrame.Invoke(_rig, new object[] { frame.transform });
                var wall = new Bounds(new Vector3(0, 1, -2f), new Vector3(5, 9, 1));
                _rig.SetOccluders(new[] { wall });
                _hero.transform.position = Vector3.forward * .12f;
                _rig.SnapToTarget();
                _rig.SetContext(true, false, false, Vector3.zero);
                for (int i = 0; i < 10; i++) _rig.AdvancePresentation(.1f);
                var previous = lens.transform.position;
                for (int i = 1; i <= 48; i++)
                {
                    _hero.transform.position = Vector3.forward * (.12f - Mathf.Min(i, 48 - i) * .01f);
                    _rig.AdvancePresentation(.1f);
                    var eye = lens.transform.position;
                    Assert.Greater(eye.z, wall.max.z);
                    foreach (float height in new[] { -1.05f, 0f, ArenaCameraRig.HeadHeight })
                    {
                        var point = lens.WorldToViewportPoint(_hero.transform.position + Vector3.up * height);
                        Assert.Greater(point.z, lens.nearClipPlane);
                        Assert.That(point.y, Is.InRange(.039f, .961f));
                    }
                    Assert.Less(Vector3.Distance(eye, previous), .10f, $"Camera jump on step {i}");
                    previous = eye;
                }
            }
            finally { Object.DestroyImmediate(frame); }
        }

        [TestCase(.15f, 0f)]
        [TestCase(.9f, 90f)]
        [TestCase(1.7f, 180f)]
        public void WalkingAgainstARearWallKeepsFeetAndHeadVisible(float clearance, float turn)
        {
            var lens = _camera.GetComponent<Camera>();
            lens.fieldOfView = 48f;
            lens.nearClipPlane = .12f;
            lens.aspect = 1.6f;
            var chart = new GameObject("Walking frame");
            try
            {
                chart.transform.SetPositionAndRotation(new Vector3(45, 5, -32), Quaternion.Euler(0f, turn, 0f));
                _hero.transform.SetPositionAndRotation(chart.transform.position, chart.transform.rotation);
                var setFrame = typeof(ArenaCameraRig).GetMethod("SetExteriorOrigin",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.IsNotNull(setFrame);
                setFrame.Invoke(_rig, new object[] { chart.transform });
                var wall = new Bounds(new Vector3(0, 1, -clearance - .5f), new Vector3(5, 9, 1));
                _rig.SetOccluders(new[] { wall });
                _rig.SnapToTarget();
                _rig.SetContext(true, false, false, Vector3.zero);
                for (int frame = 0; frame < 5; frame++)
                {
                    _hero.transform.position = chart.transform.TransformPoint(new Vector3(frame * .12f, 0, 0));
                    _rig.AdvancePresentation(.1f);
                    var eye = chart.transform.InverseTransformPoint(lens.transform.position);
                    Assert.Greater(eye.z, wall.max.z, "Camera crossed the wall");
                    Assert.Less(Mathf.Abs(Mathf.DeltaAngle(0f, _rig.ViewYaw)), .01f);
                    Assert.AreEqual(48f, lens.fieldOfView);
                    foreach (float height in new[] { -1.05f, 0f, ArenaCameraRig.HeadHeight })
                    {
                        Vector3 p = lens.WorldToViewportPoint(_hero.transform.position + Vector3.up * height);
                        Assert.Greater(p.z, lens.nearClipPlane, "Body behind the lens");
                        Assert.That(p.y, Is.InRange(.039f, .961f), $"Height {height} lost at {clearance} m");
                        Assert.That(p.x, Is.InRange(.039f, .961f));
                    }
                }
            }
            finally { Object.DestroyImmediate(chart); }
        }

        [TestCase(.15f, 0f)]
        [TestCase(.9f, 90f)]
        [TestCase(1.7f, 180f)]
        [TestCase(2.5f, 270f)]
        public void ReleasingTravelInputAtAWallKeepsTheWalkerVisibleThroughIdle(float clearance, float turn)
        {
            var lens = _camera.GetComponent<Camera>();
            lens.fieldOfView = 48f;
            lens.nearClipPlane = .12f;
            lens.aspect = 1.6f;
            var frame = new GameObject("Exterior stop");
            try
            {
                var origin = frame.transform;
                origin.SetPositionAndRotation(new Vector3(45, 5, -32), Quaternion.Euler(0, turn, 0));
                _hero.transform.SetPositionAndRotation(origin.position, origin.rotation);
                var setFrame = typeof(ArenaCameraRig).GetMethod("SetExteriorOrigin",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.IsNotNull(setFrame);
                setFrame.Invoke(_rig, new object[] { origin });
                var wall = new Bounds(new Vector3(0, 1, -clearance - .5f), new Vector3(5, 9, 1));
                _rig.SetOccluders(new[] { wall });
                _rig.SnapToTarget();

                void CheckView(int step)
                {
                    var eye = origin.InverseTransformPoint(lens.transform.position);
                    Assert.Greater(eye.z, wall.max.z, "Lens crossed the wall");
                    Assert.Less(Mathf.Abs(Mathf.DeltaAngle(0, _rig.ViewYaw)), .01f, "Navigation turned");
                    foreach (float height in new[] { -1.05f, 0f, ArenaCameraRig.HeadHeight })
                    {
                        var point = lens.WorldToViewportPoint(_hero.transform.position + Vector3.up * height);
                        string detail = $"Step {step}, height {height}, clearance {clearance}, framing {_rig.Framing}";
                        Assert.Greater(point.z, lens.nearClipPlane, detail);
                        Assert.That(point.x, Is.InRange(.039f, .961f), detail);
                        Assert.That(point.y, Is.InRange(.039f, .961f), detail);
                    }
                }

                _rig.SetContext(true, false, false, Vector3.zero);
                _hero.transform.position = origin.TransformPoint(Vector3.right * .12f);
                _rig.AdvancePresentation(.1f);
                CheckView(0);
                _rig.SetContext(false, false, false, Vector3.zero);
                for (int step = 1; step <= 20; step++)
                {
                    _rig.AdvancePresentation(.1f);
                    CheckView(step);
                }
                Assert.AreEqual(HeroFraming.Idle, _rig.Framing);
                _rig.SetContext(true, false, false, Vector3.zero);
                _hero.transform.position = origin.position;
                _rig.AdvancePresentation(.1f);
                CheckView(21);
                Assert.AreEqual(HeroFraming.Travel, _rig.Framing);

                _rig.SetOccluders(null);
                for (int i = 0; i < 30; i++) _rig.AdvancePresentation(.1f);
                Assert.Less(origin.InverseTransformPoint(lens.transform.position).z, -3.5f,
                    "A cleared wall must release the close view");
            }
            finally { Object.DestroyImmediate(frame); }
        }

        // The game removes the exterior transform for each native update and
        // reapplies it before LateUpdate. A stop has to survive that round trip.
        [TestCase(.9f, 90f, 10, false)]
        [TestCase(2.5f, 180f, 10, false)]
        [TestCase(.9f, 0f, 60, true)]
        public void StoppedWalkerStaysInViewAcrossExteriorUpdates(float clearance, float turn, int hz, bool delayedWall)
        {
            const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic;
            var begin = typeof(ArenaRuntime).GetMethod("BeginExteriorUpdate", hidden);
            var attach = typeof(ArenaCameraRig).GetMethod("SetExteriorOrigin", hidden);
            Assert.IsNotNull(begin);
            Assert.IsNotNull(attach);
            var host = new GameObject("Exterior update owner");
            host.SetActive(false); // Only exercise the projection. Never open a save slot.
            var origin = new GameObject("Exterior stop frame").transform;
            try
            {
                var runtime = host.AddComponent<ArenaRuntime>();
                typeof(ArenaRuntime).GetField("_cameraRig", hidden).SetValue(runtime, _rig);
                typeof(ArenaRuntime).GetField("_exteriorOrigin", hidden).SetValue(runtime, origin);
                var lens = _camera.GetComponent<Camera>();
                lens.fieldOfView = 48f;
                lens.nearClipPlane = .12f;
                lens.aspect = 1.6f;
                var wall = new Bounds(new Vector3(0, 1, -clearance - .5f), new Vector3(5, 9, 1));
                var position = new Vector3(45, 5, -32);
                var rotation = Quaternion.Euler(0, turn, 0);
                _hero.transform.SetParent(origin, false);
                void Display()
                {
                    origin.SetPositionAndRotation(position, rotation);
                    attach.Invoke(_rig, new object[] { origin });
                }
                Display();
                if (!delayedWall) _rig.SetOccluders(new[] { wall });
                _rig.SnapToTarget();

                for (int i = 0; i <= 3 * hz; i++)
                {
                    begin.Invoke(runtime, null);
                    Assert.AreEqual(Vector3.zero, origin.position);
                    Assert.AreEqual(Quaternion.identity, origin.rotation);
                    if (i == 0) _hero.transform.position = Vector3.right * .12f;
                    if (delayedWall && i == 2 * hz) _rig.SetOccluders(new[] { wall });
                    _rig.SetContext(i == 0, false, false, Vector3.zero);
                    Display();
                    _rig.AdvancePresentation(1f / hz);

                    var eye = origin.InverseTransformPoint(lens.transform.position);
                    if (!delayedWall || i >= 2 * hz) Assert.Greater(eye.z, wall.max.z, "Wall crossed");
                    Assert.Less(Mathf.Abs(Mathf.DeltaAngle(0f, _rig.ViewYaw)), .01f);
                    foreach (float height in new[] { -1.05f, 0f, ArenaCameraRig.HeadHeight })
                    {
                        var point = lens.WorldToViewportPoint(_hero.transform.position + Vector3.up * height);
                        string detail = $"Exterior update {i}, height {height}, {_rig.Framing}, view {point:F4}";
                        Assert.Greater(point.z, lens.nearClipPlane, detail);
                        Assert.That(point.x, Is.InRange(.039f, .961f), detail);
                        Assert.That(point.y, Is.InRange(.039f, .961f), detail);
                    }
                }
                Assert.AreEqual(HeroFraming.Idle, _rig.Framing);
            }
            finally
            {
                _hero.transform.SetParent(null, true);
                Object.DestroyImmediate(origin.gameObject);
                Object.DestroyImmediate(host);
            }
        }

        // The viewport can contain a point that is behind stone. Use the real
        // scenery scan and the cube's collider as an independent line-of-sight check.
        [TestCase("parapet", 0f, 0)]
        [TestCase("parapet", 90f, 16)]
        [TestCase("pier", 180f, 0)]
        [TestCase("pier", 270f, 16)]
        [TestCase("solid", 90f, 0)]
        [TestCase("hidden", 0f, 0)]
        [TestCase("shadows", 90f, 0)]
        [TestCase("excluded", 180f, 0)]
        public void ExteriorCameraKeepsTheWalkerClearOfVisibleStone(string surface, float turn, int appear)
        {
            const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic;
            var begin = typeof(ArenaRuntime).GetMethod("BeginExteriorUpdate", hidden);
            var refresh = typeof(ArenaRuntime).GetMethod("RefreshCameraOccluders", hidden);
            var attach = typeof(ArenaCameraRig).GetMethod("SetExteriorOrigin", hidden);
            var host = new GameObject("Exterior sight owner");
            host.SetActive(false); // Bind only the camera projection, without opening a save.
            var origin = new GameObject("Exterior sight frame").transform;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var runtime = host.AddComponent<ArenaRuntime>();
                var lens = _camera.GetComponent<Camera>();
                lens.fieldOfView = 48f;
                lens.nearClipPlane = .12f;
                lens.aspect = 1.6f;
                typeof(ArenaRuntime).GetField("_camera", hidden).SetValue(runtime, lens);
                typeof(ArenaRuntime).GetField("_cameraRig", hidden).SetValue(runtime, _rig);
                typeof(ArenaRuntime).GetField("_exteriorOrigin", hidden).SetValue(runtime, origin);
                var scenery = (System.Collections.Generic.List<Transform>)typeof(ArenaRuntime)
                    .GetField("_chapterScenery", hidden).GetValue(runtime);
                scenery.Add(wall.transform);
                var stone = wall.GetComponent<BoxCollider>();
                var face = wall.GetComponent<MeshRenderer>();
                float top = surface == "parapet" ? 1.6f : 4f;
                wall.transform.SetParent(origin, false);
                wall.transform.localPosition = new Vector3(surface == "pier" ? .46f : 0f, top * .5f, -1.35f);
                wall.transform.localScale = new Vector3(surface == "pier" ? 1f : 4f, top, .32f);
                if (surface == "hidden") face.forceRenderingOff = true;
                if (surface == "shadows") face.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                if (surface == "excluded") lens.cullingMask &= ~(1 << wall.layer);
                bool drawn = surface == "parapet" || surface == "pier" || surface == "solid";
                _hero.transform.SetParent(origin, false);
                _hero.transform.localPosition = Vector3.up * 1.05f;
                wall.SetActive(false);
                bool Hits(Vector3 from, Vector3 to)
                {
                    var delta = to - from;
                    return stone.Raycast(new Ray(from, delta.normalized), out _, delta.magnitude);
                }

                for (int i = 0; i <= 21; i++)
                {
                    begin.Invoke(runtime, null);
                    if (i == appear) wall.SetActive(true);
                    if (i == 0 || i == appear) refresh.Invoke(runtime, null);
                    if (i == 0) _rig.SnapToTarget();
                    _rig.SetContext(i == 0, false, false, Vector3.zero);
                    origin.SetPositionAndRotation(new Vector3(45, 5, -32), Quaternion.Euler(0, turn, 0));
                    attach.Invoke(_rig, new object[] { origin });
                    _rig.AdvancePresentation(.1f);
                    if (i < appear) continue;
                    Physics.SyncTransforms();
                    var eye = lens.transform.position;
                    var pivot = _hero.transform.position;
                    var nominal = origin.TransformPoint(new Vector3(0f, 1.65f, 0f) +
                        Quaternion.Euler(12f, 0f, 0f) * Vector3.back * 4.2f);
                    Assert.IsTrue(Hits(nominal, pivot), "The control must put the cube between the eye and torso");
                    if (!drawn)
                    {
                        Assert.Less(origin.InverseTransformPoint(eye).z, -3.25f, "Invisible stone moved the lens");
                        continue;
                    }
                    Assert.IsFalse(stone.bounds.Contains(eye));
                    Assert.Less(Mathf.Abs(Mathf.DeltaAngle(0f, _rig.ViewYaw)), .01f);
                    foreach (float h in new[] { ArenaCameraRig.HeadHeight, 0f, -1.05f })
                    {
                        var landmark = pivot + Vector3.up * h;
                        var point = lens.WorldToViewportPoint(landmark);
                        string detail = $"{surface} at update {i}, height {h}, view {point:F4}";
                        Assert.Greater(point.z, lens.nearClipPlane, detail);
                        Assert.That(point.x, Is.InRange(.039f, .961f), detail);
                        Assert.That(point.y, Is.InRange(.039f, .961f), detail);
                        Assert.IsFalse(Hits(eye, landmark), "Stone hides " + detail);
                    }
                }
                Assert.AreEqual(HeroFraming.Idle, _rig.Framing);
            }
            finally
            {
                _hero.transform.SetParent(null, true);
                Object.DestroyImmediate(origin.gameObject);
                Object.DestroyImmediate(host);
            }
        }

        [TestCase(10)]
        [TestCase(60)]
        public void StationaryExteriorWalkerRechecksTheViewWhenOccludersRefresh(int hz)
        {
            var lens = _camera.GetComponent<Camera>();
            lens.fieldOfView = 48f;
            lens.nearClipPlane = .12f;
            lens.aspect = 1.6f;
            var frame = new GameObject("Exterior occluder refresh");
            try
            {
                var setFrame = typeof(ArenaCameraRig).GetMethod("SetExteriorOrigin",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.IsNotNull(setFrame);
                setFrame.Invoke(_rig, new object[] { frame.transform });
                var wall = new Bounds(new Vector3(0, 1, -1.4f), new Vector3(5, 9, 1));
                _rig.SetOccluders(new[] { wall });
                _rig.SnapToTarget();
                _rig.SetContext(true, false, false, Vector3.zero);
                _hero.transform.position = Vector3.right * .12f;
                _rig.AdvancePresentation(1f / hz);
                _rig.SetContext(false, false, false, Vector3.zero);

                void Hold(string phase, bool obstructed)
                {
                    for (int i = 0; i < 3 * hz; i++)
                    {
                        _rig.AdvancePresentation(1f / hz);
                        if (obstructed) Assert.Greater(lens.transform.position.z, wall.max.z);
                        var body = _hero.transform.position;
                        foreach (float h in new[] { -1.05f, 0f, ArenaCameraRig.HeadHeight })
                        {
                            var v = lens.WorldToViewportPoint(body + Vector3.up * h);
                            var message = $"{phase} at {hz} Hz, frame {i}, height {h}, {_rig.Framing}";
                            Assert.Greater(v.z, lens.nearClipPlane, message);
                            Assert.That(v.x, Is.InRange(.039f, .961f), message);
                            Assert.That(v.y, Is.InRange(.039f, .961f), message);
                        }
                    }
                    Assert.AreEqual(HeroFraming.Idle, _rig.Framing);
                    Assert.Less(Mathf.Abs(Mathf.DeltaAngle(0f, _rig.ViewYaw)), .01f);
                }

                Hold("blocked", true);
                _rig.SetOccluders(null);
                Hold("unobstructed", false);
                Assert.Less(lens.transform.position.z, -3.3f, "Idle must release the elevated view");
                _rig.SetOccluders(new[] { wall });
                Hold("blocked again without input", true);
            }
            finally { Object.DestroyImmediate(frame); }
        }

        [TestCase("manual")]
        [TestCase("orbit")]
        [TestCase("dialogue")]
        [TestCase("combat")]
        [TestCase("cinematic")]
        [TestCase("snap")]
        public void AStoppedWalkerYieldsTheCameraToTheNextShot(string owner)
        {
            var lens = _camera.GetComponent<Camera>();
            lens.fieldOfView = 48f;
            lens.nearClipPlane = .12f;
            lens.aspect = 1.6f;
            var frame = new GameObject("Exterior camera control");
            try
            {
                var setFrame = typeof(ArenaCameraRig).GetMethod("SetExteriorOrigin",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.IsNotNull(setFrame);
                setFrame.Invoke(_rig, new object[] { frame.transform });
                _rig.SetOccluders(new[] { new Bounds(new Vector3(0, 1, -1.4f), new Vector3(5, 9, 1)) });
                _rig.SnapToTarget();
                _rig.SetContext(true, false, false, Vector3.zero);
                _rig.AdvancePresentation(.1f);
                _rig.SetContext(false, false, false, Vector3.zero);
                _rig.AdvancePresentation(.1f);
                Assert.Greater(lens.transform.position.y, 2f, "Exercise the elevated stop");

                var expected = HeroFraming.Travel;
                switch (owner)
                {
                    case "manual":
                        _rig.ZoomSteps(1f);
                        expected = HeroFraming.Manual;
                        break;
                    case "orbit":
                        _rig.Orbit(new Vector2(12, 0));
                        break;
                    case "dialogue":
                        _rig.SetContext(false, false, true, Vector3.right);
                        expected = HeroFraming.Dialogue;
                        break;
                    case "combat":
                        _rig.SetContext(false, true, false, Vector3.zero);
                        expected = HeroFraming.Combat;
                        break;
                    case "cinematic":
                        var eye = new Vector3(2, 1, 1);
                        _rig.SetCinematic(Vector3.zero, eye);
                        _rig.AdvancePresentation(.1f);
                        Assert.Less(Vector3.Distance(lens.transform.position, eye), .001f);
                        _rig.ClearCinematic();
                        break;
                    case "snap":
                        _rig.SnapToTarget();
                        break;
                    default: Assert.Fail(owner); break;
                }
                _rig.AdvancePresentation(.1f);
                Assert.AreEqual(expected, _rig.Framing);
                Assert.Less(lens.transform.position.y, 1.5f, "Previous wall view leaked into " + owner);
                Assert.Greater(lens.transform.position.z, -.9f, "Lens crossed the wall");
            }
            finally { Object.DestroyImmediate(frame); }
        }

        [Test]
        public void AVisibleGroundPointCannotCertifyTheWholeWalkingHero()
        {
            var lens = _camera.GetComponent<Camera>();
            lens.fieldOfView = 48f;
            lens.aspect = 1.6f;
            lens.nearClipPlane = .12f;
            lens.farClipPlane = 40f;
            var pivot = _hero.transform.position;
            var foot = pivot - Vector3.up * 1.05f;
            var head = pivot + Vector3.up * ArenaCameraRig.HeadHeight;
            var left = foot + Vector3.left * .2f;
            var right = foot + Vector3.right * .2f;
            lens.transform.SetPositionAndRotation(pivot + new Vector3(0, -.75f, -2), Quaternion.identity);
            Assert.IsTrue(ExteriorBodyFrame878.Contains(lens, lens.WorldToViewportPoint(foot)));
            Assert.IsTrue(ExteriorBodyFrame878.Contains(lens, lens.WorldToViewportPoint(pivot)));
            Assert.Greater(lens.WorldToViewportPoint(head).y, 1f);
            Assert.IsFalse(ExteriorBodyFrame878.Fits(lens, foot, pivot, head, left, right));

            lens.transform.position = pivot + new Vector3(0, -.25f, -3);
            Assert.IsTrue(ExteriorBodyFrame878.Fits(lens, foot, pivot, head, left, right));
            var eye = lens.transform.position;
            Assert.IsFalse(ExteriorBodyFrame878.Fits(lens, foot, pivot, eye - Vector3.forward, left, right));
            Assert.IsFalse(ExteriorBodyFrame878.Fits(lens, foot, eye + Vector3.forward * .02f, head, left, right));
            Assert.IsFalse(ExteriorBodyFrame878.Fits(lens, foot, pivot, head, left + Vector3.left * 20, right));
            Assert.IsFalse(ExteriorBodyFrame878.Fits(lens, foot, pivot, head, left, eye + Vector3.forward * 41));
            Assert.IsFalse(ExteriorBodyFrame878.Contains(lens, new Vector3(.5f, float.NaN, 1)));
        }

        [Test] public void NearbyWallCannotPushCameraPastItsFirstIntersection()
        {
            var wall = new Bounds(new Vector3(0, 1, -.6f), new Vector3(2, 6, .1f));
            var ray = new Ray(_rig.FocusPoint, Quaternion.Euler(12, 0, 0) * Vector3.back);
            Assert.IsTrue(wall.IntersectRay(ray, out float hit));
            Assert.Less(hit, .8f);
            _rig.SetOccluders(new[] { wall });
            _rig.SnapToTarget();
            Assert.Less(Vector3.Distance(_camera.transform.position, _rig.FocusPoint), hit);
        }

        [Test] public void ExteriorWallKeepsTheHeadAndTorsoWhenTheWholeCapsuleCannotFit()
        {
            var lens = _camera.GetComponent<Camera>();
            lens.fieldOfView = 48f;
            lens.nearClipPlane = .12f;
            var origin = new GameObject("Exterior court frame");
            try
            {
                var setFrame = typeof(ArenaCameraRig).GetMethod("SetExteriorOrigin",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.IsNotNull(setFrame);
                setFrame.Invoke(_rig, new object[] { origin.transform });
                var wall = new Bounds(new Vector3(0, 1, -1.25f), new Vector3(4, 6, .1f));
                _rig.SetOccluders(new[] { wall });
                _rig.SnapToTarget();
                var eye = lens.transform.position;
                Assert.Greater(eye.z, wall.max.z);
                Assert.Less(eye.z, -.8f, "Must exercise the close wall");
                Assert.AreEqual(0f, _rig.ViewYaw, .001f);
                Assert.AreEqual(48f, lens.fieldOfView);
                void CheckTorso()
                {
                    foreach (float height in new[] { 0f, .12f, ArenaCameraRig.HeadHeight })
                    {
                        Vector3 point = lens.WorldToViewportPoint(_hero.transform.position + Vector3.up * height);
                        Assert.Greater(point.z, lens.nearClipPlane);
                        Assert.That(point.y, Is.InRange(.1f, .9f), "Body height " + height);
                    }
                }
                CheckTorso();
                // Here even the head and pivot span more than the central 60%.
                wall.center = new Vector3(0, 1, -1f);
                _rig.SetOccluders(new[] { wall });
                _rig.SnapToTarget();
                Assert.Greater(lens.transform.position.z, wall.max.z);
                Assert.Less(lens.transform.position.z, -.65f);
                CheckTorso();

                // With more room, keep the full-height walking view, including the ground.
                wall.center = new Vector3(0, 1, -3.8f);
                _rig.SetOccluders(new[] { wall });
                _rig.SnapToTarget();
                foreach (float height in new[] { -1.05f, 1.05f })
                    Assert.That(lens.WorldToViewportPoint(_hero.transform.position + Vector3.up * height).y,
                        Is.InRange(.059f, .941f));

                // The station is translated and faces across the world axes.
                // Occluders still use local coordinates, the hero and lens do not.
                origin.transform.SetPositionAndRotation(new Vector3(456f, 12f, 530f), Quaternion.Euler(0f, 90f, 0f));
                _hero.transform.position = origin.transform.position;
                wall.center = new Vector3(0, 1, -2f);
                _rig.SetOccluders(new[] { wall });
                _rig.SnapToTarget();
                var localEye = origin.transform.InverseTransformPoint(lens.transform.position);
                Assert.That(localEye.z, Is.InRange(wall.max.z, -1.5f));
                CheckTorso();
                foreach (float height in new[] { 0f, ArenaCameraRig.HeadHeight })
                {
                    var point = lens.WorldToViewportPoint(_hero.transform.position + Vector3.up * height);
                    Assert.AreEqual(.5f, point.x, .001f);
                }
                // Here the crown fits but the feet do not. Losing the upper
                // limit would send the crown above the viewport.
                var top = lens.WorldToViewportPoint(_hero.transform.position + Vector3.up * 1.05f);
                Assert.Greater(top.z, lens.nearClipPlane);
                Assert.AreEqual(.94f, top.y, .001f);
            }
            finally { Object.DestroyImmediate(origin); }
        }

        [Test] public void LegacyResetRestoresTheDefaultHeadingAfterOrbit()
        {
            _rig.Configure(_hero.transform, false);
            _rig.Orbit(new Vector2(100f, 70f));
            Assert.AreNotEqual(0f, _rig.Yaw);
            _rig.ResetZoom();
            _rig.SnapToTarget();
            Assert.AreEqual(0f, _rig.Yaw, .001f);
            Assert.AreEqual(52f, _camera.transform.eulerAngles.x, .01f);
            Assert.AreEqual(22f, _rig.Distance);
        }

        [Test] public void ContextFramesIdleMotionAndDangerWithoutOverridingManualZoom()
        {
            _rig.SetContext(false, false, false, Vector3.zero);
            for (int i = 0; i < 35; i++) _rig.AdvancePresentation(.1f);
            Assert.AreEqual(HeroFraming.Idle, _rig.Framing);
            Assert.AreEqual(3.4f, Vector3.Distance(_camera.transform.position, _rig.FocusPoint), .01f);
            _rig.SetContext(false, true, true, Vector3.right);
            for (int i = 0; i < 15; i++) _rig.AdvancePresentation(.1f);
            Assert.AreEqual(HeroFraming.Combat, _rig.Framing, "Danger takes priority over dialogue and stillness.");
            Assert.AreEqual(5.4f, Vector3.Distance(_camera.transform.position, _rig.FocusPoint), .01f);
            _rig.ZoomSteps(1); Assert.AreEqual(4.59f, _rig.Distance, .01f, "Manual input starts from the displayed framing.");
            _rig.SetContext(false, false, true, Vector3.right);
            for (int i = 0; i < 35; i++) _rig.AdvancePresentation(.1f);
            Assert.AreEqual(HeroFraming.Manual, _rig.Framing); Assert.IsFalse(_rig.Automatic);
            _rig.SnapToTarget(); Assert.AreEqual(4.59f, _rig.Distance, .01f);
            _rig.ResetZoom(); _rig.SetContext(true, false, true, Vector3.right);
            for (int i = 0; i < 15; i++) _rig.AdvancePresentation(.1f);
            Assert.AreEqual(HeroFraming.Travel, _rig.Framing, "Walking exits the cinematic even while speech continues.");
            Assert.AreEqual(4.2f, Vector3.Distance(_camera.transform.position, _rig.FocusPoint), .01f);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void WardenFramingKeepsBothFightersInViewAndRespectsZoom(bool entryProfile)
        {
            _hero.transform.position = Vector3.up * 1.05f;
            _rig.Configure(_hero.transform, entryProfile);
            var lens = _camera.GetComponent<Camera>();
            lens.aspect = 16f / 9f;
            lens.fieldOfView = 48f;
            float radius = ArenaSimulation.EmberPulseRadiusMm * .001f;

            foreach (Vector3 direction in new[] { Vector3.right, Vector3.back, Vector3.forward })
            {
                Vector3 floor = direction * 9.5f;
                _rig.SetContext(false, true, false, Vector3.zero, new Bounds(floor, new Vector3(2f * radius, 0f, 2f * radius)));
                for (int i = 0; i < 30; i++) _rig.AdvancePresentation(.1f);
                Assert.AreEqual(HeroFraming.Combat, _rig.Framing);
                Assert.AreEqual(0f, _rig.Yaw, .001f, "Framing must preserve camera-relative controls.");
                AssertInViewport(lens, _hero.transform.position + Vector3.up);
                AssertInViewport(lens, _hero.transform.position + Vector3.down);
                AssertInViewport(lens, floor + Vector3.up * 2f);
                for (int i = 0; i < 16; i++)
                    AssertInViewport(lens, floor + Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward * radius);
            }
            float automatic = Vector3.Distance(_camera.transform.position, _rig.FocusPoint);
            _rig.ZoomSteps(1);
            float chosen = _rig.Distance;
            Assert.Less(chosen, automatic);
            for (int i = 0; i < 30; i++) _rig.AdvancePresentation(.1f);
            Assert.AreEqual(HeroFraming.Manual, _rig.Framing);
            Assert.AreEqual(chosen, Vector3.Distance(_camera.transform.position, _rig.FocusPoint), .01f);
            _rig.SnapToTarget();
            Assert.AreEqual(chosen, _rig.Distance, .001f);
        }

        private static void AssertInViewport(Camera lens, Vector3 world)
        {
            Vector3 screen = lens.WorldToViewportPoint(world);
            Assert.Greater(screen.z, 0f, world.ToString());
            Assert.That(screen.x, Is.InRange(.01f, .99f), world.ToString());
            Assert.That(screen.y, Is.InRange(.01f, .99f), world.ToString());
        }

        /// <summary>The entry camera stands low behind the hero and looks at the head, not down from above.</summary>
        [Test] public void EntryFramingIsACloseViewFromBehindTheHero()
        {
            _hero.transform.position = new Vector3(3f, 1.05f, -2f);
            _rig.Configure(_hero.transform, true);
            Vector3 head = _hero.transform.position + Vector3.up * ArenaCameraRig.HeadHeight;
            Assert.AreEqual(0f, Vector3.Distance(head, _rig.FocusPoint), .001f);
            Assert.AreEqual(4.2f, Vector3.Distance(_camera.transform.position, head), .001f);
            Assert.AreEqual(12f, _camera.transform.eulerAngles.x, .01f);
            Assert.Less(_camera.transform.position.z, _hero.transform.position.z - 4f, "The camera starts behind a north-facing hero.");
            Assert.AreEqual(_hero.transform.position.x, _camera.transform.position.x, .001f);
            Assert.Less(_camera.transform.position.y, 3f, "A third-person camera stays near head height.");
        }

        /// <summary>One finger on free world space turns and tilts the view without touching the zoom.</summary>
        [Test] public void OneFingerDragTurnsAndTiltsTheView()
        {
            _rig.SetContext(true, false, false, Vector3.zero);
            _rig.BeginTouchFrame();
            _rig.ObserveTouch(5, TouchPhase.Began, new Vector2(400f, 200f), true);
            _rig.EndTouchFrame();
            Assert.AreEqual(0f, _rig.Yaw, "Touching down alone must not move the view.");
            _rig.BeginTouchFrame();
            _rig.ObserveTouch(5, TouchPhase.Moved, new Vector2(500f, 250f), true);
            _rig.EndTouchFrame();
            _rig.AdvancePresentation(.02f);
            Assert.AreEqual(32f, _rig.Yaw, .01f, "Dragging right looks right.");
            Assert.AreEqual(22f, _camera.transform.eulerAngles.x, .5f, "Dragging down raises the camera at once.");
            Assert.AreEqual(4.2f, _rig.Distance); Assert.IsTrue(_rig.Automatic);
            Vector3 forward = _camera.transform.forward; forward.y = 0f; forward.Normalize();
            Assert.AreEqual(Mathf.Sin(32f * Mathf.Deg2Rad), forward.x, .001f);
            Assert.AreEqual(Mathf.Cos(32f * Mathf.Deg2Rad), forward.z, .001f);
            Assert.AreEqual(4.2f, Vector3.Distance(_camera.transform.position, _rig.FocusPoint), .01f);
            _rig.BeginTouchFrame();
            _rig.ObserveTouch(5, TouchPhase.Moved, new Vector2(500f, 5000f), true);
            _rig.EndTouchFrame();
            for (int i = 0; i < 20; i++) _rig.AdvancePresentation(.1f);
            Assert.Greater(_camera.transform.eulerAngles.x, 60f);
            Assert.LessOrEqual(_camera.transform.eulerAngles.x, 70.01f, "The view cannot flip over the hero.");
            _rig.ResetZoom();
            for (int i = 0; i < 20; i++) _rig.AdvancePresentation(.1f);
            Assert.AreEqual(0f, _rig.Yaw, .001f); Assert.AreEqual(12f, _camera.transform.eulerAngles.x, .05f);
        }

        /// <summary>A finger that began on the HUD or the move stick never turns the view.</summary>
        [Test] public void HudStartedTouchCannotTurnTheView()
        {
            _rig.BeginTouchFrame();
            _rig.ObserveTouch(2, TouchPhase.Began, new Vector2(100f, 400f), false);
            _rig.EndTouchFrame();
            _rig.BeginTouchFrame();
            _rig.ObserveTouch(2, TouchPhase.Moved, new Vector2(600f, 100f), true);
            _rig.EndTouchFrame();
            Assert.AreEqual(0f, _rig.Yaw);
            _rig.Orbit(new Vector2(float.NaN, 10f)); _rig.Orbit(new Vector2(10f, float.PositiveInfinity));
            Assert.AreEqual(0f, _rig.Yaw, "Invalid drags cannot poison the camera.");
        }

        /// <summary>Walking sideways swings the view behind the hero; a manual turn is respected for a moment.</summary>
        [Test] public void WalkingHeroPullsTheViewBehindThem()
        {
            _hero.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            _rig.SetContext(true, false, false, Vector3.zero);
            for (int i = 0; i < 50; i++) _rig.AdvancePresentation(.1f);
            Assert.Greater(_rig.Yaw, 78f); Assert.Less(_rig.Yaw, 90.01f);
            _rig.ResetZoom(); Assert.AreEqual(90f, _rig.Yaw, .001f, "Reset places the camera behind the hero.");
            _hero.transform.rotation = Quaternion.Euler(0f, 260f, 0f);
            for (int i = 0; i < 30; i++) _rig.AdvancePresentation(.1f);
            Assert.AreEqual(90f, _rig.Yaw, 2f, "A hero walking towards the camera must not spin it around.");
            _rig.ResetZoom(); _hero.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            _rig.Orbit(new Vector2(-100f, 0f));
            float chosen = _rig.Yaw;
            Assert.AreEqual(228f, chosen, .01f);
            for (int i = 0; i < 20; i++) _rig.AdvancePresentation(.1f);
            Assert.AreEqual(chosen, _rig.Yaw, "A fresh manual turn holds against the follow drift.");
            for (int i = 0; i < 30; i++) _rig.AdvancePresentation(.1f);
            Assert.Less(_rig.Yaw, chosen - 10f, "Afterwards the view follows the walking hero again.");
            _rig.SetContext(false, false, false, Vector3.zero);
            float resting = _rig.Yaw;
            for (int i = 0; i < 20; i++) _rig.AdvancePresentation(.1f);
            Assert.AreEqual(resting, _rig.Yaw, "A standing hero never turns the camera.");
        }

        /// <summary>Tall scenery between camera and hero pushes the camera in front of it; standing inside is ignored.</summary>
        [Test] public void SceneryBehindTheHeroPullsTheCameraIn()
        {
            _rig.SetContext(true, false, false, Vector3.zero);
            _rig.SetOccluders(new[] { new Bounds(new Vector3(0f, 1f, -2.5f), new Vector3(2f, 6f, 1f)) });
            _rig.AdvancePresentation(.02f);
            float blocked = Vector3.Distance(_camera.transform.position, _rig.FocusPoint);
            Assert.AreEqual(2f / Mathf.Cos(12f * Mathf.Deg2Rad) - .25f, blocked, .02f, "The camera stops just in front of the wall.");
            Assert.Greater(_camera.transform.position.z, -2f);
            Assert.AreEqual(4.2f, _rig.Distance, "Scenery never rewrites the chosen zoom.");
            _rig.SetOccluders(new[] { new Bounds(new Vector3(0f, 1f, 0f), new Vector3(3f, 6f, 9f)) });
            _rig.AdvancePresentation(.1f);
            float easing = Vector3.Distance(_camera.transform.position, _rig.FocusPoint);
            Assert.Greater(easing, blocked); Assert.Less(easing, 4f, "The camera eases back out instead of jumping.");
            for (int i = 0; i < 40; i++) _rig.AdvancePresentation(.1f);
            Assert.AreEqual(4.2f, Vector3.Distance(_camera.transform.position, _rig.FocusPoint), .01f,
                "Scenery around the hero's own head is ignored.");
            _rig.SetOccluders(new[] { new Bounds(new Vector3(0f, 1f, -2.5f), new Vector3(2f, 6f, 1f)) });
            _rig.SnapToTarget();
            Assert.AreEqual(blocked, Vector3.Distance(_camera.transform.position, _rig.FocusPoint), .02f,
                "A region change places the camera clear of scenery at once.");
            _rig.SetOccluders(null);
            _rig.SnapToTarget();
            Assert.AreEqual(4.2f, Vector3.Distance(_camera.transform.position, _rig.FocusPoint), .01f);
        }

        /// <summary>
        /// Stream of Play 1.0.3 (#309, 0:35–0:37): in a fight between grave pillars the camera jumped in and out within a
        /// second. A slim prop pulls the camera in fast but not in one frame; in a fight the camera holds between two
        /// obstructions instead of pumping out and back, and once the pillars are clear it eases out again.
        /// </summary>
        [Test] public void FightBetweenPillarsDoesNotPumpTheCamera()
        {
            const float frame = 1f / 60f;
            _rig.SetContext(false, true, false, Vector3.zero);
            for (int i = 0; i < 90; i++) _rig.AdvancePresentation(frame);
            float open = FocusDistance();
            Assert.AreEqual(5.4f, open, .05f, "A fight frames the hero from a little further back");
            var pillar = new[] { new Bounds(new Vector3(0f, 1f, -2.5f), new Vector3(.8f, 6f, .8f)) };
            float last = open, worstStep = 0f;
            void Run(Bounds[] boxes, float seconds)
            {
                _rig.SetOccluders(boxes);
                for (int i = 0; i < Mathf.RoundToInt(seconds / frame); i++)
                {
                    _rig.AdvancePresentation(frame);
                    float now = FocusDistance();
                    worstStep = Mathf.Max(worstStep, Mathf.Abs(now - last)); last = now;
                }
            }
            Run(pillar, .3f);
            float covered = last;
            Assert.Less(covered, 2.6f, "Behind a pillar the camera comes in front of it");
            Run(new Bounds[0], .4f);
            Assert.Less(last - covered, .2f, "Between two pillars in a fight it holds instead of pumping out: from " +
                covered.ToString("F2") + " to " + last.ToString("F2") + " m");
            Run(pillar, .3f);
            Run(new Bounds[0], 2f);
            Assert.AreEqual(open, last, .05f, "Once the fight is clear of pillars the camera eases back out");
            Assert.Less(worstStep, .6f, "No frame moves the camera more than 0.6 m at 60 frames a second: worst " +
                worstStep.ToString("F2") + " m");
        }

        // #309: the distance limit alone missed frames with the lens inside the renderer.
        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void CombatCameraPassesOutsideThePillarAtEveryFrame(int hz)
        {
            float dt = 1f / hz;
            _rig.SetContext(false, true, false, Vector3.zero);
            for (int i = 0; i < 2 * hz; i++) _rig.AdvancePresentation(dt);
            var pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                pillar.transform.position = new Vector3(0f, 1f, -2.5f);
                pillar.transform.localScale = new Vector3(.8f, 6f, .8f);
                Bounds box = pillar.GetComponent<Renderer>().bounds;
                _rig.SetOccluders(new[] { box });
                Vector3 previous = _camera.transform.position;
                float maxStep = 0f, closest = float.PositiveInfinity;
                int inside = 0;
                for (int i = 0; i < hz / 2; i++)
                {
                    _rig.AdvancePresentation(dt);
                    Vector3 eye = _camera.transform.position;
                    if (box.Contains(eye)) inside++;
                    closest = Mathf.Min(closest, Mathf.Sqrt(box.SqrDistance(eye)));
                    maxStep = Mathf.Max(maxStep, Vector3.Distance(previous, eye));
                    previous = eye;
                }
                string measured = $"hz={hz} inside={inside} maxStep={maxStep:F4} minGap={closest:F4} end={FocusDistance():F4}";
                Debug.Log(measured);
                Assert.AreEqual(0, inside, measured);
                Assert.Less(maxStep, 36f * dt, measured);
                Assert.Greater(_camera.transform.position.z, box.max.z, measured);
                Assert.Less(Mathf.Abs(_camera.transform.position.x), .001f, measured);
            }
            finally { Object.DestroyImmediate(pillar); }
        }

        [TestCase(-1)]
        [TestCase(1)]
        public void PillarDetourKeepsTheEyeOutsideAdjacentStoneAndTheUntrimmedMesh(int wallSide)
        {
            const float dt = 1f / 60f;
            _rig.SetContext(false, true, false, Vector3.zero);
            for (int i = 0; i < 120; i++) _rig.AdvancePresentation(dt);
            var mesh = new Bounds(new Vector3(0f, 1f, -2.5f), new Vector3(1.6f, 6f, 1.6f));
            var trimmed = mesh;
            trimmed.extents = Vector3.Scale(mesh.extents, new Vector3(.8f, 1f, .8f));
            var wall = new Bounds(new Vector3(wallSide * 1.8f, 1f, -2.5f), new Vector3(2f, 6f, 4f));
            _rig.SetOccluders(new[] { trimmed, wall }, new[] { mesh, wall });
            bool usedVisibleDetour = false;
            for (int i = 0; i < 30; i++)
            {
                _rig.AdvancePresentation(dt);
                Vector3 eye = _camera.transform.position;
                Assert.IsFalse(mesh.Contains(eye), $"Inside untrimmed mesh at frame {i}: {eye}");
                Assert.IsFalse(wall.Contains(eye), $"Inside neighbouring wall at frame {i}: {eye}");
                Assert.AreEqual(0f, Mathf.DeltaAngle(_rig.ViewYaw, _camera.transform.eulerAngles.y), .01f);
                if (Mathf.Abs(eye.x) > .05f)
                {
                    Assert.Less(eye.x * wallSide, 0f, "The lens should use the open side");
                    usedVisibleDetour |= Mathf.Abs(Mathf.DeltaAngle(_rig.Yaw, _rig.ViewYaw)) > .1f;
                }
            }
            Assert.IsTrue(usedVisibleDetour, "Navigation heading must follow the actual detour, not the nominal orbit");
            Assert.Greater(_camera.transform.position.z, mesh.max.z);
        }

        private float FocusDistance() => Vector3.Distance(_camera.transform.position, _rig.FocusPoint);

        /// <summary>A 200-to-300-unit spread magnifies the hero; touch enumeration order is irrelevant.</summary>
        [Test] public void PinchTracksFingerIdsAndCanResetItsFraming()
        {
            _rig.BeginTouchFrame();
            _rig.ObserveTouch(4, TouchPhase.Began, new Vector2(400f, 200f), true);
            _rig.ObserveTouch(9, TouchPhase.Began, new Vector2(600f, 200f), true);
            _rig.EndTouchFrame();
            Assert.AreEqual(4.2f, _rig.Distance);
            _rig.BeginTouchFrame();
            _rig.ObserveTouch(9, TouchPhase.Moved, new Vector2(650f, 200f), true);
            _rig.ObserveTouch(4, TouchPhase.Moved, new Vector2(350f, 200f), true);
            _rig.EndTouchFrame();
            Assert.AreEqual(2.8f, _rig.Distance, .001f);
            _rig.ResetZoom();
            Assert.AreEqual(4.2f, _rig.Distance);
        }

        /// <summary>Manual buttons cannot leave the reviewed range, and legacy framing keeps its prior default.</summary>
        [Test] public void StepZoomClampsAndResetsPerProfile()
        {
            _rig.ZoomSteps(1f);
            Assert.AreEqual(3.57f, _rig.Distance, .001f);
            _rig.ZoomSteps(float.NaN);
            _rig.ZoomSteps(float.PositiveInfinity);
            Assert.AreEqual(3.57f, _rig.Distance, .001f);
            _rig.ZoomSteps(100f);
            Assert.AreEqual(2.2f, _rig.Distance);
            _rig.ZoomSteps(-100f);
            Assert.AreEqual(9f, _rig.Distance, "The entry camera never returns to the far overview.");
            _rig.ResetZoom();
            Assert.AreEqual(4.2f, _rig.Distance);
            _rig.Configure(_hero.transform, false);
            Assert.AreEqual(22f, _rig.Distance);
        }

        /// <summary>A finger that started on a HUD or MOVE target is never adopted after dragging into the world.</summary>
        [Test] public void HudStartedTouchCannotBecomeAPinchFinger()
        {
            _rig.BeginTouchFrame();
            _rig.ObserveTouch(1, TouchPhase.Began, new Vector2(400f, 200f), true);
            _rig.ObserveTouch(2, TouchPhase.Began, new Vector2(600f, 200f), false);
            _rig.EndTouchFrame();
            _rig.BeginTouchFrame();
            _rig.ObserveTouch(1, TouchPhase.Moved, new Vector2(300f, 200f), true);
            _rig.ObserveTouch(2, TouchPhase.Moved, new Vector2(700f, 200f), true);
            _rig.EndTouchFrame();
            Assert.AreEqual(4.2f, _rig.Distance);
        }

        /// <summary>Lost, canceled and replacement fingers rebase the gesture rather than reusing stale spans.</summary>
        [Test] public void MissingOrCanceledFingerCannotJumpTheCamera()
        {
            _rig.BeginTouchFrame();
            _rig.ObserveTouch(1, TouchPhase.Began, new Vector2(400f, 200f), true);
            _rig.ObserveTouch(2, TouchPhase.Began, new Vector2(600f, 200f), true);
            _rig.EndTouchFrame();
            _rig.BeginTouchFrame();
            _rig.ObserveTouch(2, TouchPhase.Stationary, new Vector2(600f, 200f), true);
            _rig.EndTouchFrame();
            _rig.BeginTouchFrame();
            _rig.ObserveTouch(3, TouchPhase.Began, new Vector2(100f, 200f), true);
            _rig.ObserveTouch(2, TouchPhase.Stationary, new Vector2(600f, 200f), true);
            _rig.EndTouchFrame();
            Assert.AreEqual(4.2f, _rig.Distance);
            _rig.BeginTouchFrame();
            _rig.ObserveTouch(3, TouchPhase.Canceled, new Vector2(100f, 200f), true);
            _rig.ObserveTouch(2, TouchPhase.Moved, new Vector2(900f, 200f), true);
            _rig.EndTouchFrame();
            _rig.ClearTouches();
            Assert.AreEqual(4.2f, _rig.Distance);
        }

        /// <summary>A replacement starts after release processing regardless of the OS contact order.</summary>
        [TestCase(true, TouchPhase.Ended)]
        [TestCase(false, TouchPhase.Ended)]
        [TestCase(true, TouchPhase.Canceled)]
        [TestCase(false, TouchPhase.Canceled)]
        public void ReplacementFingerCanContinuePinching(bool replacementFirst, TouchPhase release)
        {
            CheckReplacementFinger(replacementFirst, release, true);
        }

        /// <summary>An omitted OS contact also frees its slot before new contacts are selected.</summary>
        [Test] public void ReplacementFingerCanReplaceAMissingContact()
        {
            CheckReplacementFinger(true, TouchPhase.Ended, false);
        }

        /// <summary>Exercise a live camera component over an initial, replacement and spread frame.</summary>
        private void CheckReplacementFinger(bool replacementFirst, TouchPhase release, bool reportRelease)
        {
            _rig.BeginTouchFrame();
            _rig.ObserveTouch(1, TouchPhase.Began, new Vector2(400f, 200f), true);
            _rig.ObserveTouch(2, TouchPhase.Began, new Vector2(600f, 200f), true);
            _rig.EndTouchFrame();
            _rig.BeginTouchFrame();
            if (replacementFirst) _rig.ObserveTouch(3, TouchPhase.Began, new Vector2(300f, 200f), true);
            if (reportRelease) _rig.ObserveTouch(1, release, new Vector2(400f, 200f), true);
            if (!replacementFirst) _rig.ObserveTouch(3, TouchPhase.Began, new Vector2(300f, 200f), true);
            _rig.ObserveTouch(2, TouchPhase.Stationary, new Vector2(600f, 200f), true);
            _rig.EndTouchFrame();
            Assert.AreEqual(4.2f, _rig.Distance, "Replacement must establish a fresh span without jumping.");
            _rig.BeginTouchFrame();
            _rig.ObserveTouch(3, TouchPhase.Moved, new Vector2(150f, 200f), true);
            _rig.ObserveTouch(2, TouchPhase.Stationary, new Vector2(600f, 200f), true);
            _rig.EndTouchFrame();
            Assert.AreEqual(2.8f, _rig.Distance, .001f, "Replacement must be adopted on its Began frame.");
        }

        /// <summary>Coincident fingers do not divide by zero or reuse an invalid pinch baseline.</summary>
        [Test] public void CollapsedPinchRebasesWithoutInvalidDistance()
        {
            _rig.BeginTouchFrame();
            _rig.ObserveTouch(1, TouchPhase.Began, new Vector2(500f, 200f), true);
            _rig.ObserveTouch(2, TouchPhase.Began, new Vector2(500f, 200f), true);
            _rig.EndTouchFrame();
            _rig.BeginTouchFrame();
            _rig.ObserveTouch(1, TouchPhase.Moved, new Vector2(400f, 200f), true);
            _rig.ObserveTouch(2, TouchPhase.Moved, new Vector2(600f, 200f), true);
            _rig.EndTouchFrame();
            Assert.AreEqual(4.2f, _rig.Distance);
        }

        /// <summary>Zoom uses the same safe-area rectangles for drawing and touch; other HUD regions block pinch starts.</summary>
        [TestCase(720f, 405f)]
        [TestCase(1340f, 800f)]
        [TestCase(1007f, 601f)]
        public void ZoomTargetsFitAndExcludeGameplayTouches(float width, float height)
        {
            var layout = new ArenaHudLayout(width, height, new Rect(12f, 8f, width - 24f, height - 16f));
            for (int i = 0; i < 3; i++)
            {
                Rect target = layout.CameraZoomRect(i);
                Assert.IsFalse(target.Overlaps(layout.StatusPanelRect));
                Assert.IsFalse(target.Overlaps(layout.NpcPanelRect));
                Assert.GreaterOrEqual(target.xMin, 0f);
                Assert.LessOrEqual(target.xMax, layout.Width);
                Assert.GreaterOrEqual(target.yMin, 0f);
                Assert.LessOrEqual(target.yMax, layout.Height);
                Assert.AreEqual((ArenaHudControl)((int)ArenaHudControl.CameraCloser + i),
                    layout.HitTest(target.center, false, true, true, true, true));
                Assert.IsTrue(layout.BlocksCameraGesture(target.center, false, true, true, true, true));
            }
            foreach (Rect panel in new[] { layout.StatusPanelRect, layout.NpcPanelRect, layout.CampPanelRect,
                layout.MoveRect, layout.SkillRect(0), layout.PickupRect, layout.TakeRationRect, layout.MasteryRect(0) })
                Assert.IsTrue(layout.BlocksCameraGesture(panel.center, false, true, true, true, true));
            Assert.IsFalse(layout.BlocksCameraGesture(new Vector2(layout.Width * .55f, 340f), false, false, false, false));
        }
    }

    // Projection only. Per-pixel visibility still needs the real character and scene.
    internal static class ExteriorBodyFrame878
    {
        internal static bool Contains(Camera camera, Vector3 viewport) =>
            viewport.z >= camera.nearClipPlane && viewport.z <= camera.farClipPlane &&
            viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;

        internal static bool Fits(Camera camera, Vector3 contact, Vector3 pivot, Vector3 head,
            Vector3 leftFoot, Vector3 rightFoot) =>
            Contains(camera, camera.WorldToViewportPoint(contact)) &&
            Contains(camera, camera.WorldToViewportPoint(pivot)) &&
            Contains(camera, camera.WorldToViewportPoint(head)) &&
            Contains(camera, camera.WorldToViewportPoint(leftFoot)) &&
            Contains(camera, camera.WorldToViewportPoint(rightFoot));
    }
}
