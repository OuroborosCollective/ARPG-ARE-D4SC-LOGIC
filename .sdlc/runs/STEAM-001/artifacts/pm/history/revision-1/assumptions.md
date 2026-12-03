---
run_id: "STEAM-001"
task_id: "PM-001"
producer: pm
status: draft
revision: 1
---

# Assumptions

| ID | Assumption | Impact if false | Owner | Status |
| --- | --- | --- | --- | --- |
| ASM-001 | Windows x64 with the project's pinned Unity version and Mono backend is the initial Windows delivery target. | Reassess build modules, candidate format and native evidence before changing target. | pm | recorded implementation choice |
| ASM-002 | The existing `mobile` application mapping represents the Unity repository for this run. | Correct the workflow mapping through the normal configuration process before formal handoff. | pm | confirmed from project configuration |
| ASM-003 | Upload transport and readback capture are insufficient proof of a Steam-installed playable build. | Require authentic app/depot/BuildID/branch provenance and tester launch evidence before delivery acceptance. | pm | evidence boundary |

The request explicitly authorizes implementation and Steam setup. It is not a
completed-delivery decision. Account identifiers, credentials, legal onboarding
or payment decisions are not inferred or recorded in public requirements.
