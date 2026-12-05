# Discovery report — Haunted Mansion side path

## Observed starting point

The main workspace already holds a private Haunted Mansion entrance module inside the resource-land scene. Its prefab, meshes, materials, textures, collision hulls, scene hash, and a render receipt were inventoried. This proves an imported visual entrance only. It does not prove a traversable side route, a complete Mansion level, runtime activation, navigation, combat behavior, or persistence.

The original acquired pack remains intact. Its private manifest records 1,395 Unreal files and five maps. No full-pack conversion claim is made.

## Runtime ownership

- Deterministic gameplay authority remains under Assets/Scripts/Core.
- Unity-facing presentation and scene projections remain runtime/editor surfaces and must not redefine world seeds.
- The simulation tick remains 100 ms / 10 Hz.
- Host/render timing and calibration values must not enter simulation hashes.
- Existing save identity and route-state ownership must be read before implementation.

## Existing owner changes

The current dirty tree includes Rattlernest/Hcap work and Memory.md. These files are preserved. Mansion implementation must avoid overlap unless the route contract demonstrably requires it.

## Principal risks

- A scene asset may exist but be unreachable from the shipped runtime.
- Dynamic loaders can retain references that a static text search misses.
- Large art assets can make a deletion appear safe while breaking Addressables, Resources, serialized GUIDs, or editor-driven loading.
- Navigation and collider geometry can create one-way traps.
- Save/load can duplicate, reset, or orphan route state.
- Visual evidence can hide missing materials or fallback shaders.

## First implementation slice

Create a deterministic route-state contract and acceptance coverage for entering and returning from the resource land. Then bind the smallest scene/runtime projection required to make the route playable. Run Unity readback, traversal, navigation, combat-visibility, save/load, and fixed-seed regressions before any cleanup.

## Deletion gate

No asset or side project may be removed until the replacement is live, an independently read reverse-reference check includes dynamic loaders, and a restoration backup has been verified.
