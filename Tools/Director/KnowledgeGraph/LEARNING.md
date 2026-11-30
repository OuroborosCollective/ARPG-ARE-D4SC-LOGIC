# Read-only NPC learning evidence

This is the bounded data and baseline contract for issue #172. The existing
`KnowledgeGraph` executable operates the real managed Core and its admitted
controllers. It uses no training dependency, model import, replacement NPC memory,
new game-state owner or changed tick rate. Native Unity, target-platform builds and
device measurements remain separate validation surfaces.

## Commands and provenance

Build the executable from the intended clean Git revision. Like the existing camp
replay, it refuses a requested revision that differs from its assembly
informational version. `SHA` below is the complete 40-character commit ID.

```sh
dotnet build Tools/Director/KnowledgeGraph -c Release
dotnet Tools/Director/KnowledgeGraph/bin/Release/net8.0/KnowledgeGraph.dll SHA observe-learning village-hunger 9902
dotnet Tools/Director/KnowledgeGraph/bin/Release/net8.0/KnowledgeGraph.dll SHA observe-learning hunter-follow-wait 9903
dotnet Tools/Director/KnowledgeGraph/bin/Release/net8.0/KnowledgeGraph.dll SHA observe-learning village-hunger 9904
dotnet Tools/Director/KnowledgeGraph/bin/Release/net8.0/KnowledgeGraph.dll SHA measure-learning village-hunger 9902
dotnet Tools/Director/KnowledgeGraph/bin/Release/net8.0/KnowledgeGraph.dll SHA verify-learning RECEIPT TRUSTED_SHA256
python3 Tools/Director/KnowledgeGraph/verify.py Tools/Director/KnowledgeGraph/bin/Release/net8.0/KnowledgeGraph.dll EVIDENCE_DIRECTORY
```

The source binding is explicitly `BUILD_DECLARED`. The executable records its
actual DLL SHA-256. A declared commit or self-computed digest alone does not prove
source authenticity: retain the clean source/tree, build record and original DLL.
`verify-learning` first checks the supplied independent receipt digest, then runs
the real scenario again with that binary/revision and compares every receipt byte.
An attacker who changes the world, inputs, outcome, split or metadata and computes
a new matching digest still fails that replay comparison. Receipt reads are
bounded to 64 MiB from the same file handle. The verifier snapshots the observed
file length once and allocates only that length plus one byte; the extra byte
detects growth and a short read detects truncation. It never reserves the full
64-MiB quota for a small receipt. Missing required routing provenance,
unsupported scenario/seed groups and mismatching bytes fail with exit 2.
The small hunter receipt is also independently verified under a 32-MiB managed
heap limit; its original readback is retained. This bounds the managed-heap test,
not the process's total resident or native memory.

## Frozen scenarios, split and inputs

The split is constructed before any scenario executes and is the same in every
receipt. It includes the metric definitions and has its own SHA-256.

| Scenario | Seed | Partition | Actual permitted flow |
| --- | ---: | --- | --- |
| `village-hunger` | 9902 | Train | Standard village entry, arrival acknowledgement, 5,000 normal 100-ms ticks, natural hunger and legal camp-ration use. |
| `hunter-follow-wait` | 9903 | Validation | Standard village entry, personal Ilyan conversation, real road passage and full-health bear rescue, preserved delayed hit across cold load, recruitment, following, safe waiting, cold load and resumed following. |
| `village-hunger` | 9904 | Holdout | Approach Ilyan along the existing central lane, share one real player ration through the public `Help` interaction, walk back to the central entry, and observe recovery, normal need growth and later legal camp eating until 13,000 total ticks. |

Every NPC and adjacent episode of one scenario/seed stays in that partition. The
manifest additionally rejects a seed assigned to different partitions even under
different scenario names. There is no per-row random split. These are frozen
groups for future experiments; this delivery trains no policy. Replay protocol
`ashen.learning-replay-protocol.v2` binds three explicit input variants:
`idle-natural-hunger.v1`, `hunter-rescue-follow-wait.v1`, and
`ilyan-ration-help-then-natural-hunger.v1`. The first two retain their original
ordered inputs. The holdout changes actual inputs before any training: one
accepted ration-help interaction debits one provision and lets the existing owner
reduce Ilyan's hunger/fatigue, heal him and record his local trust/gratitude. The
player then walks away along the central lane so proximity-only `Observe` does
not mask his actual recovery and need actions. The
13,000-tick budget lets normal hunger grow again after the existing 400-point
reduction and requires Ilyan's actual later `Eat` outcome. Each village budget is
explicitly frozen in the receipt and dataset freeze. NPC properties are never
edited by the driver; the production interaction owns every change.

