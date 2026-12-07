---
run_id: WOODLAND-20261206
task_id: PM-001
producer: pm
status: approved
revision: 1
---

# Discovery report

## Existing patterns

Base is ARPG main `9ef9b1d2801cf607c47612430425dc8c06a6fdf8`. WoodlandLayout generates 16 identities 200–215 before the chest random draws. WoodlandState versions 1/2 preserve the old monster-row shape; version 2 additionally persists a pending field pauldron. New enemies must not shift legacy RNG consumption. Existing save fixtures and actual old Git source provide independent legacy reference data.

The recovered primary-editor draft selects 24 for new states and versions 3/4, retaining versions 1/2 for legacy states. It additionally contains older cooldown persistence, Fjord-route coordinates and an unrelated ridge trail. Transplant the density logic, not the whole files. Keep current main's SavedCooldown/TryReadSavedCooldown and Nordwechsel behavior, and WeaponFlagsFit validation.

## Affected applications

Only the existing mobile Unity application is affected. Its C# deterministic Core is shared by the console verification runner and Unity projection. No backend, database, HTTP API, store deployment or authentication implementation changes belong to this run.

## Delivery risks

Preserve true 16-monster historical save bytes, source IDs, first-sixteen spawn records and chest masks across at least 128 baseline seeds. Cover legacy-to-new transition only on a real new run; cover reload, respawn and bear-cave return separately. Verify new IDs 216–223 through actual weapon/supply/field-pauldron paths, reject ID 224 and forged appended IDs in current legacy maps, and preserve old equipment provenance after a seed change.

New native tests must bind to actual integrated file hashes; the recovered historical 1/1 XML is not a substitute. Root owns VPS coordination and independent source/runtime readbacks. Private assets and credentials remain outside version control.

## Tool readiness

The pinned codex-sdlc 1.0.1 package was restored using the repository's existing restore command. .NET SDK 8.0.428 is already available. Linux network namespace creation is denied in this execution environment; actual collector network enforcement must be established before a disabled-network attestation is supplied.
