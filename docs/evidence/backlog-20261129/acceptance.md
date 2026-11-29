# Gemeinsame Abnahme für PR #166

Ausgangspunkt ist `32b771b32049aa4f63ab8384a88f800a13bbb1a6`. Zwei unabhängige GitHub-Abfragen ergaben 18 offene Issues. Der [Plan](../../../tasks/plan.md) nennt die Abnahmekriterien aller 18. Der Abschlussumfang von PR #166 umfasst die zehn bestehenden `Closes`-Verweise auf #62, #66, #69, #70, #71, #72, #73, #77, #100 und #155. #48, #60, #64, #94, #99, #111, #127 und #132 bleiben offen. Der PR ist damit kein Abschluss aller 18 Issue-Verträge oder des gesamten SDLC-Runs. Die folgenden Nachweise trennen den geprüften Spielcode, die Advisor-Quelle und den abschließenden GitHub-HEAD. Der private Abschlussreadback hält die endgültige Revision und die tatsächliche Merge-Antwort fest. Frühere Prüfungen behalten ihre ausdrücklich genannte Revision.

## Herkunft der Prüfungen

| Fläche | Geprüfter Pfad |
| --- | --- |
| Core und Persistenz | Release-Build des echten C#-Core inklusive historischer Checkpoints, WorldForge-Binärdateien, Kampfaktionen und zwei unabhängiger Spielwelten |
| NPC-Wirkung | Spielerhandlung im Lager, eigenes und berichtetes Wissen, Begrüßung, Chronik und Wiederladen, unabhängig wiederholbar über das Diagnosewerkzeug |
| Unity-Projektion | Separat ausgeführte EditMode- und PlayMode-Serien im lizenzierten Editor 6000.6.8f1 |
| Autorenwerkzeuge | Chromium mit dokumentiertem Testtransport, echte Blender-Exporte und Reimporte, native Unity-Importfälle getrennt ausgewertet |
| Betriebsdienst | Lesender Status des vorhandenen Directors, seines Containers und seines Unity-Projekts auf dem VPS |
| Android | Build, Paketidentität, native Bibliotheken, Signatur und Alignment als eigenständige Prüffläche |

Auf `92dd16f3693b8058b0b26baa0a2a13474cb9e1c0` bestanden im isolierten Checkout 24.490 Core-Prüfungen, 71 Preflights, 12 WorldForge-Fälle, 39 ArtForge-Prüfungen, 45 Fadenwerk-Validator- und vier Fadenwerk-JSON-Prüfungen. Das Lager-Replay wurde unabhängig bis zum Kaltstart wiederholt, SHA-256 des Receipts `f4b90f7d6c2076b4b68d78658c055bcce84508d116229b3df2f9dfa71a25eff6`. GitHub meldete für Core und Neuro-Hub im ersten Versuch Erfolg. Die separate lizenzabhängige GitHub-Unity-Lane wurde übersprungen. [CI-Lauf 46227479410](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46227479410)

Die Vergleichsreihe auf dem öffentlichen Ausgangsstand enthält alle PlayMode-Fälle der voreingestellten Auswahl. Das XML weist 244 Fälle aus, davon 182 bestanden, 11 fehlgeschlagen und 51 übersprungen, Dauer 166,13 s. XML-SHA-256 `7f3bddff16552d44df4c5644ecedfd94eba9d14d58faa461f702b747fa3b2057`. Zwei Fehler betrafen die alte Zählung von 23 Ausrüstungsgegenständen. Bei weiteren Fehlern fehlten private Figuren, Waffen oder Landschaftsmodelle. Zeitvergleiche mit privaten Assets erfordern dieselbe Asset-Auswahl auf beiden Revisionen.

Die regelbasierten Ashen-Berater lasen Architektur, Katalog und 18 GitHub-Issues auf der Ausgangsrevision. Der Snapshot hatte SHA-256 `7bbb1892f3ef7248574425831bc0c2508c9488c315d5573c2acc2034460207df`. Der produktive Beratungsaufruf endete mit Exit 2. Tag und gepinnte Image-ID fehlten im lokalen Docker-Bestand. Die produktive Neuro-Revision `588b81344ac427520724e6da390bb20e30c8b0b9`, das konfigurierte Unity-Projekt `d4c84d8f1948423662a71a5a92cf98f8d8f3786a` und der GitHub-Ausgangspunkt waren verschieden. Ein neuer Deployment-Pin verlangt einen gesonderten Betriebsabgleich.

Blender 4.5.16 verarbeitete den Wegstein, Maras Gürtel und Orsels Belohnungsstab, einschließlich zweier zusätzlicher Stab-Jobs mit den drei tatsächlich gebundenen 2048²-Karten. Acht Exporte wurden zurückgelesen. Beim texturierten Stab änderte sich die Albedo. Alpha, Normal- und Metall-/Rauheitskarte, Geometrie und Rig wurden beim Vergleich erhalten. SHA-256 des zusätzlichen FBX-Rückimports `1acc1578fafaadfd1c582f41a6e68b55887e7030d34825a56bc372d7f352bc4d`. Private Quelldaten und Ergebnisdateien verblieben im privaten Prüfspeicher.

Für #127 beschreibt der [Kampfbericht](../combat-matrix-20261129/README.md) Szenarien, Aktionspolitiken, Ticks, Seed-/Affixvergleiche und die Save-Grenze. Für #70 dokumentiert der [Kartenabgleich](../regions-20261129/road-mill-extension.md) die historischen Positionen und Anforderungen an den neuen Regionalspielstand.

Der Owner hat den Speicherumfang für #127 präzisiert. Beim Laden werden die Lebenspunkte des Spielers und Zustand und Lebenspunkte der Gegner wiederhergestellt. Die laufende Kampfaktion wird beim Laden auf Ruhe gesetzt.

Im vollständigen PlayMode-Basislauf mit privaten Modellen auf der unveränderten Ausgangsrevision bestanden 207 von 244 Fällen, sieben schlugen fehl und 30 wurden übersprungen. NUnit meldete 722,68 s. XML-SHA-256 `08d304892188a7af39589ddbc9401f14b2bb8b4524a3f80930a01d328bca7a93`.

