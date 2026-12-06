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
der Ziel-Code-/Test-/Datenumfang **50 Dateien**: 34 sind bytegleich zum
aktuellen Quellstand, 15 vorhandene Dateien enthalten Reparaturen oder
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

### Spätes Review: öffentliche Ausrüstungs-API und weitere Handübergänge

Ein tatsächlicher Wechsel auf eine schnellere Waffe, das Anlegen eines
Haste-Schilds oder das Ablegen einer langsameren Waffe konnte den noch
laufenden Wildwood-Schlag ungültig machen. `TryEquipWeapon` und
`TryUnequipWeapon` prüfen jetzt die vorgeschlagene Schlagdauer vor jeder
Mutation. Ablehnung erhält beide Slots, regionale Belegung, Save und
WorldHash. Leerlauf, frühe gültige Wechsel und längere Erholung bleiben
zulässig. Die Testdatei der ersten Gegenprobe ist in RED und GREEN identisch:
`ebd383e0b254721fe65125ee5a562cb12a6a7beb6b23334c1681f19101b77298`.
Nur `WeaponEquipment.cs` unterscheidet die Produktionsstände dieser Gegenprobe.

Die anschließende begrenzte Inventur aller aktiven Änderungen an den
Spieler-Handslots bestätigte zwei weitere Zugänge zu derselben Invariante:
`TrySetRegionalRelicEquipped` und `TryEquipCompanionWeapon`. Ein gültig
besessener Brennerspeer konnte abgelegt oder anstelle einer langsameren Axt
angelegt werden; außerdem konnte eine getragene Axt an einen tatsächlich
rekrutierten, erreichbaren Begleiter übergeben werden. Alle drei Fälle
erzeugten zuvor aus ladbaren Checkpoints einen nicht ladbaren Zustand.

Beide APIs prüfen jetzt das vorgeschlagene vollständige Handpaar mit
demselben reinen Dauer-Guard vor der ersten Mutation. Bei Ablehnung bleiben
Spieler- und Begleiterslots, regionale Belegung, Begleitertoken, Save und
WorldHash erhalten. Gültige Wechsel und die Übergabe ungetragener Waffen
bleiben möglich. Die endgültige Testdatei dieser zusätzlichen Gegenprobe
ist in RED und GREEN identisch: `99a32fd3a375257c647c0ef433cec0f5ad452a44c15841a5038e63eaafc55e70`.
Nur `RegionalRelics.cs` und `NpcForgeCompanionEquipment.cs` unterscheiden
deren Produktionsstände.

Die übrige automatische Handausrüstung durch `LearnWundschluss` liegt
außerhalb eines gültigen geparkten Wildwood-Zustands: Orsels Dorf-Lehrpunkt
liegt rund 43,7 m vom Abreiseanker entfernt; die Anker- und Interaktionsradien
betragen 2,6 m und 2,4 m. Die Mühlenvariante verlangt Akt 4, ein solcher
Wildwood-Speicherzustand Akt 2. Die Inventur erfasste die tatsächlichen
öffentlichen Kommandos; Decoder behalten ihre gesonderten Ladevalidierungen.

Zwei weitere Reviewmeldungen wurden gesondert abgegrenzt. Der normale
AshenEntry-Pfad migriert vor Simulationserstellung und Schmuckfreischaltung
auf Combat v2; der tatsächliche v2-Core-Kontrolllauf erhält ausstehende Beute.
Manuelle v1-Core-Checkpoints besitzen bereits im unveränderten Ausgangsstand
die Einschränkung, Bodenbeute nicht zu erhalten, unabhängig von Schmuck.
Diese ältere Grenze wurde nicht stillschweigend umdefiniert. Das behauptete
pausierte Wildwood-Inventar ist im aktuellen normalen Eingabepfad nicht
aufrufbar. Die öffentliche Core-API bleibt davon getrennt und ist repariert.
Die zugehörigen Reviewthreads enthalten den revisionsgebundenen Abgleich.

## Revisionsbindung

