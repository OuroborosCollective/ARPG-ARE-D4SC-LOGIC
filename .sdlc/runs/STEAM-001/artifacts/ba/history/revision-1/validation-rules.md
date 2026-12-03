---
run_id: "STEAM-001"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# Validation rules

| Validation ID | Related REQ | Input | Valid behavior | Invalid behavior | Claim IDs |
| --- | --- | --- | --- | --- | --- |
| VAL-001 | REQ-001 | Source revision, Unity pin, build module/backend, scene configuration and art prerequisites | Produce the intended Windows x64 player and record the real report. | Report prerequisite or build failure without emitting success evidence. | CLAIM-001, CLAIM-005, CLAIM-006 |
| VAL-002 | REQ-001 | Windows smoke result and candidate identity | Bind observed scenes and existing controls to the launched candidate. | Keep Windows behavior unverified when identity or actual Windows execution is absent. | CLAIM-001, CLAIM-005, CLAIM-006 |
| VAL-003 | REQ-002 | Candidate files, seal, report, package lock and source identity | Independently match complete file set, actual bytes and provenance before use. | Reject added, missing, changed, ambiguous or out-of-root files and mismatched provenance. | CLAIM-005 |
| VAL-004 | REQ-003 | Uploader source, candidate verification and explicit app/depot configuration | Use the requested integration and verified candidate for the configured destination. | Refuse incomplete or invalid destinations and verification failures before upload. | CLAIM-002, CLAIM-003, CLAIM-005 |
| VAL-005 | REQ-003 | Credentials, SDK state and transport outcome | Keep sensitive state external; preserve actual transport outcome without activation. | Report prerequisite or transport failure; prevent secrets/SDK state entering source or player. | CLAIM-002, CLAIM-003, CLAIM-005 |
| VAL-006 | REQ-004 | Setup instructions and configuration examples | Cover all setup and access steps with generic required values and explicit activation. | Mark missing setup steps; never fabricate app identifiers, permissions or account status. | CLAIM-002, CLAIM-004, CLAIM-005 |
| VAL-007 | REQ-004 | Authenticated readback and tester installation/launch | Reconcile app, depot, BuildID, branch and candidate provenance with the installed build. | Keep availability unverified when any binding or launch evidence is absent or mismatched. | CLAIM-002, CLAIM-004, CLAIM-005 |
| VAL-008 | REQ-005 | Regression results, command identity and runtime/build/CI evidence | Preserve boundaries and report each actual revision, outcome and limitation. | Reject fixture, skipped, historical or unavailable results presented as current runtime success. | CLAIM-005, CLAIM-006 |
