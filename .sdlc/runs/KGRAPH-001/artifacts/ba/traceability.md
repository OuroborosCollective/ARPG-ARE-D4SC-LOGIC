---
run_id: "KGRAPH-001"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# Traceability matrix

Contract references point to facts.yaml revision 1 and this package. Implementation and QC remain future evidence owners; the listed acceptance checks are required work, not reported results. Discovery identifies an existing uncommitted candidate on base 27a506c0f0fe7eefc45f375d342cbed407e4305f. MOB-001 is the configured mobile_implementation task for the generic application at repository root; the stage name establishes no Android or Unity execution. Its candidate paths are Tests/CoreVerification/CausalKnowledgeGraphTests.cs, Tests/CoreVerification/CausalRegressionTests.cs, Tools/Director/KnowledgeGraph/CampReplay.cs, Tools/Director/KnowledgeGraph/Program.cs, Tools/Director/KnowledgeGraph/ObservedCampGraph.cs and Tools/Director/KnowledgeGraph/verify.py. These locations come from discovery and require forward MOB/QC validation. Root performance measurements are later integration evidence, with no numerical budget invented by BA.

| REQ ID | Acceptance criteria | Claim IDs | Contract | Implementation | Test cases | Defects |
| --- | --- | --- | --- | --- | --- | --- |
| REQ-001 | AC-001 | CLAIM-001 | facts.yaml FACT-001; BR-001; VAL-001; EDGE-001 | MOB-001 must provide candidate-path and revision mapping. | Required: Read-only owner/state checks; QC must record actual results. | No defect disposition asserted by BA; independent QC required. |
| REQ-002 | AC-002 | CLAIM-002 | facts.yaml FACT-002; BR-002; VAL-002; EDGE-002 | MOB-001 must provide candidate-path and revision mapping. | Required: Four CLI operation checks; QC must record actual results. | No defect disposition asserted by BA; independent QC required. |
| REQ-003 | AC-003 | CLAIM-003 | facts.yaml FACT-003; BR-003; VAL-003; EDGE-003 | MOB-001 must provide candidate-path and revision mapping. | Required: Independent digest and real replay checks; QC must record actual results. | No defect disposition asserted by BA; independent QC required. |
| REQ-004 | AC-004 | CLAIM-004 | facts.yaml FACT-004; BR-004; VAL-004; EDGE-004 | MOB-001 must provide candidate-path and revision mapping. | Required: Revision/tamper/causality/source negatives; QC must record actual results. | No defect disposition asserted by BA; independent QC required. |
| REQ-005 | AC-005 | CLAIM-005 | facts.yaml FACT-005; BR-005; VAL-005; EDGE-005 | MOB-001 must provide candidate-path and revision mapping. | Required: Canonical bytes, digest and ID checks; QC must record actual results. | No defect disposition asserted by BA; independent QC required. |
| REQ-006 | AC-006 | CLAIM-006 | facts.yaml FACT-006; BR-006; VAL-006; EDGE-006 | MOB-001 must provide candidate-path and revision mapping. | Required: 100-ms tick regression; QC must record actual results. | No defect disposition asserted by BA; independent QC required. |
| REQ-007 | AC-007 | CLAIM-007 | facts.yaml FACT-007; BR-007; VAL-007; EDGE-007 | MOB-001 must provide candidate-path and revision mapping. | Required: Evidence-boundary and UNVERIFIED checks; QC must record actual results. | No defect disposition asserted by BA; independent QC required. |
| REQ-008 | AC-008 | CLAIM-008 | facts.yaml FACT-008; BR-008; VAL-008; EDGE-008 | MOB-001 must provide candidate-path and revision mapping. | Required: Chronology and review-package inspection; QC must record actual results. | No defect disposition asserted by BA; independent QC required. |

## Assumptions

- ASM-001: The optional Unity diagnostic UI is outside the chosen CLI completion, as recorded in assumptions.md and scope.md. Impact if scope changes: revisit REQ-007 and REQ-008 with PM and Owner; no native display proof is assumed.

## Open questions for Product Owner

None for the approved scope facts. Final implementation acceptance remains a later Owner decision, not an unresolved feature requirement.

## Required output paths

- `artifacts/ba/user-stories.md`
- `artifacts/ba/acceptance-criteria.md`
- `artifacts/ba/business-rules.md`
- `artifacts/ba/validation-rules.md`
- `artifacts/ba/edge-cases.md`
- `artifacts/ba/traceability.md`
- `artifacts/ba/semantic-claims.yaml`

## Transition request

- BA-001 `running -> awaiting_review`; PM review required. BA does not approve or complete this task.