A prior replay with only a different village seed produced identical behavioral
rows. A distinct seed proves a different execution group, but does not by itself
provide unseen behavioral content. The verifier therefore also compares the
train and holdout decision contents after removing seed, NPC identity, ticks,
sequences, personal weights, trace text and source metadata. Its signature is
role, immediate feature values, effective legal/presence masks, actual action and
read-only shadow action. The holdout must contain new observation and decision
patterns and actual trust, gratitude and legal-mask differences at matching NPC
ticks. Repeated familiar patterns remain allowed and are counted explicitly.
Novel observations alone are insufficient: the verifier joins every actual
outcome to its original decision and separately compares role, immediate feature
values, legal/presence masks, actual action, effect kind and target relation/role.
Self targets normalize to `self`, so a new actor ID cannot fabricate novelty.
At least one holdout outcome must have a genuinely unseen labelled context;
numeric effect/resource differences are reported separately as well.
The report also isolates novel labelled occurrences within the train's tick range
and requires at least one there, so the longer holdout duration cannot be the sole
explanation for its labelled novelty.

`holdout-content-comparison.json` reports unique-pattern intersections, holdout
occurrences already seen in train, novel occurrences and aligned field changes,
plus the complete shared/novel counts for outcome-joined contexts and effects.
`dataset-freeze.json` and its SHA-256 bind the complete source/binary/protocol,
unchanged split membership, metric definitions, each actual input hash and each
dataset/receipt hash. A consumer must pin this complete freeze, not just the
split digest. This is one authored village ration-help variant; the report makes no
statistical independence or generalization claim and does not establish broad
held-out gameplay coverage.

Both scenarios initialize with the existing `CreateEntryProfile`, `EnterVillage`
and `EnableForge` path also used by `CampReplay`. The scenario then sends player
inputs through existing Core methods. It does not set NPC hunger, health,
position, memory, permission or cognition, inject enemies, or award progress.
The hunter route reaches the road through its actual quest and passage gates.
The bear starts with its normal 6,500 health. No living eligible companion combat
target remains on this selected route after rescue; the receipt reports that
coverage as unavailable. It never gives the hunter a fabricated target.

One capture-disabled run determines an ordered stream of actual player commands.
The capture-enabled run then replays exactly those commands without making new
adaptive routing decisions. `inputCanonical` contains the version, standard
initialization, scenario, seed and every `operation:A:B` input. `inputSha256` hashes
those exact UTF-8 bytes. `step` always means one existing 100-ms Core tick.

The two runs compare their initial saves/world hashes, every authoritative
post-input world hash, physical metric values, final world hash and exact final
save bytes. `authorityTrace` records input ordinal, global Forge tick, local world
tick and world hash after every input. Its SHA-256 is distinct from the captured
decision trace digest. The final save must pass the production loader and exact
save-string readback. Export must leave the final world and save unchanged.

`verify.py` launches two separate `observe-learning` processes for each frozen
group and compares their full bytes, then uses `verify-learning` for another fresh
replay. It independently parses the schema, recomputes all public hashes, checks
ordering/masks/origins/settlement uniqueness and verifies the actual metrics. The
existing CI already invokes this verifier and uploads its output directory; no
new workflow or execution service is required.

## Canonical dataset grammar

`dataset.canonical` is exact UTF-8 without a BOM. Each record concatenates
`length:value` fields followed by one LF. Length is the .NET string character
count (UTF-16 code units); emitted identifiers, numbers and traces in these
scenarios are ASCII. Numbers use invariant decimal spelling without whitespace or
leading zeroes. A length-prefixed field may contain punctuation without escaping.
The schema is `ashen.learning-evidence.v1` and its SHA-256 is lowercase hex.

The header fields, in order, are schema, full source revision, `BUILD_DECLARED`,
scenario, seed, input SHA-256, frozen split digest, partition, final world hash,
final save SHA-256, `unexecuted-alternatives=unknown`,
`canonical-event=only-if-proven`, and evidence scope. Real replay exports use
`scope=HOST_OBSERVED_REPLAY`. Explicit unit-test fixtures use
`scope=SYNTHETIC_FIXTURE`; they are not included in the exported real dataset.

One receipt holds one seed/scenario. Within it all decision rows sort by ordinal
NPC ID, decision tick and capture sequence, followed by outcome rows sorted by
ordinal NPC ID, originating decision tick, originating sequence and ordinal target
ID. Across the
frozen dataset groups, order is seed then ordinal scenario. Sequence is the
chronological host-capture ordinal, not a row number after sorting.

### Decision row fields

| Index | Field | Meaning |
| ---: | --- | --- |
| 0 | `decision` | Record type. |
| 1–2 | NPC ID, role | Stable authored/seeded identity and admitted archetype. |
| 3–5 | Tick, evaluated tick, sequence | Actual host execution tick, last controller evaluation tick, capture ordinal. |
| 6–7 | Actual action, shadow action | Numeric existing `ForgeAction` values. |
| 8–9 | Effective legal mask, present-feature mask | Intersection of host legality and admitted archetype permissions; available observations. |
| 10–12 | Controller ID, version, SHA-256 | Existing admitted controller provenance. |
| 13–14 | Reason, source owner | Existing controller reason and actual host decision method. |
| 15 | Immediate features | Fourteen integers in existing `Feature` enum order, captured before the action's effect. |
| 16–17 | Evaluated legal mask, evaluated features | Frame retained by the existing controller evaluation/continuity owner. |
| 18 | Personal weights | Existing 40 integers, action-major, four cognition nodes per action. |
| 19–20 | Actual trace, shadow trace | Existing canonical priority explanations. |
| 21 | Shadow kind | `shadow-utility-only` or `shadow-includes-admitted-network`. |

