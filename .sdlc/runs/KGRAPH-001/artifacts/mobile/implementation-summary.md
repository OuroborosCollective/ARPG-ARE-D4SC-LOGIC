---
run_id: KGRAPH-001
task_id: MOB-001
producer: frontend
status: draft
revision: 2
---

# MOB-001: forward verification and integration of the issue 111 candidate

## Scope and chronology

Assignment `ASN-14218695037981288758`, revision 1, owns forward verification and integration of six incoming uncommitted source/test files. Native activation recorded the actual agent `/root/director_evidence/mob111` at 2026-11-30T18:56:23.448Z. The original implementation and direct RED/GREEN records predate this activation; they are inherited context, not execution delegated by this run. This task made no product corrections. Candidate file fingerprints before and after the fresh direct checks are identical.

The Git base remains `27a506c0f0fe7eefc45f375d342cbed407e4305f`; the six changes are still uncommitted. The run's generic `mobile` application label does not establish Android or Unity execution. PM's [requirements review](../pm/requirements-review.md), the [assignment](../../tasks/MOB-001.assignment.yaml), and facts revision 1 govern this delivery. The earlier acceptance narrative is `docs/evidence/knowledge-graph111-20261130/acceptance.md` in the repository.

## Candidate paths and preserved owners

| Path | Type | Existing candidate behavior being handed off |
| --- | --- | --- |
| `Tests/CoreVerification/CausalKnowledgeGraphTests.cs` | test | Ordinal IDs/order, reordered NPC insertion, and inclusive event/acquisition quota checks through canonical archive APIs. Volume fixtures remain test data. |
| `Tests/CoreVerification/CausalRegressionTests.cs` | test | Inspect only one of two real, independently stepped Core worlds every 500 ticks during the existing 10,000-tick comparison, including save/world/tick invariants and cold loads. |
| `Tools/Director/KnowledgeGraph/CampReplay.cs` | source | Replay receipt v2, read-only controller evaluation readback, preserved owner state, bounded receipt read, independent pin and same-binary replay comparison. |
| `Tools/Director/KnowledgeGraph/Program.cs` | source | Route the four `inspect-camp` query operations through the validated observed projection. |
| `Tools/Director/KnowledgeGraph/ObservedCampGraph.cs` | source | Sorted read-only graph projection, canonical digest, verified-path traversal, and explicit unsupported boundaries. |
| `Tools/Director/KnowledgeGraph/verify.py` | test | Real CLI queries, byte comparisons, cold load, provenance checks and hostile-receipt rejection. |

No `Assets/` source is changed. Core, save/migration, memory, controller, quest, Fadenwerk, WorldForge and presentation retain their existing canonical owners. The old archive graph contract remains `SOURCE_ONLY`; the new inspector is external diagnostic tooling and introduces no normal per-tick graph work. Parent-owned documentation and Memory changes are outside this task's six product changes.

## Fresh runtime-collector evidence

All four assigned commands ran after activation through the native `check-task` helper inside `unshare --user --map-root-user --net`, with the network-policy attestation set only inside that enforced namespace. The installed CLI was used without installation, configuration or policy changes. All commands exited 0; there were no remaining commands or native diagnostics.

| Assigned command | Actual result | Native evidence |
| --- | --- | --- |
| `sdlc_test` | 25,384 deterministic Core assertions passed | [EVD-4f19d68fbc44af13](../../evidence/commands/EVD-4f19d68fbc44af13/evidence.json) |
| `sdlc_typecheck` | Release build passed; 0 warnings, 0 errors | [EVD-77d4ba7eac3a2536](../../evidence/commands/EVD-77d4ba7eac3a2536/evidence.json) |
| `mobile_analyze` | 71 Preflight tests passed | [EVD-96a487b046e8f8c8](../../evidence/commands/EVD-96a487b046e8f8c8/evidence.json) |
| `foundation_verify` | 78 Director tests passed | [EVD-cf6a520a1c753c67](../../evidence/commands/EVD-cf6a520a1c753c67/evidence.json) |

Collection occurred from 18:57:52.951Z to 18:58:09.347Z on 2026-11-30. These records are runtime-collector owned; this summary does not generate or upgrade their status.

## Fresh direct inspector evidence

The inspector is not a declared collector command, so its fresh checks are explicitly direct evidence. [Execution receipt](direct-inspector/execution-receipt.json), [build log](direct-inspector/build.stdout.txt), [verifier log](direct-inspector/verify.stdout.txt), [camp receipt](direct-inspector/camp-replay.json), [independent pin](direct-inspector/camp-replay.sha256), [readback](direct-inspector/camp-readback.json) and [graph export](direct-inspector/camp-observed-graph.json) preserve the actual outputs.

`dotnet build Tools/Director/KnowledgeGraph -c Release --no-restore` and the existing `verify.py` both exited 0 between 18:59:59.791906Z and 19:00:17.296616Z, SDK 8.0.428. The inspector build had 0 warnings/errors. The direct receipt records a different network namespace from the host, only `lo`, no routes, and unchanged candidate hashes. An initial optional `socket.if_nameindex()` metadata probe was denied before any product command ran; its failure was reproduced and preserved in [attempt-01-receipt.json](direct-inspector/attempt-01-receipt.json) and stderr. Read-only `/proc/net/dev` and `/proc/net/route` supplied the replacement metadata without changing isolation or policy.

