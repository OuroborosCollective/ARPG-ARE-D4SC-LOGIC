---
run_id: "STEAM-001"
task_id: "PM-001"
producer: pm
status: draft
revision: 2
---

# Assumptions

| ID | Assumption | Impact if false | Owner | Status |
| --- | --- | --- | --- | --- |
| ASM-001 | Windows x64 with the project's pinned Unity version and Mono backend is the initial Windows delivery target. | Reassess build modules, candidate format and native evidence before changing target. | pm | recorded implementation choice |
| ASM-002 | The existing `mobile` application mapping represents the Unity repository for this run. | Correct the workflow mapping through the normal configuration process before formal handoff. | pm | confirmed from project configuration |
| ASM-003 | The original Steam upload/readback boundary remains historical context for the retained optional adapter. | A future authorized Steam task must establish app/depot/BuildID/branch provenance and a real tester launch. | pm | deferred with Steam scope |
| ASM-004 | Build, editor checks, archive verification and download identity do not establish Windows hardware launch/input behavior. | Keep that limitation explicit until the actual downloaded candidate is exercised on Windows. | pm | evidence boundary |

Canonical facts revision 2 records the current owner direction: a free public
Windows test ZIP on `arelogic.space`, `ashenkrypt.de`, and `itch.io`. All Steam
account, payment, authentication, upload and publication actions are deferred.
The original request and revision-1 intake bytes are retained as history; they
are not continuing authorization for live Steam work. No account identifiers,
credentials or payment decisions are inferred or published.

Missing publication access is an execution dependency, not an unresolved choice
of distribution channel. The owner has already requested all three channels.
No completed-delivery or final Product Owner acceptance is recorded here.
