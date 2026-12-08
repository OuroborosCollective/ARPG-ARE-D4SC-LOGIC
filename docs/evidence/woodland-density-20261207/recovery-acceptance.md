# Wildwald: Spielstandfamilien und Herkunftsgrenzen

## Ergebnis und Umfang

Auf Integrationsbasis `e31f50568cb23e05dc6ee3a0abec2178f51b1f2c` (Tree `20bedcbe47ebe3f2749c95ad043713293dd9d70b`) werden authentische historische Wildwald-Spielstände mit 24 Gegnern wieder gelesen. Die Prüfung von Feldschultern aus einem anderen Seed berücksichtigt zugleich die tatsächliche 16-/24er-Spielstandfamilie. Die bereits integrierte Kammweg-Revision, neue 24er-Durchläufe und die Fjord-Verträge bleiben erhalten.

Die gezielten nativen Regressionstests bestehen 15/15. Die vollständige öffentliche PlayMode-Suite des Laufs V30 auf dieser E31-Basis bleibt **fehlgeschlagen**: 247 Passed, 61 Failed, 61 Skipped, nativer Exit 2. Der spätere integrierte Lauf V31 auf Main `88692b90` (248 Passed, 61 Failed, 62 Skipped) steht im [Integrationsnachweis](main-886-acceptance.md). Der vollständige V30-Vergleich aller 354 bisherigen Fälle zeigt genau eine Verbesserung und keine neue Verdict-, Fehlermeldungs- oder Skip-Grundänderung. Die 15 neuen Fälle bestehen auch innerhalb dieser Gesamtsuite. Das ist der belegte Umfang der Regressionsaussage; eine fehlerfreie Gesamtanwendung wird nicht behauptet.

Die produktive Änderung umfasst ausschließlich `Assets/Scripts/Core/WoodlandState.cs` und `Assets/Scripts/Core/LootItem.cs`. Die [Quellbindung](public-source-binding.json) enthält alle 23 geänderten oder neuen Produkt-, Test-, Registrierungs- und Unity-Metadateien mit Hashes. Diese Dateien waren in Core- und nativer GREEN-Ausführung bytegleich; gebunden wurden insgesamt 3.213 Projektquelldateien. Dokumentation und der eine Memory-Eintrag wurden anschließend ergänzt.

## Ursache und Korrektur

Zwei historisch unabhängig entstandene Entwicklungen nutzten Header 3/4: der neue Kammweg mit 16 Gegnern und der ältere Wald mit 24 Gegnern. Der Header allein ist deshalb kein eindeutiger Familienschlüssel. Die Familie wird jetzt genau einmal aus dem Header und **allen serialisierten Gegnerzeilen einschließlich bereits toter Gegner** ausgewählt, bevor Layout, Positionen, Lebenspunkte, Cooldowns und Beute validiert werden.

| Layoutrevision | Gespeicherte Gegnerzeilen | Ohne ausstehende Feldschulter | Mit ausstehender Feldschulter |
|---|---:|---:|---:|
| 1, ursprünglicher Wald | 16 | 1 | 2 |
| 2, Kammweg | 16 | 3 | 4 |
| 1, historischer dichter Wald | 24 | 3 | 4 |
| 2, neue kombinierte Durchläufe | 24 | 5 | 6 |

Der Writer bewahrt diese Zuordnung. Der Reader probiert nach einem Inhaltsfehler keine andere Familie aus. Unbekannte Header, unpassende Header-/Zeilenzahlkombinationen, ungültige Parität und unzulässige Positionen bleiben abgewiesen. Bestehende Fjord-Parameter und Kartenprüfungen werden erhalten.

