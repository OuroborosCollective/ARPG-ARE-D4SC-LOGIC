---
run_id: "WOODLAND-20261206"
task_id: "QC-001"
producer: qc
status: reviewed
revision: 3
---

# Test plan

## Coverage scope

Independent first pass on mobile/Core integration based on main `9ef9b1d2801cf607c47612430425dc8c06a6fdf8`. All seven approved requirements and twelve criteria are mapped in `test-cases.md` before execution. Product/test identity: fourteen-file manifest `docs/evidence/woodland-density-20261206/implementation-product-manifest.json`, SHA-256 `b77124095653ed11e6204ea0eb52fc93b65bad3cb6706b80d4be518c8e26d0d1`, independently compared with actual bytes and MOB handoff.

Targets are authoritative Woodland generation/persistence/lifecycle/loot, existing current-main regression coverage, and the two native Unity fallback projection/cold-restore cases. Backend, web, database, APK, device, private art and performance are outside the approved acceptance scope. No new permission or external API boundary is introduced; existing save provenance rejection remains in scope.

## Test approach

Run the three declared commands through the inspected `run_without_network.py` seccomp/NO_NEW_PRIVS enforcement wrapper and genuine SDLC collector. Inspect command records and original output directly. Inspect unchanged regression sources and new test bodies for causality, frozen independent historical fixture provenance, preserved failing observations and exact attacked save bytes. Compare native XML, launch/exit/config readbacks and source identities with current integrated files. Developer and PM reports provide context only.

Command: `python3 /workspace/scratch/c9f52273df3b/woodland-recovery/run_without_network.py node .sdlc/runtime.cjs check-task WOODLAND-20261206 QC-001 --command sdlc_test --command sdlc_typecheck --command mobile_analyze --json`, with `DOTNET_ROOT=/workspace/scratch/ba59639ca5bc/toolchain/dotnet` and that directory prepended to PATH.

## Entry and exit criteria

QC-001 was activated through runtime before this pass. Read AGENTS.md, relevant Memory.md, project/workflow/policies, full QC skill/contracts, canonical request/scope/facts, all seven BA artifacts, integration report and MOB report/receipt. Root's prior Director consultation is reported blocked on revision mismatch; no successful advice is assumed. QC edits only these six review artifacts and invokes the genuine collector; no product repair, commit, task transition or gate decision.

Every planned case receives only `passed`, `failed`, `blocked` or `not_tested`. Required missing evidence keeps recommendation `changes_requested`. AC-012 additionally requires an actual published PR revision and independent source-equivalence readback; it is pending at planning time. Human acceptance and release are separate decisions.

## Completed first-pass boundary

The three declared independent commands completed at 11:22:39 UTC. The first-pass snapshot recorded TC-001 through TC-011 passed and TC-012 blocked on publication. After actual PR #245 publication and explicit unfreeze, QC independently verified its immutable head/tree, all 163 changed blobs and all fourteen product/test identities. TC-012 now passes and BLK-QC-001 is resolved. No test rerun or product edit was needed. Final recommendation is ready for PM review; human acceptance remains pending.
