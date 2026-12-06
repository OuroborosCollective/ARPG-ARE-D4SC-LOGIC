---
run_id: "WOODLAND-20261206"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# Acceptance criteria

The criteria below are required observations, not execution results. Source contracts are the approved request, facts and PM discovery report.

## AC-001

requirement_id: REQ-001
claim_ids: [CLAIM-001]

Given a genuinely new procedural Woodland run
When its authoritative state is created, saved and restored
Then it contains 24 stable identities 200–223, including appended identities 216–223; the recovered inner token versions 3/4 distinguish the new generation and preserve its population on round trip

evidence_expected: Actual Core creation and save/load checks for both new token variants, with identity uniqueness and population assertions.

## AC-002

requirement_id: REQ-002
claim_ids: [CLAIM-002]

Given independent historical Woodland token fixtures for versions 1 and 2, including the version-2 pending field pauldron
When the integrated reader loads and canonically saves them without advancing gameplay
Then each remains a 16-monster run with identities 200–215 and byte-identical historical token output; malformed population or row shapes are rejected

evidence_expected: Fixtures obtained from historical source or recorded old saves, with provenance and hashes; positive round trips and malformed-input rejection. A fixture produced only by the new writer is insufficient.

## AC-003

requirement_id: REQ-003
claim_ids: [CLAIM-003]

Given a legacy run that reaches the existing full-exit and re-entry conditions
When the actual next-run transition executes
Then the next run uses the 24-monster generation and the existing run/seed advancement occurs once at that transition

evidence_expected: Core travel through the real lifecycle with before/after population, run and seed observations; no direct generation-flag substitution for the transition.

## AC-004

requirement_id: REQ-003
claim_ids: [CLAIM-003]

Given an ongoing 16-monster or 24-monster run
When it is reloaded, the player respawns, or the player returns from the bear cave
Then those actions preserve the run's population generation, seed and run identity and do not trigger population migration

evidence_expected: Separate lifecycle checks for load, respawn and bear-cave return in both generations.

## AC-005

requirement_id: REQ-004
claim_ids: [CLAIM-004]

Given at least 128 baseline seeds and an independent historical generator reference
When the integrated old and new generation paths are evaluated for those seeds
Then historical terrain, first-sixteen spawn records, chest masks, legacy RNG consumption and corresponding legacy loot outcomes match the reference; appended generation does not shift the old sequence

evidence_expected: Reproducible baseline comparison retaining reference revision, seed list and exact mismatches. Comparing the new implementation only with itself is insufficient.

## AC-006

requirement_id: REQ-004
claim_ids: [CLAIM-004]

Given legitimate previously collected Woodland equipment with its original source seed
When an actual new run changes the current seed and the progression is saved and restored
Then that equipment and its historical provenance remain valid and unchanged

evidence_expected: Actual acquisition followed by a lifecycle seed change and save/load readback; distinguish historical collected provenance from current-map pending drops.

## AC-007

requirement_id: REQ-005
claim_ids: [CLAIM-005]

Given the same starting state and ordered inputs
When both population generations advance through the authoritative simulation
Then each simulation step retains the 100-ms contract and repeated execution produces identical authoritative results without new wall-clock or unseeded-random inputs

evidence_expected: Existing timing/replay checks and source review on the integrated revision, with simulation and rendering boundaries identified.

## AC-008

requirement_id: REQ-006
claim_ids: [CLAIM-006]

Given current main combat/save states, equipment and Nordwechsel progression
When the density change is integrated and those existing actions and round trips execute
Then current SavedCooldown/TryReadSavedCooldown behavior, WeaponFlagsFit validation, equipment ownership and Nordwechsel access/continuation remain intact

evidence_expected: Existing targeted combat, equipment and Nordwechsel regressions executed unchanged, plus any failing behavioral regression required for an integration defect.

## AC-009

requirement_id: REQ-006
claim_ids: [CLAIM-006]

Given new-run source IDs 216–223 and their actual existing families
When kills, eligible weapon/supply/field-pauldron drops, pickup and save/load traverse the canonical paths
Then eligible results retain the existing family and provenance rules; source ID 224 and forged current-map IDs 216–223 in a legacy run are rejected without accepting invalid state

evidence_expected: Positive acquisition and restoration across the appended IDs and applicable loot kinds, plus negative current-state provenance cases. Historical collected equipment is checked separately by AC-006.

## AC-010

requirement_id: REQ-007
claim_ids: [CLAIM-007]

Given the integrated source and its regression cases
When the real CoreVerification project and required project checks execute and an independent reviewer examines the change
Then evidence identifies the executed source revision, commands, actual outcomes and review findings; any repaired bug has a preserved failing behavioral observation followed by its repair result

evidence_expected: Native command records and original output bound to source hashes; failures and skips remain visible. BA supplies no product test result.

## AC-011

requirement_id: REQ-007
claim_ids: [CLAIM-007]

Given new and independently restored legacy runs using the integrated source in native Unity
When Woodland views are created and restored
Then the projection represents the authoritative 24-monster and 16-monster populations respectively, with identities matched to Core rather than a separate presentation population

evidence_expected: Actual native test output and source/file-hash readback for the executed integration. Historical editor XML or compile-only checks do not prove this criterion.

## AC-012

requirement_id: REQ-007
claim_ids: [CLAIM-007]

Given the delivery review package and published PR revision
When a reviewer follows its evidence references
Then each runtime claim resolves to its actual executed revision or an explicit source-equivalence readback; any unexecuted native boundary is marked open and cannot be reported as passed

evidence_expected: Revision-to-artifact mapping, independent readback and explicit limitations; the recovered editor's dirty source is identified separately.
