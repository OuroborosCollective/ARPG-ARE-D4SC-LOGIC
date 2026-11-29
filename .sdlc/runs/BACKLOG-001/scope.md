---
run_id: BACKLOG-001
task_id: PM-001
producer: pm
status: draft
revision: 2
---

# Integration scope

Deliver one reviewable Ashen Crypt PR for the 18 issues inventoried against main at 32b771b32049aa4f63ab8384a88f800a13bbb1a6. The delivery contract and dependency order for every issue are recorded in [the issue matrix](../../../tasks/plan.md). Preserve open acceptance criteria through independent validation and review.

WorldForge and the editor own authoring inputs. The 100-ms AreArpg.Core simulation owns gameplay, saves, transitions and replay. Unity projects these results. The existing read-only Neuro Director advises on the change. The mobile application is the affected project. Broker deployment and live editor revision changes are separate operations.

The final release decision belongs to the owner. The request to start work and open a PR establishes the delivery scope. It does not settle new lore, purchases, a broker redeployment, or approval of the resulting implementation.

## Owner scope correction and bounded continuation — 2026-11-29

The owner cancelled further work on issue #64 and explicitly requested closure. The independently read GitHub state is `closed` with `state_reason: not_planned`, closed at `2026-11-29T17:49:03Z`. `FACT-064` and `CLAIM-064` are now `out_of_scope`; the original issue ID, historical requirements and evidence remain preserved. No controlled speed improvement or successful completion of the former timing requirement is claimed. The original intake contained 18 issues; this decision removes #64 from active work without completing the remaining issue contracts or this run.

Continue only two bounded capabilities under `REQ-127`: `combat_stats_projection` corrects the values/skills presentation to the existing active guard and Wundschluss rules; `existing_primary_combo_projection` extends the existing R1 chain to actually available HCAP weapon families without a shield. Preserve the established sword/greataxe IK and `HeavyFallback`, the 100-ms Core, action/resource ownership, legacy behavior and the existing health/enemy save contract. Reuse the current project, runtime and private clips. This is a partial implementation step, not full acceptance of #127, the mobile task or the 18-issue backlog.
