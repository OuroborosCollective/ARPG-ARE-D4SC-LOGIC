# Abnahme — Shadow-Rotation 3 von 100 Minds, Gate 13 %

- Datum: 2026-12-01
- Code-SHA: `b97cc830d712b3ea74811b1dfce408f5345164b4`
- Branch: `test/shadow-rotation-13pct`
- Änderung: Das bisherige 10-%-Performance-Gate wird für dieses Rotationsexperiment auf **13 %** angehoben. Die alten #174-Belege bleiben historisch bei 10 % und werden nicht rückwirkend umgeschrieben.
- Messumgebung: Ubuntu 24.04.5 LTS, Arm64, 6 CPUs, .NET 8.0.34; Host-Load 0,52–0,55.

## Gate-Definition

Gemessen wird der p95 der Batch-Mittelwerte pro Sweep. Ein Sweep entspricht einer Entscheidung jedes der 100 synthetischen Minds. Alle 100 Minds entscheiden in jedem Sweep; nur die ausgewählten Minds werden zusätzlich shadow-ausgewertet.

- **Shadow-Gate:** `shadowP95 / baselineP95 - 1 <= 0.13`
- **Recorder-Gate:** derselbe Vergleich für Entscheiden + Shadow-Auswertung + `ShadowEvaluationRecorder.Capture`, zusätzlich müssen Bewertungszahl und Fehlerfreiheit stimmen.
- **Kombiniertes Gate:** Shadow- und Recorder-Gate müssen beide bestehen.

Die Auswahl ist deterministisch: `selected[(sweep * sample + k) % 100]` für `k < sample`, ausschließlich auf dem Sweep-Zähler, nie auf Wanduhrzeit oder Zufall. Ein vollständiger Vorlauf wird verworfen, damit Tiered-JIT- und erste GC-Effekte nicht in den p95 gelangen.

## Ergebnis (5 Läufe, je 1.000 Sweeps)

| Rolle | Auswahl | Baseline p95 | Shadow p95 | Shadow-Mehrzeit | Recorder p95 | Recorder-Mehrzeit | Shadow-PASS | Recorder-PASS | Kombiniert |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Guard | 3/100 | 53,177 µs | 56,082 µs | **+4,83 %** (3,92–5,46) | 58,182 µs | **+8,47 %** (6,85–10,66) | 5/5 | 5/5 | **5/5** |
| Companion | 3/100 | 58,051 µs | 60,578 µs | **+4,35 %** (2,68–5,37) | 62,252 µs | **+8,43 %** (7,21–10,25) | 5/5 | 5/5 | **5/5** |
| Guard | 4/100 | 52,668 µs | 56,221 µs | +6,52 % (5,77–7,00) | 66,347 µs | +25,97 % (11,07–27,35) | 5/5 | 1/5 | 1/5 |
| Companion | 4/100 | 57,788 µs | 61,866 µs | +6,36 % (4,88–7,56) | 70,842 µs | +22,84 % (12,29–26,57) | 5/5 | 1/5 | 1/5 |

Werte sind Mediane der fünf Läufe; Klammern sind Min–Max der prozentualen Mehrzeit. Die absoluten p95-Werte sind ebenfalls Mediane.

**Ergebnis:** Die **3-von-100-Rotation besteht das kombinierte 13-%-Gate in allen fünf Läufen** für Guard und Companion. Der schlechteste Einzelwert liegt bei +10,66 % (Guard, Recorder), also noch unter 13 %. Die 4-von-100-Variante besteht zwar das Shadow-Gate, scheitert aber am Recorder-Gate; sie ist für den kombinierten Pfad nicht geeignet.

Je Rolle und Lauf wurden genau **3.000 von 3.000** erwarteten Recorder-Bewertungen erfasst, ohne Recorder-Fehler. Die 4-von-100-Variante erfasste 4.000 von 4.000.

## Einordnung

