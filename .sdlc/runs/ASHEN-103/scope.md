# Scope — Haunted Mansion side path

## In scope

- Continue from the existing Haunted Mansion entrance module in Assets/PrivateArt/Ressourcenland/Mansion.
- Establish a playable, reversible side route from the resource land before Ember Rift into a Haunted Mansion gameplay area.
- Preserve the current main-workspace owner changes and the existing 100 ms / 10 Hz deterministic authority.
- Verify entry, return route, traversal, navigation, combat visibility, textures, references, save/load, and regressions over multiple fixed dungeon seeds.
- Use only acquired/private assets and keep all evidence private.
- Keep provenance bound to Git HEAD, Unity editor/build revision, source-asset hashes, and Unity readback.
- Treat the existing entrance module as partial intake, never as full pack acceptance.

## Acceptance boundary

The route is accepted only when the running main Unity editor proves:

1. the player can enter from the resource land and return without trapping;
2. the route is visible, textured, collidable, and navigable;
3. combat actors remain visible and reachable where combat is enabled;
4. save/load preserves the intended route state without changing world seeds;
5. fixed-seed dungeon regressions remain stable;
6. AssetDatabase and reference readbacks show no missing required assets;
7. independent evidence binds results to the tested revision.

## Out of scope

- The paused general Unreal-to-Unity conversion campaign.
- Claiming the complete 1,395-file Unreal pack as converted or accepted.
- Schieferstadt cityscape decisions.
- New rentals, provider isolation changes, public evidence, or private GitHub uploads.
- Deleting old assets or the import side project before replacement, reverse-reference checks, runtime proof, and a verified recovery backup.

## Delivery order

