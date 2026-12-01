# Issue #174 — Shadow-Evaluation: Evidenz und No-Go

- Issue: https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/174
- Stand: 2026-12-01
- Quell-SHA: `7c2979deba99406d4d0222d858a8580c29857500`
- Entscheidung: **NO-GO** (Infrastruktur opt-in vorhanden, keine Aktivierung)
- Laufumgebung: Ubuntu 24.04.5 LTS, Arm64, 6 CPUs, .NET 8.0.34; Host-Load vor/nach den Läufen ca. 1,1–1,2.

## Zweck

Dieses Verzeichnis belegt die Umsetzung der opt-in Shadow-Evaluation für Jäger und Dorf-NPCs sowie die ehrliche Gate-Bewertung. Die Diagnose ist standardmäßig aus, verändert weder Entscheidung noch Welt, Savebytes oder Gewichte und ist nicht Teil des WorldHash. Ein Kandidat wird nur über den bestehenden Controller-/Admission-Vertrag geladen und mit `UtilityEvaluator.Evaluate` auf demselben eingefrorenen `ObservationFrame` ausgewertet. Es gibt keinen zweiten `Decide`-Aufruf und keine Feedbackschleife.

## Artefakte

| Datei | Inhalt |
|---|---|
| `code-sha.txt` | exakter Quell-SHA der Messung |
| `core-verification.log` | vollständiges CoreVerification-Protokoll (RED→GREEN, 25.676 Assertions) |
| `shadow-benchmark-run1.json` | Lauf 1, synthetische Skalierung plus echtes 3-NPC-Dorf |
| `shadow-benchmark-run2.json` | Lauf 2 |
| `shadow-benchmark-run3.json` | Lauf 3 |
| `shadow-benchmark-run*.err` | leere Fehlerströme der drei Läufe |
| `shadow-benchmark-summary.json` | Mediane, Schwellen, Gate-Entscheidung |
| `wolfram-shadow-20261201.json` | Wolfram-Golden-Vektor, p95-Ratios und Bootstrap-Intervalle |
| `acceptance.md` | Abnahme R8–R11 mit Belegen und Grenzen |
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
    > "docs/evidence/shadow174-20261201/shadow-benchmark-run$i.json" \
    2> "docs/evidence/shadow174-20261201/shadow-benchmark-run$i.err"
done
```

Die Messungen sind Host-.NET-Messungen eines externen Harness, keine Unity- oder Android-Messungen. Die 1/10/50/100-Mind-Szenarien sind synthetisch und ausdrücklich keine Welt-NPCs; das Dorf-Szenario nutzt 3 tatsächliche NPCs.

## Ergebnis

### Core und Verhalten

- `ALL PASS: 25676 deterministic core assertions`.
- R8: an/aus sowie zwei unabhängige Wiederholungen liefern identische Aktionen, WorldHash und Savebytes; Exportbytes sind identisch.
- R9: verbotene hochbewertete Aktionen, leerer legaler Aktionsraum, Gleichstand, laufende Aktion/Hysterese, fehlendes/beschädigtes Modell und fremder Frame werden deterministisch behandelt; der Recorder invalidiert höchstens seinen Export, nie den autoritativen Tick.
- R10: Jäger-Begegnung/Folgen/Warten, Dorf-Ration/Hunger, Jäger-Tod/Reload, Dorf-Restart, Gebietswechsel und Save/Load sind als native Core-Zwillingstests abgedeckt. Ein Unity-/Android-Gerätetest wurde nicht ausgeführt.
- Wolfram-Golden-Vektor: hidden `{7000,3000}`, attack `8500`, rest `10000`; der C#-Test `shadow-wolfram-golden-vector-q10000-nearest-away` besteht.

### Performance (3 Läufe, je 30 Wiederholungen)

Synthetische Skalierung, Median des p95-Overheads gegenüber Baseline:

| Rolle | 1 Mind | 10 Minds | 50 Minds | 100 Minds |
|---|---:|---:|---:|---:|
| Guard | -87,2 % | +255,9 % | +326,9 % | +261,1 % |
| Companion | +139,7 % | +290,4 % | +322,7 % | +302,3 % |

Allokation pro Sweep (Baseline → Shadow): 1 Mind `504 → 1800` B, 10 Minds `5040 → 18000` B, 50 Minds `25200 → 90000` B, 100 Minds `50400 → 180000` B.

Echtes 3-NPC-Dorf, p95-Overhead der drei Läufe: `+123,0 %`, `+6,2 %`, `+0,3 %`; Median p50 `7,319 µs` an vs. `5,481 µs` aus. In allen drei Läufen sind WorldHash und Save identisch; je Lauf 3301 Bewertungen und 3300 Kandidatenabweichungen.

### Schwellen und Entscheidung

Die Schwellen wurden vor der Holdout-Auswertung fixiert:

- 0 illegale Aktionen, 0 kausale Abweichungen
- mindestens +5 Prozentpunkte primäre Erfolgsquote
- keine Verschlechterung der Pflichtszenarien
- 95%-KI der gepaarten Erfolgsdifferenz > 0
- p95 des Entscheidungspfads höchstens 10 % über Baseline und höchstens 5 ms
- keine neue dauerhafte Allokation

**Performance-Gate: FAIL.** Die synthetischen 10/50/100-Mind-Szenarien liegen mit ca. +256 % bis +327 % weit über 10 %, und die Shadow-Auswertung erzeugt eine zweite Evaluate-Allokation. Das Dorf-Szenario ist mit Median +6,2 % zwar unter 10 %, aber die Streuung (`+0,3 %` bis `+123,0 %`) ist keine stabile Promotionsgrundlage.

**Qualitäts-Gate: FAIL.** Der Kandidat aus #173 wurde als Overfit abgelehnt; es existiert kein admissibler Kandidat für eine Holdout-Qualitätsbehauptung.

**Aktivierung: NO-GO.** Die Infrastruktur bleibt opt-in und standardmäßig aus. Es gibt keine Aktivierung, keine Änderung des 100-ms-Ticks und keine Erfolgsbehauptung für einen Kandidaten.

## Grenzen

- Drei Host-Läufe sind eine deskriptive Messung, keine unabhängige Holdout-Studie mit vielen Seeds.
- Die synthetischen Minds sind ein Skalierungsfixture, keine echten Welt-NPCs.
- Unity-Compile/Build und ein Gerätetest wurden nicht ausgeführt; die Aussagen gelten für die Core-/Host-Ebene.
- Die Dorf-p95-Streuung zeigt, dass selbst die kleine reale Szene ohne weitere Optimierung nicht promotionstauglich ist.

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
