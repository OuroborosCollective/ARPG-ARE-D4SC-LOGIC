---
run_id: "STEAM-001"
task_id: "BA-001"
producer: ba
status: draft
revision: 2
---

# Business rules

| Rule ID | Related REQ | Rule | Exception | Owner | Claim IDs |
| --- | --- | --- | --- | --- | --- |
| BR-001 | REQ-001 | A native Windows x64 build and Windows-hardware launch/input are separate evidence obligations for the existing playtest. | Missing smoke may coexist with an honestly labelled test download; it never becomes a runtime pass. | product-owner | CLAIM-001, CLAIM-005, CLAIM-006 |
| BR-002 | REQ-002 | Independently verify actual candidate files and build/source/lock/private-input provenance before packaging or distribution. | Failed or unavailable verification leaves the candidate unverified. | product-owner | CLAIM-005 |
| BR-003 | REQ-003 | Steam uploads and Steam tester distribution remain deferred for the current Windows download. | Existing optional adapter source may remain without live execution. | product-owner | CLAIM-002, CLAIM-005 |
| BR-004 | REQ-003 | Current delivery must not cause Steam branch promotion or imply Steam availability. | Earlier source or transport evidence does not resume the deferred scope. | product-owner | CLAIM-002, CLAIM-005 |
| BR-005 | REQ-004 | Steam account/onboarding, setup, paid activation and authentication remain deferred. | Missing Steam setup is not a prerequisite failure for the approved Windows download. | product-owner | CLAIM-004, CLAIM-005 |
| BR-006 | REQ-005 | Preserve gameplay, deterministic 100-ms Core timing, presentation and persistence ownership, with actual failures and missing evidence visible. | No weakened gate, retrospective task ownership or synthetic runtime success is permitted. | product-owner | CLAIM-005, CLAIM-006 |
| BR-007 | REQ-002 | Package the verified Windows player as a ZIP whose real bytes and provenance can be reconciled with the candidate. | A different packager revision is recorded separately from the native build revision. | product-owner | CLAIM-005, CLAIM-008 |
| BR-008 | REQ-006 | Provide the same identified ZIP through arelogic.space, ashenkrypt.de and a public itch.io project; verify each actual download. | A missing or mismatched channel stays failed or unverified, even if another works. | product-owner | CLAIM-005, CLAIM-007, CLAIM-008 |
| BR-009 | REQ-006 | The Windows test download has no required payment on any approved channel. | No paid-only route satisfies the approved price of zero. | product-owner | CLAIM-007, CLAIM-008, CLAIM-009 |
| BR-010 | REQ-006 | Label the public deliverable as a test build and report its real Windows verification state. | Test publication may precede Windows-hardware smoke; runtime acceptance remains open. | product-owner | CLAIM-005, CLAIM-007, CLAIM-008 |
