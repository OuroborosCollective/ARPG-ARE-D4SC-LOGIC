---
run_id: BACKLOG-001
task_id: BA-001
producer: ba
status: draft
revision: 2
---

# Edge cases

| Edge ID | Related REQ | Scenario | Expected behavior | Risk | Claim IDs |
| --- | --- | --- | --- | --- | --- |
| EDGE-062 | REQ-062 | Asset temporarily absent | Retain previously confirmed placement without distributing unknown assets. | False-positive acceptance of #62 | CLAIM-062 |
| EDGE-064 | REQ-064 | Selected suites only | Report selected duration separately and retain full-suite timing requirement. | False-positive acceptance of #64 | CLAIM-064 |
| EDGE-066 | REQ-066 | Blocked or undersized corridor | Reject bake when actor footprint cannot reach a required anchor. | False-positive acceptance of #66 | CLAIM-066 |
| EDGE-069 | REQ-069 | Return after completing a story branch | Keep unlocked destinations and previous village outcomes. | False-positive acceptance of #69 | CLAIM-069 |
| EDGE-070 | REQ-070 | Early shortcut use | Keep exit locked until its documented prerequisite. | False-positive acceptance of #70 | CLAIM-070 |
| EDGE-071 | REQ-071 | Save inside a deep level | Restore the actual depth and permanent decisions. | False-positive acceptance of #71 | CLAIM-071 |
| EDGE-072 | REQ-072 | Reload after cub decision | Keep outcome and prevent repeated one-time rewards. | False-positive acceptance of #72 | CLAIM-072 |
| EDGE-073 | REQ-073 | Retained world after leaving the journey | Project the retained region instead of an active cave floor. | False-positive acceptance of #73 | CLAIM-073 |
| EDGE-077 | REQ-077 | Unapproved additional lore | Use existing decision and request direction for consequential new lore. | False-positive acceptance of #77 | CLAIM-077 |
| EDGE-099 | REQ-099 | Another NPC lacks the event | Keep knowledge and reactions private to admitted acquisitions. | False-positive acceptance of #99 | CLAIM-099 |
| EDGE-155 | REQ-155 | Refuted report plus independent evidence | Keep independent evidence and reject propagation of unacquired claims. | False-positive acceptance of #155 | CLAIM-155 |
| EDGE-111 | REQ-111 | Broken source or orphan reference | Reject the edge or expose its unverified status. | False-positive acceptance of #111 | CLAIM-111 |
| EDGE-100 | REQ-100 | Unapproved or protected placement | Preserve core geometry, anchors and author-owned changes. | False-positive acceptance of #100 | CLAIM-100 |
| EDGE-132 | REQ-132 | Edited file or unverified external source | Flag provenance conflict and preserve old approved state. | False-positive acceptance of #132 | CLAIM-132 |
| EDGE-127 | REQ-127 | Insufficient stamina or interrupted chain | Reject inadmissible action and preserve canonical state. | False-positive acceptance of #127 | CLAIM-127 |
| EDGE-048 | REQ-048 | Unmeasured frame rate | Record the unmeasured target separately from editor measurements. | False-positive acceptance of #48 | CLAIM-048 |
| EDGE-094 | REQ-094 | Missing pinned image or revision mismatch | Return a blocked result with no production success claim. | False-positive acceptance of #94 | CLAIM-094 |
| EDGE-060 | REQ-060 | One open child | Keep the parent epic open. | False-positive acceptance of #60 | CLAIM-060 |

## Owner decision and current scope — 2026-11-29

`REQ-064` / `CLAIM-064` is `out_of_scope` following the owner cancellation. GitHub was independently read as `closed/not_planned` at `2026-11-29T17:49:03Z`. The original #64 rows above are retained as history; they no longer require further execution and do not become passed evidence. Other issue requirements remain independently subject to their existing acceptance contracts.
