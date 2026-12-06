---
run_id: "WOODLAND-20261206"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# Traceability matrix

All implementation and execution cells are prospective. The baseline for preservation is `9ef9b1d2801cf607c47612430425dc8c06a6fdf8`; historical fixtures must carry their own actual provenance. Test labels below are planned coverage references, not executed results.

| REQ ID | Acceptance criteria | Claim IDs | Contract | Implementation | Test cases | Defects |
| --- | --- | --- | --- | --- | --- | --- |
| REQ-001 | AC-001 | CLAIM-001 | FACT-001; BR-001; VAL-001; EDGE-001 | Pending MOB-001: WoodlandLayout/WoodlandState population and new tokens | Planned TC-001: creation, identity and versions 3/4 round trips | None assessed by BA |
| REQ-002 | AC-002 | CLAIM-002 | FACT-002; BR-002; VAL-002; EDGE-002 | Pending MOB-001: legacy WoodlandState reader/writer | Planned TC-002: independent versions 1/2 fixtures and malformed rows | None assessed by BA |
| REQ-003 | AC-003, AC-004 | CLAIM-003 | FACT-003; BR-003; VAL-003; EDGE-003, EDGE-004 | Pending MOB-001: existing Woodland lifecycle | Planned TC-003: actual next run; TC-004: load/respawn/cave matrix | None assessed by BA |
| REQ-004 | AC-005, AC-006 | CLAIM-004 | FACT-004; BR-004; VAL-004; EDGE-005, EDGE-006 | Pending MOB-001: generator RNG and historical loot provenance | Planned TC-005: at least 128 old-reference seeds; TC-006: acquired equipment across seed change | None assessed by BA |
| REQ-005 | AC-007 | CLAIM-005 | FACT-005; BR-005; VAL-005; EDGE-007 | Pending MOB-001: preserve Core timing boundary | Planned TC-007: 100-ms timing and replay | None assessed by BA |
| REQ-006 | AC-008, AC-009 | CLAIM-006 | FACT-006; BR-006; VAL-006, VAL-007; EDGE-008, EDGE-009 | Pending MOB-001: preserve main cooldown/save/equipment/Nordwechsel and expand valid loot sources | Planned TC-008: existing main regressions; TC-009: actual appended-ID loot paths and invalid current sources | None assessed by BA |
| REQ-007 | AC-010, AC-011, AC-012 | CLAIM-007 | FACT-007; BR-007; VAL-008; EDGE-010 | Pending MOB-001, INT-001 and QC-001: execution, native projection and independent readback | Planned TC-010: real Core/regressions; TC-011: native 24/16 projection; TC-012: revision/evidence reconciliation | None assessed by BA |

## Assumptions

- ASM-001: The recovered inner token versions 3/4 are the technical encoding for new runs described by PM discovery; versions 1/2 remain legacy. Impact if the implementation chooses another compatible encoding: update the encoding references before PM review without changing the approved 24/16 requirements.
- ASM-002: Existing main lifecycle conditions define the next actual run; this feature introduces no new travel or story rule. Impact if those conditions differ from discovery: re-check REQ-003 against the actual source and preserve the owner-approved trigger.

## Open questions for Product Owner

None. All seven input facts are approved; unexecuted native coverage is an evidence obligation, not a new gameplay decision.

## Required output paths

- `artifacts/ba/user-stories.md`
- `artifacts/ba/acceptance-criteria.md`
- `artifacts/ba/business-rules.md`
- `artifacts/ba/validation-rules.md`
- `artifacts/ba/edge-cases.md`
- `artifacts/ba/traceability.md`
- `artifacts/ba/semantic-claims.yaml`

## Transition request

- BA-001 `running -> awaiting_review`; PM review required. BA does not approve or complete this task.