Der native EditMode-Lauf auf `92dd16f3693b8058b0b26baa0a2a13474cb9e1c0` meldete 365 bestanden, zehn fehlgeschlagen und 36 übersprungen. XML-SHA-256 `af95c78faaeed8ce8d8b17a7975b14c645efb9af415eb5e0118c9a38766ded9f`. Die drei nativen Importfälle ergaben zwei bestandene Remaps, für den Gürtel und den Stab. Beim Wegstein blieb der native Albedobeleg offen. Die übrigen Fehler lagen in Prüfungen der privaten Art-Kette und älteren Modellverträgen. Der Capture-Referenzlauf auf `f9aea629dbddb9370efcf26c002d12548e7cc02e` bestand mit 2/2 und SHA-256 `f63c9ae92368c590af594ad5465ebcc05db4d70c993b5c1ec1fc27195b79b464`.

Auf `c68e3f25f612e2ad3779d26fefb2ac836f066382` stieg die Core-Prüfung auf 24.492 Assertions. Der unabhängige Readback wiederholte das Lager-Replay mit SHA-256 `077ddd8f80f6af63d5ce0417da56314d0ac4cf1df00406d5149070ab112dcc84`. GitHub-Core und Neuro-Hub liefen im ersten Versuch erfolgreich. [CI-Lauf 46228368864](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46228368864)

EditMode auf `92dd16f` bestätigte 1.540 private GameObjects im Asset-Eingang. 295/295 geriggte oder animierte Objekte, 32/32 Partikeleffekte und 36/36 Modelle des bekannten Waffenpakets blieben aus der automatischen Dekoration. Insgesamt wurden 366 Objekte geschützt, 832 zur Prüfung vorgelegt und 342 als Vorschläge klassifiziert. Die drei Quoten messen den Schutz identifizierbarer Kategorien. Die zwei Bau-Modus-Dispatcherfälle und die beiden Zustandsrezeptfälle bestanden. Der ArtForge-Dispatcher las 163 Knoten zurück und lehnte einen veralteten Stand ohne Szenenänderung ab. Beide Fadenwerk-Fälle für den Nordwechsel bestanden.

Der Chromium-Nachweis auf HTML-SHA-256 `556c9a830dcc8a8bd36b143a6a2e5878e4b92a5195a087dfc255bcb2995009b2` umfasst 73 bestehende Fälle und den ergänzten Test für die Zustandsvorschau. Der Browser lief gegen abgefangene HTTP-Antworten. SHA-256 des Browserbelegs `47b1b3d9ddb9c8ea6015be98b7ce972de81aaf74c3e7100d948f8954d0fcf8f1`. Unity-Dispatcher und browserseitige Transportprüfung ergänzen sich.

## Integrierter Stand mit Regionalbesuch und Lebenspunkten

Die Spieler- und Gegnerlebenspunkte sind auf dem Code-Commit `ef2a916061a251b8d20038a2ecf40d45dff4b6e1` abgedeckt. Eine tödliche Wunde vor der gebuchten Aschbeter-Niederlage ergibt auch nach zwei Kaltstarts genau eine Niederlage und genau eine Beute. Der neue Regionalbesuch läuft mit den geprüften Originalkarten und behält den letzten mit älteren Versionen ladbaren Slot. Der Core-Lauf bestand 24.614 Assertions. Der Lager-Readback reproduzierte dieselben Bytes mit SHA-256 `34b68d8ad8d749efa106c0844666ee693074e35a7ff524219c19c89329be0c19`. [CI-Lauf 46229918945](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46229918945)

Die vorangegangene private Unity-Vollsuite auf `92dd16f` meldete 207 bestanden, sechs fehlgeschlagen, 30 übersprungen, 752,65 s. XML-SHA-256 `01efc5253aed6daf34f0fd541e1957e1d9212f55a9076e28fd3ddff46ecc6839`. Der Vergleich mit 722,68 s der privaten Baseline erbringt keinen Geschwindigkeitsgewinn für die Vollsuite. Der [Testleitfaden](../../../Tests/README.md) dokumentiert die drei in den Core verschobenen Regeltests und die zwei im Unity-Client verbliebenen HUD-Tests.

Der gezielte Unity-Lauf auf `92dd16f` meldete 8/9 ohne Skips. Er bestand für den Nordwechsel, die vierstufige Reisehöhle, beide Chronikpfade, die Zweihänderfolge, die Frameratenmessung und beide regionalen Bildaufnahmen. Der neunte Fall meldete beim Visierhelm ein ungültiges Material. XML-SHA-256 `c3d9dde2b2b2b038e4b68c37ef4299bf4d9b6b10823650d29585d4e710278366`. Das Kameraprofil für die Aschestraße zählte 32 Bilder bei 1280×720 mit llvmpipe. Median 237,36 ms, p95 266,26 ms und 768.445.194 allokierte Bytes. Das Profil stammt vom Unity-Editor auf dem VPS.

Die Bildprüfung verglich die vier übereinstimmend gebundenen Ansichten Krypta, Dorf, Aschestraße und Mühle bei je 576.000 Pixeln. In der Vergleichstafel sind die Unterschiede überwiegend in kleinen beleuchteten oder animierten Bereichen sichtbar. Speicher und verborgene Krypta unterschieden sich in Sozialtick und Welthash. Das Werkzeug lehnte beide Paarvergleiche ab. Diese Bilder zeigen die Regionalkameras, während die Abnahme einzelner Rigs, Materialien und Kollisionskontakte eigene Beobachtungen braucht.

Der vollständige Regionalbesuch mit Backup-Laden bestand nativ auf `3a68edd9445a548e793aa28462267d22865e7bbe` mit 1/1 Fall ohne Skips. XML-SHA-256 `c7848103683a7d09761616e64a5383de8ee289755e2e07db448237759fa41970`. Auf `ef2a916061a251b8d20038a2ecf40d45dff4b6e1` bestand der gezielte PlayMode-Lauf mit 7/7 ohne Skips. Dazu gehören der echte Lebenspunkte-Kaltstart, Straße/Mühle mit Primär- und Sicherungsslot, NPC-Kaltstart, Nordwechsel, Reisehöhle, Schildanimation und alle 48 Set-Ausrüstungsteile. XML-SHA-256 `3fad43372f06ffecf6eb388c883591a9fd370f91a85a72b582617d9112ebc7e2`.