Im Fremdseed-Pfad von `LootItem` erzeugte die bisherige Prüfung stets ein erweitertes 24er-Layout. Dadurch konnten Belege für die zusätzlichen Gegner-IDs auch in einem historischen 16er-Zustand als gültige Ausrüstung erscheinen. Die Rekonstruktion verwendet nun `character.Woodland.Expanded`; der bestehende Indexguard bleibt erhalten. Die Regression enthält gültige gewöhnliche Altbelege, gleichseedige und fremdseedige Fälschungen sowie eine tatsächlich von einem historischen zusätzlichen Ritter erzeugte, aufgenommene und ausgerüstete Schulter über einen späteren Seed-/Layoutwechsel.

Es wurden keine Simulations-Ticks, RNG-Quellen, Gegnerwerte, Beutetabellen oder Layoutgeneratoren geändert. Die bereits genehmigte höhere Dichte bleibt bei neuen Durchläufen erhalten.

## Authentische historische Eingaben

Die positiven historischen Saves wurden mit den unveränderten ursprünglichen Schreibern erzeugt und von diesen selbst wieder gelesen. Der aktuelle reparierte Reader wurde nicht benutzt, um historische Eingaben zu erfinden.

| Herkunft | Unveränderter Writer-Commit | Familie |
|---|---|---|
| Legacy | `9ef9b1d2801cf607c47612430425dc8c06a6fdf8` | Layout 1 / 16 |
| Historischer main | `652db178d47a78fdc580fbafebc56f0fbca7083b` | Layout 2 / 16 |
| Historischer Dichte-PR | `f7050bcd7f37687d067f4c4c9483375d3b56da49` | Layout 1 / 24 |

Je Familie sind normale und ausstehende Schulter-Zustände enthalten. Eigener Roundtrip, Save-/Tokenbytes, Welt- und Replay-Bindung wurden an den ursprünglichen Schreibern geprüft. Zusätzlich wurde beim unveränderten historischen 24er-Writer ein Zustand mit acht tatsächlich besiegten Gegnern erzeugt: 24 serialisierte Zeilen, acht Tote, 16 Lebende. Die Testanordnung setzt Position und Lebenspunkte ausdrücklich; die Tötungen, Zustandsfortschreibung und Beute entstehen durch die echten alten Core-Aktionen. Diese Eingaben sind gekennzeichnete Testfixtures, keine Spielerdaten.

Ausgewählter Acht-Tote-Save: SHA256 `c22b3476e89b5eb0d40ccfb42514c1a95858b4b0b93f74f2612d625ed8017291`; Waldtoken: `c2ac9621de78794f876763b9dfcbac1a9e826f3437ebed72c2ce6d044b4297bf`.

## TDRRTD-Nachweise

| Ausführung | Tatsächliches Ergebnis | Öffentliche Ansicht |
|---|---|---|
| Vollständige Core-Baseline E31 | 30.297 PASS, Exit 0 | [Core-Baseline](public-results/core-baseline-e31.json) |
| Core-RED, historische Familie | Erster fachlicher Fehler nach 437 bestandenen Assertions | [Core-RED](public-results/core-red-e31.json) |
| Core-RED, Herkunftsgrenze | 385 Assertions: 353 PASS, 32 FAIL; alle 64 Paare ausgeführt | [Core-RED](public-results/core-red-e31.json) |
| Native vollständige Baseline V26 | 354 Fälle: 231 PASS, 62 FAIL, 61 SKIP; Exit 2 | [Native Baseline](public-results/native-v26-baseline.json) |
| Native Zielregression V28 vor Produktfix | 15 Fälle: 6 PASS, 9 FAIL, 0 SKIP; Exit 2 | [Native RED](public-results/native-v28-regression-red.json) |
| Native korrigierte Positivkontrollen V29, Produkt noch unverändert | 2 PASS, 0 FAIL, 0 SKIP; Exit 0 | [Positivkontrollen](public-results/native-v29-positive-controls.json) |
| Vollständiger Core-GREEN-Lauf | 31.526 PASS, Exit 0 | [Core-GREEN](public-results/core-green-e31.json) |
| Native Zielregression V30 | 15 PASS, 0 FAIL, 0 SKIP; Exit 0; 123,866 s | [Native GREEN](public-results/native-v30-regression-green.json) |
| Native vollständige Regression V30 | 369 Fälle: 247 PASS, 61 FAIL, 61 SKIP; Exit 2; 588,728 s | [Vollständige Regression](public-results/native-v30-full-regression.json) |

