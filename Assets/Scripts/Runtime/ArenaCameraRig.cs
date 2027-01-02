using System.Collections.Generic;
using UnityEngine;

namespace AreArpg.UnityClient
{
    public enum HeroFraming { Travel, Combat, Idle, Dialogue, Manual }

    /// <summary>
    /// Cosmetic hero framing only; this component never reads or writes Core state.
    /// The entry profile is a close third-person camera behind the hero: one finger on free
    /// world space turns it, two fingers zoom, and it drifts back behind a walking hero.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class ArenaCameraRig : MonoBehaviour
    {
        /// <summary>The entry camera looks at the hero's head, this far above the body pivot.</summary>
        public const float HeadHeight = 0.6f;
        private const float YawPerUnit = 0.32f, PitchPerUnit = 0.2f, FollowDegreesPerSecond = 36f;

        private Transform _target;
        private Camera _lens;
        private float _defaultDistance, _framingDistance, _pitch, _idleSeconds, _dangerHold;
        private float _yaw, _pitchOffset, _followHold, _pullIn, _releaseHold, _sidestep;
        private bool _entryProfile, _manual, _moving, _danger, _speaking;
        private Transform _walkingExterior;
        private float _walkingElevation;
        private bool _lateralInput;
        // Isolated pilot only. Normal entry/combat/user manual framing is unchanged with no callback.
        private System.Func<Vector3,Vector3,Vector3> _scenicTerrain;
        public void SetScenicTerrain(System.Func<Vector3,Vector3,Vector3> clearance) { _scenicTerrain=clearance; }
        private bool ScenicAutomatic=>_scenicTerrain!=null&&!_manual&&!_danger&&!_speaking;
        private Vector3 _focus, _speakerPosition;
        private Bounds? _wardenPulse;
        private Bounds[] _occluders = new Bounds[0];
        private Bounds[] _lensBounds = new Bounds[0];
        private readonly List<Bounds> _walkerObstacles = new List<Bounds>(16);
        public HeroFraming Framing { get; private set; }
        public bool Automatic { get { return !_manual; } }
        /// <summary>Heading the camera looks along, in degrees clockwise from world north (+Z).</summary>
        public float Yaw { get { return _yaw; } }
        /// <summary>The visible heading used by navigation; the orbit solver stays on the nominal yaw.</summary>
        public float ViewYaw => NativeYaw(transform);
        /// <summary>The smoothed world point the camera looks at.</summary>
        public Vector3 FocusPoint => DisplayPoint(_focus);

        // Obstacles, follow yaw and stick input always use the local area basis.
        // Leave the actual camera in its scene, including user-owned cameras.
        private Transform _exterior;
        internal bool FrameWalkingSurface { get; set; }
        private Vector3 NativeTarget => NativePoint(_target.position);
        internal Vector3 NativePoint(Vector3 p) => _exterior == null ? p : _exterior.InverseTransformPoint(p);
        private float NativeYaw(Transform part) => _exterior == null ? part.eulerAngles.y :
            (Quaternion.Inverse(_exterior.rotation) * part.rotation).eulerAngles.y;
        internal Vector3 DisplayPoint(Vector3 p) => _exterior == null ? p : _exterior.TransformPoint(p);
        private Quaternion DisplayRotation(Quaternion q) => _exterior == null ? q : _exterior.rotation * q;

        internal void SetExteriorOrigin(Transform next)
        {
            if (next == _exterior) return;
            Vector3 p = transform.position;
            Quaternion q = transform.rotation;
            if (_exterior != null)
            {
                p = _exterior.InverseTransformPoint(p);
                q = Quaternion.Inverse(_exterior.rotation) * q;
            }
            _exterior = next;
            transform.SetPositionAndRotation(DisplayPoint(p), DisplayRotation(q));
        }
        private float MinimumDistance { get { return _entryProfile ? 2.2f : 7f; } }
        // A wheel/pinch may start at the wider boss framing. Retain a deliberately chosen
        // distance when leaving the fight without changing the normal entry zoom range.
        private float MaximumDistance
        {
            get
            {
                float limit = _entryProfile ? 9f : 22f;
                if (_wardenPulse.HasValue) limit = Mathf.Max(22f, _framingDistance);
                return Mathf.Max(limit, Distance);
            }
        }
        private float RestPitch { get { return _entryProfile ? 12f : 52f; } }
        private Vector3 TargetFocus { get { return NativeTarget + Vector3.up * (_entryProfile ? HeadHeight : 0f); } }
        private struct Finger
        {
            public int Id;
            public Vector2 Position, Last, TapStart;
            public bool Seen, TapEligible;
        }
        private Finger _first = new Finger { Id = -1 };
        private Finger _second = new Finger { Id = -1 };
        private readonly List<Finger> _started = new List<Finger>(4);
        private float _previousSpan;
        private bool _hasSpan;
        private const float WorldTapSlop = 8f; // logical HUD units, not physical pixels
        private int _tapReleasedId = -1, _tapReleaseCount;
        private Vector2 _tapReleasedPoint;
        private bool _worldTapAvailable;
        public float Distance { get; private set; }

        /// <summary>Choose the profile's framing and immediately place a newly created camera.</summary>
        public void Configure(Transform target, bool entryProfile)
        {
            _target = target;
            _lens = GetComponent<Camera>();
            _entryProfile = entryProfile;
            _defaultDistance = entryProfile ? 4.2f : 22f;
            ResetZoom();
            SnapToTarget();
        }

        /// <summary>Restore only camera framing: default zoom, default height, back behind the hero.</summary>
        public void ResetZoom()
        {
            Distance = _defaultDistance; _manual = false; _idleSeconds = 0;
            _pitchOffset = 0; _followHold = 0;
            _yaw = _target != null && _entryProfile ? NativeYaw(_target) : 0f;
            ClearTouches();
        }

        /// <summary>Positive button or wheel steps move closer; invalid input cannot poison camera transforms.</summary>
        public void ZoomSteps(float steps)
        {
            if (!Finite(steps) || Mathf.Abs(steps) < .001f) return;
            float from = _manual ? Distance : _framingDistance;
            Distance = Mathf.Clamp(from * Mathf.Pow(.85f, Mathf.Clamp(steps, -32f, 32f)), MinimumDistance, MaximumDistance);
            _manual = true;
            ClearTouches();
        }

        /// <summary>Turn the view by a drag in layout units: right looks right, down raises the camera.</summary>
        public void Orbit(Vector2 drag)
        {
            if (!Finite(drag.x) || !Finite(drag.y) || drag.sqrMagnitude < .0001f) return;
            _yaw = Mathf.Repeat(_yaw + Mathf.Clamp(drag.x, -400f, 400f) * YawPerUnit, 360f);
            float before = _pitchOffset;
            _pitchOffset = Mathf.Clamp(_pitchOffset + Mathf.Clamp(drag.y, -400f, 400f) * PitchPerUnit, -25f, 55f);
            _pitch = ClampPitch(_pitch + _pitchOffset - before);
            _followHold = 2.5f;
        }

        /// <summary>Tall scenery the camera must not sit behind; boxes are world-space and presentation-only.</summary>
        public void SetOccluders(Bounds[] boxes, Bounds[] lensBounds = null)
        {
            _occluders = boxes ?? System.Array.Empty<Bounds>();
            _lensBounds = lensBounds != null && lensBounds.Length == _occluders.Length ? lensBounds : _occluders;
        }

        /// <summary>Camera-relative lateral input must not turn its own coordinate frame through follow.</summary>
        public void SetMovementIntent(long lateral) { _lateralInput = lateral != 0; }

        /// <summary>Release gestures after a pause, focus loss or region transition, retaining chosen zoom.</summary>
        public void ClearTouches()
        {
            _started.Clear();
            _first.Id = _second.Id = -1;
            _first.Seen = _second.Seen = false;
            _hasSpan = false;
            _tapReleasedId = -1; _tapReleaseCount = 0; _worldTapAvailable = false;
        }

        /// <summary>Every held finger must be observed again; disappearing OS touches cannot remain captured.</summary>
        public void BeginTouchFrame()
        {
            _started.Clear();
            _first.Seen = _second.Seen = false;
            _tapReleasedId = -1; _tapReleaseCount = 0; _worldTapAvailable = false;
        }

        /// <summary>Capture only a new touch that began on free world space, keyed by stable finger ID.</summary>
        public void ObserveTouch(int id, TouchPhase phase, Vector2 position, bool canStart)
        {
            if (id < 0 || !Finite(position.x) || !Finite(position.y)) return;
            if (phase == TouchPhase.Ended || phase == TouchPhase.Canceled)
            {
                if (_first.Id == id) { ObserveRelease(_first, phase, position, canStart); _first.Id = -1; _hasSpan = false; }
                if (_second.Id == id) { ObserveRelease(_second, phase, position, canStart); _second.Id = -1; _hasSpan = false; }
                return;
            }
            if (_first.Id == id) { ObserveHeld(ref _first, position, canStart); return; }
            if (_second.Id == id) { ObserveHeld(ref _second, position, canStart); return; }
            if (phase != TouchPhase.Began || !canStart) return;
            // Selection waits until releases and absent contacts have freed their slots.
            _started.Add(new Finger { Id = id, Position = position, Last = position, Seen = true, TapStart = position, TapEligible = true });
        }

        private static void ObserveHeld(ref Finger finger, Vector2 position, bool freeWorld)
        {
            finger.Position = position; finger.Seen = true;
            if (!freeWorld || (position - finger.TapStart).sqrMagnitude > WorldTapSlop * WorldTapSlop) finger.TapEligible = false;
        }

        private void ObserveRelease(Finger finger, TouchPhase phase, Vector2 position, bool freeWorld)
        {
            _tapReleaseCount++;
            if (phase != TouchPhase.Ended || !freeWorld || !finger.TapEligible ||
                (position - finger.TapStart).sqrMagnitude > WorldTapSlop * WorldTapSlop) return;
            _tapReleasedId = finger.Id; _tapReleasedPoint = position;
        }

        // Read after EndTouchFrame, once only. No change to yaw, pitch, zoom or camera ownership.
        internal bool TryConsumeWorldTap(out int fingerId, out Vector2 point)
        {
            fingerId = _tapReleasedId; point = _tapReleasedPoint;
            if (!_worldTapAvailable) return false;
            _worldTapAvailable = false;
            return true;
        }

        /// <summary>
        /// One captured finger turns the camera; two apply a single pinch ratio after both were
        /// read, independent of input enumeration order.
        /// </summary>
        public void EndTouchFrame()
        {
            if (!_first.Seen) { _first.Id = -1; _hasSpan = false; }
            if (!_second.Seen) { _second.Id = -1; _hasSpan = false; }
            foreach (Finger finger in _started)
            {
                if (finger.Id == _first.Id || finger.Id == _second.Id) continue;
                if (_first.Id < 0) _first = finger;
                else if (_second.Id < 0) _second = finger;
                else break;
                _hasSpan = false;
            }
            _started.Clear();
            bool first = _first.Id >= 0, second = _second.Id >= 0;
            _worldTapAvailable = _tapReleaseCount == 1 && _tapReleasedId >= 0 && !first && !second;
            // A pinch participant can never become a tap when its partner lifts first.
            if (first && second || _tapReleaseCount > 0 && (first || second))
            { _first.TapEligible = false; _second.TapEligible = false; }
            if (first != second)
            {
                // A lone finger drags the view; the pinch baseline is rebuilt when a partner arrives.
                _hasSpan = false;
                Orbit(first ? _first.Position - _first.Last : _second.Position - _second.Last);
            }
            else if (first)
            {
                float span = Vector2.Distance(_first.Position, _second.Position);
                if (!Finite(span) || span < 8f) _hasSpan = false;
                else
                {
                    if (_hasSpan && Mathf.Abs(span - _previousSpan) > .01f)
                    {
                        float from = _manual ? Distance : _framingDistance;
                        Distance = Mathf.Clamp(from * (_previousSpan / span), MinimumDistance, MaximumDistance);
                        _manual = true;
                    }
                    _previousSpan = span;
                    _hasSpan = true;
                }
            }
            else _hasSpan = false;
            _first.Last = _first.Position;
            _second.Last = _second.Position;
        }

        private static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }
        private static float ClampPitch(float pitch) { return Mathf.Clamp(pitch, -5f, 70f); }
        private void OnDisable() { _walkingExterior = null; ClearTouches(); }