## Abnahme je Issue

| Issue | Erledigter Umfang und Prüfgrenze |
| --- | --- |
| #48 | Kamera, HUD, Quellen und Animationen geprüft. Aschwächter und 48 Ausrüstungsteile bestehen im ergänzten privaten Bestand. Beide Rüstkammern bestanden nach dem Reimport mit den Originalmaterialien. Das gebaute Brennerhof-Tor benötigt seinen privaten HofMesh-Importer. |
| #60 | Das Gebietsnetz und die ursprünglichen Teilaufträge sind enthalten. Der Abschluss des Epics folgt nach ihren jeweiligen Nachweisen. |
| #62 | Bestehende Freigabe- und Inkrementaltests sowie reale Schutzprüfung mit 1.540 Assets bestanden. |
| #64 | Vollserien gemessen und Regeln ohne Verlust verschoben. Die Gesamtdauer lag im Integrationstest über dem Basiswert. |
| #66 | 256-m-Pilot, sechs Bakes, 34 von 34 begehbare Kartenanker sowie native Kamera- und Speicherwerte vorhanden. |
| #69 | Freigaben nach Rückkehr, gerichtete Passagen, Dorfrationen und Übergangs-Checkpoints geprüft. |
| #70 | Beide 256-m-Außenbereiche begehbar. Natives Szenen-, Boden- und Slot-Backup-Readback bestanden. |
| #71 | Speicher, Siegel, Rattler, Tiefen 1–3 und Rückweg durch echte historische und neue Save-Proben geprüft. |
| #72 | Mühle, Wald, Bärenhöhle und Zoll beidseitig durchlaufen. Historische Bärenentscheidung bleibt gespeichert. |
| #73 | Vier echte Höhlenknoten, Tiefe, Reise-Save und Jäger auf großer Karte geprüft. Nativer Lauf bestanden. |
| #77 | Owner-Entscheidung zum Nordbogen umgesetzt. Fadenwerk-Validator, HUD und natives Weiterlesen des Spielstands bestanden. |
| #94 | Gebundener Snapshot, Protokolltests und lokale Beratung verifiziert. Ein SHA-gebundenes Image liegt inzwischen als geprüftes CI-Artefakt vor. Produktiver Image-Pin, authentifizierte Broker-Aufrufe und der freigegebene Unity-/Broker-/GitHub-Revisionsabgleich bleiben bis zu ihren unabhängigen Receipts offen. |
| #99 | Core-Beleg Lager → Wissen → Chronik → Kaltstart unabhängig wiederholt. Native Chronikpfade bestanden. Android-Artefakt und mobile Leistungswerte sind gesonderte Abnahmepunkte. |
| #100 | Je drei gebundene Zustandsrezepte für zwei echte Gebiete. Native Dispatcher-Revisionskonflikte und unveränderte Save-/Planwerte geprüft. Autorisierter Chromium-Lauf gegen Fadenwerk für acht Zustände bestanden. |
| #111 | Echte Kausalkanten, Aufrufer und Camp-Receipt mit neuer Wiederausführung. Die Zuordnung produktiver Broker- und Unity-Wirkungen benötigt eigene Receipts. |
| #127 | Ressourcenprüfung, vier Zweihänderschläge, 14.040 Szenarien plus 14.976 Seed-/Affixfälle und HP-Speichern bestanden. Vollständige Kampf-, Telegraphen- und Geräteprofilierung bleibt an realen Builds gebunden. |
| #132 | Acht tatsächliche Blender-Exporte, FBX-/GLB-/glTF-Readback und native Bildpaare. Die ursprünglich fehlende Texturzuordnung ist korrigiert und für alle drei Modelle nativ nachgemessen. |
| #155 | NPC-Identität, Quellenstatus, Widerruf, getrenntes Wissen, 10.000 Ticks und tatsächlicher Kaltstart mit gleichen Weltwerten abgedeckt. |

## Abschluss der Editor- und Browser-Gegenproben

Auf Code-Commit `d1af862c16f4392b019381f227baaa5ca197d9b0` setzte ein echter, isolierter Chromium-Browser acht Gebietszustände über den authentifizierten Fadenwerk-Server. Nach jedem Wechsel bestätigte der Browser den geladenen JPEG-Inhalt und der Editor die sichtbaren Modelle. Beide Baupläne lasen unverändert zurück. Der Canvas zeigte 163 Knoten und öffnete einen Asset-Detaildatensatz. SHA-256 des Browser-Receipts `5318d4f05afa13654621d24cc3623278a1ee00939f42feb0c0bcd4709afd0e7c`. Damit ist die Abnahme der Zustandsvarianten in #100 belegt.

Der Unity-Importer bindet die Albedo-, Normal- und Metall-/Glätte-Texturen aus den geprüften Blender-Sidecars an die Renderer. Die native Serie auf demselben Code-Commit ergab sieben bestandene und drei übersprungene Fälle. Alle drei Modellproben und der Kanaltest bestanden. Der Wegstein zeigte bei 16.384/16.384 abgetasteten Pixeln RGB-Unterschiede, Orsels Stab bei 16.230/16.384. Die Alpha-Samples blieben jeweils gleich. Die Normal- und Metall-/Glättekarten des Stabs und ihre Unity-Importeinstellungen wurden überprüft. Beim Gürtel änderten sich beide Materialfarben. Die drei übersprungenen Fälle erwarteten separate CLI-Auftragsparameter. XML-SHA-256 `5950021f1f5b3bea31b4aec221cbea563e4bb2a96b3a40cc34bee697cb1e2030`.

Nach dem synchronen Reimport der Originalmaterialien bestanden die beiden Rüstkammerfälle mit jeweils 21 Modellen und ihren URP-, Material- und Icon-Prüfungen. In derselben Serie blieb das Brennerhof-Tor als einziger Fall rot. Das existierende Prefab verweist auf `Torbogensegment.hofmesh`. Mit dem privaten Originalpaket und dem HofMesh-Importer bestand die spätere Gegenprobe zum Durchgang und zu den Vasen auf `9ae893a` mit 1/1 Fall ohne Skips. XML-SHA-256 `0b18a89f09f54105c308028f2e61affcaa2eb7bdc5aef4183492446c62b6fe31`. Das vorherige XML belegt den zunächst fehlenden Import. XML-SHA-256 `4fdc25b3f07c413a98c318b884c08082006a01eb670eb8bba4b10d737276a16e`.

