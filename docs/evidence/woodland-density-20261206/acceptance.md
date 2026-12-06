# Wildwald: 24 Gegner in neuen Durchläufen

## Ergebnis und Herkunft

Die bisher unveröffentlichte Dichteänderung aus CodeRabbit-Task `5847cec3-2172-4720-b53e-03521c15c4c6` ist auf die ARPG-Basis `9ef9b1d2801cf607c47612430425dc8c06a6fdf8` portiert. Neue prozedurale Waldläufe zwischen Mühle und Aschenzoll erhalten 24 statt 16 Gegner. Bereits gespeicherte 16er-Läufe behalten ihre Generation und wechseln erst beim nächsten tatsächlich erzeugten Durchlauf zu 24. Das ist der prozedurale Story-Wald in Akt 8; die sechs festen Farm-Wachen der separaten Wildwood-Ausflüge werden nicht verändert.

Die erste Untersuchung des veröffentlichten CodeRabbit/Nocode-Stands ist in PR #244 dokumentiert. Die über Nocode PR32/PR33 nach ARPG PR243 gelangte Arbeit enthielt diese nachfolgende Dichteänderung noch nicht. Der anschließend vom Owner bereitgestellte Chatverlauf benannte die zusätzliche Arbeit. Vier entsprechende Dateien wurden im weiterhin vorhandenen Haupteditor gefunden und gehasht. Der frühere Fallback-Arbeitsbaum war nicht mehr vorhanden; sein historisches Test-XML blieb erhalten.

| Stand | Identität und Verwendung |
| --- | --- |
| Aktueller ARPG-Port | Basis `9ef9b1d2801cf607c47612430425dc8c06a6fdf8`; Branch `feature-woodland-density-recovery` |
| CodeRabbit-Arbeitsrepo laut Owner-Transkript | `repos/github.com/ouroboros-collective/nocode-gitrepo-studio`; die frühere CodeRabbit-Sitzung selbst ist hier nicht als aktiver Workspace verfügbar |
| Wiedergefundener Haupteditor | `are-arpg-village-palisade-clean-native-20261116`, Git-HEAD `a029b0b2fe9a5f11ca2d2bd4a3f6b644f5b52fc6`, mit eigener unveröffentlichter Arbeit |
| Früheres Fallback-Projekt | `ashen-totenhain-fallback-20261206`; beim Readback nicht mehr vorhanden |
| Native Prüfung dieses Ports | Frischer öffentlicher Checkout `ashen-woodland-integration-20261206` auf der oben genannten ARPG-Basis, ergänzt um genau die vier Core-Dateien und die PlayMode-Testdatei dieses Ports |

Das [Manifest der 14 Implementierungs- und Testdateien](implementation-product-manifest.json) hat SHA-256 `b77124095653ed11e6204ea0eb52fc93b65bad3cb6706b80d4be518c8e26d0d1`. Die spätere Dokumentation und die Veröffentlichungsmetadaten ändern diese Dateien nicht. Der veröffentlichte Commit muss anhand dieses Manifests und des vollständigen Git-Baums zurückgelesen werden; ein früherer Editor-Test wird nicht auf einen anderen Quellstand umetikettiert.

## Verhalten und erhaltene Verträge

Die alten Woodland-Tokens 1 und 2 werden weiterhin als 16er-Generation gelesen und geschrieben. Token 2 enthält den bereits bestehenden Nachweis einer noch nicht eingesammelten Feldschulter. Neue Läufe schreiben Token 3 beziehungsweise 4. Laden, Tod, Spieler-Neustart und die Rückkehr aus der Bärenhöhle erzeugen keinen zusätzlichen Lauf. Der bestehende Pfad für einen tatsächlichen neuen Durchlauf setzt die neue Generation ausdrücklich.

Die zusätzlichen Gegner haben IDs 216–223. Ihre Typen werden erst nach sämtlichen alten Layout- und Truhenentscheidungen aus dem deterministischen Layoutgenerator gezogen. Die ersten 16 Gegner, das Gelände, die Truhen und die bestehenden Beutefolgen werden gegen eine unabhängig aus unverändertem `main` gewonnene Referenz geprüft. Der 100-ms-Takt, die Kampfregeln, Schadenswerte und die Grenze zwischen Core und Projektion bleiben unverändert.

