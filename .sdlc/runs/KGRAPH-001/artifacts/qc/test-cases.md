---
run_id: "KGRAPH-001"
task_id: "QC-001"
producer: qc
status: draft
revision: 1
---

# Test cases

Case identifiers map approved requirements; hostile/volume fixtures are test inputs, never production evidence.

## TC-001

acceptance_criteria: [AC-001]
requirements: [REQ-001]
target: Canonical owners / read-only Core
preconditions: QC activated; product commit 73ae0ffdc714efae64f71e6aa23c930b785d2855; available isolated managed toolchain and canonical fixtures.
steps: Run real dual worlds for10000 ticks; inspect only one world every500 ticks; compare ticks, save/world, archive/policy state and cold loads. Inspect unchanged owners and fresh receipt.
expected_result: No authoritative mutation; same saves/worlds and100-ms timing.
result_status: passed
evidence: evidence/commands/EVD-026a2efdf6a47d03/evidence.json; artifacts/qc/direct-inspector/execution-receipt.json; artifacts/qc/source-and-handoff-review.json

## TC-002

acceptance_criteria: [AC-002]
requirements: [REQ-002]
target: Source and observed CLI
preconditions: QC activated; product commit 73ae0ffdc714efae64f71e6aa23c930b785d2855; available isolated managed toolchain and canonical fixtures.
steps: Execute export, dependents, why and unverified via fresh verify.py; assert donation paths to NPC knowledge, dialogue key and quest.
expected_result: All four operations return established relationships or explicit gaps.
result_status: passed
evidence: artifacts/qc/direct-inspector/verify.stdout.txt; artifacts/qc/direct-inspector/execution-receipt.json

## TC-003

acceptance_criteria: [AC-003]
requirements: [REQ-003]
target: Independent receipt verification
preconditions: QC activated; product commit 73ae0ffdc714efae64f71e6aa23c930b785d2855; available isolated managed toolchain and canonical fixtures.
steps: Run fresh Observe/Verify/inspect; try incorrect pin, missing pin and content mutations with correct recomputed pins.
expected_result: Correct receipt replays byte-identically; wrong/missing pins and forged receipts fail closed.
result_status: passed
evidence: artifacts/qc/direct-inspector/execution-receipt.json; artifacts/qc/direct-inspector/verify.stdout.txt; artifacts/qc/direct-inspector/missing-pin.stderr.txt

## TC-004

acceptance_criteria: [AC-004]
requirements: [REQ-004]
target: Invalid provenance / causality
preconditions: QC activated; product commit 73ae0ffdc714efae64f71e6aa23c930b785d2855; available isolated managed toolchain and canonical fixtures.
steps: Execute13 self-consistent hostile receipts, foreign CLI revision, malformed command and65537-byte input; run canonical archive adversarial regressions.
expected_result: No hostile receipt becomes a verified result; future/orphan/self/cycle/missing-source cases rejected.
result_status: passed
evidence: evidence/commands/EVD-026a2efdf6a47d03/evidence.json; artifacts/qc/direct-inspector/verify.stdout.txt; artifacts/qc/direct-inspector/execution-receipt.json

## TC-005

acceptance_criteria: [AC-005]
requirements: [REQ-005]
target: Canonical order / bytes / identifiers
preconditions: QC activated; product commit 73ae0ffdc714efae64f71e6aa23c930b785d2855; available isolated managed toolchain and canonical fixtures.
steps: Run reversed NPC creation and ordinal neighbor/path regression; repeat observed export; independently recompute graph and28 proof checksums.
expected_result: Equivalent inputs keep sorted bytes, existing IDs and digest identical.
result_status: passed
evidence: evidence/commands/EVD-026a2efdf6a47d03/evidence.json; artifacts/qc/direct-inspector/execution-receipt.json

## TC-006

acceptance_criteria: [AC-006]
requirements: [REQ-006]
target: 100-ms tick authority
preconditions: QC activated; product commit 73ae0ffdc714efae64f71e6aa23c930b785d2855; available isolated managed toolchain and canonical fixtures.
steps: Execute real twin-world regression with TickMs==100 assertions; review unchanged ArpgSimulation owner.
expected_result: Every inspected checkpoint preserves exactly100 ms and equivalent state.
result_status: passed
evidence: evidence/commands/EVD-026a2efdf6a47d03/evidence.json; artifacts/qc/source-and-handoff-review.json

## TC-007

acceptance_criteria: [AC-007]
requirements: [REQ-007]
target: Evidence classification / open boundaries
preconditions: QC activated; product commit 73ae0ffdc714efae64f71e6aa23c930b785d2855; available isolated managed toolchain and canonical fixtures.
steps: Inspect fresh SOURCE_ONLY export, observed export and unverified tests; review current acceptance document and source references.
expected_result: Managed replay remains BUILD_DECLARED; controller influence and actual Unity display UNVERIFIED; no unsupported path crosses either.
result_status: passed
evidence: artifacts/qc/direct-inspector/execution-receipt.json; artifacts/qc/direct-inspector/source-export.stdout.txt; artifacts/qc/direct-inspector/verify.stdout.txt; artifacts/qc/source-and-handoff-review.json

## TC-008

acceptance_criteria: [AC-008]
requirements: [REQ-008]
target: Pre-QC MOB/INT package
preconditions: QC activated; product commit 73ae0ffdc714efae64f71e6aa23c930b785d2855; available isolated managed toolchain and canonical fixtures.
steps: Compare6 native handoff hashes with current committed bytes; inspect actual input/collector records, original-copy hashes, scoped measurements and pending Owner state.
expected_result: Reviewable pre-QC package preserves original chronology and limits; no automatic acceptance, merge or close.
result_status: passed
evidence: artifacts/qc/source-and-handoff-review.json; artifacts/qc/direct-inspector/execution-receipt.json; artifacts/integration/integration-report.md

## TC-009

acceptance_criteria: [AC-001]
requirements: [REQ-001]
target: Configured repository regression
preconditions: QC activated; product commit 73ae0ffdc714efae64f71e6aa23c930b785d2855; available isolated managed toolchain and canonical fixtures.
steps: Execute native Release build, Preflight and Director checks after QC activation.
expected_result: Build and existing configured suites pass without product edits.
result_status: passed
evidence: evidence/commands/EVD-4a2614ed97ba96d5/evidence.json; evidence/commands/EVD-45d6ead870878850/evidence.json; evidence/commands/EVD-ca9baaa2ea474524/evidence.json

## TC-010

acceptance_criteria: [AC-004]
requirements: [REQ-004]
target: Quota / static SCC boundaries
preconditions: QC activated; product commit 73ae0ffdc714efae64f71e6aa23c930b785d2855; available isolated managed toolchain and canonical fixtures.
steps: Execute exact20000-event/40000-acquisition and immediately-over-limit cases, plus existing SCC/self-loop/immutable Git tests.
expected_result: Inclusive limits accepted; oversized indexes refused without truncation; source SCC semantics preserved.
result_status: passed
evidence: evidence/commands/EVD-026a2efdf6a47d03/evidence.json; evidence/commands/EVD-ca9baaa2ea474524/evidence.json
