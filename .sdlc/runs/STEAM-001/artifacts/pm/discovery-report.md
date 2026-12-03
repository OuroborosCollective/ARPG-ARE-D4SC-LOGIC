---
run_id: "STEAM-001"
task_id: "PM-001"
producer: pm
status: draft
revision: 1
---

# Discovery report

## Existing patterns

The existing Unity project pins editor `6000.6.8f1`, preserves the deterministic
Core/Runtime boundary, and already has portable, core and native checks. The
Windows builder, upload adapter, Python artifact verifier, tests and workflow
changes exist in commit `6d470e3384b957fde08a588e881f53eded560423`, before this
run's creation. Their existence is source evidence only.

Facts normalize the requested Windows availability, Steam distribution,
UnityBuildUploader integration and setup, plus the standing integrity rules.
They describe approved outcomes, not successful delivery. Requirements and
independent review are being established now; no prior task dispatch, authority
snapshot or collector record is being reconstructed.

## Affected applications

`mobile` is the configured application ID for the Unity project at `.`. Windows
build tooling and distribution affect that project. No backend, web, database,
or shared-package application is separately configured or added by this run.

## Delivery risks

- Actual command `node .sdlc/runtime.cjs preflight --applications mobile
  --expect-root mobile=. --json` returned blocked: `dotnet` is unavailable for
  `sdlc_test` and `sdlc_typecheck`. No command declarations or gates are weakened.
- Earlier portable Python results precede this run. They are contextual results,
  not this run's deterministic collector evidence. Fresh configured checks must
  be collected before an implementation handoff.
- Native compilation, revision-bound Unity build, Windows launch/input smoke,
  CI execution and Steam delivery remain unverified by this run.
- The readback helper intentionally returns a non-success status until authentic
  response contracts and candidate-to-app/depot/BuildID/branch provenance are
  verified. HTTP success and upload transport do not satisfy that boundary.
- Automatic handoff does not accept already-committed-only changes as newly
  assigned work. A later owner must preserve the existing commit provenance and
  obtain a legitimate reviewed handoff; do not manufacture a dirty diff.
- The generic Full workflow's mobile build wording is not evidence that an
  Android build happened. Applicable Windows build obligations must be reviewed
  explicitly, with unresolved workflow-fit issues retained as blockers.

## Resume boundary

Finish intake, independent BA and PM requirements review through the runtime.
Keep implementation, integration, QC and final acceptance pending or blocked
until their actual prerequisites and evidence exist. Account-specific setup
evidence belongs in the authorized private delivery surface, not this public
request or run.
