---
run_id: "WOODLAND-20261206"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# Validation rules

| Validation ID | Related REQ | Input | Valid behavior | Invalid behavior | Claim IDs |
| --- | --- | --- | --- | --- | --- |
| VAL-001 | REQ-001 | New-run state and token versions 3/4 | Preserve 24 unique identities 200–223 on round trip. | Reject a population/row shape inconsistent with the selected generation. | CLAIM-001 |
| VAL-002 | REQ-002 | Independent historical tokens 1/2 | Restore 16 identities and canonical old bytes, including the version-2 pending field pauldron. | Reject malformed historical rows rather than padding a save into the new generation. | CLAIM-002 |
| VAL-003 | REQ-003 | Real exit/re-entry, load, respawn and cave return | Only the existing true next-run transition advances population generation. | A non-trigger must not reset or migrate the active run. | CLAIM-003 |
| VAL-004 | REQ-004 | Baseline seeds, old RNG/chest/spawn/loot records and collected equipment | Match historical outputs and preserve valid original-seed provenance after a seed change. | Any historical output mismatch fails compatibility review; do not rewrite fixtures to fit new output. | CLAIM-004 |
| VAL-005 | REQ-005 | Ordered simulation inputs and replay | Use fixed 100-ms authoritative steps with deterministic results. | Any new wall-clock or unseeded-random influence fails the timing/determinism contract. | CLAIM-005 |
| VAL-006 | REQ-006 | Current main save/combat/equipment/Nordwechsel cases | Retain existing readers, cooldown range semantics, WeaponFlagsFit and route behavior. | Existing rejection cases remain rejected; no weakened assertion or replacement authority. | CLAIM-006 |
| VAL-007 | REQ-006 | Current-map loot source IDs and eligible families | Accept 216–223 only where the new current generation and existing loot rules authorize them. | Reject 224 and forged appended current-map identities in a legacy generation; retain historical collected provenance separately. | CLAIM-006 |
| VAL-008 | REQ-007 | Execution output, source revision and native readback | Accept only actual execution with traceable source/artifact identities. | Record absent, mismatched, failed or skipped evidence as such; never relabel it success. | CLAIM-007 |
