# Abnahme — Shadow-Aktivierung 3 von 100, 13-%-Zone

## Umfang

Aktiviert die in PR #209 gemessene 3-von-100-Rotation als deterministische Standard-Sampling-Policy des opt-in Shadow-Observers. Keine Änderung an Entscheidung, Save-Format, World-Hash, Kandidatenpromotion oder Unity-Produktionscode.

**Code-SHA:** `257aea0e019c5e1d8c71c485d2c9140d3a3f77d4`
**Basis:** `e4360182ea26b81ea563d9a7eef942736fa3bc91`

## Implementierung

| Änderung | Datei | Nachweis |
|---|---|---|
| Neue reine Sampling-Policy mit `ThreeOfHundred` und `EveryTick` | `Assets/AshenCrypt/MemoryForge/Core/ShadowRotation.cs` (+ `.meta`) | Core-Tests unten; Unity-Metadatei mit eindeutiger GUID |
| Default-Rotation und expliziter Fixture-Modus am Host | `Assets/Scripts/Core/NpcForgeLearningEvidence.cs` | `shadow-rotation-default-is-3-of-100-and-fixture-is-explicit` |
| Wächter-Capture nur bei ausgewählter, frisch ausgewerteter Entscheidung | `Assets/Scripts/Core/NpcForgeBehavior.cs` | `shadow-rotation-activation-does-not-change-authoritative-tick-*` |
| Companion-Capture nur bei ausgewählter, frisch ausgewerteter Entscheidung | `Assets/Scripts/Core/NpcForgeCompanion.cs` | dieselben Zwillingsprüfungen |
| Vollbeobachtungsmodus für bestehende Äquivalenztests | `Tests/CoreVerification/ShadowEvaluationTests.cs` | `shadow-rotation-every-tick-fixture-bypasses-sampling-and-default-is-periodic` |
| Dorfbenchmark vergleicht Default, `EveryTick` und aus | `Tests/ForgeBenchmark/Program.cs` | `activation-run*.json` |

**Semantik.** `ShouldCapture` prüft zuerst `mind.DecisionState.EvaluatedTick == tick`; dadurch wird keine zwischengespeicherte Entscheidung erneut beobachtet. `IsSelected` teilt den ausgewerteten Tick durch das Controller-Intervall und vergleicht den Entscheidungsindex modulo 33 mit der stabilen FNV-1a-Phase der Mind-ID. Im regulären 3-Tick-Kadenz wird jedes Mind einmal pro 33 ausgewerteten Entscheidungen erfasst. Event-getriggerte Off-Cadence-Auswertungen können die Phase verschieben, weil `EvaluatedTick / DecisionInterval` keine separate Evaluationszählung ist. `EveryTick` überspringt die Prüfung und erhält die bisherige Vollbeobachtungs-Semantik für Fixtures.

## Verhalten

| Prüfung | Ergebnis |
|---|---|
| 100 Minds, je 33 reguläre Entscheidungen, `ThreeOfHundred` | 100 Captures, jedes Mind genau einmal |
| 100 Minds, 300 Dorf-Ticks, Default | 9 Evaluierungen |
| 100 Minds, 300 Dorf-Ticks, `EveryTick` | 301 Evaluierungen |
| 3-NPC-Dorf, 3.300 Ticks, Default vs. `EveryTick` | 99 vs. 3.301 Evaluierungen (3,0 %) |
| World-Hash Default vs. aus vs. `EveryTick` | identisch |
| Save-Bytes Default vs. aus | identisch |
| Recorder-Fehler | keine |
| Ungültige Fenster/fehlende Mind-ID | `ArgumentException` |

## 13-%-Gate

Drei `--shadow-rotation`-Läufe auf dem Code-SHA, je 1.000 Batches; Werte sind Mediane und Spannen der drei Läufe:

| Rolle / Sample | Shadow p95 | Recorder p95 | Kombiniert |
|---|---|---|---|
| Guard 3/100 | +4,46 % (4,22–4,61) | +8,25 % (7,65–9,83) | 3/3 PASS |
| Companion 3/100 | +6,11 % (4,37–7,20) | +8,79 % (7,88–10,27) | 3/3 PASS |
| Guard 4/100 | +6,26 % (6,07–6,97) | +23,78 % (8,84–25,17) | 1/3 |
| Companion 4/100 | +7,21 % (5,88–7,83) | +25,84 % (9,45–25,99) | 1/3 |

Jeder Lauf erwartet und erhält 3.000 (3/100) bzw. 4.000 (4/100) Bewertungen; keine Recorder-Fehler. Die 3-von-100-Variante ist die aktivierte beste Wahl. Die 4-von-100-Ausreißer nach unten sind Rauschen und keine stabile Eignung.

