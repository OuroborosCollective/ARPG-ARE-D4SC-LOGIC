# Requirements review and resume notes

## Current owner steering

The current target is the Windows test ZIP on `arelogic.space` and
`ashenkrypt.de`; Steam operations are deferred. See scope revision 2,
`artifacts/pm/facts-revision-2.proposed.yaml`, and the repository request
`tasks/windows-test-download.md`. The reviewed BA package below describes the
original scope and must be revised through a genuine resume before requirements
approval. No gate or task state was changed to conceal that work.

## Reviewed result

PM read all seven BA artifacts and accepted their substantive coverage: six
unchanged fact/claim pairs, five requirements, nine observable acceptance
criteria, compatible rule links and complete traceability. The runtime's
`validate-run STEAM-001` reports valid. This is document/authority validation,
not executable or runtime evidence. Formal requirements approval remains
blocked; `PM-002` has not started.

The BA child was actually launched and activated through `agent-plan` and
`activate-task`. The manifest preserves its real agent identifier. Actual model
and reasoning effort were not reported by the host and remain null.

## Open blocker

`BLK-2ac668bc6af5` blocks `BA-001`; the requirements gate is blocked.

The actual command
`node .sdlc/runtime.cjs check-task STEAM-001 BA-001 --command sdlc_validate --json`
exited 3 with `PROHIBITED: network policy is not attested for disabled execution`.
No collector evidence record was produced. `CODEX_SDLC_NETWORK_POLICY` is
unset. Attempting actual isolation with `unshare --net -- true` failed with
`Operation not permitted`. An environment variable must not claim enforcement
that the harness has not provided.

A later actual `bwrap --unshare-user --unshare-net ... /bin/true` probe also
failed before the payload ran: `NETLINK_ROUTE socket: Operation not permitted`.
Docker and Podman are not installed locally. The prepared
`.github/workflows/sdlc-collector.yml` instead runs the existing collector in a
real `docker --network none` container on a GitHub-hosted Ubuntu runner. It
preserves lifecycle/gate states and uploads the runtime-produced records plus
independent Docker/network readback. It has not been executed by this local
preparation; merely adding the workflow does not resolve the blocker.

The runtime also refused `BA-001 awaiting_review -> completed` because the
requirements gate is not passed. Its accepted state sequence is therefore
`running -> awaiting_review -> blocked`. No completion was forced.

## Required resume order

These are future operations. Supply actual host capability/dispatch JSON and
the collector's returned evidence path; the placeholders are not evidence.

1. Provide an actually network-isolated execution harness and its legitimate
   policy attestation. Recheck the run and its source state.
2. Resolve only the concrete environment blocker:

   ```sh
   node .sdlc/runtime.cjs validate-run STEAM-001 --json
   node .sdlc/runtime.cjs transition STEAM-001 BA-001 ready --actor pm --resolve-blocker BLK-2ac668bc6af5 --reason "Verified network isolation and harness attestation are available" --json
   node .sdlc/runtime.cjs agent-plan STEAM-001 BA-001 --json < actual-host-capabilities.json
   ```

3. Perform a real bounded BA spawn for this new activation, then record and
   activate it using its new, unchanged plan and actual returned agent ID:

   ```sh
   node .sdlc/runtime.cjs activate-task STEAM-001 BA-001 --reason "Fresh BA resume dispatch after environment repair" --json < actual-dispatch.json
   node .sdlc/runtime.cjs check-task STEAM-001 BA-001 --command sdlc_validate --json
   node .sdlc/runtime.cjs validate-run STEAM-001 --json
   ```

4. Review the current BA package and successful collector result. Record the
   requirements gate with that real run-relative evidence path, then use
   separate `BA-001 running -> awaiting_review -> completed` transitions.
   Proceed to the newly ready `PM-002`; produce its canonical requirements
   review before its own handoff. Do not reuse the previous dispatch for a new
   activation.

## Delivery remains pending

`MOB-001`, `INT-001`, `QC-001` and `PM-004` have not started. Their gates and final
human acceptance remain pending. Local preflight additionally found `dotnet`
unavailable for `sdlc_test` and `sdlc_typecheck`. Windows compilation/build,
candidate-specific Windows hardware smoke, CI and public ZIP/download
byte-identity checks are still evidence obligations for the current scope.
Native runs performed outside this local workspace must be read back on their
actual revision before being cited. Steam delivery evidence is deferred rather
than marked passed.

The prior implementation commit is contextual source evidence, not a new
task-owned dirty diff. Automatic `handoff-task` does not accept committed-only
changes as newly assigned work. Preserve that limitation and obtain a legitimate
reviewed handoff; do not manufacture changes or rewrite provenance. The existing
`mobile` application mapping does not waive Windows build evidence or imply an
Android build. No project, policy, workflow, existing run or credential files
were changed by this intake.
