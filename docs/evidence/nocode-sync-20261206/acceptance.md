# Nocode-Integration — 6. Dezember 2026

## Übertragener Stand

Quelle: [Nocode PR #32](https://github.com/Ouroboros-Collective/Nocode-gitrepo-Studio/pull/32),
Revision `7cd40192cdded9ecc03273a1d0fea9fc82af2bde`.
Zielbasis: `1450204541f24b49861461a90c3fd1175976058f`.
Nocode-Import und ARPG-Basis besitzen denselben Git-Baum
`b589dd7f041b870b363dbd7c8ab180fe9e472ffc`.
Alle 2.937 Dateien der vom Owner angehängten ZIP stimmen mit den Quell-Blobs
überein. ZIP-SHA256:
`3c33435aed713465b98e0dd0ae5fab269e91a8a1a5e2c051dea59ec84b5009c1`.

Alle 38 neuen Code-, Test- und Datendateien wurden übertragen; 34 bleiben
bytegleich, vier enthalten die unten beschriebenen Reparaturen. Bestehende
Zielhistorie, Workflows, Director, Pakete, Projekteinstellungen und 100-ms-Takt
bleiben erhalten. Die zwei Quelldokumentationsänderungen werden als
[Quell-Memory](https://github.com/Ouroboros-Collective/Nocode-gitrepo-Studio/blob/7cd40192cdded9ecc03273a1d0fea9fc82af2bde/Memory.md)
und [Quell-Handoff](https://github.com/Ouroboros-Collective/Nocode-gitrepo-Studio/blob/7cd40192cdded9ecc03273a1d0fea9fc82af2bde/docs/evidence/quality-sky-20261116/logbook-handoff.md)
erhalten. Historische Quelltests sind keine neue Zielabnahme.

| Bereich | Übertragung |
|---|---|
| Totenhain / Ossarium | Leichtere Modelle und Vegetation, wiederholbare Builder, bestehende Stationsgruppen, Schrein und Westmauerruine erhalten. |
| Wildwald | Bestehende Eingaben über PlayerDevice geführt; EditMode-Test übernommen. |
| Schmuck | Zwölf deterministische Varianten, Ring-/Halsplatz, Attribute, Inventar, Kampf und Persistenz. |
| Serach Vey | Freiwilliger Erstkontakt, Antwortzweige, Dialogkamera/HUD, einmalige neutrale Erinnerung und Schutz schneller Folgeeingaben. |

## Reproduzierte und reparierte Fehler

1. Schmuck änderte Kampfwerte, ohne den Welthash zu ändern. Der Hash bindet
   jetzt Generationsrevision, Fähigkeit, Inventar, Seeds und Slots. Das Lesen
   schreibt keinen Spielstand; deaktivierte leere Altstände behalten ihren Hash.
2. Schmuck wurde nach der von Hast abhängigen Kampfvalidierung geladen.
   Die neue Reihenfolge verhindert ungültige Aktionsstände im geladenen Save.
3. Ein direkter Ausrüstungswechsel über die Core-API konnte eine laufende
   Aktion ungültig machen. Solche Wechsel werden atomar zurückgewiesen;
   nach der Aktion ist der Wechsel möglich. Die aktuelle Wildwald-Oberfläche
   bietet dort kein Inventar an; ein erreichbarer Menüfehler wird nicht behauptet.

## Revisionsbindung

| Stand | Commit | Baum |
|---|---|---|
| Veröffentlichter Import | `e061d2776ee1e1b999ff984bd5630fe8d05363fc` | `43c8295790d6cbdfac757c260adf62ea14588ed7` |
| Veröffentlichte Reparatur | `235ef5978f012ce347732f9035306ca9d24c9e29` | `9d3473f774255d686c96769e9c5c30c9b546e2e2` |
| Lokal geprüfte Reparatur | `fa3cc6715707ebde7e38a4d31fe76509a13c8966` | `9d3473f774255d686c96769e9c5c30c9b546e2e2` |

Die veröffentlichten und lokal geprüften Reparaturen sind damit in ihrem
vollständigen Codebaum identisch. Dieser Dokumentationsnachtrag verändert
keinen Produktcode. Das [Dateimanifest](transfer-manifest.json) bindet jede
übertragene Datei an Quelle und Endinhalt und klassifiziert ihre Rolle.
Eine Dateiklassifikation beweist keine aktive Runtime.

## Ausgeführte Prüfungen

| Prüfung | Ergebnis |
|---|---|
| Echter .NET-Core auf unveränderter ARPG-Basis | 27.006 Assertions bestanden |
| Echter .NET-Core auf ursprünglichem Port | 27.434 Assertions bestanden |
| Neue Regressionen vor Reparatur | Acht fokussierte Assertions fehlgeschlagen; gesamter Core-Lauf Exit 1 |
| Reparierter Core, unabhängig wiederholt | 27.463 Assertions bestanden; 439/439 fokussiert |
| Python-Preflight | 72 bestanden / 1 wegen fehlender lizenzierter Kunst übersprungen |
| Statischer Unity-/Android-Vertrag | Bestanden; keine Engine-Ausführung |
| Wolfram auf den tatsächlichen CSV-Daten | 48 Grab-Zeilen geometrisch und in ihrer Kollisionsfläche identisch; 18 Modellnamen geändert |

Die endgültige Testdatei blieb zwischen Gegenprobe und Reparatur unverändert:
SHA256 `4db49dfabcb8b6c3fd1af434cc20a621fa03bf763d6513cfbb003c7b2479c37e`.
SHA256 des vollständigen finalen Core-Protokolls:
`2860087a449404877ebd693f19351d775c88ecd4a7dafc658423d1263e36e10d`.
Die lokalen Prüfungen verwendeten .NET SDK 8.0.428. Originalprotokolle
inklusive Fehlläufen bleiben privat; die öffentliche Dokumentation enthält
keine neuen lokalen Arbeits- oder Zugangspfade.

## Grenzen

Kein VPS-Zugriff und kein nativer Unity-, APK-/Windows-Build- oder Gerätelauf.
Fehlende Karten-/Modelldaten begrenzen die ausgeführten Fälle. Übersprungene
Fälle zählen nicht als bestanden. Schmuckdrops setzen die bestehende Prüfung
aller zwölf installierten Modelle voraus. Die drei Editor-Builder müssen
für die sichtbare Welt später tatsächlich ausgeführt werden.

Die gesamte Serach-Quest, der Rückweg nach Dorfankunft, Handel und Stimme
sind nicht fertiggestellt. #177/#178 bleiben offen. Bestehende Editor- und
Spielinstallationen werden durch diesen Quelltransfer nicht aktualisiert.
Die formale native Abnahmekette ist nicht als abgeschlossen markiert.
Der separate PR #232 gehört nicht zu diesem Port.

Aktuelle GitHub-Prüfungen und Merge-Status werden am tatsächlichen PR-Head
in [PR #243](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/243)
zurückgelesen; dieser vorbereitende Bericht behauptet keinen bereits
abgeschlossenen Merge.
