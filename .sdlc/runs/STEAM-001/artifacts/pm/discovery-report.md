---
run_id: "STEAM-001"
task_id: "PM-001"
producer: pm
status: draft
revision: 2
---

# Discovery report

## Existing patterns and provenance

The Unity project pins editor `6000.6.8f1` and preserves its existing deterministic
Core/Runtime boundary. Implementation commit
`6d470e3384b957fde08a588e881f53eded560423` predates this run. Subsequent code,
native builds and packaging work require their own exact revision and evidence.
Their existence does not reconstruct a prior assignment or retroactive dispatch.

Canonical facts revision 2 supersedes the original Steam distribution/setup
requirements with the owner's current request for a free Windows test ZIP on
`arelogic.space`, `ashenkrypt.de`, and `itch.io`. Facts represent required
outcomes, never successful delivery. Optional prepared Steam adapter source may
remain while every live Steam action is deferred.

## Affected applications

`mobile` is the established application ID for the Unity repository at `.`.
The current target is Windows. No Android build is claimed, and no new backend,
web, database or shared-package application mapping is created by this resume.
The two websites and itch.io are publication destinations, not new applications.

## Observed workflow recovery

The original local collector refusal and failed isolation probes remain in
`artifacts/pm/history/revision-1/resume-notes.txt` and the manifest history.
GitHub Actions run `47089385867`, job `144193953851`, executed the real declared
collector on source `0b6f85a13c13419ac38dd879532c0e01884db7df` inside Docker
with network mode `none`, only loopback, and a read-only root/source checkout.
The authentic collector record is
`evidence/commands/EVD-bb7a5c277591bf67/evidence.json`; independent harness and
container readback are under `evidence/ci/47089385867/`.

The runtime resolved only execution blocker `BLK-2ac668bc6af5`, then recorded
an actual fresh BA child `/root/sdlc_windows_resume/ba_windows_itch` as activation
2 before BA resumed. The prior dispatch and blocked-gate history are retained.
The successful declared command proves configuration validity, not new BA
semantics, a Windows build, Windows runtime, or a public download. PM separately
reviews the revised BA package and exact fact/claim links before approval.

## Remaining delivery boundaries

- Local `dotnet` availability and authentic declared implementation collectors
  remain necessary; external build/CI results are contextual until read back
  with their actual revision and scope.
- The actual Windows player and private build inputs must be bound to the
  source revision and final downloadable ZIP; portable fixtures are not a
  substitute for the real candidate.
- Windows hardware launch/input smoke remains unverified. A clearly labelled
  public test candidate does not turn that absence into a pass.
- Hostinger and itch.io authentication/publication access remain outstanding.
  There is no verified public download or itch.io project URL yet.
- Automatic `handoff-task` does not accept already-committed-only changes as
  newly assigned work. A later owner must preserve commit provenance and use
  a legitimate reviewed handoff; do not manufacture a dirty diff.
- The Full workflow's generic mobile build wording does not prove an Android
  build or waive applicable Windows evidence. Any workflow-fit gap stays open.

## Resume boundary

Proceed through genuine BA and PM requirements review. Implementation,
integration, independent QC and final acceptance remain pending until their
own prerequisites and evidence exist. Account-specific evidence belongs in the
authorized private delivery surface, not this public run. No project, policy,
schema, template, existing unrelated run or credential file is changed here.
