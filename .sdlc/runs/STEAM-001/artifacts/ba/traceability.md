---
run_id: "STEAM-001"
task_id: "BA-001"
producer: ba
status: draft
revision: 2
---

# Traceability matrix

| REQ ID | Acceptance criteria | Claim IDs | Contract | Implementation | Test cases | Defects |
| --- | --- | --- | --- | --- | --- | --- |
| REQ-001 | AC-001, AC-002 | CLAIM-001, CLAIM-005, CLAIM-006 | Current request; facts revision 2: FACT-001, FACT-005, FACT-006; BR-001; VAL-001, VAL-002; EDGE-001, EDGE-002 | Existing Unity source; independent implementation review pending | Pending QC: actual Windows build and downloaded-candidate Windows-hardware smoke | Not assessed; Windows smoke evidence open |
| REQ-002 | AC-003, AC-012 | CLAIM-005, CLAIM-008 | Current request; FACT-005, FACT-008; BR-002, BR-007; VAL-003, VAL-009; EDGE-003, EDGE-004, EDGE-011 | Existing build/packaging source; independent review pending | Pending QC: actual candidate verification, rejection cases and ZIP/extracted-byte reconciliation | Not assessed |
| REQ-003 | AC-010 | CLAIM-002, CLAIM-005 | Current owner deferral; FACT-002, FACT-005; BR-003, BR-004; VAL-004, VAL-005; EDGE-005, EDGE-006 | Retained optional Steam preparation; live distribution deferred | Pending review: action history and absence of in-scope live Steam distribution | Deferred scope, not a passed Steam result |
| REQ-004 | AC-011 | CLAIM-004, CLAIM-005 | Current owner deferral; FACT-004, FACT-005; BR-005; VAL-006, VAL-007; EDGE-007, EDGE-008 | Historical setup source; account/setup/payment/authentication deferred | Pending review: deferral and prerequisite/status separation | Deferred scope, not a passed Steam result |
| REQ-005 | AC-008, AC-009 | CLAIM-005, CLAIM-006 | Existing integrity contracts; FACT-005, FACT-006; BR-006; VAL-008; EDGE-009, EDGE-010 | Existing source and prior commits; no retrospective dispatch | Pending QC: configured regressions, native integration and evidence-boundary review | Not assessed; missing or failed checks remain explicit |
| REQ-006 | AC-013, AC-014, AC-015, AC-016 | CLAIM-005, CLAIM-007, CLAIM-008, CLAIM-009 | Current request; FACT-005, FACT-007, FACT-008, FACT-009; BR-008, BR-009, BR-010; VAL-010, VAL-011, VAL-012; EDGE-012, EDGE-013, EDGE-014, EDGE-015, EDGE-016 | Publication/access pending; no public availability asserted by BA | Pending QC: both website downloads, public itch.io download, price/test label and candidate-byte readback | Website/itch.io access pending; no public download proved here |

## Canonical sources and change history

The six required BA inputs were read: `request.md`, `manifest.yaml`, `scope.md`,
`assumptions.md`, `facts.yaml` and `artifacts/pm/discovery-report.md`. Current
requirements authority is `facts.yaml` revision 2, `scope.md` revision 3 and the
repository owner request `tasks/windows-test-download.md`. Revision-1 PM intake
and `artifacts/pm/resume-notes.md` preserve earlier Steam scope and the original
collector failure; superseded instructions and resolved environment status must
not be treated as current delivery requirements. PM owns their correction.

The package mirrors every approved fact exactly once: FACT-001, FACT-002 and
FACT-004 through FACT-009. Their typed values and statuses are unchanged. There
are no unresolved facts. FACT-003 is out of scope and has no current claim. These
outcome approvals are distinct from PM requirements review and human acceptance.

The original seven BA files are archived byte-for-byte under
`artifacts/ba/history/revision-1/`. REQ-001/002/005 and AC-001/002/003/008/009 retain
their original subjects; candidate/ZIP provenance and downloaded-byte identity
are elaborated by the latest request. REQ-003/004 retain their Steam domains but
now express the owner's explicit deferral. Historical AC-004 through AC-007 are
retired from active acceptance, and AC-010/011 express the new deferral boundary.
REQ-006 and AC-012 through AC-016 cover ZIP packaging and the approved public
channels without reusing the historical Steam acceptance IDs.

The PM intake identifies implementation commit
`6d470e3384b957fde08a588e881f53eded560423` as predating this run. This BA activation
reviews obligations for existing work; it neither authored that implementation
nor reconstructs a past task assignment. The configured `mobile` application
maps to the Unity repository at `.`; this scope targets Windows, not Android.

The current manifest records the genuine second BA activation and resolution of
BLK-2ac668bc6af5 using GitHub Actions run 47089385867 on
`0b6f85a13c13419ac38dd879532c0e01884db7df` and collector
`EVD-bb7a5c277591bf67`. This is manifest/PM context, not a BA rerun or a Windows
runtime claim. The configured `sdlc_validate` command validates configuration;
it does not establish new BA semantics, native build success or publication.
The requirements gate remains a PM-owned decision. Local network isolation was
not claimed and no local collector attestation was fabricated.

PM-reported native build revision `74f57b6f6cbbe10c247b48ffe5846e5f6ee1b005`, build
exit 0, EditMode 75/75 and 26,137 Core assertions are context supplied to this
activation. BA has not independently executed or reconciled those results;
implementation/QC must bind each observation to its actual evidence. No Windows
hardware start/input result or live website/itch.io download is asserted here.

## Advisory and integrity context

`AGENTS.md`, `Memory.md`, the logbook handoff, the existing spec/Director contract,
project configuration, policies, Full workflow and exact BA templates inform
this review. The local Director route for Windows test-ZIP release requirements
returned `CANDIDATES_ONLY`, execution `NONE`, runtime evidence `NOT_EXECUTED`;
its engineering catalog was missing, not verified. Testing, release and Core
expertise were candidate routes. The read Integration Curator, Quality Lab and
Release Director guidance calls for preserved Core ownership, revision/lock
provenance and separate source, native, build, publication and device evidence.
Their Android-specific advice does not add Android requirements to this run.
No Director or model execution is inferred from advisory routing.

Repository integrity duties for the eventual merge include one concise Memory
entry and the existing logbook continuation. They remain with the coordinator;
this BA task writes only its permitted artifact subtree and does not claim those
external updates, a merge, implementation acceptance or final delivery.

## Assumptions

- ASM-001: Windows x64 with the project's pinned Unity version and Mono backend remains the recorded initial implementation target. Impact if false: review REQ-001, REQ-002 and REQ-006 before changing build or candidate expectations.
- ASM-002: The existing `mobile` application mapping continues to identify the Unity project at `.`. Impact if false: PM resolves the workflow/application mapping before implementation handoff; no Android delivery is inferred.
- ASM-003: Historical Steam transport/setup evidence remains useful only for its original boundary and is not required for this deferred scope. Impact if false: the owner must establish a new scope/fact revision before REQ-003 or REQ-004 resumes live Steam work.
- ASM-004: Publication access and actual public project/download URLs will be established during delivery. Impact if false: REQ-006 remains blocked or partially unverified; no channel or authentication result is invented.

## Open questions for Product Owner

None are required to resolve the eight approved facts. All three channels,
ZIP format, zero required price and Steam deferral are already authorized.
Missing website/itch.io access is an operational dependency, and missing
Windows-hardware smoke is an evidence obligation; neither is an invented
unresolved product choice or a request to repeat the existing authorization.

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
