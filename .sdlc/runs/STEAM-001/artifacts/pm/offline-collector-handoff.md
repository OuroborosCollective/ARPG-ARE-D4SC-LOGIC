---
run_id: "STEAM-001"
task_id: "PM-001"
producer: pm
status: draft
revision: 2
---

# Isolated collector handoff

## Authentic execution and import

The original preparation became a real execution in GitHub Actions run
`47089385867`, job `144193953851`, on source
`0b6f85a13c13419ac38dd879532c0e01884db7df`. It completed successfully and emitted
actual runtime-produced evidence `EVD-bb7a5c277591bf67` for the declared command
`node .sdlc/runtime.cjs validate-config`. The preserved harness receipt records
all four CLI invocations with exit 0. No task, gate or approval was advanced by
the harness.

The actual Docker readback confirms image
`sha256:07c9c5f1cef94575d08504d0ee152ab92cc697218b1df7a897996513337a6ac2`,
network mode `none`, only loopback, read-only root/source, dropped capabilities,
and container exit 0. The installed runtime received a legitimate policy
attestation from that isolated container. The local coordinator environment
remains network-capable and is not given a false disabled-network attestation.

The returned UTF-8 frames were decoded byte-for-byte, checked for length and
SHA-256, and imported only after the before-inventory matched all existing run
files. Harness readback remains separate from command evidence. The PM then
independently checked these digests:

| File | SHA-256 |
| --- | --- |
| `evidence/commands/EVD-bb7a5c277591bf67/evidence.json` | `9d1cac9816dde0c67d416c6c053156a55321d1565ba1275833ef0e674ea5054c` |
| `evidence/ci/47089385867/isolation-receipt.json` | `28a5a13d9cfea8ff2767b9a2796007a46648757538bbe27b6ee5e77fb6f6fb72` |
| `evidence/ci/47089385867/container-readback.json` | `b8e34e3690e914f0e5b551ec37d0a75423e50778d0c75c45af088abef0fd8c57` |

The original preparation instructions are preserved unchanged at
`artifacts/pm/history/revision-1/offline-collector-handoff.txt`.

## Genuine resumption

PM used the public runtime transition with `--resolve-blocker BLK-2ac668bc6af5`
to move BA-001 from blocked to ready. It then published canonical facts revision
2 and scope revision 3, obtained a new actual host plan, spawned
`/root/sdlc_windows_resume/ba_windows_itch`, and activated the task through
`activate-task`. Activation 2 and its real agent ID are recorded in the manifest;
unreported actual model/effort values remain null. The earlier failed collector
and original gate history were not rewritten.

The current distribution request includes both websites and itch.io; Steam is
deferred. The new BA package requires independent semantic review. The declared
configuration command and its configuration/runtime/policy inputs are unchanged
from the CI source; this evidence remains configuration evidence only.

## Future collector readback

The Full 1.0.1 runtime permits regular `evidence STEAM-001 BA-001 sdlc_validate`
in later BA states. Only Compact requires a running task. A later harness may
accept those real Full states while preserving exact source identity, CLI
validation, network isolation, and unchanged before/after lifecycle and gate
states. This must not become a helper that advances a gate.

Before importing another returned authority delta, require the coordinator to
match every entry in its fresh before-inventory. On drift, rerun against current
authority; never hand-merge evidence references or recreate missing bytes.
Check full frames, byte counts and digests, and retain the actual CI job/source.
A truncated, masked or digest-mismatched log cannot substitute for the artifact.

Windows hardware smoke and all three public download identities remain separate
obligations. No final acceptance or publication is recorded by the collector.
