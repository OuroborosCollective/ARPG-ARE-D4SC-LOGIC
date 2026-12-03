---
run_id: "STEAM-001"
task_id: "PM-002"
producer: pm
status: draft
revision: 1
---

# Requirements review

## Coverage

PM independently read all seven canonical BA revision-2 artifacts against facts
revision 2, scope revision 3 and the current owner request. The runtime validates
the coherent package. All eight approved facts have exactly one structurally
equal claim; FACT-003 is out of scope and has no current claim. There are six
requirements, twelve observable acceptance criteria, ten business rules, twelve
validation rules and sixteen edge cases with compatible claim/traceability links.

| Requirement | Criteria reviewed | Review outcome |
| --- | --- | --- |
| REQ-001 | AC-001, AC-002 | Real Windows build and downloaded-candidate Windows-hardware smoke have distinct, observable evidence obligations. |
| REQ-002 | AC-003, AC-012 | Candidate/source/lock/private-input verification and ZIP/extracted-byte identity are explicit; build and packager revisions remain distinct. |
| REQ-003 | AC-010 | Live Steam distribution/upload/branch promotion is deferred; retained optional source is not availability. |
| REQ-004 | AC-011 | Steam account/setup/payment/authentication is deferred and is not a prerequisite for the approved download. |
| REQ-005 | AC-008, AC-009 | Deterministic Core, 100-ms timing, gameplay and persistence contracts retain revision-bound regression and truthful evidence boundaries. |
| REQ-006 | AC-013, AC-014, AC-015, AC-016 | Both websites and public itch.io require their own real free-download readback, ZIP size/digest match, test label, verification limits and explicit access/failure status. |

These are accepted requirements, not passed application acceptance tests. The
separate Windows-hardware criterion remains unverified until real execution.
Public test publication may precede that smoke only while its actual unverified
state is clear; publication does not complete runtime verification or final
Product Owner acceptance.

### Reviewed bytes

| Canonical input | SHA-256 |
| --- | --- |
| `facts.yaml` | `86250a1d68ab2dcca6eb7ebb58554c26eb5dee9d70afeb20f6188390ab38f5e0` |
| `artifacts/ba/user-stories.md` | `55e161367bcbaa6cd5b56b03e9bb6f6c8e1eb22c21f060c4dcf927ba337c91ca` |
| `artifacts/ba/acceptance-criteria.md` | `d422c59daf6e0069d9db460b6867d20a79a8858d3439d90539bd6755a0f76c57` |
| `artifacts/ba/business-rules.md` | `7b6bcab9683df4f962e079cd284de50a6429a02ea1b5d653684d6b8c712691ff` |
| `artifacts/ba/validation-rules.md` | `9ceedd22b07ab920a4c04935b23b61da69ad2ce28bd3f80e5df31e9e31e2bb76` |
| `artifacts/ba/edge-cases.md` | `b4d442cdbe9194e49a15990ae960f9add7a1405ceca1b7dccba05602ebad2432` |
| `artifacts/ba/traceability.md` | `f95bec72dddebfae384e687099b32e41534fc6ae2a428957b469d50d64727b04` |
| `artifacts/ba/semantic-claims.yaml` | `6f0a432bae5b6343e9e214ba94dbf3bd77215e70755832b14923595c801f0dfc` |

## Scope decision

The owner explicitly deferred Steam publication, requested Windows downloads on
`arelogic.space` and `ashenkrypt.de`, then additionally requested itch.io.
Canonical facts revision 2 records the free Windows test ZIP on all three
channels and preserves the standing integrity requirements. The immutable
original request and exact revision-1 intake/BA files remain as historical
records; their former live Steam obligations are superseded, not marked passed.

No material product choice remains unresolved in the approved facts. Missing
Hostinger/itch.io access is an operational dependency, not a reason to repeat
authorization for the chosen channels. No paid transaction or live Steam action
is authorized by this current scope. Existing prepared adapter source remains.

The existing `mobile` application mapping at `.` denotes this Unity repository.
This review targets Windows, preserves existing API/runtime assumptions, adds
no backend or API-contract change, and does not invent an Android build. Generic
workflow wording must not replace the actual Windows build obligations. The
recorded x64/Mono implementation assumption remains explicit.

## Handoff readiness

The requirements gate is passed through the public runtime after independent PM
review and `validate-run STEAM-001` returned valid with no diagnostics. Its real
collector reference is
`evidence/commands/EVD-bb7a5c277591bf67/evidence.json`, from isolated GitHub Actions
run `47089385867`, job `144193953851`, source
`0b6f85a13c13419ac38dd879532c0e01884db7df`. The declared command validates project
configuration only. Project/runtime/tooling-lock/policy/workflow/schema/template
inputs used by it remain unchanged from that source. This does not turn the
collector into execution evidence for BA prose, Windows gameplay or downloads.

The original collector refusal, blocked requirements gate and first real BA
dispatch remain in history. PM resolved BLK-2ac668bc6af5 based on actual isolated
execution, published current facts through the authority CLI and registered the
actual activation-2 child `/root/sdlc_windows_resume/ba_windows_itch` before it
worked. Actual model/effort was unreported and remains null. BA's seven new files
and seven exact prior byte copies were atomically published by that BA actor.

The package is ready for a genuine implementation assignment and review of
pre-existing work. Implementation, integration, independent QC and final human
acceptance are not completed by this requirements review. Before a formal
implementation handoff, the coordinator must address these concrete boundaries:

1. Bind a new typed assignment to current facts/requirements and actual source;
   preserve already-committed work's provenance. Automatic `handoff-task` does
   not accept committed-only changes as newly assigned work. Do not manufacture
   a dirty diff, past dispatch or delivery report to satisfy that limitation.
2. Collect applicable real implementation checks under their declared policy
   and reconcile native Unity/build/private-input evidence and actual ZIP
   identity. External native results require their actual source/readback;
   configuration validation and portable fixtures are not substitutes.
3. Obtain legitimate Hostinger and itch.io access, publish the approved test ZIP,
   and verify served bytes independently for both sites and the public itch.io
   project. Missing access or readback remains an explicit incomplete channel.
4. Exercise the downloaded candidate on Windows for AC-002 when that runtime is
   available. Keep absent execution visible on the test-download status.
5. Perform integration and independent QC on the actual delivery, preserve
   remaining failures/skips, and obtain the human Product Owner's final delivery
   decision only after the actual review package exists.
