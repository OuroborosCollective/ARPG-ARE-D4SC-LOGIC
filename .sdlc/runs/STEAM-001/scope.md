---
run_id: "STEAM-001"
task_id: "PM-001"
producer: pm
status: draft
revision: 3
---

# Delivery scope

## Included

The current owner direction is a Windows x64 test build and a free public ZIP
download through `arelogic.space`, `ashenkrypt.de`, and `itch.io`. Included:
revision-bound Unity build, private-input provenance, independent candidate
verification, ZIP packaging, both website download links, an itch.io project
upload, and byte-identity readback for each delivered download. Existing runtime
and deterministic Core contracts remain acceptance obligations. Windows-hardware
launch/input smoke is still open; a published test download does not prove it.

The original request remains immutable in `request.md`. The latest request is
`tasks/windows-test-download.md` at the repository root. This scope records
explicit owner steering, not a passed gate or successful publication. The owner
first deferred Steam, then selected the two websites, then additionally requested
itch.io. No further permission to perform this in-scope work is required.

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
the established private-art provisioning contract, configured .NET regression
tooling, and authenticated publication access to the two websites and itch.io.
A Windows runtime is required for a separate launch/input smoke claim.
Each is a prerequisite for its corresponding evidence, not an assumed result.
Hostinger and itch.io access are currently pending; no public download is proven.

Intake starts after implementation commit
`6d470e3384b957fde08a588e881f53eded560423` already exists. This run records and
reviews that existing work; it does not retroactively authorize its dispatch or
claim it was produced under a not-yet-created task assignment.
