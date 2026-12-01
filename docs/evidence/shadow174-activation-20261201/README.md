# Shadow-Aktivierung 3 von 100 — 13-%-Zone

**Stand:** 2026-12-01
**Code:** `257aea0e019c5e1d8c71c485d2c9140d3a3f77d4` (`feat(memory-forge): activate deterministic 3-of-100 shadow rotation`)
**Basis:** `e4360182ea26b81ea563d9a7eef942736fa3bc91` (Merge von PR #209, 13-%-Gate und Rotationsevidenz)
**Grenze:** Managed-.NET-Hostmessungen; keine Unity-, Android- oder Gerätemessung.

## Was aktiviert wurde

Der opt-in Shadow-Observer erhält eine deterministische Standard-Sampling-Policy:

- `ShadowEvaluationRotation.ThreeOfHundred` ist der Produktionsdefault: **im regulären Entscheidungs-Kadenz ein Capture pro Mind alle 33 ausgewerteten Entscheidungen** (3 von 100 Entscheidungen). Event-getriggerte Off-Cadence-Auswertungen können die Phase verschieben; die 3-%-Rate bleibt das Langfristziel.
- Die Phase wird aus der stabilen Mind-ID (FNV-1a) und dem Entscheidungsintervall des Controllers berechnet. Es gibt keinen Zufall, keine Wanduhr und keine veränderliche Reihenfolge.
- `ShadowEvaluationRotation.EveryTick` bleibt ein expliziter Vollbeobachtungsmodus für diagnostische Fixtures und Äquivalenztests.
- `ArenaSimulation.ShadowRotation` ist standardmäßig `ThreeOfHundred`; die beiden Capture-Aufrufe in `NpcForgeBehavior` und `NpcForgeCompanion` prüfen die Policy vor dem Observer.
- Ohne angehängten `ShadowEvaluationRecorder` wird die Policy wegen der `ShadowEvaluation != null`-Kurzschlussprüfung nicht ausgewertet. Der Observer bleibt opt-in; es gibt weiterhin keinen admissiblen #173-Kandidaten und keine automatische Promotion.
- **Kadenzgrenze:** Die Phase wird aus `EvaluatedTick / DecisionInterval` abgeleitet. Bei einer event-getriggerten Zusatzauswertung zwischen zwei regulären Entscheidungen kann dieselbe Phase zweimal getroffen oder übersprungen werden. Eine exakte Zählung pro Mind würde einen zusätzlichen Evaluationszähler im `DecisionState` erfordern; die Dorfmessung enthält den regulären 3-Tick-Pfad.
- Entscheidung, Save-Bytes und World-Hash bleiben unverändert; die Policy steuert nur, ob der flüchtige Beobachter läuft.

## Messung im echten 3-NPC-Dorf

Drei SHA-gebundene Läufe von `--shadow-evaluation` auf `257aea0e`:

| Größe | Ergebnis |
|---|---|
| Evaluierungen mit Default-Rotation | **99** |
| Evaluierungen mit `EveryTick` | **3.301** |
| Verhältnis | **0,029991** (3,0 %) |
| Reduktion der Shadow-Evaluierungen | **97,001 %** |
| World-Hash identisch (Default vs. aus, Default vs. voll) | ja, in allen drei Läufen |
| Save-Bytes identisch | ja, in allen drei Läufen |
| Kandidatendifferenzen | 99 |
| Recorder-Fehler | keine |

Die p95-Werte des kleinen Dorfkörpers sind deskriptiv und **kein Gate**: Der Nenner liegt bei ca. 6,5–6,8 µs pro Tick, und GC-Spitzen dominieren. Die belastbare 13-%-Messung bleibt der synthetische 100-Mind-Entscheidungspfad.

## 13-%-Gate auf dem Aktivierungs-SHA

Drei zusätzliche `--shadow-rotation`-Läufe auf `257aea0e`, je 1.000 Batches:

| Rolle / Sample | Shadow-p95 | Recorder-p95 | Shadow-Gate | Recorder-Gate | Kombiniert |
|---|---|---|---|---|---|
| Guard 3/100 | +4,46 % (4,22–4,61) | +8,25 % (7,65–9,83) | 3/3 | 3/3 | **3/3 PASS** |
| Companion 3/100 | +6,11 % (4,37–7,20) | +8,79 % (7,88–10,27) | 3/3 | 3/3 | **3/3 PASS** |
| Guard 4/100 | +6,26 % (6,07–6,97) | +23,78 % (8,84–25,17) | 3/3 | 1/3 | 1/3 |
| Companion 4/100 | +7,21 % (5,88–7,83) | +25,84 % (9,45–25,99) | 3/3 | 1/3 | 1/3 |

Die 3-von-100-Rotation besteht das kombinierte 13-%-Gate in allen drei Läufen für Guard und Companion. 4 von 100 scheitert am Recorder-Gate; die einzelnen Ausreißer nach unten sind Rauschen, nicht eine stabile 4/100-Eignung.

## Checks

- Core: **25.988 ALL PASS**
- Preflight: **71 OK**
- Director: **78 OK**
- Unity-Vertrag: **static PASS; actual Unity runtime UNVERIFIED**

## Reproduktion

```sh
export PATH=/home/ubuntu/.dotnet:$PATH
sha=$(cat docs/evidence/shadow174-activation-20261201/code-sha.txt)
dotnet build Tests/ForgeBenchmark -c Release
dotnet run --no-build --project Tests/ForgeBenchmark -c Release -- --shadow-evaluation --sha "$sha"
dotnet run --no-build --project Tests/ForgeBenchmark -c Release -- --shadow-rotation --sha "$sha"
dotnet run --project Tests/CoreVerification/CoreVerification.csproj -c Release
python3 -m unittest discover -s Tests/Preflight
python3 -m unittest discover -s Tools/Director
python3 scripts/ci/unity_contract.py preflight
```

## Grenzen

- Die 13-%-Aussage gilt für den synthetischen 100-Mind-Entscheidungspfad des Harness, nicht für das 3-NPC-Dorf und nicht für Unity/Android.
- Drei Aktivierungsläufe und drei Gate-Läufe sind deskriptiv; die frühere Fünf-Lauf-Evidenz aus PR #209 bleibt die breitere Basis.
- Die Aktivierung ist eine Sampling-Policy, keine Kandidatenfreigabe. Ohne admissiblen #173-Kandidaten bleibt der Observer opt-in.
- Kein Unity-Editor-, APK-, GPU- oder Gerätetest wurde ausgeführt.
