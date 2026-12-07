---
run_id: "WOODLAND-20261206"
task_id: "QC-001"
producer: qc
status: reviewed
revision: 3
---

# Execution results

| TC ID | REQ IDs | Result | Evidence | Executor | Executed at |
| --- | --- | --- | --- | --- | --- |
| TC-001 | REQ-001 | passed | EVD-59a269d57c76cd7e; source review below | qc | 2026-12-06 11:22:23–11:22:39 UTC |
| TC-002 | REQ-002 | passed | EVD-59a269d57c76cd7e; source review below | qc | 2026-12-06 11:22:23–11:22:39 UTC |
| TC-003 | REQ-003 | passed | EVD-59a269d57c76cd7e; source review below | qc | 2026-12-06 11:22:23–11:22:39 UTC |
| TC-004 | REQ-003 | passed | EVD-59a269d57c76cd7e; source review below | qc | 2026-12-06 11:22:23–11:22:39 UTC |
| TC-005 | REQ-004 | passed | EVD-59a269d57c76cd7e; source review below | qc | 2026-12-06 11:22:23–11:22:39 UTC |
| TC-006 | REQ-004 | passed | EVD-59a269d57c76cd7e; source review below | qc | 2026-12-06 11:22:23–11:22:39 UTC |
| TC-007 | REQ-005 | passed | EVD-59a269d57c76cd7e; source review below | qc | 2026-12-06 11:22:23–11:22:39 UTC |
| TC-008 | REQ-006 | passed | EVD-59a269d57c76cd7e; source review below | qc | 2026-12-06 11:22:23–11:22:39 UTC |
| TC-009 | REQ-006 | passed | EVD-59a269d57c76cd7e; source review below | qc | 2026-12-06 11:22:23–11:22:39 UTC |
| TC-010 | REQ-007 | passed | All three QC collector records; RED/source review below | qc | 2026-12-06 11:22:23–11:22:39 UTC |
| TC-011 | REQ-007 | passed | NATIVE-FINAL; XML/test-body/source review below | qc | Native 11:16:56–11:16:58 UTC; QC inspection 2026-12-06T11:24:41+00:00 |
| TC-012 | REQ-007 | passed | PUB-INITIAL; actual PR #245 and independent immutable source comparison | qc | 2026-12-06T12:09:09+00:00 |

## Evidence register

Paths below are relative to the run unless they start with `docs/` or `Tests/`, which are repository relative. QC executed the commands through the inspected seccomp/NO_NEW_PRIVS wrapper. The launch directly returned denied IPv4, IPv6 and new Unix sockets before collector attestation. `check-task` exited 0 with no diagnostics. No manual evidence record was written.

| Evidence | Actual outcome | Original record / output |
| --- | --- | --- |
| EVD-59a269d57c76cd7e | 29,926 Core assertions passed; 2,110 density assertions; empty stderr | [record](../../evidence/commands/EVD-59a269d57c76cd7e/evidence.json), [stdout](../../evidence/commands/EVD-59a269d57c76cd7e/stdout.txt), [stderr](../../evidence/commands/EVD-59a269d57c76cd7e/stderr.txt) |
| EVD-8a05101e4ac48578 | Release build passed; 0 warnings, 0 errors | [record](../../evidence/commands/EVD-8a05101e4ac48578/evidence.json), [stdout](../../evidence/commands/EVD-8a05101e4ac48578/stdout.txt) |
| EVD-93f66b8ad8a975dd | 73 discovered: 72 passed, 1 skipped; exit 0 | [record](../../evidence/commands/EVD-93f66b8ad8a975dd/evidence.json), [stdout](../../evidence/commands/EVD-93f66b8ad8a975dd/stdout.txt), [stderr](../../evidence/commands/EVD-93f66b8ad8a975dd/stderr.txt) |
| NATIVE-FINAL | Two named native PlayMode cases passed; 0 failed, 0 skipped; exit 0 | `docs/evidence/woodland-density-20261206/native-config/woodland-density.xml`, launch, exit and both readbacks |

