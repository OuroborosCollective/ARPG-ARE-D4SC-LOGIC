---
run_id: WOODLAND-20261206
task_id: INT-001
producer: pm
status: reviewed
revision: 1
---

# Woodland integration review

## Contract compatibility

The delivered integration is based on `9ef9b1d2801cf607c47612430425dc8c06a6fdf8`. PM independently inspected the four production diffs, the fourteen-file handoff receipt, collector output, and native XML/readback. All fourteen delivered product/test hashes still match `tasks/MOB-001.handoff.json` and the public `implementation-product-manifest.json` (SHA-256 `b77124095653ed11e6204ea0eb52fc93b65bad3cb6706b80d4be518c8e26d0d1`). The MOB report reconciles all seven assigned requirement/capability pairs, the final three collector records and the implementation summary. No product file was changed during integration review.

| Boundary | Reviewed integration behavior |
| --- | --- |
| Deterministic generation | The old sixteen monster draws and four chest draws retain their order; eight new draws follow. The baseline comparisons cover 128 seeds and preserve terrain, first-sixteen spawns, chests and old loot. |
| Persistence and lifecycle | Versions 1/2 select sixteen monsters; versions 3/4 select twenty-four. Loading, respawn and bear-cave return retain the current generation. Only a genuinely generated next run advances legacy population. The outer save format remains unchanged; older binaries cannot read the new inner versions. |
| Current-main combat | `SavedCooldown`, `TryReadSavedCooldown`, companion marks, Nordwechsel handling, `WeaponFlagsFit` and the 100-ms simulation tick remain intact. Historical primary-editor cooldown/Fjord changes were not copied. |
| Guaranteed inventory | New-range guaranteed receipts cannot be acquired before population expansion; legacy readers now reject those receipts without restricting historical generic receipts or applying the current seed to old acquired gear. Positive crypt-knight, Aschbeter and final-crypt receipt cases remain valid. |
| Pending supply | Validation runs after canonical bag/section parsing and Woodland restoration, only for the exact active Woodland area. The source must belong to the actual dead roster, correct seed/depth/kind and elapsed tick. Bounds precede indexing. Generic inventory remains independent of the current map. |
| Runtime projection | Existing production projection consumes authoritative monsters. Both actual native tests compare identities/positions, save through the production pause adapter, destroy the old runtime and restore through a new runtime and PlayerPrefs. |

No backend API, database or external persistence contract is introduced. Public Core and Unity runtime remain the affected application; private-art quality, APK/device testing and deployment are outside this run's scope.

## Post-integration full validation

After MOB completed, PM executed all three declared application checks under `run_without_network.py`. The runner installed irreversible Linux seccomp/NO_NEW_PRIVS enforcement and observed denied IPv4, IPv6 and Unix socket creation before attesting network-disabled execution. No protected workflow or policy was modified.

| Check | Actual result | Runtime-owned record |
| --- | --- | --- |
| `sdlc_test`, Release CoreVerification | Passed, 29,926 assertions, 2026-12-06 11:19:35–11:19:49 UTC | [EVD-662124360c90815e](../../evidence/commands/EVD-662124360c90815e/evidence.json) |
| `sdlc_typecheck`, Release build | Passed, zero warnings/errors | [EVD-f62fa98afa96f3d7](../../evidence/commands/EVD-f62fa98afa96f3d7/evidence.json) |
| `mobile_analyze`, existing Preflight suite | Passed, 73 cases: 72 passed, 1 skipped | [EVD-c3fe715eb9f2598d](../../evidence/commands/EVD-c3fe715eb9f2598d/evidence.json) |

The old-core population RED and the two newly admitted legacy-receipt counterexamples remain in the public evidence dossier. Byte-identical attacked saves distinguish changed acceptance from different test inputs. A transient test-only compile error remains preserved in its failed collector record; the corrected complete checks were rerun. None of these failures is relabeled as a pass.

## Native execution and source/configuration binding

PM read the actual final [XML](../../../../../docs/evidence/woodland-density-20261206/native-config/woodland-density.xml), [launch](../../../../../docs/evidence/woodland-density-20261206/native-config/launch.json), [pre-restoration record](../../../../../docs/evidence/woodland-density-20261206/native-config/readback-before-restore.json) and [readback](../../../../../docs/evidence/woodland-density-20261206/native-config/readback.json). Both named population/cold-restore cases passed with zero failures/skips and exit 0 at **2026-12-06 11:16:56–11:16:58 UTC**. XML SHA-256 is `ec4a16d2c3fd2ea85e6e2947c88acb97b9eedff82e5c6dfdaf73401487b167e9`; readback SHA-256 is `7f2a08680c7a42a8cc0bde607e7c2a727570b556b0d49de8d94fa5021990085d`.

The isolated native project uses public main plus the exact five delivered C# inputs. The 2,942-file pre-run source manifest has SHA-256 `99718137e66ae4328db8cae82b7cff061dfe3c43ee6101db0c6a624b18cab571`. All source-file identities remained unchanged. Unity serialized three platform settings during execution: whitespace at empty `ps4NPTitleSecret` and `metroCertificatePassword`, plus an automatically generated `ps4Passcode`. The sanitized record retains field names, operation shapes and line hashes, excluding its generated value. After settings restoration all tracked file hashes again match the pre-run manifest. Byte-identical in-run ProjectSettings is explicitly not claimed.

The actual native evidence is for shipped fallback visuals and cold restoration in that isolated project. The recovered primary editor, integrated worktree and native project have distinct source identities. Historical dirty-primary XML and the earlier four-file candidate run are not used to approve the integrated source. Earlier five-file XML remains supplemental evidence.

## Open integration risks and handoff

No blocking integration defect remains in the reviewed scope. Independent QC must still verify every approved REQ/AC, the restored-save boundaries and exact evidence identities before its own recommendation. The Director consultation was attempted by root but returned `BLOCKED/ASHEN_REVISION_MISMATCH`; no successful advice is claimed. This does not substitute for the actual source and runtime checks recorded here.

New-format saves require the updated build. Private-art quality, performance, whole-primary-editor health, physical devices, release publishing and product-owner acceptance remain outside these passes. Root owns the separate bounded primary backport, public dossier, Memory entry and repository publication. Integration review authorizes the next independent QC stage, not a release or a product-owner decision.
