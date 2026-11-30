---
run_id: KGRAPH-001
task_id: PM-001
producer: pm
status: draft
revision: 1
---

# Discovery report

## Existing patterns

Base `27a506c0f0fe7eefc45f375d342cbed407e4305f` already owns CausalKnowledgeGraph, immutable Roslyn/assembly inspection, CampReplay Observe/Verify, CI artifact packaging and real Save/Replay regressions. Candidate files: Tests/CoreVerification/CausalKnowledgeGraphTests.cs; Tests/CoreVerification/CausalRegressionTests.cs; Tools/Director/KnowledgeGraph/CampReplay.cs; Program.cs; ObservedCampGraph.cs; verify.py. Incoming RED/GREEN files are outside SDLC at `/workspace/scratch/b6310ac69649/evidence/`; they are not Collector records. Their source is an uncommitted candidate on the base SHA.

## Affected applications

The repository declares one mobile application at `.`. This work changes its offline diagnostic tooling and tests, without a Unity runtime integration. Backend, web, database and shared packages are not affected; no new API contract stage is necessary.

## Delivery risks

Wrong revision, forged receipt, future event, orphan graph, fabricated source-to-controller cause and unverified display are explicit negatives. Relevant declared checks: sdlc_test, sdlc_typecheck, mobile_analyze, foundation_verify. Collector runs must use an actual unshare user+network namespace with disabled attestation only inside that namespace. Existing dotnet SDK8.0.428 is available by PATH. The standard wrapper lacks its local package; an existing lock-matched1.0.1 runtime is invoked directly. No framework/config/policy changes are authorized.

## Current system boundaries

The live Director was read; Unity6000.6.8f1 is running at `dee256d3649250b6b1af82b335dfbeb154a99955` plus local edits, not the candidate. Four pinned rule-advisors abstained. No external API or paid advice was invoked. Relevant inventory files remain the root evidence directory. Independent final CI/source/readback and root Memory/logbook are later integration evidence, not preclaimed here.
