---
run_id: "WOODLAND-20261206"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# Edge cases

| Edge ID | Related REQ | Scenario | Expected behavior | Risk | Claim IDs |
| --- | --- | --- | --- | --- | --- |
| EDGE-001 | REQ-001 | New generation saved with or without a pending field pauldron | Versions 3/4 preserve the 24-monster generation under the applicable existing loot rules. | Wrong token variant loses a valid run. | CLAIM-001 |
| EDGE-002 | REQ-002 | Historical version-2 save includes a pending field pauldron | Preserve the old 16-monster row count and pending state on canonical round trip. | Silent save upgrade or loss. | CLAIM-002 |
| EDGE-003 | REQ-003 | Legacy save is already awaiting the next genuine run | Loading alone keeps its generation; actual qualifying re-entry performs the single transition to 24. | Premature migration during restoration. | CLAIM-003 |
| EDGE-004 | REQ-003 | Player dies or returns from the bear cave in either generation | Preserve population generation and run identity. | Unintended regeneration or renewed loot. | CLAIM-003 |
| EDGE-005 | REQ-004 | Extra monster generation precedes the historical chest RNG draws | Existing terrain, first-sixteen spawns, chests and RNG must still match independent old reference data. | Added draws silently change every later outcome. | CLAIM-004 |
| EDGE-006 | REQ-004 | Current run seed differs from the seed recorded on legitimately collected equipment | Keep valid original provenance and equipment through save/load. | Rejecting earned items against the wrong current map. | CLAIM-004 |
| EDGE-007 | REQ-005 | Presentation runs at a different frame cadence during the same Core replay | The authoritative 100-ms simulation and result remain identical. | Presentation time leaks into authority. | CLAIM-005 |
| EDGE-008 | REQ-006 | Appended source 216–223 is forged into pending loot in a legacy run, or source 224 is supplied | Existing provenance validation rejects invalid state; valid new-generation sources still work. | Broad ID expansion admits nonexistent current enemies. | CLAIM-006 |
| EDGE-009 | REQ-006 | Recovered editor code contains older cooldown, Fjord-route or unrelated trail changes | Keep current main cooldown persistence, WeaponFlagsFit and Nordwechsel behavior; integrate only density-relevant changes. | Whole-file copying regresses newer contracts. | CLAIM-006 |
| EDGE-010 | REQ-007 | Historical native XML passes while the integrated revision has never run natively | Keep native integration coverage open until matching execution is read back. | Historical evidence is misattributed to current code. | CLAIM-007 |
