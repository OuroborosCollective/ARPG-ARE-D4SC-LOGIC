---
run_id: "STEAM-001"
task_id: "BA-001"
producer: ba
status: draft
revision: 2
---

# Acceptance criteria

These criteria are evidence obligations. This BA revision asserts no completed
build, packaging, Windows run, publication or regression result. Historical
AC-004 through AC-007 remain only in the revision-1 archive; their live Steam
obligations are deferred and are not silently reused for different checks.

## AC-001

requirement_id: REQ-001
claim_ids: [CLAIM-001, CLAIM-005, CLAIM-006]

Given an identified source revision, the pinned Unity project, the required Windows module/backend, declared private inputs and established art prerequisites
When the real Windows x64 build runs with the existing scene configuration
Then native compilation and the build report identify the actual successful player and scenes, or preserve the real prerequisite/build failure without substituting a fixture

evidence_expected: Full build source revision, Unity pin, invocation/backend, package-lock identity, declared private-input provenance, native log, build report and produced-file inventory.

## AC-002

requirement_id: REQ-001
claim_ids: [CLAIM-001, CLAIM-005, CLAIM-006]

Given the actual downloaded Windows candidate, its recorded ZIP digest and independently reconciled player identity
When that candidate is extracted and launched on Windows hardware and the existing gameplay, movement, combat and menu controls are exercised
Then the intended scenes and existing controls have recorded observable outcomes, with crashes, blocked actions and differences retained; absent execution leaves Windows launch/input unverified

evidence_expected: Actual download URL and ZIP identity, build source revision, Windows environment, player log, performed smoke steps and observations; Unity Editor, Linux execution, build success and portable fixtures do not satisfy this criterion.

## AC-003

requirement_id: REQ-002
claim_ids: [CLAIM-005]

Given the actual candidate, build report, package-lock identity, declared private-input provenance and build source revision
When the candidate is sealed and independently verified before packaging or distribution
Then the complete intended file set, actual bytes and provenance agree, while missing, changed, added, ambiguous or out-of-root content and mismatched source, lock or report identity are rejected explicitly

evidence_expected: Actual candidate inventory/digests, seal and independent verification output; revision-bound negative checks for altered bytes, file-set/path errors and provenance mismatch, with synthetic inputs labelled as fixtures.

## AC-008

requirement_id: REQ-005
claim_ids: [CLAIM-005, CLAIM-006]

Given the Windows delivery changes applied to the existing Unity project
When the configured Core, portable and Director regressions and applicable native integration checks execute against their identified revisions
Then existing gameplay, deterministic 100-ms simulation, Core/presentation ownership and persistence contracts remain intact, with native failures, unavailable tools and skipped checks preserved as such

evidence_expected: Real configured-command outcomes, Core execution, relevant native integration results and revision-bound source review; a previous-revision or static result alone does not establish execution at the affected boundary.

## AC-009

requirement_id: REQ-005
claim_ids: [CLAIM-005, CLAIM-006]

Given source checks, collector configuration validation, native build, packaging, public download readback, Windows smoke and regressions have distinct evidence
When the delivery and regression results are reviewed
Then every result identifies its actual revision, artifact and execution boundary, missing evidence remains unverified, Steam stays deferred, and pre-existing code or historical results are not attributed to a later task dispatch

evidence_expected: Delivery report separating actual results, fixtures, skipped checks, failures and blockers; build and packager revisions remain distinct when different, and no command evidence or historical dispatch is reconstructed.

## AC-010

requirement_id: REQ-003
claim_ids: [CLAIM-002, CLAIM-005]

Given the owner has deferred Steam distribution and existing adapter source may remain
When the current Windows download plan and performed delivery actions are reviewed
Then no Steam upload, branch promotion or Steam tester distribution is performed as part of this scope, and retained source or prior transport checks are not labelled as current Steam availability

evidence_expected: Scope/action review and actual delivery records distinguishing retained optional preparation from deferred live operations; no authenticated Steam call is required to prove this deferral.

## AC-011

requirement_id: REQ-004
claim_ids: [CLAIM-004, CLAIM-005]

Given Steam setup is deferred by the current owner direction
When setup instructions, prerequisites and delivery status are reviewed
Then Steam account/onboarding, setup, paid activation and authentication remain deferred, missing Steam account values do not block the approved Windows download scope, and no account-specific success is invented

evidence_expected: Current setup/status documentation with explicit deferral and source history; no login, purchase, paid activation or account creation is performed for this requirement.

## AC-012

requirement_id: REQ-002
claim_ids: [CLAIM-005, CLAIM-008]

Given the actual candidate has passed independent verification
When the intended player is packaged as a ZIP and the archive is independently read back
Then the ZIP's actual byte count and SHA-256 are recorded, extracted player bytes reconcile with the verified candidate, and any staging or packaging transformation retains explicit provenance without replacing the native build revision with a later packager revision

evidence_expected: Real packaging invocation/result, ZIP byte count/digest, archive inventory and extracted-byte comparison, candidate seal and build/packager provenance; credentials and SDK state remain outside the distributable.

## AC-013

requirement_id: REQ-006
claim_ids: [CLAIM-005, CLAIM-007, CLAIM-008, CLAIM-009]

Given the identified Windows test ZIP is ready for the two approved websites
When the public download link on arelogic.space and the public download link on ashenkrypt.de are each followed and their served files read back
Then each website provides the intended ZIP without required payment and each downloaded file matches the packaged ZIP's byte count and SHA-256; one working website does not establish the other

evidence_expected: Actual public page/link and resolved download URLs for both domains, served byte counts and SHA-256 values compared with the packaged ZIP; a page response or placeholder link alone is insufficient.

## AC-014

requirement_id: REQ-006
claim_ids: [CLAIM-005, CLAIM-007, CLAIM-008, CLAIM-009]

Given the same identified Windows test ZIP and authorized itch.io publication access
When the project is publicly published and its Windows download is obtained through the public project
Then the actual public itch.io project URL is recorded, the ZIP is obtainable without required payment, and downloaded bytes match the packaged ZIP's byte count and SHA-256

evidence_expected: Public project URL, visible Windows test-download state and zero-required-payment path, actual download/readback and matching digest/size; an editor draft, upload response or authenticated preview alone is insufficient.

## AC-015

requirement_id: REQ-006
claim_ids: [CLAIM-005, CLAIM-007, CLAIM-008]

Given a verified ZIP is offered through the approved channels and Windows-hardware smoke is absent or has a recorded result
When a tester sees the download information and the delivery report is reviewed
Then the deliverable is clearly identified as a test build, the actual Windows launch/input verification state and known limitations are reported honestly, and a published download is not represented as a successful Windows runtime test

evidence_expected: Public test-build labelling and recorded verification limits for the three channels, linked to candidate identity and the delivery report; publication may precede AC-002 while that runtime obligation remains unverified.

## AC-016

requirement_id: REQ-006
claim_ids: [CLAIM-005, CLAIM-007, CLAIM-008, CLAIM-009]

Given missing publication access, failed authentication, a draft-only project, an unavailable link, a required payment or mismatched served bytes on any approved channel
When publication or public download verification is attempted
Then the actual affected channel and failure or unverified state are recorded, successful channels retain only their own evidence, and the complete three-channel download is not claimed delivered until every required channel is verified

evidence_expected: Per-channel attempt/readback results and explicit access blockers without secrets; no fabricated URL, synthetic upload success or page-only response substitutes for the requested download.
