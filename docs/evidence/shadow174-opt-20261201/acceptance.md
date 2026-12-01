# Abnahme — Shadow-Evaluation #174, Optimierungspunkte 1 und 2

- Datum: 2026-12-01
- Quell-SHA (Code): `68553b96db8c3d13a40e4a946fcb9cf72b202e0b`
- Vergleichsbasis: `7c2979deba99406d4d0222d858a8580c29857500` (#174, PR #207)
- Umfang: Punkt 1 und Punkt 2 umgesetzt; **Punkt 3 nicht umgesetzt**.
- Laufumgebung: Ubuntu 24.04.5 LTS, Arm64, 6 CPUs, .NET 8.0.34; Host-Load 1,72–2,09 (Vorher-Läufe: 1,13–1,16).

## Punkt 1 — Kanonik und LINQ im Shadow-Pfad

| Änderung | Ort | Beleg |
|---|---|---|
| `ArchetypeDefinition.Canonical` wird einmal im Konstruktor berechnet | `ControllerRegistry.cs` | bestehende Archetyp-/Registry-Tests; `ALL PASS: 25682` |
| `ControllerArtifact.RulesCanonical` wird einmal aus der geordneten Regelliste gebaut und für `Canonical` wiederverwendet | `ControllerRegistry.cs` | Controller-Hash-/Manifest-Tests unverändert grün |
| Die Hysterese-Suche `FirstOrDefault(p => p.Action == state.Action)` ist durch eine direkte `foreach`-Suche ersetzt | `ShadowEvaluation.cs` | Hysterese-Äquivalenztest unten |

Der autoritative `UtilityEvaluator.Decide` wurde nicht verändert.

## Punkt 2 — Wiederverwendung der Baseline-Utility-Scores

`ShadowCandidate.CanReuseBaselineScores` ist nur dann wahr, wenn **beides** gilt:

1. Die Baseline hat kein neuronales Netz (`baseline.Network == null`), ihre Prioritäten sind also reine Utility-Scores.
2. Die geordnete Regelliste von Kandidat und Baseline ist kanonisch identisch (Aktion, Order, Basispriorität und alle 14 Gewichte).

Nur dann berechnet `ShadowEvaluation.Evaluate` die Kandidatenwerte als `priorities[action].Value + candidateNetwork[action]` mit `checked`-Arithmetik, striktem `>` und derselben Tie-/Reason-/Trace-Semantik. Das Kandidatennetz wird weiterhin real ausgewertet. In allen anderen Fällen — insbesondere bei abweichenden Regeln oder einer Netz-Baseline — läuft der vollständige `UtilityEvaluator.Evaluate`. `ShadowEvaluation.EvaluateReference` erzwingt für Tests immer den vollständigen Pfad. `CandidateTrace` wird im Fast Path erst bei Zugriff/Export erzeugt.

**Trade-off:** Der Fast Path verschiebt die volle Kandidatenauswertung vom Capture in den lazy `CandidateTrace`/`Canonical`-Zugriff. Ein Export rekonstruiert daher pro Zeile die vollständige Kandidatenproposal; die gemessenen Sweep-Gewinne sind Capture-Gewinne, keine Export-Gewinne.

**Nicht enthalten:** Netzwerkpuffer-Pooling/`EvaluateInto`, ein typisierter Recorder-Schlüssel, Recorder-Preallokation oder Chunking. Das ist Punkt 3 und wurde auf ausdrückliche Owner-Entscheidung nicht angefasst.

## Verhaltensbelege

| Prüfung | Ergebnis |
|---|---|
| `shadow-fast-path-matches-full-evaluator-on-guard-frame` | PASS — alle öffentlichen Felder, `Canonical` und `CandidateTrace` gleich |
| `shadow-fast-path-matches-full-evaluator-on-tie-and-order` | PASS — Gleichstand/Regelreihenfolge gleich |
| `shadow-fast-path-matches-full-evaluator-on-hysteresis` | PASS — laufende Aktion/Hysterese gleich |
| `shadow-same-action-space-but-different-rules-does-not-reuse-baseline-scores` | PASS — gleicher Aktionsraum allein genügt nicht |
| `shadow-different-rules-still-use-the-full-candidate-evaluator` | PASS — voller Pfad, korrekte Kandidatenaktion/-punktwert |
| `shadow-network-baseline-never-reuses-utility-scores` | PASS — Netz-Baseline fällt immer auf den vollen Pfad zurück |
| Mutanten-RED: `CanReuseBaselineScores = true` ohne Guard | FAIL `shadow-same-action-space-but-different-rules-does-not-reuse-baseline-scores`; Datei restauriert, finaler Lauf grün (`mutant-red.log`) |

Core gesamt: `ALL PASS: 25682 deterministic core assertions` (vorher 25.676; +6 neue Prüfungen).

## Regressionsstand

| Suite | Ergebnis |
|---|---|
| CoreVerification | 25.682 Assertions, ALL PASS |
| Preflight | 71 Tests, OK |
| Director | 78 Tests, OK |
| Unity/Android-Vertrag | statischer Vertrag PASS; Unity-Laufzeit **UNVERIFIED** |
| KnowledgeGraph-Build | 0 Fehler |
| ArtForgeVerification | 39/39 |
| FadenwerkJsonVerification | 4/4 |
| WorldForgeCoreVerification | 12/12 |
| FadenwerkValidatorVerification | 45/45 |
| ForgeSampleVerification | 109/109 |
| ForgeResearch | RC 0 |

Ein Unity-Editor-, APK- oder Gerätetest wurde nicht ausgeführt. Die Aussagen gelten für Core und den externen .NET-Harness.

## Performance nach Punkt 1 + 2

Drei Läufe, je 30 Wiederholungen; Median der Läufe. Vorher-Werte aus der #174-Evidenz auf `7c2979d`.

### 100 synthetische Minds

| Rolle | Baseline p95 | Shadow p95 vorher → nachher | Reduktion | Shadow-Allokation vorher → nachher | Reduktion |
|---|---:|---:|---:|---:|---:|
| Guard | 49,81 µs | 206,38 → 129,00 µs | 37,5 % | 180.000 → 96.000 B/Sweep | 46,7 % |
| Companion | 55,93 µs | 228,93 → 137,71 µs | 39,8 % | 188.800 → 100.000 B/Sweep | 47,0 % |

Recorder (Capture inkl. Decide) bei 100 Minds: Guard 115.777,6 B/Sweep statt 180.000 B (−35,7 %), Companion 120.577,6 B statt 188.800 B (−36,1 %). Die Recorder-p95-Werte enthalten in diesen Läufen einzelne GC-/Host-Ausreißer (bis ca. 2,25 ms) und sind deshalb nicht als stabile Latenzverbesserung belegt.

### Skalierung (Median, Shadow p95)

| Rolle | 1 Mind | 10 Minds | 50 Minds | 100 Minds |
|---|---:|---:|---:|---:|
| Guard vorher → nachher | 2,55 → 1,84 µs | 20,47 → 12,46 µs | 106,54 → 63,69 µs | 206,38 → 129,00 µs |
| Companion vorher → nachher | 2,80 → 1,92 µs | 22,65 → 19,16 µs | 115,68 → 68,69 µs | 228,93 → 137,71 µs |

### Echtes 3-NPC-Dorf

| Lauf | An p95 | Aus p95 | p95-Overhead | p50-Overhead | WorldHash/Save | Bewertungen |
|---|---:|---:|---:|---:|---|---:|
| 1 | 17,01 µs | 8,53 µs | +99,3 % | +41,8 % | identisch | 3301 |
| 2 | 8,44 µs | 6,64 µs | +27,2 % | +18,9 % | identisch | 3301 |
| 3 | 8,58 µs | 14,11 µs | −39,2 % | +8,1 % | identisch | 3301 |
| Median | 8,58 µs | 8,53 µs | +27,2 % | +18,9 % | identisch | 3301 |

Das Dorf-Szenario bleibt wegen weniger echter NPCs und Host-Ausreißern (Aus-p95 6,6–14,1 µs, einzelne Maxima bis 40,8 ms) keine stabile Promotionsgrundlage. Die Allokation liegt bei 3.035 B/Tick an gegenüber 2.421 B/Tick aus.

## Gate-Bewertung

**Performance-Gate weiterhin FAIL.** Das 10-%-p95-Budget bei 100 Minds beträgt nach den neuen Baseline-Messungen 4,98 µs (Guard) bzw. 5,59 µs (Companion). Nach 129,00/137,71 µs wären weitere ca. 96,1 %/95,9 % der Shadow-Sweep-Zeit einzusparen. Punkte 1 und 2 liefern eine klare, messbare Verbesserung, aber keinen Gate-Durchbruch; dafür wäre der ausdrücklich ausgeschlossene Punkt 3 (oder eine grundsätzlich andere Architektur) nötig.

**Aktivierung bleibt NO-GO.** Es gibt keinen neuen admissiblen Kandidaten und keine Holdout-Qualitätsbehauptung; die #173-Overfit-Bewertung ist unverändert.

## Grenzen

- Drei Host-Läufe sind deskriptiv, keine unabhängige Holdout-Studie; die Host-Last war mit 1,72–2,09 höher als bei den Vorher-Läufen (1,13–1,16).
- Die 1/10/50/100-Mind-Szenarien sind synthetische Skalierungs-Fixtures, keine Welt-NPCs.
- Keine Unity-/Android-Messung, kein Gerätetest, keine Aussage über Framezeiten auf dem Tablet.
- Punkt 3 wurde nicht implementiert und ist in keiner Kennzahl dieses Dokuments enthalten.
