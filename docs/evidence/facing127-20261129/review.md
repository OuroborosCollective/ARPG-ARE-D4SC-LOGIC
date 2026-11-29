# Ashen Crypt – unabhängiger Quell-Nachreview der Angriffsrichtung

Redaktioneller Herkunftshinweis: Die folgenden Reviewtexte wurden vor dem nativen GREEN erstellt. `source-manifest.json` und `advice-readback.json` bezeichnen ihre ursprünglichen lokalen Prüfunterlagen. Die veröffentlichten Zuordnungen stehen hier in [source-bindings.json](source-bindings.json) und [neuro-readback.json](neuro-readback.json); der spätere tatsächliche Runtime-Ausgang steht in [native-readback.json](native-readback.json).

## Ergebnis und Bindung

**Kein blockierender Quellbefund für diese begrenzte Änderung.** Der Patch ist als Runtime-Projektion schlüssig; die native reparierte Ausführung bleibt zum Zeitpunkt dieses Reviews ausstehend. Dieser Bericht ist ein tatsächlicher ChatGPT-Spezialistenreview der gelesenen Quellen, keine erfolgreiche Entscheidung des Neuro-Regelberaters und kein Ersatz für Unity-GREEN.

- Geprüfter Codecommit: `c2759eeef20b36031cb7a2d324962190cf3f5fdc`.
- Geprüfter Git-Baum: `4afbfba1e8f122078928f9ff436d840593f0c425`.
- Elterncommit mit nativem RED: `eb1c534a4d18ec961eb0b68f58a3647007b97e80`.
- Ursprüngliche Spiel-Main-Basis: `90873d0cbf2ca222c497b4767eb5c4a25de898c3`.
- Vollständiger Commitdiff-SHA256: `d772aa6570d77ac6cf6e558f3ff8fb2755111b3aff7b481fa623645ca26a0be2`.
- Exakte Datei-/Blob-Bindungen: `source-manifest.json`. Der lokale Checkout war sauber; die Manifestdateien wurden ausdrücklich mit `git show <Codecommit>:<path>` gelesen.

## Tatsächliche Neuro-Konsultation

Der vorhandene Adapter wurde nach der Codeänderung tatsächlich ausgeführt. Er prüfte unverändert den bestehenden Pin, die drei gebundenen Architektur-/Katalog-/Quellenhashes und das tatsächlich installierte Image. `advice_combat`, `advice_core_logic` und `advice_testing` antworteten jeweils **ABSTAIN** mit `execution=NONE`, `authorization=NONE` und `SUPPLIED_ISSUE_NOT_INDEPENDENTLY_VERIFIED`.

Der tatsächliche Beraterstand ist `5451b6f8c8ff6aff1d430284eb9f8bbef856fcde`, Snapshot `ba60025778013f4beb6560069351457aa2036697f18e65520cf108d4c0092887`, Image `sha256:a8a97ce5aeba7d00c4386935672a7cfaadf3551ed0a3b99a1af253ed6defc210`. Er ist nicht der neue Codecommit. Seine drei deklarativen Quelldateien haben dieselben Hashes wie am geprüften Codecommit; daraus folgt keine Prüfung des neuen Produktionscodes.

Die Berater-API erhielt ausschließlich `snapshotId` und frisch über den GitHub-Connector gelesene Issue-Metadaten zu #127 und #48. Sie unterstützt in diesem Pfad keinen Diff oder Quellcode. Revision, Baum, Diffhash und Aufgabenbeschreibung in der äußeren Antwort sind ausdrücklich Aufruferkontext; weder Diff noch native RED-Ergebnisse wurden dem Berater untergeschoben. Der vollständige tatsächliche Input und die rohen Antworten sind in `advice-readback.json` erhalten.

Request `a605dd9026de44e8bd632dc7221e4eb7`, Execution `2c28d30be3824a59a859fe473cbf841d`, Exit 0, stderr 0 Byte; Command-SHA256 `5559b1710b4dfcc4324c686df539dff86b52e7c8ac06a26ee41c284387528d7b`. Keine Pinänderung, kein bezahlter Modellaufruf, keine Spielausführung durch diesen Beratungsaufruf. Der bereits vorhandene Offline-Adapter wurde verwendet; kein Dienst oder Workspace wurde angelegt.

## Combat-/Core-Review

