---
run_id: "KGRAPH-001"
task_id: "QC-001"
producer: qc
status: draft
revision: 1
---

# Requirement coverage

All approved facts and BA criterion IDs are preserved. Each passed assessment is supported by this activated QC's own execution or direct package/source inspection. Integration execution records remain incoming evidence when checking AC-008; they are not substituted for QC's fresh executions.

| REQ ID | AC ID | Target | TC IDs | Result | Defects | Evidence, relative to run |
| --- | --- | --- | --- | --- | --- | --- |
| REQ-001 | AC-001 | Canonical owners / read-only Core | TC-001, TC-009 | passed | None | evidence/commands/EVD-026a2efdf6a47d03/evidence.json; artifacts/qc/direct-inspector/execution-receipt.json; artifacts/qc/source-and-handoff-review.json; evidence/commands/EVD-4a2614ed97ba96d5/evidence.json; evidence/commands/EVD-45d6ead870878850/evidence.json; evidence/commands/EVD-ca9baaa2ea474524/evidence.json |
| REQ-002 | AC-002 | Source and observed CLI | TC-002 | passed | None | artifacts/qc/direct-inspector/verify.stdout.txt; artifacts/qc/direct-inspector/execution-receipt.json |
| REQ-003 | AC-003 | Independent receipt verification | TC-003 | passed | None | artifacts/qc/direct-inspector/execution-receipt.json; artifacts/qc/direct-inspector/verify.stdout.txt; artifacts/qc/direct-inspector/missing-pin.stderr.txt |
| REQ-004 | AC-004 | Invalid provenance / causality | TC-004, TC-010 | passed | None | evidence/commands/EVD-026a2efdf6a47d03/evidence.json; artifacts/qc/direct-inspector/verify.stdout.txt; artifacts/qc/direct-inspector/execution-receipt.json; evidence/commands/EVD-ca9baaa2ea474524/evidence.json |
| REQ-005 | AC-005 | Canonical order / bytes / identifiers | TC-005 | passed | None | evidence/commands/EVD-026a2efdf6a47d03/evidence.json; artifacts/qc/direct-inspector/execution-receipt.json |
| REQ-006 | AC-006 | 100-ms tick authority | TC-006 | passed | None | evidence/commands/EVD-026a2efdf6a47d03/evidence.json; artifacts/qc/source-and-handoff-review.json |
| REQ-007 | AC-007 | Evidence classification / open boundaries | TC-007 | passed | None | artifacts/qc/direct-inspector/execution-receipt.json; artifacts/qc/direct-inspector/source-export.stdout.txt; artifacts/qc/direct-inspector/verify.stdout.txt; artifacts/qc/source-and-handoff-review.json |
| REQ-008 | AC-008 | Pre-QC MOB/INT package | TC-008 | passed | None | artifacts/qc/source-and-handoff-review.json; artifacts/qc/direct-inspector/execution-receipt.json; artifacts/integration/integration-report.md |

Required coverage:8/8 criteria passed;0 failed,0 blocked,0 not_tested. AC-008 assesses the already available pre-QC package and unchanged copied original measurements, not future PM-004 content. The explicit not_tested items in test-plan.md are outside this local approved QC scope and remain later gates or unsupported runtime claims.
