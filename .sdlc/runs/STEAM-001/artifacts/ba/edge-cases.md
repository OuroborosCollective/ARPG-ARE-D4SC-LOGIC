---
run_id: "STEAM-001"
task_id: "BA-001"
producer: ba
status: draft
revision: 2
---

# Edge cases

| Edge ID | Related REQ | Scenario | Expected behavior | Risk | Claim IDs |
| --- | --- | --- | --- | --- | --- |
| EDGE-001 | REQ-001 | Required Unity module or private art inputs are unavailable. | Record the blocked build prerequisite; do not substitute a fixture player. | False native-build evidence. | CLAIM-001, CLAIM-005, CLAIM-006 |
| EDGE-002 | REQ-001 | Build succeeds but Windows launch/input fails or has not run. | Preserve native-build success separately and the actual failed/unverified Windows result. | A produced executable is mistaken for verified playability. | CLAIM-001, CLAIM-005, CLAIM-006 |
| EDGE-003 | REQ-002 | Candidate bytes change after sealing or an unlisted file appears. | Verification fails before packaging/distribution; reconcile the actual intended bytes. | Different content reaches testers. | CLAIM-005 |
| EDGE-004 | REQ-002 | Source, lock, report, private-input provenance or paths are inconsistent. | Reject the identity or file-set ambiguity explicitly. | Plausible metadata conceals unsupported provenance. | CLAIM-005 |
| EDGE-005 | REQ-003 | Steam app/depot values or credentials are absent. | Keep Steam deferred; do not block the approved free Windows channels on those values. | Deferred integration is accidentally restored as a prerequisite. | CLAIM-002, CLAIM-005 |
| EDGE-006 | REQ-003 | Existing adapter code or older upload/fixture results are available. | Preserve their actual history without live execution or a current availability claim. | Preparation is confused with Steam distribution. | CLAIM-002, CLAIM-005 |
| EDGE-007 | REQ-004 | Historical intake or setup text asks for Steam onboarding. | Apply canonical facts revision 2 and scope revision 3; keep the old text as history. | Superseded authorization causes account/payment actions. | CLAIM-004, CLAIM-005 |
| EDGE-008 | REQ-004 | No Steam setup or tester-access result exists. | Report it as deferred for this delivery rather than passed or a current download blocker. | Scope and evidence status are conflated. | CLAIM-004, CLAIM-005 |
| EDGE-009 | REQ-005 | Tooling is unavailable, native/CI checks are skipped or old results are offered. | Preserve blockers and provenance; do not weaken gates or relabel results. | Unchecked behavior is declared preserved. | CLAIM-005, CLAIM-006 |
| EDGE-010 | REQ-005 | Implementation predates the run or the application mapping says mobile. | Preserve the earlier code provenance and current Windows obligations without inventing dispatch or Android delivery. | Lifecycle or platform provenance becomes misleading. | CLAIM-005, CLAIM-006 |
| EDGE-011 | REQ-002 | Packaging uses a later tool revision or stages the native output. | Record original build and actual packager identities separately; verify resulting player/ZIP bytes and each transformation. | Packaging metadata overwrites the true build identity. | CLAIM-005, CLAIM-008 |
| EDGE-012 | REQ-006 | One website serves the correct ZIP while another fails or serves stale bytes. | Keep separate channel results and leave full three-channel delivery unverified. | Partial delivery is described as complete. | CLAIM-005, CLAIM-007, CLAIM-008 |
| EDGE-013 | REQ-006 | itch.io upload succeeds but only an editor draft or preview is reachable. | Require the real public project/download readback; retain publication as unverified. | Upload transport is mistaken for public distribution. | CLAIM-005, CLAIM-007, CLAIM-008 |
| EDGE-014 | REQ-006 | A download requires payment or only a paid option is usable. | It does not satisfy the approved free test-download requirement. | The approved price of zero is lost. | CLAIM-007, CLAIM-008, CLAIM-009 |
| EDGE-015 | REQ-006 | Public ZIP bytes match but Windows hardware has not exercised that candidate. | Keep the test label and missing Windows smoke explicit; do not infer runtime success or final acceptance. | Public availability is mistaken for runtime proof. | CLAIM-005, CLAIM-007, CLAIM-008 |
| EDGE-016 | REQ-006 | Website/itch.io access or authentication is missing or fails. | Record the actual access blocker and per-channel state without synthetic success or invented URLs. | Publication is claimed without authenticated work and public readback. | CLAIM-005, CLAIM-007, CLAIM-008 |
