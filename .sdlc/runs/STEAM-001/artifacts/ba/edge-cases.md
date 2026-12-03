---
run_id: "STEAM-001"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# Edge cases

| Edge ID | Related REQ | Scenario | Expected behavior | Risk | Claim IDs |
| --- | --- | --- | --- | --- | --- |
| EDGE-001 | REQ-001 | Required Unity module or art prerequisites are unavailable. | Record a blocked build prerequisite; do not substitute a fixture player. | False native-build evidence. | CLAIM-001, CLAIM-005, CLAIM-006 |
| EDGE-002 | REQ-001 | Build succeeds but Windows launch or an existing control fails. | Preserve build success separately; Windows smoke remains failed or unverified. | A produced executable is mistaken for a playable release. | CLAIM-001, CLAIM-005, CLAIM-006 |
| EDGE-003 | REQ-002 | Candidate changes after sealing or gains an unlisted file. | Verification fails before packaging/upload; require verification of the actual intended bytes. | Different content reaches distribution. | CLAIM-005 |
| EDGE-004 | REQ-002 | Seal or report names another revision, lock or candidate, or includes unsafe/ambiguous paths. | Reject the identity or file-set mismatch explicitly. | A plausible manifest conceals unsupported provenance. | CLAIM-005 |
| EDGE-005 | REQ-003 | Destination, credential or SDK configuration is missing/invalid, or the upload fails. | Return the actual failure without fallback success or branch activation. | Wrong destination, leaked state or misleading publication status. | CLAIM-002, CLAIM-003, CLAIM-005 |
| EDGE-006 | REQ-003 | Uploader compatibility is supported only by source inspection or a test double. | Keep native compatibility and authenticated upload unverified. | Integration presence is confused with operational support. | CLAIM-002, CLAIM-003, CLAIM-005 |
| EDGE-007 | REQ-004 | Upload exits successfully but Steam readback is missing, ambiguous or identifies another build/branch. | Keep availability unverified until provenance is reconciled. | Tester access points to an unrelated candidate. | CLAIM-002, CLAIM-004, CLAIM-005 |
| EDGE-008 | REQ-004 | Correct branch readback exists but the tester cannot install or launch. | Record the access/install/launch failure separately and leave availability acceptance open. | Store configuration is mistaken for an end-to-end playtest. | CLAIM-002, CLAIM-004, CLAIM-005 |
| EDGE-009 | REQ-005 | Regression tooling is unavailable, CI/native checks are skipped, or old results are offered. | Preserve blockers and actual provenance; do not weaken gates or relabel results. | Unchecked behavior is declared preserved. | CLAIM-005, CLAIM-006 |
| EDGE-010 | REQ-005 | Existing code predates the run or the inherited application ID says mobile. | Review the prior source honestly and apply Windows evidence obligations; do not invent earlier dispatch or Android delivery. | Lifecycle or platform provenance becomes misleading. | CLAIM-005, CLAIM-006 |
