---
run_id: BACKLOG-001
task_id: PM-001
producer: pm
status: draft
revision: 3
---

# Integration scope

Deliver one reviewable Ashen Crypt PR for the 18 issues inventoried against main at 32b771b32049aa4f63ab8384a88f800a13bbb1a6. The delivery contract and dependency order for every issue are recorded in [the issue matrix](../../../tasks/plan.md). Preserve open acceptance criteria through independent validation and review.

WorldForge and the editor own authoring inputs. The 100-ms AreArpg.Core simulation owns gameplay, saves, transitions and replay. Unity projects these results. The existing read-only Neuro Director advises on the change. The mobile application is the affected project. Broker deployment and live editor revision changes are separate operations.

The final release decision belongs to the owner. The request to start work and open a PR establishes the delivery scope. It does not settle new lore, purchases, a broker redeployment, or approval of the resulting implementation.

## Owner scope correction and bounded continuation — 2026-11-29

The owner cancelled further work on issue #64 and explicitly requested closure. The independently read GitHub state is `closed` with `state_reason: not_planned`, closed at `2026-11-29T17:49:03Z`. `FACT-064` and `CLAIM-064` are now `out_of_scope`; the original issue ID, historical requirements and evidence remain preserved. No controlled speed improvement or successful completion of the former timing requirement is claimed. The original intake contained 18 issues; this decision removes #64 from active work without completing the remaining issue contracts or this run.

Continue only two bounded capabilities under `REQ-127`: `combat_stats_projection` corrects the values/skills presentation to the existing active guard and Wundschluss rules; `existing_primary_combo_projection` extends the existing R1 chain to actually available HCAP weapon families without a shield. Preserve the established sword/greataxe IK and `HeavyFallback`, the 100-ms Core, action/resource ownership, legacy behavior and the existing health/enemy save contract. Reuse the current project, runtime and private clips. This is a partial implementation step, not full acceptance of #127, the mobile task or the 18-issue backlog.

## Reviewed facing continuation — 2026-11-29

The owner requested the next verifiable Unity-6 development step with the existing Director and Neuro advisory review. The current implementation baseline is main `90873d0cbf2ca222c497b4767eb5c4a25de898c3`, including PRs #168 and #169. Their delivered scope remains preserved. This continuation covers only `REQ-127` / `accepted_action_facing_projection`: show the direction already owned by the active Core attack for its actual lifetime, including long heavy startup and Haste-shortened recovery, then release the projection when the Core action ends. Issue #127 sections 5.2 and 5.5 require Core-derived combat geometry and fixed attack direction; no new attack angle, hit cone, damage, resource, save or tick rule is decided here.

The suspected fault is the existing presentation timeout of 0.45 seconds ending before a 0.7-second heavy startup or a 0.6-second Ruin startup. Reproduce the mismatch through native Unity presentation before applying a repair. Preserve legacy behavior, existing animation ownership, the 100-ms Core and the current health/enemy save contract. Native regression must cover a long action after 0.45 seconds, its actual release, a shortened action, and legacy behavior. Managed Core and repository checks retain their own evidence boundary; they are not native presentation proof.

`MOB-001` remains the existing running task. The mobile, integration and QC gates remain pending. This is a bounded partial step under the existing issue contract; it neither closes issue #127 nor finalizes the backlog run. No merge, runtime deployment, new VPS workspace, provider purchase or final Product Owner decision is recorded by this continuation.