        private Vector3? _interactionFocus;
        private bool _interactionDialogue;

        public void SetInteractionFocus(Vector3? point, bool dialogue)
        {
            _interactionFocus = point;
            _interactionDialogue = dialogue;
        }

        /// <summary>Read-only context supplied by the existing runtime projection.</summary>
        public void SetContext(bool moving, bool danger, bool speaking, Vector3 speakerPosition, Bounds? wardenPulse = null)
        {
            _moving = moving; _danger = danger; _speaking = speaking;
            _speakerPosition = speakerPosition;
            _wardenPulse = wardenPulse;
        }

        // Floating-origin handoff to a source map whose local north is rotated.
        // Keep the manual orbit, zoom and pitch; only change the coordinate basis.
        internal void RebaseHeading(float delta)
        {
            if(!Finite(delta))return;_yaw=Mathf.Repeat(_yaw+delta,360f);ClearTouches();
        }

        // An outdoor handoff is a change of coordinates, not a fresh camera
        // shot. Carry the lagging focus, zoom, pitch and obstruction recovery
        // with the hero. LateUpdate still solves against the new occluders.
        internal void ContinueExteriorView(float turn, Vector3 shift)
        {
            if (_target == null) return;
            if (turn != 0f) RebaseHeading(turn);
            _focus = Quaternion.Euler(0, turn, 0) * _focus + shift;
            _speaking = _danger = false;
            _wardenPulse = null;
            SetInteractionFocus(null, false);
            PlaceCamera();
        }

