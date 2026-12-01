# Shadow-Rotation 3 von 100 Minds — Gate 13 %

- Datum: 2026-12-01
- Code-SHA: `b97cc830d712b3ea74811b1dfce408f5345164b4`
- Gate: **13 % p95-Mehrzeit gegenüber Baseline** (Owner-Entscheidung; vorher 10 %)
- Ergebnis: **3-von-100-Rotation besteht das kombinierte Gate in 5/5 Läufen** für Guard und Companion.

## Zweck

Dieses Verzeichnis belegt den Harness-Test einer deterministischen Rotation: Alle 100 synthetischen Minds entscheiden in jedem Sweep; nur 3 von 100 werden zusätzlich shadow-ausgewertet. Die Auswahl läuft per Sweep-Zähler (`selected[(sweep * 3 + k) % 100]`), nicht über Wanduhrzeit oder Zufall. Das 10-%-Gate aus #174 wird für dieses Experiment auf 13 % angehoben. Die alten #174-Belege bleiben unverändert historisch; die Anhebung ist keine rückwirkende Aufweichung der damaligen NO-GO-Entscheidung.

## Gate-Definition

Der p95 der Batch-Mittelwerte pro Sweep wird gegen die Baseline desselben Laufs verglichen. Das kombinierte Gate verlangt:

1. Shadow-Pfad `<= 13 %` Mehrzeit,
2. Recorder-Pfad (Entscheiden + Shadow-Auswertung + `Capture`) `<= 13 %` Mehrzeit,
3. exakte Bewertungszahl und keinen Recorder-Fehler.

Shadow-only und Recorder-only werden zusätzlich separat ausgewiesen. Die formale Definition liegt in `gate-13pct.json`.

## Ergebnis (5 Läufe, je 1.000 Sweeps)

| Rolle | Auswahl | Baseline p95 | Shadow p95 | Shadow-Mehrzeit | Recorder p95 | Recorder-Mehrzeit | Kombiniert |
|---|---:|---:|---:|---:|---:|---:|---:|
| Guard | 3/100 | 53,177 µs | 56,082 µs | **+4,83 %** (3,92–5,46) | 58,182 µs | **+8,47 %** (6,85–10,66) | **5/5 PASS** |
| Companion | 3/100 | 58,051 µs | 60,578 µs | **+4,35 %** (2,68–5,37) | 62,252 µs | **+8,43 %** (7,21–10,25) | **5/5 PASS** |
| Guard | 4/100 | 52,668 µs | 56,221 µs | +6,52 % (5,77–7,00) | 66,347 µs | +25,97 % (11,07–27,35) | 1/5 PASS |
| Companion | 4/100 | 57,788 µs | 61,866 µs | +6,36 % (4,88–7,56) | 70,842 µs | +22,84 % (12,29–26,57) | 1/5 PASS |

Werte sind Mediane der fünf Läufe; Klammern sind Min–Max. Die absoluten p95-Werte sind ebenfalls Mediane. Je 3/100-Lauf wurden genau 3.000 von 3.000 Bewertungen erfasst, ohne Recorder-Fehler.

**Empfehlung:** 3 von 100 Minds pro Sweep. Diese Variante hält den Rechenpfad gleichmäßig und bleibt mit dem schlechtesten Einzelwert von +10,66 % unter 13 %. Die 4-von-100-Variante ist trotz niedrigerem Shadow-Anteil wegen des Recorder-Aufwands nicht geeignet.

## Einordnung

- Das ist ein **Diagnose-Sampling**, keine Aktivierung. Es wurde kein Produktions-, Unity- oder Entscheidungslogik-Code geändert.
- Bei 100 Minds und 10 Sweeps/s wird jeder Mind im Durchschnitt alle 3,3 Sekunden beobachtet.
- Die frühere Idee „alle 100 Minds nur alle 1.100 ms“ hätte einen Burst mit weiterhin hohem p95 erzeugt; die Rotation verteilt die Last.
- Der Recorder wurde nur bis `Capture` gemessen, nicht der Export.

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

Der komplette Codeunterschied liegt in `harness.patch`; die Rohdaten in `rotation-run*.json`, die Einzelwerte in `p95-einzellaeufe.csv` und die Mediane in `summary.json`.

## Grenzen

- Fünf Host-Läufe sind deskriptiv, keine unabhängige Holdout-Studie. Host-Load 0,52–0,55; andere Hosts können andere Absolutwerte liefern.
- Synthetische 100-Mind-Fixtures, keine echten Welt-NPCs.
- Keine Unity-Editor-, APK- oder Gerätemessung.
- Die 13-%-Anhebung gilt nur für dieses Rotationsexperiment; die historischen 10-%-Belege bleiben unverändert.

## SHA256-Bindung

Die vollständige Tabelle steht in [acceptance.md](acceptance.md). Wichtige Werte:

| Artefakt | SHA256 |
|---|---|
| `code-sha.txt` | `617ce5a3cc0607dd3187eb06b84c3e81b3cf7e5bfd25897ee15b8f8e87b6f19b` |
| `summary.json` | `e20b8a571fedd79d7a328b195b1418a5ef50ba404c785f4fb65ce806acbff42e` |
| `gate-13pct.json` | `7e09cf3edaf162e7c092e1cac292d6a30d09e7074fe4385357fc1cdd552178a8` |
| `p95-einzellaeufe.csv` | `6dea09fcfe0211a5fc2909704dec5b79478620f1156d2e42deae0e000f63ff0a` |
| `harness.patch` | `e5ae37087be2fcf81efed052100c939af0958801cc809c5909fc33596a2bd3ed` |
| `acceptance.md` | `0f6dcd0b422c6f1e3738df380b059623af95a1dda308e57235211c376727b377` |