## Android-Prüfbau und Chronik-Leistung

Unity `6000.6.8f1` baute auf `9ae893afc4ec209555647c692913839cbf615a28` eine APK mit 436.947.623 Byte und SHA-256 `ee0d8d39eb819836843ba115a83668458b0d7e2245f45c430589ffa498c5b7c8`. Die APK-v2-Debugsignatur und `zipalign -c -P 16 -v 4` verifizierten. Alle acht ARM64-ELF-Bibliotheken haben eine minimale LOAD-Ausrichtung von 16.384 Byte. Der Prüfbau entstand vor der Ergänzung der privaten Brennerhof-Geometrie.

Der Managed-Core-Lauf zur Aschenchronik auf `87fd95c6b5e59fbcf2767e8fffa8cd8cf1880f12` lief über 10.000 Ticks mit drei realen Dorf-NPCs. Tick-p95 14,326 µs. Die Chronikabfrage lag bei 0,927 µs p95 der Batchmittel und 1.432 allokierten Bytes je Abfrage. Der 5.071 Byte große Spielstand lud bytegleich. Die Abfrage ließ den Welthash unverändert. Unity bestätigte die Chroniknavigation in zwei Touch-Ansichtsgrößen.

## Native Vollserie mit Brennerhof-Originalgeometrie

Unity `6000.6.8f1` prüfte Revision `87fd95c6b5e59fbcf2767e8fffa8cd8cf1880f12` mit dem privaten Brennerhof-Paket und dessen Originalimporter. EditMode meldete 377 bestanden, vier fehlgeschlagen und 31 übersprungen in 168,95 s. XML-SHA-256 `46a0a88b991ac70663bd2770c88c07ce0d632f001dfb31a63c7376a622e5de88`. Ein Aschenwacht-Material und der private BoZo-Baker fehlten im Prüfbetrieb. Die Schmiede meldete das separate Material `SmithyBucket` und den zusätzlichen Modellteil `Armory_QuenchBucket`. Die beiden geprüften Schmiededateien waren bytegleich zum aktiven Editor.

PlayMode meldete 213 bestanden, zwei fehlgeschlagen und 30 übersprungen in 675,50 s. XML-SHA-256 `79b9533584d0e102937094f8e97a61310bb47f7a34ec9638a09f5ab95dfa4158`. Der Spielweg bis zum Mühlen-Kapitelabschluss bestand ohne Tod. Eine Vorhof-Assertion erwartete volle HP nach dem Laden, während der Spielstand 1.200 von 1.220 HP wiederherstellte. Der Waffenaufstieg nach einem nicht tödlichen Treffer löste beim Speicher-Readback einen Fehler aus. Beide Fälle wurden anschließend mit den tatsächlichen Speicher- und Gegnergrenzen erneut geprüft. Der kürzere Lauf verwendet einen ergänzten Asset-Bestand und belegt für sich allein keinen kontrollierten Geschwindigkeitsgewinn.

## Gegenprobe zum Speichervertrag

Auf `ca7ef8c6593f5e9aba6dbca6ebb87e5951560a3c` bestanden die drei gezielten PlayMode-Fälle ohne Skips. Der Vorhof-Checkpoint stellt die zuvor gespeicherten 1.200 von 1.220 HP wieder her. Der Waffenaufstiegstest verwendet einen regulären Gegner des Krypta-Katalogs und bestätigt den sofortigen Eintrag nach einem nicht tödlichen Treffer. Der Kaltstart bestätigt Spielerwunden, tote Gegner, verbleibende Beute und den Ruhezustand nach dem Laden. XML-SHA-256 `82587fb1fd7bdd93a6c026a4fe5a9ce7f40cfd395cf0b1ace24562c5f00ed438`. [Core und Neuro CI auf der Gegenprobe](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46237613292)

