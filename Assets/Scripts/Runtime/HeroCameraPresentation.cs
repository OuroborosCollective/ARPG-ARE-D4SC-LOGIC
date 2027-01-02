using System.Collections.Generic;
using AreArpg.Core;
using UnityEngine;
using Input = AreArpg.UnityClient.PlayerDevice;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        private bool CameraDangerNear(long x, long z)
        {
            long dx = x - _game.PlayerXmm, dz = z - _game.PlayerZmm;
            return dx * dx + dz * dz <= CombatSelectionRadiusMm * CombatSelectionRadiusMm;
        }

        private readonly List<Renderer> _occluderScan = new List<Renderer>();
        private readonly List<Bounds> _occluderBoxes = new List<Bounds>();
        private readonly List<Bounds> _lensOccluderBoxes = new List<Bounds>();
        private float _occluderRefresh;
        private Vector2 _orbitMouse;
        private bool _orbitMouseHeld;

        /// <summary>
        /// "Up" on the stick or keyboard means away from the camera. The rotated direction is an
        /// ordinary move input; the Core still decides every step.
        /// </summary>
        private void CameraRelativeMove(ref long x, ref long z)
        {
            if (_cameraRig != null) _cameraRig.SetMovementIntent(x);
            if (_cameraRig == null || (x == 0 && z == 0)) return;
            float yaw = _cameraRig.ViewYaw * Mathf.Deg2Rad, sin = Mathf.Sin(yaw), cos = Mathf.Cos(yaw);
            float worldX = x * cos + z * sin, worldZ = z * cos - x * sin;
            // The Core clamps each axis before normalising; keep the turned direction inside that range.
            float scale = Mathf.Min(1f, 10000f / Mathf.Max(Mathf.Abs(worldX), Mathf.Abs(worldZ), 1f));
            x = (long)Mathf.Round(worldX * scale); z = (long)Mathf.Round(worldZ * scale);
        }

        /// <summary>Desktop: hold the right mouse button on free world space and drag to turn the view.</summary>
        private void PollMouseOrbit(ArenaHudLayout layout)
        {
            if (Application.isMobilePlatform) { _orbitMouseHeld = false; return; }
            HandleMouseOrbit(layout, Input.mousePosition, Input.GetMouseButtonDown(1), Input.GetMouseButton(1));
        }

        private void HandleMouseOrbit(ArenaHudLayout layout, Vector2 screenPosition, bool pressed, bool held)
        {
            if (!held || _cameraRig == null) { _orbitMouseHeld = false; return; }
            Vector2 point = layout.ToGuiTouch(screenPosition);
            if (pressed)
            {
                _orbitMouseHeld = layout.IsWithinSafeArea(screenPosition) &&
                    !layout.BlocksCameraGesture(point, _game.GameOver, _game.NearestNpc() != null,
                        _game.IsVillage, _game.Progression.UnspentMasteryPoints > 0, _game.Progression.EntryAct == 2);
                _orbitMouse = point;
                return;
            }
            if (!_orbitMouseHeld) return;
            _cameraRig.Orbit(point - _orbitMouse);
            _orbitMouse = point;
        }

        /// <summary>
        /// Tell the camera which tall scenery could hide the hero. Renderer boxes only: no physics,
        /// no Core data. Floors, low props and region-sized shells are left out.
        /// </summary>
        private void RefreshCameraOccluders()
        {
            if (_cameraRig == null) return;
            _occluderBoxes.Clear();
            _lensOccluderBoxes.Clear();
            int visibleLayers = _camera != null ? _camera.cullingMask : ~0;
            void Scan(Transform part, bool fixedBuilding)
            {
                if (part == null || !part.gameObject.activeInHierarchy) return;
                bool northGate = _nordbogenArch != null && _nordbogenArch.parent == part;
                if (northGate)
                {
                    _occluderBoxes.AddRange(_nordbogenCameraBounds);
                    _lensOccluderBoxes.AddRange(_nordbogenCameraBounds);
                }
                part.GetComponentsInChildren(false, _occluderScan);
                foreach (Renderer renderer in _occluderScan)
                {
                    if (!renderer.enabled || !(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) continue;
                    // Frustum visibility depends on the previous shot. Only skip
                    // meshes excluded from this camera independently of its pose.
                    if (renderer.forceRenderingOff ||
                        renderer.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly ||
                        (visibleLayers & (1 << renderer.gameObject.layer)) == 0) continue;
                    if (northGate && renderer.transform.IsChildOf(_nordbogenArch)) continue;
                    Bounds box = fixedBuilding ? GateBuildingBounds(renderer.bounds) : renderer.bounds;
                    if (box.max.y < 1.5f || box.size.y < 1f) continue;
                    if (box.size.x > 30f || box.size.z > 30f)
                    {
                        // A long, thin wall (Aschenwacht's westwork) still hides the hero: it counts in pieces along its length.
                        // Region-sized shells and floors stay out.
                        if (Mathf.Min(box.size.x, box.size.z) <= 8f) AddWallPieces(box);
                        continue;
                    }
                    // Trim round props only for sight framing. Protect the lens against the full renderer bounds.
                    _lensOccluderBoxes.Add(box);
                    box.extents = new Vector3(box.extents.x * .8f, box.extents.y, box.extents.z * .8f);
                    _occluderBoxes.Add(box);
                }
            }
            foreach (Transform part in _chapterScenery) Scan(part, false);
            Scan(_gateBuildings, true);
            _occluderScan.Clear();
            if (_game != null && _game.InImmergruen) AddImmergruenOccluders(_occluderBoxes);
            for (int i = _lensOccluderBoxes.Count; i < _occluderBoxes.Count; i++)
                _lensOccluderBoxes.Add(_occluderBoxes[i]);
            _cameraRig.SetOccluders(_occluderBoxes.ToArray(), _lensOccluderBoxes.ToArray());
        }

        private void AddWallPieces(Bounds wall)
        {
            bool alongX = wall.size.x >= wall.size.z;
            float length = alongX ? wall.size.x : wall.size.z;
            int pieces = Mathf.CeilToInt(length / 20f);
            for (int i = 0; i < pieces; i++)
            {
                float start = (alongX ? wall.min.x : wall.min.z) + i * length / pieces;
                Vector3 center = wall.center, size = wall.size;
                if (alongX) { center.x = start + length / pieces * .5f; size.x = length / pieces; }
                else { center.z = start + length / pieces * .5f; size.z = length / pieces; }
                var piece = new Bounds(center, size);
                _occluderBoxes.Add(piece);
                _lensOccluderBoxes.Add(piece);
            }
        }

        /// <summary>Reads existing actors; neither camera context nor interpolation writes the Core.</summary>
        private void UpdateHeroCameraContext()
        {
            if (_cameraRig == null || _hero == null) return;
            _occluderRefresh -= Time.unscaledDeltaTime;
            if (_occluderRefresh <= 0f) { _occluderRefresh = 1.5f; RefreshCameraOccluders(); }
            bool moving = _game.PlayerXmm != _game.PrevPlayerXmm || _game.PlayerZmm != _game.PrevPlayerZmm;
            bool danger = _game.GameOver;
            Bounds? wardenPulse = null;
            foreach (var enemy in _game.Monsters)
            {
                if (enemy.IsDead || !CameraDangerNear(enemy.Xmm, enemy.Zmm)) continue;
                if (enemy.Rift == RiftFoe.Warlord && !_game.RiftBossAwake) continue;
                danger = true;
                if (_game.ChapterId != 2) break;
                if (enemy.Rift != RiftFoe.None)
                {
                    if (!enemy.RiftWarning) continue;
                    float cx = enemy.RiftTargetXmm * .001f, cz = enemy.RiftTargetZmm * .001f;
                    float span = enemy.RiftRadiusMm * .002f;
                    wardenPulse = new Bounds(new Vector3(cx, GroundHeight(cx, cz), cz), new Vector3(span, 0f, span));
                    break;
                }
                if (enemy.Kind != 3) continue;
                float x = enemy.Xmm * .001f, z = enemy.Zmm * .001f;
                float diameter = ArenaSimulation.EmberPulseRadiusMm * .002f;
                wardenPulse = new Bounds(new Vector3(x, GroundHeight(x, z), z), new Vector3(diameter, 0f, diameter));
                break;
            }
            var road = _game.Progression.Road;
            if (_game.Progression.EntryAct == 3 && road.Started && !road.Bear.IsDead && CameraDangerNear(road.Bear.Xmm, road.Bear.Zmm)) danger = true;
            foreach (var npc in _game.Npcs)
                if (npc.Memory.Health > 0 && npc.Mood == NpcDisposition.Hostile && CameraDangerNear(npc.Xmm, npc.Zmm)) danger = true;
            bool speaking = _atmosphere != null && _atmosphere.Subtitle.Length > 0;
            Vector3 speaker = _hero.position;
            if (speaking)
            {
                int id = _atmosphere.SpeakerId;
                if (id == 3) speaker = new Vector3(HunterEncounter.HunterX / 1000f, 1, HunterEncounter.HunterZ / 1000f);
                else if (_npcVisuals.TryGetValue(id, out var actor) && actor != null) speaker = actor.position;
            }
            _cameraRig.SetContext(moving, danger, speaking, speaker, wardenPulse);
        }
    }
}
