---
run_id: "KGRAPH-001"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# Validation rules

| Validation ID | Related REQ | Input | Valid behavior | Invalid behavior | Claim IDs |
| --- | --- | --- | --- | --- | --- |
| VAL-001 | REQ-001 | Existing nodes, edges and canonical owners | Inspect existing relationships without authoritative state writes. | A changed owner or state mutation fails read-only acceptance. | CLAIM-001 |
| VAL-002 | REQ-002 | Each of dependents, export, unverified and why | Execute the requested existing query. | A missing or misrouted operation fails operation coverage. | CLAIM-002 |
| VAL-003 | REQ-003 | Receipt, independent digest and matching binary revision | Verify digest and rerun the real managed replay before observed output. | Missing independent pin or replay mismatch cannot establish observed proof. | CLAIM-003 |
| VAL-004 | REQ-004 | Revision, receipt, source references and causal graph | Accept only evidence passing provenance and causal checks. | Reject foreign revision, tampering, invalid causal ordering, orphan references or missing required sources. | CLAIM-004 |
| VAL-005 | REQ-005 | Equivalent graph inputs and existing IDs | Produce the same sorted bytes and digest. | Different equivalent-output bytes, digest or IDs fail deterministic acceptance. | CLAIM-005 |
| VAL-006 | REQ-006 | Authoritative tick duration | Preserve exactly 100 ms. | Any other authoritative duration fails the invariant. | CLAIM-006 |
| VAL-007 | REQ-007 | Source-index, managed replay and unproven projection claims | Keep evidence kind and limits visible; mark unsupported links UNVERIFIED. | Source or managed evidence cannot certify controller causation or actual Unity display. | CLAIM-007 |
| VAL-008 | REQ-008 | Delivery package and recorded decisions | Present source-bound actual evidence for Owner review. | Pre-run work cannot be backdated; missing acceptance cannot be interpreted as approval. | CLAIM-008 |