Eine vollständige Kopie der älteren Editor-Dateien hätte neuere Main-Verträge überschrieben. Der Port erhält deshalb insbesondere `SavedCooldown`/`TryReadSavedCooldown`, die Kodierung von Begleiter-Zielen, die Nordwechsel-Regel und `WeaponFlagsFit`. Der zusätzliche östliche Höhenweg und andere unveröffentlichte Haupteditor-Änderungen werden nicht mit diesem Feature nach Main übernommen.

Neue Token 3/4 benötigen diese aktualisierte Spielversion. Ältere Builds, deren Leser ausschließlich Token 1/2 kennt, können neue 24er-Spielstände nicht laden. Vorhandene alte Spielstände bleiben dagegen anhand der eingefrorenen Referenzen lesbar und bytegleich schreibbar.

## Zwei echte Regressionen beim ersten Port

Die globale Erweiterung zulässiger garantierter Herkunfts-IDs auf 216–223 öffnete im ersten Kandidaten zwei Ladewege, die die alte Basis zurückwies. Die Eingaben wurden für Basis und Kandidat bytegleich gehalten:

| Eingabe | SHA-256 | Basis `9ef9b1d` | Erster Kandidat | Korrigierter Port |
| --- | --- | --- | --- | --- |
| Offener garantierter Vorratsbeutel 216 in einem Legacy16-Lauf | `18c75f2ff23fa29d86982fd903843e5935c682cbac0f1ddad0291a12d097dc44` | Abgewiesen | Angenommen | Abgewiesen |
| Eingesammelte garantierte gewöhnliche Waffe 216, ohne Schulter-Award, in einem Legacy16-Lauf | `ff98a29eebd4fe44ec25ba94a31cfe1c7dd11dcc3ccb4ae014be74fce3a16ee3` | Abgewiesen | Angenommen | Abgewiesen |

Die [Vorrats-Gegenproben](supply-probe-baseline.log), [Ergebnisse des ersten Kandidaten](supply-probe-candidate.log), die zugehörigen unveränderten Saves sowie die [Inventar-Gegenproben](inventory-probe-baseline.log) und [Kandidaten-Ergebnisse](inventory-probe-candidate.log) liegen neben diesem Bericht. Die drei RED-Protokolle bleiben erhalten: [neue Dichte](woodland-density-red.log), [Vorratsgrenze](woodland-density-supply-red.log), [Inventargrenze](woodland-density-inventory-red.log).

Der Vorrats-Guard wird nach dem kanonischen Receipt-Parser und nach dem Laden des Woodland-State ausgeführt. Nur für die exakte aktuelle Waldfläche prüft er den tatsächlichen Gegner, dessen Tod, Art, Seed, Tiefe und Kill-Tick. Der Inventar-Guard verwirft ausschließlich die neu unmöglichen garantierten Herkunfts-IDs in einer weiterhin alten Generation. Legitime Belege aus einem früheren 24er-Seed bleiben bei einem späteren 24er-Lauf gültig. Allgemeine historische Receipts, die schon vorher zulässig waren, werden nicht nachträglich als neue Regression behandelt. Normale offene Item-Beute war bereits an das tatsächliche Waldroster gebunden; diese Ablehnung bleibt bestehen.

## Ausgeführte Prüfungen