Every actual host execution is captured, including a held decision. Evaluation
counts are separate. Immediate observations can differ from the earlier evaluated
frame during an existing hold/hysteresis period; both remain visible. The observer
reads the actual local mind, never another NPC's inaccessible knowledge.

The shadow is a read-only evaluation of the same controller with the current
legal frame, excluding personal cognition and persisted action continuity. If an
already admitted controller contains a network, that is explicitly identified.
The supplied default scenario controllers have no such network. A shadow choice
gets comparison/agreement data only: `UNKNOWN_UNEXECUTED` outcomes, no success,
damage, resource or reward attribution.

### Outcome row fields

| Index | Field | Meaning |
| ---: | --- | --- |
| 0 | `outcome` | Record type. |
| 1–4 | NPC ID, decision tick, impact tick, sequence | Original captured decision and actual settlement identity. |
| 5–8 | Action, signed effect, effect kind, resource delta | Existing action and host-observed physical effect; units follow the effect kind. |
| 9–10 | Canonical event ID, event checksum | `unknown` unless the actual host proves a canonical event relation. |
| 11 | Target ID | Actual recipient of damage; acting NPC for its own recovery, need or position change. |

Kinds include actual health-point damage, hunger reduction, recovery and signed
approach/escape comparisons. These are physical measurements, not one universal
reward scale. Zero effect creates no outcome label; the decision remains in the
dataset. Only one nonzero outcome may settle a captured sequence for a particular
target. A real strike hitting both player and companion records both actual
recipients under the same originating decision. Repeating settlement for the same
decision and target is rejected. Damage without an explicit target fails export.
A delayed
effect uses the original committed action, not the most recently evaluated
alternative. Unsupported, duplicate, illegal, wrong-action, foreign, reported or
refuted causes are not accepted as physical outcome provenance.

Current physical hooks do not prove a specific canonical event relation, so all
event IDs/checksums are honestly `unknown`. A successful attack is not silently
equated with an unrelated remembered event. After a delayed-action save/load, the
same external recorder preserves the original decision sidecar. A fresh recorder
without that origin fails export when the real delayed effect arrives. The game
save never contains the recorder. Existing save cancellation rules are preserved.

## Baseline metrics and volatile measurements

The deterministic receipt reports the unchanged Utility/personal-controller
trajectory that actually ran. Scenario success is the named, checked predicate;
damage is summed actual positive HP loss per input; resource use is summed actual
debits without subtracting recovery. Accepted ration-help interactions are counted
separately from autonomous NPC consumption.
It also reports host executions, distinct
evaluated ticks per NPC, consecutive selected-action changes per NPC, captured
outcomes and shadow agreement count. Values of zero remain valid observations.

`measure-learning` executes a new real on/off pair and emits a separate
`ashen.learning-performance.v1` receipt tied to the deterministic receipt digest,
source, DLL, scenario and seed. Measurements wrap only `ArenaSimulation.Step`,
using the external monotonic stopwatch and allocated bytes on the current
managed thread. It records units, stopwatch frequency, framework, OS, process
architecture, processor count and measurement time. These volatile values never
enter a simulation input, the canonical dataset or a replay equality assertion.

The method is a single-process cold sequence, disabled then enabled, without
warmup. JIT, process scheduling and GC can affect it. It is an auditable baseline
for that execution, not a target-device performance result, statistical benchmark
or evidence that another policy would have performed better.

The unchanged historical `Tests/ForgeResearch` Guard regression remains in the
existing additional-evidence CI lane. Its full-domain neural and utility
admissions and the rejected partial-domain candidate are separate synthetic
controller research. Those cases and their timing never become NPC runtime
training rows. Preserve its original output alongside the complete Core run;
do not infer that it ran from this learning receipt.

## Output files and negative evidence

For each group, the existing verifier output directory receives independent
`replay-a.json` and `replay-b.json`, `readback.json`, `performance.json`, canonical
dataset/inputs/split, exact final save, authority trace and a SHA-256 file map.
The learning output root also contains the behavioral overlap report and complete
dataset freeze described above.
The verifier prints actual rejection diagnostics for bad trusted pins and
self-consistent mutations of source, binary, origin, world, split, dataset,
delayed action, duplicate settlement, foreign event, wrong target and shadow outcome labels.
Those hostile receipts are explicitly synthetic test inputs and are discarded
after the tests. Original successful replay outputs stay separate.

The managed evidence does not establish Unity rendering, Android execution,
physical tablet behavior or live player telemetry. Keep the candidate's native
Edit/PlayMode XML and target-build receipt with their own exact source/artifact
bindings.
