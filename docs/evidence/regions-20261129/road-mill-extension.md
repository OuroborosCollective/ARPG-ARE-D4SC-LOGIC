# Road and mill traversal, issue #70

The road and the mill now join their historical 54 m square to their published 256 m WorldForge terrain. The original quest triggers, encounter, passages and shortcut keep their coordinates.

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

These measurements compare the baseline collision data. The joined layout keeps every original standable point in the central square. Beyond it, the published walkability and blocking obstacles decide movement. The central height stays zero up to the 28 m seam. The actor and rendered ground share the same 4 m triangles and integer interpolation across the outer terrain.

## Checkpoint behavior

A character’s first trip into the outer terrain activates AC23 region revision 1. Its header binds both content hashes before the reader validates positions. Missing maps, a different revision or an invalid outer position prevent loading. The inner road encounter still owns its bear, the social ledger owns its recorded consequences and the companion keeps its status and area. The regional visit records the local player's current and prior position, health, resource, facing, movement, tick and deterministic RNG. A resumed fight starts at rest. Characters whose movements stay inside the legacy floor continue to use their existing format.

The Unity entry profile stores active AC23 saves under `ARE_ARPG_entry_v1_regional_v1` and its `_backup` key. An older installation can still read its last compatible `ARE_ARPG_entry_v1` checkpoint. A newer installation gives the regional slots priority. A map-validation failure leaves both progress histories available for recovery.

## Verification

`BorderlandVisitTests.Run` uses the resources listed above and the normal Core input and travel paths. It visits both sites beyond 120 m and compares world hashes before and after a cold read and for each of the next 40 ticks. It exercises a rescued hunter following beyond 90 m, dismissal, a return to the village and an offsite reload with the hunter still waiting. It saves during a real dodge and checks that player and companion health and bear death persist with no action in flight. Negative cases resign the checkpoint after changing the map identity or placing the actor against the blocked edge.

`PublishedRoadAndMillOuterGroundUsesRealSlotsAndColdResume` is the Unity PlayMode acceptance case. It traverses both sites, casts a ray against the rendered ground mesh, compares the hero's ground height, writes the application’s PlayerPrefs slot, recreates AshenEntry and checks the restored coordinates and retained legacy slot. The integrated revision's Unity XML records its execution result.