| Prüfung | Tatsächliches Ergebnis | Nachweis |
| --- | --- | --- |
| Unveränderte Basis | 27.816 Core-Assertions bestanden | [Vollständiger Basislauf](baseline-core-complete.log), [Quellmanifest](baseline-source-manifest.json) |
| Eingefrorene Referenz | 128 Seeds und fünf echte alte Save/Token-Paare | [Referenzherkunft und Reproduktion](../../../Tests/CoreVerification/Fixtures/woodland-legacy-9ef9b1d-provenance.md) |
| Finaler Implementierungslauf | 29.926 Core-Assertions bestanden, 2.110 mehr als die Basis | SDLC `EVD-4cab06755b7bbe2d` |
| Build | Erfolgreich, 0 Warnungen, 0 Fehler | SDLC `EVD-08c41a4860103edb` |
| Preflight | 72 bestanden, 1 ausdrücklich übersprungen | SDLC `EVD-7897f4d1afb64136` |
| Prüfung nach Integration | Erneut 29.926 Core-Assertions, Build ohne Warnungen/Fehler, Preflight 72/1 | SDLC `EVD-662124360c90815e`, `EVD-f62fa98afa96f3d7`, `EVD-c3fe715eb9f2598d` |
| Unity 6000.6.8f1, endgültige Quelle und protokollierte Konfiguration | 2 PlayMode-Tests bestanden, 0 Fehler, 0 übersprungen; CLI Exit 0 | [Original-XML](native-config/woodland-density.xml), [Readback](native-config/readback.json) |

Die SDLC-Protokolle liegen unter [WOODLAND-20261206](../../../.sdlc/runs/WOODLAND-20261206/). Der einzige übersprungene Preflight ist `test_provisioned_entrance_has_verified_brick_materials_and_normal_import`, weil die lizenzierte Herrenhaus-Eingangskunst in diesem Checkout nicht provisioniert ist. Ein zwischenzeitlicher Variablennamen-Konflikt in zusätzlichen Tests bleibt als fehlgeschlagener Collector `EVD-d2c98697a6ace6bd` mit Exit 1 erhalten. Er wurde korrigiert und der echte vollständige Lauf erneut ausgeführt; der Fehler wurde nicht aus den Aufzeichnungen entfernt.

Die lokale SDLC-Policy verlangt deaktivierten Netzwerkzugriff. Da ein separater Netzwerk-Namespace in der Umgebung nicht verfügbar war, setzt [run_without_network.py](run_without_network.py) einen vererbten Linux-seccomp-Filter. Neue IPv4-, IPv6- und Unix-Sockets sowie die entsprechenden Netzwerk-Systemaufrufe und io_uring werden vor dem Collector mit `EPERM` blockiert und geprüft. Anonyme `socketpair`-Verbindungen für lokale Node-Kindprozesskommunikation bleiben erlaubt. Das Policy-Merkmal wird erst nach erfolgreicher Durchsetzung gesetzt; es ersetzt keine Durchsetzung.

### Native Laufzeit und Quellenbindung

Der abschließende Lauf fand am **6. Dezember 2026, 11:16:56–11:16:58 UTC** statt. XML-SHA-256: `ec4a16d2c3fd2ea85e6e2947c88acb97b9eedff82e5c6dfdaf73401487b167e9`.

- `ExpandedWoodlandCreaturesAppearAndSurviveReload` prüft alle 24 autoritativen Gegner und deren wirkliche Unity-Projektionen.
- `LegacyWoodlandCreaturesAppearAndSurviveColdReload` lädt einen unveränderten historischen Spielstand und prüft dessen 16 Gegner.

Beide Tests speichern über den ausgelieferten Pause-/PlayerPrefs-Pfad, zerstören die vollständige Szene und den alten Runtime-Adapter und laden eine neue Runtime. Geprüft werden Gegner-IDs, Anzahl, aktive sichtbare Instanzen, Positionen, Seed, Run, Tick und Woodland-Token. Die alte Runtime und ihre Projektionen müssen zerstört sein. Projektion darf weder Welthash noch gespeicherten Zustand verändern. Die Tests setzen keine Fake-Runtime an die Stelle des ausgelieferten Adapters.

Vor dem Start wurden alle **2.942 getrackten Dateien** des Testprojekts gehasht. Das [vollständige Manifest](native-full-source-before.json), SHA-256 `99718137e66ae4328db8cae82b7cff061dfe3c43ee6101db0c6a624b18cab571`, wurde lokal unabhängig aus der exakten Git-Basis plus den fünf Änderungen rekonstruiert und ist byteidentisch mit dem VPS-Manifest. Die tatsächlichen Core-, Runtime- und Test-Assemblies sind im Readback ebenfalls gehasht.

