---
run_id: "KGRAPH-001"
task_id: "QC-001"
producer: qc
status: draft
revision: 1
---

# Execution results

| TC ID | REQ / AC IDs | Result | Evidence, relative to run | Executor | Executed / inspected at |
| --- | --- | --- | --- | --- | --- |
| TC-001 | REQ-001 / AC-001 | passed | evidence/commands/EVD-026a2efdf6a47d03/evidence.json; artifacts/qc/direct-inspector/execution-receipt.json; artifacts/qc/source-and-handoff-review.json | /root/acceptance_audit | 2026-11-30T19:16:17.485145+00:00 |
| TC-002 | REQ-002 / AC-002 | passed | artifacts/qc/direct-inspector/verify.stdout.txt; artifacts/qc/direct-inspector/execution-receipt.json | /root/acceptance_audit | 2026-11-30T19:16:17.485145+00:00 |
| TC-003 | REQ-003 / AC-003 | passed | artifacts/qc/direct-inspector/execution-receipt.json; artifacts/qc/direct-inspector/verify.stdout.txt; artifacts/qc/direct-inspector/missing-pin.stderr.txt | /root/acceptance_audit | 2026-11-30T19:16:17.485145+00:00 |
| TC-004 | REQ-004 / AC-004 | passed | evidence/commands/EVD-026a2efdf6a47d03/evidence.json; artifacts/qc/direct-inspector/verify.stdout.txt; artifacts/qc/direct-inspector/execution-receipt.json | /root/acceptance_audit | 2026-11-30T19:16:17.485145+00:00 |
| TC-005 | REQ-005 / AC-005 | passed | evidence/commands/EVD-026a2efdf6a47d03/evidence.json; artifacts/qc/direct-inspector/execution-receipt.json | /root/acceptance_audit | 2026-11-30T19:16:17.485145+00:00 |
| TC-006 | REQ-006 / AC-006 | passed | evidence/commands/EVD-026a2efdf6a47d03/evidence.json; artifacts/qc/source-and-handoff-review.json | /root/acceptance_audit | 2026-11-30T19:14:42.723Z |
| TC-007 | REQ-007 / AC-007 | passed | artifacts/qc/direct-inspector/execution-receipt.json; artifacts/qc/direct-inspector/source-export.stdout.txt; artifacts/qc/direct-inspector/verify.stdout.txt; artifacts/qc/source-and-handoff-review.json | /root/acceptance_audit | 2026-11-30T19:16:17.485145+00:00 |
| TC-008 | REQ-008 / AC-008 | passed | artifacts/qc/source-and-handoff-review.json; artifacts/qc/direct-inspector/execution-receipt.json; artifacts/integration/integration-report.md | /root/acceptance_audit | 2026-11-30T19:18:07.428713+00:00 |
| TC-009 | REQ-001 / AC-001 | passed | evidence/commands/EVD-4a2614ed97ba96d5/evidence.json; evidence/commands/EVD-45d6ead870878850/evidence.json; evidence/commands/EVD-ca9baaa2ea474524/evidence.json | /root/acceptance_audit | 2026-11-30T19:14:46.768Z |
| TC-010 | REQ-004 / AC-004 | passed | evidence/commands/EVD-026a2efdf6a47d03/evidence.json; evidence/commands/EVD-ca9baaa2ea474524/evidence.json | /root/acceptance_audit | 2026-11-30T19:14:42.723Z |

## Native collector executions

Command: `unshare --user --map-root-user --net env CODEX_SDLC_NETWORK_POLICY=disabled PATH=<provided SDK>:$PATH node <pinned1.0.1 CLI> check-task KGRAPH-001 QC-001 --command sdlc_test --command sdlc_typecheck --command mobile_analyze --command foundation_verify --json`. Exact argv is in `collector-command.json`; native results and raw stdout/stderr are preserved unchanged.

| Command | Result | UTC interval | Native evidence |
| --- | --- | --- | --- |
| sdlc_test | passed | 2026-11-30T19:14:29.789Z → 2026-11-30T19:14:42.723Z | evidence/commands/EVD-026a2efdf6a47d03/evidence.json |
| sdlc_typecheck | passed | 2026-11-30T19:14:43.523Z → 2026-11-30T19:14:44.451Z | evidence/commands/EVD-4a2614ed97ba96d5/evidence.json |
| mobile_analyze | passed | 2026-11-30T19:14:45.030Z → 2026-11-30T19:14:45.824Z | evidence/commands/EVD-45d6ead870878850/evidence.json |
| foundation_verify | passed | 2026-11-30T19:14:46.487Z → 2026-11-30T19:14:46.768Z | evidence/commands/EVD-ca9baaa2ea474524/evidence.json |

Observed results:25,384 Core assertions; Release build0 warnings/0 errors;71 Preflights;78 Director tests. Negative test fixture text in raw logs is not a failed suite; actual exit codes and final test summaries are preserved.

## Direct independent inspector

SDK8.0.428, source `73ae0ffdc714efae64f71e6aa23c930b785d2855`; build and full verify.py exited0 in an actual separate network namespace. The source export exited0; missing-pin invocation exited2 with empty stdout and usage error, as required. This direct receipt is not a fabricated native collector record.

- Receipt SHA-256: `d43baf503fd649ba748dff7cf1ffa07af3e4edfc870f074a43b54b27e0b0e088`.
- Inspector DLL SHA-256: `1fed3538b49ccbed491fba80e31c0a63471794462bc4d0e2603649906992e45e`.
- Canonical graph digest: `770b76eec205276ad6d1ba5c0a3fe60a6649416a77542265771592e309e61f3e`.
- Export-file SHA-256: `5cb7d1753010ea892bedb1aad45de008b79699ea0d0bbc60ffc21fe5c83291a1`.
-14 nodes,14 edges,12 managed verified links and2 UNVERIFIED boundaries; all28 proof checksums independently reproduced.
- Recorded controller evaluation tick12099 precedes report tick12100. No report-caused controller decision is inferred.
- Save/cold-load and inspection-unchanged assertions passed;6 product fingerprints identical before/after.

## Blocked tests

None among required scope. Optional Unity/device execution, later remote final-head CI/readback and Owner decision are explicitly not_tested, as listed in test-plan.md. Prior benchmark/RED/GREEN inputs were inspected for package provenance, not re-executed or promoted to fresh QC results.
