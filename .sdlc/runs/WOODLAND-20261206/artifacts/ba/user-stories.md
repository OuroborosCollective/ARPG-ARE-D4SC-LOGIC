---
run_id: "WOODLAND-20261206"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# User stories

Scope: procedural Act-8 Woodland between the mill and Aschenzoll. The six ResourceLand guards, new lore, unrelated editor changes, private assets and release deployment are excluded by the approved intake.

| REQ ID | Actor | Need | Value | Priority |
| --- | --- | --- | --- | --- |
| REQ-001 | Player starting a new Woodland run | Encounter 24 procedural monsters. | Receive the selected increase in encounter density. | must_have |
| REQ-002 | Player loading a historical Woodland save | Keep its 16-monster generation and canonical old save representation. | Resume an existing run without replacement or loss. | must_have |
| REQ-003 | Player travelling, loading or respawning | Change population generation only when the existing lifecycle starts the next actual run. | Keep an ongoing run consistent across ordinary transitions. | must_have |
| REQ-004 | Player with historical progress and loot | Retain historical generation, RNG sequences and legitimate loot provenance. | Preserve reproducibility and already earned equipment. | must_have |
| REQ-005 | Player replaying the simulation | Continue authoritative simulation in 100-ms ticks. | Preserve deterministic timing and replay. | must_have |
| REQ-006 | Player saving, fighting or taking Nordwechsel | Retain current main save, combat, route and equipment contracts while new identities use existing loot rules. | Gain density without regressing established progression. | must_have |
| REQ-007 | Owner and reviewer | Inspect actual regression and native projection results bound to the integrated revision. | Distinguish demonstrated behavior from historical or unexecuted coverage. | must_have |