Unity serialisierte während des Imports drei Plattformfelder in `ProjectSettings.asset`: Leerraum bei den weiterhin leeren Feldern `ps4NPTitleSecret` und `metroCertificatePassword` sowie einen generierten Wert für `ps4Passcode`. Die [vor der Wiederherstellung erfasste Feldliste](native-config/readback-before-restore.json) benennt nur Feld, Änderungsart, Leerstatus und Hash; sie veröffentlicht keinen generierten Wert. Keine andere getrackte Datei änderte sich. Nach dem Lauf wurde ausschließlich diese Einstellungsdatei der isolierten Testkopie auf ihren ursprünglichen Inhalt zurückgesetzt; danach stimmen alle 2.942 Datei-Hashes wieder überein. Das ist ausdrücklich keine Behauptung, dass die Einstellungsdatei während des Tests bytegleich war. Der vorherige erfolgreiche Lauf mit XML `7e00f263…` bleibt unter [native/](native/woodland-density.xml) erhalten.

## Flächen und Grenzen

| Fläche | Änderung oder belegte Grenze |
| --- | --- |
| Produktion/Core | Vier C#-Dateien: Layout, generationserhaltender State, Herkunfts-/Indexprüfung, aktuelle Vorratsbelege |
| Persistenz | Alte Token 1/2 erhalten; neue Token 3/4; keine Änderung des globalen Save-Containers oder bestehender Main-Kampfverträge |
| Runtime-Projektion | Kein neuer produktiver Projektionscode; zwei native Tests prüfen den bestehenden Adapter und echte Unity-Objekte |
| Tests | Unabhängig eingefrorene Referenz, alte/neue Generation, Wechsel, RNG/Beute, Fälschungsgrenzen, native Kaltladewege |
| Effekte | Keine neue externe Wirkung im deterministischen Core; keine neue Uhr oder ungesäte Zufallsquelle |
| Private Kunst | Kein PrivateArt-/Store-Paket veröffentlicht; der native öffentliche Checkout nutzt die vorhandenen produktiven Ersatzdarstellungen |

Der öffentliche Unity-Lauf ist kein Nachweis für die private Kunst, Tablet-Leistung, einen Android-Build oder die vollständige EditMode-/PlayMode-Suite. Das XML enthält die erwartbare Meldung zur fehlenden privaten Glockenträgerinnen-Ausstattung. Die historische Fallback-Prüfung mit einem bestandenen Test war ohne vollständige Quellbindung erhalten und zählt nicht als Nachweis dieses Ports.

Der ältere Haupteditor besitzt weitere unveröffentlichte Änderungen. Sein zusätzlicher PlayMode-Kontrolllauf wurde ohne Ergebnis abgebrochen; er meldete danach wieder `ready`, PlayMode `stopped`, keine fehlgeschlagene Kompilierung und dieselben Quellen. Beim Abbruch meldete MightyDevOps erneut einen schon vorher vorhandenen beschädigten Unity-Artefaktverweis. Eine anschließende kleine Script-eval-Probe erreichte ebenfalls ihr Zeitlimit. Daraus wird weder ein bestandener Haupteditor-Test noch eine bewiesene Ursache des Zeitlimits abgeleitet. Die beiden Guards wurden am 6. Dezember, 11:25:20 UTC, gezielt in diesem Workspace übernommen. Vorher bestanden eine separate Kompilierung mit seinen unveränderten Compileroptionen und eine echte Ausführung derselben sieben Save-Proben gegen Original und Kandidat: fünf gültige Altstände bleiben bytegleich, beide Fälschungen werden erst durch die Korrektur abgewiesen. Neuer Zustand bleibt 24. [Separater Offline-Nachweis](primary/offline-verification.json), [genaue drei zusätzlichen Code-Stellen](primary-guard-port.patch) und [gesicherte Anwendung mit Vorher-/Nachher-Hashes](primary/source-application.json). Der Vergleich aller 87 Core-Quellen bestätigt genau zwei geänderte Dateien; die 85 anderen bleiben unverändert. Die [tatsächliche Unity-Neukompilierung](primary/compilation-readback.json) ist abgeschlossen: `failed=false`, keine Compilerfehler, Editor `ready`, PlayMode `stopped`, Code-Load-Zähler 259→260. Die neue Core-DLL hat SHA-256 `885fbd7c5e9997ca72cecd0f0f65c7f5754f2d7f14a76905f5fe97450b1bc3b6`. Die aktuelle Console meldet 0 Fehler und 181 Warnungen; das ist keine vollständige Qualitätsabnahme der älteren privaten Umgebung. Die anschließend unverändert kopierte, tatsächlich vom Editor erzeugte DLL wurde mit derselben ausführbaren Probe nochmals separat ausgeführt: [Originalergebnis](primary/offline/live-after/result.json), Exit 0, alle fünf gültigen Altstände mit 16 Gegnern bytegleich, beide Fälschungen abgewiesen, neuer Zustand mit 24 Gegnern. Ihr geladener Modulbezeichner ist `5615539c-8c13-4973-b1c3-0e7b7f1facdf`. Ein solcher Core-Lauf wird nicht als PlayMode-Lauf ausgegeben. Die alten temporären Foto-Sonden sind im Hauptworkspace nicht mehr vorhanden.

