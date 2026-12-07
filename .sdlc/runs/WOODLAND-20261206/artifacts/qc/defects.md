---
run_id: "WOODLAND-20261206"
task_id: "QC-001"
producer: qc
status: reviewed
revision: 3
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
status: resolved
retest_result: passed

The initial snapshot correctly kept AC-012 blocked because no actual published PR revision/readback existed. After publication and explicit unfreeze, QC independently observed PR #245 head `c84ed98049c9e6374059fff9c27a70d81df79de6`, read its tree `e04f452b0118b9698ed74a6168ff585cbdaaa7ff`, compared all 163 changed blobs with the reviewed commit and all fourteen product/test SHA-256 values with the approved manifest/current files. Every identity matched. Direct GitHub PR metadata and immutable manifest fetch corroborated the source ref.

Retest evidence: PUB-INITIAL in `execution-results.md` and `docs/evidence/woodland-density-20261206/publication-readback-initial.json` (SHA-256 `0c1921c3d2c62f75f6acc631aac2e21c0920d4b99a0b1b666385de13a05d03d2`), verified 2026-12-06T12:09:09+00:00. No required coverage remains blocked. This closes an evidence dependency; it is not a product-code fix or a human acceptance decision.
