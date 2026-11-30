---
run_id: "KGRAPH-001"
task_id: "QC-001"
producer: qc
status: draft
revision: 1
---

# Defects

No reproducible product defect was observed in this independent pass. No DEF identifier is invented for an absent defect. Counts: blocker0, critical0, major0, minor0. No repair or retest cycle occurred; no product edit was made by QC.

Direct evidence: `execution-results.md`, `requirement-coverage.md`, the four QC native collectors, `direct-inspector/execution-receipt.json` and `source-and-handoff-review.json`.

Known boundaries are not concealed defects: BUILD_DECLARED is not a signature or clean-CI proof; managed replay does not execute Unity; incoming performance observations describe the earlier dirty candidate and controlled fixture; final-head remote CI/readback and Owner acceptance remain pending. A later concrete failure must be routed through the native repair workflow and independently retested.
