# Issue #94: authenticated existing Director integration

Later verification and the cleanup-entry repair are recorded in the
[PR #232 follow-up](verify-232-followup.md). The historical source/CI checkpoint
below retains its original identities and acceptance limits.

## Decision at this checkpoint

**The ARPG repairs and their first CI checkpoint are verified. Full independent
live acceptance, merge and issue closure remain pending.** This public report
contains source, regression and CI evidence. Detailed operator readbacks,
original operational logs and the formal SDLC continuation are retained in the
private handoff and are not published here.

- [Issue #94](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/94)
- [ARPG PR #232](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/232)
- [Sovereign companion PR #2470](https://github.com/OuroborosCollective/Sovereign-Studio-ato/pull/2470)
- [ARPG native Core and image CI](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/47500280574)
- [First proxy CI](https://github.com/OuroborosCollective/Sovereign-Studio-ato/actions/runs/47501276958)

`checkpoint.json` and `local-contract-summary.json` are reviewer summaries, not
new execution authorities. The emitted image and protocol receipts are copied
from the linked CI job. The original local RED/GREEN logs are preserved
privately with their reported hashes; public CI supplies independently
retrievable candidate execution output.

## Repairs and owning surfaces

| Surface | Owning files | Finding and resulting behavior |
| --- | --- | --- |
| Production bridge | `Tools/Director/neural_hub/director_bridge.py` | Matching OCI labels did not prove actual image source. Admission compares twelve actual image files with exact Git blobs, verifies execution configuration and bounds inspection before execution. |
| Runtime/process boundary | The same existing bridge | SIGTERM skipped cleanup, and cancellation could interrupt removal. Real subprocess tests reproduce both failures. Cancellation now reaches cleanup and a pending signal is delivered after owned removal/readback. Forced termination remains unverified cleanup. |
| Advisory evaluation | `harness_eval.mjs` | Missing/unknown effects could qualify, and different revisions could be combined as repetitions. Only explicit read effects qualify; repetition groups include the source revision. |
| Discovery client | `mcp_probe.mjs`, `mcp_probe_catalog.mjs` | The actual probe assumed one tool page. It now uses the existing opaque-cursor collector, checks every tool contract and rejects later-page effects, loops and incomplete traversal. |
| Tests | Companion Node and Python tests | Original behavioral failures preceded repair. Boundary doubles remain labelled unit fixtures; real subprocess and actual CI-image verification are separate. |
| CI/artifact | `core-checks.yml`, image build exclusions | The immutable image job compares actual source files before its read-only protocol canaries and records source/image provenance. |
| Persistence/Core/presentation | No changed files | No C# simulation, 100-ms tick, save format, quest owner, game asset, Unity Editor integration or runtime presentation changed. |

Sovereign owns its own adapter, authentication proxy, modern MCP server and
server-side discovery. The companion PR preserves that existing ownership;
ARPG does not acquire another broker or authorization authority.

## Exact execution identity

Base main: `44843805d599151a83a20cb93de0583210632143`.
Published ARPG code head: `e4027118cd8ef90a6749d8daf7f64d673b0238e7`.
Complete code tree: `2d3bc967259a1f1ea9b8eee736770ed5c70b2a1b`.

The native Core job executed synthetic merge
`cf8f288bbc6e20c1fc2767436003ebab3bbb72c1`; an independent GitHub Git-object read
confirmed that its entire tree equals the code-head tree. The commit identities
remain distinct. The image job checked out e4027118 directly. Subsequent
handoff commits are not relabelled as that earlier execution; the final PR head
still needs its own required CI readback.

| Executed gate | Result |
| --- | --- |
| Native `Tests/CoreVerification` | 26,267 deterministic assertions passed |
| Python Preflight | 73 passed |
| Existing Director tests | 86 passed |
| Bridge and image tests | 13 passed |
| Neural Node tests | 46 passed |
| Actual image source comparison | All twelve files match exact Git blobs; image code not executed for this comparison |
| Legacy real Hub protocol | 32 tools, 28 prompts, 28 individual adviser calls; issue data explicitly remains a CI fixture |
| Modern real Hub protocol | 2026-07-28 discovery passed; wrong version, mirrored headers and foreign Origin rejected |
| Licensed Unity workflow | Skipped; not a Unity success claim |

CI image ID:
`sha256:865a986d9435bc7d5268114fda5fe799b03c1cb6b70322228b24eef767e00ea0`.
Artifact `15924531679` ZIP digest:
`369673fa831557c3ab3754182ea874004b2fd129607b6b45e4b7968cecff3038`.

These are CI artifact identities. They are not a production deployment claim.
Both CI discovery lists returned one page; these receipts do not prove live
multiple-page traversal. Separate behavioral tests cover cursor continuation,
empty permitted pages, loops and later-page validation.

Sovereign's first proxy candidate, head
`9713805ce0dc54d6fa5e2d602a90eebd135e2ac7`, reproduced eight HTTP failures against
the captured baseline source and passed all 37 candidate proxy tests. Its first
Python CI passed 1,537 tests, recorded twelve skips and failed the existing
review-ledger file binding. That check remains active and requires reviewed
reconciliation after the final server changes. No assertion was removed.

## Acceptance boundaries

| Required property | Current public disposition |
| --- | --- |
| Existing Director, Core and authority preservation | Source diff preserves the issue's existing owners and 100-ms Core |
| Image/effect/repeat/process/discovery repair | Behavioral regression and initial native CI evidence retained |
| Legacy and modern Hub L1 protocol | CI verified with explicitly labelled fixture input |
| Canonical authenticated broker and server pagination | Companion implementation and final review in progress |
| Actual authorized advice/consult/status and issue/snapshot/trace chain | Independent acceptance remains pending; details stay in the private operator handoff |
| No-write and current revision/ownership readbacks | Required before promotion; no inference from test fixtures |
| Final delivery-head native tests and CI | Required after this documentation publication |
| Original owner evidence document | Same identity retained; writeback pending, no replacement document created |
| Merge, production promotion and issue closure | Blocked until all issue-required independent acceptance is established |

Optional L2/L3 model execution, new gameplay, Android and physical-device
results are not inferred from L1 protocol or native Core checks. The original
`Ashen_Crypt_Evidenz_Logbuch.docx` remains the owner document. This repository
handoff preserves the round for its eventual append without publishing internal
operator details or claiming that the original document was updated.