`CombatActions.cs` besitzt weiterhin die einzige Aktionswahrheit. `StartSkillAction` akzeptiert die Richtung und startet Strike, HeavyStrike oder Ruin. `MovePlayerV2` aktualisiert die Blickrichtung bei einer dieser Angriffsarten nicht aus der Steuerbewegung. `EndAction` entfernt die laufende Aktionsart nach deren tatsächlichem Tickumfang. Diese Regeln sind durch den Patch unverändert.

Der neue v2-Zweig von `CombatFeelPresentation.HoldTargetFacing` liest genau diese drei Angriffsarten und projiziert `FacingXbp/FacingZbp` auf die Heldenrotation. Dadurch hängt die Dauer an der bestehenden Aktion statt an einer zweiten Zeitentscheidung in der Darstellung. Lange Startphasen, Haste-verkürzte Erholung, ein akzeptierter Angriff ohne Ziel und eine unterbrochene Simulationszeit verwenden denselben unveränderten Core-Vertrag. `Quaternion.LookRotation` arbeitet nur auf der visuellen Richtung; die Core-Werte werden nicht geschrieben.

Der Code führt keine neuen Trefferwinkel, Reichweiten, Zielauswahlen oder Ressourcenentscheidungen ein. Eine korrekt dargestellte akzeptierte Angriffsrichtung beweist nicht zusätzlich eine bislang nicht implementierte Trefferkegelregel. Das bleibt bewusst außerhalb dieser Änderung.

## Runtime-Review

`ArenaRuntime.UpdatePresentation` ruft `HoldTargetFacing` unmittelbar nach `AnimateActor` auf. Damit überschreibt die neue Projektion die vorherige bewegungsbasierte Heldenrotation noch im selben Darstellungspfad. Der Patch benötigt keine zweite Schleife, keinen zusätzlichen Inputpuffer und keinen verzögerten Tick.

Der v2-Zweig kehrt für alle Nichtangriffsarten zurück. Dadurch kann ein alter `_faceTargetUntil`-Wert nach Ende, Dodge, Guard, Drink oder Cast keinen beendeten Angriff weiter festhalten. GameOver erzwingt ebenfalls keine Angriffsrotation. Während einer Menüpause bleibt die unveränderte Core-Aktion die Quelle; die vergehende Unity-Darstellungszeit kann ihren Richtungsvertrag nicht ablaufen lassen. Der nichtleere Richtungsvektor wird vor `LookRotation` geprüft.

Die Legacy-Verzweigung behält dieselbe Bedingung `Time.time < _faceTargetUntil` mit demselben gespeicherten Zielvektor. Das frühe Null-Hero-Return ist zur bisherigen Nullprüfung äquivalent. Der Guard für `_game != null` verhindert eine neue Nullreferenz.

## Test- und Gegenprobenreview

Der gelesene native RED-Beleg ist an `eb1c534a4d18ec961eb0b68f58a3647007b97e80` vor und nach dem Lauf gebunden. Die tatsächlichen XML-Bytes besitzen SHA256 `6ce8d6d5e87cf9890f6de45bf695433ed45e6226cd7439fc099654e0d38bea3f`: fünf Fälle, zwei bestanden, drei fehlgeschlagen, null übersprungen, Prozess-Exit 2.

Die drei Fehler liegen an der beabsichtigten Grenze: späte Heavy-Startphase/Active/Recovery, akzeptierter Angriff ins Leere und Pause jenseits des alten Timers. In jedem Fehler fällt die gemessene Ausrichtung auf ungefähr null statt größer 0,99. Recovery-Dodge und der echte Legacy-Lauf bestanden bereits auf RED. Diese Verteilung belegt, dass die neuen Erwartungen den alten Darstellungsfehler tatsächlich sichtbar machen; sie beweist noch nicht die Reparatur.

Die neuen UnityTests rufen den bestehenden HUD-Inputpfad auf, warten auf tatsächliche ActionSequence/ActionKind/ActionTick und beobachten den realen Helden-Transform. Sie schreiben weder akzeptierte Blickrichtung noch Aktionszustand, Spielerleben oder Erfolgsresultat. Monsterpositionen und Angriffscooldowns sind offen deklarierte Szenenfixtures; `Time.captureDeltaTime=.05` ist der vorhandene kontrollierte Render-Testtakt, kein Geräte-Performancebeleg. Core-Ticks, Ressourcenverbrauch und Aktionsende werden tatsächlich beobachtet.

