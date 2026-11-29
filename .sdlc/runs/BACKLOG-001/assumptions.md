---
run_id: BACKLOG-001
task_id: PM-001
producer: pm
status: draft
revision: 2
---

# Assumptions and open conditions

| ID | Assumption | Impact if false | Owner | Status |
| --- | --- | --- | --- | --- |
| ASM-001 | The 18 issues returned by the original GitHub query define the batch. | Reconcile a changing issue list explicitly before closure. | PM | Source snapshot recorded |
| ASM-002 | The existing Nordwechsel/Glutklamm decision is the target for #77. | Compare gameplay and Fadenwerk acceptance with the existing decision before extending lore. | PM | Check original issue and decision |
| ASM-003 | Existing private overlays and editor configuration can be reused for native checks. | Keep asset, package and Unity acceptance open where inputs or execution evidence are missing. | Integration | Verification pending |

No new gameplay or narrative choice is required for authoring the current requirements. Any remaining choice that changes owner-authored lore must be referred with its concrete alternatives. The missing active Neuro image and mismatched live pins require an operational repair decision before production changes.

## Verification plan across delivery surfaces

The SDLC project registers one application, `mobile`, rooted at this Unity repository. Its configured `sdlc_test`, `sdlc_typecheck`, `mobile_analyze` and `foundation_verify` commands cover selected Core and source checks. Each row below identifies the additional evidence for independent QC. A passed mobile command clears only the behavior exercised by that command.

| Surface and related issues | Executor, input and expected readback | Closure condition |
| --- | --- | --- |
| Deterministic Core, persistence, memory and combat (#69–73, #77, #99, #111, #127, #155) | Run the real Tests/CoreVerification project at the final SHA. Exercise paired seeded instances, actual save/reload branches, migration inputs and world hashes. Run Tests/FadenwerkValidatorVerification for authored quests. | Record exact command, revision, exit status and assertions for each criterion. Projection, broker and APK claims remain separate. |
| WorldForge and asset contracts (#62, #66, #100, #132) | Run Tests/WorldForgeCoreVerification and Tests/ArtForgeVerification against versioned source. In Unity EditMode load the actual protected private assets and verify native import, map bake, anchors, variants and measurements. | Match source and asset receipts to test XML and real baked output. Private-input skips leave their criteria open. |
| Unity runtime, HUD, presentation and quality (#48, #64, #69–73, #77, #99, #100, #127, #132) | Run native EditMode and PlayMode in Unity 6000.6.8f1. Retain invocation, exact revision, test XML, skips and logs. For #64 compare like-for-like full-suite durations. For #48 retain measured frame and memory data. | Real component and scene results at the nominated revision; any skipped required case remains open. |
| Browser front end for Bau-Modus, Fadenwerk and Art Forge (#100, #132) | Run existing Tests/Browser scripts as focused UI regressions. Use the actual browser against the authenticated editor dispatcher, perform preview/selection/change, and compare browser output with independent editor state and artifact hashes. | Record endpoint identity, active editor SHA and the observed results. Browser harnesses with recorded responses establish only their own UI scope. |
| Signed Android package (#48, #127) | Existing director build_android and inspect_build actions with the required overlays, pinned Unity version, ARM64/IL2CPP, signature, alignment and APK SHA. | Bind the genuine artifact and inspection to the source SHA. Physical tablet checks follow the optional device policy. |
| External authenticated Sovott and live Unity Director (#94) | Use the authorized existing broker, canonical process user and read-only operations. Independently read source and Unity revisions, inspect the active image, perform initialize/discovery, targeted advice and consult with the current GitHub issue digest, then re-read the Director and returned snapshot. | Blocking external requirement. The observed missing pinned image and mismatched revisions keep #94 open until an authenticated same-revision readback succeeds. CI, local advisors and the tool registry cannot discharge this row. |
| Epic closure (#60 and cross-cutting #48/#132) | Reconcile child criteria and links to each distinct surface above. | Record unsupported rows explicitly; never roll an unexecuted criterion into a completed epic. |