## Checks

| Check | Ergebnis | Log |
|---|---|---|
| CoreVerification | 25.988 ALL PASS | `core.log` |
| Preflight | 71 OK | `preflight.log` |
| Director | 78 OK | `director.log` |
| Unity-Vertrag | static PASS; actual runtime UNVERIFIED | `unity-contract.log` |
| ForgeBenchmark-Build | 0 Fehler | `benchmark-build.log` |
| Erster Testlauf (RED) | Compile-Fehler: `ShadowRotation`/`ShadowEvaluationRotation` fehlt | `red-initial-core.log` |
| Rotationstest (RED) | `shadow-rotation-3-of-100-captures-each-mind-once-per-33-decisions` FAIL | `red-rotation-core.log` |

## Grenzen

- Die 13-%-Aussage gilt nur für den synthetischen 100-Mind-Entscheidungspfad. Das 3-NPC-Dorf hat einen zu kleinen Nenner und zu viele GC-Spitzen für eine belastbare p95-Aussage; seine p95-Werte sind im Summary nur deskriptiv.
- Drei Aktivierungsläufe und drei Gate-Läufe sind deskriptiv. Die Fünf-Lauf-Evidenz aus `docs/evidence/shadow174-rotation-20261201/` bleibt die breitere Basis und wurde nicht verändert.
- Der Observer bleibt opt-in. Es gibt keinen admissiblen #173-Kandidaten; die Aktivierung ist eine Sampling-Policy, keine Kandidatenfreigabe.
- Kein Unity-Editor-, APK-, GPU- oder Gerätetest wurde ausgeführt.

## SHA256

| Datei | SHA256 |
|---|---|
| `activation-run1.err` | `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855` |
| `activation-run1.json` | `0c9bfb95ca0e25089913d28e86b3b3cbb93eceeafa41ab61dbc99e60329731f9` |
| `activation-run2.err` | `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855` |
| `activation-run2.json` | `ebc17dcc85a2a79549c86f8df245160a237a4ac68e6f98409175c48db151f359` |
| `activation-run3.err` | `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855` |
| `activation-run3.json` | `2676c9e44aa43b5ca30718d01871e0377bb23599a135b2c23508c60873c440e9` |
| `activation.patch` | `01af3216753d080f029c38d9ef9cd25c5c0b67cfc20d2f31bb7977fd4ddd143a` |
| `benchmark-build.log` | `1d2fca60f91d83dadf75ba67024d5d4517cc7f5982cde3170570bc60e39db746` |
| `code-sha.txt` | `ae984c49c60b01bb5b18f0845f614971a79af60627168cbb0e34d72d7f7587b9` |
| `core.log` | `98a1289f5cb7dec2465ef7f7f8f828929ec506e9936c8ec652bf27e90dbf9725` |
| `director.log` | `332fbc8f6e7e55ddad22a19c62e6873ee77e6f94d107df2aa9bc04ec474c1937` |
| `preflight.log` | `ebe99121360526ce53c0904202499fcf66c385e7e178b0a08492b51ce683b039` |
| `red-initial-core.log` | `49980de0fc4e5e42710e98972b7bc7586383841f493fb6fd1a9d6ad1c2cb4a61` |
| `red-rotation-core.log` | `3b63326cb4ee5b7d87935994bed6b47c30f154037ba0ab89cb74bd7827ca72c8` |
| `rotation-gate-run1.err` | `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855` |
| `rotation-gate-run1.json` | `7812b686a1b0744f1e899547c3c896f13900649224ea4c4a42d17e428b6acf36` |
| `rotation-gate-run2.err` | `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855` |
| `rotation-gate-run2.json` | `b9e3cb1408d1513364c3ffd5ea44eee8a054d68be134cfe7618d9be4a558008e` |
| `rotation-gate-run3.err` | `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855` |
| `rotation-gate-run3.json` | `c0086aecd31803f80e6416b7d103f22f7627f256c30159c0f6f77868caa5f8c0` |
| `rotation-tests.log` | `487f7b790850fb4b99320010f66564c50eae8791bf378d39232cdef77bf3d5c3` |
| `summary.json` | `e83ef776d6c764b8ed662b26e3e508c072a8a5ac7e44be5199666fa7009e1abb` |
| `unity-contract.log` | `876bf0e39c9ed2dbbf33db677736fc102272fbc596a174c1a84183b06fa71ab7` |
| `wolfram-coverage.json` | `27f391c63eb41e2746aef6c1d713a260d133a897bac76f6e85f519b33aafe8eb` |