Die RED-Phase wird nicht pauschal als neun Produktfehler ausgegeben: sieben Fälle trafen die beiden Produktfehler; zwei neue Positivkontrollen verglichen zunächst einen alten Core-Container vor seiner regulären Runtime-Initialisierung. Vor jedem Produktfix wurden diese beiden Kontrollen auf den tatsächlichen Runtime-Checkpoint umgestellt und auf unverändertem Produkt separat erfolgreich ausgeführt. Die bisherigen vollständigen Checkpoint-/Beute-/Seed-/Wiedereintrittsassertions blieben erhalten. Ein vorheriger nativer Kompilierfehler des Testhelpers wurde ebenfalls vor dem Produktfix behoben: Die tatsächliche interne `LootOrdinal`-Eigenschaft wird über den vorhandenen Testzugriff gelesen, statt einen im getrennten Assembly unzugänglichen Direktzugriff zu verwenden.

Die regelmäßigen MOB-Collector liefen danach tatsächlich: `sdlc_test` mit 31.526 PASS, `sdlc_typecheck` mit null Fehlern und null Warnungen, `mobile_analyze` mit 72 PASS und einem ursprünglichen Skip wegen des nicht bereitgestellten lizenzierten Mansion-Eingangs. Die Core-Ausführung nutzte SDK 8.0.428 und eine echte Seccomp-Netzsperre. Der mobile SDLC-Taskname bezeichnet hier die Unity-Anwendung; daraus wird kein ausgeführter Android-/Gerätetest abgeleitet.

### Vorher-/Nachher-Vergleich

Der [vollständige Fallvergleich](public-results/native-v26-to-v30-comparison.json) verbindet alle 354 bisherigen Fälle über ihre vollständigen Namen mit dem Endlauf. Es fehlen keine bisherigen Fälle. `ExpandedWoodlandCreaturesAppearAndSurviveReload` ist der einzige bisherige Fall mit geändertem Verdict: Failed → Passed. Er prüft jetzt den korrekten neuen Header 5 zusätzlich zu Layoutrevision 2, Expanded-Zustand und 24 Gegnern. Alle 15 Ergänzungen sind Passed. Bei den übrigen ursprünglichen Fällen bleiben Verdicts, Fehlermeldungen und Skip-Gründe gleich.

Die 61 fortbestehenden Fehler wurden an den ursprünglichen Quellen eingeordnet: 27 betreffen die gemeinsame Capture-Anforderung an Skinned-Meshes, fünf die typisierte Audiobibliothek und 29 direkte Modelle, Rigs oder Geometrie. Die ursprünglichen Meldungen bleiben in den öffentlichen Fallansichten nachvollziehbar. Assertions hinter einem vorherigen Abbruch sind damit nicht bewiesen. Die 61 ursprünglichen Skips bestehen aus 17 Explicit- und 44 Ignored-Fällen; kein neuer Ignore wurde eingeführt.

## Was die nativen Tests tatsächlich belegen

Die Tests laufen im echten Unity-PlayMode mit `ArenaRuntime.Awake`, realem `SceneManager.UnloadSceneAsync`, neu erzeugten Test-Szenen und dem tatsächlichen Save-/Reload-Pfad. Sie prüfen historische Normal-/Pending-Saves, den acht-Tote-Zustand, Tod/Neustart für alle drei historischen Familien, echte Beuteaufnahme/Ausrüstung, Seed-/Layoutwechsel, neue Header 5/6 und Ablehnung gefälschter Ausrüstung an der Runtime-Ladegrenze. Ungültige primäre Savebytes werden durch die Fehlerbehandlung und den Pausepfad nicht überschrieben, solange kein gültiger Backup-Stand vorliegt (die Tests löschen die Backup-Schlüssel vor dem Laden; mit gültigem Backup darf die Runtime diesen laden und den ungültigen Primärstand beim Pausieren ersetzen); die verwendeten Präferenzschlüssel werden gesichert und wiederhergestellt.

