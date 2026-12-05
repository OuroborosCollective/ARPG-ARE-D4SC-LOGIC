---
run_id: ASHEN-103
task_id: BA-001
producer: ba
status: reviewed
revision: 1
---

# Acceptance criteria

AC-HM-001. The running main Unity editor exposes a reachable route trigger from the resource land to the Mansion area.

AC-HM-002. A player traversal enters the route and returns through an explicit exit without teleport loops, one-way collider traps, or an unreachable spawn.

AC-HM-003. Navigation readback confirms a continuous traversable path over all required route segments; intentional locked areas are documented.

AC-HM-004. Meshes, materials, textures, shaders, bounds, normals, UVs, and colliders resolve without required-reference loss or fallback error materials.

AC-HM-005. Combat actors remain visible, targetable, and reachable in enabled combat spaces.

AC-HM-006. Save/load from before entry, inside the route, and after return preserves stable identities and route state without duplication.

AC-HM-007. The authority path remains 100 ms / 10 Hz and contains no wall-clock, host calibration, or unseeded randomness input.

AC-HM-008. At least three documented fixed dungeon seeds produce the same expected deterministic results before and after the route integration.

AC-HM-009. AssetDatabase and serialized-reference readbacks bind every required Mansion asset to the tested Unity and Git revisions.

AC-HM-010. Static and dynamic loading references are independently checked before any cleanup.

AC-HM-011. A verified restoration backup exists before deleting an old asset or import workspace.

AC-HM-012. The partial entrance and any partial Mansion route are never counted as full pack acceptance.
