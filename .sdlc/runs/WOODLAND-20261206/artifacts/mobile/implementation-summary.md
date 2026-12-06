---
run_id: WOODLAND-20261206
task_id: MOB-001
producer: frontend
status: draft
revision: 1
---

# Woodland density implementation

## Result and scope

The procedural Act-8 Woodland now generates 24 monsters, with stable identities 200–223. Existing saved generations remain at 16 monsters, identities 200–215. New generation is selected only when a run is generated: new acceptance, or the existing genuine full-exit/re-entry transition. Loading, player respawn and bear-cave return preserve the active generation, seed and run. A previously generated legacy run that has not yet been entered also stays legacy on that first entry.

The integration starts from main `9ef9b1d2801cf607c47612430425dc8c06a6fdf8`. It ports selected density changes from the recovered dirty primary editor based on `a029b0b`; it does not copy those old files wholesale. ResourceLand's six fixed guards, eastern ridge terrain, Fjord-route coordinates, private art and unrelated changes are outside this implementation. The current main cooldown encoding, companion target mark, Nordwechsel rules and `WeaponFlagsFit` remain in place. `ArenaSimulation.TickMs` remains 100.

Four production files change: `WoodlandLayout.cs`, `WoodlandState.cs`, `LootItem.cs` and `SupplyDrops.cs`. The Unity projection still enumerates authoritative `Game.Monsters`; no independent presentation population is introduced.

## Generation, persistence and provenance

`WoodlandLayout` first performs the old terrain and path generation, then all sixteen old monster draws, then all four old chest draws. It appends eight monster draws only afterward. The internal legacy constructor is selected by the saved generation. Frozen reference comparisons cover all 567 floor cells, 567 sampled heights, every original spawn field, chest masks and positions, and legacy weapon/supply receipts for each of 128 seeds. Appended kinds are also compared with the next eight RNG values captured after the old forty-draw sequence.

`WoodlandState` retains token versions 1/2 for loaded legacy generations and uses versions 3/4 for expanded generations. Versions 2/4 retain the existing pending field-pauldron marker. Population row counts and version/shape mismatches are rejected. The writer still stores `SavedCooldown`; the reader still calls `TryReadSavedCooldown`, preserving the companion target mark and current cooldown limits. The existing Nordwechsel `pastForest` handling is unchanged.

`LootItem.IsFieldPauldronSource` now checks the actual current map length before indexing a candidate source. Historical collected equipment is validated against its original seed, preserving earned gear after a genuine run change.

Two additional defects were demonstrated in the first density candidate and repaired before handoff:

| Counterexample | Unchanged main | First density candidate | Final regression |
| --- | --- | --- | --- |
| Guaranteed supply source 216 in an active legacy-16 map | Rejected | Accepted | Rejected for 216–224; valid legacy and expanded bags retained |
| Guaranteed source 216 stored as an ordinary inventory item, without awarding pauldron equipment | Rejected | Accepted | Rejected for 216–223 in legacy generations, for both current and different seeds |
| Normal pending weapon from source 216 in a legacy map | Rejected | Rejected | Rejection retained through the actual roster reader |
| Generic v1 inventory receipt with source 216 | Accepted | Accepted | Historical behavior retained |

The supply counterexample used byte-identical saves with SHA-256 `18c75f2ff23fa29d86982fd903843e5935c682cbac0f1ddad0291a12d097dc44`; the guaranteed inventory counterexample used byte-identical saves with SHA-256 `ff98a29eebd4fe44ec25ba94a31cfe1c7dd11dcc3ccb4ae014be74fce3a16ee3`.

The inventory repair is restricted to guaranteed new-range receipts while reading a legacy generation. Generation advances from 16 to 24 and never back, so those receipts cannot be legitimate in a legacy generation. Generic receipt parsing remains independent of the current map. Valid crypt-knight, Aschbeter and revision-4 final-crypt receipts have explicit positive coverage. The current catalog permits guaranteed knight receipts only at depth one from the entry knight or Woodland; the Aschbeter exception is ID 90, while terminal-crypt receipts use their separate flags and source contract.

The supply repair runs after canonical `SupplyBag`/`SupplyDrops` parsing and after the character's Woodland state is loaded. It applies only to pending bags in the exact active Woodland area. The source must have the current seed, depth one, an actual dead roster member of the stated kind, and a kill tick no later than the saved Woodland tick. It does not reinterpret collected inventory against a later run's seed.

## Independent baseline and test fixtures

The baseline was captured before production edits from an isolated snapshot of exact revision `9ef9b1d2801cf607c47612430425dc8c06a6fdf8`; source SHA-256 values were checked before the first RED run. The old writer produced five complete save/token pairs, including token 2 with pending pauldron and a genuinely collected/equipped pauldron. Those two combat fixtures explicitly lower health and position a real generated enemy; production damage, kill, drop, pickup and save paths produce their results. They are labeled test fixtures, not production user saves.

