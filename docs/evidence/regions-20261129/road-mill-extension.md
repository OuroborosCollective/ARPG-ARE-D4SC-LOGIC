# Road and mill traversal, issue #70

The historic hunt, supply branches, return passages and mill shortcut are covered by the regional progression tests. The remaining work is to let the player walk into the terrain outside the current 54 m square, save there, quit and continue.

## Published map data

At baseline `32b771b32049aa4f63ab8384a88f800a13bbb1a6`, `JourneyWorldAuthoring.BuildRegionalLandscapes` publishes the following 129 × 129-node maps with 2 m sample spacing and origin (−128 m, −128 m). The probe loads each shipped binary with `ForgedWorldMap.FromBytes`, which verifies the serialized checksum. It then queries the production movement predicates with the canonical 450 mm player radius. Run `bash docs/evidence/regions-20261129/road-mill-geometry.sh` at the repository root using .NET 8.

| Resource | Author seed | WorldForge content hash | SHA-256 |
| --- | ---: | --- | --- |
| `region.aschenstrasse.v1` | 842012 | `E7AC39E87A219974` | `36d2f7021313befba0231445caafd4722ea212f2ac23450b77fbad3f22e062c0` |
| `region.alte-muehle.v1` | 842013 | `B6E438669DB864E7` | `d0ac8edcafecbdf119ef0046c788bbdb408222b72b44a56fc46f857b2ddcafbb` |

| Measured property | Road | Mill |
| --- | ---: | ---: |
| Historical standable positions dropped by wholesale replacement, sampled at 1 m | 31 / 3,025 | 29 / 2,929 |
| Standable samples beyond ±27 m, sampled every 2 m from −125 m to +125 m | 14,971 | 14,966 |
| Baked arrival Z coordinate | −116 m | −116 m |
| Baked height at the coordinates of the existing mill shortcut | 2,931 mm | 3,810 mm |

These are sampled map queries. They do not measure connectivity or establish that the running game admits those positions. The existing return gate is at −24 m. The current `ArenaSimulation.CanStand` rejects outer positions in both acts. Unity’s `GroundHeight` returns zero there, and `BorderlandLandscape.Surface` uses a separate float blend around the foreground.

## Save and migration work

1. Load immutable road and mill maps into a region catalog before primary and backup checkpoint validation. Bind region ID, format revision and published map hash. The current journey catalog requires cave, treasure and rest anchors. These regional maps provide arrival, centre, onward, east and west. Keep each catalog’s contract.
2. Retain the original story collision, spawns and triggers across the historic core. For the outer area use the published walkability and blocking obstacles, including player clearance. Sample the same boundary height field for the rendered walking surface and characters. Prove continuous routes across the seam in both directions. Preserve the original encounter path inside the central square. `StepRoadEncounter` currently moves a pursuing bear directly toward its target, so outlying targets and committed attacks need geometry validation.
3. Introduce a versioned regional-visit checkpoint. AC10’s `HunterEncounter.TryRead` admits only ±27 m for the hero, bear, committed strike and traveler. It captures the hero only after the encounter starts. The mill normally restores to its entrance, and the AC18 companion reader caps both poses at ±60 m in these two acts. Regional coordinates and their actors require map identity before accepting them. Verify hero, companion, combat state and RNG together. Preserve the historical save bytes while the new state is unused.
4. Specify downgrade behavior before writing external positions. AC22 preserves unknown sections while an older reader uses the inner checkpoint. A new section alone can therefore load the wrong pose silently. Exercise last-compatible save retention and version recognition with the historical reader. A reader lacking the referenced bytes must preserve the saved slot and its backup.
5. Exercise the primary slot, backup, area re-entry, pause, application restart and following or waiting companion at outer coordinates in Unity. Replay the same input/tick stream after restoration. Check all three mill supply choices, the physical return and shortcut, the hunter encounter, old checkpoint bytes, a wrong map hash, blocked outer paths and positions beyond the 256 m bounds. Keep #70 open until a revision containing that movement and save path passes these checks.
