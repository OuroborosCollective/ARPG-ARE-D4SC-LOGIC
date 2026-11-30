---
run_id: "KGRAPH-001"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# Acceptance criteria

These are required observations for later implementation/QC execution, not BA test results.

## AC-001

requirement_id: REQ-001
claim_ids: [CLAIM-001]

Given the existing graph inputs and canonical simulation, save, memory, quest and controller owners
When the CLI inspects nodes and edges
Then inspection preserves those owners and does not mutate authoritative gameplay or persistent state

evidence_expected: Real read-only query checks and unchanged state/save readbacks; review of affected source paths for owner preservation.

## AC-002

requirement_id: REQ-002
claim_ids: [CLAIM-002]

Given a valid graph and the existing node identifiers
When dependents, export, unverified and why are invoked
Then each operation is available and returns the existing graph relationships or evidence gaps relevant to that operation, including the demonstrated donation-to-NPC-knowledge, dialogue and quest paths in the existing Camp replay

evidence_expected: Actual CLI invocation and output for every listed operation, with independently known graph relationships and unverified entries.

## AC-003

requirement_id: REQ-003
claim_ids: [CLAIM-003]

Given a receipt whose digest is provided independently and whose binary revision is available
When an observed query is requested
Then the digest is checked and the same real managed replay is independently rerun against that binary revision before the observed result is accepted; a matching attacker-supplied digest alone cannot establish proof

evidence_expected: Real Observe/Verify replay execution and successful query with the independent receipt pin; negative checks for missing or incorrect pin and receipt/replay mismatch.

## AC-004

requirement_id: REQ-004
claim_ids: [CLAIM-004]

Given a foreign revision, modified receipt, invalid causal relation or missing required source
When evidence is verified or queried as observed
Then verification fails closed and the invalid evidence is not returned as a verified causal result

evidence_expected: Actual rejection results for foreign revision, receipt tampering, future-event causality, orphan graph and missing-source cases; include a forged receipt with its recomputed digest to exercise independent replay verification.

## AC-005

requirement_id: REQ-005
claim_ids: [CLAIM-005]

Given equivalent validated graph content with existing IDs
When graph construction and the same query or export are repeated, including different input enumeration orders
Then canonical sorted output bytes and digests are identical and existing identifiers are preserved

evidence_expected: Byte-for-byte output comparison, digest comparison and ID checks across repeated and reordered inputs.

## AC-006

requirement_id: REQ-006
claim_ids: [CLAIM-006]

Given the existing deterministic simulation
When inspector/replay paths and existing regression scenarios execute
Then the authoritative simulation continues to use exactly 100 milliseconds per tick

evidence_expected: Actual managed-core regression and tick-invariant assertion; source review of the unchanged authoritative timing boundary.

## AC-007

requirement_id: REQ-007
claim_ids: [CLAIM-007]

Given source-index data, managed-replay evidence and controller/Unity links without execution proof
When graph output and the delivery report describe those links
Then SOURCE_ONLY and MANAGED_CORE_REPLAY evidence remain distinguishable; unsupported controller causation and actual Unity display remain explicitly UNVERIFIED, and a build-declared revision is not promoted to exact clean CI source provenance

evidence_expected: Inspect real source-only and observed CLI outputs plus unverified-query results; confirm no controller, Unity, APK or device claim is inferred from managed tests.

## AC-008

requirement_id: REQ-008
claim_ids: [CLAIM-008]

Given an existing uncommitted candidate whose original implementation and direct RED/GREEN runs precede this run
When MOB/INT prepares the forward integration and handoff evidence package for subsequent QC and Owner review
Then that pre-QC package identifies candidate revision/provenance, actual tests and scoped measurements, remaining limits and the chronology of old versus newly collected evidence; final acceptance, merge and issue closure remain undecided

evidence_expected: MOB/INT handoff package available before QC, with actual Collector records, explicit original-evidence chronology, source/revision binding, scoped CPU/memory measurements and pending Owner state. These measurements are integration evidence, not a new numerical performance budget. PM-004 subsequently assembles the final report from QC results; this criterion does not depend on that later final report.
