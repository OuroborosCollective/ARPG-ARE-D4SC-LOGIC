---
run_id: "STEAM-001"
task_id: "PM-001"
producer: pm
status: draft
revision: 1
---

# Delivery scope

## Included

Windows x64 support for the existing Unity playtest; UnityBuildUploader
integration; revision-bound candidate build, byte verification, packaging and
Steam upload; Steam Playtest setup and activation instructions; native Windows
and Steam verification. Existing runtime and deterministic core contracts remain
acceptance obligations.

The configured application ID is `mobile`, rooted at `.`. This is the existing
SDLC mapping for the Unity repository; this run targets Windows and does not
claim an Android build. No project configuration is changed to rename it.

## Excluded

Changes to simulation timing, unrelated game features, new backend services,
paid transactions, credential publication, and automatic production or Steam
branch activation. Upload and explicit branch activation remain separate steps.

## Risks and dependencies

The integration requires the pinned Unity editor and Windows Mono build module,
the established private-art provisioning contract, a Windows runtime for smoke
testing, configured .NET regression tooling, and authorized Steamworks access.
Each is a prerequisite for its corresponding evidence, not an assumed result.

Intake starts after implementation commit
`6d470e3384b957fde08a588e881f53eded560423` already exists. This run records and
reviews that existing work; it does not retroactively authorize its dispatch or
claim it was produced under a not-yet-created task assignment.
