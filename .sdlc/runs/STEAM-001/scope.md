---
run_id: "STEAM-001"
task_id: "PM-001"
producer: pm
status: draft
revision: 2
---

# Delivery scope

## Included

Current owner direction is a Windows x64 test build and ZIP download through
`arelogic.space` and `ashenkrypt.de`. Included: revision-bound Unity build,
private-input provenance, independent candidate verification, ZIP packaging,
both website download links and byte-identity readback. Existing runtime and
deterministic core contracts remain acceptance obligations. Windows-hardware
launch/input smoke is still open; a published test download does not prove it.

The original request remains immutable in `request.md`. The latest public
request is `tasks/windows-test-download.md` at the repository root. This scope
update records explicit owner steering, not a passed gate. Proposed facts
revision 2 is in `artifacts/pm/facts-revision-2.proposed.yaml`; canonical facts
and the seven BA outputs retain revision-1 history until a genuine BA resume
publishes a coherent replacement package.

The configured application ID is `mobile`, rooted at `.`. This is the existing
SDLC mapping for the Unity repository; this run targets Windows and does not
claim an Android build. No project configuration is changed to rename it.

## Excluded

Changes to simulation timing, unrelated game features, new backend services,
paid transactions, credential publication and automatic Steam branch activation.

## Deferred by owner direction

Steam account/onboarding work, paid app activation, authentication, upload,
branch promotion and Steam tester distribution are deferred. Prepared adapter
source may remain, but no live Steam action or success is implied. Steam
availability is not an acceptance requirement for the current Windows download.

## Risks and dependencies

The integration requires the pinned Unity editor and Windows Mono build module,
the established private-art provisioning contract, a Windows runtime for smoke
testing, configured .NET regression tooling, and the existing website delivery
surfaces.
Each is a prerequisite for its corresponding evidence, not an assumed result.

Intake starts after implementation commit
`6d470e3384b957fde08a588e881f53eded560423` already exists. This run records and
reviews that existing work; it does not retroactively authorize its dispatch or
claim it was produced under a not-yet-created task assignment.
