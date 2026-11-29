---
run_id: BACKLOG-001
task_id: BA-001
producer: ba
status: draft
revision: 2
---

# Acceptance criteria

The full issue body and its comments remain the acceptance contract. These criteria summarize its verification route.

## AC-062

requirement_id: REQ-062
claim_ids: [CLAIM-062]

Classify private prefabs with the existing intake evaluator. Exercise rejected characters, effects and equipment, incremental import, explicit approval, missing-private-content preservation and the real private library in EditMode.

evidence_expected: Native EditMode scans actual asset set, verifies protected items, accuracy and incremental changes.

## AC-064

requirement_id: REQ-064
claim_ids: [CLAIM-064]

Move equivalent rule assertions to the Core executable. Preserve client presentation cases. Run comparable full Unity PlayMode suites and record XML case counts and durations.

evidence_expected: List each migrated assertion and comparable complete PlayMode before/after XML.

## AC-066

requirement_id: REQ-066
claim_ids: [CLAIM-066]

Bake from WorldForge. Flood-fill actual passable corridors at the player radius, check portals/story anchors and collect size, checksum and native editor cost for the 256 m pilot.

evidence_expected: Actual exported integer map, stable hash, all author anchors reachable, editor frame and memory figures.

## AC-069

requirement_id: REQ-069
claim_ids: [CLAIM-069]

Derive unlocked destinations from saved progression on a return to Aschengrenze. Exercise village supplies, Mara, Ilyan, and save/readback at crossings.

evidence_expected: Visit unblocked areas and restore every crossing with village progress intact.

## AC-070

requirement_id: REQ-070
claim_ids: [CLAIM-070]

Revisit road clues, hunter encounter, mill decision and the shortcut on all branches. Load historical road/mill checkpoints.

evidence_expected: Exercise clues, encounter, all mill choices, shortcut and previous saves.

## AC-071

requirement_id: REQ-071
claim_ids: [CLAIM-071]

Load old store and crypt checkpoints, retain seal choices, dungeon depth, Rattler and return.

evidence_expected: Verify legacy store, seal branch, Rattler, cave depth and return readbacks.

## AC-072

requirement_id: REQ-072
claim_ids: [CLAIM-072]

Verify the mill/forest/customs crossings in both directions and persistent bear decision through historical checkpoints.

evidence_expected: Verify both directions, bear outcome and legacy save readback.

## AC-073

requirement_id: REQ-073
claim_ids: [CLAIM-073]

Publish canonical route, cave and depth through the region projection. Walk in/out and load historical journey and cave saves.

evidence_expected: Verify old route and cave saves, correct floor ID and bidirectional exit.

## AC-077

requirement_id: REQ-077
claim_ids: [CLAIM-077]

Reuse the owner's Nordwechsel/Glutklamm decision, verify accessible chapter transition, boss, checkpoint and Fadenwerk content.

evidence_expected: Confirm Nordwechsel selection, reachable entry, quest validator and persisted chapter checkpoint.

## AC-099

requirement_id: REQ-099
claim_ids: [CLAIM-099]

Trace one real choice through acquisition, NPC reaction, chronicle and save/reload. Execute native chronicle navigation without modifying progression.

evidence_expected: Prove choice, perception, conversation, later reaction, chronicle and saved consequence in order.

## AC-155

requirement_id: REQ-155
claim_ids: [CLAIM-155]

Exercise direct and reported knowledge, correction with independent evidence, forgotten facts, divergent knowledge and two real instances over 10,000 ticks with two restores.

evidence_expected: Replay 10,000 actual ticks in two instances with two restores; compare origins, relation, action and hash.

## AC-111

requirement_id: REQ-111
claim_ids: [CLAIM-111]

Expose causal parent and reporter provenance, stable graph traversal, input revisions and unknown dependencies. Check real saves, graph queries and lack of simulation effects.

evidence_expected: Causal DAG, static assembly SCCs, deterministic queries, quotas, provenance, and identical replay hashes.

## AC-100

requirement_id: REQ-100
claim_ids: [CLAIM-100]

Use the existing Bau-Modus preview for a common regional layout and three passive state variants. Validate protected anchors, actual variants, browser/Unity preview, save and replay.

evidence_expected: Native preview on pilot and second compatible region, protected anchors and replay.

## AC-132

requirement_id: REQ-132
claim_ids: [CLAIM-132]

Inspect the existing asset canvas and dispatcher. Bind manifest, rendered result, inputs, approvals and visual comparison to actual jobs. Check real editor/browser playback and private asset provenance.

evidence_expected: Check real source bytes, license, approved job, resulting artifact, editor/browser display and visual comparison.

## AC-127

requirement_id: REQ-127
claim_ids: [CLAIM-127]

Check accepted combat inputs against resource costs and the existing weapon profile, replay and save rules. Exercise the authored greatsword sequence. All weapon profiles, opponent/boss matrix, Unity controls and Android artifact remain acceptance criteria.

evidence_expected: Review all weapon/shield and enemy/boss profiles; verify mid-action save, input, motion, CI and Android package.

## AC-048

requirement_id: REQ-048
claim_ids: [CLAIM-048]

Inspect appearance, HUD, moves, sound, loot and performance along the actual prologue–village–mill route. Measure representative scenes and retain signed ARM64 artifact plus quality comparison.

evidence_expected: Representative frame times, HUD, authored visual and audio checks and signed ARM64 artifact.

## AC-094

requirement_id: REQ-094
claim_ids: [CLAIM-094]

Bind Director snapshot to independent revision and catalog bytes. Exercise ordinary broker reads, compare live revisions, validate named advisor/consult and service-user readback. A local advisor or registry listing alone cannot close the live contract.

evidence_expected: Ordinary authenticated discovery, narrow advisor and consult, SHA, origin, VM user, snapshot and issue digest.

## AC-060

requirement_id: REQ-060
claim_ids: [CLAIM-060]

Reconcile each child against the evidence above. Keep epic closure dependent on all outstanding children and their explicit owner decisions.

evidence_expected: Every dependent child has evidence and an accepted outcome.

## Owner decision and current scope — 2026-11-29

`REQ-064` / `CLAIM-064` is `out_of_scope` following the owner cancellation. GitHub was independently read as `closed/not_planned` at `2026-11-29T17:49:03Z`. The original #64 rows above are retained as history; they no longer require further execution and do not become passed evidence. Other issue requirements remain independently subject to their existing acceptance contracts.

For the current `REQ-127` increment, verify two separate capabilities: `combat_stats_projection` shows the existing active guard and Wundschluss semantics with legacy compatibility; `existing_primary_combo_projection` reuses actual available HCAP primary-attack sequences without a shield, preserving sword/greataxe IK and `HeavyFallback`. Existing native inputs, core action admission and resources remain authoritative. Passing these cases does not close the broader AC-127 weapon/enemy/boss, animation and Android contract.