The reproducible capture source, original source hashes, frozen output hashes and instructions are in [fixture provenance](../../../../../Tests/CoreVerification/Fixtures/woodland-legacy-9ef9b1d-provenance.md). Expected values are never regenerated from the changed implementation. The pre-existing `Tests/CoreVerification/Fixtures/region-checkpoints-2f296b2.txt` is unchanged (SHA-256 `e2f8a48d7be9ef666e9f470a799e34871e7beb7e1ba6d25e1688b4f745570311`).

## Executed Core and assigned collector evidence

The unchanged baseline completed **27,816 assertions**. The final implementation completed **29,926 assertions**, including **2,110 added density assertions**, in the real `Tests/CoreVerification` project. The final assigned collector ran under the actual Linux seccomp/no-new-privileges wrapper, which probes denied IPv4, IPv6 and Unix sockets before setting the collector attestation.

| Command | Actual result | Runtime-owned record |
| --- | --- | --- |
| `sdlc_test` — Release CoreVerification | Passed; 29,926 assertions | [EVD-4cab06755b7bbe2d](../../evidence/commands/EVD-4cab06755b7bbe2d/evidence.json) |
| `sdlc_typecheck` — Release build, no restore | Passed; zero warnings and errors | [EVD-08c41a4860103edb](../../evidence/commands/EVD-08c41a4860103edb/evidence.json) |
| `mobile_analyze` — existing Preflight suite | Passed; 73 cases, 72 passed and 1 skipped | [EVD-7897f4d1afb64136](../../evidence/commands/EVD-7897f4d1afb64136/evidence.json) |

Preserved behavioral REDs are the unchanged-core 24-monster expectation, the newly admitted legacy pending supply, and the newly admitted ordinary guaranteed inventory item. The independent before/after probes also retain the exact attacked save bytes and distinguish historical generic acceptance from newly introduced acceptance. The initial collector pass at 29,914 assertions is retained. A later test-only naming error failed compilation in [EVD-d2c98697a6ace6bd](../../evidence/commands/EVD-d2c98697a6ace6bd/evidence.json); its failure remains recorded, and the corrected final checks above were re-executed. Baseline setup retries involving the SDK path, repository-data working directory, capture entry point and root marker remain separate from the successful baseline product run.

The final Core run also executes the existing combat, companion, equipment, Aschbeter, Glut/Schwarz loot, Nordwechsel and historical checkpoint suites unchanged. No assertion was removed or disabled to obtain this result.

## Requirement coverage

| Requirement | Implemented behavior and executed check |
| --- | --- |
| REQ-001 / `new_population` | 24 unique authoritative identities; new versions 3/4 through full CharacterProgression round trips |
| REQ-002 / `legacy_save_preservation` | Independent versions 1/2 remain 16 and byte-identical; malformed shapes and version relabeling rejected |
| REQ-003 / `population_lifecycle` | Real load, death/checkpoint/restart, bear-cave traversal, full south exit and re-entry for both generations; one seed/run advancement only at re-entry |
| REQ-004 / `legacy_determinism_and_loot` | 128 independent original-source comparisons; actual legacy pauldron acquisition preserved across 16→24 seed change; legitimate appended guaranteed receipt preserved across 24→24 seed change |
| REQ-005 / `authoritative_tick` | 100-ms constant retained; two independently restored worlds compared for 120 steps in each generation, including world hashes and save bytes |
| REQ-006 / `current_main_contracts` | Actual appended-ID kills, pending loot, supply, pickup, pauldron and save paths; bounds/forgery negatives; cooldown/companion encoding and invalid values; unchanged existing main regressions |
| REQ-007 / `revision_bound_evidence` | Independent source/fixture hashes and genuine REDs; actual Core/collector outputs; final integrated native 24/16 cold-restore cases both passed, with launch manifest, XML and source readback |

## Native projection status

Two targeted PlayMode cases are implemented in `Assets/Tests/PlayMode/WoodlandRuntimeTests.cs`:

- `AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests.ExpandedWoodlandCreaturesAppearAndSurviveReload`
- `AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests.LegacyWoodlandCreaturesAppearAndSurviveColdReload`

They compare every authoritative identity and x/z position with actual projected objects, verify projection does not mutate hash or save, save through `OnApplicationPause`, unload the scene, assert the old runtime and visuals were destroyed, and restore through fresh `ArenaRuntime.Awake` and PlayerPrefs. They preserve the Woodland token, seed, run, tick and count. The legacy case embeds the exact 794-byte historical forest checkpoint from `2f296b26767ad0746a2ca26468ef299f91e43b57`, SHA-256 `053f36aad077af1b04abf93d4cff62d9cf82e4161f8b7bf2ae30cc2b489e06a3`. The tests use the actual production fallback visuals when private art is absent.

