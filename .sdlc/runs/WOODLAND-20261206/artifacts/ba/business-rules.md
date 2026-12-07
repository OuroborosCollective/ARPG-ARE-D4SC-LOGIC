---
run_id: "WOODLAND-20261206"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# Business rules

| Rule ID | Related REQ | Rule | Exception | Owner | Claim IDs |
| --- | --- | --- | --- | --- | --- |
| BR-001 | REQ-001 | New procedural Woodland runs contain 24 monsters; append identities 216–223 to the existing 200–215 set. | ResourceLand's six fixed guards are outside this run. | product-owner | CLAIM-001 |
| BR-002 | REQ-002 | Existing saved Woodland generations remain at 16; token versions 1/2 retain their historical representation. | The next actual run is governed by BR-003. | product-owner | CLAIM-002 |
| BR-003 | REQ-003 | Population migration occurs only at the existing next-actual-run lifecycle boundary. | Load, respawn and bear-cave return are not migration triggers. | product-owner | CLAIM-003 |
| BR-004 | REQ-004 | Historical terrain, first-sixteen spawns, chest draws, RNG and loot provenance remain reproducible. | Additional monsters use appended generation without moving historical draws. | product-owner | CLAIM-004 |
| BR-005 | REQ-005 | Authoritative simulation retains 100-ms ticks and deterministic input sources. | Rendering interpolation conveys state without becoming simulation authority. | product-owner | CLAIM-005 |
| BR-006 | REQ-006 | Current main owns save/combat/Nordwechsel contracts; expanded identities follow existing eligible loot and provenance rules. | Old editor files do not override newer main contracts. | product-owner | CLAIM-006 |
| BR-007 | REQ-007 | A runtime claim requires actual execution bound to the integrated revision and independently readable artifacts. | Historical or unexecuted results remain historical or open. | product-owner | CLAIM-007 |
