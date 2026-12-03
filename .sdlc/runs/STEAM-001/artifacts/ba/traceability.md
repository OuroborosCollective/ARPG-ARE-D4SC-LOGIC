---
run_id: "STEAM-001"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# Traceability matrix

| REQ ID | Acceptance criteria | Claim IDs | Contract | Implementation | Test cases | Defects |
| --- | --- | --- | --- | --- | --- | --- |
| REQ-001 | AC-001, AC-002 | CLAIM-001, CLAIM-005, CLAIM-006 | request.md; FACT-001, FACT-005, FACT-006; BR-001; VAL-001, VAL-002; EDGE-001, EDGE-002 | Existing source; review pending | Pending QC: native Windows build and Windows smoke | Not assessed |
| REQ-002 | AC-003 | CLAIM-005 | request.md; FACT-005; BR-002; VAL-003; EDGE-003, EDGE-004 | Existing source; review pending | Pending QC: actual candidate verification and negative cases | Not assessed |
| REQ-003 | AC-004, AC-005 | CLAIM-002, CLAIM-003, CLAIM-005 | request.md; FACT-002, FACT-003, FACT-005; BR-003, BR-004; VAL-004, VAL-005; EDGE-005, EDGE-006 | Existing source; review pending | Pending QC: native uploader integration, configuration rejection and authenticated transport | Not assessed |
| REQ-004 | AC-006, AC-007 | CLAIM-002, CLAIM-004, CLAIM-005 | request.md; FACT-002, FACT-004, FACT-005; BR-005; VAL-006, VAL-007; EDGE-007, EDGE-008 | Existing setup/source; review pending | Pending QC: setup review, authenticated Steam reconciliation and tester installation/launch | Not assessed |
| REQ-005 | AC-008, AC-009 | CLAIM-005, CLAIM-006 | request.md; FACT-005, FACT-006; BR-006; VAL-008; EDGE-009, EDGE-010 | Existing source; review pending | Pending QC: configured regressions, native integration and evidence-boundary review | Not assessed |

## Review context

Source authority: the six required BA inputs, `.sdlc/project.yaml`, applicable repository instructions and BA templates. `facts.yaml` revision 1 has six approved outcome facts, mirrored exactly once in `semantic-claims.yaml`; these approvals do not attest implementation success.

The PM discovery report identifies implementation commit `6d470e3384b957fde08a588e881f53eded560423` as predating this run. This package defines its review obligations and does not attribute that code to this run's dispatch. Native Windows build, Windows smoke, CI and Steam delivery remain unverified. The configured `mobile` application maps to the Unity repository root; the requested deliverable is Windows.

Local Director advisory routing selected tooling, testing and release expertise. Its result was `CANDIDATES_ONLY`, execution `NONE`, runtime evidence `NOT_EXECUTED`. The consulted Integration Curator, Quality Lab and Release Director guidance supports source/lock provenance, preserved Core ownership and separate compile/build/runtime/readback evidence. Platform-specific Android advice does not change this Windows scope. These are review inputs, not executed integration evidence.

## Assumptions

- ASM-001: The initial target remains Windows x64 with the project's pinned Unity version and Mono backend, as recorded by PM. Impact if false: review REQ-001 through REQ-004 before changing candidate or evidence expectations.
- ASM-002: The existing `mobile` application mapping continues to identify the Unity project at `.`. Impact if false: PM must resolve workflow/application mapping before implementation handoff; no Android delivery is inferred.
- ASM-003: Upload transport and captured responses alone do not prove a Steam-installed playable build, as recorded by PM. Impact if false: REQ-003 and REQ-004 evidence boundaries require explicit review; no weakening is assumed.

## Open questions for Product Owner

None raised by the six approved outcome facts. Actual environment prerequisites and configured Steam destination values must be established during delivery; this package neither invents them nor requests the already-authorized integration and setup again.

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
