---
run_id: "WOODLAND-20261206"
task_id: "QC-001"
producer: qc
status: draft
revision: 2
---

# Requirement coverage

| REQ ID | AC IDs | TC IDs | Target | Result | Defects | Evidence |
| --- | --- | --- | --- | --- | --- | --- |
| REQ-001 | AC-001 | TC-001 | mobile/Core | passed | None open | EVD-59a269d57c76cd7e; TC detail |
| REQ-002 | AC-002 | TC-002 | mobile/Core | passed | None open | EVD-59a269d57c76cd7e; TC detail |
| REQ-003 | AC-003 | TC-003 | mobile/Core | passed | None open | EVD-59a269d57c76cd7e; TC detail |
| REQ-003 | AC-004 | TC-004 | mobile/Core | passed | None open | EVD-59a269d57c76cd7e; TC detail |
| REQ-004 | AC-005 | TC-005 | mobile/Core | passed | None open | EVD-59a269d57c76cd7e; TC detail |
| REQ-004 | AC-006 | TC-006 | mobile/Core | passed | None open | EVD-59a269d57c76cd7e; TC detail |
| REQ-005 | AC-007 | TC-007 | mobile/Core | passed | None open | EVD-59a269d57c76cd7e; TC detail |
| REQ-006 | AC-008 | TC-008 | mobile/Core | passed | None open | EVD-59a269d57c76cd7e; TC detail |
| REQ-006 | AC-009 | TC-009 | mobile/Core | passed | DEF-001/DEF-002 resolved | EVD-59a269d57c76cd7e; TC detail |
| REQ-007 | AC-010 | TC-010 | mobile/Core | passed | None open | Three QC collector records; original RED/source review |
| REQ-007 | AC-011 | TC-011 | mobile/Unity | passed | None open | NATIVE-FINAL; exact XML and source/configuration review |
| REQ-007 | AC-012 | TC-012 | delivery evidence | blocked | BLK-QC-001 open | Actual published revision/readback pending |

Eleven criteria passed; one required criterion blocked. REQ-001 through REQ-006 have complete coverage. REQ-007 remains incomplete until AC-012 closes. Full evidence paths, source identities and limitations are in `execution-results.md`; case-level procedures and results are in `test-cases.md`. No acceptance criterion is omitted or relaxed.
