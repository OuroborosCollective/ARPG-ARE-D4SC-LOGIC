# Issue #172 – genuine LEARNING-003 SDLC recovery (2026-12-01)

## Provenance and scope

This archive is a genuinely new formal SDLC recovery run against PR #194's published source commit `b7eb3374d2714d04bda3f1803c2d3c15e8f516a8`. It **does not recreate** missing LEARNING-001/002 execution history. Its required tasks and actual requirements/mobile/integration/QC gates passed, and the Owner's explicit issue-resolution instruction was recorded as `accepted_with_limitations` (separate real merge and close readback is still required). Product source code, existing `Memory.md` and the 100-ms simulation tick were not changed during this recovery.

New isolated .NET SDK 8.0.428 collector evidence on the original PR head: 25,442 Core assertions, 71 Preflights, 78 Director checks, 0-warning/0-error build, independent full Core QC repetition, and a separately built and executed KnowledgeGraph replay/manipulation verifier. The initial failing NuGet permission attempt remains marked failed. Source-bound native Unity 6000.6.8f1 original EditMode 12/12, PlayMode 3/3 and ARM64 IL2CPP build ran previously on `38cf68e49add14ec5b8c065249e88384117a2d6f`; unchanged `Assets`, `Packages` and `ProjectSettings` trees bind it to this branch's product source. They were **not** rerun during the recovery. Licensed Unity CI was skipped; no physical device test, deployment, online training or Noedify import is claimed.

## Exact receipt archive transport

The original 58-file recovery bundle (`.sdlc/runs/LEARNING-003` and its request) was losslessly compressed with deterministic tar/gzip and split solely for the authorized GitHub transport. Concatenate the following five files **in order** to restore the single, unchanged gzip archive.

| Part | Bytes | Git blob SHA-1 |
|---|---:|---|
| `LEARNING-003.archive.part-00` | 360000 | `7786289fbe7fbf80bb9ec39d2eb08e3bc50ea98d` |
| `LEARNING-003.archive.part-01` | 360000 | `67b5d34adc3a1e8bb282ea3ec20e0baef91a4b7f` |
| `LEARNING-003.archive.part-02` | 360000 | `6f2a4f19cf503db31a9927defcc63256b33ffb67` |
| `LEARNING-003.archive.part-03` | 360000 | `0cb03d8621e8ac8940a27f1114b72509f2fb26e3` |
| `LEARNING-003.archive.part-04` | 345278 | `e319ee693c94f0ec550397b0f98d3cb34848fc8c` |

Reconstructed archive size: **1,785,278 bytes**, SHA256 `9df041698c0d77bfc0aad1cdded2d49b1e9a1bd02fc41ecca252d11e00f60f96`, Git blob SHA-1 `eb8c41eb95a31e1e9f6cec9342c3680b113f52c0`.

```sh
cat LEARNING-003.archive.part-00 LEARNING-003.archive.part-01 LEARNING-003.archive.part-02 LEARNING-003.archive.part-03 LEARNING-003.archive.part-04 > LEARNING-003.tar.gz
sha256sum LEARNING-003.tar.gz
tar -tzf LEARNING-003.tar.gz
# Extract only in a clean, trusted workspace; the archive carries repository-relative paths.
```

The inner QC replay-original archive is `.sdlc/runs/LEARNING-003/artifacts/qc/direct-replay/receipt-originals.tar.gz` (SHA256 `3289de8a1ea1e9e363652733e6abedc546eec948742b9e550d224b1b40be7e05`). All 38 internal files were re-extracted and SHA-checked (38/38) before deleting the redundant expanded 130 MiB copies. Direct `verify.log` SHA256 `1249bf65bc0232c5ee36de89062f0ac5851edcbceb1a6c5e718805fc2308e805`. Replay-based provenance, simulated hostile inputs, holdout novelty limits, private runtime and CI sources are distinguished in `final-report.md`, `artifacts/qc/execution-results.md` and `artifacts/qc/defects.md`.

**Causality boundary:** archived CLI source identity is the PR head `b7eb3374...`, not the later documentation-only publication commit. Neither these archived reports nor an apparently green CI alone constitute a merged PR or closed GitHub Issue; read back both GitHub states independently.