Collector record SHA-256 values respectively: `b034c0dff4b6b13386e73af039b09fd7121c36749a09c40fe6755e838750333f`, `1c48f0f4bb96a78badab04355c0aa5f291e534c2774dddbec32d62fd5c6606c3`, `8bfea0813b7128cb0676ecd8a1b9e31225f68fd9890194fb97c3e75fdab7b80a`. Core stdout SHA-256: `00e381a88f8f9855021afca2803d13de44c893dd0388d9cbc2fdb75d47590ed9`. Preflight stderr SHA-256: `6da01615b1bb6c47ad5679d1f4a0bbc1cf022f7b55000c630542c7ac3156fa56`.

The skipped case is `test_provisioned_entrance_has_verified_brick_materials_and_normal_import`: “The licensed Mansion entrance is not provisioned in this checkout.” It is not a passed test. Private Mansion art is outside this acceptance scope. Original stdout, including its printed failure-status diagnostic, remains intact; the unittest summary and exit code above are the suite result.

## Independent source and causal review

All fourteen current product/test file hashes matched the handoff receipt and product manifest before and after independent checks; manifest SHA-256 `b77124095653ed11e6204ea0eb52fc93b65bad3cb6706b80d4be518c8e26d0d1`. The checkout HEAD during execution was baseline `9ef9b1d2801cf607c47612430425dc8c06a6fdf8` with those integrated working-tree bytes. This is not a claim that unchanged baseline code produced the feature result.

All 315 source identities in `docs/evidence/woodland-density-20261206/baseline-source-manifest.json` independently matched `git show` at that baseline; manifest SHA-256 `1cac55c35f4e27df7432551130f39facbdfa0aea35380162449b6312a92a8a53`. The frozen capture, 128 seeds and five save/token pairs match the hashes in `Tests/CoreVerification/Fixtures/woodland-legacy-9ef9b1d-provenance.md`. The capture rejects a non-16 source and uses actual old kill/pickup/equip/save paths with explicitly labeled low-health/position fixtures. Expected data is never rewritten by the new test. Current test bodies compare all original floor/height/spawn/chest/loot fields and appended RNG kinds; original forty-draw order is retained in the production diff.

Existing combat, weapon equipment, companion and Nordwechsel test files and current-main `LootCatalog.cs`/`CharacterProgression.cs` are byte-identical to baseline. The inspected existing-test edits only move the new-run expectation 16→24, add 216/223 acceptance and move the first invalid ID to 224; no assertion is disabled. Save cooldown calls, companion encoding, Nordwechsel continuation and WeaponFlagsFit remain current-main contracts. The new pending-supply read occurs after canonical parsing and checks the actual current dead roster with bounds before indexing. Historical collected receipts retain original-seed rules.

Original population, supply and inventory RED logs remain in `docs/evidence/woodland-density-20261206/`. The retained baseline/candidate probes show the newly admitted defects with byte-identical saves: supply SHA-256 `18c75f2ff23fa29d86982fd903843e5935c682cbac0f1ddad0291a12d097dc44`; guaranteed inventory SHA-256 `ff98a29eebd4fe44ec25ba94a31cfe1c7dd11dcc3ccb4ae014be74fce3a16ee3`. QC independently observed the repaired negative assertions pass in its current Core output. Generic v1 inventory acceptance was historical; pending weapon rejection was historical; neither is mislabeled as a new repair. Earlier collector compile failure remains a failed historical record, not current success.

## Native source/configuration inspection

QC directly read final XML, launch, exit, pre-restoration record and final readback; it did not substitute the PM summary. The exact two named tests are `ExpandedWoodlandCreaturesAppearAndSurviveReload` and `LegacyWoodlandCreaturesAppearAndSurviveColdReload`. Their inspected bodies compare every Core identity and x/z position with active actual visuals, assert projection leaves hash/save unchanged, invoke the production pause save adapter, unload the old scene/runtime, and restore via a new `ArenaRuntime` and PlayerPrefs. Old runtime/visual destruction and unchanged generation/seed/run/tick are asserted. The legacy checkpoint is the unchanged baseline fixture, 794 bytes with SHA-256 `053f36aad077af1b04abf93d4cff62d9cf82e4161f8b7bf2ae30cc2b489e06a3`.

