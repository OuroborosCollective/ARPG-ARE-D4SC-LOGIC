# Isolated collector handoff

## Implemented, not yet executed

`.github/workflows/sdlc-collector.yml` runs for PR changes to this run or the
collector/workflow configuration; manual dispatch is also declared. For this
new workflow, a PR update is the initial execution path. No push or remote
execution was performed during preparation.

The runner checks out the exact PR head without persisting Git credentials,
restores codex-sdlc 1.0.1 with the existing npm lockfile and ignored scripts,
and prepares the official Node 24.16.0 image. Node 24 satisfies the installed
runtime's declared engine requirement. Network access is available only for
these preparation steps. The actual collector uses `docker run --network none`,
all capabilities dropped and a read-only root/repository. The runtime needs
sibling staging directories beside the active run, so a separate temporary
Runs parent contains the writable STEAM-001 copy; all other source runs are
overlaid read-only. Only that temporary parent, the evidence folder and `/tmp`
are writable. The source checkout is not modified. No host home, Docker socket
or token is passed into the container.

Inside, the wrapper checks that only loopback exists, records its actual
interfaces/source/lock identity, validates the run through the CLI, and requires
the existing blocked BA task and requirements gate. It invokes only the
declared `evidence STEAM-001 BA-001 sdlc_validate` command and revalidates the run.
It rejects any changed lifecycle/gate status. The runtime alone produces command
evidence; the wrapper's separate JSON is a harness receipt, not a substitute.
Host-side `docker inspect` verifies the actual image, NetworkMode `none`, dropped
capabilities, read-only root, absence of passed tokens and container exit code.

The Full runtime permits command evidence without completing a blocked task.
No transition, blocker-resolution, quality-gate or approval command is included.
If the actual CLI or isolation readback fails, the workflow fails and retains
that result. Existing CI gates and policy files remain unchanged.

## Required readback and resumption

1. Publish the reviewed files through the normal branch/PR path; observe this
   workflow on that exact head. Download its `ashen-sdlc-collector-<sha>-<attempt>`
   artifact, including hidden authority metadata.
2. Verify Docker/readback receipts, the real collector exit/evidence, and the
   before/after manifest fingerprints. A passed `sdlc_validate` proves project
   configuration validity only, not Windows execution or product acceptance.
3. Before importing runtime-produced run records, require that the coordinator
   still matches every entry in `before-files.json`, including the manifest and
   authority version. Bind the readback to the recorded CI source SHA. On drift,
   rerun against current authority; do not hand-merge evidence references or
   statuses. Generated run records are in `authority-runs/STEAM-001/` inside the
   artifact, not the unchanged source checkout.
4. PM may then resolve `BLK-2ac668bc6af5` through the CLI based on the actual
   isolated execution. Obtain a fresh BA plan/dispatch for the new activation,
   publish facts revision 2 and a coherent revised BA package for the Windows
   download scope, and perform the normal review transitions. Do not retain the
   original Steam acceptance package as though it reviewed the new scope.

Windows-hardware smoke and public download identity remain separate gates.
Steam remains deferred. No final acceptance is recorded here.

## If only job logs are retrievable

The final log-export step reads the actual runtime delta and selected harness
files. It emits `ASHEN_SDLC_FILE_BEGIN` metadata with path, byte count and SHA-256,
then `ASHEN_SDLC_DATA` base64 chunks and a matching `ASHEN_SDLC_FILE_END` digest.
It first validates UTF-8 and bounds the output size. This is a byte transport of
existing files, not a reconstruction of command reports.

Decode only complete frames, verify both length and SHA-256, and retain the CI
job/source identity. Import only the validated `.sdlc/runs/STEAM-001/` runtime
delta after the full before-inventory matches; keep `harness/` files as separate
readback evidence. A truncated, masked or digest-mismatched log cannot substitute
for the artifact. Missing bytes must not be re-created manually.

## Primary references

- Docker network isolation: https://docs.docker.com/engine/network/drivers/none/
- GitHub container limitations (job `container.options` does not accept
  `--network`; this workflow uses a normal Docker run step):
  https://docs.github.com/en/actions/reference/workflows-and-actions/workflow-syntax
- Installed runtime: `.sdlc/tooling/node_modules/codex-sdlc/package.json`
  declares `>=24.16.0 <25`; its `dist/commands.js` requires an attestation from
  the enforcing harness, not a policy bypass.
