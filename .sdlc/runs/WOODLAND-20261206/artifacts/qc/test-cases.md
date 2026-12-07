---
run_id: "WOODLAND-20261206"
task_id: "QC-001"
producer: qc
status: reviewed
revision: 3
---

# Test cases

Mappings below were written before independent command execution. All targets are mobile/Core unless stated otherwise.

## TC-001

acceptance_criteria: [AC-001]
requirements: [REQ-001]
preconditions: Real newly created Woodland run, both applicable pending-pauldron states.
steps: Execute Core creation, identities and full save/load paths for versions 3/4; inspect shape rejection coverage.
expected_result: Exactly 24 unique stable identities 200–223 survive restoration; mismatched row shapes reject.
result_status: passed
evidence: EVD-59a269d57c76cd7e/stdout.txt; WoodlandDensityTests.HistoricalSavesAndShapes and AppendedLootAndEquipment: new version 3 and all eight version-4 pending-pauldron round trips, unique identities and malformed shapes passed.

## TC-002

acceptance_criteria: [AC-002]
requirements: [REQ-002]
preconditions: Historical versions 1/2 fixtures captured independently from exact baseline, including pending pauldron.
steps: Check capture provenance/hashes against baseline git blobs; execute old fixture round trips and malformed-input cases.
expected_result: Exactly 16 identities 200–215 and byte-identical old tokens; malformed populations/rows reject.
result_status: passed
evidence: EVD-59a269d57c76cd7e/stdout.txt; HistoricalSavesAndShapes: five original save/token pairs, both legacy versions and malformed rows passed. All 315 baseline source-manifest hashes match actual baseline git blobs; fixture/capture hashes match the frozen provenance document.

## TC-003

acceptance_criteria: [AC-003]
requirements: [REQ-003]
preconditions: Legacy generation under existing real exit/re-entry conditions.
steps: Execute full lifecycle travel, observe before/after population, seed and run; inspect that no direct generation substitution replaces travel.
expected_result: Actual next-run transition advances to 24 and changes run/seed exactly once.
result_status: passed
evidence: EVD-59a269d57c76cd7e/stdout.txt; Lifecycle and HistoricalSavesAndShapes: real south-exit/re-entry, pending-next-run checkpoint and exactly-once seed/run advancement passed.

## TC-004

acceptance_criteria: [AC-004]
requirements: [REQ-003]
preconditions: Both legacy and expanded active runs.
steps: Execute separate load, respawn and bear-cave return cases for each generation.
expected_result: All three actions preserve generation, seed and run identity.
result_status: passed
evidence: EVD-59a269d57c76cd7e/stdout.txt; Lifecycle(true/false): load, actual death/checkpoint/player restart and real bear-cave return preserve generation/seed/run; no generation-flag substitution.

## TC-005

acceptance_criteria: [AC-005]
requirements: [REQ-004]
preconditions: At least 128 distinct seeds recorded from unchanged historical generator.
steps: Verify frozen reference/capture identities and executed comparison of terrain, first sixteen spawn records, chests, old RNG and loot against both paths.
expected_result: No historical output mismatch; appended draws do not shift old draws; expectations were not regenerated from changed code.
result_status: passed
evidence: EVD-59a269d57c76cd7e/stdout.txt; IndependentGenerationBaseline: 128 frozen seeds, both paths, all historical terrain/height/spawn/chest/loot comparisons and appended kinds after the original forty draws passed. Capture source rejects a non-16 baseline; no changed-code expected-value regeneration.

## TC-006

acceptance_criteria: [AC-006]
requirements: [REQ-004]
preconditions: Real collected legacy Woodland equipment and original source seed.
steps: Execute actual acquisition, qualifying next-run seed change and save/load; inspect historical provenance assertions separately from pending-map rules.
expected_result: Earned equipment and its original seed provenance stay valid and unchanged.
result_status: passed
evidence: EVD-59a269d57c76cd7e/stdout.txt; OldAcquiredPauldronSurvivesActualNewRun plus the original capture: original production kill/pickup/equip, actual 16-to-24 travel and original-seed readback passed. Legitimate appended receipt also survives actual 24-to-24 seed change.

## TC-007

acceptance_criteria: [AC-007]
requirements: [REQ-005]
preconditions: Same starting state and ordered inputs for each population generation.
steps: Execute fixed-tick and repeated simulation assertions; inspect production diff and simulation/presentation boundary for new nondeterministic inputs.
expected_result: 100-ms steps and identical authoritative hashes/save bytes across repeats; no new wall-clock/random authority.
result_status: passed
evidence: EVD-59a269d57c76cd7e/stdout.txt; CooldownsAndReplay: 120 identical-input steps per generation preserve hashes/save bytes and 100-ms tick constant. Four production diffs add no wall-clock/unseeded-random authority; native projection preserves Core hash/save.

