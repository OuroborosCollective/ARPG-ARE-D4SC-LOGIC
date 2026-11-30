---
run_id: KGRAPH-001
task_id: INT-001
producer: pm
status: reviewed
revision: 1
---

# Integration report

## Commit and authority

The actual task commit is `73ae0ffdc714efae64f71e6aa23c930b785d2855`, tree `df8b3de96adf62a5d18cef8084554451b9fb555d`, parent `27a506c0f0fe7eefc45f375d342cbed407e4305f`, on `feat/issue111-verified-causal-inspection`. Root separately read the remote commit/branch, fetched it and advanced the local branch by expected-old comparison. [Original publication readback](inputs/source-publication1-readback.json) preserves that result. PM then independently read local HEAD, the empty `git status --porcelain`, and all six native handoff fingerprints before formal MOB completion. Subsequent changes are SDLC execution records only.

MOB's automatic handoff preceded the commit, as required by the helper. Report/assignment revision 2, the six-file receipt and all hashes reconciled; native validate-run passed. The mobile gate was independently approved from four real collectors and direct inspector outputs. The initial implementation and direct RED/GREEN preceded this Full run; the forward task validated the existing candidate and required no code correction. The temporary `documented` outcome was rejected by the frontend helper; REQ-008 is now `implemented` specifically because the required pre-QC package preparation actually exists, not because Owner acceptance occurred. Original diagnostic is preserved under artifacts/mobile/.

The 1.0.1 CLI rejects manifest.yaml as a publish-authority path and exposes no commit setter. PM did not bypass that boundary. The genuine commit is recorded in MOB's native completion transition and this report; the native nullable commit/branch fields are not claimed to have been populated. Scope review is the actual PM-002 artifact and requirements gate. No Owner decision has been recorded.

## Contract compatibility

This remains the configured generic mobile application at repository root; no Android or Unity execution follows from that label. No backend/web/database interface, save schema, gameplay owner or 100-ms tick source changes. The existing source graph remains `ashen.knowledge-graph.v1` / SOURCE_ONLY. The diagnostic adapter reads `ashen.core-camp-replay.v2` and produces `ashen.observed-knowledge-graph.v1` / MANAGED_CORE_REPLAY with BUILD_DECLARED binding. Its pin and independently rerun real replay precede every observed query.

## Post-commit execution

All four configured commands ran after the commit through the actual unshare user+network namespace with disabled attestation only inside that namespace. The native collector owns their result records.

| Command | Actual result | Native evidence |
| --- | --- | --- |
| sdlc_test | 25384 deterministic Core assertions passed | evidence/commands/EVD-6b22022657bbc5e3/evidence.json |
| sdlc_typecheck | Release build passed, 0 warnings/errors | evidence/commands/EVD-a77651d3cd36805c/evidence.json |
| mobile_analyze | 71 tests passed | evidence/commands/EVD-3861e441e266a5ff/evidence.json |
| foundation_verify | 78 tests passed | evidence/commands/EVD-330f13bce564da58/evidence.json |

A fresh inspector build and the complete existing verify.py also exited 0 after the commit, inside isolation. [Direct execution receipt](direct-inspector/execution-receipt.json), stdout/stderr, pin, [Camp receipt](direct-inspector/camp-replay.json), [readback](direct-inspector/camp-readback.json) and [export](direct-inspector/camp-observed-graph.json) preserve original outputs; these are explicitly direct evidence, not native collector records. All six product fingerprints were unchanged. The verifier exercised source saves/callers, independent real replay, four observed queries, canonical bytes and digest, known donation-to-NPC/dialogue/quest paths, cold reload, 13 pin-consistent hostile receipts, malformed calls and bounded input rejection.

| Post-commit identity | SHA-256 |
| --- | --- |
| Inspector DLL | `1fed3538b49ccbed491fba80e31c0a63471794462bc4d0e2603649906992e45e` |
| Camp receipt | `d43baf503fd649ba748dff7cf1ffa07af3e4edfc870f074a43b54b27e0b0e088` |
| Canonical observed graph | `770b76eec205276ad6d1ba5c0a3fe60a6649416a77542265771592e309e61f3e` |
| Export file | `5cb7d1753010ea892bedb1aad45de008b79699ea0d0bbc60ffc21fe5c83291a1` |

The changed revision-bound hashes are expected after the real commit; they do not upgrade this local run to clean CI evidence. The graph still has 14 nodes and 14 edges: 12 managed VERIFIED edges and two UNVERIFIED boundaries. Dorn learns the report at tick 12100, after the recorded controller evaluation at 12099; that future influence cannot be asserted. Actual Unity display is also unproved.

## Requirement handoff

REQ-001..007 / AC-001..007 are supported by the post-commit Core and direct Inspector results, with canonical ownership and evidence boundaries preserved. REQ-008 / AC-008 is the actual pre-QC integration package here, with history, commit, evidence and scoped measurements; QC must now independently verify it. The final PM-004 package will follow QC. Acceptance, merge and issue closure remain pending.

## Incoming measurements and earlier evidence

The copied [benchmark output](inputs/forge-benchmark-candidate.json), [environment](inputs/forge-benchmark-environment.json) and [complete observed-query cost](inputs/observed-query-cost.json) preserve Root's actual earlier execution unchanged. They describe the dirty candidate on the old base, not this new clean commit or a device. The existing three-NPC archive-graph fixture measured 140 ms simulation CPU over 10000 ticks, tick p95 13.745 microseconds, archive-graph build mean 68.576 microseconds, why mean 2.370 microseconds and 49446912-byte working set. Its NPC placement is controlled. Separately, the new full inspect-camp process including startup, 12100 real ticks, verification and export measured 0.486520343 seconds elapsed, 0.475112 seconds CPU and 52320 KiB maximum RSS. These are different scopes; no per-tick added cost or production budget is inferred.

The original pre-run [RED log](inputs/issue111-inspector-red.log), [build log](inputs/issue111-inspector-build2.log) and [GREEN log](inputs/issue111-inspector-green2.log) remain incoming direct records. They are never represented as pre-activation SDLC evidence. Raw collector stdout retains the original test-name trailing spaces; code/documentation whitespace review is separate from preservation of exact logs.

## Remaining boundaries

Independent QC is next. Root's final PR must obtain its own exact final-head clean CI and artifact readback after the evidence commit; that future gate is not marked passed here. No actual Unity/UI, APK or device claim is made. The optional view is outside approved CLI scope, not an accepted unproved implementation. No production service, policy, runtime framework, install or deployment was changed. There is no material unresolved scope decision or observed product defect in this review.
