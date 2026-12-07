# CodeRabbit 5847cec3: Herkunft und Hauptworkspace-Abgleich

## Ergebnis und Umfang

Der veröffentlichte Auftrag [5847cec3-2172-4720-b53e-03521c15c4c6](https://app.coderabbit.ai/code/tasks/5847cec3-2172-4720-b53e-03521c15c4c6?source=coding_agent_task_list) ist bereits über [Nocode-PR #32](https://github.com/Ouroboros-Collective/Nocode-gitrepo-Studio/pull/32) und [ARPG-PR #243](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/243) in ARPG-main enthalten. Die sieben geänderten Code-, Test- und Datendateien wurden einzeln nachverfolgt. Ihre auftragsbezogenen Änderungen sind auch im laufenden Palisade-Haupteditor vorhanden.

Diese Runde ergänzt ausschließlich vier Dokumentationsdateien: diesen Bericht, das [Manifest](workspace-manifest.json), genau einen Memory-Eintrag und einen Nachtrag im vorhandenen Handoff. Sie importiert keinen weiteren Produktcode und führt keinen vollständigen Abgleich des älteren, lokal veränderten Editors auf main durch.

Die angemeldete CodeRabbit-Auftragsoberfläche war nicht verfügbar. Die Zuordnung beruht auf dem ausdrücklich benannten Quellbranch in PR #32, den realen Git-Objekten, dem übergebenen Archiv und einem aktuellen lesenden VPS-Abgleich. Eventuelle unveröffentlichte Änderungen innerhalb der CodeRabbit-Sitzung bleiben unbekannt.

## Revisionskette

| Oberfläche | Verifizierte Revision und Rolle |
| --- | --- |
| Nocode-Import | `e5fa7dc1aa22cb85f8a369a9f4c1427954774b68`, Basis des ursprünglichen Auftrags |
| CodeRabbit-Branch | `coderabbit/resume-totenhain-editor-pr/5847cec3`, Spitze `be55171ff97f4a3f3740582adc8ea1c0c13f5581` |
| Totenhain-Commit | `e620d9f993d61e95f79a81d6af61d3ae5f300de5`: leichtere Kunst, erhaltener alter Schrein, wiederholbare Builder |
| Eingabe-Commit | `be55171ff97f4a3f3740582adc8ea1c0c13f5581`: Wildwald-Eingaben über PlayerDevice |
| Nocode-PR #32 | Merge `7cd40192cdded9ecc03273a1d0fea9fc82af2bde`; übernimmt den ursprünglichen Auftrag und zusätzliche Arbeiten |
| Nocode-PR #33 / Archiv | `6ce989caea52938e4d798a16f5e5293780e26b73`, Rückweg aus Aschengrenze zum Hof |
| ARPG-main | `9ef9b1d2801cf607c47612430425dc8c06a6fdf8`, Merge von PR #243 einschließlich der Integrationsreparaturen |

Der ursprüngliche Auftrags-Commit ist Vorfahr von Nocode-main. Zwischen seiner Spitze und PR-32-Head `a3ec0668ebdbd94c20813ae93ffd7199fcc7e94f` änderte sich keine seiner sieben Code-/Test-/Datendateien. In ARPG wurden die Inhalte übertragen; die ursprünglichen Nocode-Commits sind keine Vorfahren von ARPG-main. Die Übertragung ist zusätzlich im [bestehenden Übertragungsbericht](../nocode-sync-20261206/acceptance.md) dokumentiert.

## Vollständiger Archivabgleich

Das am 6. Dezember bereitgestellte Nocode-main-Archiv hat SHA-256 `5c687c879a66dbab4c0d7248c6ca70ff41b56d638ec4e3034bbdb203f086933e` und 134.635.139 Bytes. Sein ZIP-Kommentar nennt `6ce989caea52938e4d798a16f5e5293780e26b73`.

Die Revision wurde nicht allein aus dem Kommentar übernommen: Alle 2.939 Dateiinhalte wurden mit Git-Blob-Hashes aus dem tatsächlich abgerufenen Baum dieser Revision verglichen. Ergebnis: 2.939 Übereinstimmungen, keine abweichende oder fehlende Quelldatei. Der Pfadcheck fand keine absoluten Pfade und keine `..`-Komponenten.

Gegen den sauberen ARPG-main-Checkout `9ef9b1d2801cf607c47612430425dc8c06a6fdf8` ergab der vollständige Bytevergleich:

| Vergleich | Anzahl |
| --- | ---: |
| Bytegleiche Dateien | 2.922 |
| Abweichende Dateien | 17 |
| Nur im Archiv vorhandene Dateien | 0 |
| Zusätzliche Dateien in ARPG-main | 3 |

Die 17 Unterschiede bestehen aus 15 C#-Dateien mit den späteren ARPG-Reparaturen sowie Memory und Handoff. Die drei zusätzlichen Dateien sind `Tests/CoreVerification/CourtCompanionTests.cs`, der bestehende Nocode-Übertragungsbericht und dessen Dateimanifest. Die abweichenden Dateipfade und beide SHA-256-Werte stehen im neuen Manifest.

Die ARPG-Reparaturen binden Schmuck an Welthash und Lade-Reihenfolge, schützen laufende Kampfschläge bei Ausrüstungswechseln, erhalten Begleiterzustände bei Hofreisen und binden Dorfaktionen sowie Fundstellen an den tatsächlichen Ort. Sie bleiben Bestandteil von main. Eine Kopie des älteren Archivinhalts über main würde diese Reparaturen entfernen.

## Die sieben Auftragsdateien im Haupteditor

Am 6. Dezember wurde der vom laufenden Unity-Prozess verwendete Palisade-Projektpfad mit Git und Dateihashes gelesen. Der Editor meldet Unity `6000.6.8f1`, Git-Basis `a029b0b2fe9a5f11ca2d2bd4a3f6b644f5b52fc6`, Branch `local/haupteditor-horizonte-schmiede-20261126` und lokale Änderungen. Dieser HEAD beschreibt allein deshalb nicht seine aktuellen Dateiinhalte. Der konkrete Hostpfad bleibt im privaten Arbeitskontext; die folgende Tabelle bindet die geprüften Quellflächen.

| Auftragsdatei | Originalauftrag → ARPG-main → Haupteditor |
| --- | --- |
| `Assets/Editor/Grabhain.cs` | Alle drei bytegleich |
| `Assets/Editor/OssuaryAuthoring.cs` | Alle drei bytegleich |
| `Assets/Editor/Threshold.cs` | Alle drei bytegleich |
| `Assets/Tests/EditMode/AschenwachtCourtArtTests.cs` | Alle drei bytegleich |
| `Assets/Tests/EditMode/PlayerDeviceTests.cs` | Alle drei bytegleich |
| `Tools/Art/aschenwacht/totenhain_grabgruppen.csv` | Alle drei bytegleich |
| `Assets/Scripts/Runtime/ResourceLandPresentation.cs` | Ursprünglicher PlayerDevice-Alias in beiden Zielständen vorhanden; ganze Dateien unterscheiden sich |

Der ursprüngliche Runtime-Fix fügt ausschließlich `using Input = AreArpg.UnityClient.PlayerDevice;` hinzu. In ARPG-main bleibt er erhalten. Gegen den Nocode-Quellstand ergänzt main außerdem die tatsächliche Dorfprüfung `!_game.IsVillage` bei der Wegweiser-Erzeugung. Der ältere Haupteditor hat darüber hinaus eigene Unterschiede. Die Dateihashes im Manifest kennzeichnen diese Zustände ausdrücklich getrennt.

Die Untersuchung prüft damit die Übernahme dieses konkreten Auftrags. Sie beweist weder einen sauberen Haupteditor noch dessen vollständige Gleichheit mit ARPG-main. Andere lokale Änderungen und private Kunst wurden nicht überschrieben; der Editor wurde nicht neu gestartet und kein Art-Builder ausgeführt.

## Tatsächlich zurückgelesene CI-Evidence

Der bestehende [main-Push-Lauf 47638392285](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/47638392285) wurde einschließlich Jobstatus und echtem Core-Log erneut gelesen. Er bindet exakt an `9ef9b1d2801cf607c47612430425dc8c06a6fdf8`, Versuch 1. Alle vier Jobs sind erfolgreich: Core, Chromium, Neural-Hub-Protokoll und das revisionsgebundene Offline-Image.

Im [Core-Job 146046824862](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/47638392285/job/146046824862) steht nach dem realen Lauf von `Tests/CoreVerification`: **27.816 deterministische Core-Assertions bestanden**. Der Log nennt außerdem 73 Preflight-Fälle mit einem Skip, also 72 bestanden, sowie 86 Director- und fünf Gateway-Tests. Dieser Readback ist keine neue lokale Testausführung.

Es gab in den vier Jobs keine übersprungenen Jobs oder Schritte. Innerhalb der Tests wurden jedoch Teile ausgelassen: die authored Mansion-Route und die Wildwood-Wachenkämpfe mangels privater Layoutdaten sowie ein Preflight-Fall für den lizenzierten Mansion-Eingang. Diese Abschnitte zählen nicht als ausgeführt.

## Prüfgrenzen und nächste Arbeit

- Keine neue native Unity-, Android-, Windows- oder Geräteprüfung in dieser Dokumentationsrunde. Die CI-Abfrage für die exakte main-SHA zeigte ausschließlich den oben genannten Workflow; sie belegt keinen nativen Unity-Lauf.
- Die historischen nativen Totenhain-Ergebnisse gehören zu den im damaligen Handoff genannten Editor-/Prefab-Hashes. Sie werden nicht auf den gesamten heutigen main-Stand übertragen.
- Der vorhandene Director-Statusaufruf mit erwarteter Quellrevision `9ef9b1d2801cf607c47612430425dc8c06a6fdf8` und Editor-HEAD `a029b0b2fe9a5f11ca2d2bd4a3f6b644f5b52fc6` lehnte mit `ASHEN_REVISION_MISMATCH` ab. Das ist keine bestandene Director- oder Runtime-Abnahme; seine Konfiguration wurde nicht umgebogen.
- Für den veröffentlichten Auftrag ist kein weiterer Codeimport erforderlich. Ein vollständiger Abgleich aller übrigen Haupteditor-Änderungen benötigt eine eigene, gesicherte Dreiwege-Zusammenführung samt nativer Prüfung. Die Daten dieser Runde reichen nicht aus, um diese übrigen Änderungen als erledigt zu erklären.

Die Dokumentation enthält ausschließlich die für diesen Abgleich notwendigen Revisions-, Hash- und Testergebnisse. Zugangsdaten, Rohprozessausgaben und private Asset-Inhalte gehören nicht zum PR.
