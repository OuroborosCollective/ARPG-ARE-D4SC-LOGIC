# Ashen Crypt integration for 29 November 2026

GitHub returned 18 open issues and zero open pull requests on base `32b771b32049aa4f63ab8384a88f800a13bbb1a6`. The issue texts and their comments are the acceptance contracts. This change uses one branch. Closing an epic requires its child outcomes, including evidence held outside Git.

| Issue | Delivery and acceptance check |
| --- | --- |
| #62 | Classify private prefabs with the existing intake evaluator. Exercise rejected characters, effects and equipment, incremental import, explicit approval, missing-private-content preservation and the real private library in EditMode. |
| #64 | Move equivalent rule assertions to the Core executable. Preserve client presentation cases. Run comparable full Unity PlayMode suites and record XML case counts and durations. |
| #66 | Bake from WorldForge. Flood-fill actual passable corridors at the player radius, check portals/story anchors and collect size, checksum and native editor cost for the 256 m pilot. |
| #69 | Derive unlocked destinations from saved progression on a return to Aschengrenze. Exercise village supplies, Mara, Ilyan, and save/readback at crossings. |
| #70 | Revisit road clues, hunter encounter, mill decision and the shortcut on all branches. Load historical road/mill checkpoints. |
| #71 | Load old store and crypt checkpoints, retain seal choices, dungeon depth, Rattler and return. |
| #72 | Verify the mill/forest/customs crossings in both directions and persistent bear decision through historical checkpoints. |
| #73 | Publish canonical route, cave and depth through the region projection. Walk in/out and load historical journey and cave saves. |
| #77 | Reuse the owner's Nordwechsel/Glutklamm decision, verify accessible chapter transition, boss, checkpoint and Fadenwerk content. |
| #99 | Trace one real choice through acquisition, NPC reaction, chronicle and save/reload. Execute native chronicle navigation without modifying progression. |
| #155 | Exercise direct and reported knowledge, correction with independent evidence, forgotten facts, divergent knowledge and two real instances over 10,000 ticks with two restores. |
| #111 | Expose causal parent and reporter provenance, stable graph traversal, input revisions and unknown dependencies. Check real saves, graph queries and lack of simulation effects. |
| #100 | Use the existing Bau-Modus preview for a common regional layout and three passive state variants. Validate protected anchors, actual variants, browser/Unity preview, save and replay. |
| #132 | Inspect the existing asset canvas and dispatcher. Bind manifest, rendered result, inputs, approvals and visual comparison to actual jobs. Check real editor/browser playback and private asset provenance. |
| #127 | Check accepted combat inputs against resource costs and the existing weapon profile, replay and save rules. Exercise the authored greatsword sequence. All weapon profiles, opponent/boss matrix, Unity controls and Android artifact remain acceptance criteria. |
| #48 | Inspect appearance, HUD, moves, sound, loot and performance along the actual prologue–village–mill route. Measure representative scenes and retain signed ARM64 artifact plus quality comparison. |
| #94 | Bind Director snapshot to independent revision and catalog bytes. Exercise ordinary broker reads, compare live revisions, validate named advisor/consult and service-user readback. A local advisor or registry listing alone cannot close the live contract. |
| #60 | Reconcile each child against the evidence above. Keep epic closure dependent on all outstanding children and their explicit owner decisions. |

The declared open prerequisites include #62 → #66 → #69 → #70/#71/#72/#73, #66 and #71 → #77, and #69 → #99. Wolfram Language verified that the declared graph with epic rollup has 18 vertices and is acyclic. This computation checks scheduling only. Region, memory, combat, editor, and advisor work retain their existing data owners. Simulation advances in 100 ms ticks.

Verification uses CoreVerification, WorldForge, ArtForge, Fadenwerk, Python preflights, advisory regressions and Unity 6000.6.8f1. Use the game repository for public source and the private Evidenz-Logbuch for Word reconciliation. Keep unverified acceptance criteria visible in the PR.

For #70 the measured compatibility boundary and the migration sequence are documented in [Road and mill traversal](../docs/evidence/regions-20261129/road-mill-extension.md). Replacing the old collision area directly rejects 31 previously legal road samples and 29 mill samples.

The owner clarified the #127 persistence requirement after the initial review. Restore the player's health and the encounter opponents, including their health and defeat state. Restart the transient attack state at idle. Keep the existing one-time damage, loot and healing guarantees and verify the continuation through the normal Unity checkpoint path.

## Owner scope correction — 2026-11-29

The owner cancelled further work on issue #64 and explicitly requested closure. The independently read GitHub state is `closed` with `state_reason: not_planned`, closed at `2026-11-29T17:49:03Z`. `FACT-064` and `CLAIM-064` are now `out_of_scope`; the original issue ID, historical requirements and evidence remain preserved. No controlled speed improvement or successful completion of the former timing requirement is claimed. The original intake contained 18 issues; this decision removes #64 from active work without completing the remaining issue contracts or this run.

Continue only two bounded capabilities under `REQ-127`: `combat_stats_projection` corrects the values/skills presentation to the existing active guard and Wundschluss rules; `existing_primary_combo_projection` extends the existing R1 chain to actually available HCAP weapon families without a shield. Preserve the established sword/greataxe IK and `HeavyFallback`, the 100-ms Core, action/resource ownership, legacy behavior and the existing health/enemy save contract. Reuse the current project, runtime and private clips. This is a partial implementation step, not full acceptance of #127, the mobile task or the 18-issue backlog.
