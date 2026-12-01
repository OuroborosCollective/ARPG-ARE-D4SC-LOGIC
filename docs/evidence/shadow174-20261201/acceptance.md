# Abnahme Issue #174 — Shadow-Evaluation Jäger/Dorf-NPCs

- Issue: https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/174
- Quell-SHA: `7c2979deba99406d4d0222d858a8580c29857500`
- Datum: 2026-12-01
- Gesamtentscheidung: **NO-GO für eine Aktivierung**; die opt-in Infrastruktur ist implementiert und belegt.

## R8 — an/aus verändert die Autorität nicht

**Implementierung.** `ShadowEvaluationRecorder` ist ein begrenzter, flüchtiger Beobachter. `ArenaSimulation.ShadowEvaluation` ist standardmäßig `null`, seed-gebunden und wird nicht serialisiert. Der Recorder wird nicht in `RecordOutcome`/`SettleCommittedOutcome` eingebunden. Ein Capture-Fehler setzt nur `Fault` und invalidiert den Export, nicht den Tick.

**Belege.**

- `shadow-village-does-not-change-authoritative-tick-0..29`
- `shadow-village-independent-replay-save-and-export-bytes-match`
- `shadow-hunter-does-not-change-authoritative-tick-0..59`
- `shadow-hunter-independent-replay-save-and-export-bytes-match`
- `shadow-save-load-does-not-change-authoritative-tick-0..19`
- Benchmark: in allen drei Läufen `identicalWorldHash: true`, `identicalSave: true`.

**Ergebnis.** Bestanden auf Core-/Host-Ebene. Zwei unabhängige Shadow-Läufe und ein ausgeschalteter Lauf erzeugen identische Aktionen, WorldHash und Savebytes; die Exportbytes der beiden Shadow-Läufe sind identisch.

## R9 — verbotene, leere, gleichständige, laufende und beschädigte Fälle

**Implementierung.** `ShadowCandidate.TryCreate` prüft Baseline, Kandidatenhash, Admission-Receipt, Netz, Archetyp, Aktionsraum, Timing und Versionen. `ShadowEvaluation.Evaluate` prüft den Ursprung: letzte Entscheidung, eingefrorener Frame, `LastTick == tick`, `EvaluatedTick == tick`, Baseline-Hash und Archetyp. Die Legalität wird mit dem bestehenden Evaluator-Mask erzwungen. Es wird nur `UtilityEvaluator.Evaluate` für den Kandidaten aufgerufen; die Baseline-Intent wird aus `actualDecision.Priorities` zusammengefasst, nicht neu entschieden.

**Belege.**

- `shadow-rejects-missing-baseline-controller`
- `shadow-rejects-damaged-hash`
- `shadow-rejects-missing-network`
- `shadow-recorder-rejects-empty-candidate-set`
- `shadow-forbidden-high-scored-action-cannot-win`
- `shadow-empty-mask-has-no-invented-proposal`
- `shadow-tie-preserves-strict-rule-order-and-reports-both-ties`
- `shadow-running-action-and-hysteresis-are-reported-without-redeciding`
- `shadow-substituted-frame-invalidates-export-not-the-authoritative-step`
- `shadow-missing-role-candidate-is-skipped-without-mutating-the-host`
- `shadow-pure-evaluate-does-not-mutate-decision-state`

**Ergebnis.** Bestanden. Fehlerfälle führen zu definierten Recorder-Fehlern oder einem ungültigen Export; der autoritative Tick bleibt unverändert.

## R10 — native Jäger-/Dorf-/Persistenzszenarien

**Implementierung.** Hooks in `StepForgeNpc` (Dorf inkl. Ration/Hunger) und `StepCompanion` (Jäger inkl. Folgen/Warten/Angriffsentscheidung). Der Recorder akzeptiert nur die drei bestehenden Host-Ursprünge und skippt fehlende Rollenkandidaten ohne Mutation.

**Belege.**

- `shadow-village-records-real-dorf-npc-candidate-differences`
- `shadow-hunter-records-follow-wait-attack-candidate-without-changing-state`
- `shadow-village-save-load-fixture-is-valid`
- `shadow-save-load-preserves-native-bytes-and-shadow-records`
- `shadow-hunter-death-fixture-captures-before-lethal-hit`
- `shadow-hunter-death-does-not-change-authoritative-death`
- `shadow-dead-hunter-reload-does-not-change-authoritative-tick-0..19`
- `shadow-dead-hunter-reload-keeps-death-and-native-bytes`
- `shadow-village-restart-save-bytes-match`
- `shadow-village-restart-does-not-change-authoritative-tick-0..19`
- `shadow-village-restart-preserves-native-bytes-and-shadow-records`
- `shadow-area-change-requires-new-explicit-opt-in`
- `shadow-area-change-does-not-change-authoritative-tick-0..19`
- `shadow-area-change-preserves-native-bytes`

