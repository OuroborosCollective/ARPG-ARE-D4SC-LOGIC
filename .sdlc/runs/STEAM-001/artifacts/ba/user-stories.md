---
run_id: "STEAM-001"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# User stories

| REQ ID | Actor | Need | Value | Priority |
| --- | --- | --- | --- | --- |
| REQ-001 | Windows playtester | Launch the existing playtest as a Windows x64 player and use its existing gameplay scenes and controls. | Play the same game on Windows with observable build and launch evidence. | must_have |
| REQ-002 | Release operator | Seal and independently verify the candidate's actual files, build report, package lock and source revision before packaging or upload. | Distribute the identified, verified candidate and detect substituted or incomplete content. | must_have |
| REQ-003 | Release operator | Use the requested UnityBuildUploader integration to upload a verified candidate to an explicitly configured Steam Playtest app and Windows depot. | Repeat the upload without exposing credentials or activating a branch as an upload side effect. | must_have |
| REQ-004 | Playtest operator | Follow reviewable Steam setup, activation and tester-access instructions and verify installation and launch. | Make the intended candidate available to testers through the intended Playtest app and branch. | must_have |
| REQ-005 | Existing player and maintainer | Preserve gameplay, deterministic simulation and persistence contracts, with revision-bound regression and delivery evidence. | Add Windows and Steam delivery without misrepresenting existing behavior or unexecuted checks. | must_have |

The six approved facts describe required outcomes. Every acceptance criterion is a future evidence obligation; this draft does not attest that any build, runtime, upload, Steam readback or CI execution succeeded.