| Stand | Veröffentlichter Commit |
|---|---|
| PR-32-Import | `e061d2776ee1e1b999ff984bd5630fe8d05363fc` |
| Schmuckkorrekturen | `235ef5978f012ce347732f9035306ca9d24c9e29` |
| PR-33-Import mit erhaltenen Schmuckkorrekturen | `76877832b526acc38c9c849d849bd8add34cde9f` |
| Ortsgrenzen, Fundstücke und Wegweiser | `cce233b1a073a4228011e36c54d1aa9a164d69b4` |
| Hof-/Begleiterkorrekturen | `da904382742906bfc3c88d4456d4b56e7d6c0b91` |
| Waffen-/Schild-/Ablege-Guard | `c6fcbcf8b8f9aa47ee97334ace17c47c98a0dee8` |
| Endgültiger Code einschließlich regionaler und Begleiter-Wege | `6c194106ac56bc9d417115bd023989020f4bd46c` |

Der endgültige veröffentlichte Code hat exakt denselben vollständigen Baum
wie der lokal geprüfte Commit `7a1466dc35e1019f8da8544fbe2855bacde377ba`:
**`6837e2d6d844e636b53fd98348ee8c1e6432b991`**.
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
| Hof-/Begleiterkorrekturen `58efc850…` | 27.750 Core-Assertions bestanden, Exit 0 |
| Waffen-/Schild-/Ablege-Guard `96c6311…` | 27.782 Core-Assertions bestanden, Exit 0 |
| Endgültiger Code einschließlich aller geprüften Handübergänge `7a1466d…` | **27.816 Core-Assertions bestanden**, Exit 0 |
| Python-Preflight am Hof-/Begleiterstand; danach nur Core-/Teständerungen | **72 bestanden / 1 wegen fehlender lizenzierter Kunst übersprungen**, Exit 0 |
| Statischer Unity-/Android-Vertrag | Bestanden, Exit 0; keine Engine-Ausführung |
| Unabhängige Vorher-/Nachher-Probe | Hof-Save ladbar, falsche Tür und Wildwald-Abreise zurückgewiesen, Brennerhof-Fund wieder zugänglich |
| Wolfram auf tatsächlichen CSV-Daten | 48 Grab-Zeilen geometrisch und in ihrer Kollisionsfläche identisch; 18 Modellnamen geändert |

### Kausale Gegenproben mit identischen Testdateien je Reparaturrunde

| Bereich | Vor Reparatur | Nach Reparatur |
|---|---|---|
| Erste Schmuckkorrekturen | Acht fokussierte Assertions fehlgeschlagen | 439/439 bestanden |
| Waffen-/Schild-/Ablege-Reviewfix | 459 bestanden / 12 fehlgeschlagen | 471/471 bestanden |
| Regionale Waffen und Begleiter-Übergabe | 492 bestanden / 13 fehlgeschlagen | 505/505 bestanden |
| Türen, Wildwald-Abzweig und Brennerhof-Funde | 17 bestanden / 12 fehlgeschlagen | 29/29 bestanden |
| Begleiter, Reisen und Sicht | 24 bestanden / 6 fehlgeschlagen; 34 bedingte Folgeprüfungen wegen fehlgeschlagener Lade-/Reisevoraussetzungen nicht erreicht | 64/64 bestanden |

Die 34 nicht erreichten Vorher-Assertions zählen weder als ausgeführt noch
als bestanden. Die jeweilige endgültige Testdatei wurde gegen beide
Produktstände verwendet. SHA256 des Begleiter-Tests:
`a8ecd8df4766d1502fb31eb3c89738a9064f05da714cc228ad0e1480c208bc87`.

Der finale vollständige Core-Lauf erfolgte am 6. Dezember 2026 von
**10:20:24 bis 10:20:40 UTC (11:20:24 bis 11:20:40 Europe/Berlin)**.
Verwendet wurde .NET SDK 8.0.428. Der Arbeitsbaum war vor und nach den
Prüfungen sauber; alle erfassten Quellbytes blieben während der Läufe
unverändert und wurden separat gegen den geprüften Commit zurückgelesen.

SHA256 des vollständigen finalen Core-Protokolls:
`8b7fecbf3cb92a621c3882ded83552c15e263f8521bf8dc6cd97c8626b7a93be`.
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
