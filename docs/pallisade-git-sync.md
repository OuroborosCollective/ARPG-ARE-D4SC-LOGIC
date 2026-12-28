# Pallisade GitHub synchronization

Linux Pallisade only. Unity menu: **ARELogic > Director > GitHub Synchronisation**.

- Fetch and analyze: compare an exact ancestor SHA against merged origin/main. The review plan shows exact file hashes and a bounded unified diff. Line endings are shown explicitly as `<CRLF>`, `<LF>`, `<CR>` and Unicode separator markers; a missing final newline is shown as `<EOF>`. Select specific existing text-source paths when the full plan includes protected files.
- Apply: after examining the diff, queue the exact plan and close Unity normally. The CLI refuses stale/conflicting plans, visible active editor/worker processes, deleted/new/renamed files, GUID changes, binaries, packages and project settings. It backs up and hash-verifies every eligible file and durably syncs backup directory entries before writing. Source replacements and completion receipts are synced before journal removal; uncertain cleanup is reported rather than silently rolled back. No Git index or HEAD changes. Receipts appear in Library/PallisadeGitSync, backups in the Git directory.
- Prepare and publish: select only independently reviewed source paths. Review the full unified diff before pressing Publish. If main has changed since the verified local baseline, publication is blocked until reconciled. A previously verified import receipt or byte-identical checked-out source establishes a known baseline; known restored pre-import content is blocked. This does not prove that every local edit derives from the new baseline, so human diff review is required. Oversized diffs need a manual PR. Creates a new branch and draft PR from fetched origin/main through a temporary index, never pushes main. GitHub CI and reviews still apply. Only a single raw and effective approved GitHub fetch and push URL is permitted. The private-content scanner is supplemental, not a proof of publication rights. A durable publication receipt exists before a push (automatic follow-tags is disabled), and the same reviewed plan cannot be replayed automatically. The branch and draft PR are verified by readback. If push or PR creation is uncertain, inspect the existing branch and receipt instead of retrying. Use an unused result path; if the result file cannot be written, the CLI preserves the actual branch and commit identifiers on stdout and returns a failure so the Editor reports the handoff problem. The pre-push record is also available under the Git directory’s `pallisade-sync/publications` directory.
- This tool never claims that code is fully tested or released. Private Unity assets, package overlays, scenes, credentials, and save data are not eligible for automatic transfer. New files and Unity GUID changes require manual review. Automatic background fetch/analysis may be scheduled separately, and application remains gated on a closed editor.
- Pass the exact last reconciled upstream commit with `--base <sha>` for incoming analysis. If omitted, the CLI uses checked-out HEAD, which must be an ancestor of the fetched main. Outgoing baseline validation uses checked-out source or a verified import receipt. Each analysis needs a new, unused plan path. Git HEAD is intentionally not advanced by scoped application. Preserve known local project-specific changes; conflicts need a reviewed three-way resolution.

The Linux process-owned advisory lock is released by the OS at termination; the persistent busy.lock file is expected and must not be deleted while testing or using synchronization. If an old numeric PID lock points to a live process, inspect that process before any manual recovery; do not kill it merely to acquire the lock. Process detection uses the visible `/proc` namespace; processes hidden entirely by host or namespace permissions cannot be detected.

Recovery is required only when a verified `pending-recovery.json` and its backup remain in the Git directory after a failed apply or unfinished rollback/receipt cleanup. Failures before that journal is created do not require running recover. Apply, publish, and outgoing-plan preparation are blocked while the journal remains. Close Unity, then run `python3 Tools/Director/pallisade_sync.py --repo "$PWD" recover`. Recovery restores only files whose bytes still match the recorded imported hash; it leaves unrelated edits untouched. If a file matches neither recorded hash, stop and resolve that file manually before retrying recovery. The journal remains if any check or cleanup fails.

CLI:
```sh
mkdir -p Library/PallisadeGitSync
plan_dir="$(mktemp -d Library/PallisadeGitSync/run.XXXXXXXX)"
plan="$plan_dir/plan.json"
python3 Tools/Director/pallisade_sync.py --repo "$PWD" analyze --fetch --base <sha> --path Assets/Scripts/Example.cs --out "$plan"
python3 Tools/Director/pallisade_sync.py --repo "$PWD" apply --plan "$plan"
# If a failed apply reports that recovery is pending, close Unity and run:
python3 Tools/Director/pallisade_sync.py --repo "$PWD" recover
```

Actual Git fixture tests: `python3 -m unittest discover -s Tests/Preflight -p test_pallisade_sync.py` (when Unity is closed).