Der Heavy-Fall verwendet einen echten geladenen und ausgerüsteten Haste-Lootbeleg, prüft die 6/1/7-Timinggrenzen, alle drei Phasen, reale Bewegung sowie Freigabe nach genau 14 Ticks. Der Leerraumfall verlangt den echten ziel- und trefferlosen Impact. Der Pausenfall bindet Tick, ActionTick, WorldHash und Savebytes vor/nach Renderframes. Der Dodge-Fall prüft echte Bewegung und Ausdauerkosten noch vor Ablauf der alten 0,45 Sekunden. Legacy wird durch eine echte v1-Profilinstallation erreicht; es wird kein laufender v2-Zustand rückwirkend umetikettiert.

Der native GREEN-Lauf muss diese fünf Fälle an der reparierten Quelle wiederholen und die vorhandenen begründeten Regressionen mitprüfen. Ein eigenständiger nativer Ruin-, GameOver- oder Gerätefall ist durch die hier gelesene Fünfer-Gegenprobe nicht bewiesen; der gemeinsame Quellzweig wurde geprüft. Daraus entsteht kein allgemeiner Combat-v2- oder mobiler Abnahmeanspruch.

## Geprüfte Änderungsflächen

| Fläche | Tatsächlicher Umfang |
| --- | --- |
| Produktion / Runtime-Projektion | Eine geänderte Methode in `Assets/Scripts/Runtime/CombatFeelPresentation.cs` |
| Tests | Vier neue native Facing-Fälle; Legacy-Fall verwendet ein echtes v1-Profil; neue Unity-Metadatei |
| Core / Persistenz / Effekte | Keine geänderte Produktionsregel, kein Saveformat, keine neue Effektlogik |
| Steuerdokumentation | Sechs `.sdlc`-Dateien binden den vorhandenen Task an die begrenzte Fortsetzung; mobile/integration/QC bleiben ausdrücklich ausstehend |

Keine Produktionsdatei wurde durch diesen Review geändert. Keine externe Veröffentlichung, kein Kommentar und keine Logbuch-/Word-Mutation wurden ausgeführt.


---

# Fullstack independent diff review — c2759ee

Reviewed source: `c2759eeef20b36031cb7a2d324962190cf3f5fdc`, base `90873d0cbf2ca222c497b4767eb5c4a25de898c3`.

Intent: keep the hero's visible facing aligned with the already accepted Core attack until its actual end, with legacy facing behavior preserved.

## Blocking

None found in the reviewed source and regression design.

## Correctness and ownership

`Assets/Scripts/Runtime/CombatFeelPresentation.cs:127-145` reads `CombatV2`, `GameOver`, `ActionKind` and the existing integer facing fields. Its only write is the Unity hero transform rotation. Strike, HeavyStrike and Ruin match the Core's existing attack classification; pause does not advance the Core action, and a completed/cancelled/non-attack action returns without reusing the stale legacy timer. The guard prevents a zero-vector LookRotation. Core state, persistence, action timing, damage and authority remain unchanged.

`ArenaRuntime.UpdatePresentation` calls the method after ordinary displacement facing (`Assets/Scripts/Runtime/ArenaRuntime.cs:1488-1489`), so the new projection wins during attacks and ordinary movement resumes after release.

## Regression assessment

`CombatFacingRuntimeTests.cs` drives accepted actions and movement through the existing runtime/HUD queue. Enemy positions and cooldowns are declared scene fixtures, not fabricated runtime receipts. The heavy test samples late startup, active and Haste-shortened recovery, checks actual end tick, and observes free movement afterward. Additional cases cover a swing into empty space, menu pause with unchanged Core tick/hash/save bytes, and recovery cancellation into a real dodge. The retained legacy test now instantiates a real version-1 profile and performs accepted movement instead of assigning previous-player coordinates. Existing test names are preserved, and no assertion is removed to force a pass.

## Security and performance

No new service, endpoint, credential, external input, persistent storage, allocation loop or variable-size collection is introduced. The new per-frame work is a bounded enum check, one value-type vector and one rotation for an existing transform. No relevant web accessibility surface is changed.

## Verdict

APPROVE for this bounded source change. The acceptance behavior still requires the separate native Unity GREEN readback; this review does not assert that execution. Full issue #127 and the backlog run remain open. CI, Android build and device execution are separate boundaries.