        /// <summary>Travel clears old cinematic context while preserving a deliberate manual zoom and heading.</summary>
        public void SnapToTarget()
        {
            if (_target == null) return;
            _walkingExterior = null;
            _moving = _danger = _speaking = false; _idleSeconds = _dangerHold = 0;
            _wardenPulse = null;
            SetInteractionFocus(null, false);
            _framingDistance = ScenicAutomatic?6.8f:Distance; _pitch = ClampPitch((ScenicAutomatic?46f:RestPitch) + _pitchOffset); _focus = TargetFocus;
            Framing = _manual ? HeroFraming.Manual : HeroFraming.Travel;
            _sidestep = 0f;
            _pullIn = _framingDistance - ClearDistance(out _, out _);
            _releaseHold = 0;
            PlaceCamera();
        }

        /// <summary>A prop no wider than this (pillar, gravestone, trunk) hides the hero only for a moment.</summary>
        private const float SlimPropFootprint = 1.5f;
        /// <summary>How fast a slim prop pushes the camera in: fast, but never a jump in one frame (#309).</summary>
        private const float SlimPullInSpeed = 30f;
        /// <summary>In a fight the camera stays in this long after an obstruction clears, so weaving between pillars does not pump it.</summary>
        private const float FightReleaseHold = .75f;

