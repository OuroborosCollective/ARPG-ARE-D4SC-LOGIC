---
run_id: ASHEN-103
task_id: BA-001
producer: ba
status: reviewed
revision: 1
---

# Edge cases

- Loading a save created before the Mansion route existed.
- Saving while entering, inside, after combat, or immediately before returning.
- Re-entering after all persistent enemies are defeated.
- Entering with a companion and returning with the companion alive, downed, or absent.
- Reloading after collecting resources near the route to ensure no duplicate grants.
- Missing optional decoration versus missing required traversal geometry.
- Low-detail mobile presentation that preserves collision and gameplay silhouettes.
- A navmesh gap hidden by visually continuous floor geometry.
- A dynamic loader reference not discoverable by GUID text search.
- A fixed dungeon seed unrelated to the Mansion being perturbed by new scene ordering.
