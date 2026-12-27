# Agent instructions: ARE / Ashen Crypt

- This repository is an independent Unity ARPG prototype, not Echoes_of_Aurion. Never connect it to Aurion live authority or copy proprietary game engine code/assets.
- Read `Memory.md` before editing. Preserve the core simulation/presentation boundary.
- Consult the relevant Ashen Crypt Neuro Director departments for each work area and again when a new design or integration question arises. Record the advice and verify the decision against the current project.
- Evidence logbook (owner decision 2026-12-17, replaces the instruction of 2026-11-16): the persistent logbook is the private repository `OuroborosCollective/evidenz-logbuch`, entries under `projects/github.com/ouroboroscollective/arpg-are-d4sc-logic/entries/`. The former Google Drive document `Ashen_Crypt_Evidenz_Logbuch.docx` is abolished and no longer maintained; do not ask for it. Read `docs/evidence/quality-sky-20261116/logbook-handoff.md` before resuming. After each completed work round add an entry to the logbook repository with revision-bound changes, executed evidence, limits and next steps (never rewrite earlier entries), and update the repository handoff.
- `main` is protected (owner order 2026-12-12): merge only through a pull request with green `core` and `guard` checks; no direct pushes, no force pushes, admins included. The test guard (`scripts/ci/test_guard.py`) refuses pull requests that lower the Core check, Unity test or Python test counts or add skip markers (needs the owner's label `tests-removal-approved`) and changes to guarded files such as workflows, packages and save sections (needs `owner-approved`). Never change a test only to make it pass, and never weaken the guard or the branch protection.
- Workspace (owner decision 2026-12-27). Use Pallisade for all Ashen Crypt work. Use a second workspace only when the task cannot technically be done in Pallisade. This supersedes older instructions to continue in the separate Open World pilot.
- Owner decision 2026-12-27. Capture every reproduced defect immediately with a behavioral regression test before repairing it. Keep the failing run and the passing rerun. Run the real `Tests/CoreVerification` project and preserve CI evidence.
- Do not claim Unity Editor, APK, runtime, GPU or multiplayer success without execution against the pinned revision and artifact.
- Physical tablet testing is optional for issue completion. Record the device result separately from the APK build and note when the tablet test was not run.
- Before merges, update `Memory.md` with exactly one concise entry giving change, finding and evidence. Maintain SHA-bound independent readbacks and explicit blockers.
- No `DateTime.Now`, `UnityEngine.Random`, `Time.deltaTime`, `string.GetHashCode()` or nondeterministic iteration in authoritative core logic. Unity rendering may use delta time for interpolation only.
- For requested spec-driven work, read `docs/SPEC_DIRECTOR_WORKFLOW.md`. Spec Kit owns the change contract, SPD plans/reviews, and the existing Director executes checks. These workflows retain the rules above and existing user decisions; upstream optional-testing defaults do not apply to bug repairs. Ask the owner about unresolved story/gameplay choices, not already authorized technical phase transitions.

- For new or updated engineering Skills, read `docs/agents/engineering-skills-v132.md` and the pinned local `SKILL.md` bytes; route only through the existing Director and keep source/catalog/runtime evidence distinct.

<!-- codex-sdlc:start -->
# codex-sdlc

Use the installed codex-sdlc plugin for complete feature delivery. Treat .sdlc/runs/<run-id>/manifest.yaml as run authority. Use node .sdlc/runtime.cjs for lifecycle operations, preserve native command failures, and do not hand-write runtime evidence.
<!-- codex-sdlc:end -->