        /// <summary>How far the camera may sit behind the focus before tall scenery would hide the hero; <paramref name="wide"/>
        /// tells whether the nearest obstruction is wider than a slim prop, such as a wall.</summary>
        private float ClearDistance(out bool wide, out Bounds blocker)
        {
            blocker = default;
            float clear = _framingDistance;
            wide = false;
            if (_occluders.Length == 0) return clear;
            var ray = new Ray(_focus, Quaternion.Euler(_pitch, _yaw, 0) * Vector3.back);
            for (int i = 0; i < _occluders.Length; i++)
            {
                Bounds box = _occluders[i];
                if (box.Contains(_focus)) continue; // The hero stands inside it, e.g. a doorway or canopy.
                float hit;
                if (box.IntersectRay(ray, out hit) && hit < clear)
                {
                    clear = hit;
                    blocker = _lensBounds[i];
                    wide = Mathf.Max(box.size.x, box.size.z) > SlimPropFootprint;
                }
            }
            return clear < _framingDistance ? Mathf.Max(clear - .25f, clear * .5f) : clear;
        }

        // A capped radial pull can put the lens *inside* a pillar for several frames.
        // Skirt the nearer side in the camera's horizontal plane. Start moving before the
        // rear face, keep the same side across the centre line, then ease back to the axis.
        private void SkirtPillar(Bounds box, float dt, bool passing)
        {
            float step = SlimPullInSpeed * .5f * dt;
            _sidestep = Mathf.MoveTowards(_sidestep, 0f, step);
            if (!passing) return;
            Quaternion heading = Quaternion.Euler(0f, _yaw, 0f);
            Vector3 right = heading * Vector3.right, forward = heading * Vector3.forward;
            Vector3 eye = _focus - Quaternion.Euler(_pitch, _yaw, 0f) * Vector3.forward * (_framingDistance - _pullIn);
            Vector3 delta = eye - box.center, e = box.extents;
            float lateral = Vector3.Dot(delta, right);
            float side = Mathf.Sign(_sidestep != 0f ? _sidestep : lateral);
            float halfWidth = Mathf.Abs(right.x) * e.x + Mathf.Abs(right.z) * e.z;
            float halfDepth = Mathf.Abs(forward.x) * e.x + Mathf.Abs(forward.z) * e.z;
            float gap = Mathf.Max(0f, Mathf.Abs(Vector3.Dot(delta, forward)) - halfDepth);
            float clearance = halfWidth + .12f;
            float Offset(float direction)
            {
                float required = Mathf.Max(0f, clearance - direction * lateral - .5f * gap);
                float carried = Mathf.Sign(_sidestep) == direction ? Mathf.Abs(_sidestep) : 0f;
                return direction * Mathf.Max(required, carried);
            }
            bool ClearSide(float direction, float offset) =>
                !LensBlocked(box.center + right * (direction * clearance) + Vector3.up * delta.y) &&
                !LensBlocked(eye + right * offset);

            float candidate = Offset(side);
            if (ClearSide(side, candidate)) { _sidestep = candidate; return; }
            float opposite = Offset(-side);
            if (ClearSide(-side, opposite)) _sidestep = opposite;
            // Do not flip repeatedly if both sides are blocked. PlaceCamera still safeguards the final lens position.
        }

        // The target marker is not a second camera solver. Respect the existing local-space occluders.
        internal bool TargetPointVisible(Vector3 worldPoint)
        {
            Vector3 eye = NativePoint(transform.position), point = NativePoint(worldPoint), delta = point - eye;
            float distance = delta.magnitude;
            if (!Finite(distance) || distance <= .001f) return false;
            var ray = new Ray(eye, delta / distance);
            foreach (Bounds box in _lensBounds)
            {
                if (box.Contains(eye) && box.Contains(point)) continue;
                if (box.Contains(eye) || box.IntersectRay(ray, out float hit) && hit < distance - .005f) return false;
            }
            return true;
        }

