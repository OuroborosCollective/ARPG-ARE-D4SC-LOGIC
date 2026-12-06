# Nocode-Integration — 6. Dezember 2026

## Ergebnis und Herkunft

Nocode **PR #32 und PR #33** wurden in [ARPG PR #243](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/243)
übertragen. Der spätere PR #33 wurde während der Integration veröffentlicht
und zusätzlich berücksichtigt. Der endgültige Quellstand ist
`6ce989caea52938e4d798a16f5e5293780e26b73`.

| Herkunft | Revision / Ergebnis |
|---|---|
| ARPG-Ausgangsstand | `1450204541f24b49861461a90c3fd1175976058f` |
| Gemeinsamer Baum von ARPG-Basis und ursprünglichem Nocode-Import | `b589dd7f041b870b363dbd7c8ab180fe9e472ffc` |
| Nocode PR #32 / ZIP-Stand | `7cd40192cdded9ecc03273a1d0fea9fc82af2bde` |
| Nocode PR #33 / aktueller übertragener Stand | `6ce989caea52938e4d798a16f5e5293780e26b73` |
| Endgültiger Nocode-Quellbaum | `71801ebbff7d5a4ffc952f7bb74a991b1859eb66` |

Alle **2.937 Dateien der angehängten ZIP** stimmen mit den Git-Blobs von
PR #32 überein. ZIP-SHA256:
`3c33435aed713465b98e0dd0ae5fab269e91a8a1a5e2c051dea59ec84b5009c1`.
Die ZIP enthält PR #33 noch nicht. Dessen spätere Änderungen wurden aus den
Git-Objekten geprüft; PR-Head `3df99820f88763ec22af47c1dc327dc895f40de6`
und Squash `6ce989caea52938e4d798a16f5e5293780e26b73` haben denselben Baum.

Insgesamt wurden **43 geänderte Code-, Test- und Datendateien der Quelle**
übernommen. Mit den notwendigen ergänzenden Integrationsreparaturen umfasst
der Ziel-Code-/Test-/Datenumfang **49 Dateien**: 35 sind bytegleich zum
aktuellen Quellstand, 13 vorhandene Dateien enthalten Reparaturen oder
zusätzliche Regressionen, eine weitere Datei enthält neue Integrationstests.
Dazu kommen genau die vier vom Owner freigegebenen Dokumente: dieser Bericht,
das Dateimanifest, ein neuer Memory-Eintrag und ein Handoff-Nachtrag.

