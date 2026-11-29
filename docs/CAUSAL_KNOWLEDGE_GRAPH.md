# Ashen Crypt: source-only causal knowledge graph (first slice, Issue #111)

## Identity and authority
`AshenCrypt.MemoryForge.CausalKnowledgeGraph` is an **opt-in derived inspection** of existing `MemoryArchive.Events` and `MemoryArchive.Acquisitions`. It must never be called as a replacement for the owning `ArenaSimulation`, `MemoryArchive`, `CharacterProgression`, Fadenwerk, NPC controller or Unity Editor. No new save format, clock, runtime queue, graph database or world authority is created.

The current contract is `ashen.knowledge-graph.v1`. `Build(archive, sourceRevision)` accepts an explicitly supplied, full lowercase 40-hex Git SHA. This is *source identity asserted by the caller*, **not independent verification** that a deployed editor or runtime actually uses that SHA. External callers must independently verify the source checkout/receipt before making stronger claims. `CanonicalText` uses ordinal-sorted, length-prefixed nodes/edges and `Digest` is lowercase SHA-256 of its UTF-8 bytes. Graph generation never mutates the owning archive, save, tick or world hash.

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

Unity 6000.6.8f1 Editor/PlayMode, private assets, APK, physical tablet, production runtime/Director receipts and cross-runtime performance measurements remain separate and **UNVERIFIED** until independently exercised on the final source SHA. A successful .NET Core CI job does not supersede these gates. This first-slice evidence predates the offline queries described below.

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

Readback first checks the supplied bytes against the pinned SHA-256 and then executes the pilot again. The reconstructed receipt must match byte for byte. The Core CI job exercises both cases of tampering (a wrong pin and a modified world hash with its digest recomputed) and archives the exact inspector binary and its dependencies, the receipt, its digest and the successful independent-process readback for its Git SHA and run attempt. This evidence covers the managed Core scenario. It confers no Unity, Android or deployed-broker status.

An AC23 roadside checkpoint also requires the matching road and mill bakes. Add `Assets/Resources/ARE/RegionalMaps/region.aschenstrasse.v1.bytes` and `Assets/Resources/ARE/RegionalMaps/region.alte-muehle.v1.bytes` to the journey map files after `--map`. The same Core loader verifies their published hashes and the saved position.
