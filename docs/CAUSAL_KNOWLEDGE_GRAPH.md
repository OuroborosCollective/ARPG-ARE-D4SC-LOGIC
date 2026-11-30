# Ashen Crypt: revision-bound knowledge and causality inspection (Issue #111)

## Identity and authority
`AshenCrypt.MemoryForge.CausalKnowledgeGraph` is an **opt-in derived inspection** of existing `MemoryArchive.Events` and `MemoryArchive.Acquisitions`. It must never be called as a replacement for the owning `ArenaSimulation`, `MemoryArchive`, `CharacterProgression`, Fadenwerk, NPC controller or Unity Editor. No new save format, clock, runtime queue, graph database or world authority is created.

The archive contract remains `ashen.knowledge-graph.v1`. `Build(archive, sourceRevision)` accepts an explicitly supplied, full lowercase 40-hex Git SHA. This is *source identity asserted by the caller*, **not independent verification** that a deployed editor or runtime actually uses that SHA. External callers must independently verify the source checkout/receipt before making stronger claims. `CanonicalText` uses ordinal-sorted, length-prefixed nodes/edges and `Digest` is lowercase SHA-256 of its UTF-8 bytes. Graph generation never mutates the owning archive, save, tick or world hash.

The separate `ashen.observed-knowledge-graph.v1` adapter derives a bounded graph from an independently reproduced `ashen.core-camp-replay.v2` receipt. It is an offline Director tool, not a Core dependency. Its `VERIFIED` status is explicitly scoped to `MANAGED_CORE_REPLAY`; the existing archive graph continues to report `SOURCE_ONLY`. The two views neither share a write path nor promote source references to runtime proof.

## Available graph relations
- `action:<eventId> --archived-as--> event:<eventId>`: accepted canonical `camp.theft` or `camp.donation` transaction from the existing Forge archive, not an inferred player intention
- `event:<parentId> --causes--> event:<childId>`: only the existing `CauseEventId` with an earlier parent and nondecreasing event tick, no invented consequence
- `event:<id> --learned-<origin>--> knowledge:<sequence> --known-by--> npc:<stableId>`: only an actual archive acquisition; `Self/Witnessed/Reported/Suspected/Refuted` retain their original distinctions. `Reported` and `Suspected` are not promoted to observed facts

Historical acquisitions remain in the index for audit, but only the **currently admitted** `NpcMind.Knowledge(eventId)` entry may have a `known-by` edge. A `Refuted` current acquisition has **no active `known-by` edge**; superseded `Suspected`/`Reported` beliefs cannot reappear as current knowledge. No `Why` path may promote a refutation to an NPC fact. This edge case was reproduced with failing RED Core CI `44993338918` and fixed with a new Core and Unity NUnit regression.

The minimal `Why(fromId, toId)` returns a deterministic shortest path, or the empty path if no chain exists. Nodes representing NPC knowledge are **not emitted** merely because the NPC has spawned or was near an event; a canonical acquisition is necessary. The graph never synthesizes an NPC reaction, controller choice, quest advancement or Unity rendering. Each edge is `SOURCE_ONLY`, including when the input arose from a Core test. `SOURCE_ONLY` is not evidence of active deployed gameplay.

## Failure and volume limits
Missing source SHA, parent event, a forward/self parent, future knowledge, orphan source or conflicting graph identity fails closed. The first inspection version refuses more than 20,000 events or 40,000 acquisitions. The index is rebuilt on demand and is not in the 100-ms runtime tick.

## Acceptance and evidence
`Tests/CoreVerification/CausalKnowledgeGraphTests.cs` executes the existing Core camp theft against real `ArenaSimulation` and then inspects its canonical archive; it also exercises a separate canonical Forge acquisition and negative no-witness case. Tests assert replay-/save-byte stability, world hash unchanged by queries, deterministic canonical graph/digest and invalid revision rejection. The separate Forge acquisition is **test data from real canonical code**, not a claim that a deployed NPC reacted.