## TC-008

acceptance_criteria: [AC-008]
requirements: [REQ-006]
preconditions: Current-main combat, cooldown, companion, equipment and Nordwechsel regression cases.
steps: Compare existing test/source bytes with baseline, inspect limited diff, run complete Core suite and relevant targeted cases unchanged.
expected_result: SavedCooldown/TryReadSavedCooldown, WeaponFlagsFit, ownership, Nordwechsel and existing rejection cases retain behavior.
result_status: passed
evidence: EVD-59a269d57c76cd7e/stdout.txt; unchanged CombatV2Tests, WeaponEquipmentTests, NordwechselTests and CompanionDefeatTests match baseline bytes. Main LootCatalog/CharacterProgression remain byte-identical; current cooldown encoding and invalid-value checks pass in both generations.

## TC-009

acceptance_criteria: [AC-009]
requirements: [REQ-006]
preconditions: Actual appended roster IDs 216–223, both generations, valid non-Woodland receipts and preserved attack saves.
steps: Execute eligible weapon/supply/pauldron kill-pickup-restore paths; inspect rejection of 224 and forged legacy pending/guaranteed sources; compare original before/after attacks and retained generic receipt behavior.
expected_result: Existing families/provenance authorize legitimate results and reject invalid current-map state without rejecting valid historical/non-Woodland equipment.
result_status: passed
evidence: EVD-59a269d57c76cd7e/stdout.txt; appended actual kills, pending/pickup/restore, supply, pauldron and boundary cases pass for 216–223/224. Canonical parsing precedes dead-source/seed/kind/tick validation. Crypt 2, Aschbeter 90, final-crypt 42/130 receipts and historical generic receipt still pass. DEF-001/002 independently retested passed.

## TC-010

acceptance_criteria: [AC-010]
requirements: [REQ-007]
preconditions: Integrated product/test manifest and declared commands under verified network enforcement.
steps: Run independent CoreVerification, Release build and Preflight; inspect original collector output, source identities and retained behavioral RED/repair observations.
expected_result: Actual outcomes and limitations are bound to executed source; no swallowed failure, regenerated expectation or assertion removal.
result_status: passed
evidence: EVD-59a269d57c76cd7e, EVD-8a05101e4ac48578, EVD-93f66b8ad8a975dd; genuine collector and original stdout/stderr inspected. Fourteen product/test hashes match handoff before/after; original feature/supply/inventory REDs retained and directly inspected.

## TC-011

acceptance_criteria: [AC-011]
requirements: [REQ-007]
preconditions: Final native Unity launch/XML/exit and source/configuration readbacks, two named projection/cold-restore test bodies.
steps: Independently inspect test causality, exact XML counts/timestamps, 24/16 identity-position assertions, cold reload path, source hashes and settings delta/restoration.
expected_result: Both actual native cases pass on source equivalent to integrated inputs; historical editor results remain distinct; no in-run byte-identical settings claim.
result_status: passed
evidence: docs/evidence/woodland-density-20261206/native-config/{launch.json,woodland-density.xml,readback-before-restore.json,readback.json,exit.json}; actual two-case pass and source/configuration binding inspected. Exact test/helper bodies prove 24/16 identity-position projection and fresh ArenaRuntime/PlayerPrefs restoration.

## TC-012

acceptance_criteria: [AC-012]
requirements: [REQ-007]
preconditions: Review package plus actual published PR revision.
steps: Follow runtime evidence references; compare executed product/test/native source identities with published files and record open native limits.
expected_result: Every runtime claim maps to actual execution or explicit source equivalence; unexecuted boundaries remain open.
result_status: passed
evidence: PUB-INITIAL: actual GitHub PR #245 head `c84ed98049c9e6374059fff9c27a70d81df79de6`, tree `e04f452b0118b9698ed74a6168ff585cbdaaa7ff`; independently inspected fetched commit and compared all 163 changed blobs with reviewed commit `3e41b674b2a356e15fd52fa2fd287008fb07847a`, plus all fourteen product/test SHA-256 values with manifest/current bytes. Zero mismatches. Direct GitHub PR metadata and immutable manifest fetch corroborate the ref. Publication readback SHA-256 `0c1921c3d2c62f75f6acc631aac2e21c0920d4b99a0b1b666385de13a05d03d2`. Verified 2026-12-06T12:09:09+00:00; BLK-QC-001 resolved.

Inspection completed: 2026-12-06T11:24:41+00:00. Evidence aliases resolve in execution-results.md. All test fixtures remain explicitly distinct from production user saves.

Final publication closure: 2026-12-06T12:09:09+00:00. All twelve criteria passed; no new runtime execution is claimed for the GitHub commit identity.
