# Issue #173 – Abschlussbelege auf dem veröffentlichten Quellstand

Stand 4. Dezember 2026. Die [erste Auswertung](../README.md) beruhte auf einem nicht committeten Pilot und kündigte Abschlussbelege auf einem veröffentlichten SHA an. Diese Belege liegen hier.

Quellstand: Main `f99fe0b87bbe918e4b48301818305b7bcb69e26b`. Die KnowledgeGraph-CLI wurde aus diesem Stand gebaut und meldet ihn als Build-Revision (`1.0.0+f99fe0b8…`). Dieser PR ändert nur Dateien unter `docs/` und `Memory.md`; die ausgeführten Quellen sind dieselben wie auf Main.

Umgebung: .NET SDK 8.0.318 (in Unity 6000.6.8f1 enthalten), Laufzeit .NET 8.0.21, Linux x64, 8 logische Prozessoren.

## Ergebnis

| Prüfung | Befehl | Ergebnis |
|---|---|---|
| Kandidat zweimal erzeugen | `KnowledgeGraph <SHA> train-controller`, zwei getrennte Prozesse | Beide Ausgaben byte-identisch, 5.473 Bytes, SHA-256 `dccd4db2b5f76d9df39000eea8d66b67460d8ea6e00de7c838788d1eb2916e8f` ([candidate.json](candidate.json)) |
| Echter Readback | `verify-controller candidate.json dccd4db2…16e8f` | Exit 0: frische Replays und Fit ergeben dieselben Bytes, `runtimeAdmitted: false` ([verify-genuine.txt](verify-genuine.txt)) |
| Falscher vertrauter Hash | `candidate.json` mit dem fremden SHA-256 `2d711642b726b04401627ca9fbac32f5c8530fb1903cc4db02258717921a4881` (SHA-256 von `x`) | Exit 2: `trusted candidate SHA256 mismatch` ([verify-wronghash.txt](verify-wronghash.txt)) |
| Manipuliert und neu gehasht | [candidate-tampered.json](candidate-tampered.json): `hiddenBias[0]` von 0 auf 1, mit seinem eigenen SHA-256 `7fc371af715a66c71ba1a0f931d993a55a48f9e7169044ca72867031e0971175` | Exit 2: `candidate mismatches source-pinned independent trainer and replay` ([verify-tampered.txt](verify-tampered.txt)) |
| Fremde Revision | `candidate.json` mit dem echten SHA-256, Revision `0000000000000000000000000000000000000000` | Exit 2: `Requested revision differs from the CLI build revision.` ([verify-otherrev.txt](verify-otherrev.txt)) |

| Core-Suite | `Tests/CoreVerification` | 26.137 Assertions bestanden, darunter 20 `offline173`-Prüfungen ([core-offline173.txt](core-offline173.txt)) |
| Historisches Guard-Experiment | `Tests/ForgeResearch` | Neural- und Utility-Admission je 1.722/1.722, Teil-Reparatur 21/24 und 1.366/1.681, Voll-Reparatur 1.681/1.681 ([forge-research.json](forge-research.json)) |
| Director / Preflight | `unittest` in `Tools/Director` und `Tests/Preflight` | 86 bzw. 73 Tests OK (ein Preflight übersprungen) |

Jede `verify-*.txt` enthält den vollständigen Befehl, den Exit-Status und die Ausgabe des Laufs.

Die Fehlerwerte im Kandidaten stimmen mit dem Pilot überein:

| Gruppe | Beobachtete Rast-Wirkungen | Native Utility | Kalibrierte Utility | Netz H2 |
|---|---:|---:|---:|---:|
| Training, Seed 9902 | 206 | 667000 | 157000 | 151468 |
| Validierung, Seed 9903 | 78 | 312000 | **0** | **3406** |
| Holdout, Seed 9904 | 80 | 230000 | 90000 | 83975 |

Das Netz ist auf der Validierung schlechter als die einfache kalibrierte Utility. Der Kandidat bleibt deshalb abgelehnt (`REJECTED_NO_CAUSAL_POLICY_SUPERIORITY`), nicht registriert und nicht automatisch befördert.

Laufzeitmessung `measure-controller` ([measure.json](measure.json)), ein Prozess, 10.000 Auswertungen je Kandidat: native Utility 1.815 ns und 440 B, kalibrierte Utility 1.547 ns und 440 B, Netz 2.879 ns und 536 B je Auswertung. Das sind flüchtige Werte aus verwaltetem Code auf dem VPS, keine Unity- oder Gerätemessung.

## Abnahme von #173

- R5 Ablehnung falscher Dimensionen, Reihenfolgen, Parameter und Bytes sowie Golden Vectors mit ±0,5/±1,5: die `offline173`-Prüfungen der Core-Suite und der Manipulations-Readback oben.
- R6 Gleicher Trainer und gleiche Eingaben ergeben denselben Integer-Kandidaten; Vergleich auf eingefrorenem Holdout; Überanpassung führt zur Ablehnung: erfüllt.
- R7 Das Guard-Experiment wurde erneut ausgeführt und wird nicht als Überlegenheitsbeleg verwendet: erfüllt.
- Noedify: begründetes No-Go in der [ersten Auswertung](../README.md#noedify-licence-and-compatibility-gate). Keine Fremdbytes im Repository.
- Keine produktive Aktivierung: `registeredAsActiveSpawnController: false`, `autoPromote: false`.

## Grenzen

Nichts davon lief in Unity, als APK oder auf einem Gerät. Die Zeitwerte gelten nur für diesen Prozess auf dem VPS. Es gibt keinen admissiblen Kandidaten für #175. Der Nachtrag im DOCX-Logbuch und im privaten Evidenz-Logbuch steht aus; die Übergabe dafür steht in `docs/evidence/quality-sky-20261116/logbook-handoff.md`.

## Prüfsummen

```
dccd4db2b5f76d9df39000eea8d66b67460d8ea6e00de7c838788d1eb2916e8f  candidate.json
7fc371af715a66c71ba1a0f931d993a55a48f9e7169044ca72867031e0971175  candidate-tampered.json
2610551e2237477c895013d7d89989aa820928b7abbe132be3fe49f32f20d29c  core-offline173.txt
aadd8f520a0f2e84578dba16e895fe101445ea25c0e802780a5293cd035fd123  forge-research.json
2689b05ec0fc8f4ae0e33175c24c0a5af5b4427e516845feaea01a603f8d25a4  measure.json
c5a622505eb39eea0b755f69157203de1c4a39b8435134347106f2f81a684012  verify-genuine.txt
f94ea582f3d63eaa90bc3483201ad70c31833e3e6bb34dc0e984fd4030e071e9  verify-otherrev.txt
5ca1a0f8fa441fae9fb3af99460685d85d59432616e23a56ccf12197429d3e4a  verify-tampered.txt
18487dca3555761cf65f25d0a3ac7fd8ee3b914bc071211bbe09f4c9470ba564  verify-wronghash.txt
```