**Ergebnis.** Bestanden auf Core-/Host-Ebene. Jäger-Begegnung/Folgen/Warten, Dorf-Ration/Hunger, Jäger-Tod/Reload, Dorf-Restart, Gebietswechsel und Save/Load sind als native Zwillingstests abgedeckt. Ein falscher Bericht/Widerruf wird nicht als feindselige Handlung eingeführt; die bestehende Berichts-/Wissenslogik bleibt unverändert. Ein Unity-Compile/Build und ein Gerätetest wurden nicht ausgeführt; diese Grenze wird nicht als Erfolg ausgegeben.

## R11 — Holdout-/Performancebericht, Hashbindung, No-Go

**Belege.**

- `core-verification.log`: `ALL PASS: 25676 deterministic core assertions`
- `shadow-benchmark-run1..3.json`: je 30 Wiederholungen, synthetische 1/10/50/100 Minds plus echtes 3-NPC-Dorf
- `shadow-benchmark-run*.err`: leer
- `shadow-benchmark-summary.json`: fixierte Schwellen, Mediane, `performanceGatePassed: false`, `qualityGatePassed: false`, `activationDecision: "NO-GO"`
- `wolfram-shadow-20261201.json`: Golden-Vektor, p95-Ratios, Bootstrap-Intervalle
- `code-sha.txt`: exakter Quell-SHA

**Performance-Gate FAIL.** Die synthetischen 10/50/100-Mind-Szenarien liegen mit Medianen von ca. +256 % bis +327 % (Guard) bzw. +290 % bis +323 % (Companion) weit über der 10%-Schwelle. Die zweite Evaluate-Allokation wächst von 504 auf 1800 Bytes pro Sweep (1 Mind) bzw. 50400 auf 180000 Bytes (100 Minds). Das echte 3-NPC-Dorf zeigt p95-Overheads von +123,0 %, +6,2 % und +0,3 %; der Median von +6,2 % liegt unter 10 %, aber die Streuung ist keine stabile Promotionsgrundlage. Die 5-ms-Budgetgrenze wird in den synthetischen Szenarien nicht als p95-Grenze eingehalten (z. B. Guard 100 Minds Shadow-p95 ca. 206 µs, aber die Baseline-p95 ca. 57 µs; die relative 10%-Grenze ist der harte Fail).

**Qualitäts-Gate FAIL.** #173 wurde als Overfit ohne kausale Policy-Überlegenheit abgelehnt (PR #195, Commit fb27457). Damit fehlt ein admissibler Kandidat für eine Holdout-Qualitätsbehauptung; es gibt keine +5-Punkte-Erfolgsdifferenz, keine gepaarte KI und keine Pflichtszenario-Verbesserung zu belegen. Es wird keine Qualitätsaktivierung vorgetäuscht.

**Aktivierung NO-GO.** Die Shadow-Evaluation bleibt standardmäßig aus und ist nur explizit pro Simulation zuschaltbar. Es gibt keine Änderung des 100-ms-Ticks, keine neue Authority, kein neues Save-/Quest-/Ökonomiesystem und keine Produktionsaktivierung.

## Restrisiken und offene Grenzen

- Die Performancezahlen sind Host-.NET-Messungen eines externen Harness, keine Unity- oder Android-Messungen.
- Drei Läufe sind deskriptiv; für eine Promotion wären mehr unabhängige Seeds und eine echte Holdout-Studie nötig.
- Die synthetischen Minds sind ein Skalierungsfixture, keine echten Welt-NPCs.
- Ein Unity-Compile/Build und ein Gerätetest stehen aus; die Core-/Host-Evidenz ersetzt sie nicht.
- Die Shadow-Infrastruktur bleibt ohne admissiblen Kandidaten bewusst inaktiv.

## SHA256-Bindung

| Artefakt | SHA256 |
|---|---|
| `code-sha.txt` | `91a13485a3128c96b21cd65cf035e6ce892c253592914c8fbf534af874082e2f` |
| `core-verification.log` | `25e9251733cf1cd6adcabd3f38a4d3f077c6959021790a65cc1ff130b10a85f0` |
| `shadow-benchmark-run1.json` | `a5b00fd8229b17fafd615ea2943e8d0eea986b9123f5e7808b89408de9042af1` |
| `shadow-benchmark-run1.err` | `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855` |
| `shadow-benchmark-run2.json` | `46f37787619aa27a3e351026eaed92d9e835e871f8bc475f62f1fb04a0b1244b` |
| `shadow-benchmark-run2.err` | `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855` |
| `shadow-benchmark-run3.json` | `4429943b5eb8bfbdafe02a38b611138d1e38cdd29ad72dfc57e6f70be347488f` |
| `shadow-benchmark-run3.err` | `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855` |
| `shadow-benchmark-summary.json` | `b4d233f738f26f30180055601a3491213da81960cc2e36cfbde6a4fe965285f9` |
| `wolfram-shadow-20261201.json` | `e6da41a756c70e271366c96a9f85184ab4ddfc8f6d7365b38ae0146e0310a077` |