The real seed-9902 replay reaches tick 12,100. Donation event 3 at tick 44 is the parent of camp-choice event 5. Mara's direct acquisition 2 is the source of Dorn's reported acquisition 4 at tick 12,100. The accepted greeting selects `ashen.chronicle.camp.donation`; save and heard chronicle reference survive a real cold load. The export has 14 nodes and 14 edges: 12 `VERIFIED` within `MANAGED_CORE_REPLAY`, two `UNVERIFIED`.

The verifier ran all four queries, repeated exports, independent Python graph-digest calculation, known donation-to-NPC/dialogue/quest paths, incorrect-pin and malformed-command checks, and 13 altered receipts with recomputed matching pins. Foreign revision/binary, future source, orphan/self-parent, missing action/witness/report, controller action/mask, dialogue substitution and invalid edges were rejected through independent replay mismatch. An oversized receipt was rejected. Hostile receipts are test inputs, not runtime observations.

| Fresh direct identity | SHA-256 |
| --- | --- |
| Executed inspector DLL | `4c24fc8016ba6a52009188d1251c5bdd037181a2d24d90657d6991e74ec71c50` |
| Camp receipt | `d159dc95393b549e5a30dd647a1dd70a11051cb563cac83aa98e87d0a4e1a94e` |
| Canonical graph digest | `88fa57ea274eb7135d18bfc3eb82f7a7713bab4ebc649c441f853ce684a5de65` |
| Graph export including query wrapper | `7a04633fc21834a9283950095ef82f2fb4a8a579a453b85c65ec8b25fa252ed2` |

These match the earlier candidate identities but remain a new execution of the uncommitted candidate. `BUILD_DECLARED` and a DLL hash do not establish an exact clean source build or clean CI checkout.

## Requirement outcomes proposed for native handoff

| Requirement / capability | Outcome | Supporting observation |
| --- | --- | --- |
| REQ-001 / `read_only_owner_preservation` | implemented | Real twin-world Core invariants, direct receipt `inspectionUnchanged`, cold-load readback, and unchanged authoritative source paths. |
| REQ-002 / `causal_query_operations` | implemented | Fresh real CLI `export`, `dependents`, `why`, `unverified`; verified donation paths to NPC knowledge, dialogue and quest. |
| REQ-003 / `independent_replay_provenance` | implemented | Independent receipt pin plus same-binary real replay for each observed query; forged pin-consistent receipt rejected. |
| REQ-004 / `fail_closed_invalid_evidence` | implemented | Fresh negative CLI cases described above and existing Core causal regressions. |
| REQ-005 / `canonical_determinism` | implemented | Repeated byte-identical exports, Python digest comparison, ordinal/reordered-input Core tests. |
| REQ-006 / `tick_invariant` | implemented | Fresh Core assertions explicitly preserve `ArenaSimulation.TickMs == 100` and unchanged simulation timing sources. |
| REQ-007 / `explicit_proof_boundaries` | implemented | Actual source-only/observed query outputs; no verified path from donation to the earlier controller choice or Unity projection. |
| REQ-008 / `forward_reviewable_handoff` | implemented | Completed preparation of this actual pre-QC package: native records, candidate identities, direct replay outputs, chronology, scoped measurements and pending Owner state are present. |

For REQ-008, `implemented` means the completed preparation and evidence integration expressly required by AC-008. PM reviewed the actual package and direct receipt and confirmed that bounded interpretation. Independent INT/QC, commits, final Owner acceptance, merge and closure remain pending. The initial native dry-run rejected the earlier `documented` outcome; [its exact diagnostic](handoff-dry-run-result.json) is preserved. No schema, policy, assignment, collector status or product test was changed to obtain this outcome.

## Measurements and remaining boundaries

Root's separate, already executed managed-host benchmark is context for integration, not a MOB collector result. Original inputs are `/workspace/scratch/b6310ac69649/evidence/forge-benchmark-candidate.json` and `forge-benchmark-environment.json`; their scope is explicitly dirty candidate on the above base. The existing three-NPC, 10,000-tick fixture measured 140 ms simulation CPU, tick p50/p95/p99 9.888/13.745/46.698 microseconds, graph-build mean 68.576 microseconds, `why` mean 2.370 microseconds, and 49,446,912-byte process working set. That benchmark uses controlled NPC placement and is distinct from the naturally moving camp receipt. It establishes no production, Android, Unity, large-graph or device performance budget.

Dorn's recorded controller evaluation is tick 12,099, before his report at 12,100; that later report does not prove causation of the earlier choice. Actual Unity display remains unexecuted. Source-only adjacency, managed replay, root benchmark, prior RED/GREEN, and future clean CI evidence remain distinct. Independent INT/QC and final Owner review are still required. This task neither passes its own gate nor completes itself, and performs no commit, push, deployment, merge, issue closure or final acceptance. The runtime-generated delivery report and handoff receipt determine the actual handoff state.