Der erneute ARM64-Prüfbau auf `87fd95c6b5e59fbcf2767e8fffa8cd8cf1880f12` enthält die Brennerhof-Originalgeometrie. Die APK enthält 440.695.411 Byte und hat SHA-256 `c6b95344a98210eeda71631aa3c0762569dacaaf1aa88fde9df9539d6d23b3b3`. Die APK-v2-Debugsignatur, die ZIP-Ausrichtung und die 16-KiB-LOAD-Ausrichtung aller acht ARM64-Bibliotheken verifizierten. Dieses Artefakt bleibt an `87fd95c6` gebunden. Spätere Änderungen umfassen Tests, Autorenwerkzeuge, Asset-Adapter und CI; die historische APK belegt diese Änderungen nicht. Ein neuer APK-Build für `371169a9` ist hier nicht nachgewiesen. [Unity-XML, APK-Receipt und Word-Abgleich](https://github.com/OuroborosCollective/Evidenz-Logbuch/blob/f22ced5a175a8e97ed5015aaf17933ea9d77fb79/projects/github.com/ouroboroscollective/arpg-are-d4sc-logic/entries/20261129-ashen-pr166.md)

## Frühere Abschlussprüfung auf 371169a9

Dokumentarische Basis ist `371169a9c03b0a0060fde2f86771e2750ebf3d5b`. [GitHub-Lauf 46239615358, Versuch 1](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46239615358) bestand in allen vier Jobs. Core und die bestehende Neuro-Protokolllane liefen auf GitHubs PR-Testmerge `9b49af1d59048330fdd3455352bc36729c291ede`, der diesen HEAD mit Basis `32b771b3` verbindet. Der Core meldete 24.614 bestandene Assertions; die Neuro-Lane bestand acht Python- und 40 Node-Tests. Der Browser- und der neue Image-Job checkten dagegen den vollständigen PR-HEAD aus und prüften ihn mit `git rev-parse HEAD`.

| Prüffläche | Ausführung und Beleg | Grenze |
| --- | --- | --- |
| Core und bestehender Neuro-Vertrag | Jobs `141273224842` und `141273224790`, erfolgreich auf PR-Testmerge `9b49af1d59048330fdd3455352bc36729c291ede`; Camp-Artefakt `15301606161` | Core-/Protokollnachweis; kein Unity- oder Produktiv-Broker-Nachweis |
| Verzögerte Zustandsvorschau | Job `141273224619`, Chromium mit Playwright `1.62.1`, erfolgreich auf `371169a9c03b0a0060fde2f86771e2750ebf3d5b`; [Artefakt 15301496376](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46239615358/artifacts/15301496376) | Echte Browserausführung mit HTTP-Testantworten; keine aktuelle Unity-/Fadenwerk-Live-Abnahme |
| Neural-Hub-Image | Job `141273224807`, Build und Offline-Tests des gebauten Images erfolgreich auf `371169a9c03b0a0060fde2f86771e2750ebf3d5b`; [Artefakt 15300894222](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46239615358/artifacts/15300894222) | Reale Containerprüfung ohne Netzwerk; Issues sind gekennzeichnete CI-Fixtures, produktive Installation und Aufrufe folgen separat |

GitHubs SHA-256 des Browser-Artefaktarchivs ist `efead1d8b108df1d568a04c34552caca77cc7e1d4ddd40f472d705f619048b02`; der des Image-Artefaktarchivs ist `ed03b251ab1f6369112a7ecf644a27c8cc5f0d99913e571ea457645d46c1fba5`. Diese Archivdigests sind nicht die Docker-Image-ID oder der SHA-256 des darin enthaltenen Image-Tarballs. Deren Readback erfolgt über `provenance.json`, `image-inspect.json` und `SHA256SUMS` im Image-Artefakt und anschließend gegen den tatsächlich geladenen produktiven Pin.

### Native Gegenproben und Originalbestand

Auf `3ab747d0b6a04300d1440e51b6dd50c7e359d406` bestanden in Unity `6000.6.8f1` alle 15 ausgewählten EditMode-Fälle und alle drei Save-/Kampf-PlayMode-Fälle, jeweils ohne Fehler und ohne Skips.

| Grenze | Tatsächlich ausgeführter Nachweis |
| --- | --- |
| Aschenwacht | Beide Court-Fälle, einschließlich sämtlicher passiver Material-/Renderer-Zuordnungen |
| Schmiede | Alle zwölf Fälle der `VillageEconomyPresentationTests`, einschließlich der beiden zuvor roten Modellverträge sowie Quellmesh, Passivität, Teilebestand und bytegleich erhaltener vorhandener Dekoration |
| Geschützte Figurenassets | Unveränderte BoZo-Prüfung `ARecipeKeyCannotOverwriteOtherArt` |
| Lade-/Kampfvertrag | `ColdCombatSaveKeepsWoundsAndDeadEnemiesWithIdleHands`, `TheAschbeterTurnsToTheWandererAndFallsToASwingFromBehind` und `WeaponLevelUpFromANonKillingHitIsSaved` |

EditMode-XML SHA-256: `9b45e641fec5c3398e20c4dc92c084926764c3a5abf7c33ffc7a01463c96d876`. PlayMode-XML SHA-256: `dcf2fa4ecbf72a196d9076e2d725e897b0f4a52e8b9422822307fa9cfefe84b6`.

Der native Gegenbeweis verwendete Produktionscode `a856c1359a67b219e05678066b61a892b8bd2da4` mit exakt den neuen Tests aus `3ab747d0`. Beide neuen Schmiede-Fälle scheiterten wegen des fehlenden Builders, 2/2 Fehler und keine Skips; XML SHA-256 `964a30eeeddc2fa46689976ca6d63f9966e4f97d92050c4409264978414599cc`. Die anschließende Gegenprobe verwendet dieselben Testbytes. Die RGBA-Kanäle bleiben einzeln mit einer absoluten Float-Toleranz von `1e-6` geprüft; die Prefab-Datei muss weiterhin bytegleich bleiben.

Die 122 leeren Court-Renderer-Zuordnungen lagen im Importcache. Der synchrone Import der vorhandenen Originalmaterialien vor ihren abhängigen Modellen beseitigte sie. Ein gesonderter Vergleich von 73 Original-, Meta-, Material- und Prefabdateien ergab keine Byteabweichung; Receipt SHA-256 `567b3031af3055a188562c702a6dffdf6de3cdad32115c388360862533f23234`. Kein Ersatzmaterial und keine abgeschwächte Court-Assertion wurden eingeführt.

### Produktiver Advisor-Abgleich

Der vorhandene authentifizierte Broker lieferte auf Advisor-Quellstand `371169a9c03b0a0060fde2f86771e2750ebf3d5b` echte Status-, Quellen- und Beratungsantworten. Die kanonische Unity-Revision wurde separat als `unityarpg` gelesen; sie wird durch diesen Beratungsnachweis nicht als aktualisierte Spielruntime ausgegeben. Der aktive Editor blieb unangetastet. Die beobachteten 19 übrigen Git-Statuseinträge blieben unverändert; der Director bestätigte keine getrackten Änderungen und keine ungetrackten Spieleingaben im kanonischen Projekt.

Die reale MCP-Probe führte `initialize`, `tools/list` mit 32 Tools und den schmalen Advisor `world_design` aus. Der reguläre Broker führte außerdem die explizite Fachrunde `asset_pipeline` und `testing` aus. Beide Beratungen und die Wiederholung verwendeten Snapshot `7906fe81a33f4c8a16ed8f0b0c0d7b9d73fa86e67aab0c3989299f965993d21f`. Die 18 frisch über den GitHub-Connector gelesenen Issues wurden kanonisch an SHA-256 `40afd79c2b5541748dd31a159d205d518045638a1636f64a6580dd126880a98b` gebunden. Der Broker kennzeichnet deren Übergabe weiterhin korrekt als `CALLER_SUPPLIED_UNVERIFIED`; er behauptet keinen eigenen GitHub-Abruf.

Falsche Revision, unbekannte Abteilung, fehlende Issues und ein unerlaubter Ausführungsparameter wurden abgewiesen. Ein nicht berechtigter Unix-Benutzer konnte den vorhandenen Broker-Socket nicht öffnen. Der Status vor und nach den Aufrufen war gleich. `execution:NONE`, `runtimeVerified:false` und `unityRuntimeVerified:false` bleiben die richtige Beratungsgrenze.

Die aus GitHub Actions übernommene Image-Datei wurde über den vollständigen Archivhash, Config- und Manifesthash, OCI-Revision, RootFS und ausführungsrelevante Konfiguration zurückgelesen. CI und Host können unterschiedliche Docker-ID-Darstellungen verwenden; der [Neuro-Vertrag](../../../Tools/Director/neural_hub/README.md#revisionsgebundener-image-build-in-github-actions) hält die echte Config-/Manifest-Verknüpfung fest. Ein Python-3.10-Fehler der neuen Assembly-Graph-Prüfung wurde ohne Änderung ihrer Assertions durch einen rückkehrsicheren Arbeitsverzeichnis-Kontext ersetzt. Der abschließende produktive Pin und seine erneute Prüfung sind im privaten Abschlussreadback an den tatsächlich übernommenen Quellstand gebunden.

## Vollständige Abnahme auf 9240732b

Der geprüfte Produktions- und Teststand ist `9240732bc1807b94f1b9c656163d14a619ef17dd`, Baum `c5996b4f99a70f4183807c9e4bbb4503aa959f45`. Unity `6000.6.8f1` führte die vollständige Auswahl mit den vorhandenen realen Eigentümer-Assets aus. Die beiden bewusst fehlenden Eingaben wurden in getrennten negativen Kontexten geprüft; ihre Originaldateien wurden danach mit Identität, Eigentümer, Metadaten und Hash wiederhergestellt. Der explizite Profilfall wurde ausdrücklich ausgewählt.

| Native Serie | Entdeckt | Bestanden | Fehler | Skips | XML-SHA-256 |
| --- | ---: | ---: | ---: | ---: | --- |
| Vollständiges EditMode | 414 | 412 | 0 | 2 | `44cc0822324d0f935d0169fc1c0661c128dea7322cb3e06433c3646f3951ac2c` |
| Vollständiges PlayMode | 245 | 244 | 0 | 1 | `4addf3e6cf485d7e91934555b4397a5e37a23462c87f53502a6d22f36fbcb0c1` |
| Explizites Routenprofil | 1 | 1 | 0 | 0 | `747b8095d7d905f37cc9751766effe1c73decc9b6f1f31fa94ec13c31b593db6` |
| Fehlende Buildlayout-Eingabe | 1 | 1 | 0 | 0 | `55c48373384cef861657216f074867b2af5443357f08f5351fa78fead0d2ab2a` |
| Fehlendes Rüstungsmodell | 1 | 1 | 0 | 0 | `6e84a5bb9928fb8bb3778b4d70f477c2a25b4ec290fac55cdc2b73743bb342e9` |

Die Vereinigung enthält **659 von 659 unterschiedlichen Testidentitäten**: 414 EditMode und 245 PlayMode. Jeder Fall verweist auf ein tatsächlich bestandenes XML-Blatt derselben Quellrevision. Die drei Skips der Vollserien bleiben als Skips erhalten; nur ihre separaten erfolgreichen Kontextausführungen schließen die Abdeckung. Mehrfache Ausführung erhöht die Zahl nicht. Die ältere Discovery-Serie und alle absichtlich roten beziehungsweise abgebrochenen Läufe liefern null Erfolgsabdeckung. Die neu erzeugte, feldweise reduzierte öffentliche Projektion hat SHA-256 `f467103beaecd851763e4fab8df144e7ce164130a91e7d92f35a1ac883ddc472`; die unveränderte ursprüngliche Coverage-Union hat SHA-256 `a401e61bdc1616f55e5113946b9bac087dafed4c5d88de51667c968ecbfc9119`. Vollständige Identitäten, Laufzuordnung und Original-Receipthashes stehen im privaten Abschlussbeleg.

### Kausalität der letzten Korrekturen

Die erste vollständige PlayMode-Serie auf `150c1687` endete tatsächlich mit 243 Passed, einem Failed und einem Explicit-Skip (XML `b4b0184ca9e0bfb932a7e5a01cd49b5d315c76f588c11ed6043fa04a802bfecc`). Der Bogentest hatte Gegner-HP und Maximal-HP künstlich auf 1000 gesetzt, oberhalb des aus dem kanonischen Roster rekonstruierten Maximums. Das echte Speichern beim anschließenden Schwertwechsel wurde deshalb vom bestehenden Gesundheitsvertrag abgewiesen. Derselbe ursprüngliche Test scheiterte auch allein; XML `63a61b9133f6f2532fcaa033cbddc65c86bb2e58f9897e25c7fdd85b0a315c28`. Die Korrektur in `9240732b` betrifft ausschließlich diesen Test: reale kanonische HP, Vergleich vor/nach dem tatsächlichen Treffer, anschließender PlayerPrefs-Readback mit Spieler-/Gegnerzustand, Beute und Killzählern sowie ein weiterer lebender Gegner für den Nahkampf. Produktionsvalidierung und Fehlermeldung bleiben erhalten. Die isolierte korrigierte Fassung bestand mit XML `1e436d539491775c9eafe68e228059acc5a13a0d42d9cab09a529ffffeffdb9d`; der Fall wird für die Gesamtdeckung ausschließlich aus der neuen vollständigen PlayMode-Serie gezählt. Auch die ältere Discovery-Ausführung auf `54e17dc3` bleibt an ihren damaligen Ignore wegen fehlender Modelleingabe gebunden.

Die vorherige EditMode-Vollserie auf `bb9b94c0` hatte 411 bestandene, einen fehlgeschlagenen und zwei übersprungene Fälle. Der Horizontrücken benutzt die vorhandene kanonische AshSnow-Maske über `_Mask`; ein generisches `mainTexture`-Gebot beschrieb diesen echten Shader nicht. Die Produktionsvalidierung prüft jetzt die genaue Shader-/Maskenidentität und bewahrt sämtliche Geometrie-, Passivitäts- und Budgetprüfungen. Der unveränderte Vertrag für neu gebaute Rücken mit Boden-Albedo bleibt erhalten. Der neue Test scheiterte zunächst gegen den alten Produktionscode mit identischen Testbytes; XML-SHA-256 `637cce3cf76b554f1c193f97898b0aa9bf8f8cc54d7522f13df123d043e8325e`. Die aktuelle vollständige Serie besteht einschließlich der Gegenprobe, die ausschließlich die Maske an einer temporären Materialkopie entfernt. Bestehende Shader-, Material- und Prefabbytes wurden dafür nicht umgeschrieben.

Ein separater Combat-Test hatte mit ungültigen alten Animationseingaben fälschlich grün werden können. Der neue Eingangs-Guard scheiterte mit genau diesen alten Bytes; mit den tatsächlich vorhandenen und bytegeprüften Originalclips bestand er. Die drei historischen Kontrollen behalten ihre eigenen Revisionen und ersetzen keinen Fall der aktuellen Vollserie.

Die drei früheren Renderunterbrechungen bleiben mit ihren tatsächlichen Diagnosebelegen und ohne NUnit-Ergebnis erhalten; sie liefern keine Abdeckung. Die erfolgreiche neue PlayMode-Vollserie und die separate Profilroute liefen mit den getrennten Argumenten `-force-vulkan -force-device-index 0`. Ihre endgültigen Logs belegen jeweils Geräteindex 0, tatsächlich initialisiertes Vulkan 1.1.0 und den CPU-Renderer `llvmpipe (LLVM 15.0.7, 256 bits)`; die Treiberunterstützung für 1.3.255 wird nicht als tatsächlich verwendete Engine-Version ausgegeben. Die vollständige EditMode-Serie lief mit dem vorhandenen OpenGL-Renderer. Der isoliert entpackte und gehashte Mesa-Treiber bleibt Teil der gebundenen Prüfumgebung. Eine bestimmte Shaderursache der früheren Wartezustände ist dadurch nicht bewiesen; die vollständigen erfolgreichen Ausführungen und ihre jeweiligen Renderer sind dagegen direkt belegt.

### Vollständige CI und die fünf QA-Verträge

[GitHub-Lauf 46250708660, Versuch 1](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46250708660) bestand in allen vier Jobs. Core und Protokoll liefen auf GitHubs Testmerge `fdb65c6776ae1e99860920d53e39ad9cf5694797`, dessen Baum exakt dem oben genannten HEAD entspricht. Browser und Image prüften direkt den PR-HEAD. Die echten Logs enthalten 24.614 Core-Assertions, 39 ArtForge-, vier Fadenwerk-JSON-, zwölf WorldForge-, 45 Fadenwerk-, 71 Preflight-, 78 Director-, fünf Gateway- und 109 MemoryForge-Sample-Prüfungen. Die zusätzlichen Forge-Admissions, beide Vierer-Python-Serien, Knowledge-Graph-Verifikation und sämtliche Browserfälle liefen ebenfalls. Der Neuro-Vertrag bestand acht Python- und 40 Node-Tests; auch das gebaute Image bestand seine 40 Node-Tests. Kein Schritt dieser vier Jobs wurde übersprungen. Die separate lizenzabhängige GitHub-Unity-Lane wird weiterhin nicht als Ausführung angerechnet.

| QA-Vertrag | Tatsächliche Evidenz und Aussagegrenze |
| --- | --- |
| Kampfcheckpoint, Beute und Heilaktion | Core prüft Gesundheitswerte, unterbrochene Aktionen, Tod, einmalige Beute und vor/nach dem Effekt gespeicherte Heilung. Native Kaltstartfälle prüfen die Unity-Projektion separat. |
| Historischer Gebietsstand und Reise | Historische Checkpoints, Kartenzuordnung, Begleiterzustand, unterbrochenes Ausweichen, Hin-/Rückweg und gesperrte Ziele im Core; echte native Reisefälle im Vollsatz. |
| Verzögerte Zustandsvorschau | Echter Chromium mit ausdrücklich abgefangenen HTTP-Testantworten; native Dispatcher-Revision/409 und sichtbare Overlays separat. Kein durchgehender Browser→Live-HTTP→Unity-Nachweis wird daraus abgeleitet. |
| Aschevariante und Herkunft | Echte Blender-Exporte/Reimporte und native PBR-Fälle für die drei Originalmodelle; Geometrie, Alpha, Normal- und Metallkanäle bleiben geprüft. Zwei byteverschiedene echte historische Revisionen desselben Eigentümer-Herkunftsdokuments erzeugen unterschiedliche Varianten-IDs, Wiederholung derselben Eingabe dieselbe ID. Das belegt unterschiedliche Evidenzbytes, keine verschiedenen Lizenzrechte. Der echte nicht unterstützte Shadergraph endet ohne erfolgreichen Export. |
| Historisches Wissen | Revision, deterministischer Export, direkte Abhängigkeit/Warum-Pfad, Berichtsprovenienz, Unverändertheit des Saves, Kartenpflicht und Verdachts-/Widerlegungshistorie sind an die tatsächlichen Core-/CLI-/nativen Fälle gebunden. Graphkanten bleiben korrekt `SOURCE_ONLY`, soweit keine gesonderte Runtime-Evidenz vorliegt. |

Die externe CodeRabbit-Szenariogenerierung ist ein Planungsartefakt. Ihr `JSONDecodeError` beim Lesen eines umhüllten Kontextstrings ist kein Beleg für eine beschädigte Spielpersistenz. Ein erfolgreicher externer QA-Lauf wird nicht behauptet.

Die 165 geänderten Dateien sind als Quellflächen eingeordnet: 21 Core, 13 Runtime-Projektion, 20 Autorenwerkzeug/Effekt, zehn weitere Werkzeug/Effekt, zwei Inhaltsdaten, 63 Test/Messung sowie 36 Workflow/Dokumentation. Persistenz ist zusätzlich als Querachse markiert. Diese Karte ist `SOURCE_ONLY`; Ausführung und Aktivierung benötigen die jeweils oben gebundenen Nachweise.

Der abschließende Dokumentationscommit ändert gegenüber diesem nativen Stand ausschließlich `Memory.md` und `docs/evidence/backlog-20261129/acceptance.md`. Sein eigener CI-Lauf, die selbst gebaute ARM64-Prüf-APK einschließlich Signatur/16-KiB-ELF-Prüfung, der erneut abgeglichene produktive Advisor sowie die tatsächliche Merge-Antwort werden im privaten Abschlussreadback an ihre wirklichen Revisionen und Artefakte gebunden. Die vorhandene historische APK wird nicht umetikettiert. Ein physischer Gerätetest und eine Store-Freigabe sind durch diese Prüfungen nicht belegt.

### Unabhängiger Abschlussreadback

[Privater Abschlussbeleg zu PR 166](https://github.com/OuroborosCollective/evidenz-logbuch/blob/main/projects/github.com/ouroboroscollective/arpg-are-d4sc-logic/entries/20261129-pr166-abschluss.md) enthält den letzten PR-HEAD, GitHub-Lauf und Versuch, die unabhängig zurückgelesenen Resultate, die Quellgleichheit beziehungsweise erneuten nativen Prüfungen, den aktualisierten Word-Abgleich sowie die tatsächliche Merge-Antwort. Der vorliegende Text behauptet weder einen noch nicht erfolgten Merge noch die erfolgreiche Ausführung eines späteren HEAD. Die gesonderte lizenzabhängige GitHub-Unity-Lane ist kein Ersatz für die echten nativen XML-Belege.

### Acht Issues bleiben nach diesem PR offen

| Issue | Weiterer Abnahmeumfang |
| --- | --- |
| [#48](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/48) | Zusammenhängende Qualitätsabnahme für Kampf, Bild, Audio und Route; kontrollierte Profilvergleiche und ein zur integrierten Version gehörender Android-Build. Einzelne reparierte Material-/Schmiedefälle schließen das Epic nicht. Physische Tabletprüfung bleibt gemäß `AGENTS.md` optional und wird separat ausgewiesen. |
| [#60](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/60) | Restliche Teil-Issues einschließlich #64 und deren jeweilige Kriterien abschließen; das Gebietsnetz allein ist kein vollständiger Epic-Abschluss. |
| [#64](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/64) | Verschobene Regeln und verbliebene Präsentationsfälle vollständig zuordnen; vergleichbare Vorher-/Nachher-Vollsuiten mit gleicher Auswahl und Asset-Basis dokumentieren. Die bisherigen unterschiedlichen Laufzeiten belegen keinen kontrollierten Geschwindigkeitsgewinn. |
| [#94](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/94) | Über den bewiesenen internen Brokerpfad hinaus die vollständige moderne MCP-Transport-/Proxy-/Discovery-Kette, die weitere Fehler-/Timeoutabdeckung und alle im Issue geforderten Herkunfts- und Berechtigungsfälle abnehmen. Die hier ausgeführten Live-Aufrufe sind ein begrenzter Teilnachweis, kein pauschaler Abschluss des gesamten Vertrags. |
| [#99](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/99) | Den vollständigen Kausalpfad bis zur späteren sichtbaren Reaktion/Chronik und den finalen integrierten Unity-/Android-Stand zuordnen; Touch-/Safe-Area-/Speicherbelege von den vorhandenen Managed-Core-Messungen trennen. |
| [#111](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/111) | Tatsächlich beobachtete Broker-/Unity-Wirkungen und ihre Receipts an die Graphkanten binden; Revisionskonflikte als unbewiesen belassen und repräsentative Kosten der Diagnose getrennt messen. |
| [#127](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/127) | Vollständige Waffen-/Gegner-/Bossabdeckung, Telegraphen, nativer Input-/Animationsablauf und finaler Android-Artefaktnachweis gemäß dem Gesamtvertrag. Die korrigierte HP-/Gegnerpersistenz und die beiden Kampfmatrizen sind Teilnachweise. |
| [#132](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/132) | Den vollständigen Canvas→Job→Import→PlayMode→Review-Pfad für Prop, Figur und Waffe samt Rig-/Animations-/Bodenkontakt, reproduzierbaren Perspektiven und Beleuchtungen, Herkunft und integriertem APK abnehmen. Die drei bestandenen PBR-Importproben ersetzen diese Gesamtabnahme nicht. |

Der vorhandene [SDLC-Manifeststand](../../../.sdlc/runs/BACKLOG-001/manifest.yaml) bleibt die Lifecycle-Autorität. Die [Implementationsübersicht](../../../.sdlc/runs/BACKLOG-001/artifacts/mobile/implementation-summary.md) dokumentiert diesen begrenzten Lieferstand. Sie setzt weder `MOB-001`, die Integrations-/QC-Gates noch `BACKLOG-001` auf abgeschlossen; Übergänge und echte Evidence müssen über die vorhandene SDLC-Runtime erfolgen.

### Datierter Scope-Nachtrag — 2026-11-29

Die vorherige Restabnahmetabelle beschreibt den damaligen PR-166-Stand. Die folgende Ownerentscheidung korrigiert ausschließlich den aktuellen Umfang; historische Messungen und ihre Revisionen bleiben erhalten.

| Issue | Aktuelle Entscheidung und Grenze |
| --- | --- |
| [#64](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/64) | Auf ausdrückliche Owneranweisung abgebrochen und als `closed/not_planned` geschlossen; GitHub-Schließzeit `2026-11-29T17:49:03Z`. Weitere Geschwindigkeits-Vergleichsläufe sind aus dem Auftrag genommen. Kein kontrollierter Geschwindigkeitsgewinn und keine erfolgreiche Erfüllung der früheren Messanforderung werden behauptet. |
| [#127](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/127) | Nächster begrenzter Schritt: Werte/Fähigkeiten an aktive Abwehr und Wundschluss anbinden; die bestehende R1-Kette für tatsächlich vorhandene HCAP-Familien ohne Schild erweitern. Schwert-/Großaxt-IK und `HeavyFallback` bleiben erhalten. Umsetzung und neue Test-/Runtime-Nachweise stehen zu Beginn dieses Nachtrags aus; der vollständige Issue- und Backlog-Vertrag bleibt offen. |

`FACT-064` und `CLAIM-064` sind im bestehenden Run als `out_of_scope` dokumentiert. Dieser Nachtrag setzt keinen Implementierungs-, Integrations- oder QC-Status auf abgeschlossen und verändert keine historische Evidence.
