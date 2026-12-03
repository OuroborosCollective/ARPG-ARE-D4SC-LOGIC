---
run_id: "STEAM-001"
task_id: "PM-002"
producer: pm
status: draft
revision: 2
---

# Requirements review and resume notes

## Current checkpoint

The current owner direction is the free Windows x64 test ZIP on `arelogic.space`,
`ashenkrypt.de`, and `itch.io`. All live Steam setup/account/payment/login/upload/
branch/publication actions are deferred. Canonical facts revision 2, scope
revision 3, current assumptions/discovery revision 2, and all seven BA revision-2
artifacts now describe that same scope. The requirements review is recorded in
`artifacts/pm/requirements-review.md` with the reviewed input digests.

The independent BA package contains eight exact approved fact/claim pairs,
six requirements and twelve observable acceptance criteria. PM read all seven
files, checked the exact rule/claim/requirement links, and used public CLI
validation and gate operations. The requirements gate is passed. BA-001 was
completed only after its actual activation-2 handoff and independent review.
Task and later-stage statuses are read from the manifest, not inferred here.

## Original failure remains historical evidence

The earlier command
`node .sdlc/runtime.cjs check-task STEAM-001 BA-001 --command sdlc_validate --json`
really exited 3 with `PROHIBITED: network policy is not attested for disabled execution`.
It produced no collector evidence. Local `unshare` and `bwrap` network isolation
also failed before the payload; Docker/Podman were unavailable. No local
attestation was fabricated. The earlier failed completion request and blocked
quality-gate history are retained. The exact original notes are preserved as
`artifacts/pm/history/revision-1/resume-notes.txt`.

## Actual recovery and causal limits

GitHub Actions run `47089385867`, job `144193953851`, on
`0b6f85a13c13419ac38dd879532c0e01884db7df` executed the actual declared collector
inside Docker with network mode `none`, only loopback, read-only root/source,
dropped capabilities and exit 0. The independent isolation/container readback
and exact before-inventory are retained in `evidence/ci/47089385867/`; the runtime
created `EVD-bb7a5c277591bf67`. Authentic returned bytes were imported after the
before-inventory matched, and PM checked the evidence/harness digests.

PM used `transition --resolve-blocker BLK-2ac668bc6af5` for the legal
`blocked -> ready` recovery, then `agent-plan`, actual child spawn and
`activate-task` for activation 2. Child
`/root/sdlc_windows_resume/ba_windows_itch` authored the revised requirements and
atomically published them under actor `ba`. Both dispatches and all prior
transitions remain. Host-unreported actual model/effort values remain null.
No code or previous native result is attributed to this later dispatch.

`EVD-bb7a5c277591bf67` proves configuration validity on unchanged configuration
inputs. It does not execute BA requirements, a Windows player, a publisher or a
website download. New BA semantics were independently reviewed; later product
gates require their own appropriate real evidence. The collector did not
advance task or gate states.

## Concrete remaining delivery work

- Create a truthful implementation assignment/review boundary for existing
  committed source; the automatic handoff limitation on committed-only changes
  remains. Do not manufacture changes to fit that helper.
- Reconcile real native build, package lock, declared private inputs, candidate
  and final ZIP bytes with their actual revisions, including a distinct packager
  revision when applicable. Collect applicable declared implementation checks.
- Complete authenticated publication access and actual delivery on both websites
  and itch.io; verify each publicly downloaded ZIP's byte count and SHA-256.
  No public download or itch.io project URL is proven by this checkpoint.
- Keep Windows-hardware launch/input unverified until the actual downloaded
  candidate is exercised on Windows. The honest test-build label must retain
  this boundary even if public download succeeds first.
- Complete integration, independent QC and the final Product Owner review with
  actual evidence. Those stages are not waived by a requirements gate.

The `mobile` mapping remains the existing Unity project root. No Android build,
Steam delivery, production rollout or human final acceptance is implied.
