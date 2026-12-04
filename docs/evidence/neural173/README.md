# Issue #173 – offline learning, controller candidate and Noedify decision

Dependency: the real GitHub merge and issue close of #172, merge `16a4b62c71687faed4ebedf3f58ba4b6cecc7bf8`. Issue #173 may now proceed; no product authority is changed by this task.

## Observed result / admission boundary

A small local offline integer fit on **real committed Core replays** produced a unique quantized controller candidate for Ilyan/Traveler Rest recovery only. Input groups were frozen before any fitting. Both a simple training-median calibrated-Utility comparator and a 2-hidden-unit neural residual were compared to unchanged native Utility. The neural candidate is **rejected for runtime promotion**: observed validation data are perfectly matched by the simple integer baseline while the neural candidate has nonzero error, and no counterfactual legal action outcomes exist. Improvement on train/holdout is NOT adequate evidence of better real NPC decisions.

| Frozen group | Real decisions | Observed Ilyan Rest outcomes | Native Utility residual absolute error | Simple calibrated Utility error | Neural residual error |
|---|---:|---:|---:|---:|---:|
| Train, village hunger seed 9902 | 15,000 | 206 | 667000 | 157000 | 151468 |
| Validation, hunter seed 9903 | 286 | 78 | 312000 | **0** | **3406** |
| Holdout, village hunger seed 9904 | 39,000 | 80 | 230000 | 90000 | 83975 |

These are sums of absolute **local recovery-magnitude** residuals measured in the defined Q10000 target units, not game wins/losses or a generalized reward. Native Utility residual is 0 by construction. The train and holdout histories contain many highly correlated `Rest` repetitions; no claim of statistically independent samples. Train's only actual `Eat` outcome and validation's zero `Eat` outcomes rule out a defensible general food-policy training set. The simple baseline is fitted to the train median, not a holdout-chosen constant. No neural promotion or registry mutation occurs.

## Noedify licence and compatibility gate

- Public product [Noedify - Easy Neural Networks](https://assetstore.unity.com/packages/tools/behavior-ai/noedify-easy-neural-networks-161940): Unity Asset Store shows free Extension Asset, version 1.0, dated 2020-02-10, original Unity 2019.2.14, 8.2 MB, Standard Asset Store EULA. Those are **store metadata**, not an installed package, compile or authorization proof.
- Unity's [official Asset Store licence FAQ](https://assetstore.unity.com/browse/eula-faq) and [EULA](https://unity.com/legal/as-terms) define extension per-seat restrictions and additional SDK/AI use limits. No logged-in owner entitlement, dedicated seat assignment, vendor source SHA, source licence grant to train, Unity 6000.6.8f1 compatibility compile, Dense matrix/Bias export/import test or vendor runtime CPU/GC measurement was verifiable. The limited local Unity package-cache scan returned no Noedify package; it does not prove that the account has never licensed it.
- **Decision: NO-GO for Noedify at this time.** It is not downloaded, imported, stored in the repository or attached to the main Editor. A later authorized, short-lived test can independently prove entitlement, package hash, API, Unity6 compile, precise Q10000 dense export, no dependency or licence leakage; until then no production Noedify claim. We use only existing open project C# source and our own fixed-grid offline trainer, no new API costs.

| Criterion | Native Utility (existing) | Integer-calibrated Utility | New H2 offline network | Noedify 1.0 |
|---|---|---|---|---|
| Source / maintenance | Existing reviewed Core | Existing Core-compatible candidate formula | New self-contained offline tool and unchanged C# inference | External 2020 vendor package unavailable |
| Observed validation recovery error | 312000 | **0** | 3406 | Unmeasured |
| Actual policy / reward superiority | Baseline only | Not established | **Not established: reject promotion** | Not established |
| Input/Output precision | Native Q10000 | Integer score | 14×2×10, exact Q10000 matrices, biases, hashes | Unknown import compatibility |
| CPU / allocations | Compare only source-bound managed receipts | Compare only managed receipts | Compare only managed receipts | Unknown (no fake benchmark) |
| Licence / seats | Existing code | Existing code | Existing code | Owner seat/SDK and AI-use rights unverified |
| Determinism / safe activation | Existing Runtime | Explicit separate gate required | Byte reproducible offline export, **inactive** | Unverified and inactive |

Exact current source SHA, full candidate file SHA, repeated independent verifier receipts, measured CPU/GC and all test counts must be finalized only after publishing this source to GitHub and rerunning on that committed SHA; earlier exploratory numbers are evidence of an uncommitted pilot, **not an immutable release**. Preserve all original RED/environment failures. Historical Guard research must be separately rerun; the 1722 finite admission cases neither prove neural superiority nor represent physical NPC training actions. Also no native Unity 6 or device run is inferred from real .NET tests. Links to the final receipts and independent readback are added as a distinct later file/commit when available.

Final receipts on the published source `f99fe0b8`: [final-20261204](final-20261204/README.md).