Unity 6000.6.8f1 Editor/PlayMode, private assets, APK, physical tablet, production runtime/Director receipts and cross-runtime performance measurements remain separate and **UNVERIFIED** until independently exercised on the final source SHA. A successful .NET Core CI job does not supersede these gates. No Unity projection integration is made by this tooling change. The original source-graph evidence predates the offline queries described below; the current acceptance record is [Issue #111 inspection acceptance](evidence/knowledge-graph111-20261130/acceptance.md).

## Inspecting a pinned revision

Run from the repository root. The example loads a checked-in historical game save through the production reader. `--map` accepts the original WorldForge exports for journey saves. The save owner selects the map by its stored content hash. A missing map or unadmitted controller causes an error. Save files are opened read-only.

```sh
revision=$(git rev-parse HEAD)
save=Tests/CoreVerification/Fixtures/road-before-meeting-NMF1.txt
dotnet run --project Tools/Director/KnowledgeGraph -c Release -- "$revision" "$save" export
dotnet run --project Tools/Director/KnowledgeGraph -c Release -- "$revision" "$save" why event:1 knowledge:1
dotnet run --project Tools/Director/KnowledgeGraph -c Release -- "$revision" "$save" dependents event:1
dotnet run --project Tools/Director/KnowledgeGraph -c Release -- "$revision" "$save" unverified
python3 Tools/Director/assembly_graph.py "$revision"
dotnet run --project Tests/ForgeBenchmark -c Release -- --sha "$revision" --causal-inspection
```

The CLI checks the supplied SHA against the commit embedded by the .NET SDK. `Digest` identifies the canonical graph bytes. A dirty build may contain local edits. Output remains `SOURCE_ONLY`. An acquisition with origin `Reported` also carries a `reported-to` edge from the speaker's exact earlier direct acquisition. `dependents` returns direct outgoing nodes in ordinal order. `unverified` lists edges lacking independent runtime proof.

The separate `ashen.assembly-graph.v1` export reads immutable Git blobs under `Assets/` and `Packages/`. Assembly definitions and their Unity GUIDs own the identities. Name and GUID references resolve to tracked local assemblies. Unresolved dependencies appear with their original names. `cycles` lists strongly connected components with multiple members or a self-loop. Edge direction is consuming assembly to referenced assembly. The digest covers compact sorted UTF-8 JSON before insertion of the digest field. At baseline `32b771b32049aa4f63ab8384a88f800a13bbb1a6`, 21 assemblies indexed, eight references unresolved, zero cycles.

## Camp pilot acceptance matrix

Source inventory uses `32b771b32049aa4f63ab8384a88f800a13bbb1a6`. The PR checks execute the changed code on the revision identified by the CI run. The issue numbers distinguish player-facing and diagnostic acceptance.

| Issues | Owner and behavior | Executable check | Remaining boundary |
|---|---|---|---|
| #99, #155 | `ArenaSimulation` accepts or rejects ration actions. `MemoryArchive` retains actor, target, context, impact and event/parent IDs. | `CausalCampSliceTests`, `CausalRegressionTests.TransactionsHappenOnce`, `LivingChronicleTests.RejectedAndAcceptedCampActions` | Core effects and exact save bytes |
| #99, #155 | Mara's own donation evidence reaches Ilyan at a real village meeting. Speaking to Ilyan reveals the existing claim to the player. | `LivingChronicleTests.RealMeetingAndPlayerKnowledge` now follows the real passages to the road and back after a cold load. It checks one action and one sourced statement. `RoadReportTests` exercises absent, unconscious, obstructed and repeated encounters. | UI display uses the existing `LivingChronicleRuntimeTests` PlayMode case and the Fadenwerk publication |
| #155 | Per-NPC relationship axes and admitted utility policies respond to sourced knowledge. The Core stores local NPC social state. | `CausalPolicyTests.KnownVersusReported`, `IndirectThreat`, `PersonalCognitionTests.RefutationRestoresIndependentRecall`, `RefutationDoesNotRestoreAnEvictedFact` | The tests cover personal trust and qualified knowledge. No global reputation authority is present in `NpcRelations`. |
| #155 | Two independently stepped worlds retain the same acquisitions, controller decisions, axes, save bytes and world hashes over 10,000 ticks and two cold loads. | `CausalRegressionTests.TenThousandTickCausalReplay` compares the controller hash, selected action, full decision explanation and all eight player relationship axes every 500 ticks. `CurrentAndHistoricalFormatsStayValid` exercises the supported legacy fixtures. | Legacy snapshots retain the knowledge present when saved |
| #111 | Source graph, report lineage and immutable assembly inspection | `CausalKnowledgeGraphTests`, the real village report in `LivingChronicleTests`, `Tools/Director/test_assembly_graph.py` and `KnowledgeGraph/verify.py` | The scoped camp replay below observes the quest, heard claim, dialogue key and region, then verifies the result by running the binary again. Unity display and a causal explanation of a particular utility decision remain unverified. |
| #99, #111 | Query allocations and timings outside the authoritative tick | `Tests/ForgeBenchmark --causal-inspection` runs the real three-NPC village for 10,000 ticks, then profiles graph build, shortest path and visible chronicle, and compares world hash and save bytes after inspection. | Managed CPU measurements; editor display and Android build evidence have separate owners. |

The narrow rule-based advisors at the inventory SHA returned `ABSTAIN` for Core, NPC and persistence, and referred testing to #64. Existing behavior, missing edges and regression coverage were established by inspecting the owners and running the tests.

## Source calls and the observed camp replay

The CLI also accepts the following commands from the repository root.

```sh
revision=$(git rev-parse HEAD)
dotnet run --project Tools/Director/KnowledgeGraph -c Release -- "$revision" callers AreArpg.Core.SocialLedger.DonateCampRation
dotnet run --project Tools/Director/KnowledgeGraph -c Release -- "$revision" observe-camp > camp-replay.json
sha256sum camp-replay.json
```

`callers` reads committed C# source under the Core, MemoryForge Core and WorldForge Core roots. The Roslyn compiler from the installed .NET SDK resolves explicit invocations to overload IDs. Row locations identify the caller's file, line and column. This query excludes Unity, runtime reflection and unresolved or indirect dispatch. For instance, passing the qualified ledger donation method locates the simulation's accepted donation path and its separate scripted provisions path. The assembly graph covers the wider Unity assembly boundary.

`observe-camp` starts two rations short in the normal village-entry profile with seed 9902. The harness advances the Core, walks the player up the central lane, follows Mara to donate twice, waits for a real NPC meeting and greets the informed listener. NPC positions, knowledge and decisions come from the running simulation. The command binds the second donation to its journaled quest consequence, direct source knowledge, acquired report, permitted greeting, bound dialogue key, heard chronicle reference and region. It cold-loads the save and checks its bytes and hearing reference. The recorded controller trace describes the listener's last evaluated decision. Attribution of that decision to the donation and Unity's display of the line remain separate proof boundaries.

To check a downloaded receipt, supply its expected digest obtained independently and use the binary that emitted it. Rebuilding from the same source may change the binary digest with a different SDK or toolchain.

```sh
dotnet "$inspector_dll" "$revision" verify-camp camp-replay.json "$expected_sha256"
```

Readback first checks the supplied bytes against the pinned SHA-256 and then executes the pilot again. The reconstructed receipt must match byte for byte. The Core CI job exercises wrong pins and rehashed content substitutions, then archives the exact inspector binary and its dependencies, the receipt, its digest, the observed graph and the successful independent-process readback for its Git SHA and run attempt. This evidence covers the managed Core scenario. It confers no Unity, Android or deployed-broker status.

An AC23 roadside checkpoint also requires the matching road and mill bakes. Add `Assets/Resources/ARE/RegionalMaps/region.aschenstrasse.v1.bytes` and `Assets/Resources/ARE/RegionalMaps/region.alte-muehle.v1.bytes` to the journey map files after `--map`. The same Core loader verifies their published hashes and the saved position.

## Verified camp queries and proof contract

Use the exact emitting binary, revision and independently obtained receipt digest. Each query validates the receipt and executes the real pilot again before constructing its read-only view; reading a JSON field labelled `VERIFIED` is not sufficient.

```sh
dotnet "$inspector_dll" "$revision" inspect-camp camp-replay.json "$expected_sha256" export
dotnet "$inspector_dll" "$revision" inspect-camp camp-replay.json "$expected_sha256" why action:3 npc:dorn
dotnet "$inspector_dll" "$revision" inspect-camp camp-replay.json "$expected_sha256" why action:3 quest:camp.decision.replaced
dotnet "$inspector_dll" "$revision" inspect-camp camp-replay.json "$expected_sha256" dependents action:3
dotnet "$inspector_dll" "$revision" inspect-camp camp-replay.json "$expected_sha256" unverified
```

`why` uses breadth-first search over **verified edges only**, with ordinal node/edge order as its deterministic tie-break. Its result includes the path and each traversed proof. An absent, unproved or disconnected path returns `UNVERIFIED` with empty nodes/edges. `dependents` returns directly linked verified targets in ordinal order; it is not a transitive closure. `unverified` lists the explicitly unproved boundaries. The knowing NPC is a sink: sharing an NPC identity cannot turn evidence of knowledge into evidence that the knowledge caused an older decision.

The current seed-9902 pilot produces 14 nodes and 14 edges. Twelve edges are verified in the replay. Two boundaries remain unverified: the report's effect on the controller choice, and Unity's actual display of the dialogue. At tick 44 the second accepted donation is event 3 and the camp-choice consequence is event 5 with parent 3. Mara's direct acquisition is sequence 2. Dorn acquires the report as sequence 4 and greets the player at tick 12,100. Dorn's recorded controller evaluation is from tick 12,099; that earlier choice cannot be attributed to this later report. The graph nevertheless proves the separate paths to the acquired knowledge, camp choice, bound dialogue key and heard chronicle reference. The region edge records where the reference is held, not a donation-caused region transition.

### Canonical owners

| Surface | Owning contract | Derived inspection evidence |
|---|---|---|
| Core action and effect | `ArenaSimulation.DonateCampRation` in `Assets/Scripts/Core/ArpgSimulation.cs` | Accepted action and its canonical event ID; no simulated player intention |
| Persistent event and NPC knowledge | `MemoryArchive`, `NpcMind.Knowledge`, `MemoryArchive.Report` in `Assets/AshenCrypt/MemoryForge/Core/NpcMemory.cs` | Event parent, current admitted acquisition, direct speaker acquisition and report lineage |
| Quest/camp choice | `ArenaSimulation.RecordCampDecision`, `CharacterProgression.CampDecisionRecorded` in `Assets/Scripts/Core/NpcForgeArrival.cs` | Existing journal event and parent; no new quest interpreter or reward |
| Admitted NPC policy | `NpcArchetypeControllerRegistry` in `Assets/AshenCrypt/MemoryForge/Core/ControllerRegistry.cs` | Controller ID, version, hash and allowed actions |
| Recorded decision | `DecisionState`, `UtilityEvaluator` in `Assets/AshenCrypt/MemoryForge/Core/UtilityEvaluator.cs` | Original observation frame, legal actions, decision ticks, reason, score and pure evaluation priorities |
| Dialogue and player knowledge | `ChronicleFadenwerkBinding` in `Assets/Scripts/Core/AuthoredHungerBinding.cs`; `LivingChronicle.HearAtRealGreeting` in `ChronicleKnowledge.cs` | Accepted greeting, existing dialogue key and heard acquisition reference |
| World/region | `RegionNetwork` in `Assets/Scripts/Core/RegionNetwork.cs` | Actual current region ID; no WorldForge or map mutation |
| Runtime projection | `ArenaRuntime.PresentedNpcResult` in `Assets/Scripts/Runtime/AshenFadenwerkText.cs` | Source reference only; actual rendered display remains `UNVERIFIED` |
| Test/Director inspection | `CampReplay` and `ObservedCampGraph` in `Tools/Director/KnowledgeGraph/` | Reproducible evidence adapter; no new gameplay, save, clock, memory or authentication authority |

The controller receipt re-evaluates the recorded frame with the pure `UtilityEvaluator.Evaluate` function and verifies the unchanged save and world hash. It never calls `Decide` to manufacture a newer response. Allowed policy actions and the actual legal mask remain separate fields. Save parsing, migrations and controller admission remain with their existing production readers. Optional role/need/reward links are not invented when the pilot supplies no owning contract and receipt.

### Export identity and hashing

Every observed node has `Id`, `Kind`, `CanonicalOwner`, `SourceRevision`, `SourceRef`, `ReceiptSha256`, `ProofRef`, `ProofChecksum`, nullable `Tick`/`Sequence`, `ProofType` and `ValidationStatus`. Edges carry the same provenance with `FromId`, `Relation`, `ToId`. IDs derive from canonical event/acquisition IDs, stable NPC and dialogue IDs, or the admitted controller hash and evaluation tick. No wall clock, object instance ID or `GetHashCode()` enters the identity.

`ProofRef` has the form `sha256:<receipt-digest>#/<section>`. `ProofChecksum` is SHA-256 over that section's canonical JSON bytes. The graph digest covers these exact fields: `Contract`, `SourceRevision`, `SourceBinding`, `Scope`, `ReceiptSha256`, `BinarySha256`, `SourceGraphDigest`, `Nodes`, `Edges`. It excludes the query/result wrapper and digest itself. Object keys use ordinal order, arrays preserve their defined order, nodes sort by `Id`, and edges sort by `(FromId, Relation, ToId)`. Canonical encoding is compact UTF-8 without a BOM; strings are unescaped Unicode where JSON permits it and numeric values are owner-provided integers. The independently implemented Python verification recomputes this digest.

`SourceBinding=BUILD_DECLARED` means the SDK-embedded commit is checked against the requested full SHA. It does **not** certify a clean checkout, compiler or signed origin. A local dirty build is still a dirty build. `BinarySha256` identifies the actual executing inspector, while the independent pin and replay establish receipt integrity for that binary. Stronger source attribution requires the actual clean CI checkout, run/attempt, emitting binary and archived evidence to be read back together. The same source built with another SDK may have a different binary and receipt digest; use the emitting binary for verification. Archived v1 receipts retain their original v1 binary; the v2 adapter does not relabel old receipts as new observations.

### Failure, cost and regression boundaries

Receipts larger than 64 KiB fail before unbounded input allocation; the same opened handle is read with a bounded loop. A wrong pin, foreign source/binary, missing action/witness/report, inconsistent parent/tick/controller/dialogue or any other content substitution is rejected by exact replay disagreement even when an attacker recomputes the receipt hash. The derived observed view permits at most 128 nodes and 256 edges. It validates reference existence, nondecreasing ticks and an acyclic verified graph. The separate archive graph retains its 20,000-event/40,000-acquisition limits. Static assembly cycles are reported as SCCs rather than being mistaken for causal cycles.

The extended `KnowledgeGraph/verify.py` first proves that its unmodified receipt reserialization is byte-identical to the producer, then checks 13 rehashed content mutations, independent repeated exports, missing paths, fixed bounds and unchanged save bytes. Core regressions exercise ordinal ordering, quota boundaries and graph queries in only one of two real worlds throughout the existing 10,000-tick replay. Inspection never enters the normal 100-ms tick. The benchmark and full receipt replay have different workloads: the existing three-NPC benchmark uses explicit fixture placement, whereas the camp receipt follows actual movement and meetings. Neither is native Unity frame-time evidence.
