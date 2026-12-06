---
run_id: WOODLAND-20261206
task_id: PM-004
producer: pm
status: ready_for_product_owner_review
revision: 1
---

# Woodland density: Product Owner review package

## Delivered scope

The owner-approved density change recovered from CodeRabbit task `5847cec3-2172-4720-b53e-03521c15c4c6` is integrated into the current ARPG source and published in [PR #245](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/245). New procedural Woodland runs contain 24 monsters, identities 200–223. Existing saved runs retain sixteen monsters and token versions 1/2 until the existing actual next-run transition generates a new run. New generations write versions 3/4. Loading, respawn and bear-cave return preserve the active generation, seed and run identity.

The old terrain, first sixteen spawn records, chest decisions and corresponding loot remain reproducible. Eight extra monster draws occur after the old draw sequence. Main's saved cooldown/companion encoding, Nordwechsel continuation, weapon flag rules and 100-ms authoritative tick remain intact. ResourceLand's separate six farm guards and the older editor's unrelated terrain/Fjord changes are outside this port.

Four production files and ten test/fixture files form the delivered implementation. Their [fourteen-file manifest](../../../docs/evidence/woodland-density-20261206/implementation-product-manifest.json) has SHA-256 `b77124095653ed11e6204ea0eb52fc93b65bad3cb6706b80d4be518c8e26d0d1`. The affected application is the existing mobile/Core/Unity project; no backend API, database or external persistence contract is introduced.

| Source identity | Revision |
| --- | --- |
| Preserved main baseline | `9ef9b1d2801cf607c47612430425dc8c06a6fdf8` |
| Reviewed local publication snapshot | `3e41b674b2a356e15fd52fa2fd287008fb07847a` |
| Actual initial PR #245 head | `c84ed98049c9e6374059fff9c27a70d81df79de6` |
| Identical local/published Git tree | `e04f452b0118b9698ed74a6168ff585cbdaaa7ff` |

QC and PM independently observed the actual GitHub PR and read fetched immutable objects. All 163 changed published blobs match the reviewed local snapshot; all fourteen product/test SHA-256 values match the executed source manifest and current worktree. The [publication readback](../../../docs/evidence/woodland-density-20261206/publication-readback-initial.json), SHA-256 `0c1921c3d2c62f75f6acc631aac2e21c0920d4b99a0b1b666385de13a05d03d2`, preserves the remote ref, parent, tree and per-file identities. This is explicit source equivalence; no extra runtime execution under the later publication commit ID is claimed.

The subsequent documentation-only completion publication must preserve these fourteen hashes. Its future commit identity and final GitHub CI outcome are not invented here; root owns the final publication/readback.

## Requirement and acceptance coverage

Independent QC passed all twelve approved acceptance criteria and covered all seven requirements. The [coverage matrix](artifacts/qc/requirement-coverage.md), [test cases](artifacts/qc/test-cases.md) and [execution results](artifacts/qc/execution-results.md) provide the case-level evidence.

| Requirement | Criteria | Delivered and verified behavior |
| --- | --- | --- |
| REQ-001 | AC-001 | Twenty-four unique authoritative identities and new token variants survive save/load. |
| REQ-002 | AC-002 | Independent legacy versions 1/2 remain sixteen, round-trip byte-identically and reject malformed shape/version combinations. |
| REQ-003 | AC-003, AC-004 | Actual full exit/re-entry migrates once; reload, respawn and cave return preserve the current generation. |
| REQ-004 | AC-005, AC-006 | 128 independent baseline seeds retain old generation/RNG/loot; legitimately acquired historical equipment survives a true seed change. |
| REQ-005 | AC-007 | The 100-ms tick and deterministic replay/hash/save behavior remain intact. |
| REQ-006 | AC-008, AC-009 | Current-main contracts survive unchanged regressions; appended sources use real kill/drop/pickup/load paths and invalid current-map provenance is rejected. |
| REQ-007 | AC-010–AC-012 | Actual command execution, native population/cold-restore evidence and published immutable-source equivalence are independently established. |

## Evidence and quality gates

The unchanged baseline completed 27,816 assertions. Final implementation, post-integration validation and independent QC each completed 29,926 assertions, including 2,110 added density assertions. Frozen historical expectations were captured from untouched baseline source before product edits; all 315 baseline source identities were independently compared with actual Git blobs. The reference covers 128 seeds and five original save/token pairs. Its capture source, hashes and explicitly arranged combat fixtures remain documented in [fixture provenance](../../../Tests/CoreVerification/Fixtures/woodland-legacy-9ef9b1d-provenance.md).

| Verification phase | Actual result | Runtime-owned evidence |
| --- | --- | --- |
| Implementation | Core 29,926; build zero warnings/errors; Preflight 72 passed, 1 skipped | `EVD-4cab06755b7bbe2d`, `EVD-08c41a4860103edb`, `EVD-7897f4d1afb64136` |
| Post-integration full validation | Same complete Core/build/Preflight outcomes | `EVD-662124360c90815e`, `EVD-f62fa98afa96f3d7`, `EVD-c3fe715eb9f2598d` |
| Independent QC | Core 29,926; build zero warnings/errors; Preflight 72 passed, 1 skipped | `EVD-59a269d57c76cd7e`, `EVD-8a05101e4ac48578`, `EVD-93f66b8ad8a975dd` |
| Native Unity | Two population/cold-restore cases passed; zero failures/skips; exit 0 | [Original XML](../../../docs/evidence/woodland-density-20261206/native-config/woodland-density.xml) and [source/configuration readback](../../../docs/evidence/woodland-density-20261206/native-config/readback.json) |

Command records and their unmodified original output are under [evidence/commands](evidence/commands/). The declared network-disabled commands used actual irreversible Linux seccomp/NO_NEW_PRIVS enforcement and live denial probes before setting the collector attestation. Policies and the runtime were not weakened.

The initial published head also has completed GitHub CI evidence: `Core deterministic verification` run `47647427834` succeeded with all four jobs successful. The separate licensed Unity workflow `47647427670` was skipped. PM read the [revision-bound CI snapshot](../../../docs/evidence/woodland-density-20261206/github-ci-initial.json), SHA-256 `3d58185d791f90d454e651082e3f7319ad47e80c686040b9cafdc59b5784118e`. These results apply to `c84ed98049c9e6374059fff9c27a70d81df79de6`; neither the later documentation commit's CI nor native VPS results are relabeled as this workflow's outcome.

The final native run occurred at 2026-12-06 11:16:56–11:16:58 UTC, using the exact four Core files plus the native test file in an isolated current-main project. XML SHA-256 is `ec4a16d2c3fd2ea85e6e2947c88acb97b9eedff82e5c6dfdaf73401487b167e9`. The two cases use actual production projection, pause saving, complete old-scene destruction and fresh-runtime restoration through PlayerPrefs. A 2,942-file source manifest and actual assembly hashes bind the execution. Unity's three platform settings serialization changes were captured before restoration, with generated values omitted. All tracked files match their original hashes after restoring settings; in-run byte-identical settings is not claimed.

Requirements, mobile, integration and QC gates are passed with their actual evidence. API-contract, backend and web gates are not applicable to the saved scope. PM reviewed the independent [QC recommendation](artifacts/qc/qc-recommendation.md); no required criterion is blocked or untested.

## Defects and disposition

Two first-candidate regressions were demonstrated with byte-identical baseline/candidate saves: an impossible guaranteed pending supply from source 216 in a legacy run, and an impossible ordinary guaranteed inventory item from source 216 without a pauldron award. Both were narrowly repaired and independently retested. Original RED logs, attacked save bytes and failed historical collector output remain preserved. Valid historical and non-Woodland receipts remain covered positively; pre-existing generic receipt acceptance was not mislabeled as a new defect.

`DEF-001` and `DEF-002` are resolved. The original `BLK-QC-001` publication prerequisite remained blocked until the actual PR and immutable-source comparison existed; it is now resolved by AC-012's direct readback. There are no unresolved product defects or required evidence blockers. [Defect records](artifacts/qc/defects.md) retain the original observations and independent retest disposition.

## Known limitations and deferred items

No new scope exception or DEC waiver was used to pass a required criterion. The following limits follow the approved [scope](scope.md), [assumptions](assumptions.md) and actual evidence boundaries:

- New token versions 3/4 require the updated build. Old binaries are not made forward-compatible; old saves remain readable by this integration.
- The single Preflight skip is `test_provisioned_entrance_has_verified_brick_materials_and_normal_import`: the licensed Mansion entrance is not provisioned in this checkout. It is not counted as passed.
- Native evidence covers two targeted fallback projection/cold-restore cases. It does not establish a full native suite, private-art quality, APK/device behavior or performance.
- The older dirty primary editor remains a distinct source state. Root's two-guard backport has its own offline, real-editor compilation and actual-DLL probe evidence in the [public dossier](../../../docs/evidence/woodland-density-20261206/acceptance.md); it is not substituted for current-main runtime evidence or a whole-editor health claim.
- Director consultation was attempted but blocked on revision mismatch. No successful advisory approval or bypass is claimed.
- Root owns the single Memory entry, repository handoff and publication. This PM/QC closure adds no Memory entry, private assets, DOCX change, product edit or duplicate product test run.

## Product Owner decision

**Pending.** This package is ready for human review of PR #245 and its evidence. No `accepted` or `accepted_with_limitations` decision has been recorded. No merge, release or production deployment is claimed.

The next Product Owner action is to review the published change and record the actual acceptance decision when appropriate. Runtime finalization prepares that review; it does not manufacture human acceptance or mark the product delivery completed.