        private bool LensBlocked(Vector3 eye)
        {
            foreach (Bounds box in _lensBounds)
                if (box.Contains(eye) && !box.Contains(_focus)) return true;
            return false;
        }

        private Vector3 ClearLensPosition(Quaternion rotation)
        {
            Vector3 direction = rotation * Vector3.back;
            float clear = _framingDistance - _pullIn;
            var ray = new Ray(_focus, direction);
            foreach (Bounds box in _lensBounds)
            {
                if (box.Contains(_focus) || !box.IntersectRay(ray, out float hit) || hit >= clear) continue;
                clear = Mathf.Max(hit - .12f, hit * .5f);
            }
            return _focus + direction * clear;
        }

        // Once the lens has stopped at a wall, looking straight at the head
        // can crop the whole torso. Tilt about the camera's right axis only.
        // Leave the physical eye, navigation yaw and requested orbit alone.
        private Quaternion FrameAfterPullIn(Vector3 eye, Quaternion rotation)
        {
            if (!_entryProfile || _pitchOffset != 0f ||
                (Framing != HeroFraming.Travel && Framing != HeroFraming.Idle)) return rotation;

            var view = Quaternion.Inverse(rotation);
            Vector3 body = view * (NativeTarget - eye);
            Vector3 head = body + view * (Vector3.up * HeadHeight);
            if (body.z <= _lens.nearClipPlane || head.z <= _lens.nearClipPlane) return rotation;
            // Keep the pivot and head within the middle 60% of the vertical
            // field where possible, leaving room for the walking animation.
            float half = .3f * _lens.fieldOfView;
            float needed = Mathf.Atan2(-body.y, body.z) * Mathf.Rad2Deg - half;
            float room = half - Mathf.Atan2(head.y, head.z) * Mathf.Rad2Deg;
            // In the exterior a wall can leave the pivot visible but crop
            // the walking surface. Preserve six percent above and below the
            // capsule where both ends fit. Do not move the eye or steer yaw.
            if (_exterior != null || FrameWalkingSurface)
            {
                Vector3 extent = view * (Vector3.up * 1.05f);
                Vector3 foot = body - extent, crown = body + extent;
                if (foot.z > _lens.nearClipPlane && crown.z > _lens.nearClipPlane)
                {
                    float edge = Mathf.Atan(.88f * Mathf.Tan(.5f * _lens.fieldOfView * Mathf.Deg2Rad)) * Mathf.Rad2Deg;
                    // An arm's length from a wall, the whole capsule may be taller
                    // than the view. Never sacrifice the torso to make room for the
                    // space above the head. Keep the existing full-body solution
                    // whenever it also fits the head and pivot.
                    // If those two points alone span more than the central band,
                    // split the excess between them. At very short distances
                    // the crown can be cropped to keep the head and pivot in view.
                    float torsoTilt = needed <= room ? needed :
                        Mathf.Min((needed + room) * .5f, room + (edge - half));
                    needed = Mathf.Max(needed, Mathf.Atan2(-foot.y, foot.z) * Mathf.Rad2Deg - edge);
                    float crownLimit = edge - Mathf.Atan2(crown.y, crown.z) * Mathf.Rad2Deg;
                    room = Mathf.Max(torsoTilt, Mathf.Min(room, crownLimit));
                }
            }
            float tilt = Mathf.Min(needed, room);
            return tilt > 0f ? rotation * Quaternion.AngleAxis(tilt, Vector3.right) : rotation;
        }

