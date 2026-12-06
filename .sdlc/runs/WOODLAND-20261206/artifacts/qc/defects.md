---
run_id: "WOODLAND-20261206"
task_id: "QC-001"
producer: qc
status: draft
revision: 2
---

# Defects

No unresolved product defect was found in the integrated first pass. The two observed pre-handoff candidate defects below have retained failure evidence and passed independent retest. They are not reported as failures of the final code.

## DEF-001

severity: major
priority: high
affected_requirements: [REQ-006]
affected_acceptance_criteria: [AC-009, AC-010]
target: mobile/Core legacy pending supply
owner_role: frontend
status: resolved
retest_result: passed

Reproduction: add a canonical guaranteed source-216 supply to the preserved active legacy-16 checkpoint, save and load. Unchanged main rejected it; first density candidate accepted it despite no such current creature. Expected: reject nonexistent current-map sources while accepting valid bags. Direct retained evidence: `supply-probe-{baseline,candidate}.log`, byte-identical `supply-forgery-{baseline,candidate}-save.txt` (SHA-256 `18c75f2ff23fa29d86982fd903843e5935c682cbac0f1ddad0291a12d097dc44`) and `woodland-density-supply-red.log`, all under `docs/evidence/woodland-density-20261206/`.

Independent retest: `EVD-59a269d57c76cd7e/stdout.txt` passes `PendingSupplyMustBelongToCurrentPopulation` for IDs 216–224, wrong seed, future tick, living source and wrong family, plus legitimate legacy and appended bags. Inspected implementation validates canonical context against the active dead roster after parsing.

## DEF-002

severity: major
priority: high
affected_requirements: [REQ-006]
affected_acceptance_criteria: [AC-009, AC-010]
target: mobile/Core legacy guaranteed inventory
owner_role: frontend
status: resolved
retest_result: passed

Reproduction: place a guaranteed source-216 item in ordinary inventory of the legacy-16 checkpoint without granting pauldron equipment. Unchanged main rejected the save; first density candidate accepted it. Expected: reject impossible guaranteed appended receipts while preserving legitimate historical and other-area equipment. Direct retained evidence: `inventory-probe-{baseline,candidate}.log`, their byte-identical `guaranteed-inventory.txt` saves (SHA-256 `ff98a29eebd4fe44ec25ba94a31cfe1c7dd11dcc3ccb4ae014be74fce3a16ee3`) and `woodland-density-inventory-red.log`.

Independent retest: `EVD-59a269d57c76cd7e/stdout.txt` passes rejection for 216–223 with same/different seeds; valid crypt 2, Aschbeter 90, final-crypt 42/130 and old generic receipts pass. Actual acquired appended equipment survives the next seed change. No QC code repair was made.

## BLK-QC-001

severity: blocker
priority: high
affected_requirements: [REQ-007]
affected_acceptance_criteria: [AC-012]
target: delivery evidence
owner_role: pm
status: open
retest_result: not_tested

The actual published PR revision and independent source-equivalence readback are pending. Root/PM owns publication; QC must compare the actual published source before closing the criterion. This is a required delivery prerequisite, not a product-code defect or a request to change the approved criterion. Review recommendation remains `changes_requested`.
