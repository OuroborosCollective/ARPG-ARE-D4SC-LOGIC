---
run_id: "KGRAPH-001"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# Edge cases

| Edge ID | Related REQ | Scenario | Expected behavior | Risk | Claim IDs |
| --- | --- | --- | --- | --- | --- |
| EDGE-001 | REQ-001 | Inspection traverses memory, save or quest data. | Existing owners remain authoritative and queried data is unchanged. | Diagnostic tooling becomes a second state owner. | CLAIM-001 |
| EDGE-002 | REQ-002 | Evidence gaps exist among otherwise linked nodes. | The unverified operation exposes the existing unverified entries. | Missing proof disappears from inspection. | CLAIM-002 |
| EDGE-003 | REQ-003 | An attacker changes a receipt and recomputes its digest. | A digest match alone is insufficient; independent same-revision replay must match. | Self-consistent fabricated proof. | CLAIM-003 |
| EDGE-004 | REQ-004 | A referenced event is in the future, a source is absent or a node is orphaned. | Reject the invalid evidence rather than accepting the causal path. | Impossible or unsupported causality is trusted. | CLAIM-004 |
| EDGE-005 | REQ-005 | Equivalent inputs arrive in a different enumeration order. | Existing IDs, canonical output bytes and digest stay identical. | Environment-dependent graph results. | CLAIM-005 |
| EDGE-006 | REQ-006 | Replay and inspection run alongside ordinary simulation tests. | Tick duration stays 100 ms. | Diagnostic changes alter simulation time. | CLAIM-006 |
| EDGE-007 | REQ-007 | A controller/source link exists but no controller-triggered action or Unity display was observed. | Keep controller cause and actual display explicitly UNVERIFIED. | Static adjacency is mistaken for runtime proof. | CLAIM-007 |
| EDGE-008 | REQ-008 | Old direct RED/GREEN logs are available before this run's activation. | Preserve their pre-run provenance and identify newly collected evidence separately. | Retrospective authorization or premature acceptance. | CLAIM-008 |