        // A close wall can shorten the boom to less than the lag of the follow
        // point. At that distance no tilt can show both the feet and head.
        // Try an elevated, clear sight line in the same navigation heading.
        private void KeepWalkerInView(ref Vector3 eye, ref Quaternion shot)
        {
            var body = NativeTarget;
            float vertical = .92f * Mathf.Tan(.5f * _lens.fieldOfView * Mathf.Deg2Rad);
            float horizontal = vertical * _lens.aspect;
            float near = _lens.nearClipPlane;
            // Filter once for the current eye and every fallback position.
            // Use the full lens boxes, including the edges trimmed for boom
            // movement. Keep the doorway exception shared with LensBlocked.
            const float clearance = .12f;
            float radius = Mathf.Min(3f, _framingDistance);
            var region = new Bounds(body, Vector3.one * (2f * radius));
            region.Encapsulate(eye);
            region.Expand(2f * clearance);
            _walkerObstacles.Clear();
            foreach (var box in _lensBounds)
                if (region.Intersects(box) && !box.Contains(_focus)) _walkerObstacles.Add(box);

            bool Inside(Vector3 p) => p.z > near && Mathf.Abs(p.x) < horizontal * p.z && Mathf.Abs(p.y) < vertical * p.z;
            bool Clear(Vector3 point, Vector3 from)
            {
                var towardEye = from - point;
                var ray = new Ray(point, towardEye);
                float reach = towardEye.magnitude + clearance;
                foreach (var box in _walkerObstacles)
                    if (box.Contains(from) || box.IntersectRay(ray, out float hit) && hit <= reach) return false;
                return true;
            }
            bool Visible(Vector3 from, Quaternion orientation)
            {
                var inverse = Quaternion.Inverse(orientation);
                Vector3 centre = inverse * (body - from);
                Vector3 up = inverse * Vector3.up;
                if (!Inside(centre - 1.05f * up) || !Inside(centre + HeadHeight * up)) return false;
                // A parapet can hide the torso and feet below a clear head ray.
                return _walkerObstacles.Count == 0 || (Clear(body + HeadHeight * Vector3.up, from) &&
                    Clear(body, from) && Clear(body - 1.05f * Vector3.up, from));
            }
            if (Visible(eye, shot))
            {
                _walkingElevation = 0f;
                return;
            }

            bool TryElevation(float angle, out Vector3 position, out Quaternion orientation)
            {
                orientation = Quaternion.Euler(angle, _yaw, 0f);
                position = body + (orientation * Vector3.back) * radius;
                return Visible(position, orientation);
            }

            float previous = _walkingElevation;
            if (previous > 0f && TryElevation(previous, out var heldEye, out var heldShot))
            {
                eye = heldEye;
                shot = heldShot;
                return;
            }

            _walkingElevation = 0f;
            for (int i = 0; i <= 10; i++)
            {
                float angle = Mathf.Min(88f, 14f + i * 8f);
                if (!TryElevation(angle, out var candidate, out var elevation)) continue;
                // When a moving wall invalidates the last angle, find the first
                // clear eye near it. Only tested, visible positions can be chosen.
                if (previous > 0f && previous < angle)
                {
                    float low = previous;
                    for (int pass = 0; pass < 7; pass++)
                    {
                        float mid = (low + angle) * .5f;
                        if (TryElevation(mid, out var closer, out var orientation))
                        {
                            angle = mid;
                            candidate = closer;
                            elevation = orientation;
                        }
                        else low = mid;
                    }
                }
                _walkingElevation = angle;
                eye = candidate;
                shot = elevation;
                return;
            }
        }

        private void PlaceCamera()
        {
            var rotation = Quaternion.Euler(_pitch, _yaw, 0);
            Vector3 eye = _focus - rotation * Vector3.forward * (_framingDistance - _pullIn);
            if (_sidestep != 0f)
            {
                eye += rotation * Vector3.right * _sidestep;
            }
            bool blocked = LensBlocked(eye);
            if (blocked) eye = ClearLensPosition(rotation);
            bool scenicAdjusted=false;
            if(_scenicTerrain!=null){var safe=_scenicTerrain(_focus,eye);scenicAdjusted=(safe-eye).sqrMagnitude>.0001f;eye=safe;}
            if ((_sidestep != 0f||scenicAdjusted) && (_focus - eye).sqrMagnitude > .0001f)
                rotation = Quaternion.LookRotation(_focus - eye);
            // Idle shortens the boom after 1.1 seconds. The view can start
            // clipping then, or after the runtime refreshes its occluders.
            // Update temporarily unbinds the origin before every LateUpdate.
            // Carry a stop only between shots in the same exterior frame.
            bool trackWalker = _entryProfile && _exterior != null && (_moving || _walkingExterior == _exterior) &&
                !_manual && _pitchOffset == 0f && _followHold <= 0f && _scenicTerrain == null &&
                !_speaking && !_cinematic && (Framing == HeroFraming.Travel || Framing == HeroFraming.Idle);
            if (!trackWalker || _walkingExterior != _exterior) _walkingElevation = 0f;
            _walkingExterior = trackWalker ? _exterior : null;

            // On a steep descent the feet can slip below the viewport even
            // when the lens is clear. Preserve manual framing and the eye.
            var shot = blocked || _pullIn > 0f || FrameWalkingSurface || trackWalker
                ? FrameAfterPullIn(eye, rotation) : rotation;
            if (trackWalker) KeepWalkerInView(ref eye, ref shot);
            transform.SetPositionAndRotation(DisplayPoint(eye), DisplayRotation(shot));
            float left = _shakeUntil - Time.unscaledTime;
            if (left > 0f && _shakeSeconds > 0f)
            {
                float t = Time.unscaledTime * 38f, fade = left / _shakeSeconds;
                var offset = new Vector3(Mathf.PerlinNoise(t, .3f) - .5f, Mathf.PerlinNoise(.7f, t) - .5f, 0f) * (2f * _shakeAmplitude * fade);
                float kick = Mathf.Clamp01((_kickEnd - Time.unscaledTime) / .16f);
                if (kick > 0) offset += _kickDirection * (.122f * kick * kick);
                Vector3 shaken = eye + rotation * offset;
                if (!LensBlocked(shaken)) transform.position = DisplayPoint(shaken);
            }
        }