Native XML SHA-256 `ec4a16d2c3fd2ea85e6e2947c88acb97b9eedff82e5c6dfdaf73401487b167e9`; final readback `7f2a08680c7a42a8cc0bde607e7c2a727570b556b0d49de8d94fa5021990085d`; 2,942-file pre-run manifest `99718137e66ae4328db8cae82b7cff061dfe3c43ee6101db0c6a624b18cab571`. All five modified Unity C# inputs match the integrated files. Comparing the complete native manifest with this checkout yielded only Memory.md and four CoreVerification-only files as differences, none in runtime/Core/Unity test inputs; no missing files.

The readback explicitly records Unity's three platform settings serialization changes (`ps4NPTitleSecret`, `ps4Passcode`, `metroCertificatePassword`) and restoration afterward. No byte-identical in-run settings claim is made. Generated values stay omitted. The XML's missing outfit diagnostic is retained. The result establishes fallback projection/cold restoration, not private-art quality, performance, APK/device, the whole primary editor or a full native suite. Recovered dirty-primary history remains distinct.

## Publication closure: PUB-INITIAL

Observed 2026-12-06T12:09:09+00:00. QC directly queried GitHub `get_pr_info` for [PR #245](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/245): open, draft, unmerged; head `c84ed98049c9e6374059fff9c27a70d81df79de6`, base `9ef9b1d2801cf607c47612430425dc8c06a6fdf8`, 163 changed files. QC fetched the immutable published product manifest through GitHub; its Git blob identity is `0d619a5b4e5936883bc1f4fc5283551c1895cc1a` and its fourteen entries match the reviewed manifest.

QC independently read the genuinely refetched commit object: tree `e04f452b0118b9698ed74a6168ff585cbdaaa7ff`, parent `9ef9b1d2801cf607c47612430425dc8c06a6fdf8`. That tree equals reviewed local commit `3e41b674b2a356e15fd52fa2fd287008fb07847a`. Each of all 163 changed published blobs was compared with the reviewed commit and matched byte for byte. All fourteen published product/test files were independently SHA-256 hashed and matched both the implementation manifest and current worktree. This covers the actual original Core/native evidence files and QC first-pass artifacts included in that publication. No new runtime run on the differently identified publication commit is claimed; the binding is explicit source equivalence.

Durable publication observation: `docs/evidence/woodland-density-20261206/publication-readback-initial.json`, SHA-256 `0c1921c3d2c62f75f6acc631aac2e21c0920d4b99a0b1b666385de13a05d03d2`. It records actual remote-ref readback, tree/parent identity, all changed blob identities, command observations and the fourteen-file comparison. QC inspected these records and independently repeated the object/byte comparisons rather than accepting the boolean summary alone. During object reads Git emitted a stale alternate-object-path diagnostic left by environment recovery; all required fetched objects were available, every comparison command exited 0, and no object or identity gap remained. No repository repair was performed by QC.

The published acceptance report keeps the older primary editor separate. Its additional references were inspected for attribution: `primary/offline-verification.json` explicitly identifies its older source and standalone original/candidate comparisons; `primary/compilation-readback.json` identifies the actual Editor-produced Core DLL; `primary/offline/live-after/result.json` identifies that unchanged DLL, its module ID, actual exit 0 and the same seven save probes. The latter is explicitly a standalone Core run, not PlayMode. Private-art/performance/whole-editor and aborted native boundaries remain excluded. These separate primary observations do not replace the integrated-main acceptance evidence.

Root's later documentation-only completion publication must preserve the same fourteen implementation/test hashes. This QC recommendation assesses the actual published source above; it does not invent a future commit identity or approve a merge, release or human acceptance.

## Blocked tests

None. BLK-QC-001 was a real initial publication prerequisite and is now resolved by PUB-INITIAL. TC-012 passed only after the actual published identity and direct comparisons became available.