Bestehende Zielhistorie, Workflows, Director, Pakete, Projekteinstellungen
und 100-ms-Takt bleiben erhalten. Die zwei Quelldokumentationsänderungen
bleiben als [Quell-Memory](https://github.com/Ouroboros-Collective/Nocode-gitrepo-Studio/blob/6ce989caea52938e4d798a16f5e5293780e26b73/Memory.md)
und [Quell-Handoff](https://github.com/Ouroboros-Collective/Nocode-gitrepo-Studio/blob/6ce989caea52938e4d798a16f5e5293780e26b73/docs/evidence/quality-sky-20261116/logbook-handoff.md)
revisionsgebunden erhalten. Historische Quelltests sind keine neue Zielabnahme.

## Übertragene Integrationen

| Bereich | Tatsächliche Änderung |
|---|---|
| Totenhain / Ossarium | Leichtere Modelle und Vegetation, wiederholbare Builder; vorhandene Stationsgruppen, Schrein und Westmauerruine erhalten. |
| Wildwald | Bestehende Eingaben über PlayerDevice geführt; EditMode-Test übernommen. |
| Schmuck | Zwölf deterministische Varianten, Ring-/Halsplatz, Attribute, Inventar, Kampf und Persistenz. |
| Serach Vey | Freiwilliger Erstkontakt, Antwortzweige, bestehende Dialogkamera/HUD, einmalige neutrale Erinnerung und Schutz schneller Folgeeingaben. |
| Rückweg zum Hof | Beidseitige Passage zwischen Aschengrenze und Hof in Akt II. Hofspuren, Brennerhof-Fortschritt und Aschbeter-Niederlage bleiben bei Reisen und Save/Load erhalten. Ältere Dorfstände ohne Hofhistorie können Aschbeter mit gewöhnlicher Beute bekämpfen. |

## Reproduzierte und reparierte Fehler

### Schmuck

1. Schmuck änderte Kampfwerte, ohne den Welthash zu ändern. Der Hash bindet
   jetzt Generationsrevision, Fähigkeit, Inventar, Seeds und Slots. Das Lesen
   schreibt keinen Spielstand; deaktivierte leere Altstände behalten ihren Hash.
2. Schmuck wurde nach der von Hast abhängigen Kampfvalidierung geladen.
   Die neue Reihenfolge verhindert ungültige Aktionsstände im geladenen Save.
3. Ein direkter Ausrüstungswechsel über die Core-API konnte eine laufende
   Aktion ungültig machen. Solche Wechsel werden atomar zurückgewiesen;
   nach der Aktion ist der Wechsel möglich. Die aktuelle Wildwald-Oberfläche
   bietet dort kein Inventar an; ein erreichbarer Menüfehler wird nicht behauptet.

### Neue Ortsgrenzen durch die Hof-Rückkehr

- **Dorf-Türen:** Ein normaler Core-Gang durch den Akt-II-Hof erreichte eine
  numerisch überlappende Dorftür und erlaubte einen Teleport nach `x=260000`
  außerhalb des Hofs. Dorf-Räume und Türen verlangen jetzt den tatsächlichen
  Dorfzustand. Normale Dorfzugänge bleiben möglich.
- **Wildwald-Abzweig:** Ein begehbarer Hofpunkt erfüllte die Koordinatenprüfung
  des Dorfabzweigs. Abreise und Bindung verlangen jetzt zusätzlich das Dorf;
  der Wegweiser verwendet denselben Ortsguard. Die reale Core-Abweisung ist
  geprüft, die Darstellung wurde nur im Quellcode geprüft.
- **Brennerhof-Funde:** Zwei noch ungesammelte Waffen verschwanden beim
  Rückbesuch wegen des unpassenden Kapitelvergleichs. Sie sind jetzt exklusiv
  an den tatsächlichen Brennerhof gebunden und bleiben einmalig einsammelbar.
- **Begleiter-Speicherung:** Ein rekrutierter Jäger erzeugte bei der echten
  Dorf→Hof-Reise einen nicht ladbaren Spielstand; ein im Hof wartender Jäger
  blockierte außerdem den Rückweg. Der ausdrücklich versionierte Begleiter-
  Token v6 unterscheidet Hof und Brennerhof (`Area=1`, `AreaSeed=0/1`,
  `AreaDepth=0`). Beide gespeicherten Positionen werden gegen das jeweilige
  gebackene Layout geprüft, einschließlich des westlichen Totenhains jenseits
  der bisherigen 60-Meter-Grenze. Alte Tokenversionen behalten ihre Grenzen.
  Wartende Begleiter bleiben ihrem tatsächlichen Ort zugeordnet.
- **Begleiterkontakt:** Unsichtbare Dorf-Wachturm-Geometrie blockierte im Hof
  die Ausrüstungsverwaltung trotz ausreichender Nähe. Dorf-Sichtgeometrie
  wird jetzt ausschließlich im Dorf verwendet; der eigene Brennerhofpfad bleibt.

Diese Korrekturen wurden durch tatsächliche deterministische Core-Schritte,
Save-Reader und Hashberechnungen gegen klar erkennbare Testfixtures geprüft.
Es wurde keine native Spielausführung ersetzt oder als ausgeführt dargestellt.

## Revisionsbindung

| Stand | Veröffentlichter Commit |
|---|---|
| PR-32-Import | `e061d2776ee1e1b999ff984bd5630fe8d05363fc` |
| Schmuckkorrekturen | `235ef5978f012ce347732f9035306ca9d24c9e29` |
| PR-33-Import mit erhaltenen Schmuckkorrekturen | `76877832b526acc38c9c849d849bd8add34cde9f` |
| Ortsgrenzen, Fundstücke und Wegweiser | `cce233b1a073a4228011e36c54d1aa9a164d69b4` |
| Endgültiger integrierter Code | `da904382742906bfc3c88d4456d4b56e7d6c0b91` |

Der endgültige veröffentlichte Code hat exakt denselben vollständigen Baum
wie der lokal geprüfte Commit `58efc85009f4571d842ed26ddbfb40e1c7a9596c`:
**`93449cc39fe56162b052a8017343237d4ed9d980`**.
Die Commit-IDs unterscheiden sich durch die Veröffentlichung; die Inhalte
wurden über ihre Git-Bäume separat abgeglichen. Dieser Dokumentationsnachtrag
ändert den geprüften Produktcode nicht.

Das [Dateimanifest](transfer-manifest.json) bindet jede geänderte Code-/Test-/
Datendatei an Quelle und Endinhalt und klassifiziert ihre Rolle. Eine
Dateiklassifikation beweist keine aktive Runtime.

## Ausgeführte Prüfungen

| Prüfung | Tatsächliches Ergebnis |
|---|---|
| Unveränderte ARPG-Basis | 27.006 Core-Assertions bestanden |
| Ursprünglicher PR-32-Port | 27.434 Core-Assertions bestanden |
| PR-32-Port mit Schmuckkorrekturen | 27.463 Core-Assertions bestanden |
| PR-33-Port vor neuen Ortskorrekturen | 27.657 Core-Assertions bestanden |
| Endgültiger integrierter Code `58efc850…` | **27.750 Core-Assertions bestanden**, Exit 0 |
| Python-Preflight am endgültigen Code | **72 bestanden / 1 wegen fehlender lizenzierter Kunst übersprungen**, Exit 0 |
| Statischer Unity-/Android-Vertrag | Bestanden, Exit 0; keine Engine-Ausführung |
| Unabhängige Vorher-/Nachher-Probe | Hof-Save ladbar, falsche Tür und Wildwald-Abreise zurückgewiesen, Brennerhof-Fund wieder zugänglich |
| Wolfram auf tatsächlichen CSV-Daten | 48 Grab-Zeilen geometrisch und in ihrer Kollisionsfläche identisch; 18 Modellnamen geändert |

### Kausale Gegenproben mit identischen endgültigen Testdateien

| Bereich | Vor Reparatur | Nach Reparatur |
|---|---|---|
| Schmuck | Acht fokussierte Assertions fehlgeschlagen | 439/439 bestanden |
| Türen, Wildwald-Abzweig und Brennerhof-Funde | 17 bestanden / 12 fehlgeschlagen | 29/29 bestanden |
| Begleiter, Reisen und Sicht | 24 bestanden / 6 fehlgeschlagen; 34 bedingte Folgeprüfungen wegen fehlgeschlagener Lade-/Reisevoraussetzungen nicht erreicht | 64/64 bestanden |

Die 34 nicht erreichten Vorher-Assertions zählen weder als ausgeführt noch
als bestanden. Die jeweilige endgültige Testdatei wurde gegen beide
Produktstände verwendet. SHA256 des Begleiter-Tests:
`a8ecd8df4766d1502fb31eb3c89738a9064f05da714cc228ad0e1480c208bc87`.

Der finale vollständige Core-Lauf erfolgte am 6. Dezember 2026 von
**09:59:54 bis 10:00:10 UTC (10:59:54 bis 11:00:10 Europe/Berlin)**.
Verwendet wurde .NET SDK 8.0.428. Der Arbeitsbaum war vor und nach den
Prüfungen sauber; alle erfassten Quellbytes blieben während der Läufe
unverändert und wurden separat gegen den geprüften Commit zurückgelesen.

SHA256 des vollständigen finalen Core-Protokolls:
`d359a83175d21b27e716be7d5921933487d53bf3d49e72cce13c693928a4fe32`.
Die Originalprotokolle einschließlich Fehlläufen sind privat gesichert.

## Grenzen

Kein VPS-Zugriff und kein nativer Unity-, APK-/Windows-Build- oder Gerätelauf.
Fehlende Karten-/Modelldaten begrenzen die ausgeführten Fälle. Übersprungene
Fälle zählen nicht als bestanden. Die neue PlayMode-Datei wurde als Quellcode
übernommen; die in Nocode dokumentierten historischen nativen Läufe werden
hier nicht als neue Zielabnahme ausgegeben.

Schmuckdrops setzen die bestehende Prüfung aller zwölf installierten Modelle
voraus. Die Editor-Builder müssen für die sichtbare Welt später tatsächlich
ausgeführt werden. Bestehende Editor- und Spielinstallationen werden durch
diesen Quelltransfer nicht aktualisiert.

Die gesamte Serach-Quest, Handel, Stimme und die native Zielabnahme bleiben
offen. Der zuvor fehlende Rückweg nach Dorfankunft ist nun im Core integriert
und geprüft. #177/#178 werden nicht automatisch geschlossen. Die formale
native Abnahmekette ist nicht als abgeschlossen markiert. Der separate
PR #232 gehört nicht zu diesem Port.

Aktuelle GitHub-Prüfungen und Merge-Status werden am tatsächlichen PR-Head
in [PR #243](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/243)
zurückgelesen; dieser vorbereitende Bericht behauptet keinen bereits
abgeschlossenen Merge.
