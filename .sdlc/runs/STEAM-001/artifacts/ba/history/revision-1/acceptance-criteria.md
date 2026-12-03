---
run_id: "STEAM-001"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# Acceptance criteria

All criteria below require future verification against identified source and candidate bytes. No result is asserted here.

## AC-001

requirement_id: REQ-001
claim_ids: [CLAIM-001, CLAIM-005, CLAIM-006]

Given an identified source revision, the pinned Unity project, required Windows build module and established art prerequisites
When the real Windows x64 build runs with the recorded backend and project scene configuration
Then native compilation and the build report show success, the expected player files and existing gameplay scenes are produced, and build failure or missing prerequisites cannot be reported as a successful candidate

evidence_expected: Revision-bound Unity version, build invocation, package-lock identity, native log, successful build report and produced-file inventory; no fixture substitutes for the build.

## AC-002

requirement_id: REQ-001
claim_ids: [CLAIM-001, CLAIM-005, CLAIM-006]

Given the independently verified Windows candidate from AC-001
When that candidate is launched on Windows and the existing gameplay, movement, combat and menu controls are exercised
Then the player reaches the intended gameplay scenes and responds according to the existing input contracts, with any crash, blocked action or behavior difference recorded

evidence_expected: Windows environment, candidate digest and source revision, player log, performed smoke steps and observed outcomes; Unity Editor or Linux execution alone cannot satisfy this criterion.

## AC-003

requirement_id: REQ-002
claim_ids: [CLAIM-005]

Given an actual candidate directory, its build report, package-lock identity and source revision
When the candidate is sealed and independently verified before packaging or upload
Then the verifier checks the complete file set and actual bytes against the seal and provenance, and refuses missing, changed, added, ambiguous or out-of-root content and mismatched source, lock or report identity

evidence_expected: Real candidate inventory and digests, seal, independent verification output and revision-bound negative checks for altered bytes, missing or additional files, unsafe paths and provenance mismatch; synthetic cases are labeled test fixtures.

## AC-004

requirement_id: REQ-003
claim_ids: [CLAIM-002, CLAIM-003, CLAIM-005]

Given the requested UnityBuildUploader source is identified in the integration and a candidate passes independent verification
When the operator explicitly uploads to the configured Steam Playtest app and Windows depot using authorized external credentials and SDK state
Then only the verified candidate is supplied to that destination, the upload result is recorded as transport evidence, and no branch activation is inferred or performed as an upload side effect

evidence_expected: Integration source and package-lock provenance, native compatibility check, candidate digest, effective app/depot configuration and genuine upload result with secrets removed; transport success alone does not establish Steam availability.

## AC-005

requirement_id: REQ-003
claim_ids: [CLAIM-002, CLAIM-003, CLAIM-005]

Given missing or invalid app/depot configuration, credentials or SDK prerequisites, a failed candidate verification, or a failed upload
When the upload path is requested
Then the failure is explicit, invalid prerequisites prevent upload, no success or activation is claimed, and credentials and SDK state remain outside tracked source and distributable content

evidence_expected: Revision-bound invalid-configuration and candidate-rejection checks, failure reporting and tracked-file/player-content inspection; test doubles cannot establish authenticated Steam transport.

## AC-006

requirement_id: REQ-004
claim_ids: [CLAIM-002, CLAIM-004, CLAIM-005]

Given an operator preparing the Windows Steam Playtest
When the setup instructions are reviewed against the intended delivery process
Then they cover the Playtest app, Windows depot, Windows executable launch options, build-account permissions, external credentials and SDK, verified upload, explicit branch activation and tester access, with required values supplied as configuration rather than invented account details

evidence_expected: Reviewable setup document and configuration examples; account-specific evidence is retained only in the authorized private delivery surface.

## AC-007

requirement_id: REQ-004
claim_ids: [CLAIM-002, CLAIM-004, CLAIM-005]

Given an uploaded candidate and a separately recorded branch-activation step
When authenticated Steam readback and a tester installation and launch are performed
Then the intended app, Windows depot, BuildID and branch are bound to candidate provenance and the tester launches that installed build; absent, ambiguous or mismatched bindings leave Steam availability unverified

evidence_expected: Authentic app/depot/BuildID/branch readback, provenance reconciliation, tester installation identity, launch log and observed outcome; HTTP success, captured response files or an upload exit code alone are insufficient.

## AC-008

requirement_id: REQ-005
claim_ids: [CLAIM-005, CLAIM-006]

Given the Windows and Steam integration applied to the existing Unity project
When the configured Core, portable and Director regressions and applicable native integration checks execute against the identified revision
Then the existing gameplay, deterministic 100-ms simulation, Core/presentation boundary and persistence contracts remain intact, with native failures, unavailable tools and skipped checks preserved as such

evidence_expected: Fresh configured-command evidence, real Core execution, relevant native integration results and revision-bound source review; previous-revision results or a static check cannot replace execution at the affected boundary.

## AC-009

requirement_id: REQ-005
claim_ids: [CLAIM-005, CLAIM-006]

Given source checks, candidate verification, native build, Windows smoke, CI, upload and Steam evidence have different execution states
When the delivery and regression results are reviewed
Then each result identifies its actual revision, artifact and evidence boundary, missing evidence remains unverified, and pre-existing code or historical results are not attributed to a later task dispatch

evidence_expected: Traceable delivery report separating actual results, fixtures, skipped checks and blockers; no reconstructed command evidence or claims that this requirements run produced earlier code.
