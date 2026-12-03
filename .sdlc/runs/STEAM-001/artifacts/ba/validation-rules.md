---
run_id: "STEAM-001"
task_id: "BA-001"
producer: ba
status: draft
revision: 2
---

# Validation rules

| Validation ID | Related REQ | Input | Valid behavior | Invalid behavior | Claim IDs |
| --- | --- | --- | --- | --- | --- |
| VAL-001 | REQ-001 | Source revision, Unity pin, module/backend, scenes and private inputs | Identify the real Windows x64 build and its report. | Retain prerequisite or build failure without emitting success evidence. | CLAIM-001, CLAIM-005, CLAIM-006 |
| VAL-002 | REQ-001 | Downloaded candidate identity and Windows-hardware smoke | Bind observed scenes and controls to the actual downloaded/launched bytes. | Keep behavior unverified when identity or Windows execution is absent; preserve actual failures. | CLAIM-001, CLAIM-005, CLAIM-006 |
| VAL-003 | REQ-002 | Candidate, seal, report, package lock, private-input provenance and source | Independently reconcile complete actual files and provenance before use. | Reject added, missing, changed, ambiguous or out-of-root files and identity mismatch. | CLAIM-005 |
| VAL-004 | REQ-003 | Current distribution plan and performed actions | Retain Steam upload/distribution as deferred. | Identify any attempted live Steam operation as outside current scope; never infer availability. | CLAIM-002, CLAIM-005 |
| VAL-005 | REQ-003 | Optional adapter and Steam branch status | Treat source presence as preparation and branch promotion as deferred. | Do not let a Windows packaging/publication action imply or trigger Steam activation. | CLAIM-002, CLAIM-005 |
| VAL-006 | REQ-004 | Historical setup instructions and current owner direction | Mark Steam setup/account/payment/authentication work deferred. | Do not revive superseded instructions or invent app, permission or account success. | CLAIM-004, CLAIM-005 |
| VAL-007 | REQ-004 | Steam prerequisite/status fields | Separate deferred Steam setup from current download prerequisites. | Do not require missing Steam identifiers or report deferred steps as passed. | CLAIM-004, CLAIM-005 |
| VAL-008 | REQ-005 | Regression and delivery records with revision/artifact identity | Preserve actual outcomes and the Core/runtime/build/download/collector boundaries. | Reject fixture, skipped, historical or unavailable results presented as current runtime success. | CLAIM-005, CLAIM-006 |
| VAL-009 | REQ-002 | Packaged ZIP and extracted inventory | Record actual ZIP size/digest and reconcile player bytes, build provenance and any packaging transformation. | Reject an unverified archive or a later packager SHA relabelled as the native build SHA. | CLAIM-005, CLAIM-008 |
| VAL-010 | REQ-006 | Public download on each website | Verify both actual ZIP downloads independently against the packaged digest/size and zero required payment. | Keep page-only, broken, stale, paid-only or mismatched downloads failed or unverified. | CLAIM-005, CLAIM-007, CLAIM-008, CLAIM-009 |
| VAL-011 | REQ-006 | Public itch.io project and Windows download | Record real public URL, zero-required-payment download and matching ZIP bytes. | Do not accept an editor draft, preview or upload response as public availability. | CLAIM-005, CLAIM-007, CLAIM-008, CLAIM-009 |
| VAL-012 | REQ-006 | Public test label, verification limits and per-channel access state | State test status, actual Windows smoke state and each verified/failed/unverified channel. | Reject playable-release claims derived solely from build/download success or concealed access failures. | CLAIM-005, CLAIM-007, CLAIM-008 |