        private Vector3 _kickDirection;
        private float _kickEnd;
        public void CriticalKick(Vector3 toward)
        {
            var local = transform.InverseTransformDirection(toward);
            _kickDirection = new Vector3(local.x, local.y + .36f, 0).normalized;
            _kickEnd = Time.unscaledTime + .16f;
            Shake(.14f, .22f);
        }

        private float _shakeUntil = -1f, _shakeAmplitude, _shakeSeconds;
        private bool _cinematic;
        private Vector3 _cinematicFocus, _cinematicFrom;
        /// <summary>True while a story scene owns the camera.</summary>
        public bool Cinematic { get { return _cinematic; } }

        /// <summary>Let a story scene frame a speaker; follow, zoom and orbit resume after <see cref="ClearCinematic"/>.</summary>
        public void SetCinematic(Vector3 focus, Vector3 from)
        {
            if ((focus - from).sqrMagnitude < .01f) return;
            if (!_cinematic) transform.SetPositionAndRotation(DisplayPoint(from), DisplayRotation(Quaternion.LookRotation(focus - from)));
            _walkingExterior = null;
            _cinematic = true; _cinematicFocus = focus; _cinematicFrom = from;
        }

        public void ClearCinematic() { _cinematic = false; }
        /// <summary>True during a cosmetic hit shake.</summary>
        public bool Shaking { get { return Time.unscaledTime < _shakeUntil; } }

        /// <summary>Brief cosmetic shake on accepted hits; it never moves the follow focus or anything in the Core.</summary>
        public void Shake(float amplitude, float seconds)
        {
            if (!Finite(amplitude) || !Finite(seconds) || amplitude <= 0f || seconds <= 0f) return;
            float now = Time.unscaledTime;
            _shakeAmplitude = now < _shakeUntil ? Mathf.Max(_shakeAmplitude, Mathf.Min(amplitude, .3f)) : Mathf.Min(amplitude, .3f);
            _shakeSeconds = seconds; _shakeUntil = now + seconds;
        }

        private void LateUpdate() { AdvancePresentation(Time.deltaTime); }

        // Find the nearest unobstructed view that fits both the floor disc and the hero
        // at the current heading. The inset keeps their silhouettes off the screen edge.
        private float WardenFrameDistance(Bounds pulse, Vector3 focus, float pitch)
        {
            var toView = Quaternion.Inverse(Quaternion.Euler(pitch, _yaw, 0f));
            float tanV = Mathf.Tan(_lens.fieldOfView * .5f * Mathf.Deg2Rad) * .9f;
            float tanH = tanV * _lens.aspect;
            Vector3 centre = toView * (pulse.center - focus);
            float angle = pitch * Mathf.Deg2Rad, radius = pulse.extents.x;
            float discWidth = (Mathf.Abs(centre.x) + radius) / tanH;
            float discHeight = (Mathf.Abs(centre.y) + radius * Mathf.Abs(Mathf.Sin(angle))) / tanV;
            float floorDistance = Mathf.Max(discWidth, discHeight) - centre.z + radius * Mathf.Cos(angle);
            Vector3 hero = toView * (NativeTarget - focus);
            float heroDistance = Mathf.Max((Mathf.Abs(hero.x) + .5f) / tanH, (Mathf.Abs(hero.y) + 1.2f) / tanV) - hero.z + 1f;
            return Mathf.Max(floorDistance, heroDistance);
        }

