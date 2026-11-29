# Gemeinsame Abnahme für PR #166

Ausgangspunkt ist `32b771b32049aa4f63ab8384a88f800a13bbb1a6`. Zwei unabhängige GitHub-Abfragen ergaben 18 offene Issues. Der [Plan](../../../tasks/plan.md) nennt die Abnahmekriterien aller 18. Im offenen PR bleiben die GitHub-Issues bis zur tatsächlichen Abnahme sichtbar.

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
| #94 | Gebundener Snapshot, Protokolltests und lokale Beratung verifiziert. Produktiv fehlen das gepinnte Image und eine abgestimmte Unity-/Broker-/GitHub-Revision. |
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

Der erneute ARM64-Prüfbau auf `87fd95c6b5e59fbcf2767e8fffa8cd8cf1880f12` enthält die Brennerhof-Originalgeometrie. Die APK enthält 440.695.411 Byte und hat SHA-256 `c6b95344a98210eeda71631aa3c0762569dacaaf1aa88fde9df9539d6d23b3b3`. Die APK-v2-Debugsignatur, die ZIP-Ausrichtung und die 16-KiB-LOAD-Ausrichtung aller acht ARM64-Bibliotheken verifizierten. Seit dieser APK änderten sich die beiden PlayMode-Testdateien, der Memory-Eintrag und die Dokumentation. [Unity-XML, APK-Receipt und Word-Abgleich](https://github.com/OuroborosCollective/Evidenz-Logbuch/blob/f22ced5a175a8e97ed5015aaf17933ea9d77fb79/projects/github.com/ouroboroscollective/arpg-are-d4sc-logic/entries/20261129-ashen-pr166.md)