Die Neuro-Director-Abfrage wurde wegen `ASHEN_REVISION_MISMATCH` blockiert; dieser Pin wurde nicht umgangen und die Abfrage zählt nicht als fachliche Freigabe. Das DOCX-Logbuch wird entsprechend der bestehenden Owner-Anweisung erst nach dessen gesonderter Freigabe geändert. Diese Runde aktualisiert den Repository-Handoff und genau einen Memory-Eintrag. Der PR wird zur Prüfung geöffnet; eine menschliche Abnahme oder ein Merge wird nicht behauptet.

Die vollständige `git diff --check`-Prüfung meldet nachgestellte Leerzeichen in unverändert übernommenen Testausgaben (darin ausdrücklich geprüfte nichtkanonische Eingaben) und in den Kontextzeilen des aufbewahrten Patches. Diese Originalbelege wurden nicht umgeschrieben. Die getrennte Prüfung aller 14 Implementierungs-/Testdateien sowie der verfassten Zusammenfassung, Memory und Handoff besteht; [genauer Umfang](whitespace-readback.json).


## Veröffentlichung

[PR #245](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/245) veröffentlicht die Implementierung auf `main` als Zielbranch. Der initiale GitHub-Commit ist `c84ed98049c9e6374059fff9c27a70d81df79de6`; sein Baum `e04f452b0118b9698ed74a6168ff585cbdaaa7ff` stimmt exakt mit dem lokal geprüften Baum überein. Nach erneutem Git-Fetch und Ref-Readback wurden alle 163 geänderten Blob-Inhalte bytegenau und alle 14 Implementierungs-/Testdateien gegen das unveränderliche SHA-256-Manifest geprüft. [Vollständiger Veröffentlichungs-Readback](publication-readback-initial.json), SHA-256 `0c1921c3d2c62f75f6acc631aac2e21c0920d4b99a0b1b666385de13a05d03d2`.

Die unabhängige QC hat diesen GitHub-Stand, sämtliche 163 geänderten Blobs sowie die 14 Quellenhashes nochmals selbst abgeglichen und keine Abweichung gefunden. Der abschließende Dokumentations-Commit ergänzt ausschließlich Veröffentlichungs- und SDLC-Abnahmebelege; die 14 Implementierungsdateien bleiben bytegleich. Die menschliche Freigabe und der Merge sind davon getrennt und werden nicht als erfolgt ausgewiesen.


GitHub hat auf dem initialen Implementierungs-Head außerdem den vollständigen Workflow [Core deterministic verification, Run 47647427834](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/47647427834) mit allen vier Jobs erfolgreich abgeschlossen. Dazu gehören die echte C#-Core-Prüfung, Chromium-Verhaltensprüfungen, die Director-Vertragsprüfung und die revisionsgebundenen Container-/MCP-Prüfungen. Der lizenzierte Unity-CI-Workflow ist ausdrücklich übersprungen; er wird nicht als bestanden gezählt. [Beobachtete GitHub-Metadaten mit Quellenrevision](github-ci-initial.json). Der spätere reine Dokumentations-Commit erhält einen eigenen CI-Status.
