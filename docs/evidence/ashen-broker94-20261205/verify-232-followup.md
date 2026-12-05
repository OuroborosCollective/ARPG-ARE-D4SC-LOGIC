# PR #232: verification handoff and cleanup-entry repair

## Decision and source identity

The two selected CodeRabbit scenarios remain **INCONCLUSIVE for a complete
authorized bridge request**. Their real Docker component observations are
consistent with the tested code. Investigation additionally reproduced and
repaired a cancellation window at cleanup entry; it does not convert the
original incomplete bridge scenarios into end-to-end passes.

- [Original Verify run](https://app.coderabbit.ai/change-stack/ouroboroscollective/arpg-are-d4sc-logic/pull/232/verify?cs_source=qa_pr_comment&qaRunId=905445f6-4a53-4f96-a5b6-6974f64240fc&qaView=history)
- Tested baseline: `0659c719cb93488623031bc20058d349eb944b7b`.
- Baseline tree: `f65aca12a3a4cbba90f7f5d4d8ab015dde2735d4`.
- Published repair: `8f53e8878510522818094bd00a05d61de90cd343`.
- Repair tree: `6c84f25e386a82a2ee41fcd9f4a205e93561bb39`.
- [Repair CI](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/47578083891).

The baseline Core/Neural CI checkout `d94348c6d38a386cd479367e492926b2b9335928`
and baseline PR head are distinct commits with the identical full Git tree
listed above; both Git objects were independently read. The new image job
checks out the repair SHA directly. Later documentation and main-integration
revisions are not relabeled as this code execution.

During repair CI, `main` advanced to
`ff81ce359da84808696cccd2011ad920469da56f`. Core and Neural jobs consequently
executed synthetic merge `c9dd2589874311e228220ec83f10b1d5d0b78aad`, tree
`0649746b6645957518434771cb07f00818842a32`, rather than the repair tree.
That integration checkout passed 26,822 Core assertions, 73 Preflights,
86 Director tests, 18 bridge/image tests and 46 Node tests. The image and
Chromium jobs both checked out `8f53e887` directly and passed on its separate
repair tree. The handoff integrates the same `main` commit;
its local merge tree was independently checked against the executed merge
tree before changing evidence documents. The delivery head needs its own CI
readback. The licensed Unity workflow was skipped and is not a Unity pass.

## Findings checked against the baseline

| Observation | Verified interpretation |
| --- | --- |
| Matching image, twelve source hashes, three rejected mismatch fixtures | The twelve supplied SHA-256 values match independently read Git blobs at `0659c719`. `verify_image_source` compares real files copied from a stopped container, checks source labels and execution configuration, and does not start image code for this verification. |
| Missing authorized Director in the QA sandbox | `main` reads the fixed canonical `project.json`, runs the real `project_status` as `unityarpg`, and reads service-user Git identity before image admission or probe execution. Missing configuration therefore blocks the full request before those operations. |
| Separate successful advisory probe | Component evidence only. It was not the admitted bridge response and omitted resource limits after the reported cgroup failure. No complete constrained bridge success is inferred. |
| Cancellation during an active Docker child and delayed removal | These supplied real Docker observations support those component timings. They do not prove an authorized request or every cancellation boundary. |
| Cleanup-entry cancellation | Additional confirmed defect: the original handler raised before the cleanup function could install its signal mask. Both inspection and probe cleanup entry could skip removal and its final readback. |

The repository does not ship the canonical host runner or its installer.
Command doubles in the unit tests are not a supported Director installation.
The [Hub README](../../../Tools/Director/neural_hub/README.md) now records the
actual host prerequisites, separate source/Unity revision identities and
component-versus-full-request acceptance limits.

## Repair and owning surfaces

| Surface | Change |
| --- | --- |
| Existing host bridge | Latch SIGTERM; deliver cancellation inside bounded subprocess handling, with real child reaping. Poll child exit at most every 0.2 seconds even after both output streams close. |
| Owned-container cleanup | Defer only cancellation through bounded Docker lookup, removal and absence readback. Preserve cleanup failures and the pending cancellation latch. |
| Response publication | Serialize first, then check pending cancellation immediately before publishing the response. This is the response commit point; already begun output cannot be recalled. |
| Regression tests | Add real-signal cleanup-entry, final-readback, final-serialization, closed-stream-child and cleanup-error/limit cases. External command doubles remain explicitly labeled. |
| Existing image CI | Run three actual Docker cancellation cases after source-byte admission; bind the report and host-source hashes into the existing artifact provenance. |
| Core, persistence, game effects and Unity presentation | No changed files, no new authority or state, no 100-ms tick change. |

## Executed RED/GREEN and Docker evidence

The selected cleanup-entry test from the final regression file was replayed
against the original baseline bridge: one test, two failed subcases, each with
a retained modeled container. The final complete suite passes against the
published repair: **18/18 bridge/image tests**, including all original thirteen.
These local runs exercise real
signals and processes with explicit external Git/Director/Docker doubles;
they do not claim a Docker or authorized Director run.

| Local evidence | SHA-256 |
| --- | --- |
| Baseline bridge bytes | `1365c3405c854055cd657bd24d23689cf50ff1b6a968f8cc3eb39a15acf39403` |
| Published bridge bytes | `581454ccf3ecb2cdd1546c199a2035165b1d832940c22509014a8f3c4ce6e829` |
| Same final test file for RED/GREEN | `1a33abf8c325a7cf8580f68810b9fbeb36e5f2e2f9868990d4fe162c1f700ab3` |
| Baseline replay log, two failures | `7efcfa861b2fa6880f19f5413dda8a46e4ff410ab6eb202d1841da87db2b1f42` |
| Published-head local log, eighteen passes | `975918818ff9718172236721c368d967e1cf4bea5de1c73bdb3326f593c2bd12` |

The existing CI image job then executed genuine Docker operations for:

1. SIGTERM while the attached Docker child was active.
2. SIGTERM at the bridge cleanup function's call boundary.
3. SIGTERM before its first executable line.

**All three passed.** The cleanup timing rendezvous is explicitly test-only;
Docker, signals and process/container readbacks are real. Each returned
`BROKER_CANCELLED` with exit 2, no continuation, no surviving original child,
no remaining owned container and no fallback cleanup. Independent inspection
confirmed the actual image ID, non-root user, network isolation, read-only
filesystem, dropped capabilities, no-new-privileges, 256 MiB memory, one CPU,
64 PIDs, no published ports and no mounts.

| CI artifact identity | Value |
| --- | --- |
| Artifact ID | `15956762324` |
| Downloaded ZIP SHA-256 | `e6cf780ecab777abe7f3a77d88e5bdb729e8d14e4fed5ab3c800d02538222d51` |
| Actual image ID | `sha256:3adcbe6df32b1ed7e42a09569b28aa6804b43faa066848062cec87c43c3d72ac` |
| Docker cancellation receipt SHA-256 | `c8e720634b5b33f335701a62bbc269d9e4497787d316cd9bf3f15699f2003373` |
| Image-source receipt SHA-256 | `4a7e4c87794a5be9b2b86adeb4cc1c8b77cccc0d5bf9112d4bd661363434f8af` |

The artifact was downloaded independently. All nine declared member hashes,
the archive index-to-manifest-to-config digest chain, actual image/config and
RootFS identities, all twelve image-source hashes and both host-source hashes
match their recorded identities and the published Git blobs. The cancellation
receipt explicitly retains `componentOnly: true`, `fullBridgeVerified: false`,
`unityRuntimeVerified: false` and `productionDeployed: false`.

The original [Docker receipt](verify-232-docker-cancellation.json),
[image provenance](verify-232-image-provenance.json),
[independent artifact readback](verify-232-artifact-readback.json) and
[local regression record](verify-232-local-regression.json) are retained here.
Raw local regression logs and owner-host readbacks remain private.

## Remaining acceptance

An independent read-only owner-host inspection found a real canonical
Director, but the current owner workspace did not satisfy the clean-input
gate; the existing broker also rejected the requested candidate revision.
Detailed operational values and raw logs stay in the private handoff. No
active Unity workspace, ref, Director configuration or deployment was changed.

A complete authorized request still requires the approved real Director,
the independently pinned source and Unity worktrees, an admitted image,
current approved GitHub issue data, all container resource limits and the
pre-/post-request readbacks in one execution. The original owner logbook
identity is retained; its writeback and formal delivery acceptance remain
pending. The reconstructed checkout lacks the ignored installed SDLC runtime
dependencies, so no successful SDLC continuation or finalization is claimed.

**No production promotion, merge or issue closure follows from these component
passes.** Issue #94's independent authenticated acceptance gate remains active.