        /// <summary>Advance cosmetic interpolation only; explicit delta also permits bounded native checks.</summary>
        public void AdvancePresentation(float seconds)
        {
            if (_target == null || !Finite(seconds) || seconds <= 0) return;
            float dt = Mathf.Min(seconds, .1f);
            if (_cinematic)
            {
                float glide = 1f - Mathf.Exp(-5f * dt);
                transform.position = Vector3.Lerp(transform.position, DisplayPoint(_cinematicFrom), glide);
                transform.rotation = Quaternion.Slerp(transform.rotation, DisplayRotation(Quaternion.LookRotation(_cinematicFocus - _cinematicFrom)), glide);
                return;
            }
            _dangerHold = _danger ? 1.5f : Mathf.Max(0, _dangerHold - dt);
            _idleSeconds = _moving || _dangerHold > 0 || _speaking ? 0 : _idleSeconds + dt;
            Framing = _manual ? HeroFraming.Manual : _wardenPulse.HasValue ? HeroFraming.Combat : !_entryProfile ? HeroFraming.Travel :
                _dangerHold > 0 ? HeroFraming.Combat : _moving ? HeroFraming.Travel :
                _speaking ? HeroFraming.Dialogue : _idleSeconds >= 1.1f ? HeroFraming.Idle : HeroFraming.Travel;
            float distance = Distance, pitch = RestPitch;
            Vector3 focus = TargetFocus;
            if (_entryProfile)
            {
                // Fights step back and up a little so nearby enemies stay in view.
                if (Framing == HeroFraming.Combat) { distance = 5.4f; pitch = 20f; }
                if (Framing == HeroFraming.Idle) { distance = 3.4f; pitch = 9f; }
                if (Framing == HeroFraming.Dialogue)
                {
                    distance = 3.2f; pitch = 8f;
                    Vector3 offset = _speakerPosition - NativeTarget; offset.y = 0;
                    if (offset.sqrMagnitude <= 3.5f * 3.5f) focus += Vector3.ClampMagnitude(offset * .25f, .6f);
                }
                // Zooming out by hand also rises towards an overview.
                if (Framing == HeroFraming.Manual)
                    pitch = Mathf.Lerp(8f, 30f, Mathf.InverseLerp(MinimumDistance, 9f, distance));
                // A walking hero pulls the view back behind them. The pull fades out towards the
                // opposite heading, so walking at the camera does not spin it around.
                _followHold = Mathf.Max(0, _followHold - dt);
                if (_moving && !_lateralInput && _followHold <= 0)
                {
                    float away = Mathf.DeltaAngle(_yaw, NativeYaw(_target)) * Mathf.Deg2Rad;
                    _yaw = Mathf.Repeat(_yaw + Mathf.Sin(away) * Mathf.Cos(away * .5f) * FollowDegreesPerSecond * dt, 360f);
                }
            }
            else if (Framing == HeroFraming.Manual)
                pitch = Mathf.Lerp(20f, 52f, Mathf.InverseLerp(MinimumDistance, 9f, distance));
            if (Framing == HeroFraming.Combat && _wardenPulse.HasValue)
            {
                Bounds pulse = _wardenPulse.Value;
                focus = Vector3.Lerp(NativeTarget, pulse.center + Vector3.up, .55f);
                pitch = _entryProfile ? 32f : RestPitch;
                float fit = WardenFrameDistance(pulse, focus, ClampPitch(pitch + _pitchOffset));
                distance = Mathf.Max(_entryProfile ? 8.4f : _defaultDistance, fit);
            }
            if (_interactionFocus.HasValue && _interactionDialogue)
            {
                Framing = HeroFraming.Dialogue;
                focus = Vector3.Lerp(focus, _interactionFocus.Value, .76f);
                distance = Mathf.Max(distance, 3.7f);
            }
            else if (_interactionFocus.HasValue && !_manual && _dangerHold <= 0 && !_speaking)
                focus += Vector3.ClampMagnitude((_interactionFocus.Value - focus) * .2f, .65f);
            if(ScenicAutomatic){distance=6.8f;pitch=46f;}
            float blend = 1f - Mathf.Exp(-8f * dt);
            _framingDistance = Mathf.Lerp(_framingDistance, distance, blend);
            _pitch = Mathf.Lerp(_pitch, ClampPitch(pitch + _pitchOffset), blend);
            _focus = Vector3.Lerp(_focus, focus, 1f - Mathf.Exp(-10f * dt));
            // Scenery pushes the camera in (a wall at once, a slim prop fast) and releases it gently; in a fight only after a
            // short hold, so pillars passing through the view do not pump it in and out.
            float blocked = _framingDistance - ClearDistance(out bool wide, out Bounds blocker);
            if (blocked >= _pullIn - .01f)
            {
                if (blocked > _pullIn) _pullIn = wide ? blocked : Mathf.Min(blocked, _pullIn + SlimPullInSpeed * dt);
                _releaseHold = Framing == HeroFraming.Combat ? FightReleaseHold : 0f;
            }
            else
            {
                _releaseHold = Mathf.Max(0f, _releaseHold - dt);
                if (_releaseHold <= 0f) _pullIn = Mathf.Lerp(_pullIn, blocked, 1f - Mathf.Exp(-5f * dt));
            }
            if (_pullIn < .001f) _pullIn = 0;
            _pullIn = Mathf.Min(_pullIn, Mathf.Max(blocked, _framingDistance - .05f));
            SkirtPillar(blocker, dt, !wide && blocked > _pullIn);
            PlaceCamera();
        }
    }
}
