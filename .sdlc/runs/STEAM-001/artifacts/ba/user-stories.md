---
run_id: "STEAM-001"
task_id: "BA-001"
producer: ba
status: draft
revision: 2
---

# User stories

| REQ ID | Actor | Need | Value | Priority |
| --- | --- | --- | --- | --- |
| REQ-001 | Windows playtester | Launch the existing playtest as a Windows x64 player and use its existing gameplay scenes and controls. | Obtain separately observable native-build and Windows launch/input results. | must_have |
| REQ-002 | Release operator | Independently verify the real candidate, source revision, build report, package lock and declared private inputs, then package the verified player as an identified ZIP. | Distribute reproducible candidate bytes with traceable build and packaging provenance. | must_have |
| REQ-003 | Release operator | Keep Steam upload, branch promotion and Steam tester distribution deferred for this delivery. | Deliver the requested Windows download without resuming live Steam operations. | must_have |
| REQ-004 | Playtest operator | Keep Steam account/onboarding, setup, payment and authentication work deferred; treat existing preparation as optional retained source. | Avoid making deferred Steam setup a prerequisite or a claimed accomplishment of this download. | must_have |
| REQ-005 | Existing player and maintainer | Preserve existing gameplay, deterministic simulation and persistence contracts, with revision-bound regression and delivery evidence. | Extend delivery while retaining runtime ownership and honest evidence boundaries. | must_have |
| REQ-006 | Windows playtester | Obtain the same Windows test ZIP free of required payment through arelogic.space, ashenkrypt.de and a public itch.io project, with its test status and known verification limits visible. | Access the intended candidate through all three approved channels and understand what has actually been checked. | must_have |

## Authority and scope change

This revision implements `facts.yaml` revision 2, `scope.md` revision 3 and the
current owner request in `tasks/windows-test-download.md`. The immutable
`request.md` and revision-1 PM intake explain the original Steam scope; their
superseded Steam instructions do not authorize current live Steam actions.

The eight approved facts describe required outcomes and constraints, not achieved
results. FACT-003 is out of scope and produces no claim. The prepared uploader
adapter may remain; this package requires neither its removal nor live use.

REQ-001, REQ-002 and REQ-005 retain their prior domains. REQ-003 and REQ-004 retain
their Steam domains with an explicitly changed direction: live delivery and
setup are deferred. REQ-006 adds the three free public ZIP channels. The earlier
seven BA files are preserved byte-for-byte under `artifacts/ba/history/revision-1/`.

A verified, accurately labelled public test download may be delivered while the
Windows-hardware smoke remains unverified. Publication does not satisfy the
separate Windows behavior obligation in AC-002 or imply final acceptance.