Die Runtime-Adapter werden für kontrollierte Simulationsschritte im Test gezielt geführt. Es handelt sich um erzeugte Testszenen, nicht um einen Nachweis eines authored `.unity`-Szenenwechsels mit `LoadSceneAsync`, menschlicher Eingaben oder eines vollständigen manuellen Durchspielens. Es wird kein Physik-, GPU-Leistungs-, Tablet-, APK- oder Multiplayer-Erfolg daraus abgeleitet.

Unity-Version: 6000.6.8f1; Unity Test Framework: 1.8.0. Die tatsächliche öffentliche Darstellung lief mit Vulkan/LLVMpipe, 128-Bit-Vektorbreite, 720 × 405, Ultra und URP. Private Kunstpakete wurden nicht in den öffentlichen Kandidaten kopiert. Das getestete öffentliche Profil einschließlich seiner begrenzten generierten nativen Defaults wurde gebunden und nach den Läufen zurückgeprüft. Unity hat während der isolierten V30-Vorbereitung eine gemeinsame Defaultlayoutdatei selbst verändert; dieser Delta bleibt dokumentiert erhalten. Während GREEN, Gesamtlauf und anschließender Entfernung des eigenen GameView-Eintrags entstand kein weiterer gemeinsamer Layout-Delta. Es gab keinen globalen Reset und keine Rücksetzung auf einen älteren Layoutsnapshot. Der geöffnete Haupteditor wurde nicht neu gestartet; seine unveränderte Prozessidentität ist lediglich ein Betriebsnachweis, kein vollständiger Fehlerfreiheitsnachweis seines Projekts.

## Belegintegrität und Veröffentlichung

[PUBLIC-EVIDENCE.md](PUBLIC-EVIDENCE.md) erklärt die Auswahl unveränderter historischer Dateien und die ausdrücklich abgeleiteten öffentlichen Ergebnisansichten. Die privaten Originalprotokolle bleiben unverändert erhalten. Öffentliche Ansichten erhalten Original-SHA256, vollständige Fallnamen, Ergebnisse, Labels, Laufzeiten, Fehlermeldungen und Skip-Gründe; interne Hostpfade und Prozess-/Umgebungsdetails werden kenntlich entfernt. Eine solche Ansicht wird nicht als bytegleiches Original-XML bezeichnet. SHA256-Bindung der Rohdatei allein macht diese nicht öffentlich abrufbar.

Die Vertragskopien unter `public-contract` sind historische, nicht autoritative Kopien. Die tatsächlichen SDLC-Übergaben, unabhängigen Integration-/QC-Reviews, GitHub-CI und Merge-Entscheidung sind getrennte Aufzeichnungen. Dieser Beleg behauptet keine noch nicht erteilte menschliche Endabnahme. Rohdaten mit internen Betriebsdetails, private Assets, Zugangsdaten und das geschützte DOCX-Logbuch sind nicht Bestandteil dieser Veröffentlichung.

Wesentliche Originalbindungen:

- Core-GREEN-Record: `62840a7b69581ce202d33cbacd00a20fafe5c18319772d0379142d2aaa925161`.
- Native Baseline-XML: `ea0c7fbffd8df298763a0ff672ceb2ca562566ee6358abd2a61fa46c2ccbec2b`.
- Native Ziel-GREEN-XML: `fbe7cb9ae3cae7d6850373c1ea26b6ba9bdcdc0577a04da88f1fea32c1df4a35`.
- Native vollständige Regression: `57a034e06965ebefee058f27a5272f9c409842cd9b32766e929e9b6d0a6faa3a`.
