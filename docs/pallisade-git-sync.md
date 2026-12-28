# Pallisade GitHub synchronization

Linux Pallisade only. Unity menu: **ARELogic > Director > GitHub Synchronisation**.

- Fetch and analyze: compare an exact ancestor SHA against merged origin/main. The review plan shows exact file hashes and a bounded unified diff. Select specific existing text-source paths when the full plan includes protected files.
- Apply: after examining the diff, queue the exact plan and close Unity normally. The CLI refuses stale/conflicting plans, active editor/worker processes, deleted/new/renamed files, GUID changes, binaries, packages and project settings. It backs up and hash-verifies every eligible file before writing; no Git index or HEAD changes. Receipts appear in Library/PallisadeGitSync, backups in the Git directory.
- Prepare and publish: select only independently reviewed source paths. Review the full unified diff before pressing Publish. If main has changed since the verified local baseline, publication is blocked until reconciled. A previously verified import receipt or byte-identical checked-out source establishes the baseline. Oversized diffs need a manual PR. Creates a new branch and draft PR from fetched origin/main through a temporary index, never pushes main. GitHub CI and reviews still apply. The private-content scanner is supplemental, not a proof of publication rights. If a branch push succeeded but PR creation is uncertain, check the existing remote branch instead of retrying.
- This tool never claims that code is fully tested or released. Private Unity assets, package overlays, scenes, credentials, and save data are not eligible for automatic transfer. New files and Unity GUID changes require manual review. Automatic background fetch/analysis may be scheduled separately, and application remains gated on a closed editor.
- Baseline is the exact last reconciled upstream commit, or the checked-out HEAD if it is an ancestor. Git HEAD is intentionally not advanced by scoped application. Preserve known local project-specific changes; conflicts need a reviewed three-way resolution.

CLI:
```sh
python3 Tools/Director/pallisade_sync.py --repo "$PWD" analyze --fetch --base <sha> --path Assets/Scripts/Example.cs --out Library/PallisadeGitSync/plan.json
python3 Tools/Director/pallisade_sync.py --repo "$PWD" apply --plan Library/PallisadeGitSync/plan.json
```

Actual Git fixture tests: `python3 -m unittest discover -s Tests/Preflight -p test_pallisade_sync.py` (when Unity is closed).