Root executed the final five-file source set in the isolated native project `/var/lib/unityarpg/workspaces/ashen-woodland-integration-20261206`, based on exact main `9ef9b1d2801cf607c47612430425dc8c06a6fdf8`. The final execution captured the configuration field delta before restoring settings. The two cases above **passed, with 0 failures, 0 skips and exit code 0**, at **2026-12-06 11:16:56–11:16:58 UTC**. This implementation worker independently read the saved [native XML](../../../../../docs/evidence/woodland-density-20261206/native-config/woodland-density.xml), [launch identity](../../../../../docs/evidence/woodland-density-20261206/native-config/launch.json), [readback before restoration](../../../../../docs/evidence/woodland-density-20261206/native-config/readback-before-restore.json) and [final readback](../../../../../docs/evidence/woodland-density-20261206/native-config/readback.json). The verified XML SHA-256 is `ec4a16d2c3fd2ea85e6e2947c88acb97b9eedff82e5c6dfdaf73401487b167e9`; the final readback SHA-256 is `7f2a08680c7a42a8cc0bde607e7c2a727570b556b0d49de8d94fa5021990085d`. Every final native input below matches the current worktree. The earlier five-file pass remains [supplemental evidence](../../../../../docs/evidence/woodland-density-20261206/native/woodland-density.xml). The preliminary four-file run and historical dirty-primary editor XML are not used as final evidence.

The [native pre-run manifest](../../../../../docs/evidence/woodland-density-20261206/native-full-source-before.json) records 2,942 tracked files and has SHA-256 `99718137e66ae4328db8cae82b7cff061dfe3c43ee6101db0c6a624b18cab571`. All five modified C# inputs stayed identical during this execution. Unity changed `ProjectSettings/ProjectSettings.asset` during the run, from SHA-256 `364c846a222c3abadadcd8db14315970ce7d16173673b5c5cb0eb7b125b5bbf1` to `60f4f41e117d4ecfeda714eaef83ddac381f1b63cf27621b316d1f376aa0e6ed`. The captured delta has the same line count and only three fields: whitespace serialization of empty `ps4NPTitleSecret` and `metroCertificatePassword`, plus generated empty-to-nonempty `ps4Passcode`. The generated value is omitted from public evidence. All other tracked file identities stayed unchanged. The original settings were restored afterward, and the final readback reports all tracked files again match the pre-run manifest. Byte-identical ProjectSettings throughout the execution is not claimed.

This native evidence establishes actual production fallback projection and fresh-runtime restore for both population generations. Private art is absent in this isolated public-source project, and the XML contains a corresponding missing-character-outfit diagnostic. The result does not establish private-art quality, performance or behavior of the recovered dirty primary editor runtime.

## Final native product source identity

| File | SHA-256 |
| --- | --- |
| `Assets/Scripts/Core/WoodlandLayout.cs` | `db29a2a84a76ec9e18d9ef4fc73d44bfb9c5989f6cdbf560f9d85d98dd21a2c3` |
| `Assets/Scripts/Core/WoodlandState.cs` | `b84d57f5fb20bf23d54554f2daba54cddd630999273c92349ae8e2d533bbddc2` |
| `Assets/Scripts/Core/LootItem.cs` | `89ccd34965d8e5b5a644a9bd1981664ab36334f31b9084d57a086ab865aeee14` |
| `Assets/Scripts/Core/SupplyDrops.cs` | `47daa69584aff6375a1e8e391d80a882fc3ddf5f01c0aaa52147ccced73ca432` |
| `Assets/Tests/PlayMode/WoodlandRuntimeTests.cs` | `34b7f8fc0e27952f9d0d5f0e17afaaa6a87e5969c01bf2706effb00a8769246a` |

## Limits and handoff

The Director council consultation was attempted upstream but returned `BLOCKED/ASHEN_REVISION_MISMATCH`; no advice or successful live council execution is claimed. Current source contracts and executed checks guide this implementation. Root owns native execution, final public evidence, the one concise Memory entry and subsequent publication. The recovered dirty primary editor, integrated main worktree and actual native test project are distinct source states. APK, physical device, private-art quality, store publication and release deployment are not established by these checks.

The final fourteen-file product/test inventory is in [implementation-product-manifest.json](../../../../../docs/evidence/woodland-density-20261206/implementation-product-manifest.json), SHA-256 `b77124095653ed11e6204ea0eb52fc93b65bad3cb6706b80d4be518c8e26d0d1`. All fourteen hashes were rechecked after the final assigned collector and native result. The public evidence directory also retains the independent capture, identical attack saves, probe sources and actual RED logs.

No commit, push, gate approval or task completion was performed by this implementation worker. The normal runtime `handoff-task` operation is responsible for publishing the delivery report and requesting `awaiting_review`; independent PM/integration/QC review remains separate.