- Das 13-%-Gate ist eine ausdrückliche Owner-Entscheidung für dieses Rotationsexperiment. Es ist **keine** nachträgliche Aufweichung der #174-Abnahme: Die dortigen 10-%-Messungen und die NO-GO-Entscheidung bleiben unverändert.
- Die Rotation ist ein **Diagnose-Sampling**, keine Aktivierung. Es wurde kein Produktionscode, kein Unity-Code und keine Entscheidungslogik geändert.
- 3 von 100 Minds pro Sweep bedeuten bei 100 Minds: jeder Mind wird im Durchschnitt alle 33,3 Sweeps beobachtet. Bei 10 Sweeps/s sind das etwa alle 3,3 Sekunden pro Mind.
- Die 3-von-100-Rotation hält den Rechenpfad gleichmäßig; die zuvor diskutierte Variante „alle 100 Minds nur alle 1.100 ms“ hätte einen Burst mit weiterhin hohem p95 erzeugt.

## Grenzen

- Fünf Host-Läufe sind deskriptiv, keine unabhängige Holdout-Studie. Die Host-Last war niedrig (0,52–0,55), aber ein anderer Host kann andere Absolutwerte liefern.
- Die 100 Minds sind synthetische Skalierungs-Fixtures, keine echten Welt-NPCs.
- Der Recorder wurde nur bis `Capture` gemessen, nicht der Export. Der Export ist ein separater, einmaliger Diagnosepfad.
- Keine Unity-Editor-, APK- oder Gerätemessung; keine Aussage über Tablet-Framezeiten.
- Die 4-von-100-Variante ist nur Vergleichsmessung, nicht die Empfehlung.

## Reproduktion

```bash
cd /home/ubuntu/ARPG
export PATH=/home/ubuntu/.dotnet:$PATH
sha=$(git rev-parse HEAD)
dotnet build Tests/ForgeBenchmark -c Release
for i in 1 2 3 4 5; do
  dotnet run --no-build --project Tests/ForgeBenchmark -c Release -- \
    --shadow-rotation --sha "$sha" \
    > "docs/evidence/shadow174-rotation-20261201/rotation-run$i.json" \
    2> "docs/evidence/shadow174-rotation-20261201/rotation-run$i.err"
done
```

## SHA256-Bindung

| Artefakt | SHA256 |
|---|---|
| `code-sha.txt` | `617ce5a3cc0607dd3187eb06b84c3e81b3cf7e5bfd25897ee15b8f8e87b6f19b` |
| `benchmark-build.log` | `5a7463d21687c273e45ad54baf562b8ae6379cfe15d1d81766c72847b5b75508` |
| `rotation-run1.json` | `0de0249fa3e04187c0007bc02bc721bec5331666b1849e606be541546e8ab5ef` |
| `rotation-run1.err` | `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855` |
| `rotation-run2.json` | `c7fdda3b403e0afd7557c47dfe56e210debc2b03b86e140621f9489e7651fba6` |
| `rotation-run2.err` | `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855` |
| `rotation-run3.json` | `d3b9486045c4143c88654ac23925ee6aa32714bdbbc141791f64ab15b2cccb24` |
| `rotation-run3.err` | `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855` |
| `rotation-run4.json` | `04ca5fb7cb8f9d1658e3d5a4e94364d9eadcefa8ba1cbd5be0e8e9ced97d1791` |
| `rotation-run4.err` | `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855` |
| `rotation-run5.json` | `58d79f46fd4f8e7f60801b1c65858d8d559859a4f2e502031eae79d7e19a7541` |
| `rotation-run5.err` | `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855` |
| `p95-einzellaeufe.csv` | `6dea09fcfe0211a5fc2909704dec5b79478620f1156d2e42deae0e000f63ff0a` |
| `summary.json` | `e20b8a571fedd79d7a328b195b1418a5ef50ba404c785f4fb65ce806acbff42e` |
| `gate-13pct.json` | `7e09cf3edaf162e7c092e1cac292d6a30d09e7074fe4385357fc1cdd552178a8` |
| `harness.patch` | `e5ae37087be2fcf81efed052100c939af0958801cc809c5909fc33596a2bd3ed` |
