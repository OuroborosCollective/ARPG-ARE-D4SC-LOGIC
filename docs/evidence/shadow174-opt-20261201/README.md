# Issue #174 Follow-up — Shadow-Evaluation: Punkte 1 und 2

- Issue: https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/174
- Stand: 2026-12-01
- Quell-SHA (Code): `68553b96db8c3d13a40e4a946fcb9cf72b202e0b`
- Vergleichsbasis: `7c2979deba99406d4d0222d858a8580c29857500` (#174, PR #207)
- Entscheidung: **Punkte 1 + 2 umgesetzt; Punkt 3 nicht umgesetzt; Aktivierung bleibt NO-GO**

## Zweck

Dieses Verzeichnis belegt die messbare Optimierung der opt-in Shadow-Evaluation nach der #174-Performanceanalyse. Punkt 1 beseitigt wiederholte Kanonik-Berechnung und die LINQ-Suche im Hysterese-Pfad. Punkt 2 verwendet die bereits vorhandenen Utility-Prioritäten der Host-Entscheidung wieder, wenn die Baseline reine Utility-Scores liefert und der Kandidat die exakt gleiche geordnete Regelliste behält; das Kandidatennetz wird weiterhin ausgewertet. Alle anderen Kandidaten verwenden unverändert den vollständigen Evaluator.

Punkt 3 — Netzwerkpuffer-Pooling/`EvaluateInto` und ein typisierter Recorder-Schlüssel — wurde auf ausdrückliche Owner-Entscheidung **nicht** implementiert. Die Infrastruktur bleibt opt-in und standardmäßig aus.

## Artefakte

| Datei | Inhalt |
|---|---|
| `code-sha.txt` | exakter Code-SHA der Messung |
| `core-verification.log` | vollständiges CoreVerification-Protokoll, 25.682 Assertions |
| `mutant-red.log` | RED-Beleg: ungeprüfter Fast Path lässt den Regelmengen-Test fehlschlagen |
| `benchmark-build.log` | Build-Protokoll des Benchmark-Harness |
| `shadow-benchmark-run1.json` | Lauf 1, synthetische Skalierung plus echtes 3-NPC-Dorf |
| `shadow-benchmark-run2.json` | Lauf 2 |
| `shadow-benchmark-run3.json` | Lauf 3 |
| `shadow-benchmark-run*.err` | leere Fehlerströme |
| `shadow-benchmark-summary.json` | Mediane, Vorher/Nachher-Reduktionen, Gate-Bewertung |
| `wolfram-shadow-opt-20261201.json` | Wolfram-Berechnung der Reduktionen und Restlücke |
| `acceptance.md` | Abnahme, Verhaltensbelege, Regressionen, Grenzen |
| `README.md` | diese Übersicht |

## Reproduktion

```bash
cd /home/ubuntu/ARPG
export PATH=/home/ubuntu/.dotnet:$PATH
sha=$(git rev-parse HEAD)

dotnet run --project Tests/CoreVerification/CoreVerification.csproj -c Release
dotnet build Tests/ForgeBenchmark -c Release
for i in 1 2 3; do
  dotnet run --no-build --project Tests/ForgeBenchmark -c Release -- \
    --shadow-evaluation --sha "$sha" \
    > "docs/evidence/shadow174-opt-20261201/shadow-benchmark-run$i.json" \
    2> "docs/evidence/shadow174-opt-20261201/shadow-benchmark-run$i.err"
done
```

Die Messungen sind Host-.NET-Messungen eines externen Harness, keine Unity- oder Android-Messungen. Die 1/10/50/100-Mind-Szenarien sind synthetische Skalierungs-Fixtures; das Dorf-Szenario nutzt 3 tatsächliche NPCs.

## Ergebnis

### Verhalten

- `ALL PASS: 25682 deterministic core assertions` (vorher 25.676; +6 neue Prüfungen).
- Fast Path und voller Referenzpfad liefern bei Guard-Frame, Gleichstand/Regelreihenfolge und Hysterese identische öffentliche Felder, `Canonical` und `CandidateTrace`.
- Gleicher Aktionsraum mit abweichenden Regelgewichten sowie eine Baseline mit Netz verwenden nachweislich den vollen Evaluator.
- Der temporäre Mutant ohne Guard (`CanReuseBaselineScores = true`) ist RED; danach wurde der Guard restauriert und die Suite ist wieder grün.
- Die Dorf-Zwillinge bleiben bytegleich: WorldHash und Save sind in allen drei Benchmarkläufen identisch, 3.301 Bewertungen und 3.300 Kandidatenabweichungen je Lauf.

### Performance (3 Läufe, je 30 Wiederholungen, Median)

| Rolle | 100-Mind-Baseline p95 | Shadow p95 vorher → nachher | Reduktion | Shadow-Allokation vorher → nachher | Reduktion |
|---|---:|---:|---:|---:|---:|
| Guard | 49,81 µs | 206,38 → 129,00 µs | 37,5 % | 180.000 → 96.000 B/Sweep | 46,7 % |
| Companion | 55,93 µs | 228,93 → 137,71 µs | 39,8 % | 188.800 → 100.000 B/Sweep | 47,0 % |

Recorder-Allokation bei 100 Minds: Guard 115.777,6 B statt 180.000 B (−35,7 %), Companion 120.577,6 B statt 188.800 B (−36,1 %). Die Recorder-p95-Zeiten enthalten einzelne GC-/Host-Ausreißer und werden nicht als stabile Latenzverbesserung behauptet.

Dorf, Median der drei Läufe: p50 `6,096 µs` an vs. `5,128 µs` aus (+18,9 %), p95 `8,583 µs` an vs. `8,534 µs` aus (+27,2 % wegen der Streuung der einzelnen Laufverhältnisse). Die Allokation liegt bei 3.035 B/Tick an vs. 2.421 B/Tick aus.

### Gate

**Performance-Gate weiterhin FAIL.** Bei 100 Minds erlaubt das 10-%-Budget 4,98 µs (Guard) bzw. 5,59 µs (Companion); nach 129,00/137,71 µs wären weitere ca. 96,1 %/95,9 % der Shadow-Sweep-Zeit einzusparen. Punkte 1 und 2 sind eine klare Verbesserung, aber kein Gate-Durchbruch. **Aktivierung bleibt NO-GO**, weil zusätzlich kein neuer admissibler Kandidat und keine Holdout-Qualitätsbehauptung vorliegt.

## Grenzen

- Drei Host-Läufe sind deskriptiv, keine unabhängige Holdout-Studie; die Host-Last lag mit 1,72–2,09 höher als bei den Vorher-Läufen (1,13–1,16).
- Keine Unity-Editor-, APK- oder Gerätemessung; die Aussagen gelten für Core und den externen .NET-Harness.
- Punkt 3 ist nicht implementiert und in keiner Kennzahl enthalten.
- Der Fast Path ist ein Capture-Gewinn: `CandidateTrace`/`Canonical` wird lazy erzeugt, sodass ein Export die vollständige Kandidatenproposal pro Zeile rekonstruiert.
- Die Recorder-p95-Ausreißer und die Dorf-Streuung zeigen, dass ohne Punkt 3 keine stabile Promotion möglich ist.

## SHA256-Bindung

| Artefakt | SHA256 |
|---|---|
| `code-sha.txt` | `5bcc6024e8da4610f9ddf16b660c2f048ace79f18e2de63d87e578862dd393d8` |
| `core-verification.log` | `6a60b73b012ee96ae61f8745788ed38d53425b8a6464e08d2b5d1ea0bbe714c5` |
| `mutant-red.log` | `939de00595fa0367ad9644b8d2562864b0ea0336ec4af5c4c95e82d6dba417cb` |
| `benchmark-build.log` | `87111570ca245a022f2535020288f7b288defefa72087463cd836cef9ea0e4b2` |
| `shadow-benchmark-run1.json` | `596c1092a1eb363c4d82ca86dad2a3eba3a60117fa0f5f5aa9a31c3ad8fe349b` |
| `shadow-benchmark-run1.err` | `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855` |
| `shadow-benchmark-run2.json` | `7f3cc710ab8352e3610ad6923f97f18c7b9e9bad289ca15496be2c1a605b1644` |
| `shadow-benchmark-run2.err` | `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855` |
| `shadow-benchmark-run3.json` | `6b10c74603b6151df637865e58cebc2f334397a9bb6d354cf11b30374a4389e4` |
| `shadow-benchmark-run3.err` | `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855` |
| `shadow-benchmark-summary.json` | `e670edc5a06472bc1b1bc9ee67ef4d742ba2a0929d11666998e9746dc2ea1131` |
| `wolfram-shadow-opt-20261201.json` | `54dd979a99789cf910c86a30139d40d2a125e37c964858af8ce11f1236e56530` |
| `acceptance.md` | `0c0873cabf098cd51764618c9fb7fcc0c5256dcf92e6659f41270d8d9826e47f` |
