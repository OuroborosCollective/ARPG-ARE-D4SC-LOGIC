---
run_id: "KGRAPH-001"
task_id: "QC-001"
producer: qc
status: draft
revision: 1
---

# Test plan

## Coverage scope

All eight approved REQ-001..008 / AC-001..008 are mapped below. Target is the configured generic application at repository root; the mobile stage label does not imply Unity or Android execution. Repository structure is single/coordinator, without a required local multi-repository mapping. No API, browser, database or production service change is in scope.

Product commit: `73ae0ffdc714efae64f71e6aa23c930b785d2855`. Fresh QC begins after native activation at2026-11-30T19:13:04.087Z. `pre-execution-plan.json` records the case mapping before commands. The six product files match native MOB handoff and committed bytes before/after execution.

## Test approach

Use actual isolated native command collection, a separately executed inspector build and full verifier, positive/negative/boundary/regression cases, direct output/hash checks and source/handoff review. User+network namespaces provide actual isolation; the direct receipt records a distinct network namespace and only loopback. No product edits or disabled assertions. Unsupported receipt proof is the relevant trust/permission boundary; no authentication-service change is introduced.

Earlier source review and two protective test additions by this resumed auditor are disclosed in `source-and-handoff-review.json`. Earlier results are context only; production inspector code was implemented by another agent. All QC execution evidence here was freshly collected after activation on the committed product.

| TC | Requirement | Acceptance criterion | Target | Result | Evidence, relative to run |
| --- | --- | --- | --- | --- | --- |
| TC-001 | REQ-001 | AC-001 | Canonical owners / read-only Core | passed | evidence/commands/EVD-026a2efdf6a47d03/evidence.json; artifacts/qc/direct-inspector/execution-receipt.json; artifacts/qc/source-and-handoff-review.json |
| TC-002 | REQ-002 | AC-002 | Source and observed CLI | passed | artifacts/qc/direct-inspector/verify.stdout.txt; artifacts/qc/direct-inspector/execution-receipt.json |
| TC-003 | REQ-003 | AC-003 | Independent receipt verification | passed | artifacts/qc/direct-inspector/execution-receipt.json; artifacts/qc/direct-inspector/verify.stdout.txt; artifacts/qc/direct-inspector/missing-pin.stderr.txt |
| TC-004 | REQ-004 | AC-004 | Invalid provenance / causality | passed | evidence/commands/EVD-026a2efdf6a47d03/evidence.json; artifacts/qc/direct-inspector/verify.stdout.txt; artifacts/qc/direct-inspector/execution-receipt.json |
| TC-005 | REQ-005 | AC-005 | Canonical order / bytes / identifiers | passed | evidence/commands/EVD-026a2efdf6a47d03/evidence.json; artifacts/qc/direct-inspector/execution-receipt.json |
| TC-006 | REQ-006 | AC-006 | 100-ms tick authority | passed | evidence/commands/EVD-026a2efdf6a47d03/evidence.json; artifacts/qc/source-and-handoff-review.json |
| TC-007 | REQ-007 | AC-007 | Evidence classification / open boundaries | passed | artifacts/qc/direct-inspector/execution-receipt.json; artifacts/qc/direct-inspector/source-export.stdout.txt; artifacts/qc/direct-inspector/verify.stdout.txt; artifacts/qc/source-and-handoff-review.json |
| TC-008 | REQ-008 | AC-008 | Pre-QC MOB/INT package | passed | artifacts/qc/source-and-handoff-review.json; artifacts/qc/direct-inspector/execution-receipt.json; artifacts/integration/integration-report.md |
| TC-009 | REQ-001 | AC-001 | Configured repository regression | passed | evidence/commands/EVD-4a2614ed97ba96d5/evidence.json; evidence/commands/EVD-45d6ead870878850/evidence.json; evidence/commands/EVD-ca9baaa2ea474524/evidence.json |
| TC-010 | REQ-004 | AC-004 | Quota / static SCC boundaries | passed | evidence/commands/EVD-026a2efdf6a47d03/evidence.json; evidence/commands/EVD-ca9baaa2ea474524/evidence.json |

## Entry and exit criteria

Entry: approved facts/BA criteria, completed INT, actual QC activation, committed product and available isolated SDK. Exit for PM review: all required cases passed with direct evidence and no open blocker/critical defect. QC does not approve its own gate or Owner acceptance.

## Outside this verification scope

| Target | Result | Reason / owner |
| --- | --- | --- |
| Actual Unity display, APK, physical device | not_tested | Optional UI excluded by approved scope; these claims remain UNVERIFIED. |
| Final PR head clean remote CI/readback | not_tested | Later Root gate after final evidence publication. |
| Owner acceptance, merge and issue closure | not_tested | Separate pending Owner decision. |
